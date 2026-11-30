using System;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Toggleable Editor-only SceneView overlay for previewing floor tile patterns
    /// and selecting/moving/rotating Floor Surface Zones in room-local space.
    /// </summary>
    public sealed class RRSSceneViewFloorOverlay
    {
        private readonly Action onFloorMutated;

        private RoomDefinition activeRoom;
        private bool showFloorPreview;
        private bool isRegistered;
        private string selectedZoneId = string.Empty;

        public bool ShowFloorPreview
        {
            get => showFloorPreview;
            set
            {
                if (showFloorPreview == value) return;
                showFloorPreview = value;
                UpdateRegistration();
                SceneView.RepaintAll();
            }
        }

        public RRSSceneViewFloorOverlay(Action onFloorMutated)
        {
            this.onFloorMutated = onFloorMutated;
        }

        public void SetRoom(RoomDefinition room)
        {
            if (activeRoom != room)
            {
                activeRoom = room;
                selectedZoneId = string.Empty;
            }

            UpdateRegistration();
            SceneView.RepaintAll();
        }

        public void SelectZone(string zoneId)
        {
            selectedZoneId = zoneId ?? string.Empty;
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
            bool shouldRegister = showFloorPreview && activeRoom != null;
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
            if (!showFloorPreview || activeRoom == null) return;

            RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
            if (root == null) return;

            Matrix4x4 prevMatrix = Handles.matrix;
            Color prevColor = Handles.color;
            Handles.matrix = root.transform.localToWorldMatrix;

            if (Event.current.type == EventType.Repaint &&
                activeRoom.FloorSurface.PrimarySurface.SurfaceMode != RoomFloorSurfaceMode.Standard)
            {
                DrawPatternPreviewGrid(activeRoom.Width, activeRoom.Length, activeRoom.FloorSurface.PrimarySurface);
            }

            DrawZones(activeRoom.FloorSurface);

            Handles.matrix = prevMatrix;
            Handles.color = prevColor;
        }

        private static void DrawPatternPreviewGrid(float width, float length, RoomFloorSurfaceSettings s)
        {
            float stepX = Mathf.Max(0.15f, s.TileWidth + Mathf.Max(0f, s.GroutWidth));
            float stepZ = Mathf.Max(0.15f, s.TileLength + Mathf.Max(0f, s.GroutWidth));
            float halfW = width * 0.5f;
            float halfL = length * 0.5f;

            Handles.color = new Color(0.45f, 0.85f, 0.95f, 0.35f);
            int maxLines = 40;

            int countX = Mathf.Min(maxLines, Mathf.FloorToInt(width / stepX));
            for (int i = -countX / 2; i <= countX / 2; i++)
            {
                float x = Mathf.Clamp(i * stepX, -halfW, halfW);
                Handles.DrawLine(new Vector3(x, 0.015f, -halfL), new Vector3(x, 0.015f, halfL));
            }

            int countZ = Mathf.Min(maxLines, Mathf.FloorToInt(length / stepZ));
            for (int i = -countZ / 2; i <= countZ / 2; i++)
            {
                float z = Mathf.Clamp(i * stepZ, -halfL, halfL);
                Handles.DrawLine(new Vector3(-halfW, 0.015f, z), new Vector3(halfW, 0.015f, z));
            }
        }

        private void DrawZones(RoomFloorConfig floorCfg)
        {
            for (int i = 0; i < floorCfg.Zones.Count; i++)
            {
                RoomFloorZoneConfig z = floorCfg.Zones[i];
                if (z == null) continue;

                bool isSelected = z.ZoneId == selectedZoneId;
                Vector3 center = new Vector3(z.LocalCenter.x, 0.02f, z.LocalCenter.y);
                Quaternion rot = Quaternion.Euler(0f, z.YawDegrees, 0f);

                Matrix4x4 prev = Handles.matrix;
                Handles.matrix = prev * Matrix4x4.TRS(center, rot, Vector3.one);
                Handles.color = isSelected ? new Color(1f, 0.92f, 0.35f, 1f) : new Color(0.35f, 0.90f, 0.60f, 0.85f);

                if (Event.current.type == EventType.Repaint)
                {
                    Handles.DrawWireCube(Vector3.zero, new Vector3(Mathf.Max(0.1f, z.Size.x), 0.02f, Mathf.Max(0.1f, z.Size.y)));
                    Handles.Label(Vector3.up * 0.1f, z.ZoneName);
                }

                float btnSize = HandleUtility.GetHandleSize(Vector3.zero) * 0.12f;
                if (Handles.Button(Vector3.zero, Quaternion.identity, btnSize, btnSize * 1.4f, Handles.DotHandleCap))
                {
                    selectedZoneId = z.ZoneId;
                    onFloorMutated?.Invoke();
                    SceneView.RepaintAll();
                }

                Handles.matrix = prev;

                if (isSelected)
                {
                    EditorGUI.BeginChangeCheck();
                    float hSize = HandleUtility.GetHandleSize(center) * 0.15f;
                    Vector3 newCenter = Handles.Slider2D(center, Vector3.up, Vector3.right, Vector3.forward, hSize, Handles.RectangleHandleCap, 0f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(activeRoom, $"Move Floor Zone ({z.ZoneName})");
                        z.LocalCenter = new Vector2(newCenter.x, newCenter.z);
                        EditorUtility.SetDirty(activeRoom);
                        onFloorMutated?.Invoke();
                    }

                    EditorGUI.BeginChangeCheck();
                    float discRadius = HandleUtility.GetHandleSize(center) * 0.7f;
                    Quaternion newRot = Handles.Disc(rot, center, Vector3.up, discRadius, false, 0f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(activeRoom, $"Rotate Floor Zone ({z.ZoneName})");
                        z.YawDegrees = newRot.eulerAngles.y;
                        EditorUtility.SetDirty(activeRoom);
                        onFloorMutated?.Invoke();
                    }
                }
            }
        }
    }
}
