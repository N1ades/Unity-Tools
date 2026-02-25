using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;

namespace Nyades.UnityTools
{
    public class BakeryLightsHierarchyWindow : EditorWindow
{
    private Vector2 scrollPosition;
    private Dictionary<GameObject, bool> foldoutStates = new Dictionary<GameObject, bool>();
    private List<GameObject> rootObjects = new List<GameObject>();
    // Roots for VRCLightVolumes.LightVolume hierarchy (right column)
    private List<GameObject> lightVolumeRootObjects = new List<GameObject>();

    [MenuItem("Tools/Nyades/Bakery Lights Hierarchy")]
    public static void ShowWindow()
    {
        GetWindow<BakeryLightsHierarchyWindow>("Bakery Lights");
    }

    private void OnEnable()
    {
        RefreshHierarchy();
    }

    private void OnGUI()
    {
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Refresh", GUILayout.Width(100)))
        {
            RefreshHierarchy();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();

        // Single scroll view that contains two side-by-side hierarchies so vertical scrolling stays synchronized
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

        EditorGUILayout.BeginHorizontal();

        // --- Left column: existing Bakery hierarchy ---
        EditorGUILayout.BeginVertical(GUILayout.Width(position.width * 0.5f - 8));
        EditorGUILayout.LabelField("Bakery Lights", EditorStyles.boldLabel);
        foreach (var rootObj in rootObjects)
        {
            DrawHierarchyNode(rootObj, 0);
        }
        EditorGUILayout.EndVertical();

        // --- Right column: VRCLightVolumes.LightVolume (Bake) ---
        EditorGUILayout.BeginVertical(GUILayout.Width(position.width * 0.5f - 8));
        EditorGUILayout.LabelField("Light Volumes (Bake)", EditorStyles.boldLabel);
        foreach (var rootObj in lightVolumeRootObjects)
        {
            DrawLightVolumeHierarchyNode(rootObj, 0);
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndScrollView();
    }

    private void RefreshHierarchy()
    {
        rootObjects.Clear();

        // Find all GameObjects with Bakery light components
        var allObjects = FindObjectsOfType<GameObject>();
        HashSet<GameObject> objectsWithBakeryLights = new HashSet<GameObject>();

        foreach (var obj in allObjects)
        {
            if (HasBakeryLightComponent(obj))
            {
                // Add this object and all its parents to the set
                Transform current = obj.transform;
                while (current != null)
                {
                    objectsWithBakeryLights.Add(current.gameObject);
                    current = current.parent;
                }
            }
        }

        // Find root objects (objects with Bakery lights that have no parent or whose parent doesn't have Bakery lights)
        foreach (var obj in objectsWithBakeryLights)
        {
            if (obj.transform.parent == null || !objectsWithBakeryLights.Contains(obj.transform.parent.gameObject))
            {
                rootObjects.Add(obj);
            }
        }

        // Sort by hierarchy order
        rootObjects = rootObjects.OrderBy(o => o.transform.GetSiblingIndex()).ToList();

        // --- Build VRCLightVolumes.LightVolume roots for right column ---
        lightVolumeRootObjects.Clear();
        HashSet<GameObject> objectsWithLightVolume = new HashSet<GameObject>();
        foreach (var obj in allObjects)
        {
            if (HasLightVolumeComponent(obj))
            {
                Transform current = obj.transform;
                while (current != null)
                {
                    objectsWithLightVolume.Add(current.gameObject);
                    current = current.parent;
                }
            }
        }

        foreach (var obj in objectsWithLightVolume)
        {
            if (obj.transform.parent == null || !objectsWithLightVolume.Contains(obj.transform.parent.gameObject))
            {
                lightVolumeRootObjects.Add(obj);
            }
        }

        lightVolumeRootObjects = lightVolumeRootObjects.OrderBy(o => o.transform.GetSiblingIndex()).ToList();
    }

    private void DrawHierarchyNode(GameObject obj, int indentLevel)
    {
        if (obj == null) return;

        // Check if this object or any child has Bakery lights
        bool hasBakeryLights = HasBakeryLightInHierarchy(obj);
        
        if (!hasBakeryLights)
        {
            return;
        }

        bool hasChildren = obj.transform.childCount > 0 && HasBakeryLightInChildHierarchy(obj);

        // Draw row using explicit rects to avoid any unintended centering.
        Rect rowRect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);

        float x = rowRect.x + (indentLevel * 15f);
        float y = rowRect.y;
        float h = rowRect.height;

        const float toggleWidth = 16f;
        const float foldoutWidth = 16f;
        const float gap = 2f;

        // Checkbox for enabling/disabling Bakery lights
        bool currentState = AreAllBakeryLightsEnabled(obj);
        Rect toggleRect = new Rect(x, y, toggleWidth, h);
        bool newState = EditorGUI.Toggle(toggleRect, currentState);
        if (newState != currentState)
        {
            SetBakeryLightsEnabled(obj, newState);
        }

        // Foldout for children
        Rect foldoutRect = new Rect(x + toggleWidth + gap, y, foldoutWidth, h);
        if (hasChildren)
        {
            if (!foldoutStates.ContainsKey(obj))
                foldoutStates[obj] = true;

            foldoutStates[obj] = EditorGUI.Foldout(foldoutRect, foldoutStates[obj], GUIContent.none, true);
        }

        // Object name (always left-aligned)
        float labelX = x + toggleWidth + gap + foldoutWidth + gap;
        Rect labelRect = new Rect(labelX, y, rowRect.xMax - labelX, h);
        GUIContent content = new GUIContent(obj.name, GetBakeryLightInfo(obj));
        GUIStyle leftAlignedLabel = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleLeft };

        EditorGUI.LabelField(labelRect, content, leftAlignedLabel);
        if (Event.current.type == EventType.MouseDown && labelRect.Contains(Event.current.mousePosition))
        {
            Selection.activeGameObject = obj;
            EditorGUIUtility.PingObject(obj);
            Event.current.Use();
        }

        // Draw children
        if (hasChildren && foldoutStates.ContainsKey(obj) && foldoutStates[obj])
        {
            for (int i = 0; i < obj.transform.childCount; i++)
            {
                GameObject child = obj.transform.GetChild(i).gameObject;
                if (HasBakeryLightInHierarchy(child))
                {
                    DrawHierarchyNode(child, indentLevel + 1);
                }
            }
        }
    }

