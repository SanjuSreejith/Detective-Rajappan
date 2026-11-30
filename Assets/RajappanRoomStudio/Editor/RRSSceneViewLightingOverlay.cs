using System;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Toggleable Editor-only SceneView overlay for visualizing, selecting, positioning,
    /// and rotating Phase 7A room lights in room-local space.
    /// </summary>
    public sealed class RRSSceneViewLightingOverlay
    {
        private readonly Action<string> onLightSelected;
        private readonly Action onLightEdited;

        private RoomDefinition activeRoom;
        private string selectedLightId = string.Empty;
        private bool showLightingGuides;
        private bool isRegistered;

        public bool ShowLightingGuides
        {
            get => showLightingGuides;
            set
            {
                if (showLightingGuides == value) return;
                showLightingGuides = value;
                UpdateRegistration();
                SceneView.RepaintAll();
            }
        }

        public RRSSceneViewLightingOverlay(Action<string> onLightSelected, Action onLightEdited)
        {
            this.onLightSelected = onLightSelected;
            this.onLightEdited = onLightEdited;
        }

        public void SetRoom(RoomDefinition room)
        {
            if (activeRoom != room)
            {
                activeRoom = room;
                selectedLightId = string.Empty;
            }

            UpdateRegistration();
            SceneView.RepaintAll();
        }

        public void SelectLight(string lightId)
        {
            selectedLightId = lightId ?? string.Empty;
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
            bool shouldRegister = showLightingGuides && activeRoom != null;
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
            if (!showLightingGuides || activeRoom == null) return;
            RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
            if (root == null) return;

            Matrix4x4 prevMatrix = Handles.matrix;
            Color prevColor = Handles.color;
            Handles.matrix = root.transform.localToWorldMatrix;

            for (int i = 0; i < activeRoom.Lighting.Lights.Count; i++)
            {
                RoomLightEntry l = activeRoom.Lighting.Lights[i];
                if (l == null) continue;

                bool isSelected = l.LightId == selectedLightId;
                Color c = isSelected ? new Color(1f, 0.92f, 0.35f, 1f) : new Color(l.Color.r, l.Color.g, l.Color.b, 0.75f);
                Handles.color = c;

                if (Event.current.type == EventType.Repaint)
                {
                    DrawLightGizmo(l, isSelected);
                }

                float hSize = HandleUtility.GetHandleSize(l.LocalPosition);
                if (Handles.Button(l.LocalPosition, Quaternion.identity, hSize * 0.12f, hSize * 0.16f, Handles.SphereHandleCap))
                {
                    selectedLightId = l.LightId;
                    onLightSelected?.Invoke(selectedLightId);
                    SceneView.RepaintAll();
                }

                if (isSelected)
                {
                    Quaternion rot = Quaternion.Euler(l.LocalEulerAngles);
                    EditorGUI.BeginChangeCheck();
                    Vector3 newPos = Handles.PositionHandle(l.LocalPosition, rot);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(activeRoom, $"Move Light ({l.LightName})");
                        l.LocalPosition = newPos;
                        EditorUtility.SetDirty(activeRoom);
                        onLightEdited?.Invoke();
                    }

                    if (l.LightType != RRSLightType.Point)
                    {
                        EditorGUI.BeginChangeCheck();
                        Quaternion newRot = Handles.RotationHandle(rot, l.LocalPosition);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(activeRoom, $"Rotate Light ({l.LightName})");
                            l.LocalEulerAngles = newRot.eulerAngles;
                            EditorUtility.SetDirty(activeRoom);
                            onLightEdited?.Invoke();
                        }
                    }
                }
            }

            Handles.matrix = prevMatrix;
            Handles.color = prevColor;
        }

        private static void DrawLightGizmo(RoomLightEntry l, bool isSelected)
        {
            Handles.Label(l.LocalPosition + Vector3.up * 0.22f, $"{l.LightName} ({l.Intensity:0.#})");

            if (l.LightType == RRSLightType.Point)
            {
                if (isSelected)
                {
                    Handles.DrawWireDisc(l.LocalPosition, Vector3.up, l.Range);
                    Handles.DrawWireDisc(l.LocalPosition, Vector3.right, l.Range);
                    Handles.DrawWireDisc(l.LocalPosition, Vector3.forward, l.Range);
                }
            }
            else if (l.LightType == RRSLightType.Spot)
            {
                Quaternion rot = Quaternion.Euler(l.LocalEulerAngles);
                Vector3 dir = rot * Vector3.forward;
                Vector3 end = l.LocalPosition + dir * l.Range;
                float radius = Mathf.Tan(Mathf.Clamp(l.SpotAngle, 1f, 179f) * 0.5f * Mathf.Deg2Rad) * l.Range;
                Handles.DrawLine(l.LocalPosition, end);
                Handles.DrawWireDisc(end, dir, radius);
            }
            else
            {
                Quaternion rot = Quaternion.Euler(l.LocalEulerAngles);
                Handles.DrawLine(l.LocalPosition, l.LocalPosition + (rot * Vector3.forward) * 1.2f);
            }
        }
    }
}
