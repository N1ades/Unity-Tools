using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using System.Collections.Generic;

namespace Nyades.UnityTools
{
    public class BlendTreeEditorExtensions
{
    private static BlendTree copiedBlendTree;

    // --- COPY ---
    // [MenuItem("Assets/Copy Blend Tree Data")]
    [MenuItem("CONTEXT/BlendTree/Copy Blend Tree Data")]
    private static void CopyBlendTree(MenuCommand command)
    {
        BlendTree source = command.context as BlendTree ?? Selection.activeObject as BlendTree;
        if (source != null)
        {
            copiedBlendTree = source;
            // Debug.Log($"[BlendTree] Data copied from '{source.name}'.");
        }
    }

    // --- PASTE (Replace) ---
    // [MenuItem("Assets/Paste Blend Tree Data")]
    [MenuItem("CONTEXT/BlendTree/Paste Blend Tree Data")]
    private static void PasteBlendTree(MenuCommand command)
    {
        PerformPaste(command, false);
    }

    // --- ADD (Append) ---
    // [MenuItem("Assets/Add Blend Tree Data")]
    [MenuItem("CONTEXT/BlendTree/Add Blend Tree Data")]
    private static void AddBlendTree(MenuCommand command)
    {
        PerformPaste(command, true);
    }

    // --- VALIDATION ---
    [MenuItem("CONTEXT/BlendTree/Paste Blend Tree Data", true)]
    [MenuItem("CONTEXT/BlendTree/Add Blend Tree Data", true)]
    private static bool ValidateClipboard() => copiedBlendTree != null;

    private static void PerformPaste(MenuCommand command, bool append)
    {
        BlendTree target = command.context as BlendTree ?? Selection.activeObject as BlendTree;
        if (target == null || copiedBlendTree == null) return;

        Undo.RecordObject(target, append ? "Add Blend Tree Data" : "Paste Blend Tree Data");

        ChildMotion[] processedNewChildren = ProcessSourceChildren(target, copiedBlendTree);

        if (append)
        {
            List<ChildMotion> combined = new List<ChildMotion>(target.children);
            combined.AddRange(processedNewChildren);
            target.children = combined.ToArray();
            // Debug.Log($"[BlendTree] Added {processedNewChildren.Length} elements to '{target.name}'.");
        }
        else
        {
            target.blendType = copiedBlendTree.blendType;
            target.blendParameter = copiedBlendTree.blendParameter;
            target.blendParameterY = copiedBlendTree.blendParameterY;
            target.useAutomaticThresholds = copiedBlendTree.useAutomaticThresholds;

            if (!target.useAutomaticThresholds)
            {
                target.minThreshold = copiedBlendTree.minThreshold;
                target.maxThreshold = copiedBlendTree.maxThreshold;
            }

            target.children = processedNewChildren;

            // Debug.Log($"[BlendTree] Data in '{target.name}' fully replaced.");
        }

        EditorUtility.SetDirty(target);
    }

    private static ChildMotion[] ProcessSourceChildren(BlendTree target, BlendTree source)
    {
        ChildMotion[] sourceChildren = source.children;
        ChildMotion[] result = new ChildMotion[sourceChildren.Length];

        for (int i = 0; i < sourceChildren.Length; i++)
        {
            ChildMotion sChild = sourceChildren[i];
            ChildMotion nChild = new ChildMotion
            {
                directBlendParameter = sChild.directBlendParameter,
                mirror = sChild.mirror,
                position = sChild.position,
                threshold = sChild.threshold,
                timeScale = sChild.timeScale,
                cycleOffset = sChild.cycleOffset
            };

            if (sChild.motion is BlendTree sSubTree)
            {
                BlendTree nSubTree = new BlendTree { name = sSubTree.name, hideFlags = HideFlags.HideInHierarchy };
                
                if (AssetDatabase.GetAssetPath(target) != "")
                    AssetDatabase.AddObjectToAsset(nSubTree, target);
                
                nSubTree.blendType = sSubTree.blendType;
                nSubTree.blendParameter = sSubTree.blendParameter;
                nSubTree.blendParameterY = sSubTree.blendParameterY;
                nSubTree.useAutomaticThresholds = sSubTree.useAutomaticThresholds;

                if (!nSubTree.useAutomaticThresholds)
                {
                    nSubTree.minThreshold = sSubTree.minThreshold;
                    nSubTree.maxThreshold = sSubTree.maxThreshold;
                }

                nSubTree.children = ProcessSourceChildren(nSubTree, sSubTree);

                nChild.motion = nSubTree;
            }
            else
            {
                nChild.motion = sChild.motion;
            }
            result[i] = nChild;
        }
        return result;
    }
}
}