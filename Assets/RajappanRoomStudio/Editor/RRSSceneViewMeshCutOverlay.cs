using System;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Optional SceneView preview and handle overlay for Phase 10A rectangular mesh cutting.
    /// </summary>
    public sealed class RRSSceneViewMeshCutOverlay
    {
        private readonly Action onSpecChanged;
        private MeshFilter targetFilter;
        private RRSMeshCutSpec cutSpec;
        private bool isRegistered;
        private bool showPreview = true;

        public bool ShowPreview
        {
            get => showPreview;
            set
            {
                showPreview = value;
                SceneView.RepaintAll();
            }
        }

        public RRSSceneViewMeshCutOverlay(Action onSpecChanged)
        {
            this.onSpecChanged = onSpecChanged;
        }

        public void SetTarget(MeshFilter filter, RRSMeshCutSpec spec)
        {
            targetFilter = filter;
            cutSpec = spec;
            SceneView.RepaintAll();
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
            SceneView.RepaintAll();
        }

        private void OnSceneGUI(SceneView view)
        {
            if (!showPreview || targetFilter == null || targetFilter.sharedMesh == null || cutSpec == null)
            {
                return;
            }

            Bounds b = targetFilter.sharedMesh.bounds;
            RRSMeshCuttingUtility.ResolveWallAxes(b, cutSpec.AxisMode, out Vector3 uAxis, out Vector3 vAxis, out Vector3 dAxis);

            float wallCenterU = Vector3.Dot(b.center, uAxis);
            float wallMinV = Vector3.Dot(b.min, vAxis);
            float wallMinD = Vector3.Dot(b.min, dAxis);
            float wallMaxD = Vector3.Dot(b.max, dAxis);
            float dMid = (wallMinD + wallMaxD) * 0.5f;

            float uMin = wallCenterU + cutSpec.HorizontalOffset - cutSpec.Width * 0.5f;
            float uMax = wallCenterU + cutSpec.HorizontalOffset + cutSpec.Width * 0.5f;
            float vMin = wallMinV + Mathf.Max(0f, cutSpec.VerticalOffset);
            if (cutSpec.OpeningKind == RRSMeshCutOpeningKind.Door && cutSpec.VerticalOffset <= 0.001f)
            {
                vMin = wallMinV;
            }
            float vMax = vMin + cutSpec.Height;

            Transform t = targetFilter.transform;
            Vector3 p0 = t.TransformPoint(uAxis * uMin + vAxis * vMin + dAxis * dMid);
            Vector3 p1 = t.TransformPoint(uAxis * uMin + vAxis * vMax + dAxis * dMid);
            Vector3 p2 = t.TransformPoint(uAxis * uMax + vAxis * vMax + dAxis * dMid);
            Vector3 p3 = t.TransformPoint(uAxis * uMax + vAxis * vMin + dAxis * dMid);

            Color outline = new Color(1f, 0.55f, 0.15f, 0.95f);
            Color fill = new Color(1f, 0.55f, 0.15f, 0.18f);
            Handles.DrawSolidRectangleWithOutline(new[] { p0, p1, p2, p3 }, fill, outline);

            Vector3 worldCenter = (p0 + p2) * 0.5f;
            float hSize = HandleUtility.GetHandleSize(worldCenter);
            Handles.Label(worldCenter + Vector3.up * (cutSpec.Height * 0.5f + hSize * 0.15f),
                $"Cut Preview: {cutSpec.OpeningKind} ({cutSpec.Width:0.##}m × {cutSpec.Height:0.##}m, Y={cutSpec.VerticalOffset:0.##}m)");

            Vector3 worldU = t.TransformDirection(uAxis).normalized;
            Handles.color = outline;
            EditorGUI.BeginChangeCheck();
            Vector3 movedU = Handles.Slider(worldCenter, worldU, hSize * 0.7f, Handles.ArrowHandleCap, 0f);
            if (EditorGUI.EndChangeCheck())
            {
                float delta = Vector3.Dot(t.InverseTransformPoint(movedU) - t.InverseTransformPoint(worldCenter), uAxis);
                cutSpec.HorizontalOffset = Mathf.Round((cutSpec.HorizontalOffset + delta) * 100f) * 0.01f;
                onSpecChanged?.Invoke();
            }

            Vector3 worldV = t.TransformDirection(vAxis).normalized;
            Handles.color = new Color(0.35f, 0.90f, 0.55f, 0.95f);
            EditorGUI.BeginChangeCheck();
            Vector3 movedV = Handles.Slider(worldCenter, worldV, hSize * 0.7f, Handles.ArrowHandleCap, 0f);
            if (EditorGUI.EndChangeCheck())
            {
                float delta = Vector3.Dot(t.InverseTransformPoint(movedV) - t.InverseTransformPoint(worldCenter), vAxis);
                cutSpec.VerticalOffset = Mathf.Max(0f, Mathf.Round((cutSpec.VerticalOffset + delta) * 100f) * 0.01f);
                onSpecChanged?.Invoke();
            }
        }
    }
}
