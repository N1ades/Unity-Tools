using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Nyades.UnityTools
{
    [CustomEditor(typeof(ArrayModifier))]
    public class ArrayModifierEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var modifier = (ArrayModifier)target;

            if (modifier.HasInvalidSourceHierarchy())
            {
                EditorGUILayout.HelpBox(
                    "Source Prefab cannot be this GameObject or an ancestor of it.",
                    MessageType.Error);
            }

            EditorGUILayout.Space();

            using (new EditorGUI.DisabledScope(EditorUtility.IsPersistent(modifier) || modifier.HasInvalidSourceHierarchy()))
            {
                if (GUILayout.Button("Generate Array"))
                {
                    modifier.GenerateArray();
                    MarkSceneDirty(modifier);
                }

                if (GUILayout.Button("Clear Array"))
                {
                    modifier.ClearArray();
                    MarkSceneDirty(modifier);
                }
            }
        }

        private static void MarkSceneDirty(ArrayModifier modifier)
        {
            if (!Application.isPlaying && modifier.gameObject.scene.IsValid())
                EditorSceneManager.MarkSceneDirty(modifier.gameObject.scene);
        }
    }
}
