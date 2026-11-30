using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Editor-only SceneView overlay that visualizes Door and Window openings on the active
    /// <see cref="RRSRoomRoot"/>, supports click-to-select, and provides a wall-constrained
    /// horizontal position slider with Undo support.
    /// </summary>
    public sealed class RRSSceneViewOpeningOverlay
    {
        private static readonly Color DoorOutlineColor = new Color(0.22f, 0.85f, 0.98f, 1f);
        private static readonly Color DoorFillColor = new Color(0.22f, 0.85f, 0.98f, 0.12f);
        private static readonly Color WindowOutlineColor = new Color(1.0f, 0.78f, 0.22f, 1f);
        private static readonly Color WindowFillColor = new Color(1.0f, 0.78f, 0.22f, 0.12f);
        private static readonly Color SelectedOutlineColor = new Color(1.0f, 0.96f, 0.45f, 1f);
        private static readonly Color InvalidOutlineColor = new Color(0.95f, 0.28f, 0.28f, 1f);
        private static readonly Color InvalidFillColor = new Color(0.95f, 0.28f, 0.28f, 0.16f);

        private readonly Action<string> onOpeningSelected;
        private readonly Action onOpeningMoved;

        private RoomDefinition activeRoom;
        private SerializedObject serializedRoom;
        private string selectedOpeningId = string.Empty;
        private bool isRegistered;

        public string SelectedOpeningId => selectedOpeningId;

        public RRSSceneViewOpeningOverlay(Action<string> onOpeningSelected, Action onOpeningMoved)
        {
            this.onOpeningSelected = onOpeningSelected;
            this.onOpeningMoved = onOpeningMoved;
        }

        public void Register()
        {
            if (isRegistered)
            {
                return;
            }

            SceneView.duringSceneGui -= OnSceneGUI;
            SceneView.duringSceneGui += OnSceneGUI;
            isRegistered = true;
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

        public void SetRoom(RoomDefinition room, SerializedObject roomSerializedObject)
        {
            if (activeRoom != room)
            {
                selectedOpeningId = string.Empty;
            }

            activeRoom = room;
            serializedRoom = roomSerializedObject;
            SceneView.RepaintAll();
        }

        public void SetSelectedOpening(string openingId)
        {
            selectedOpeningId = openingId ?? string.Empty;
            SceneView.RepaintAll();
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (activeRoom == null || activeRoom.Openings == null || activeRoom.Openings.Count == 0)
            {
                return;
            }

            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(activeRoom);
            if (roomRoot == null)
            {
                return;
            }

            List<RoomValidationIssue> openingIssues = RRSOpeningEditorUtility.GetOpeningValidationIssues(activeRoom);

            for (int i = 0; i < activeRoom.Openings.Count; i++)
            {
                RoomOpening opening = activeRoom.Openings[i];
                if (opening == null)
                {
                    continue;
                }

                bool isSelected = !string.IsNullOrEmpty(selectedOpeningId) && opening.OpeningId == selectedOpeningId;
                List<RoomValidationIssue> itemIssues = RRSOpeningEditorUtility.GetIssuesForOpeningIndex(openingIssues, i);
                bool hasError = itemIssues.Exists(issue => issue.Severity == RoomValidationSeverity.Error);

                DrawOpeningMarker(roomRoot.transform, opening, isSelected, hasError, itemIssues);
            }
        }

        private void DrawOpeningMarker(
            Transform roomTransform,
            RoomOpening opening,
            bool isSelected,
            bool hasError,
            List<RoomValidationIssue> itemIssues)
        {
            RRSSceneViewOpeningMath.GetOpeningCornersLocal(
                activeRoom,
                opening,
                out Vector3 blLocal,
                out Vector3 tlLocal,
                out Vector3 trLocal,
                out Vector3 brLocal);

            Vector3 bl = roomTransform.TransformPoint(blLocal);
            Vector3 tl = roomTransform.TransformPoint(tlLocal);
            Vector3 tr = roomTransform.TransformPoint(trLocal);
            Vector3 br = roomTransform.TransformPoint(brLocal);

            Color outlineColor = hasError
                ? InvalidOutlineColor
                : (opening.OpeningType == RoomOpeningType.Door ? DoorOutlineColor : WindowOutlineColor);
            Color fillColor = hasError
                ? InvalidFillColor
                : (opening.OpeningType == RoomOpeningType.Door ? DoorFillColor : WindowFillColor);

            if (isSelected && !hasError)
            {
                outlineColor = SelectedOutlineColor;
            }

            Handles.DrawSolidRectangleWithOutline(new[] { bl, tl, tr, br }, fillColor, outlineColor);

            if (isSelected)
            {
                Handles.color = outlineColor;
                Handles.DrawAAPolyLine(4f, bl, tl, tr, br, bl);
            }

            // Draw sill height indicator for windows.
            if (opening.OpeningType == RoomOpeningType.Window && opening.VerticalOffset > 0.001f)
            {
                Vector3 localBase = RRSOpeningPlacementUtility.ComputeOpeningLocalPosition(activeRoom, opening);
                Vector3 sillTop = roomTransform.TransformPoint(localBase);
                Vector3 floorPoint = roomTransform.TransformPoint(new Vector3(localBase.x, 0f, localBase.z));
                Handles.color = outlineColor;
                Handles.DrawDottedLine(floorPoint, sillTop, 3f);
            }

            Vector3 worldCenter = roomTransform.TransformPoint(RRSSceneViewOpeningMath.GetOpeningCenterLocal(activeRoom, opening));
            float handleSize = HandleUtility.GetHandleSize(worldCenter);

            // Clickable selection dot at opening center.
            Handles.color = isSelected ? SelectedOutlineColor : outlineColor;
            if (Handles.Button(worldCenter, Quaternion.identity, handleSize * 0.07f, handleSize * 0.11f, Handles.DotHandleCap))
            {
                selectedOpeningId = opening.OpeningId;
                onOpeningSelected?.Invoke(selectedOpeningId);
                SceneView.RepaintAll();
            }

            if (isSelected)
            {
                DrawSelectedOpeningInfoAndSlider(roomTransform, opening, worldCenter, handleSize, hasError, itemIssues);
            }
        }

        private void DrawSelectedOpeningInfoAndSlider(
            Transform roomTransform,
            RoomOpening opening,
            Vector3 worldCenter,
            float handleSize,
            bool hasError,
            List<RoomValidationIssue> itemIssues)
        {
            Vector3 localAxis = RRSSceneViewOpeningMath.GetWallHorizontalAxis(opening.Wall);
            Vector3 worldAxis = roomTransform.TransformDirection(localAxis).normalized;

            string sillText = opening.OpeningType == RoomOpeningType.Window
                ? $" | Sill: {opening.VerticalOffset:0.##}m"
                : string.Empty;
            string errorText = hasError && itemIssues.Count > 0
                ? $"\n[Invalid] {itemIssues[0].Message}"
                : string.Empty;

            Handles.Label(
                worldCenter + Vector3.up * (opening.Height * 0.5f + handleSize * 0.18f),
                $"{opening.OpeningType} ({opening.Wall}) | {opening.Width:0.##}m × {opening.Height:0.##}m | Offset: {opening.HorizontalOffset:0.##}m{sillText}{errorText}");

            Handles.color = hasError ? InvalidOutlineColor : SelectedOutlineColor;
            EditorGUI.BeginChangeCheck();
            Vector3 newWorldPos = Handles.Slider(
                worldCenter,
                worldAxis,
                handleSize * 0.85f,
                Handles.ArrowHandleCap,
                0f);

            if (EditorGUI.EndChangeCheck())
            {
                float newOffset = RRSSceneViewOpeningMath.WorldPointToHorizontalOffset(
                    opening.Wall,
                    roomTransform,
                    newWorldPos);
                newOffset = Mathf.Round(newOffset * 100f) * 0.01f;

                if (!Mathf.Approximately(newOffset, opening.HorizontalOffset))
                {
                    Undo.RecordObject(activeRoom, "Move Opening Horizontally");
                    opening.HorizontalOffset = newOffset;
                    EditorUtility.SetDirty(activeRoom);
                    serializedRoom?.Update();
                    onOpeningMoved?.Invoke();
                }
            }

            // Top-center vertical handle for Height adjustment
            Vector3 topWorld = worldCenter + Vector3.up * (opening.Height * 0.5f);
            Handles.color = hasError ? InvalidOutlineColor : new Color(0.45f, 0.92f, 0.65f, 0.95f);
            EditorGUI.BeginChangeCheck();
            Vector3 newTopWorld = Handles.Slider(
                topWorld,
                Vector3.up,
                handleSize * 0.55f,
                Handles.CubeHandleCap,
                0f);

            if (EditorGUI.EndChangeCheck())
            {
                float deltaY = newTopWorld.y - topWorld.y;
                float newHeight = Mathf.Max(0.2f, Mathf.Round((opening.Height + deltaY) * 100f) * 0.01f);
                if (!Mathf.Approximately(newHeight, opening.Height))
                {
                    Undo.RecordObject(activeRoom, "Resize Opening Height");
                    opening.Height = newHeight;
                    EditorUtility.SetDirty(activeRoom);
                    serializedRoom?.Update();
                    onOpeningMoved?.Invoke();
                }
            }

            // Bottom-center vertical handle for Window sill height adjustment
            if (opening.OpeningType == RoomOpeningType.Window)
            {
                Vector3 bottomWorld = worldCenter - Vector3.up * (opening.Height * 0.5f);
                Handles.color = WindowOutlineColor;
                EditorGUI.BeginChangeCheck();
                Vector3 newBottomWorld = Handles.Slider(
                    bottomWorld,
                    Vector3.up,
                    handleSize * 0.45f,
                    Handles.CubeHandleCap,
                    0f);

                if (EditorGUI.EndChangeCheck())
                {
                    float deltaY = newBottomWorld.y - bottomWorld.y;
                    float newSill = Mathf.Max(0f, Mathf.Round((opening.VerticalOffset + deltaY) * 100f) * 0.01f);
                    if (!Mathf.Approximately(newSill, opening.VerticalOffset))
                    {
                        Undo.RecordObject(activeRoom, "Move Window Sill Height");
                        opening.VerticalOffset = newSill;
                        EditorUtility.SetDirty(activeRoom);
                        serializedRoom?.Update();
                        onOpeningMoved?.Invoke();
                    }
                }
            }
        }
    }
}
