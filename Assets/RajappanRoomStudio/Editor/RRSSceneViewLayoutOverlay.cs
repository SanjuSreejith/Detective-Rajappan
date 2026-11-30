using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Toggleable Editor-only SceneView overlay for Phase 5C Spatial Layout & Scene Planning.
    /// Renders 2D room footprints, orientation indicators, spatial conflict highlights,
    /// click-to-select, and XZ move + Yaw rotate Handles with snapping and Undo.
    /// </summary>
    public sealed class RRSSceneViewLayoutOverlay
    {
        private readonly Action<RRSRoomRoot> onRoomSelected;
        private readonly Action onLayoutChanged;

        private readonly List<RRSRoomRoot> roomRoots = new List<RRSRoomRoot>();
        private readonly List<RoomFootprintInfo> footprints = new List<RoomFootprintInfo>();
        private readonly List<RoomSpatialConflict> conflicts = new List<RoomSpatialConflict>();
        private readonly HashSet<RRSRoomRoot> overlappingRooms = new HashSet<RRSRoomRoot>();
        private readonly HashSet<RRSRoomRoot> proximityRooms = new HashSet<RRSRoomRoot>();
        private readonly Vector3[] polyBuffer = new Vector3[5];

        private bool isEnabled;
        private bool showConnections = true;
        private bool isRegistered;
        private RoomConnectivityGraph connectivityGraph;

        public bool EnableGridSnap { get; set; } = true;
        public float GridSnapSize { get; set; } = 0.5f;
        public bool EnableRotationSnap { get; set; } = true;
        public float RotationSnapStep { get; set; } = 15f;
        public float MinClearanceMargin { get; set; } = 0f;

        public bool ShowConnections
        {
            get => showConnections;
            set
            {
                if (showConnections == value)
                {
                    return;
                }

                showConnections = value;
                UpdateRegistration();
                SceneView.RepaintAll();
            }
        }

        public void SetConnectivityGraph(RoomConnectivityGraph graph)
        {
            connectivityGraph = graph;
            UpdateRegistration();
            SceneView.RepaintAll();
        }

        public bool IsEnabled
        {
            get => isEnabled;
            set
            {
                if (isEnabled == value)
                {
                    return;
                }

                isEnabled = value;
                UpdateRegistration();
                SceneView.RepaintAll();
            }
        }

        public IReadOnlyList<RoomSpatialConflict> LatestConflicts => conflicts;

        public RRSSceneViewLayoutOverlay(Action<RRSRoomRoot> onRoomSelected, Action onLayoutChanged)
        {
            this.onRoomSelected = onRoomSelected;
            this.onLayoutChanged = onLayoutChanged;
        }

        public void Unregister()
        {
            if (!isRegistered)
            {
                return;
            }

            SceneView.duringSceneGui -= OnSceneGUI;
            isRegistered = false;
        }

        public void RefreshConflictsNow()
        {
            CollectFootprintsAndConflicts();
        }

        public void AlignTopDownView()
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view == null)
            {
                return;
            }

            CollectFootprintsAndConflicts();
            if (footprints.Count == 0)
            {
                view.LookAt(Vector3.zero, Quaternion.Euler(90f, 0f, 0f), 15f);
                return;
            }

            Bounds allBounds = new Bounds(footprints[0].WorldCenter, Vector3.zero);
            for (int i = 0; i < footprints.Count; i++)
            {
                Vector3[] corners = footprints[i].WorldCorners;
                for (int c = 0; c < corners.Length; c++)
                {
                    allBounds.Encapsulate(corners[c]);
                }
            }

            float size = Mathf.Max(8f, Mathf.Max(allBounds.size.x, allBounds.size.z) * 1.25f);
            view.LookAt(allBounds.center, Quaternion.Euler(90f, 0f, 0f), size);
        }

        private void UpdateRegistration()
        {
            bool shouldBeRegistered = isEnabled || (showConnections && connectivityGraph != null);
            if (shouldBeRegistered && !isRegistered)
            {
                SceneView.duringSceneGui += OnSceneGUI;
                isRegistered = true;
            }
            else if (!shouldBeRegistered && isRegistered)
            {
                SceneView.duringSceneGui -= OnSceneGUI;
                isRegistered = false;
            }
        }

        private void CollectFootprintsAndConflicts()
        {
            RoomRootManager.FindAllRoomRootsInScene(SceneManager.GetActiveScene(), roomRoots);
            footprints.Clear();
            for (int i = 0; i < roomRoots.Count; i++)
            {
                RoomFootprintInfo fp = RRSLayoutPlannerUtility.ComputeRoomFootprint(roomRoots[i]);
                if (fp != null)
                {
                    footprints.Add(fp);
                }
            }

            RRSLayoutPlannerUtility.CheckRoomSpatialConflicts(footprints, conflicts, MinClearanceMargin);

            overlappingRooms.Clear();
            proximityRooms.Clear();
            for (int i = 0; i < conflicts.Count; i++)
            {
                RoomSpatialConflict c = conflicts[i];
                if (c.IsOverlap)
                {
                    overlappingRooms.Add(c.RoomA);
                    overlappingRooms.Add(c.RoomB);
                }
                else
                {
                    proximityRooms.Add(c.RoomA);
                    proximityRooms.Add(c.RoomB);
                }
            }
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            Event evt = Event.current;

            if (isEnabled)
            {
                CollectFootprintsAndConflicts();
                if (footprints.Count > 0)
                {
                    RRSRoomRoot selectedRoot = GetSelectedRoomRoot();
                    if (evt.type == EventType.Repaint)
                    {
                        DrawAllFootprints(selectedRoot);
                    }

                    if (selectedRoot != null)
                    {
                        DrawSelectedRoomHandles(selectedRoot);
                    }

                    if (evt.type == EventType.MouseDown && evt.button == 0 && !evt.alt && GUIUtility.hotControl == 0)
                    {
                        HandleClickSelection(evt);
                    }
                }
            }

            if (showConnections && connectivityGraph != null && evt.type == EventType.Repaint)
            {
                DrawConnectivityOverlay();
            }
        }

        private void DrawConnectivityOverlay()
        {
            Color prevColor = Handles.color;

            // Draw door-to-door connections and room-to-room links
            for (int i = 0; i < connectivityGraph.Connections.Count; i++)
            {
                RoomDoorConnection conn = connectivityGraph.Connections[i];
                if (conn.DoorA.RoomRoot == null || conn.DoorB.RoomRoot == null)
                {
                    continue;
                }

                Vector3 posA = conn.DoorA.RoomRoot.transform.position + Vector3.up * 0.25f;
                Vector3 posB = conn.DoorB.RoomRoot.transform.position + Vector3.up * 0.25f;
                Vector3 doorMid = (conn.DoorA.WorldCenter + conn.DoorB.WorldCenter) * 0.5f;

                Handles.color = conn.IsAmbiguous
                    ? new Color(0.98f, 0.78f, 0.22f, 0.95f)
                    : new Color(0.32f, 0.92f, 0.58f, 0.95f);

                Handles.DrawAAPolyLine(3.5f, posA, doorMid, posB);
                Handles.DrawSolidDisc(doorMid, Vector3.up, 0.14f);
            }

            // Draw unmatched door indicators
            Handles.color = new Color(0.98f, 0.62f, 0.20f, 0.95f);
            for (int i = 0; i < connectivityGraph.UnmatchedDoors.Count; i++)
            {
                RoomDoorEndpoint door = connectivityGraph.UnmatchedDoors[i];
                if (door.RoomRoot == null) continue;
                Handles.DrawWireDisc(door.WorldCenter, door.WorldOutwardNormal, 0.28f);
                Handles.Label(door.WorldCenter + Vector3.up * 0.35f, "Unmatched Door");
            }

            // Draw isolated room indicators
            Handles.color = new Color(0.95f, 0.78f, 0.32f, 0.95f);
            for (int i = 0; i < connectivityGraph.IsolatedRooms.Count; i++)
            {
                RRSRoomRoot isolated = connectivityGraph.IsolatedRooms[i];
                if (isolated == null) continue;
                Handles.Label(isolated.transform.position + Vector3.up * 0.5f, "[ISOLATED]");
            }

            Handles.color = prevColor;
        }

        private void DrawAllFootprints(RRSRoomRoot selectedRoot)
        {
            Color previousColor = Handles.color;

            for (int i = 0; i < footprints.Count; i++)
            {
                RoomFootprintInfo fp = footprints[i];
                bool isSelected = fp.RoomRoot == selectedRoot;
                bool isOverlapping = overlappingRooms.Contains(fp.RoomRoot);
                bool isTooClose = !isOverlapping && proximityRooms.Contains(fp.RoomRoot);

                Color fillColor;
                Color outlineColor;
                if (isOverlapping)
                {
                    fillColor = new Color(0.95f, 0.25f, 0.22f, isSelected ? 0.24f : 0.16f);
                    outlineColor = isSelected
                        ? new Color(1f, 0.92f, 0.35f, 1f)
                        : new Color(0.98f, 0.32f, 0.28f, 0.95f);
                }
                else if (isTooClose)
                {
                    fillColor = new Color(0.96f, 0.72f, 0.18f, isSelected ? 0.22f : 0.14f);
                    outlineColor = isSelected
                        ? new Color(1f, 0.92f, 0.35f, 1f)
                        : new Color(0.98f, 0.76f, 0.22f, 0.95f);
                }
                else if (isSelected)
                {
                    fillColor = new Color(0.28f, 0.78f, 0.98f, 0.20f);
                    outlineColor = new Color(1f, 0.92f, 0.35f, 1f);
                }
                else
                {
                    fillColor = new Color(0.24f, 0.62f, 0.92f, 0.10f);
                    outlineColor = new Color(0.32f, 0.75f, 0.98f, 0.85f);
                }

                float yOffset = 0.03f;
                for (int c = 0; c < 4; c++)
                {
                    polyBuffer[c] = fp.WorldCorners[c] + Vector3.up * yOffset;
                }

                polyBuffer[4] = polyBuffer[0];

                Handles.color = fillColor;
                Handles.DrawAAConvexPolygon(polyBuffer[0], polyBuffer[1], polyBuffer[2], polyBuffer[3]);

                Handles.color = outlineColor;
                Handles.DrawAAPolyLine(isSelected ? 4f : 2.5f, polyBuffer);

                // Orientation indicator on North (+Z) edge
                Vector3 northEdgeCenter = (polyBuffer[2] + polyBuffer[3]) * 0.5f;
                Vector3 arrowTip = northEdgeCenter + fp.ForwardAxis * 0.45f;
                Handles.DrawLine(northEdgeCenter, arrowTip);
                Handles.DrawSolidDisc(arrowTip, Vector3.up, 0.08f);

                string typeText = fp.HasValidDefinition ? fp.RoomDefinition.RoomType.ToString() : "Missing Def";
                string conflictTag = isOverlapping ? "\n[OVERLAP]" : (isTooClose ? "\n[TOO CLOSE]" : string.Empty);
                string labelText = $"{fp.DisplayName}\n{typeText} ({fp.Width:0.#}x{fp.Length:0.#}m){conflictTag}";

                Handles.Label(fp.WorldCenter + Vector3.up * 0.12f, labelText);
            }

            Handles.color = previousColor;
        }

        private void DrawSelectedRoomHandles(RRSRoomRoot selectedRoot)
        {
            Vector3 currentPos = selectedRoot.transform.position;
            Quaternion currentRot = selectedRoot.transform.rotation;

            // XZ-plane translation handle (preserves Y height)
            EditorGUI.BeginChangeCheck();
            float handleSize = HandleUtility.GetHandleSize(currentPos) * 0.16f;
            Handles.color = new Color(1f, 0.92f, 0.35f, 0.95f);
            Vector3 draggedPos = Handles.Slider2D(
                currentPos + Vector3.up * 0.05f,
                Vector3.up,
                Vector3.right,
                Vector3.forward,
                handleSize,
                Handles.RectangleHandleCap,
                0f);

            if (EditorGUI.EndChangeCheck())
            {
                draggedPos.y = currentPos.y;
                Vector3 snapped = RRSLayoutPlannerUtility.SnapRoomWorldPositionXZ(
                    draggedPos,
                    EnableGridSnap,
                    GridSnapSize);
                RRSLayoutPlannerUtility.MoveRoomRootWithUndo(selectedRoot, snapped, preserveHeight: true);
                onLayoutChanged?.Invoke();
            }

            // Yaw rotation disc around Y axis
            EditorGUI.BeginChangeCheck();
            float discRadius = HandleUtility.GetHandleSize(currentPos) * 0.95f;
            Handles.color = new Color(0.35f, 0.88f, 0.55f, 0.85f);
            Quaternion rotated = Handles.Disc(
                currentRot,
                currentPos + Vector3.up * 0.05f,
                Vector3.up,
                discRadius,
                false,
                0f);

            if (EditorGUI.EndChangeCheck())
            {
                Quaternion snappedRot = RRSLayoutPlannerUtility.SnapRoomWorldRotation(
                    rotated,
                    EnableRotationSnap,
                    RotationSnapStep);
                RRSLayoutPlannerUtility.RotateRoomRootWithUndo(selectedRoot, snappedRot);
                onLayoutChanged?.Invoke();
            }
        }

        private void HandleClickSelection(Event evt)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(evt.mousePosition);
            RRSRoomRoot hitRoot = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < footprints.Count; i++)
            {
                RoomFootprintInfo fp = footprints[i];
                var plane = new Plane(Vector3.up, fp.WorldCenter);
                if (!plane.Raycast(ray, out float enter) || enter <= 0f)
                {
                    continue;
                }

                Vector3 hitPoint = ray.GetPoint(enter);
                if (RRSLayoutPlannerUtility.IsWorldPointInsideFootprint(fp, hitPoint) && enter < bestDist)
                {
                    bestDist = enter;
                    hitRoot = fp.RoomRoot;
                }
            }

            if (hitRoot != null)
            {
                Selection.activeGameObject = hitRoot.gameObject;
                onRoomSelected?.Invoke(hitRoot);
                evt.Use();
            }
        }

        private static RRSRoomRoot GetSelectedRoomRoot()
        {
            GameObject activeGo = Selection.activeGameObject;
            if (activeGo == null)
            {
                return null;
            }

            return activeGo.GetComponentInParent<RRSRoomRoot>();
        }
    }
}
