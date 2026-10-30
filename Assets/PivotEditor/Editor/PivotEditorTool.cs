using System.Collections.Generic;
using DetectiveRajappan.PivotEditor;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

namespace DetectiveRajappan.PivotEditor.Editor
{
    [EditorTool("Pivot Editor")]
    public sealed class PivotEditorTool : EditorTool
    {
        private const string UndoName = "Move Pivot";
        private List<PivotRootMarker> dragMarkers;
        private int dragUndoGroup = -1;
        private int previousHotControl;

        public override GUIContent toolbarIcon => new GUIContent(
            EditorGUIUtility.IconContent("MoveTool").image,
            "Pivot Editor: move the pivot while keeping the object in place");

        public override void OnToolGUI(EditorWindow window)
        {
            if (!(window is SceneView))
                return;

            var markers = PivotWrapperUtility.GetSelectedTopLevelMarkers();
            var selectedCount = PivotWrapperUtility.GetTopLevelSelectedObjects().Count;
            if (markers.Count == 0 || markers.Count != selectedCount)
            {
                DrawSceneHint("Create a Pivot Handle from Tools > Pivot Editor, then move it here.");
                ResetDragIfReleased();
                return;
            }

            if (markers.Exists(marker => marker.ContentRoot == null || marker.ContentRoot.parent != marker.transform))
            {
                DrawSceneHint("This Pivot Handle's content was changed. Restore or repair its hierarchy first.");
                ResetDragIfReleased();
                return;
            }

            var center = Vector3.zero;
            foreach (var marker in markers)
                center += marker.transform.position;
            center /= markers.Count;

            EditorGUI.BeginChangeCheck();
            var movedCenter = Handles.PositionHandle(center, Tools.handleRotation);
            var changed = EditorGUI.EndChangeCheck();

            var hotControl = GUIUtility.hotControl;
            var hadHotControl = previousHotControl != 0;

            if (changed)
            {
                var delta = movedCenter - center;
                if (delta.sqrMagnitude > 0f && dragUndoGroup < 0)
                    BeginDrag(markers);

                var targets = dragMarkers ?? markers;
                foreach (var marker in targets)
                    PivotWrapperUtility.ApplyWorldDelta(marker, delta);

                SceneView.RepaintAll();
            }

            previousHotControl = hotControl;
            if (Event.current.type == EventType.MouseUp || hotControl == 0 && hadHotControl)
                EndDrag();
        }

        public override void OnWillBeDeactivated()
        {
            EndDrag();
            base.OnWillBeDeactivated();
        }

        private void BeginDrag(List<PivotRootMarker> markers)
        {
            if (dragUndoGroup >= 0)
                return;

            dragMarkers = new List<PivotRootMarker>(markers);
            var objectsToRecord = new List<Object>();
            foreach (var marker in dragMarkers)
            {
                if (marker == null || marker.ContentRoot == null)
                    continue;
                objectsToRecord.Add(marker.transform);
                for (var childIndex = 0; childIndex < marker.transform.childCount; childIndex++)
                    objectsToRecord.Add(marker.transform.GetChild(childIndex));
            }

            if (objectsToRecord.Count == 0)
                return;

            Undo.IncrementCurrentGroup();
            dragUndoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            Undo.RegisterCompleteObjectUndo(objectsToRecord.ToArray(), UndoName);
        }

        private void EndDrag()
        {
            if (dragUndoGroup >= 0)
            {
                Undo.CollapseUndoOperations(dragUndoGroup);
                dragUndoGroup = -1;
            }

            dragMarkers = null;
            previousHotControl = 0;
        }

        private void ResetDragIfReleased()
        {
            if (Event.current.type == EventType.MouseUp || GUIUtility.hotControl == 0)
                EndDrag();
        }

        private static void DrawSceneHint(string message)
        {
            Handles.BeginGUI();
            GUILayout.BeginArea(new Rect(12, 12, 380, 42), EditorStyles.helpBox);
            GUILayout.Label(message, EditorStyles.wordWrappedLabel);
            GUILayout.EndArea();
            Handles.EndGUI();
        }
    }
}