    private bool HasBakeryLightComponent(GameObject obj)
    {
        // Check for common Bakery light component types
        return obj.GetComponent("BakeryPointLight") != null ||
               obj.GetComponent("BakeryDirectLight") != null ||
               obj.GetComponent("BakerySkyLight") != null ||
               obj.GetComponent("BakeryLightMesh") != null;
    }

    private bool HasBakeryLightInHierarchy(GameObject obj)
    {
        if (HasBakeryLightComponent(obj))
            return true;

        foreach (Transform child in obj.transform)
        {
            if (HasBakeryLightInHierarchy(child.gameObject))
                return true;
        }

        return false;
    }

    private bool HasBakeryLightInChildHierarchy(GameObject obj)
    {
        foreach (Transform child in obj.transform)
        {
            if (HasBakeryLightInHierarchy(child.gameObject))
                return true;
        }
        return false;
    }

    private bool AreAllBakeryLightsEnabled(GameObject obj)
    {
        bool hasAnyLights = false;
        bool allEnabled = true;

        // Check this object
        CheckBakeryLightsState(obj, ref hasAnyLights, ref allEnabled);

        // Check all children recursively
        foreach (Transform child in obj.transform)
        {
            CheckBakeryLightsStateRecursive(child.gameObject, ref hasAnyLights, ref allEnabled);
        }

        return hasAnyLights && allEnabled;
    }

    private void CheckBakeryLightsStateRecursive(GameObject obj, ref bool hasAnyLights, ref bool allEnabled)
    {
        CheckBakeryLightsState(obj, ref hasAnyLights, ref allEnabled);

        foreach (Transform child in obj.transform)
        {
            CheckBakeryLightsStateRecursive(child.gameObject, ref hasAnyLights, ref allEnabled);
        }
    }

