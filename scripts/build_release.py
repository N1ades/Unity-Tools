"""Build reproducible VPM (.zip) and Unity (.unitypackage) release artifacts for Nyades Unity Tools."""
import argparse
import gzip
import hashlib
import io
import json
from pathlib import Path
import re
import tarfile
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[1]
PKG_ROOT = ROOT / "Packages" / "nyades.unitytools"
INSTALL_PREFIX = "Packages/nyades.unitytools"
FIXED_TIME = (2020, 1, 1, 0, 0, 0)
FIXED_MTIME = 1577836800


def parse_guid(meta_bytes: bytes, label: str) -> str:
    match = re.search(rb"^guid:\s*([0-9a-f]{32})\s*$", meta_bytes, re.M)
    if not match:
        raise ValueError(f"Missing or invalid Unity GUID in {label}")
    return match.group(1).decode("ascii")


def build_vpm_zip(files: dict[str, bytes]) -> bytes:
    buf = io.BytesIO()
    with ZipFile(buf, "w", compression=ZIP_DEFLATED, compresslevel=9) as zf:
        for rel_path, data in sorted(files.items()):
            info = ZipInfo(rel_path, FIXED_TIME)
            info.compress_type = ZIP_DEFLATED
            info.external_attr = 0o100644 << 16
            zf.writestr(info, data)
    return buf.getvalue()


def build_unitypackage(files: dict[str, bytes]) -> bytes:
    entries: dict[str, dict[str, bytes]] = {}
    for rel_path, data in sorted(files.items()):
        if not rel_path.endswith(".meta"):
            continue
        asset_rel = rel_path[:-5]
        guid = parse_guid(data, rel_path)
        if guid in entries:
            raise ValueError(f"Duplicate GUID {guid} in {rel_path}")
        pathname = f"Assets/Nyades/UnityTools/{asset_rel}"
        record = {
            "pathname": pathname.encode("utf-8"),
            "asset.meta": data,
        }
        if asset_rel in files:
            record["asset"] = files[asset_rel]
        entries[guid] = record

    tar_buf = io.BytesIO()
    with tarfile.open(fileobj=tar_buf, mode="w", format=tarfile.USTAR_FORMAT) as tf:
        for guid in sorted(entries):
            for name, payload in sorted(entries[guid].items()):
                info = tarfile.TarInfo(name=f"{guid}/{name}")
                info.size = len(payload)
                info.mtime = FIXED_MTIME
                info.mode = 0o644
                tf.addfile(info, io.BytesIO(payload))

    gz_buf = io.BytesIO()
    with gzip.GzipFile(filename="", mode="wb", fileobj=gz_buf, mtime=0) as gz:
        gz.write(tar_buf.getvalue())
    return gz_buf.getvalue()


def main() -> None:
    parser = argparse.ArgumentParser(description="Build Nyades Unity Tools VPM and UnityPackage artifacts.")
    parser.add_argument("--out", default="dist", help="Output directory")
    args = parser.parse_args()

    manifest = json.loads((PKG_ROOT / "package.json").read_text(encoding="utf-8"))
    version = manifest["version"]
    pkg_name = manifest["name"]
    if not re.fullmatch(r"(?:0|[1-9]\d*)\.(?:0|[1-9]\d*)\.(?:0|[1-9]\d*)", version):
        raise ValueError(f"Invalid version: {version}")

    vpm_files: dict[str, bytes] = {}
    guids: set[str] = set()

    for path in sorted(PKG_ROOT.rglob("*")):
        rel = path.relative_to(PKG_ROOT).as_posix()
        if path.is_dir():
            meta_file = path.with_name(path.name + ".meta")
            if not meta_file.is_file():
                raise ValueError(f"Missing folder meta: {meta_file}")
            continue
        if path.name.endswith(".meta"):
            target = path.with_name(path.name[:-5])
            if not target.exists():
                raise ValueError(f"Orphan meta: {rel}")
            data = path.read_bytes()
            g = parse_guid(data, rel)
            if g in guids:
                raise ValueError(f"Duplicate GUID {g}: {rel}")
            guids.add(g)
            vpm_files[rel] = data
        else:
            if not path.with_name(path.name + ".meta").is_file():
                raise ValueError(f"Missing .meta for {rel}")
            vpm_files[rel] = path.read_bytes()

    if "package.json" not in vpm_files:
        raise ValueError("package.json missing from VPM archive")

    out_dir = ROOT / args.out
    out_dir.mkdir(parents=True, exist_ok=True)

    zip_name = f"{pkg_name}-{version}.zip"
    unitypkg_name = f"{pkg_name}-{version}.unitypackage"
    zip_data = build_vpm_zip(vpm_files)
    unitypkg_data = build_unitypackage(vpm_files)

    (out_dir / zip_name).write_bytes(zip_data)
    (out_dir / unitypkg_name).write_bytes(unitypkg_data)
    (out_dir / "package.json").write_bytes((PKG_ROOT / "package.json").read_bytes())

    sums = []
    for fname in sorted((zip_name, unitypkg_name, "package.json")):
        digest = hashlib.sha256((out_dir / fname).read_bytes()).hexdigest()
        sums.append(f"{digest}  {fname}")
    (out_dir / "SHA256SUMS.txt").write_text("\n".join(sums) + "\n", encoding="utf-8")

    print(f"Built {zip_name} ({len(zip_data)} B), {unitypkg_name} ({len(unitypkg_data)} B), {len(guids)} validated GUIDs")
    print("\n".join(sums))


if __name__ == "__main__":
    main()
