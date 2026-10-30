using System.Collections.Generic;
using System.Linq;
using DetectiveRajappan.PivotEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DetectiveRajappan.PivotEditor.Editor
{
    internal static class PivotWrapperUtility
    {
        private const string CreateUndoName = "Create Pivot Handle";
        private const string RestoreUndoName = "Remove Pivot Handle";

        internal static bool TryCreateWrapper(GameObject original, out PivotRootMarker marker, out string error)
        {
            marker = null;
            error = null;

            if (!CanEdit(original, out error))
                return false;

            if (original.TryGetComponent(out PivotRootMarker existing))
            {
                marker = existing;
                return true;
            }

            var originalTransform = original.transform;
            var oldParent = originalTransform.parent;
            var oldSiblingIndex = originalTransform.GetSiblingIndex();
            var oldLocalPosition = originalTransform.localPosition;
            var oldLocalRotation = originalTransform.localRotation;
            var oldLocalScale = originalTransform.localScale;

            Undo.IncrementCurrentGroup();
            var undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(CreateUndoName);

            var wrapper = new GameObject($"[Pivot] {original.name}");
            Undo.RegisterCreatedObjectUndo(wrapper, CreateUndoName);

            if (oldParent != null)
            {
                Undo.SetTransformParent(wrapper.transform, oldParent, CreateUndoName);
            }
            else if (wrapper.scene != original.scene)
            {
                Undo.MoveGameObjectToScene(wrapper, original.scene, CreateUndoName);
            }

            Undo.RecordObject(wrapper.transform, CreateUndoName);
            wrapper.transform.localPosition = oldLocalPosition;
            wrapper.transform.localRotation = oldLocalRotation;
            wrapper.transform.localScale = oldLocalScale;
            Undo.SetSiblingIndex(wrapper.transform, oldSiblingIndex, CreateUndoName);

            var newMarker = Undo.AddComponent<PivotRootMarker>(wrapper);
            Undo.RecordObject(newMarker, CreateUndoName);
            newMarker.Initialize(originalTransform);

            Undo.SetTransformParent(originalTransform, wrapper.transform, CreateUndoName);
            Undo.RecordObject(originalTransform, CreateUndoName);
            originalTransform.localPosition = Vector3.zero;
            originalTransform.localRotation = Quaternion.identity;
            originalTransform.localScale = Vector3.one;

            RecordPrefabOverrides(wrapper.transform, originalTransform, newMarker);

            Undo.CollapseUndoOperations(undoGroup);
            marker = newMarker;
            return true;
        }

        internal static bool TryRestoreWrapper(PivotRootMarker marker, out string error)
        {
            error = null;
            if (marker == null || marker.ContentRoot == null)
            {
                error = "The selected pivot handle has no content object. It may have been edited or damaged.";
                return false;
            }

            var wrapper = marker.transform;
            var content = marker.ContentRoot;
            if (content.parent != wrapper)
            {
                error = "The pivot handle's content must remain its direct child to restore it safely.";
                return false;
            }

            if (!CanEdit(wrapper.gameObject, out error))
                return false;

            var parent = wrapper.parent;
            var siblingIndex = wrapper.GetSiblingIndex();
            var restoredLocalPosition = wrapper.localPosition +
                                        wrapper.localRotation * Vector3.Scale(wrapper.localScale, content.localPosition);
            var restoredLocalRotation = wrapper.localRotation * content.localRotation;
            var restoredLocalScale = Vector3.Scale(wrapper.localScale, content.localScale);

            Undo.IncrementCurrentGroup();
            var undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(RestoreUndoName);

            for (var childIndex = wrapper.childCount - 1; childIndex >= 0; childIndex--)
            {
                var wrapperChild = wrapper.GetChild(childIndex);
                if (wrapperChild == content)
                    continue;

                Undo.SetTransformParent(wrapperChild, content, RestoreUndoName);
                RecordPrefabOverrides(wrapperChild);
            }

            Undo.SetTransformParent(content, parent, RestoreUndoName);
            Undo.RecordObject(content, RestoreUndoName);
            content.localPosition = restoredLocalPosition;
            content.localRotation = restoredLocalRotation;
            content.localScale = restoredLocalScale;
            Undo.SetSiblingIndex(content, siblingIndex, RestoreUndoName);
            RecordPrefabOverrides(content);
            Undo.DestroyObjectImmediate(wrapper.gameObject);

            Undo.CollapseUndoOperations(undoGroup);
            return true;
        }

        internal static void ApplyWorldDelta(PivotRootMarker marker, Vector3 worldDelta)
        {
            if (marker == null || marker.ContentRoot == null || worldDelta.sqrMagnitude == 0f)
                return;

            var wrapper = marker.transform;
            var localDelta = wrapper.InverseTransformVector(worldDelta);
            wrapper.position += worldDelta;
            for (var childIndex = 0; childIndex < wrapper.childCount; childIndex++)
            {
                var wrapperChild = wrapper.GetChild(childIndex);
                wrapperChild.localPosition -= localDelta;
                RecordPrefabOverrides(wrapperChild);
            }
            RecordPrefabOverrides(wrapper, marker.ContentRoot, marker);
        }

        internal static List<PivotRootMarker> GetSelectedTopLevelMarkers()
        {
            return GetTopLevelTransforms(Selection.transforms)
                .Select(transform => transform.GetComponent<PivotRootMarker>())
                .Where(marker => marker != null)
                .ToList();
        }

        internal static List<GameObject> GetTopLevelSelectedObjects()
        {
            return GetTopLevelTransforms(Selection.transforms)
                .Select(transform => transform.gameObject)
                .ToList();
        }

        private static IEnumerable<Transform> GetTopLevelTransforms(IEnumerable<Transform> source)
        {
            var selected = source.Where(transform => transform != null).Distinct().ToList();
            var selectedSet = new HashSet<Transform>(selected);

            foreach (var transform in selected)
            {
                var hasSelectedAncestor = false;
                for (var ancestor = transform.parent; ancestor != null; ancestor = ancestor.parent)
                {
                    if (!selectedSet.Contains(ancestor))
                        continue;
                    hasSelectedAncestor = true;
                    break;
                }

                if (!hasSelectedAncestor)
                    yield return transform;
            }
        }

        private static bool CanEdit(GameObject gameObject, out string error)
        {
            if (gameObject == null)
            {
                error = "Select a GameObject in the Hierarchy first.";
                return false;
            }

            if (EditorUtility.IsPersistent(gameObject) || PrefabUtility.IsPartOfPrefabAsset(gameObject))
            {
                error = "Pivot handles can be added to scene objects and prefab instances, not prefab assets.";
                return false;
            }

            if (PrefabStageUtility.GetPrefabStage(gameObject) != null)
            {
                error = "Open prefab assets are kept unchanged. Add a pivot handle to a prefab instance in a scene instead.";
                return false;
            }

            var prefabRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(gameObject);
            if (prefabRoot != null && prefabRoot != gameObject)
            {
                error = "To preserve the prefab connection safely, select the prefab instance root. Objects inside a prefab instance cannot be wrapped directly.";
                return false;
            }

            if (!gameObject.scene.IsValid() || !gameObject.scene.isLoaded)
            {
                error = "Select an object in a loaded scene.";
                return false;
            }

            error = null;
            return true;
        }

        private static void RecordPrefabOverrides(params Object[] objects)
        {
            foreach (var target in objects)
            {
                if (target != null && PrefabUtility.IsPartOfPrefabInstance(target))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            }
        }
    }
}
