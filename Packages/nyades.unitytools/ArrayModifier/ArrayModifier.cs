using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Nyades.UnityTools
{
    [DisallowMultipleComponent]
    public class ArrayModifier : MonoBehaviour
    {
        private const string ChildMarker = "_Array_";

        [Header("Array Settings")]
        public GameObject sourcePrefab;
        [Min(0)]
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

#if UNITY_EDITOR
        private bool pendingValidate;
#endif

        private void Start()
        {
            CleanupArrayChildren();
            if (!updateInRealtime)
                GenerateArray();
        }

        private void Update()
        {
            if (updateInRealtime && Application.isPlaying)
                UpdateArray();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (count < 0)
                count = 0;

            if (Application.isPlaying || !updateInRealtime || EditorUtility.IsPersistent(this))
                return;

            if (pendingValidate)
                return;

            pendingValidate = true;
            EditorApplication.delayCall += () =>
            {
                pendingValidate = false;
                if (this != null && !Application.isPlaying && !EditorUtility.IsPersistent(this) && updateInRealtime)
                    UpdateArray();
            };
        }
#endif

        public bool HasInvalidSourceHierarchy()
        {
            if (sourcePrefab == null)
                return false;

            Transform src = sourcePrefab.transform;
            if (src == transform || transform.IsChildOf(src))
                return true;

            return false;
        }

        private void CleanupArrayChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child.name.Contains(ChildMarker))
                    DestroyObject(child.gameObject);
            }
        }

        private List<GameObject> GetArrayChildren()
        {
            var children = new List<GameObject>();
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child.name.Contains(ChildMarker))
                    children.Add(child.gameObject);
            }
            return children;
        }

        public void UpdateArray()
        {
            if (sourcePrefab == null || count < 1)
            {
                ClearArray();
                return;
            }

            if (HasInvalidSourceHierarchy())
            {
                Debug.LogWarning("[ArrayModifier] sourcePrefab cannot be this GameObject or an ancestor of it.", this);
                return;
            }

            List<GameObject> existing = GetArrayChildren();
            bool skipFirst = useSourceObject && sourcePrefab.scene.IsValid();
            int slot = 0;

            for (int i = 0; i < count; i++)
            {
                if (i == 0 && skipFirst)
                    continue;

                Vector3 position = transform.position + transform.rotation * ((relativeOffset * i) + (constantOffset * i));
                Quaternion rotation = transform.rotation * Quaternion.Euler(startRotation) * Quaternion.Euler(rotationOffset * i);
                Vector3 scale = Vector3.Scale(sourcePrefab.transform.localScale, Vector3.one + (scaleOffset * i));

                GameObject instance;
                if (slot < existing.Count && existing[slot] != null)
                {
                    instance = existing[slot];
                }
                else
                {
                    instance = SpawnInstance();
                    if (instance == null)
                        continue;

                    // Prevent nested ArrayModifier components on clones from spawning recursively.
                    var nestedModifiers = instance.GetComponentsInChildren<ArrayModifier>(true);
                    for (int m = 0; m < nestedModifiers.Length; m++)
                        DestroyComponent(nestedModifiers[m]);
                }

                instance.transform.position = position;
                instance.transform.rotation = rotation;
                instance.transform.localScale = scale;
                instance.name = $"{sourcePrefab.name}{ChildMarker}{i}";

#if UNITY_EDITOR
                if (!Application.isPlaying)
                    SetStaticRecursive(instance, GameObjectUtility.GetStaticEditorFlags(gameObject));
#endif
                slot++;
            }

            for (int i = slot; i < existing.Count; i++)
            {
                if (existing[i] != null)
                    DestroyObject(existing[i]);
            }
        }

        private GameObject SpawnInstance()
        {
            GameObject instance = null;
#if UNITY_EDITOR
            if (!Application.isPlaying && PrefabUtility.IsPartOfPrefabAsset(sourcePrefab))
                instance = PrefabUtility.InstantiatePrefab(sourcePrefab, transform) as GameObject;
#endif
            if (instance == null)
                instance = Instantiate(sourcePrefab, transform);
            return instance;
        }

        public void GenerateArray()
        {
            ClearArray();
            UpdateArray();
        }

        public void ClearArray()
        {
            List<GameObject> children = GetArrayChildren();
            foreach (GameObject child in children)
            {
                if (child != null)
                    DestroyObject(child);
            }
        }

        private static void DestroyObject(GameObject obj)
        {
            if (obj == null)
                return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                DestroyImmediate(obj);
            else
#endif
                Destroy(obj);
        }

        private static void DestroyComponent(Component comp)
        {
            if (comp == null)
                return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                DestroyImmediate(comp);
            else
#endif
                Destroy(comp);
        }

#if UNITY_EDITOR
        private static void SetStaticRecursive(GameObject obj, StaticEditorFlags flags)
        {
            if (obj == null)
                return;
            GameObjectUtility.SetStaticEditorFlags(obj, flags);
            foreach (Transform child in obj.transform)
                SetStaticRecursive(child.gameObject, flags);
        }
#endif
    }
}
