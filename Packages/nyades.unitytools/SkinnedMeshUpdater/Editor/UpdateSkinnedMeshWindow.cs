//Copyright(c) 2016 Tim McDaniel (TrickyHandz on forum.unity3d.com)

// Updated by Nyades 2025 from code provided on forum.unity.com 
// Updated by Piotr Kosek 2019 (shelim on forum.unity3d.com)
// Adapted from code provided by Alima Studios on forum.unity.com
// http://forum.unity3d.com/threads/prefab-breaks-on-mesh-update.282184/#post-2661445


// Permission is hereby granted, free of charge, to any person obtaining a copy of this
// software and associated documentation files (the "Software"), to deal in the Software without
// restriction, including without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the
// Software is furnished to do so, subject to
// the following conditions:

// The above copyright notice and this permission notice shall be included in all copies or
// substantial portions of the Software.

// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, 
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT
// HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER
// IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR
// IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.
using UnityEngine;
using UnityEditor;

namespace Nyades.UnityTools
{
    public class UpdateSkinnedMeshWindow : EditorWindow
{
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
        EditorGUILayout.HelpBox("Target: Your existing prefab on scene (root GameObject)\nSource: The updated FBX (root GameObject)\n\nThe script will automatically update ALL SkinnedMeshRenderers\nCreate Missing Bones: Auto-create new bones from FBX\nCopy Bone Transforms: Copy position/rotation from source\nUpdate Materials: Update materials from source", MessageType.Info);
        
        // Show preview of what will be updated
        if (targetObject != null && sourceObject != null)
        {
            var targetMeshes = targetObject.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var sourceMeshes = sourceObject.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Found {targetMeshes.Length} mesh(es) in Target", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Found {sourceMeshes.Length} mesh(es) in Source", EditorStyles.miniLabel);
        }
        
        GUI.enabled = (targetObject != null && sourceObject != null);

        if (GUILayout.Button("Update All Skinned Meshes", GUILayout.Height(30)))
        {
            UpdateAllSkinnedMeshes();
        }
        
