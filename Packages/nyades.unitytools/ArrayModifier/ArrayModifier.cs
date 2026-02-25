using UnityEngine;
using System.Collections.Generic;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Nyades.UnityTools
{
    public class ArrayModifier : MonoBehaviour
{
    [Header("Array Settings")]
    public GameObject sourcePrefab;
    public int count = 3;
    
    [Header("Offset")]
    public Vector3 relativeOffset = new Vector3(2f, 0f, 0f);
    public Vector3 constantOffset = Vector3.zero;
    
    [Header("Rotation")]
    public Vector3 startRotation = Vector3.zero;
    public Vector3 rotationOffset = Vector3.zero;
    
    [Header("Scale")]
    public Vector3 scaleOffset = Vector3.zero;
    
    [Header("Options")]
    public bool useSourceObject = true;
    public bool updateInRealtime = true;

    void Start()
    {
        CleanupArrayChildren();
        if (!updateInRealtime)
            GenerateArray();
    }

    void Update()
    {
        if (updateInRealtime && Application.isPlaying)
            UpdateArray();
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (!Application.isPlaying && updateInRealtime)
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null) UpdateArray();
            };
        }
    }
#endif

    void CleanupArrayChildren()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.name.Contains("_Array_"))
                DestroyObject(child.gameObject);
        }
    }

    List<GameObject> GetArrayChildren()
    {
        List<GameObject> children = new List<GameObject>();
        foreach (Transform child in transform)
        {
            if (child.name.Contains("_Array_"))
                children.Add(child.gameObject);
        }
        return children;
    }

    void UpdateArray()
    {
        if (sourcePrefab == null || count < 1)
        {
            ClearArray();
            return;
        }

        List<GameObject> existing = GetArrayChildren();
        
        for (int i = 0; i < count; i++)
        {
            if (i == 0 && useSourceObject && sourcePrefab.scene.IsValid())
                continue;

            Vector3 position = transform.position + transform.rotation * ((relativeOffset * i) + (constantOffset * i));
            Quaternion rotation = transform.rotation * Quaternion.Euler(startRotation) * Quaternion.Euler(rotationOffset * i);
            Vector3 scale = Vector3.Scale(sourcePrefab.transform.localScale, Vector3.one + (scaleOffset * i));

            if (i < existing.Count && existing[i] != null)
            {
                existing[i].transform.position = position;
                existing[i].transform.rotation = rotation;
                existing[i].transform.localScale = scale;
            }
            else
            {
#if UNITY_EDITOR
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(sourcePrefab, transform);
#else
                GameObject instance = Instantiate(sourcePrefab, transform);
#endif
                instance.transform.position = position;
                instance.transform.rotation = rotation;
                instance.transform.localScale = scale;
                instance.name = $"{sourcePrefab.name}_Array_{i}";
#if UNITY_EDITOR
                SetStaticRecursive(instance, GameObjectUtility.GetStaticEditorFlags(gameObject));
#endif
            }
        }
        
        for (int i = count; i < existing.Count; i++)
        {
            if (existing[i] != null)
                DestroyObject(existing[i]);
        }
    }

    public void GenerateArray()
    {
        ClearArray();
        UpdateArray();
    }

    public void ClearArray()
    {
        List<GameObject> children = GetArrayChildren();
        foreach (var child in children)
        {
            if (child != null)
                DestroyObject(child);
        }
    }

    void DestroyObject(GameObject obj)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
            DestroyImmediate(obj);
        else
#endif
            Destroy(obj);
    }

#if UNITY_EDITOR
    void SetStaticRecursive(GameObject obj, StaticEditorFlags flags)
    {
        GameObjectUtility.SetStaticEditorFlags(obj, flags);
        foreach (Transform child in obj.transform)
        {
            SetStaticRecursive(child.gameObject, flags);
        }
    }
#endif

    void OnDestroy()
    {
        ClearArray();
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(ArrayModifier))]
public class ArrayModifierEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        
        ArrayModifier modifier = (ArrayModifier)target;
        
        EditorGUILayout.Space();
        
        if (GUILayout.Button("Generate Array"))
        {
            modifier.GenerateArray();
        }
        
        if (GUILayout.Button("Clear Array"))
        {
            modifier.ClearArray();
        }
    }
}
#endif

}