    private void CheckBakeryLightsState(GameObject obj, ref bool hasAnyLights, ref bool allEnabled)
    {
        // Unity Light
        var unityLight = obj.GetComponent<Light>();
        if (unityLight != null)
        {
            hasAnyLights = true;
            if (!unityLight.enabled)
                allEnabled = false;
        }

        var components = new Component[]
        {
            obj.GetComponent("BakeryPointLight"),
            obj.GetComponent("BakeryDirectLight"),
            obj.GetComponent("BakerySkyLight"),
            obj.GetComponent("BakeryLightMesh")
        };

        foreach (var comp in components)
        {
            if (comp != null)
            {
                hasAnyLights = true;
                var enabledProp = comp.GetType().GetProperty("enabled");
                if (enabledProp != null && !(bool)enabledProp.GetValue(comp, null))
                {
                    allEnabled = false;
                }
            }
        }
    }

    private void SetBakeryLightsEnabled(GameObject obj, bool enabled)
    {
        // Set for this object
        SetBakeryLightsEnabledOnObject(obj, enabled);

        // Set for all children recursively
        foreach (Transform child in obj.transform)
        {
            SetBakeryLightsEnabledRecursive(child.gameObject, enabled);
        }
    }

    private void SetBakeryLightsEnabledRecursive(GameObject obj, bool enabled)
    {
        SetBakeryLightsEnabledOnObject(obj, enabled);

        foreach (Transform child in obj.transform)
        {
            SetBakeryLightsEnabledRecursive(child.gameObject, enabled);
        }
    }

    private void SetBakeryLightsEnabledOnObject(GameObject obj, bool enabled)
    {
        // Unity Light
        var unityLight = obj.GetComponent<Light>();
        if (unityLight != null)
        {
            Undo.RecordObject(unityLight, "Toggle Lights");
            unityLight.enabled = enabled;
            EditorUtility.SetDirty(unityLight);
        }

        var componentTypes = new string[]
        {
            "BakeryPointLight",
            "BakeryDirectLight",
            "BakerySkyLight",
            "BakeryLightMesh"
        };

        foreach (var typeName in componentTypes)
        {
            var comp = obj.GetComponent(typeName);
            if (comp != null)
            {
                var enabledProp = comp.GetType().GetProperty("enabled");
                if (enabledProp != null)
                {
                    Undo.RecordObject(comp, "Toggle Lights");
                    enabledProp.SetValue(comp, enabled, null);
                    EditorUtility.SetDirty(comp);
                }
            }
        }
    }

    // ----------------------- VRCLightVolumes.LightVolume helpers & drawer -----------------------

    private bool HasLightVolumeComponent(GameObject obj)
    {
        return obj.GetComponent("LightVolume") != null;
    }

    private bool HasLightVolumeInHierarchy(GameObject obj)
    {
        if (HasLightVolumeComponent(obj))
            return true;

        foreach (Transform child in obj.transform)
        {
            if (HasLightVolumeInHierarchy(child.gameObject))
                return true;
        }

        return false;
    }

    private bool HasLightVolumeInChildHierarchy(GameObject obj)
    {
        foreach (Transform child in obj.transform)
        {
            if (HasLightVolumeInHierarchy(child.gameObject))
                return true;
        }
        return false;
    }

    private bool AreAllLightVolumesBakeTrue(GameObject obj)
    {
        bool hasAny = false;
        bool allBakeTrue = true;

        CheckLightVolumeBakeState(obj, ref hasAny, ref allBakeTrue);

        foreach (Transform child in obj.transform)
        {
            CheckLightVolumeBakeStateRecursive(child.gameObject, ref hasAny, ref allBakeTrue);
        }

        return hasAny && allBakeTrue;
    }

    private void CheckLightVolumeBakeStateRecursive(GameObject obj, ref bool hasAny, ref bool allBakeTrue)
    {
        CheckLightVolumeBakeState(obj, ref hasAny, ref allBakeTrue);

        foreach (Transform child in obj.transform)
        {
            CheckLightVolumeBakeStateRecursive(child.gameObject, ref hasAny, ref allBakeTrue);
        }
    }

    private void CheckLightVolumeBakeState(GameObject obj, ref bool hasAny, ref bool allBakeTrue)
    {
        var comp = obj.GetComponent("LightVolume");
        if (comp != null)
        {
            hasAny = true;
            var bakeField = comp.GetType().GetField("Bake");
            if (bakeField != null && !(bool)bakeField.GetValue(comp))
            {
                allBakeTrue = false;
            }
        }
    }

