// Copyright (c) 2016 Tim McDaniel (TrickyHandz on forum.unity3d.com)
// Updated by Nyades 2025-2026 from code provided on forum.unity.com
// Updated by Piotr Kosek 2019 (shelim on forum.unity3d.com)
// Adapted from code provided by Alima Studios on forum.unity.com
// http://forum.unity3d.com/threads/prefab-breaks-on-mesh-update.282184/#post-2661445
//
// Permission is hereby granted, free of charge, to any person obtaining a copy of this
// software and associated documentation files (the "Software"), to deal in the Software without
// restriction, including without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the
// Software is furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all copies or
// substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED,
// INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR
// PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE
// FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
// OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER
// DEALINGS IN THE SOFTWARE.

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Nyades.UnityTools
{
    public class UpdateSkinnedMeshWindow : EditorWindow
    {
        internal struct UpdateReport
        {
            public int SuccessCount;
            public int FailCount;
            public int FoundBones;
            public int CreatedBones;
            public int MissingBones;
            public string Error;
        }

        [MenuItem("Tools/Nyades/Skinned Mesh Updater")]
        public static void OpenWindow()
        {
            var window = GetWindow<UpdateSkinnedMeshWindow>();
            window.titleContent = new GUIContent("Skin Updater");
        }

        private GameObject targetObject;
        private GameObject sourceObject;
        private bool createMissingBones = true;
        private bool copyTransforms = true;
        private bool updateMaterials = true;

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Update All Skinned Meshes from Updated FBX", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            targetObject = EditorGUILayout.ObjectField("Target (Scene Object)", targetObject, typeof(GameObject), true) as GameObject;
            sourceObject = EditorGUILayout.ObjectField("Source (Updated FBX)", sourceObject, typeof(GameObject), true) as GameObject;

            EditorGUILayout.Space();
            createMissingBones = EditorGUILayout.Toggle("Create Missing Bones", createMissingBones);
            copyTransforms = EditorGUILayout.Toggle("Copy Bone Transforms", copyTransforms);
            updateMaterials = EditorGUILayout.Toggle("Update Materials", updateMaterials);

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Target: Your existing avatar/prefab instance in the Scene.\n" +
                "Source: The updated FBX or scene root GameObject.\n\n" +
                "Matches bones by hierarchy path first (safe for duplicate bone names), updates meshes/bounds, and groups all changes into one Undo step.",
                MessageType.Info);

            string validationError = ValidateSelection(targetObject, sourceObject);
            if (!string.IsNullOrEmpty(validationError))
            {
                EditorGUILayout.HelpBox(validationError, MessageType.Warning);
            }
            else if (targetObject != null && sourceObject != null)
            {
                SkinnedMeshRenderer[] targetMeshes = targetObject.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                SkinnedMeshRenderer[] sourceMeshes = sourceObject.GetComponentsInChildren<SkinnedMeshRenderer>(true);

                EditorGUILayout.Space();
                EditorGUILayout.LabelField($"Found {targetMeshes.Length} mesh(es) in Target", EditorStyles.miniLabel);
                EditorGUILayout.LabelField($"Found {sourceMeshes.Length} mesh(es) in Source", EditorStyles.miniLabel);
            }

            using (new EditorGUI.DisabledScope(targetObject == null || sourceObject == null || !string.IsNullOrEmpty(validationError)))
            {
                if (GUILayout.Button("Update All Skinned Meshes", GUILayout.Height(30)))
                {
                    UpdateReport report = UpdateAll(targetObject, sourceObject, createMissingBones, copyTransforms, updateMaterials);
                    if (!string.IsNullOrEmpty(report.Error))
                    {
                        EditorUtility.DisplayDialog("Skinned Mesh Updater", report.Error, "OK");
                    }
                    else
                    {
                        EditorUtility.DisplayDialog(
                            "Update Complete",
                            $"Successfully updated {report.SuccessCount} mesh(es)\nFailed: {report.FailCount}\n" +
                            $"Bones — Found: {report.FoundBones}, Created: {report.CreatedBones}, Missing: {report.MissingBones}",
                            "OK");
                    }
                }
            }
        }

        private static string ValidateSelection(GameObject target, GameObject source)
        {
            if (target == null || source == null)
                return null;
            if (target == source)
                return "Target and Source cannot be the same GameObject.";
            if (EditorUtility.IsPersistent(target) || !target.scene.IsValid())
                return "Target must be a GameObject in an open Scene (not a Project asset).";
            return null;
        }

        internal static UpdateReport UpdateAll(
            GameObject targetRoot,
            GameObject sourceRoot,
            bool createMissingBones,
            bool copyTransforms,
            bool updateMaterials)
        {
            var report = new UpdateReport();

            if (targetRoot == null || sourceRoot == null)
            {
                report.Error = "Target and Source must both be assigned.";
                return report;
            }

            string validation = ValidateSelection(targetRoot, sourceRoot);
            if (!string.IsNullOrEmpty(validation))
            {
                report.Error = validation;
                return report;
            }

            SkinnedMeshRenderer[] targetMeshes = targetRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            SkinnedMeshRenderer[] sourceMeshes = sourceRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);

            if (targetMeshes.Length == 0)
            {
                report.Error = "No SkinnedMeshRenderers found in Target object.";
                Debug.LogError("[SkinnedMeshUpdater] " + report.Error);
                return report;
            }

            if (sourceMeshes.Length == 0)
            {
                report.Error = "No SkinnedMeshRenderers found in Source object.";
                Debug.LogError("[SkinnedMeshUpdater] " + report.Error);
                return report;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Update All Skinned Meshes");

            var updatedBones = new HashSet<Transform>();

            foreach (SkinnedMeshRenderer targetSkin in targetMeshes)
            {
                string targetPath = GetHierarchyPath(targetSkin.transform, targetRoot.transform);
                SkinnedMeshRenderer matchingSource = FindMatchingMesh(sourceMeshes, sourceRoot.transform, targetPath, targetSkin.name);

                if (matchingSource != null)
                {
                    if (UpdateSingleSkinnedMesh(
                        targetRoot,
                        sourceRoot,
                        targetSkin,
                        matchingSource,
                        createMissingBones,
                        copyTransforms,
                        updateMaterials,
                        updatedBones,
                        ref report))
                    {
                        report.SuccessCount++;
                    }
                    else
                    {
                        report.FailCount++;
                    }
                }
                else
                {
                    Debug.LogWarning($"[SkinnedMeshUpdater] No matching source mesh found for: {(string.IsNullOrEmpty(targetPath) ? targetSkin.name : targetPath)}");
                    report.FailCount++;
                }
            }

            Undo.CollapseUndoOperations(undoGroup);
            Debug.Log($"[SkinnedMeshUpdater] Update complete. Success: {report.SuccessCount}, Failed: {report.FailCount}, Found: {report.FoundBones}, Created: {report.CreatedBones}, Missing: {report.MissingBones}");
            return report;
        }

        private static SkinnedMeshRenderer FindMatchingMesh(
            SkinnedMeshRenderer[] sourceMeshes,
            Transform sourceRoot,
            string targetPath,
            string targetName)
        {
            for (int i = 0; i < sourceMeshes.Length; i++)
            {
                string sourcePath = GetHierarchyPath(sourceMeshes[i].transform, sourceRoot);
                if (sourcePath == targetPath)
                    return sourceMeshes[i];
            }

            for (int i = 0; i < sourceMeshes.Length; i++)
            {
                if (sourceMeshes[i].name == targetName)
                    return sourceMeshes[i];
            }

            return null;
        }

        internal static string GetHierarchyPath(Transform target, Transform root)
        {
            if (target == null || target == root)
                return "";

            var path = new List<string>();
            Transform current = target;

            while (current != null && current != root)
            {
                path.Add(current.name);
                current = current.parent;
            }

            path.Reverse();
            return string.Join("/", path);
        }

        private static bool UpdateSingleSkinnedMesh(
            GameObject targetRoot,
            GameObject sourceRoot,
            SkinnedMeshRenderer targetSkin,
            SkinnedMeshRenderer sourceSkin,
            bool createMissingBones,
            bool copyTransforms,
            bool updateMaterials,
            HashSet<Transform> updatedBones,
            ref UpdateReport report)
        {
            try
            {
                if (sourceSkin.sharedMesh == null)
                {
                    Debug.LogError($"[SkinnedMeshUpdater] Source renderer '{sourceSkin.name}' has no sharedMesh.");
                    return false;
                }

                Transform sourceBoneRoot = sourceSkin.rootBone != null ? sourceSkin.rootBone : sourceRoot.transform;
                Transform targetBoneRoot = FindRootBoneInTarget(targetRoot.transform, sourceRoot.transform, sourceSkin.rootBone);
                if (targetBoneRoot == null)
                {
                    Debug.LogError($"[SkinnedMeshUpdater] Could not resolve root bone for '{targetSkin.name}'.");
                    return false;
                }

                Transform[] sourceBones = sourceSkin.bones ?? Array.Empty<Transform>();
                var newBones = new Transform[sourceBones.Length];

                for (int i = 0; i < sourceBones.Length; i++)
                {
                    Transform srcBone = sourceBones[i];
                    if (srcBone == null)
                    {
                        newBones[i] = null;
                        report.MissingBones++;
                        continue;
                    }

                    // Prefer exact hierarchy path relative to the bone root so duplicate bone names never collide.
                    string relPath = GetBonePath(srcBone, sourceBoneRoot);
                    Transform foundBone = ResolveBone(targetBoneRoot, targetRoot.transform, relPath, srcBone.name);

                    if (foundBone != null)
                    {
                        newBones[i] = foundBone;
                        report.FoundBones++;

                        if (copyTransforms && updatedBones.Add(foundBone))
                        {
                            Undo.RecordObject(foundBone, "Update Bone Transform");
                            foundBone.localPosition = srcBone.localPosition;
                            foundBone.localRotation = srcBone.localRotation;
                            foundBone.localScale = srcBone.localScale;
                            EditorUtility.SetDirty(foundBone);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(foundBone);
                        }
                    }
                    else if (createMissingBones)
                    {
                        Transform parentAnchor = relPath != null ? targetBoneRoot : targetRoot.transform;
                        Transform sourceAnchor = relPath != null ? sourceBoneRoot : sourceRoot.transform;
                        string createPath = relPath ?? GetBonePath(srcBone, sourceRoot.transform);
                        Transform newBone = CreateBoneInHierarchy(srcBone, parentAnchor, sourceAnchor, createPath);
                        if (newBone != null)
                        {
                            newBones[i] = newBone;
                            updatedBones.Add(newBone);
                            report.CreatedBones++;
                        }
                        else
                        {
                            report.MissingBones++;
                            Debug.LogWarning($"[SkinnedMeshUpdater] Failed to create bone '{srcBone.name}' for '{targetSkin.name}'.");
                        }
                    }
                    else
                    {
                        report.MissingBones++;
                        Debug.LogWarning($"[SkinnedMeshUpdater] Bone '{srcBone.name}' not found in target hierarchy.");
                    }
                }

                // Apply renderer changes atomically after bones are resolved.
                Undo.RecordObject(targetSkin, "Update Skinned Mesh");
                targetSkin.sharedMesh = sourceSkin.sharedMesh;
                targetSkin.bones = newBones;
                targetSkin.localBounds = sourceSkin.localBounds;

                if (sourceSkin.rootBone != null)
                {
                    string rootRelPath = GetBonePath(sourceSkin.rootBone, sourceRoot.transform);
                    Transform newRootBone = ResolveBone(targetRoot.transform, targetRoot.transform, rootRelPath, sourceSkin.rootBone.name)
                        ?? targetBoneRoot;
                    if (newRootBone != null)
                        targetSkin.rootBone = newRootBone;
                }

                if (updateMaterials && sourceSkin.sharedMaterials != null && sourceSkin.sharedMaterials.Length > 0)
                    targetSkin.sharedMaterials = sourceSkin.sharedMaterials;

                EditorUtility.SetDirty(targetSkin);
                PrefabUtility.RecordPrefabInstancePropertyModifications(targetSkin);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SkinnedMeshUpdater] Error updating '{targetSkin.name}': {e.Message}");
                return false;
            }
        }

        private static Transform FindRootBoneInTarget(Transform targetRoot, Transform sourceRoot, Transform sourceRootBone)
        {
            if (sourceRootBone == null)
                return targetRoot;

            string relPath = GetBonePath(sourceRootBone, sourceRoot);
            if (!string.IsNullOrEmpty(relPath))
            {
                Transform exact = targetRoot.Find(relPath);
                if (exact != null)
                    return exact;
            }

            Transform byName = FindBoneByName(targetRoot, sourceRootBone.name);
            return byName != null ? byName : targetRoot;
        }

        private static Transform ResolveBone(Transform targetBoneRoot, Transform targetRoot, string relativePath, string boneName)
        {
            if (relativePath != null)
            {
                if (relativePath.Length == 0)
                    return targetBoneRoot;
                Transform exact = targetBoneRoot.Find(relativePath);
                if (exact != null)
                    return exact;
            }

            Transform inBoneRoot = FindBoneByName(targetBoneRoot, boneName);
            if (inBoneRoot != null)
                return inBoneRoot;

            return targetBoneRoot != targetRoot ? FindBoneByName(targetRoot, boneName) : null;
        }

        private static Transform CreateBoneInHierarchy(Transform sourceBone, Transform targetRoot, Transform sourceRoot, string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;

            string[] pathParts = path.Split('/');
            Transform currentParent = targetRoot;

            for (int i = 0; i < pathParts.Length; i++)
            {
                string boneName = pathParts[i];
                Transform child = currentParent.Find(boneName);

                if (child == null)
                {
                    var newBoneObj = new GameObject(boneName);
                    Undo.RegisterCreatedObjectUndo(newBoneObj, "Create Bone");
                    child = newBoneObj.transform;
                    child.SetParent(currentParent, false);

                    Transform correspondingSource = FindBoneByPath(sourceRoot, pathParts, i);
                    if (correspondingSource != null)
                    {
                        child.localPosition = correspondingSource.localPosition;
                        child.localRotation = correspondingSource.localRotation;
                        child.localScale = correspondingSource.localScale;
                    }
                    EditorUtility.SetDirty(child);
                }

                currentParent = child;
            }

            return currentParent;
        }

        private static string GetBonePath(Transform bone, Transform root)
        {
            if (bone == null || root == null)
                return null;
            if (bone == root)
                return "";

            var pathParts = new List<string>();
            Transform current = bone;

            while (current != null && current != root)
            {
                pathParts.Add(current.name);
                current = current.parent;
            }

            if (current != root)
                return null;

            pathParts.Reverse();
            return string.Join("/", pathParts);
        }

        private static Transform FindBoneByPath(Transform root, string[] pathParts, int depth)
        {
            Transform current = root;
            for (int i = 0; i <= depth && i < pathParts.Length; i++)
            {
                Transform next = current.Find(pathParts[i]);
                if (next == null)
                    return null;
                current = next;
            }
            return current;
        }

        private static Transform FindBoneByName(Transform root, string boneName)
        {
            if (root == null)
                return null;
            if (root.name == boneName)
                return root;

            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].name == boneName)
                    return children[i];
            }

            return null;
        }
    }
}