        GUI.enabled = true;
    }

    private void UpdateAllSkinnedMeshes()
    {
        // Get all SkinnedMeshRenderers from both objects
        SkinnedMeshRenderer[] targetMeshes = targetObject.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        SkinnedMeshRenderer[] sourceMeshes = sourceObject.GetComponentsInChildren<SkinnedMeshRenderer>(true);

        if (targetMeshes.Length == 0)
        {
            Debug.LogError("No SkinnedMeshRenderers found in Target object!");
            return;
        }

        if (sourceMeshes.Length == 0)
        {
            Debug.LogError("No SkinnedMeshRenderers found in Source object!");
            return;
        }

        Debug.Log($"<color=cyan>Starting update of {targetMeshes.Length} skinned mesh(es)...</color>");

        int successCount = 0;
        int failCount = 0;

        // Match meshes by name or hierarchy path
        foreach (SkinnedMeshRenderer targetSkin in targetMeshes)
        {
            string targetPath = GetHierarchyPath(targetSkin.transform, targetObject.transform);
            SkinnedMeshRenderer matchingSource = FindMatchingMesh(sourceMeshes, targetPath, targetSkin.name);

            if (matchingSource != null)
            {
                Debug.Log($"Updating mesh: <color=yellow>{targetPath}</color>");
                bool success = UpdateSingleSkinnedMesh(targetSkin, matchingSource);
                if (success)
                    successCount++;
                else
                    failCount++;
            }
            else
            {
                Debug.LogWarning($"No matching source mesh found for: {targetPath}");
                failCount++;
            }
        }

        Debug.Log($"<color=green>Update complete!</color> Success: {successCount}, Failed: {failCount}");
        EditorUtility.DisplayDialog("Update Complete", 
            $"Successfully updated {successCount} mesh(es)\nFailed: {failCount}", "OK");
    }

    private SkinnedMeshRenderer FindMatchingMesh(SkinnedMeshRenderer[] sourceMeshes, string targetPath, string targetName)
    {
        // First try to match by hierarchy path
        foreach (var source in sourceMeshes)
        {
            string sourcePath = GetHierarchyPath(source.transform, sourceObject.transform);
            if (sourcePath == targetPath)
                return source;
        }

        // Fallback: match by name only
        foreach (var source in sourceMeshes)
        {
            if (source.name == targetName)
                return source;
        }

        return null;
    }

    private string GetHierarchyPath(Transform target, Transform root)
    {
        if (target == root)
            return target.name;

        System.Collections.Generic.List<string> path = new System.Collections.Generic.List<string>();
        Transform current = target;

        while (current != null && current != root)
        {
            path.Insert(0, current.name);
            current = current.parent;
        }

        return string.Join("/", path.ToArray());
    }

    private bool UpdateSingleSkinnedMesh(SkinnedMeshRenderer targetSkin, SkinnedMeshRenderer sourceSkin)
    {
        try
        {
            Undo.RecordObject(targetSkin, "Update Skinned Mesh");
            Undo.RecordObject(targetSkin.transform.root.gameObject, "Update Skeleton");

            // Update the mesh and blend shapes
            targetSkin.sharedMesh = sourceSkin.sharedMesh;

            // Find root bone in target hierarchy
            Transform targetRootBone = FindRootBoneInTarget(sourceSkin.rootBone);
            if (targetRootBone == null)
            {
                Debug.LogError($"Could not find root bone for {targetSkin.name}");
                return false;
            }

            // Get the bone names from the source mesh
            Transform[] sourceBones = sourceSkin.bones;
            Transform[] newBones = new Transform[sourceBones.Length];

            int createdBonesCount = 0;
            int foundBonesCount = 0;
            int missingBonesCount = 0;

            // Map bones from source to target hierarchy
            for (int i = 0; i < sourceBones.Length; i++)
            {
                string boneName = sourceBones[i].name;
                Transform foundBone = FindBoneInHierarchy(targetRootBone, boneName);

                if (foundBone != null)
                {
                    newBones[i] = foundBone;
                    foundBonesCount++;

                    // Optionally copy transforms from source
                    if (copyTransforms)
                    {
                        Transform sourceBone = sourceBones[i];
                        foundBone.localPosition = sourceBone.localPosition;
                        foundBone.localRotation = sourceBone.localRotation;
                        foundBone.localScale = sourceBone.localScale;
                    }
                }
                else
                {
                    if (createMissingBones)
                    {
                        // Create missing bone
                        Transform newBone = CreateBoneInHierarchy(sourceBones[i], targetRootBone, sourceSkin.rootBone);
                        if (newBone != null)
                        {
                            newBones[i] = newBone;
                            createdBonesCount++;
                            Debug.Log($"  → Created missing bone: '{boneName}'");
                        }
                        else
                        {
                            missingBonesCount++;
                            Debug.LogWarning($"  → Failed to create bone '{boneName}'!");
                        }
                    }
                    else
                    {
                        missingBonesCount++;
                        Debug.LogWarning($"  → Bone '{boneName}' not found in target hierarchy!");
                    }
                }
            }

            // Update bones and root bone
            targetSkin.bones = newBones;
            Transform newRootBone = FindBoneInHierarchy(targetRootBone, sourceSkin.rootBone.name);
            if (newRootBone != null)
            {
                targetSkin.rootBone = newRootBone;
            }

            // Update materials if needed
            if (updateMaterials && sourceSkin.sharedMaterials.Length > 0)
            {
                targetSkin.sharedMaterials = sourceSkin.sharedMaterials;
            }

            EditorUtility.SetDirty(targetSkin);
            EditorUtility.SetDirty(targetSkin.transform.root.gameObject);

            Debug.Log($"  ✓ Found: {foundBonesCount}, Created: {createdBonesCount}, Missing: {missingBonesCount}");
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Error updating {targetSkin.name}: {e.Message}");
            return false;
        }
    }

    private Transform FindRootBoneInTarget(Transform sourceRootBone)
    {
        // Try to find the root bone in target hierarchy by name
        Transform found = FindBoneInHierarchy(targetObject.transform, sourceRootBone.name);
        if (found != null)
            return found;

        // Fallback: use target object transform
        return targetObject.transform;
    }

    private Transform CreateBoneInHierarchy(Transform sourceBone, Transform targetRoot, Transform sourceRoot)
    {
        // Build path from source root to this bone
        string path = GetBonePath(sourceBone, sourceRoot);
        
        if (string.IsNullOrEmpty(path))
        {
            Debug.LogError($"Could not build path for bone: {sourceBone.name}");
            return null;
        }

        // Split path into parts
        string[] pathParts = path.Split('/');
        Transform currentParent = targetRoot;

        // Navigate/create hierarchy
        for (int i = 0; i < pathParts.Length; i++)
        {
            string boneName = pathParts[i];
            Transform child = currentParent.Find(boneName);

            if (child == null)
            {
                // Create new bone
                GameObject newBoneObj = new GameObject(boneName);
                Undo.RegisterCreatedObjectUndo(newBoneObj, "Create Bone");
                child = newBoneObj.transform;
                child.SetParent(currentParent, false);

                // Find corresponding source bone and copy transform
                Transform correspondingSource = FindBoneByPath(sourceRoot, pathParts, i);
                if (correspondingSource != null)
                {
                    child.localPosition = correspondingSource.localPosition;
                    child.localRotation = correspondingSource.localRotation;
                    child.localScale = correspondingSource.localScale;
                }
            }

            currentParent = child;
        }

        return currentParent;
    }

    private string GetBonePath(Transform bone, Transform root)
    {
        if (bone == root)
            return "";

        System.Collections.Generic.List<string> pathParts = new System.Collections.Generic.List<string>();
        Transform current = bone;

        while (current != null && current != root)
        {
            pathParts.Insert(0, current.name);
            current = current.parent;
        }

        if (current == null)
        {
            // Bone is not a child of root
            return null;
        }

        return string.Join("/", pathParts.ToArray());
    }

    private Transform FindBoneByPath(Transform root, string[] pathParts, int depth)
    {
        Transform current = root;
        
        for (int i = 0; i <= depth && i < pathParts.Length; i++)
        {
            bool found = false;
            foreach (Transform child in current)
            {
                if (child.name == pathParts[i])
                {
                    current = child;
                    found = true;
                    break;
                }
            }
            
            if (!found)
                return null;
        }
        
        return current;
    }

    private Transform FindBoneInHierarchy(Transform root, string boneName)
    {
        if (root.name == boneName)
            return root;

        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == boneName)
                return child;
        }

        return null;
    }
}
}