    private void SetLightVolumeBakeOnObject(GameObject obj, bool bake)
    {
        var comp = obj.GetComponent("LightVolume");
        if (comp != null)
        {
            var bakeField = comp.GetType().GetField("Bake");
            if (bakeField != null)
            {
                Undo.RecordObject(comp, "Toggle LightVolume Bake");
                bakeField.SetValue(comp, bake);
                EditorUtility.SetDirty(comp);
            }
        }
    }

    private void SetLightVolumeBakeRecursive(GameObject obj, bool bake)
    {
        SetLightVolumeBakeOnObject(obj, bake);

        foreach (Transform child in obj.transform)
        {
            SetLightVolumeBakeRecursive(child.gameObject, bake);
        }
    }

    private string GetLightVolumeInfo(GameObject obj)
    {
        if (obj.GetComponent("LightVolume") != null)
            return "LightVolume";
        return "";
    }

    private void DrawLightVolumeHierarchyNode(GameObject obj, int indentLevel)
    {
        if (obj == null) return;

        // Check if this object or any child has LightVolume
        bool hasLV = HasLightVolumeInHierarchy(obj);
        if (!hasLV) return;

        bool hasChildren = obj.transform.childCount > 0 && HasLightVolumeInChildHierarchy(obj);

        Rect rowRect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);

        float x = rowRect.x + (indentLevel * 15f);
        float y = rowRect.y;
        float h = rowRect.height;

        const float toggleWidth = 16f;
        const float foldoutWidth = 16f;
        const float gap = 2f;

        // Checkbox represents LightVolume.Bake
        bool currentState = AreAllLightVolumesBakeTrue(obj);
        Rect toggleRect = new Rect(x, y, toggleWidth, h);
        bool newState = EditorGUI.Toggle(toggleRect, currentState);
        if (newState != currentState)
        {
            SetLightVolumeBakeRecursive(obj, newState);
        }

        // Foldout for children (shared foldoutStates keeps both columns' foldouts in sync)
        Rect foldoutRect = new Rect(x + toggleWidth + gap, y, foldoutWidth, h);
        if (hasChildren)
        {
            if (!foldoutStates.ContainsKey(obj))
                foldoutStates[obj] = true;

            foldoutStates[obj] = EditorGUI.Foldout(foldoutRect, foldoutStates[obj], GUIContent.none, true);
        }

        // Object name
        float labelX = x + toggleWidth + gap + foldoutWidth + gap;
        Rect labelRect = new Rect(labelX, y, rowRect.xMax - labelX, h);
        GUIContent content = new GUIContent(obj.name, GetLightVolumeInfo(obj));
        GUIStyle leftAlignedLabel = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleLeft };

        EditorGUI.LabelField(labelRect, content, leftAlignedLabel);
        if (Event.current.type == EventType.MouseDown && labelRect.Contains(Event.current.mousePosition))
        {
            Selection.activeGameObject = obj;
            EditorGUIUtility.PingObject(obj);
            Event.current.Use();
        }

        // Draw children
        if (hasChildren && foldoutStates.ContainsKey(obj) && foldoutStates[obj])
        {
            for (int i = 0; i < obj.transform.childCount; i++)
            {
                GameObject child = obj.transform.GetChild(i).gameObject;
                if (HasLightVolumeInHierarchy(child))
                {
                    DrawLightVolumeHierarchyNode(child, indentLevel + 1);
                }
            }
        }
    }

    private string GetBakeryLightInfo(GameObject obj)
    {
        List<string> lightTypes = new List<string>();

        if (obj.GetComponent("BakeryPointLight") != null)
            lightTypes.Add("Point");
        if (obj.GetComponent("BakeryDirectLight") != null)
            lightTypes.Add("Direct");
        if (obj.GetComponent("BakerySkyLight") != null)
            lightTypes.Add("Sky");
        if (obj.GetComponent("BakeryLightMesh") != null)
            lightTypes.Add("Mesh");

        if (lightTypes.Count > 0)
            return "Bakery: " + string.Join(", ", lightTypes.ToArray());

        return "";
    }
}
}