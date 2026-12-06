using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Nyades.UnityTools
{
    /// <summary>
    /// Editor utilities for the ArrayModifier component.
    /// Creates a prefab asset from the selected scene GameObject and spawns an ArrayModifier
    /// at the same transform pointing at that prefab.
    /// </summary>
    public static class ArrayModifierMenu
    {
        private const string MenuPath = "Tools/Nyades/Create ArrayModifier From Selection";
        private const string GeneratedFolder = "Assets/Nyades/Generated/ArrayModifier";

        [MenuItem(MenuPath, false, 100)]
        private static void CreateFromSelection()
        {
            GameObject selection = Selection.activeGameObject;
            if (selection == null || EditorUtility.IsPersistent(selection) || !selection.scene.IsValid())
            {
                EditorUtility.DisplayDialog(
                    "ArrayModifier",
                    "Please select a GameObject in an open Scene hierarchy first.",
                    "OK");
                return;
            }

            CreateGeneratedFolderIfNeeded();

            string safeName = SanitizeFileName(selection.name);
            string basePath = GeneratedFolder + "/" + safeName + ".prefab";
            string prefabPath = AssetDatabase.GenerateUniqueAssetPath(basePath);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(selection, prefabPath);
            if (prefab == null)
            {
                Debug.LogError("[ArrayModifier] Failed to create prefab for " + selection.name);
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create ArrayModifier From Selection");

            var newObj = new GameObject(selection.name + "_ArrayModifier");
            Undo.RegisterCreatedObjectUndo(newObj, "Create ArrayModifier Object");

            if (selection.transform.parent != null)
                newObj.transform.SetParent(selection.transform.parent, false);

            newObj.transform.position = selection.transform.position;
            newObj.transform.rotation = selection.transform.rotation;
            newObj.transform.localScale = selection.transform.localScale;
            newObj.tag = selection.tag;
            newObj.layer = selection.layer;

            ArrayModifier modifier = Undo.AddComponent<ArrayModifier>(newObj);
            modifier.sourcePrefab = prefab;
            modifier.GenerateArray();

            Undo.RecordObject(selection, "Disable original object");
            selection.SetActive(false);

            Undo.CollapseUndoOperations(undoGroup);
            Selection.activeGameObject = newObj;

            AssetDatabase.SaveAssets();
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "Object";

            char[] invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char ch = name[i];
                bool bad = ch == '/' || ch == '\\';
                if (!bad)
                {
                    for (int j = 0; j < invalid.Length; j++)
                    {
                        if (ch == invalid[j])
                        {
                            bad = true;
                            break;
                        }
                    }
                }
                sb.Append(bad ? '_' : ch);
            }

            string result = sb.ToString().Trim();
            return string.IsNullOrEmpty(result) ? "Object" : result;
        }

        private static void CreateGeneratedFolderIfNeeded()
        {
            string[] parts = GeneratedFolder.Split('/');
            string path = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = path + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(path, parts[i]);
                path = next;
            }
        }

        [MenuItem(MenuPath, true)]
        private static bool ValidateCreateFromSelection()
        {
            GameObject selection = Selection.activeGameObject;
            return selection != null && !EditorUtility.IsPersistent(selection) && selection.scene.IsValid();
        }
    }
}
