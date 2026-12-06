using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nyades.UnityTools
{
    public class BakeryLightsHierarchyWindow : EditorWindow
    {
        private static readonly HashSet<string> BakeryTypeNames = new HashSet<string>
        {
            "BakeryPointLight",
            "BakeryDirectLight",
            "BakerySkyLight",
            "BakeryLightMesh"
        };

        private Vector2 scrollPosition;
        private readonly Dictionary<GameObject, bool> foldoutStates = new Dictionary<GameObject, bool>();
        private readonly List<GameObject> rootObjects = new List<GameObject>();
        private readonly List<GameObject> lightVolumeRootObjects = new List<GameObject>();
        private GUIStyle leftAlignedLabel;

        [MenuItem("Tools/Nyades/Bakery Lights Hierarchy")]
        public static void ShowWindow()
        {
            GetWindow<BakeryLightsHierarchyWindow>("Bakery Lights");
        }

        private void OnEnable()
        {
            RefreshHierarchy();
            EditorApplication.hierarchyChanged += RefreshHierarchy;
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= RefreshHierarchy;
            Undo.undoRedoPerformed -= OnUndoRedo;
        }

        private void OnUndoRedo()
        {
            RefreshHierarchy();
            Repaint();
        }

        private void OnGUI()
        {
            if (leftAlignedLabel == null)
                leftAlignedLabel = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleLeft };

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh", GUILayout.Width(100)))
                RefreshHierarchy();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();

            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            EditorGUILayout.BeginHorizontal();

            // Left column: Bakery Lights hierarchy
            EditorGUILayout.BeginVertical(GUILayout.MinWidth(120), GUILayout.ExpandWidth(true));
            EditorGUILayout.LabelField("Bakery Lights", EditorStyles.boldLabel);
            if (rootObjects.Count == 0)
            {
                EditorGUILayout.LabelField("No Bakery lights in loaded scenes.", EditorStyles.miniLabel);
            }
            else
            {
                for (int i = 0; i < rootObjects.Count; i++)
                    DrawHierarchyNode(rootObjects[i], 0);
            }
            EditorGUILayout.EndVertical();

            // Right column: VRCLightVolumes.LightVolume (Bake)
            EditorGUILayout.BeginVertical(GUILayout.MinWidth(120), GUILayout.ExpandWidth(true));
            EditorGUILayout.LabelField("Light Volumes (Bake)", EditorStyles.boldLabel);
            if (lightVolumeRootObjects.Count == 0)
            {
                EditorGUILayout.LabelField("No Light Volumes in loaded scenes.", EditorStyles.miniLabel);
            }
            else
            {
                for (int i = 0; i < lightVolumeRootObjects.Count; i++)
                    DrawLightVolumeHierarchyNode(lightVolumeRootObjects[i], 0);
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndScrollView();
        }

        internal void RefreshHierarchy()
        {
            rootObjects.Clear();
            lightVolumeRootObjects.Clear();

            // Prune destroyed GameObjects from cached foldouts.
            var deadKeys = new List<GameObject>();
            foreach (GameObject key in foldoutStates.Keys)
            {
                if (key == null)
                    deadKeys.Add(key);
            }
            for (int i = 0; i < deadKeys.Count; i++)
                foldoutStates.Remove(deadKeys[i]);

            // Walk all loaded scenes' root objects in Hierarchy order (includes inactive objects).
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded)
                    continue;

                GameObject[] sceneRoots = scene.GetRootGameObjects();
                for (int i = 0; i < sceneRoots.Length; i++)
                {
                    GameObject root = sceneRoots[i];
                    if (HasBakeryLightInHierarchy(root))
                        rootObjects.Add(root);
                    if (HasLightVolumeInHierarchy(root))
                        lightVolumeRootObjects.Add(root);
                }
            }
        }

        private void DrawHierarchyNode(GameObject obj, int indentLevel)
        {
            if (obj == null || !HasBakeryLightInHierarchy(obj))
                return;

            bool hasChildren = obj.transform.childCount > 0 && HasBakeryLightInChildHierarchy(obj);
            Rect rowRect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);

            float x = rowRect.x + (indentLevel * 15f);
            float y = rowRect.y;
            float h = rowRect.height;

            const float toggleWidth = 16f;
            const float foldoutWidth = 16f;
            const float gap = 2f;

            bool currentState = AreAllBakeryLightsEnabled(obj);
            var toggleRect = new Rect(x, y, toggleWidth, h);
            bool newState = EditorGUI.Toggle(toggleRect, currentState);
            if (newState != currentState)
                SetBakeryLightsEnabled(obj, newState);

            var foldoutRect = new Rect(x + toggleWidth + gap, y, foldoutWidth, h);
            if (hasChildren)
            {
                if (!foldoutStates.ContainsKey(obj))
                    foldoutStates[obj] = true;

                foldoutStates[obj] = EditorGUI.Foldout(foldoutRect, foldoutStates[obj], GUIContent.none, true);
            }

            float labelX = x + toggleWidth + gap + foldoutWidth + gap;
            var labelRect = new Rect(labelX, y, Mathf.Max(0f, rowRect.xMax - labelX), h);
            var content = new GUIContent(obj.name, GetBakeryLightInfo(obj));

            using (new EditorGUI.DisabledScope(!obj.activeInHierarchy))
                EditorGUI.LabelField(labelRect, content, leftAlignedLabel);

            if (Event.current.type == EventType.MouseDown && labelRect.Contains(Event.current.mousePosition))
            {
                Selection.activeGameObject = obj;
                EditorGUIUtility.PingObject(obj);
                Event.current.Use();
            }

            if (hasChildren && foldoutStates.TryGetValue(obj, out bool expanded) && expanded)
            {
                for (int i = 0; i < obj.transform.childCount; i++)
                {
                    GameObject child = obj.transform.GetChild(i).gameObject;
                    if (HasBakeryLightInHierarchy(child))
                        DrawHierarchyNode(child, indentLevel + 1);
                }
            }
        }

        private static bool IsBakeryLightComponent(Component comp)
        {
            return comp != null && BakeryTypeNames.Contains(comp.GetType().Name);
        }

        internal static bool HasBakeryLightComponent(GameObject obj)
        {
            if (obj == null)
                return false;
            Component[] comps = obj.GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
            {
                if (IsBakeryLightComponent(comps[i]))
                    return true;
            }
            return false;
        }

        private static bool HasBakeryLightInHierarchy(GameObject obj)
        {
            if (obj == null)
                return false;
            if (HasBakeryLightComponent(obj))
                return true;

            for (int i = 0; i < obj.transform.childCount; i++)
            {
                if (HasBakeryLightInHierarchy(obj.transform.GetChild(i).gameObject))
                    return true;
            }
            return false;
        }

        private static bool HasBakeryLightInChildHierarchy(GameObject obj)
        {
            for (int i = 0; i < obj.transform.childCount; i++)
            {
                if (HasBakeryLightInHierarchy(obj.transform.GetChild(i).gameObject))
                    return true;
            }
            return false;
        }

        internal static bool AreAllBakeryLightsEnabled(GameObject obj)
        {
            bool hasAnyLights = false;
            bool allEnabled = true;
            CheckBakeryLightsStateRecursive(obj, ref hasAnyLights, ref allEnabled);
            return hasAnyLights && allEnabled;
        }

        private static void CheckBakeryLightsStateRecursive(GameObject obj, ref bool hasAnyLights, ref bool allEnabled)
        {
            if (obj == null)
                return;

            CheckBakeryLightsState(obj, ref hasAnyLights, ref allEnabled);
            for (int i = 0; i < obj.transform.childCount; i++)
                CheckBakeryLightsStateRecursive(obj.transform.GetChild(i).gameObject, ref hasAnyLights, ref allEnabled);
        }

        private static void CheckBakeryLightsState(GameObject obj, ref bool hasAnyLights, ref bool allEnabled)
        {
            Light[] unityLights = obj.GetComponents<Light>();
            for (int i = 0; i < unityLights.Length; i++)
            {
                hasAnyLights = true;
                if (!unityLights[i].enabled)
                    allEnabled = false;
            }

            Component[] comps = obj.GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
            {
                Component comp = comps[i];
                if (!IsBakeryLightComponent(comp))
                    continue;

                if (comp is Behaviour behaviour)
                {
                    hasAnyLights = true;
                    if (!behaviour.enabled)
                        allEnabled = false;
                }
            }
        }

        internal static void SetBakeryLightsEnabled(GameObject obj, bool enabled)
        {
            if (obj == null)
                return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Toggle Bakery Lights");

            SetBakeryLightsEnabledRecursive(obj, enabled);
            Undo.CollapseUndoOperations(group);
        }

        private static void SetBakeryLightsEnabledRecursive(GameObject obj, bool enabled)
        {
            if (obj == null)
                return;

            SetBakeryLightsEnabledOnObject(obj, enabled);
            for (int i = 0; i < obj.transform.childCount; i++)
                SetBakeryLightsEnabledRecursive(obj.transform.GetChild(i).gameObject, enabled);
        }

        private static void SetBakeryLightsEnabledOnObject(GameObject obj, bool enabled)
        {
            Light[] unityLights = obj.GetComponents<Light>();
            for (int i = 0; i < unityLights.Length; i++)
            {
                Undo.RecordObject(unityLights[i], "Toggle Lights");
                unityLights[i].enabled = enabled;
                EditorUtility.SetDirty(unityLights[i]);
            }

            Component[] comps = obj.GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
            {
                Component comp = comps[i];
                if (!IsBakeryLightComponent(comp))
                    continue;

                if (comp is Behaviour behaviour)
                {
                    Undo.RecordObject(behaviour, "Toggle Lights");
                    behaviour.enabled = enabled;
                    EditorUtility.SetDirty(behaviour);
                }
            }
        }

        // ----------------------- VRCLightVolumes.LightVolume helpers & drawer -----------------------

        private static bool IsLightVolumeComponent(Component comp)
        {
            return comp != null && comp.GetType().Name == "LightVolume";
        }

        internal static bool HasLightVolumeComponent(GameObject obj)
        {
            if (obj == null)
                return false;
            Component[] comps = obj.GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
            {
                if (IsLightVolumeComponent(comps[i]))
                    return true;
            }
            return false;
        }

        private static bool HasLightVolumeInHierarchy(GameObject obj)
        {
            if (obj == null)
                return false;
            if (HasLightVolumeComponent(obj))
                return true;

            for (int i = 0; i < obj.transform.childCount; i++)
            {
                if (HasLightVolumeInHierarchy(obj.transform.GetChild(i).gameObject))
                    return true;
            }
            return false;
        }

        private static bool HasLightVolumeInChildHierarchy(GameObject obj)
        {
            for (int i = 0; i < obj.transform.childCount; i++)
            {
                if (HasLightVolumeInHierarchy(obj.transform.GetChild(i).gameObject))
                    return true;
            }
            return false;
        }

        private static bool TryGetLightVolumeBake(Component comp, out bool value)
        {
            FieldInfo field = comp.GetType().GetField("Bake");
            if (field != null && field.FieldType == typeof(bool))
            {
                value = (bool)field.GetValue(comp);
                return true;
            }

            PropertyInfo prop = comp.GetType().GetProperty("Bake");
            if (prop != null && prop.PropertyType == typeof(bool) && prop.CanRead)
            {
                value = (bool)prop.GetValue(comp, null);
                return true;
            }

            value = false;
            return false;
        }

        private static void TrySetLightVolumeBake(Component comp, bool bake)
        {
            FieldInfo field = comp.GetType().GetField("Bake");
            if (field != null && field.FieldType == typeof(bool))
            {
                Undo.RecordObject(comp, "Toggle LightVolume Bake");
                field.SetValue(comp, bake);
                EditorUtility.SetDirty(comp);
                return;
            }

            PropertyInfo prop = comp.GetType().GetProperty("Bake");
            if (prop != null && prop.PropertyType == typeof(bool) && prop.CanWrite)
            {
                Undo.RecordObject(comp, "Toggle LightVolume Bake");
                prop.SetValue(comp, bake, null);
                EditorUtility.SetDirty(comp);
            }
        }

        internal static bool AreAllLightVolumesBakeTrue(GameObject obj)
        {
            bool hasAny = false;
            bool allBakeTrue = true;
            CheckLightVolumeBakeStateRecursive(obj, ref hasAny, ref allBakeTrue);
            return hasAny && allBakeTrue;
        }

        private static void CheckLightVolumeBakeStateRecursive(GameObject obj, ref bool hasAny, ref bool allBakeTrue)
        {
            if (obj == null)
                return;

            Component[] comps = obj.GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
            {
                if (!IsLightVolumeComponent(comps[i]))
                    continue;
                if (TryGetLightVolumeBake(comps[i], out bool bake))
                {
                    hasAny = true;
                    if (!bake)
                        allBakeTrue = false;
                }
            }

            for (int i = 0; i < obj.transform.childCount; i++)
                CheckLightVolumeBakeStateRecursive(obj.transform.GetChild(i).gameObject, ref hasAny, ref allBakeTrue);
        }

        internal static void SetLightVolumeBake(GameObject obj, bool bake)
        {
            if (obj == null)
                return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Toggle LightVolume Bake");

            SetLightVolumeBakeRecursive(obj, bake);
            Undo.CollapseUndoOperations(group);
        }

        private static void SetLightVolumeBakeRecursive(GameObject obj, bool bake)
        {
            if (obj == null)
                return;

            Component[] comps = obj.GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
            {
                if (IsLightVolumeComponent(comps[i]))
                    TrySetLightVolumeBake(comps[i], bake);
            }

            for (int i = 0; i < obj.transform.childCount; i++)
                SetLightVolumeBakeRecursive(obj.transform.GetChild(i).gameObject, bake);
        }

        private static string GetLightVolumeInfo(GameObject obj)
        {
            return HasLightVolumeComponent(obj) ? "LightVolume" : "";
        }

        private void DrawLightVolumeHierarchyNode(GameObject obj, int indentLevel)
        {
            if (obj == null || !HasLightVolumeInHierarchy(obj))
                return;

            bool hasChildren = obj.transform.childCount > 0 && HasLightVolumeInChildHierarchy(obj);
            Rect rowRect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);

            float x = rowRect.x + (indentLevel * 15f);
            float y = rowRect.y;
            float h = rowRect.height;

            const float toggleWidth = 16f;
            const float foldoutWidth = 16f;
            const float gap = 2f;

            bool currentState = AreAllLightVolumesBakeTrue(obj);
            var toggleRect = new Rect(x, y, toggleWidth, h);
            bool newState = EditorGUI.Toggle(toggleRect, currentState);
            if (newState != currentState)
                SetLightVolumeBake(obj, newState);

            var foldoutRect = new Rect(x + toggleWidth + gap, y, foldoutWidth, h);
            if (hasChildren)
            {
                if (!foldoutStates.ContainsKey(obj))
                    foldoutStates[obj] = true;

                foldoutStates[obj] = EditorGUI.Foldout(foldoutRect, foldoutStates[obj], GUIContent.none, true);
            }

            float labelX = x + toggleWidth + gap + foldoutWidth + gap;
            var labelRect = new Rect(labelX, y, Mathf.Max(0f, rowRect.xMax - labelX), h);
            var content = new GUIContent(obj.name, GetLightVolumeInfo(obj));

            using (new EditorGUI.DisabledScope(!obj.activeInHierarchy))
                EditorGUI.LabelField(labelRect, content, leftAlignedLabel);

            if (Event.current.type == EventType.MouseDown && labelRect.Contains(Event.current.mousePosition))
            {
                Selection.activeGameObject = obj;
                EditorGUIUtility.PingObject(obj);
                Event.current.Use();
            }

            if (hasChildren && foldoutStates.TryGetValue(obj, out bool expanded) && expanded)
            {
                for (int i = 0; i < obj.transform.childCount; i++)
                {
                    GameObject child = obj.transform.GetChild(i).gameObject;
                    if (HasLightVolumeInHierarchy(child))
                        DrawLightVolumeHierarchyNode(child, indentLevel + 1);
                }
            }
        }

        private static string GetBakeryLightInfo(GameObject obj)
        {
            var lightTypes = new List<string>();
            Component[] comps = obj.GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
            {
                if (comps[i] == null)
                    continue;
                switch (comps[i].GetType().Name)
                {
                    case "BakeryPointLight":
                        if (!lightTypes.Contains("Point")) lightTypes.Add("Point");
                        break;
                    case "BakeryDirectLight":
                        if (!lightTypes.Contains("Direct")) lightTypes.Add("Direct");
                        break;
                    case "BakerySkyLight":
                        if (!lightTypes.Contains("Sky")) lightTypes.Add("Sky");
                        break;
                    case "BakeryLightMesh":
                        if (!lightTypes.Contains("Mesh")) lightTypes.Add("Mesh");
                        break;
                }
            }

            return lightTypes.Count > 0 ? "Bakery: " + string.Join(", ", lightTypes) : "";
        }
    }
}
