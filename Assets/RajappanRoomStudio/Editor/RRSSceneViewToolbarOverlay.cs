using System;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Compact, non-persistent SceneView HUD toolbar for switching RRS SceneView tools,
    /// focusing/isolating the active room, and cancelling active tools with Escape.
    /// </summary>
    public sealed class RRSSceneViewToolbarOverlay
    {
        private readonly RRSSceneViewToolCoordinator coordinator;
        private readonly Func<RoomDefinition> getActiveRoom;
        private readonly Action onStateChanged;

        private bool showToolbar = true;
        private bool isRegistered;

        public bool ShowToolbar
        {
            get => showToolbar;
            set
            {
                if (showToolbar == value) return;
                showToolbar = value;
                SceneView.RepaintAll();
            }
        }

        public RRSSceneViewToolbarOverlay(
            RRSSceneViewToolCoordinator coordinator,
            Func<RoomDefinition> getActiveRoom,
            Action onStateChanged)
        {
            this.coordinator = coordinator;
            this.getActiveRoom = getActiveRoom;
            this.onStateChanged = onStateChanged;
        }

        public void Register()
        {
            if (isRegistered) return;
            SceneView.duringSceneGui -= OnSceneGUI;
            SceneView.duringSceneGui += OnSceneGUI;
            isRegistered = true;
        }

        public void Unregister()
        {
            if (!isRegistered) return;
            SceneView.duringSceneGui -= OnSceneGUI;
            isRegistered = false;
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            Event evt = Event.current;
            if (evt.type == EventType.KeyDown &&
                evt.keyCode == KeyCode.Escape &&
                coordinator != null &&
                coordinator.ActiveTool != RRSSceneViewToolMode.None)
            {
                coordinator.DeactivateAllTools();
                onStateChanged?.Invoke();
                evt.Use();
                return;
            }

            if (!showToolbar || coordinator == null)
            {
                return;
            }

            RoomDefinition room = getActiveRoom?.Invoke();
            RRSRoomRoot roomRoot = room != null ? RoomRootManager.FindRoomRoot(room) : null;

            Handles.BeginGUI();
            GUILayout.BeginArea(new Rect(10f, 10f, 560f, 52f));
            GUILayout.BeginHorizontal(EditorStyles.toolbar);

            string roomLabel = room != null ? $"RRS: {room.RoomName}" : "RRS: No Room";
            GUILayout.Label(roomLabel, EditorStyles.boldLabel, GUILayout.MaxWidth(130f));

            GUI.enabled = roomRoot != null;
            if (GUILayout.Button("Focus", EditorStyles.toolbarButton, GUILayout.Width(46f)))
            {
                RoomRootManager.FocusRoomInSceneView(roomRoot);
            }

            string isoLabel = coordinator.IsRoomIsolated ? "Restore" : "Isolate";
            if (GUILayout.Button(isoLabel, EditorStyles.toolbarButton, GUILayout.Width(52f)))
            {
                if (coordinator.IsRoomIsolated)
                {
                    coordinator.RestoreAllRooms();
                }
                else
                {
                    coordinator.IsolateRoom(roomRoot);
                }

                onStateChanged?.Invoke();
            }

            GUI.enabled = true;

            DrawToolButton("Off", RRSSceneViewToolMode.None);
            DrawToolButton("Layout", RRSSceneViewToolMode.Layout);
            DrawToolButton("Walls", RRSSceneViewToolMode.Walls);
            DrawToolButton("Details", RRSSceneViewToolMode.Details);
            DrawToolButton("Floor", RRSSceneViewToolMode.Floor);
            DrawToolButton("Ceiling", RRSSceneViewToolMode.Ceiling);
            DrawToolButton("Lights", RRSSceneViewToolMode.Lighting);

            if (coordinator.ActiveTool != RRSSceneViewToolMode.None)
            {
                if (GUILayout.Button("Cancel", EditorStyles.toolbarButton, GUILayout.Width(50f)))
                {
                    coordinator.DeactivateAllTools();
                    onStateChanged?.Invoke();
                }
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            Handles.EndGUI();
        }

        private void DrawToolButton(string label, RRSSceneViewToolMode mode)
        {
            bool isActive = coordinator.ActiveTool == mode;
            bool next = GUILayout.Toggle(isActive, label, EditorStyles.toolbarButton, GUILayout.Width(48f));
            if (next && !isActive)
            {
                coordinator.ActivateTool(mode);
                onStateChanged?.Invoke();
            }
        }
    }
}
