using System.Collections.Generic;
using DetectiveRajappan.PivotEditor;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

namespace DetectiveRajappan.PivotEditor.Editor
{
    public sealed class PivotEditorWindow : EditorWindow
    {
        private string statusMessage;

        [MenuItem("Tools/Pivot Editor/Open Pivot Editor")]
        private static void Open()
        {
            GetWindow<PivotEditorWindow>("Pivot Editor");
        }

        [MenuItem("Tools/Pivot Editor/Create Handles for Selection")]
        private static void CreateHandlesForSelection()
        {
            var window = GetWindow<PivotEditorWindow>("Pivot Editor");
            window.CreateHandles();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Pivot Editor", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Create a wrapper for the selected object, then move the Scene view handle. The mesh, object components, and their visible world position stay in place. For prefab instances, select the instance root.",
                MessageType.Info);

            var selectionCount = PivotWrapperUtility.GetTopLevelSelectedObjects().Count;
            var markers = PivotWrapperUtility.GetSelectedTopLevelMarkers();
            var allAreHandles = selectionCount > 0 && markers.Count == selectionCount;

            using (new EditorGUI.DisabledScope(selectionCount == 0))
            {
                if (GUILayout.Button(allAreHandles ? "Select Pivot Tool" : "Create Pivot Handle(s)"))
                {
                    if (allAreHandles)
                        ActivateTool();
                    else
                        CreateHandles();
                }
            }

            using (new EditorGUI.DisabledScope(!allAreHandles))
            {
                if (GUILayout.Button("Remove Pivot Handle(s)"))
                    RemoveHandles(markers);
            }

            if (!string.IsNullOrEmpty(statusMessage))
                EditorGUILayout.HelpBox(statusMessage, MessageType.Warning);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Selection", $"{selectionCount} top-level object(s)");
            if (allAreHandles)
                EditorGUILayout.LabelField("Ready", "Use the position gizmo in the Scene view.");
        }

        private void CreateHandles()
        {
            var selectedObjects = PivotWrapperUtility.GetTopLevelSelectedObjects();
            if (selectedObjects.Count == 0)
            {
                statusMessage = "Select one or more GameObjects in the Hierarchy.";
                return;
            }

            var wrappers = new List<GameObject>();
            var failures = new List<string>();
            foreach (var selected in selectedObjects)
            {
                if (!PivotWrapperUtility.TryCreateWrapper(selected, out var marker, out var error))
                {
                    failures.Add($"{selected.name}: {error}");
                    continue;
                }

                wrappers.Add(marker.gameObject);
            }

            if (wrappers.Count > 0)
            {
                Selection.objects = wrappers.ToArray();
                ActivateTool();
            }

            statusMessage = failures.Count == 0 ? null : string.Join("\n", failures);
            Repaint();
        }

        private void RemoveHandles(IReadOnlyList<PivotRootMarker> markers)
        {
            var failures = new List<string>();
            var restored = new List<GameObject>();
            foreach (var marker in markers)
            {
                var content = marker != null ? marker.ContentRoot : null;
                var contentObject = content != null ? content.gameObject : null;
                if (!PivotWrapperUtility.TryRestoreWrapper(marker, out var error))
                {
                    failures.Add(error);
                    continue;
                }

                if (contentObject != null)
                    restored.Add(contentObject);
            }

            if (restored.Count > 0)
                Selection.objects = restored.ToArray();
            statusMessage = failures.Count == 0 ? null : string.Join("\n", failures);
            Repaint();
        }

        private static void ActivateTool()
        {
            ToolManager.SetActiveTool<PivotEditorTool>();
        }
    }
}
