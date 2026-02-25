using UnityEngine;
using UnityEditor;

namespace Nyades.UnityTools
{
/// <summary>
/// Editor utilities for the ArrayModifier component.
/// Provides a menu item under Tools/Nyades that will take the currently
/// selected GameObject, create a prefab asset for it in
/// "Assets/Nyades/Generated/ArrayModifier" and then spawn a new empty
/// GameObject at the same transform with an ArrayModifier component
/// pointing at the newly created prefab.
/// </summary>
public static class ArrayModifierMenu
{
    private const string menuPath = "Tools/Nyades/Create ArrayModifier From Selection";
    private const string generatedFolder = "Assets/Nyades/Generated/ArrayModifier";

    [MenuItem(menuPath, false, 100)]
    private static void CreateFromSelection()
    {
        GameObject selection = Selection.activeGameObject;
        if (selection == null)
        {
            EditorUtility.DisplayDialog("ArrayModifier", "Please select a GameObject in the hierarchy first.", "OK");
            return;
        }

        // Ensure the generated folder exists
        CreateGeneratedFolderIfNeeded();

        // Create prefab
        string basePath = System.IO.Path.Combine(generatedFolder, selection.name + ".prefab");
        string prefabPath = AssetDatabase.GenerateUniqueAssetPath(basePath);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(selection, prefabPath);
        if (prefab == null)
        {
            Debug.LogError("Failed to create prefab for " + selection.name);
            return;
        }

        // Create new empty object at same transform
        GameObject newObj = new GameObject(selection.name + "_ArrayModifier");
        Undo.RegisterCreatedObjectUndo(newObj, "Create ArrayModifier Object");

        newObj.transform.position = selection.transform.position;
        newObj.transform.rotation = selection.transform.rotation;
        newObj.transform.localScale = selection.transform.localScale;
        newObj.tag = selection.tag;
        newObj.layer = selection.layer;

        ArrayModifier modifier = newObj.AddComponent<ArrayModifier>();
        modifier.sourcePrefab = prefab;

        // disable the original object so it's not part of the array
        Undo.RecordObject(selection, "Disable original object");
        selection.SetActive(false);

        // select the new object so user can see/edit it
        Selection.activeGameObject = newObj;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void CreateGeneratedFolderIfNeeded()
    {
        // create parent folders one by one if they don't exist
        string[] parts = generatedFolder.Split('/');
        string path = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = path + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(path, parts[i]);
            }
            path = next;
        }
    }

    [MenuItem(menuPath, true)]
    private static bool ValidateCreateFromSelection()
    {
        // menu item is only enabled if something is selected
        return Selection.activeGameObject != null;
    }
}
}
