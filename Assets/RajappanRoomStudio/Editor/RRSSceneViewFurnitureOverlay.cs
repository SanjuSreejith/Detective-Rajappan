using System;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Editor-only SceneView placement mode for placing a furniture prefab onto the active room's floor
    /// with configurable grid snapping, rotation snapping, optional floor grid visualization, and
    /// footprint-aware boundary checks.
    /// </summary>
    public sealed class RRSSceneViewFurnitureOverlay
    {
        private static readonly Color ValidPreviewColor = new Color(0.28f, 0.90f, 0.45f, 1f);
        private static readonly Color InvalidPreviewColor = new Color(0.95f, 0.30f, 0.30f, 1f);
        private static readonly Color FootprintColor = new Color(0.35f, 0.78f, 0.95f, 0.85f);
        private static readonly Color GridLineColor = new Color(0.65f, 0.78f, 0.88f, 0.25f);
        private const int MaxGridLinesPerAxis = 120;

        private readonly Action<FurnitureActionResult> onPlacementCompleted;
        private readonly Action onPlacementCancelled;
        private readonly RRSFurniturePlacementSettings settings;

        private RoomDefinition activeRoom;
        private GameObject activePrefab;
        private FurnitureFootprint cachedFootprint;
        private float previewYaw;
        private bool isActive;

        public bool IsActive => isActive;
        public RRSFurniturePlacementSettings Settings => settings;

        public RRSSceneViewFurnitureOverlay(
            Action<FurnitureActionResult> onPlacementCompleted,
            Action onPlacementCancelled,
            RRSFurniturePlacementSettings settings = null)
        {
            this.onPlacementCompleted = onPlacementCompleted;
            this.onPlacementCancelled = onPlacementCancelled;
            this.settings = settings ?? new RRSFurniturePlacementSettings();
        }

        public bool StartPlacement(RoomDefinition room, GameObject prefab)
        {
            if (room == null || prefab == null)
            {
                return false;
            }

            if (RoomRootManager.FindRoomRoot(room) == null)
            {
                return false;
            }

            activeRoom = room;
            activePrefab = prefab;
            cachedFootprint = RRSFurniturePlacementUtility.ComputePrefabLocalFootprint(prefab);
            previewYaw = 0f;

            if (!isActive)
            {
                SceneView.duringSceneGui -= OnSceneGUI;
                SceneView.duringSceneGui += OnSceneGUI;
                isActive = true;
            }

            SceneView.RepaintAll();
            return true;
        }

        public void CancelPlacement(bool notify = true)
        {
            if (!isActive)
            {
                return;
            }

            SceneView.duringSceneGui -= OnSceneGUI;
            isActive = false;
            activePrefab = null;
            SceneView.RepaintAll();

            if (notify)
            {
                onPlacementCancelled?.Invoke();
            }
        }

        public void SetRoom(RoomDefinition room)
        {
            if (activeRoom != room && isActive)
            {
                CancelPlacement(notify: true);
            }

            activeRoom = room;
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (!isActive || activeRoom == null || activePrefab == null)
            {
                CancelPlacement(notify: false);
                return;
            }

            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(activeRoom);
            if (roomRoot == null)
            {
                CancelPlacement(notify: true);
                return;
            }

            Event e = Event.current;
            if (e != null && e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    e.Use();
                    CancelPlacement(notify: true);
                    return;
                }

                if (e.keyCode == KeyCode.R)
                {
                    e.Use();
                    float step = settings.EnableRotationSnap && settings.RotationIncrement > 0.001f
                        ? settings.RotationIncrement
                        : 15f;
                    previewYaw = RRSFurniturePlacementUtility.SnapYaw(
                        (previewYaw + step) % 360f,
                        settings.EnableRotationSnap,
                        settings.RotationIncrement);
                    sceneView.Repaint();
                }
            }

            if (e != null && e.type == EventType.MouseDown && e.button == 1 && !e.alt)
            {
                e.Use();
                CancelPlacement(notify: true);
                return;
            }

            DrawRoomFootprintAndGrid(roomRoot.transform, activeRoom);

            if (e == null)
            {
                return;
            }

            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            if (!RRSFurniturePlacementUtility.TryProjectRayOntoRoomFloor(
                    ray,
                    roomRoot,
                    out _,
                    out Vector3 rawLocalPoint,
                    out _))
            {
                return;
            }

            Vector3 targetLocalPoint = RRSFurniturePlacementUtility.SnapLocalPosition(
                rawLocalPoint,
                settings.EnableGridSnap,
                settings.GridSize);
            Quaternion targetLocalRotation = RRSFurniturePlacementUtility.SnapLocalRotation(
                Quaternion.Euler(0f, previewYaw, 0f),
                settings.EnableRotationSnap,
                settings.RotationIncrement);

            bool isValid = RRSFurniturePlacementUtility.IsFootprintWithinRoom(
                activeRoom,
                targetLocalPoint,
                targetLocalRotation,
                cachedFootprint);

            DrawWireframePreview(roomRoot.transform, targetLocalPoint, targetLocalRotation, isValid);

            if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag)
            {
                sceneView.Repaint();
            }

            if (e.type == EventType.Layout)
            {
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            }

            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt && !e.control && !e.shift)
            {
                e.Use();
                if (!isValid)
                {
                    return;
                }

                RRSRoomRoot targetRoot = roomRoot;
                GameObject targetPrefab = activePrefab;
                CancelPlacement(notify: false);

                FurnitureActionResult result = RRSFurniturePlacementUtility.PlaceFurniture(
                    targetRoot,
                    targetPrefab,
                    targetLocalPoint,
                    targetLocalRotation,
                    settings,
                    selectInEditor: true);
                onPlacementCompleted?.Invoke(result);
            }
        }

        private void DrawRoomFootprintAndGrid(Transform roomTransform, RoomDefinition room)
        {
            float hx = room.Width * 0.5f;
            float hz = room.Length * 0.5f;

            Vector3 p0 = roomTransform.TransformPoint(new Vector3(-hx, 0.01f, -hz));
            Vector3 p1 = roomTransform.TransformPoint(new Vector3(-hx, 0.01f, hz));
            Vector3 p2 = roomTransform.TransformPoint(new Vector3(hx, 0.01f, hz));
            Vector3 p3 = roomTransform.TransformPoint(new Vector3(hx, 0.01f, -hz));

            Handles.color = FootprintColor;
            Handles.DrawAAPolyLine(2.5f, p0, p1, p2, p3, p0);

            if (!settings.ShowGrid || !settings.EnableGridSnap || settings.GridSize <= 0.01f)
            {
                return;
            }

            float step = settings.GridSize;
            int xCount = Mathf.FloorToInt(room.Width / step);
            int zCount = Mathf.FloorToInt(room.Length / step);
            if (xCount > MaxGridLinesPerAxis || zCount > MaxGridLinesPerAxis)
            {
                return;
            }

            Handles.color = GridLineColor;
            for (float x = -Mathf.Floor(hx / step) * step; x <= hx + 0.0001f; x += step)
            {
                Handles.DrawLine(
                    roomTransform.TransformPoint(new Vector3(x, 0.005f, -hz)),
                    roomTransform.TransformPoint(new Vector3(x, 0.005f, hz)));
            }

            for (float z = -Mathf.Floor(hz / step) * step; z <= hz + 0.0001f; z += step)
            {
                Handles.DrawLine(
                    roomTransform.TransformPoint(new Vector3(-hx, 0.005f, z)),
                    roomTransform.TransformPoint(new Vector3(hx, 0.005f, z)));
            }
        }

        private void DrawWireframePreview(
            Transform roomTransform,
            Vector3 localFloorPoint,
            Quaternion localRotation,
            bool isValid)
        {
            Vector3 boxSize = cachedFootprint.HasBounds
                ? new Vector3(
                    Mathf.Max(0.1f, cachedFootprint.LocalSize.x),
                    Mathf.Max(0.1f, cachedFootprint.LocalSize.y),
                    Mathf.Max(0.1f, cachedFootprint.LocalSize.z))
                : Vector3.one;
            Vector3 boxCenter = cachedFootprint.HasBounds
                ? cachedFootprint.LocalCenter
                : new Vector3(0f, 0.5f, 0f);

            Matrix4x4 prevMatrix = Handles.matrix;
            Handles.matrix = roomTransform.localToWorldMatrix * Matrix4x4.TRS(localFloorPoint, localRotation, Vector3.one);
            Handles.color = isValid ? ValidPreviewColor : InvalidPreviewColor;
            Handles.DrawWireCube(boxCenter, boxSize);
            Handles.matrix = prevMatrix;

            Vector3 worldLabelPos = roomTransform.TransformPoint(localFloorPoint + Vector3.up * (boxSize.y + 0.15f));
            string snapInfo = settings.EnableGridSnap ? $"Grid {settings.GridSize:0.##}m" : "Free";
            string status = isValid
                ? $"Place '{activePrefab.name}' ({localFloorPoint.x:0.##}, {localFloorPoint.z:0.##}) | {localRotation.eulerAngles.y:0}° | {snapInfo} [R: Rotate]"
                : $"Invalid: Footprint exceeds room bounds ({localFloorPoint.x:0.##}, {localFloorPoint.z:0.##})";
            Handles.Label(worldLabelPos, status);
        }
    }
}
