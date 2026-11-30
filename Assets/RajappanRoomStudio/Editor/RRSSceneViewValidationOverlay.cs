using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Optional Editor-only SceneView overlay that renders non-persistent wireframe highlights
    /// for Phase 4E room layout validation issues.
    /// </summary>
    public sealed class RRSSceneViewValidationOverlay
    {
        private bool isRegistered;
        private bool showHighlights = true;
        private LayoutValidationReport currentReport;

        public bool ShowHighlights
        {
            get => showHighlights;
            set
            {
                if (showHighlights == value)
                {
                    return;
                }

                showHighlights = value;
                UpdateRegistration();
                SceneView.RepaintAll();
            }
        }

        public void SetReport(LayoutValidationReport report)
        {
            currentReport = report;
            UpdateRegistration();
            SceneView.RepaintAll();
        }

        public void Clear()
        {
            currentReport = null;
            UpdateRegistration();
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
            bool shouldBeRegistered = showHighlights && currentReport != null && currentReport.HasIssues;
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
            if (!showHighlights || currentReport == null || currentReport.RoomRoot == null)
            {
                return;
            }

            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            Matrix4x4 previousMatrix = Handles.matrix;
            Color previousColor = Handles.color;

            Handles.matrix = currentReport.RoomRoot.transform.localToWorldMatrix;

            for (int i = 0; i < currentReport.Issues.Count; i++)
            {
                LayoutValidationIssue issue = currentReport.Issues[i];
                if (!issue.HasHighlightBounds)
                {
                    continue;
                }

                Handles.color = GetSeverityColor(issue.Severity);
                Vector3 size = Vector3.Max(issue.RoomLocalHighlightBounds.size, Vector3.one * 0.05f);
                Handles.DrawWireCube(issue.RoomLocalHighlightBounds.center, size);
            }

            Handles.matrix = previousMatrix;
            Handles.color = previousColor;
        }

        private static Color GetSeverityColor(LayoutIssueSeverity severity)
        {
            switch (severity)
            {
                case LayoutIssueSeverity.Error:
                    return new Color(0.95f, 0.28f, 0.24f, 0.95f);
                case LayoutIssueSeverity.Warning:
                    return new Color(0.98f, 0.72f, 0.18f, 0.95f);
                case LayoutIssueSeverity.Info:
                default:
                    return new Color(0.35f, 0.75f, 0.98f, 0.90f);
            }
        }
    }
}
