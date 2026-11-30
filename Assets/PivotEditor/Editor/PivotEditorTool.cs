using System;
using System.Collections.Generic;
using DetectiveRajappan.PivotEditor;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DetectiveRajappan.PivotEditor.Editor
{
    public enum PivotHandleMode
    {
        Move = 0,
        Rotate = 1
    }

    [EditorTool("Pivot Editor")]
    public sealed class PivotEditorTool : EditorTool
    {
        private const string MoveUndoName = "Move Pivot";
        private const string RotateUndoName = "Rotate Around Pivot";
        private const string ReorientUndoName = "Reorient Pivot Axes";

        private static readonly Vector3[] PrimarySnapOffsets =
        {
            Vector3.zero,
            Vector3.down,
            Vector3.up,
            Vector3.left,
            Vector3.right,
            Vector3.back,
            Vector3.forward
        };

        private static readonly Vector3[] CornerSnapOffsets =
        {
            new Vector3(-1, -1, -1), new Vector3(1, -1, -1),
            new Vector3(-1, -1,  1), new Vector3(1, -1,  1),
            new Vector3(-1,  1, -1), new Vector3(1,  1, -1),
            new Vector3(-1,  1,  1), new Vector3(1,  1,  1)
        };

        private static readonly int[] BoxEdgeIndices =
        {
            0, 1, 1, 3, 3, 2, 2, 0,
            4, 5, 5, 7, 7, 6, 6, 4,
            0, 4, 1, 5, 2, 6, 3, 7
        };

        private List<PivotRootMarker> dragMarkers;
        private int dragUndoGroup = -1;
        private int previousHotControl;
        private Quaternion dragReferenceRotation = Quaternion.identity;
        private bool hasDragReferenceRotation;

        public static PivotHandleMode HandleMode { get; set; } = PivotHandleMode.Move;
        public static PivotSpace Space { get; set; } = PivotSpace.Local;
        public static bool ReorientAxesOnly { get; set; } = false;
        public static bool ShowBoundsSnapDots { get; set; } = true;
        public static bool ShowBoundsWireframe { get; set; } = true;
        public static bool ShowAxisLabels { get; set; } = true;

        public static event Action ToolStateChanged;

        public override GUIContent toolbarIcon => new GUIContent(
            EditorGUIUtility.IconContent("MoveTool").image,
            "Pivot Editor: move pivot or rotate object around its edited pivot");

        private void OnDisable()
        {
            EndDrag();
        }

        public override void OnToolGUI(EditorWindow window)
        {
            if (!(window is SceneView))
                return;

            var markers = PivotWrapperUtility.GetSelectedTopLevelMarkers();
            var selectedObjects = PivotWrapperUtility.GetTopLevelSelectedObjects();
            var selectedCount = selectedObjects.Count;

            if (markers.Count == 0 || markers.Count != selectedCount)
            {
                ResetDragIfReleased();
                var parentMarkers = PivotWrapperUtility.GetParentMarkersOfSelection();
                if (parentMarkers.Count > 0)
                {
                    DrawActionHud(
                        "Selected object is inside a Pivot Handle.",
                        "Select Pivot Handle",
                        () =>
                        {
                            var handles = new Object[parentMarkers.Count];
                            for (var i = 0; i < parentMarkers.Count; i++)
                                handles[i] = parentMarkers[i].gameObject;
                            Selection.objects = handles;
                            NotifyChanged();
                        });
                }
                else if (selectedCount > 0)
                {
                    DrawActionHud(
                        $"Ready to edit pivot for {selectedCount} selected object(s).",
                        "Create Pivot Handle(s)",
                        () => CreateHandlesFromScene(selectedObjects));
                }
                else
                {
                    DrawSceneHint("Select a GameObject in the Hierarchy or Scene view to edit its pivot.");
                }
                return;
            }

            if (markers.Exists(marker => marker == null || marker.ContentRoot == null || marker.ContentRoot.parent != marker.transform))
            {
                DrawSceneHint("This Pivot Handle's content was changed. Restore or repair its hierarchy first.");
                ResetDragIfReleased();
                return;
            }

            DrawVisualGuides(markers);

            var center = Vector3.zero;
            foreach (var marker in markers)
                center += marker.transform.position;
            center /= markers.Count;

            if (ShowBoundsSnapDots && markers.Count == 1)
                DrawBoundsSnapDots(markers[0]);

            if (HandleMode == PivotHandleMode.Move)
                HandlePositionGizmo(markers, center);
            else
                HandleRotationGizmo(markers, center);

            DrawActiveToolHud(markers);
        }

        public override void OnWillBeDeactivated()
        {
            EndDrag();
            base.OnWillBeDeactivated();
        }

        private void HandlePositionGizmo(List<PivotRootMarker> markers, Vector3 center)
        {
            var handleRot = Space == PivotSpace.Local && markers.Count == 1
                ? markers[0].transform.rotation
                : Quaternion.identity;

            EditorGUI.BeginChangeCheck();
            var movedCenter = Handles.PositionHandle(center, handleRot);
            var changed = EditorGUI.EndChangeCheck();

            var hotControl = GUIUtility.hotControl;
            var hadHotControl = previousHotControl != 0;

            if (changed)
            {
                var delta = movedCenter - center;
                if (delta.sqrMagnitude > 0f && dragUndoGroup < 0)
                    BeginDrag(markers, MoveUndoName);

                var targets = dragMarkers ?? markers;
                foreach (var marker in targets)
                    PivotWrapperUtility.ApplyWorldDelta(marker, delta);

                SceneView.RepaintAll();
                NotifyChanged();
            }

            previousHotControl = hotControl;
            if (Event.current.type == EventType.MouseUp || (hotControl == 0 && hadHotControl))
                EndDrag();
        }

        private void HandleRotationGizmo(List<PivotRootMarker> markers, Vector3 center)
        {
            Quaternion baseRotation;
            if (hasDragReferenceRotation)
            {
                baseRotation = dragReferenceRotation;
            }
            else if (Space == PivotSpace.Local && markers.Count == 1)
            {
                baseRotation = markers[0].transform.rotation;
            }
            else
            {
                baseRotation = Quaternion.identity;
            }

            EditorGUI.BeginChangeCheck();
            var rotated = Handles.RotationHandle(baseRotation, center);
            var changed = EditorGUI.EndChangeCheck();

            var hotControl = GUIUtility.hotControl;
            var hadHotControl = previousHotControl != 0;

            if (changed)
            {
                var deltaRotation = rotated * Quaternion.Inverse(baseRotation);
                if (dragUndoGroup < 0)
                {
                    var undoName = ReorientAxesOnly ? ReorientUndoName : RotateUndoName;
                    BeginDrag(markers, undoName);
                    dragReferenceRotation = rotated;
                    hasDragReferenceRotation = true;
                }
                else
                {
                    dragReferenceRotation = rotated;
                }

                var targets = dragMarkers ?? markers;
                foreach (var marker in targets)
                {
                    if (ReorientAxesOnly)
                        PivotWrapperUtility.ReorientPivotAxesOnly(marker, deltaRotation);
                    else
                        PivotWrapperUtility.RotateAroundPivot(marker, deltaRotation);
                }

                SceneView.RepaintAll();
                NotifyChanged();
            }

            previousHotControl = hotControl;
            if (Event.current.type == EventType.MouseUp || (hotControl == 0 && hadHotControl))
                EndDrag();
        }

        private static void DrawVisualGuides(List<PivotRootMarker> markers)
        {
            var prevColor = Handles.color;
            var prevZTest = Handles.zTest;

            foreach (var marker in markers)
            {
                if (marker == null || marker.ContentRoot == null)
                    continue;

                var pivotPos = marker.transform.position;
                var originPos = marker.ContentRoot.position;

                if (ShowBoundsWireframe && PivotWrapperUtility.TryGetBoundsInfo(marker.ContentRoot.gameObject, out var boundsInfo) && boundsInfo.IsValid)
                {
                    Handles.zTest = CompareFunction.LessEqual;
                    Handles.color = new Color(0.25f, 0.85f, 1f, 0.55f);

                    if (Space == PivotSpace.Local)
                        DrawOrientedBoundsWireframe(marker.ContentRoot, boundsInfo.LocalBounds);
                    else
                        Handles.DrawWireCube(boundsInfo.WorldBounds.center, boundsInfo.WorldBounds.size);
                }

                // Always draw pivot/origin indicators on top so they remain visible inside meshes.
                Handles.zTest = CompareFunction.Always;

                if ((pivotPos - originPos).sqrMagnitude > 1e-6f)
                {
                    Handles.color = new Color(1f, 0.85f, 0.25f, 0.75f);
                    Handles.DrawDottedLine(pivotPos, originPos, 3f);

                    Handles.color = new Color(0.85f, 0.85f, 0.85f, 0.9f);
                    var originSize = HandleUtility.GetHandleSize(originPos) * 0.055f;
                    Handles.SphereHandleCap(0, originPos, Quaternion.identity, originSize, EventType.Repaint);

                    if (ShowAxisLabels && markers.Count == 1)
                        Handles.Label(originPos + Vector3.up * (originSize * 1.6f), "Origin", EditorStyles.whiteMiniLabel);
                }

                // Draw pivot crosshair + mini-axis triad
                var size = HandleUtility.GetHandleSize(pivotPos) * 0.14f;
                var axisRot = Space == PivotSpace.Local ? marker.transform.rotation : Quaternion.identity;
                var right = axisRot * Vector3.right;
                var up = axisRot * Vector3.up;
                var forward = axisRot * Vector3.forward;

                Handles.color = new Color(0.95f, 0.3f, 0.25f, 0.95f);
                Handles.DrawLine(pivotPos, pivotPos + right * size);
                Handles.color = new Color(0.35f, 0.9f, 0.35f, 0.95f);
                Handles.DrawLine(pivotPos, pivotPos + up * size);
                Handles.color = new Color(0.3f, 0.55f, 1f, 0.95f);
                Handles.DrawLine(pivotPos, pivotPos + forward * size);

                Handles.color = new Color(1f, 0.55f, 0.15f, 0.95f);
                Handles.DrawWireDisc(pivotPos, up, size * 0.35f);

                if (ShowAxisLabels && markers.Count == 1)
                    Handles.Label(pivotPos + up * (size * 1.25f), "Pivot", EditorStyles.whiteMiniLabel);
            }

            Handles.zTest = prevZTest;
            Handles.color = prevColor;
        }

        private static void DrawOrientedBoundsWireframe(Transform root, Bounds localBounds)
        {
            var min = localBounds.min;
            var max = localBounds.max;
            var corners = new Vector3[8];
            for (var i = 0; i < 8; i++)
            {
                var lc = new Vector3(
                    (i & 1) == 0 ? min.x : max.x,
                    (i & 2) == 0 ? min.y : max.y,
                    (i & 4) == 0 ? min.z : max.z);
                corners[i] = root.TransformPoint(lc);
            }

            for (var i = 0; i < BoxEdgeIndices.Length; i += 2)
                Handles.DrawLine(corners[BoxEdgeIndices[i]], corners[BoxEdgeIndices[i + 1]]);
        }

        private static void DrawBoundsSnapDots(PivotRootMarker marker)
        {
            if (marker == null || marker.ContentRoot == null)
                return;

            if (!PivotWrapperUtility.TryGetBoundsInfo(marker.ContentRoot.gameObject, out var info) || !info.IsValid)
                return;

            var prevColor = Handles.color;
            var prevZTest = Handles.zTest;
            Handles.zTest = CompareFunction.Always;

            Vector3 GetPoint(Vector3 normalizedOffset)
            {
                if (Space == PivotSpace.Local)
                {
                    var lp = info.LocalBounds.center + Vector3.Scale(info.LocalBounds.extents, normalizedOffset);
                    return marker.ContentRoot.TransformPoint(lp);
                }
                return info.WorldBounds.center + Vector3.Scale(info.WorldBounds.extents, normalizedOffset);
            }

            foreach (var offset in PrimarySnapOffsets)
            {
                var pt = GetPoint(offset);
                var handleSize = HandleUtility.GetHandleSize(pt) * 0.055f;
                var isAtPivot = (pt - marker.transform.position).sqrMagnitude < 1e-6f;
                Handles.color = isAtPivot
                    ? new Color(0.3f, 1f, 0.45f, 0.95f)
                    : new Color(0.25f, 0.9f, 1f, 0.9f);

                if (Handles.Button(pt, Quaternion.identity, handleSize, handleSize * 1.4f, Handles.DotHandleCap))
                {
                    PivotWrapperUtility.SetPivotWorldPositionWithUndo(marker, pt, "Snap Pivot to Bounds");
                    SceneView.RepaintAll();
                    NotifyChanged();
                }
            }

            foreach (var offset in CornerSnapOffsets)
            {
                var pt = GetPoint(offset);
                var handleSize = HandleUtility.GetHandleSize(pt) * 0.038f;
                var isAtPivot = (pt - marker.transform.position).sqrMagnitude < 1e-6f;
                Handles.color = isAtPivot
                    ? new Color(0.3f, 1f, 0.45f, 0.95f)
                    : new Color(1f, 0.85f, 0.35f, 0.78f);

                if (Handles.Button(pt, Quaternion.identity, handleSize, handleSize * 1.35f, Handles.DotHandleCap))
                {
                    PivotWrapperUtility.SetPivotWorldPositionWithUndo(marker, pt, "Snap Pivot to Corner");
                    SceneView.RepaintAll();
                    NotifyChanged();
                }
            }

            Handles.zTest = prevZTest;
            Handles.color = prevColor;
        }

        private void BeginDrag(List<PivotRootMarker> markers, string undoName)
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
            Undo.SetCurrentGroupName(undoName);
            Undo.RegisterCompleteObjectUndo(objectsToRecord.ToArray(), undoName);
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
            hasDragReferenceRotation = false;
        }

        private void ResetDragIfReleased()
        {
            if (Event.current.type == EventType.MouseUp || GUIUtility.hotControl == 0)
                EndDrag();
        }

        private static void CreateHandlesFromScene(List<GameObject> selectedObjects)
        {
            var wrappers = new List<Object>();
            foreach (var obj in selectedObjects)
            {
                if (PivotWrapperUtility.TryCreateWrapper(obj, out var marker, out _))
                    wrappers.Add(marker.gameObject);
            }

            if (wrappers.Count > 0)
            {
                Selection.objects = wrappers.ToArray();
                ToolManager.SetActiveTool<PivotEditorTool>();
                NotifyChanged();
            }
        }

        private static void DrawSceneHint(string message)
        {
            Handles.BeginGUI();
            GUILayout.BeginArea(new Rect(14, 14, 340, 44), EditorStyles.helpBox);
            GUILayout.Label(message, EditorStyles.wordWrappedLabel);
            GUILayout.EndArea();
            Handles.EndGUI();
        }

        private static void DrawActionHud(string message, string buttonLabel, Action onClick)
        {
            Handles.BeginGUI();
            GUILayout.BeginArea(new Rect(14, 14, 300, 68), EditorStyles.helpBox);
            GUILayout.Label(message, EditorStyles.wordWrappedMiniLabel);
            GUILayout.Space(4);
            if (GUILayout.Button(buttonLabel, GUILayout.Height(22)))
                onClick?.Invoke();
            GUILayout.EndArea();
            Handles.EndGUI();
        }

        private static void DrawActiveToolHud(List<PivotRootMarker> markers)
        {
            Handles.BeginGUI();
            var rect = new Rect(14, 14, 326, 98);
            GUILayout.BeginArea(rect, EditorStyles.helpBox);

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Pivot Editor", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(Space == PivotSpace.Local ? "Local" : "World", EditorStyles.miniButton, GUILayout.Width(52)))
                {
                    Space = Space == PivotSpace.Local ? PivotSpace.World : PivotSpace.Local;
                    NotifyChanged();
                }
                if (GUILayout.Button("Window", EditorStyles.miniButton, GUILayout.Width(58)))
                    EditorWindow.GetWindow<PivotEditorWindow>("Pivot Editor");
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                var isMove = HandleMode == PivotHandleMode.Move;
                if (GUILayout.Toggle(isMove, "Move", EditorStyles.miniButtonLeft) && !isMove)
                {
                    HandleMode = PivotHandleMode.Move;
                    NotifyChanged();
                }
                if (GUILayout.Toggle(!isMove, "Rotate", EditorStyles.miniButtonRight) && isMove)
                {
                    HandleMode = PivotHandleMode.Rotate;
                    NotifyChanged();
                }

                GUILayout.Space(4);
                var newSnap = GUILayout.Toggle(ShowBoundsSnapDots, "Snap Dots", EditorStyles.miniButton, GUILayout.Width(72));
                if (newSnap != ShowBoundsSnapDots)
                {
                    ShowBoundsSnapDots = newSnap;
                    NotifyChanged();
                }
                var newBounds = GUILayout.Toggle(ShowBoundsWireframe, "Bounds", EditorStyles.miniButton, GUILayout.Width(56));
                if (newBounds != ShowBoundsWireframe)
                {
                    ShowBoundsWireframe = newBounds;
                    NotifyChanged();
                }
            }

            GUILayout.Space(3);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Center", EditorStyles.miniButtonLeft))
                {
                    foreach (var m in markers)
                        PivotWrapperUtility.SnapPivotToBoundsNormalized(m, Vector3.zero, Space, "Snap Pivot to Center");
                    NotifyChanged();
                }
                if (GUILayout.Button("Bottom", EditorStyles.miniButtonMid))
                {
                    foreach (var m in markers)
                        PivotWrapperUtility.SnapPivotToBoundsNormalized(m, Vector3.down, Space, "Snap Pivot to Bottom");
                    NotifyChanged();
                }
                if (GUILayout.Button("Reset", EditorStyles.miniButtonMid))
                {
                    foreach (var m in markers)
                        PivotWrapperUtility.ResetPivotWithUndo(m);
                    NotifyChanged();
                }
                if (GUILayout.Button("Keep", EditorStyles.miniButtonMid))
                {
                    var kept = new List<Object>();
                    foreach (var m in markers)
                    {
                        if (PivotWrapperUtility.TryFinalizeWrapper(m, out var go, out _))
                            kept.Add(go);
                    }
                    if (kept.Count > 0)
                        Selection.objects = kept.ToArray();
                    NotifyChanged();
                }
                if (GUILayout.Button("Revert", EditorStyles.miniButtonRight))
                {
                    var restored = new List<Object>();
                    foreach (var m in markers)
                    {
                        var content = m != null ? m.ContentRoot : null;
                        if (PivotWrapperUtility.TryRestoreWrapper(m, out _) && content != null)
                            restored.Add(content.gameObject);
                    }
                    if (restored.Count > 0)
                        Selection.objects = restored.ToArray();
                    NotifyChanged();
                }
            }

            GUILayout.EndArea();
            Handles.EndGUI();
        }

        private static void NotifyChanged()
        {
            ToolStateChanged?.Invoke();
        }
    }
}
