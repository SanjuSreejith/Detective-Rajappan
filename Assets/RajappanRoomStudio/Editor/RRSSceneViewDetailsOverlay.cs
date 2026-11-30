using System;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Toggleable Editor-only SceneView overlay for selecting, previewing, positioning, and rotating
    /// Phase 6D Pillars and Decorative Beams inside the active RRSRoomRoot.
    /// </summary>
    public sealed class RRSSceneViewDetailsOverlay
    {
        private readonly Action onDetailTransformEdited;

        private RoomDefinition activeRoom;
        private bool showDetailsHandles;
        private bool isRegistered;
        private string selectedElementId = string.Empty;

        public bool ShowDetailsHandles
        {
            get => showDetailsHandles;
            set
            {
                if (showDetailsHandles == value) return;
                showDetailsHandles = value;
                UpdateRegistration();
                SceneView.RepaintAll();
            }
        }

        public RRSSceneViewDetailsOverlay(Action onDetailTransformEdited)
        {
            this.onDetailTransformEdited = onDetailTransformEdited;
        }

        public void SetRoom(RoomDefinition room)
        {
            if (activeRoom != room)
            {
                activeRoom = room;
                selectedElementId = string.Empty;
            }

            UpdateRegistration();
            SceneView.RepaintAll();
        }

        public void SelectElement(string elementId)
        {
            selectedElementId = elementId ?? string.Empty;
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
            bool shouldRegister = showDetailsHandles && activeRoom != null;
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
            if (!showDetailsHandles || activeRoom == null) return;

            RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
            if (root == null) return;

            RoomArchitecturalDetailsConfig details = activeRoom.ArchitecturalDetails;
            Matrix4x4 prevMatrix = Handles.matrix;
            Color prevColor = Handles.color;
            Handles.matrix = root.transform.localToWorldMatrix;

            for (int i = 0; i < details.Pillars.Count; i++)
            {
                RoomPillarConfig p = details.Pillars[i];
                if (p == null) continue;
                bool isSelected = p.PillarId == selectedElementId;
                float d = p.Shape == RoomPillarShape.Square ? p.Width : p.Depth;
                Vector3 size = new Vector3(Mathf.Max(0.05f, p.Width), Mathf.Max(0.1f, p.Height), Mathf.Max(0.05f, d));

                DrawElementPreview(p.PillarId, p.PillarName, p.LocalPosition, p.YawDegrees, size, isSelected, new Color(0.35f, 0.85f, 0.95f, 0.9f));
                if (isSelected)
                {
                    DrawElementHandles(p.PillarName, p.LocalPosition, p.YawDegrees, (pos, yaw) =>
                    {
                        Undo.RecordObject(activeRoom, $"Move Pillar ({p.PillarName})");
                        p.LocalPosition = pos;
                        p.YawDegrees = yaw;
                        EditorUtility.SetDirty(activeRoom);
                        onDetailTransformEdited?.Invoke();
                    });
                }
            }

            for (int i = 0; i < details.Beams.Count; i++)
            {
                RoomBeamConfig b = details.Beams[i];
                if (b == null) continue;
                bool isSelected = b.BeamId == selectedElementId;
                Vector3 size = new Vector3(Mathf.Max(0.05f, b.Width), Mathf.Max(0.05f, b.Height), Mathf.Max(0.1f, b.Length));

                DrawElementPreview(b.BeamId, b.BeamName, b.LocalPosition, b.YawDegrees, size, isSelected, new Color(0.95f, 0.72f, 0.30f, 0.9f));
                if (isSelected)
                {
                    DrawElementHandles(b.BeamName, b.LocalPosition, b.YawDegrees, (pos, yaw) =>
                    {
                        Undo.RecordObject(activeRoom, $"Move Beam ({b.BeamName})");
                        b.LocalPosition = pos;
                        b.YawDegrees = yaw;
                        EditorUtility.SetDirty(activeRoom);
                        onDetailTransformEdited?.Invoke();
                    });
                }
            }

            Handles.matrix = prevMatrix;
            Handles.color = prevColor;
        }

        private void DrawElementPreview(
            string id,
            string label,
            Vector3 localPos,
            float yawDegrees,
            Vector3 size,
            bool isSelected,
            Color baseColor)
        {
            Matrix4x4 prev = Handles.matrix;
            Handles.matrix = prev * Matrix4x4.TRS(localPos, Quaternion.Euler(0f, yawDegrees, 0f), Vector3.one);
            Handles.color = isSelected ? new Color(1f, 0.92f, 0.35f, 1f) : baseColor;

            Vector3 center = new Vector3(0f, size.y * 0.5f, 0f);
            if (Event.current.type == EventType.Repaint)
            {
                Handles.DrawWireCube(center, size);
                Handles.Label(new Vector3(0f, size.y + 0.15f, 0f), label);
            }

            float handleSize = HandleUtility.GetHandleSize(center) * 0.12f;
            if (Handles.Button(center, Quaternion.identity, handleSize, handleSize * 1.4f, Handles.SphereHandleCap))
            {
                selectedElementId = id;
                onDetailTransformEdited?.Invoke();
                SceneView.RepaintAll();
            }

            Handles.matrix = prev;
        }

        private static void DrawElementHandles(
            string label,
            Vector3 localPos,
            float yawDegrees,
            Action<Vector3, float> onChanged)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);

            EditorGUI.BeginChangeCheck();
            Vector3 newPos = Handles.PositionHandle(localPos, rot);
            if (EditorGUI.EndChangeCheck())
            {
                onChanged?.Invoke(newPos, yawDegrees);
            }

            EditorGUI.BeginChangeCheck();
            float discRadius = HandleUtility.GetHandleSize(localPos) * 0.7f;
            Quaternion newRot = Handles.Disc(rot, localPos, Vector3.up, discRadius, false, 0f);
            if (EditorGUI.EndChangeCheck())
            {
                onChanged?.Invoke(localPos, newRot.eulerAngles.y);
            }
        }
    }
}
