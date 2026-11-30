using System;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Toggleable Editor-only SceneView overlay for previewing wall surface finishes
    /// (two-tone split line, feature sections) and positioning selected surface sections.
    /// </summary>
    public sealed class RRSSceneViewWallSurfaceOverlay
    {
        private readonly Action onSurfaceMutated;

        private RoomDefinition activeRoom;
        private RoomWallSide selectedWall = RoomWallSide.North;
        private string selectedSectionId = string.Empty;
        private bool showSurfacePreview;
        private bool isRegistered;

        public bool ShowSurfacePreview
        {
            get => showSurfacePreview;
            set
            {
                if (showSurfacePreview == value) return;
                showSurfacePreview = value;
                UpdateRegistration();
                SceneView.RepaintAll();
            }
        }

        public RRSSceneViewWallSurfaceOverlay(Action onSurfaceMutated)
        {
            this.onSurfaceMutated = onSurfaceMutated;
        }

        public void SetRoom(RoomDefinition room)
        {
            if (activeRoom != room)
            {
                activeRoom = room;
                selectedSectionId = string.Empty;
            }

            UpdateRegistration();
            SceneView.RepaintAll();
        }

        public void SetSelectedWall(RoomWallSide wall)
        {
            selectedWall = wall;
            SceneView.RepaintAll();
        }

        public void SelectSection(string sectionId)
        {
            selectedSectionId = sectionId ?? string.Empty;
            SceneView.RepaintAll();
        }

        public void Unregister()
        {
            if (!isRegistered) return;
            SceneView.duringSceneGui -= OnSceneGUI;
            isRegistered = false;
        }

        private void UpdateRegistration()
        {
            bool shouldRegister = showSurfacePreview && activeRoom != null;
            if (shouldRegister && !isRegistered)
            {
                SceneView.duringSceneGui += OnSceneGUI;
                isRegistered = true;
            }
            else if (!shouldRegister && isRegistered)
            {
                SceneView.duringSceneGui -= OnSceneGUI;
                isRegistered = false;
            }
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (!showSurfacePreview || activeRoom == null) return;
            RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
            if (root == null) return;

            Matrix4x4 prevMatrix = Handles.matrix;
            Color prevColor = Handles.color;
            Handles.matrix = root.transform.localToWorldMatrix;

            if (Event.current.type == EventType.Repaint)
            {
                DrawWallSplitPreview();
            }

            DrawSections();

            Handles.matrix = prevMatrix;
            Handles.color = prevColor;
        }

        private void DrawWallSplitPreview()
        {
            if (!activeRoom.TryGetWallConfig(selectedWall, out RoomWallConfig wc) ||
                wc.SurfaceSettings.FinishMode != RoomWallFinishMode.TwoTone)
            {
                return;
            }

            float y = wc.SurfaceSettings.SplitHeight;
            float hx = activeRoom.Width * 0.5f;
            float hz = activeRoom.Length * 0.5f;

            Handles.color = new Color(0.98f, 0.78f, 0.25f, 0.95f);
            switch (selectedWall)
            {
                case RoomWallSide.North:
                    Handles.DrawLine(new Vector3(-hx, y, hz), new Vector3(hx, y, hz));
                    Handles.Label(new Vector3(0f, y + 0.1f, hz), $"Split: {y:0.##}m");
                    break;
                case RoomWallSide.South:
                    Handles.DrawLine(new Vector3(-hx, y, -hz), new Vector3(hx, y, -hz));
                    Handles.Label(new Vector3(0f, y + 0.1f, -hz), $"Split: {y:0.##}m");
                    break;
                case RoomWallSide.East:
                    Handles.DrawLine(new Vector3(hx, y, -hz), new Vector3(hx, y, hz));
                    Handles.Label(new Vector3(hx, y + 0.1f, 0f), $"Split: {y:0.##}m");
                    break;
                case RoomWallSide.West:
                    Handles.DrawLine(new Vector3(-hx, y, -hz), new Vector3(-hx, y, hz));
                    Handles.Label(new Vector3(-hx, y + 0.1f, 0f), $"Split: {y:0.##}m");
                    break;
            }
        }

        private void DrawSections()
        {
            if (activeRoom.WallSurfaceSections == null) return;
            float hx = activeRoom.Width * 0.5f;
            float hz = activeRoom.Length * 0.5f;

            for (int i = 0; i < activeRoom.WallSurfaceSections.Count; i++)
            {
                RoomWallSurfaceSectionConfig sec = activeRoom.WallSurfaceSections[i];
                if (sec == null) continue;

                bool isSelected = sec.SectionId == selectedSectionId;
                bool isNS = sec.WallSide == RoomWallSide.North || sec.WallSide == RoomWallSide.South;
                Vector3 hAxis = RRSSceneViewOpeningMath.GetWallHorizontalAxis(sec.WallSide);

                Vector3 center;
                Vector3 size;
                float cy = sec.VerticalOffset + sec.Height * 0.5f;
                switch (sec.WallSide)
                {
                    case RoomWallSide.North:
                        center = new Vector3(sec.HorizontalOffset, cy, hz - 0.02f);
                        size = new Vector3(sec.Width, sec.Height, 0.03f);
                        break;
                    case RoomWallSide.South:
                        center = new Vector3(sec.HorizontalOffset, cy, -(hz - 0.02f));
                        size = new Vector3(sec.Width, sec.Height, 0.03f);
                        break;
                    case RoomWallSide.East:
                        center = new Vector3(hx - 0.02f, cy, sec.HorizontalOffset);
                        size = new Vector3(0.03f, sec.Height, sec.Width);
                        break;
                    case RoomWallSide.West:
                    default:
                        center = new Vector3(-(hx - 0.02f), cy, sec.HorizontalOffset);
                        size = new Vector3(0.03f, sec.Height, sec.Width);
                        break;
                }

                Handles.color = isSelected ? new Color(1f, 0.92f, 0.35f, 1f) : new Color(0.45f, 0.85f, 0.98f, 0.8f);
                if (Event.current.type == EventType.Repaint)
                {
                    Handles.DrawWireCube(center, size);
                    Handles.Label(center + Vector3.up * (sec.Height * 0.5f + 0.1f), sec.SectionName);
                }

                float btnSize = HandleUtility.GetHandleSize(center) * 0.12f;
                if (Handles.Button(center, Quaternion.identity, btnSize, btnSize * 1.4f, Handles.DotHandleCap))
                {
                    selectedSectionId = sec.SectionId;
                    onSurfaceMutated?.Invoke();
                    SceneView.RepaintAll();
                }

                if (isSelected)
                {
                    EditorGUI.BeginChangeCheck();
                    Vector3 movedH = Handles.Slider(center, hAxis, btnSize * 5f, Handles.ArrowHandleCap, 0f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(activeRoom, $"Move Surface Section ({sec.SectionName})");
                        sec.HorizontalOffset = isNS ? movedH.x : movedH.z;
                        EditorUtility.SetDirty(activeRoom);
                        onSurfaceMutated?.Invoke();
                    }

                    EditorGUI.BeginChangeCheck();
                    Vector3 movedV = Handles.Slider(center, Vector3.up, btnSize * 4f, Handles.CubeHandleCap, 0f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(activeRoom, $"Move Surface Section Vertically ({sec.SectionName})");
                        sec.VerticalOffset = Mathf.Max(0f, movedV.y - sec.Height * 0.5f);
                        EditorUtility.SetDirty(activeRoom);
                        onSurfaceMutated?.Invoke();
                    }
                }
            }
        }
    }
}
