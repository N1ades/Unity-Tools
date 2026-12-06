# Nyades Unity Tools

A collection of Unity 2022.3 LTS workflow utilities available under **Tools → Nyades** and BlendTree context menus.

**[Add to VCC / ALCOM](https://n1ades.github.io/vpm-listing/)** · **[Documentation](https://n1ades.github.io/documentation/)** · **[Releases](https://github.com/N1ades/Unity-Tools/releases/latest)**

## Included Tools

- **Array Modifier** (`Tools → Nyades → Create ArrayModifier From Selection`): Non-destructive linear/rotational/scale array component with runtime assembly support, scene-object and prefab instantiation, and static flag propagation.
- **Bakery Lights Hierarchy** (`Tools → Nyades → Bakery Lights Hierarchy`): Side-by-side hierarchy manager for Bakery lights (`BakeryPointLight`, `BakeryDirectLight`, `BakerySkyLight`, `BakeryLightMesh`) and `VRCLightVolumes.LightVolume` `Bake` toggles, including inactive scene objects and grouped Undo.
- **BlendTree Editor Extension** (`CONTEXT/BlendTree/Copy|Paste|Add Blend Tree Data`): Copy, replace, or append BlendTree children and nested sub-BlendTrees with automatic orphan sub-asset cleanup and Undo support.
- **Skinned Mesh Updater** (`Tools → Nyades → Skinned Mesh Updater`): Rebind all `SkinnedMeshRenderer`s on a scene avatar/prefab from an updated FBX, matching bones by hierarchy path first (safe for duplicate bone names), creating missing bones, copying bounds/materials, and supporting single-step Undo.

## Installation

### VRChat Creator Companion (VCC) / ALCOM

1. Open the **[Nyades VPM Listing](https://n1ades.github.io/vpm-listing/)** and click **Add to VCC / ALCOM**, or add `https://n1ades.github.io/vpm-listing/index.json` in **Settings → Packages → Add Repository**.
2. Add **Nyades Unity Tools** (`nyades.unitytools`) to your project.

### Unity Package (`.unitypackage`)

Download `nyades.unitytools-*.unitypackage` from [Releases](https://github.com/N1ades/Unity-Tools/releases/latest) and import it via **Assets → Import Package → Custom Package**.
