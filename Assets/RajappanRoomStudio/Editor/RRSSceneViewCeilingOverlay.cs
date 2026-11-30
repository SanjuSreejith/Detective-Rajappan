using System;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Toggleable Editor-only SceneView overlay for previewing ceiling styles (Beam, Panel, Inset, Decorative)
    /// and editing Inset dimensions in room-local space.
    /// </summary>
    public sealed class RRSSceneViewCeilingOverlay
    {
        private readonly Action onCeilingMutated;

        private RoomDefinition activeRoom;
        private bool showCeilingPreview;
        private bool isRegistered;

        public bool ShowCeilingPreview
        {
            get => showCeilingPreview;
            set
            {
                if (showCeilingPreview == value) return;
                showCeilingPreview = value;
                UpdateRegistration();
                SceneView.RepaintAll();
            }
        }

        public RRSSceneViewCeilingOverlay(Action onCeilingMutated)
        {
            this.onCeilingMutated = onCeilingMutated;
        }

        public void SetRoom(RoomDefinition room)
        {
            activeRoom = room;
            UpdateRegistration();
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
            bool shouldRegister = showCeilingPreview && activeRoom != null;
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
            if (!showCeilingPreview || activeRoom == null || !activeRoom.GenerateCeiling) return;

            RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
            if (root == null) return;

            RoomCeilingDesignConfig c = activeRoom.CeilingDesign;
            float y = c.ResolveCeilingHeight(activeRoom);

            Matrix4x4 prevMatrix = Handles.matrix;
            Color prevColor = Handles.color;
            Handles.matrix = root.transform.localToWorldMatrix;

            if (Event.current.type == EventType.Repaint)
            {
                DrawCeilingGuides(activeRoom.Width, activeRoom.Length, y, c);
            }

            if (c.Style == RoomCeilingStyle.Inset)
            {
                DrawInsetHandles(y, c);
            }

            Handles.matrix = prevMatrix;
            Handles.color = prevColor;
        }

        private static void DrawCeilingGuides(float width, float length, float y, RoomCeilingDesignConfig c)
        {
            Handles.color = new Color(0.55f, 0.85f, 0.98f, 0.75f);
            float halfW = width * 0.5f;
            float halfL = length * 0.5f;

            switch (c.Style)
            {
                case RoomCeilingStyle.Beam:
                {
                    float spacing = Mathf.Max(0.25f, c.BeamSpacing);
                    if (c.BeamDirection == RoomCeilingBeamDirection.AlongX || c.BeamDirection == RoomCeilingBeamDirection.CrossGrid)
                    {
                        int count = Mathf.Max(1, Mathf.FloorToInt(length / spacing));
                        float startZ = -((count - 1) * spacing) * 0.5f;
                        for (int i = 0; i < count; i++)
                        {
                            float z = startZ + i * spacing;
                            Handles.DrawLine(new Vector3(-halfW, y, z), new Vector3(halfW, y, z));
                        }
                    }

                    if (c.BeamDirection == RoomCeilingBeamDirection.AlongZ || c.BeamDirection == RoomCeilingBeamDirection.CrossGrid)
                    {
                        int count = Mathf.Max(1, Mathf.FloorToInt(width / spacing));
                        float startX = -((count - 1) * spacing) * 0.5f;
                        for (int i = 0; i < count; i++)
                        {
                            float x = startX + i * spacing;
                            Handles.DrawLine(new Vector3(x, y, -halfL), new Vector3(x, y, halfL));
                        }
                    }
                    break;
                }

                case RoomCeilingStyle.Inset:
                {
                    Handles.DrawWireCube(
                        new Vector3(0f, y - c.InsetDepth * 0.5f, 0f),
                        new Vector3(c.InsetWidth, c.InsetDepth, c.InsetLength));
                    Handles.Label(new Vector3(0f, y + 0.1f, 0f), $"Inset {c.InsetWidth:0.##}m x {c.InsetLength:0.##}m");
                    break;
                }

                case RoomCeilingStyle.Panel:
                case RoomCeilingStyle.Decorative:
                default:
                {
                    Handles.DrawWireCube(new Vector3(0f, y, 0f), new Vector3(width, 0.02f, length));
                    break;
                }
            }
        }

        private void DrawInsetHandles(float y, RoomCeilingDesignConfig c)
        {
            float handleSize = HandleUtility.GetHandleSize(new Vector3(0f, y, 0f)) * 0.12f;
            Handles.color = new Color(1f, 0.92f, 0.35f, 1f);

            // +X edge handle for InsetWidth
            Vector3 rightEdge = new Vector3(c.InsetWidth * 0.5f, y, 0f);
            EditorGUI.BeginChangeCheck();
            Vector3 newRight = Handles.Slider(rightEdge, Vector3.right, handleSize * 4f, Handles.CubeHandleCap, 0f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(activeRoom, "Resize Ceiling Inset Width");
                c.InsetWidth = Mathf.Clamp(Mathf.Round(newRight.x * 2f * 100f) * 0.01f, 0.2f, activeRoom.Width - 0.1f);
                EditorUtility.SetDirty(activeRoom);
                onCeilingMutated?.Invoke();
            }

            // +Z edge handle for InsetLength
            Vector3 frontEdge = new Vector3(0f, y, c.InsetLength * 0.5f);
            EditorGUI.BeginChangeCheck();
            Vector3 newFront = Handles.Slider(frontEdge, Vector3.forward, handleSize * 4f, Handles.CubeHandleCap, 0f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(activeRoom, "Resize Ceiling Inset Length");
                c.InsetLength = Mathf.Clamp(Mathf.Round(newFront.z * 2f * 100f) * 0.01f, 0.2f, activeRoom.Length - 0.1f);
                EditorUtility.SetDirty(activeRoom);
                onCeilingMutated?.Invoke();
            }
        }
    }
}
