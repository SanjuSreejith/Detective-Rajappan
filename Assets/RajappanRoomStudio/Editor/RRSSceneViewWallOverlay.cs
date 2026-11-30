using System;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Toggleable Editor-only SceneView overlay for inspecting and selecting individual
    /// room walls (North, South, East, West) in room-local space.
    /// </summary>
    public sealed class RRSSceneViewWallOverlay
    {
        private readonly Action<RoomWallSide> onWallSelected;

        private RoomDefinition activeRoom;
        private RoomWallSide selectedWall = RoomWallSide.North;
        private bool showWalls;
        private bool isRegistered;

        public RoomWallSide SelectedWall => selectedWall;

        public bool ShowWalls
        {
            get => showWalls;
            set
            {
                if (showWalls == value)
                {
                    return;
                }

                showWalls = value;
                UpdateRegistration();
                SceneView.RepaintAll();
            }
        }

        public RRSSceneViewWallOverlay(Action<RoomWallSide> onWallSelected)
        {
            this.onWallSelected = onWallSelected;
        }

        public void SetRoom(RoomDefinition room)
        {
            activeRoom = room;
            UpdateRegistration();
            SceneView.RepaintAll();
        }

        public void SetSelectedWall(RoomWallSide wall)
        {
            selectedWall = wall;
            SceneView.RepaintAll();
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

        private void UpdateRegistration()
        {
            bool shouldBeRegistered = showWalls && activeRoom != null;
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

        private void OnSceneGUI(SceneView sceneView)
        {
            if (!showWalls || activeRoom == null)
            {
                return;
            }

            RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
            if (root == null)
            {
                return;
            }

            Matrix4x4 prevMatrix = Handles.matrix;
            Color prevColor = Handles.color;
            Handles.matrix = root.transform.localToWorldMatrix;

            RoomWallSide[] sides = { RoomWallSide.North, RoomWallSide.South, RoomWallSide.East, RoomWallSide.West };
            for (int i = 0; i < sides.Length; i++)
            {
                DrawWallOverlay(sides[i]);
            }

            Handles.matrix = prevMatrix;
            Handles.color = prevColor;
        }

        private void DrawWallOverlay(RoomWallSide side)
        {
            bool enabled = activeRoom.GetResolvedWallEnabled(side);
            float height = Mathf.Max(0.2f, activeRoom.GetResolvedWallHeight(side));
            float thickness = Mathf.Max(0.05f, activeRoom.GetResolvedWallThickness(side));

            float hx = activeRoom.Width * 0.5f;
            float hz = activeRoom.Length * 0.5f;
            float halfT = thickness * 0.5f;

            Vector3 center;
            Vector3 size;
            switch (side)
            {
                case RoomWallSide.North:
                    center = new Vector3(0f, height * 0.5f, hz + halfT);
                    size = new Vector3(activeRoom.Width + thickness * 2f, height, thickness);
                    break;
                case RoomWallSide.South:
                    center = new Vector3(0f, height * 0.5f, -(hz + halfT));
                    size = new Vector3(activeRoom.Width + thickness * 2f, height, thickness);
                    break;
                case RoomWallSide.East:
                    center = new Vector3(hx + halfT, height * 0.5f, 0f);
                    size = new Vector3(thickness, height, activeRoom.Length);
                    break;
                case RoomWallSide.West:
                default:
                    center = new Vector3(-(hx + halfT), height * 0.5f, 0f);
                    size = new Vector3(thickness, height, activeRoom.Length);
                    break;
            }

            bool isSelected = side == selectedWall;
            Handles.color = isSelected
                ? new Color(1f, 0.92f, 0.35f, 0.95f)
                : enabled
                    ? new Color(0.32f, 0.78f, 0.98f, 0.65f)
                    : new Color(0.92f, 0.35f, 0.32f, 0.55f);

            if (Event.current.type == EventType.Repaint)
            {
                Handles.DrawWireCube(center, size);
                string tag = !enabled ? " [Disabled]" : (isSelected ? " [Selected]" : string.Empty);
                Handles.Label(center + Vector3.up * (height * 0.5f + 0.18f), $"{side}{tag}");
            }

            float btnSize = HandleUtility.GetHandleSize(center) * 0.14f;
            if (Handles.Button(center, Quaternion.identity, btnSize, btnSize * 1.4f, Handles.SphereHandleCap))
            {
                selectedWall = side;
                onWallSelected?.Invoke(side);
                SceneView.RepaintAll();
            }
        }
    }
}
