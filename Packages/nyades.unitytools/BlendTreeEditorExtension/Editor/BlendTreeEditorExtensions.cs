using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Nyades.UnityTools
{
    public static class BlendTreeEditorExtensions
    {
        private sealed class BlendTreeSnapshot
        {
            public string Name;
            public BlendTreeType BlendType;
            public string BlendParameter;
            public string BlendParameterY;
            public bool UseAutomaticThresholds;
            public float MinThreshold;
            public float MaxThreshold;
            public ChildSnapshot[] Children;
        }

        private sealed class ChildSnapshot
        {
            public string DirectBlendParameter;
            public bool Mirror;
            public Vector2 Position;
            public float Threshold;
            public float TimeScale;
            public float CycleOffset;
            public Motion Motion;
            public BlendTreeSnapshot SubTree;
        }

        private static BlendTree copiedBlendTree;
        private static BlendTreeSnapshot copiedSnapshot;

        [MenuItem("CONTEXT/BlendTree/Copy Blend Tree Data")]
        private static void CopyBlendTree(MenuCommand command)
        {
            BlendTree source = command.context as BlendTree ?? Selection.activeObject as BlendTree;
            if (source != null)
                CopyFrom(source);
        }

        [MenuItem("CONTEXT/BlendTree/Paste Blend Tree Data")]
        private static void PasteBlendTree(MenuCommand command)
        {
            PerformPaste(command, false);
        }

        [MenuItem("CONTEXT/BlendTree/Add Blend Tree Data")]
        private static void AddBlendTree(MenuCommand command)
        {
            PerformPaste(command, true);
        }

        [MenuItem("CONTEXT/BlendTree/Paste Blend Tree Data", true)]
        [MenuItem("CONTEXT/BlendTree/Add Blend Tree Data", true)]
        private static bool ValidateClipboard() => copiedSnapshot != null || copiedBlendTree != null;

        internal static void CopyFrom(BlendTree source)
        {
            if (source == null)
                return;
            copiedBlendTree = source;
            copiedSnapshot = CaptureSnapshot(source, new HashSet<BlendTree>());
        }

        private static void PerformPaste(MenuCommand command, bool append)
        {
            BlendTree target = command.context as BlendTree ?? Selection.activeObject as BlendTree;
            if (target == null)
                return;

            // Refresh snapshot if the original source still exists; fall back to stored snapshot if it was deleted.
            BlendTreeSnapshot snapshot = copiedBlendTree != null
                ? CaptureSnapshot(copiedBlendTree, new HashSet<BlendTree>())
                : copiedSnapshot;

            if (snapshot == null)
                return;

            ApplySnapshot(target, snapshot, append);
        }

        internal static void ApplySnapshot(BlendTree target, bool append)
        {
            if (target == null)
                return;

            BlendTreeSnapshot snapshot = copiedBlendTree != null
                ? CaptureSnapshot(copiedBlendTree, new HashSet<BlendTree>())
                : copiedSnapshot;

            if (snapshot == null)
                return;

            ApplySnapshot(target, snapshot, append);
        }

        private static void ApplySnapshot(BlendTree target, BlendTreeSnapshot snapshot, bool append)
        {
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(append ? "Add Blend Tree Data" : "Paste Blend Tree Data");

            string assetPath = AssetDatabase.GetAssetPath(target);
            List<BlendTree> oldSubTrees = null;
            if (!append)
            {
                oldSubTrees = new List<BlendTree>();
                CollectChildSubTrees(target, oldSubTrees, new HashSet<BlendTree> { target });
            }

            Undo.RecordObject(target, append ? "Add Blend Tree Data" : "Paste Blend Tree Data");

            bool modifiedAssets = false;
            ChildMotion[] processedNewChildren = InstantiateChildren(assetPath, snapshot.Children, ref modifiedAssets);

            if (append)
            {
                var combined = new List<ChildMotion>(target.children);
                combined.AddRange(processedNewChildren);
                target.children = combined.ToArray();
            }
            else
            {
                target.blendType = snapshot.BlendType;
                target.blendParameter = snapshot.BlendParameter;
                target.blendParameterY = snapshot.BlendParameterY;
                target.useAutomaticThresholds = snapshot.UseAutomaticThresholds;
                target.children = processedNewChildren;

                if (!target.useAutomaticThresholds)
                {
                    target.minThreshold = snapshot.MinThreshold;
                    target.maxThreshold = snapshot.MaxThreshold;
                }

                // Destroy old nested sub-trees that belonged to this same asset to avoid permanent orphan leaks.
                if (oldSubTrees != null)
                {
                    for (int i = oldSubTrees.Count - 1; i >= 0; i--)
                    {
                        BlendTree oldSub = oldSubTrees[i];
                        if (oldSub == null)
                            continue;
                        if (!string.IsNullOrEmpty(assetPath) && AssetDatabase.GetAssetPath(oldSub) == assetPath)
                        {
                            Undo.DestroyObjectImmediate(oldSub);
                            modifiedAssets = true;
                        }
                    }
                }
            }

            EditorUtility.SetDirty(target);
            Undo.CollapseUndoOperations(undoGroup);

            if (modifiedAssets && !string.IsNullOrEmpty(assetPath))
                AssetDatabase.SaveAssets();
        }

        private static BlendTreeSnapshot CaptureSnapshot(BlendTree source, HashSet<BlendTree> visiting)
        {
            if (source == null || !visiting.Add(source))
                return null;

            try
            {
                ChildMotion[] children = source.children;
                var childSnapshots = new List<ChildSnapshot>(children.Length);

                for (int i = 0; i < children.Length; i++)
                {
                    ChildMotion sChild = children[i];
                    var snap = new ChildSnapshot
                    {
                        DirectBlendParameter = sChild.directBlendParameter,
                        Mirror = sChild.mirror,
                        Position = sChild.position,
                        Threshold = sChild.threshold,
                        TimeScale = sChild.timeScale,
                        CycleOffset = sChild.cycleOffset
                    };

                    if (sChild.motion is BlendTree sSubTree)
                        snap.SubTree = CaptureSnapshot(sSubTree, visiting);
                    else
                        snap.Motion = sChild.motion;

                    childSnapshots.Add(snap);
                }

                return new BlendTreeSnapshot
                {
                    Name = source.name,
                    BlendType = source.blendType,
                    BlendParameter = source.blendParameter,
                    BlendParameterY = source.blendParameterY,
                    UseAutomaticThresholds = source.useAutomaticThresholds,
                    MinThreshold = source.minThreshold,
                    MaxThreshold = source.maxThreshold,
                    Children = childSnapshots.ToArray()
                };
            }
            finally
            {
                visiting.Remove(source);
            }
        }

        private static ChildMotion[] InstantiateChildren(string assetPath, ChildSnapshot[] sourceChildren, ref bool modifiedAssets)
        {
            var result = new ChildMotion[sourceChildren.Length];

            for (int i = 0; i < sourceChildren.Length; i++)
            {
                ChildSnapshot sChild = sourceChildren[i];
                var nChild = new ChildMotion
                {
                    directBlendParameter = sChild.DirectBlendParameter,
                    mirror = sChild.Mirror,
                    position = sChild.Position,
                    threshold = sChild.Threshold,
                    timeScale = sChild.TimeScale,
                    cycleOffset = sChild.CycleOffset
                };

                if (sChild.SubTree != null)
                {
                    var nSubTree = new BlendTree
                    {
                        name = sChild.SubTree.Name,
                        hideFlags = HideFlags.HideInHierarchy
                    };
                    Undo.RegisterCreatedObjectUndo(nSubTree, "Create Nested Blend Tree");

                    if (!string.IsNullOrEmpty(assetPath))
                    {
                        AssetDatabase.AddObjectToAsset(nSubTree, assetPath);
                        modifiedAssets = true;
                    }

                    nSubTree.blendType = sChild.SubTree.BlendType;
                    nSubTree.blendParameter = sChild.SubTree.BlendParameter;
                    nSubTree.blendParameterY = sChild.SubTree.BlendParameterY;
                    nSubTree.useAutomaticThresholds = sChild.SubTree.UseAutomaticThresholds;
                    nSubTree.children = InstantiateChildren(assetPath, sChild.SubTree.Children, ref modifiedAssets);

                    if (!nSubTree.useAutomaticThresholds)
                    {
                        nSubTree.minThreshold = sChild.SubTree.MinThreshold;
                        nSubTree.maxThreshold = sChild.SubTree.MaxThreshold;
                    }

                    nChild.motion = nSubTree;
                }
                else
                {
                    nChild.motion = sChild.Motion;
                }

                result[i] = nChild;
            }

            return result;
        }

        private static void CollectChildSubTrees(BlendTree tree, List<BlendTree> found, HashSet<BlendTree> visited)
        {
            if (tree == null)
                return;

            ChildMotion[] children = tree.children;
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].motion is BlendTree sub && visited.Add(sub))
                {
                    found.Add(sub);
                    CollectChildSubTrees(sub, found, visited);
                }
            }
        }
    }
}
