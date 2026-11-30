using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Editor UI panel for Phase 4E Room Layout Validation.
    /// Runs strictly on-demand via Validate Room and never modifies scene objects.
    /// </summary>
    public sealed class RRSLayoutValidationPanel
    {
        private readonly RRSSceneViewValidationOverlay overlay;

        private RoomDefinition activeRoom;
        private LayoutValidationReport currentReport;
        private bool groupByObject;

        private Label summaryLabel;
        private Toggle highlightsToggle;
        private Toggle groupByObjectToggle;
        private Button validateButton;
        private Button clearButton;
        private VisualElement resultsContainer;

        public RRSLayoutValidationPanel(RRSSceneViewValidationOverlay overlay)
        {
            this.overlay = overlay;
        }

        public VisualElement Build(VisualElement panel)
        {
            var buttonRow = new VisualElement();
            buttonRow.style.flexDirection = FlexDirection.Row;
            buttonRow.style.marginBottom = 6f;

            validateButton = new Button(RunValidation) { text = "Validate Room" };
            validateButton.style.flexGrow = 1f;
            validateButton.style.marginRight = 4f;
            buttonRow.Add(validateButton);

            clearButton = new Button(ClearResults) { text = "Clear Results" };
            clearButton.style.width = 100f;
            buttonRow.Add(clearButton);

            panel.Add(buttonRow);

            var optionsRow = new VisualElement();
            optionsRow.style.flexDirection = FlexDirection.Row;
            optionsRow.style.marginBottom = 6f;

            highlightsToggle = new Toggle("SceneView Highlights")
            {
                value = overlay == null || overlay.ShowHighlights
            };
            highlightsToggle.style.marginRight = 12f;
            highlightsToggle.RegisterValueChangedCallback(evt =>
            {
                if (overlay != null)
                {
                    overlay.ShowHighlights = evt.newValue;
                }
            });
            optionsRow.Add(highlightsToggle);

            groupByObjectToggle = new Toggle("Group by Object") { value = false };
            groupByObjectToggle.RegisterValueChangedCallback(evt =>
            {
                groupByObject = evt.newValue;
                RebuildResultsUI();
            });
            optionsRow.Add(groupByObjectToggle);

            panel.Add(optionsRow);

            summaryLabel = new Label("Click 'Validate Room' to inspect placed furniture.");
            summaryLabel.style.fontSize = 11f;
            summaryLabel.style.marginBottom = 6f;
            summaryLabel.style.whiteSpace = WhiteSpace.Normal;
            panel.Add(summaryLabel);

            resultsContainer = new VisualElement();
            panel.Add(resultsContainer);

            RefreshButtons();
            return panel;
        }

        public void SetRoom(RoomDefinition room)
        {
            if (activeRoom != room)
            {
                activeRoom = room;
                ClearResults();
            }
            else
            {
                RefreshButtons();
            }
        }

        public void RunValidation()
        {
            if (activeRoom == null)
            {
                ClearResults();
                return;
            }

            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(activeRoom);
            currentReport = RRSLayoutValidator.ValidateRoomLayout(roomRoot);
            overlay?.SetReport(currentReport);
            RebuildResultsUI();
            RefreshButtons();
        }

        public void ClearResults()
        {
            currentReport = null;
            overlay?.Clear();
            RebuildResultsUI();
            RefreshButtons();
        }

        private void RefreshButtons()
        {
            bool hasRoom = activeRoom != null;
            validateButton?.SetEnabled(hasRoom);
            clearButton?.SetEnabled(currentReport != null);
        }

        private void RebuildResultsUI()
        {
            if (resultsContainer == null || summaryLabel == null)
            {
                return;
            }

            resultsContainer.Clear();

            if (activeRoom == null)
            {
                summaryLabel.text = "No room loaded.";
                summaryLabel.style.color = new Color(0.7f, 0.72f, 0.75f, 1f);
                return;
            }

            if (currentReport == null)
            {
                summaryLabel.text = "Click 'Validate Room' to inspect placed furniture layout.";
                summaryLabel.style.color = new Color(0.75f, 0.77f, 0.8f, 1f);
                return;
            }

            if (!currentReport.HasIssues)
            {
                summaryLabel.text = $"Inspected {currentReport.InspectedObjectCount} furniture item(s) — no layout issues found.";
                summaryLabel.style.color = new Color(0.45f, 0.85f, 0.55f, 1f);
                return;
            }

            summaryLabel.text =
                $"Inspected {currentReport.InspectedObjectCount} item(s) | " +
                $"Errors: {currentReport.ErrorCount} | Warnings: {currentReport.WarningCount} | Info: {currentReport.InfoCount}";
            summaryLabel.style.color = currentReport.ErrorCount > 0
                ? new Color(0.95f, 0.45f, 0.42f, 1f)
                : currentReport.WarningCount > 0
                    ? new Color(0.96f, 0.78f, 0.35f, 1f)
                    : new Color(0.55f, 0.80f, 0.98f, 1f);

            if (groupByObject)
            {
                RenderGroupedByObject();
            }
            else
            {
                RenderGroupedBySeverity();
            }
        }

        private void RenderGroupedBySeverity()
        {
            RenderSeverityGroup("Errors", LayoutIssueSeverity.Error);
            RenderSeverityGroup("Warnings", LayoutIssueSeverity.Warning);
            RenderSeverityGroup("Info", LayoutIssueSeverity.Info);
        }

        private void RenderSeverityGroup(string title, LayoutIssueSeverity severity)
        {
            List<LayoutValidationIssue> matching = new List<LayoutValidationIssue>();
            for (int i = 0; i < currentReport.Issues.Count; i++)
            {
                if (currentReport.Issues[i].Severity == severity)
                {
                    matching.Add(currentReport.Issues[i]);
                }
            }

            if (matching.Count == 0)
            {
                return;
            }

            var header = new Label($"{title} ({matching.Count})");
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.fontSize = 11f;
            header.style.marginTop = 4f;
            header.style.marginBottom = 2f;
            resultsContainer.Add(header);

            for (int i = 0; i < matching.Count; i++)
            {
                resultsContainer.Add(CreateIssueRow(matching[i]));
            }
        }

        private void RenderGroupedByObject()
        {
            var groups = new Dictionary<string, List<LayoutValidationIssue>>();
            var order = new List<string>();

            for (int i = 0; i < currentReport.Issues.Count; i++)
            {
                LayoutValidationIssue issue = currentReport.Issues[i];
                string key = issue.AffectedObjectName;
                if (!groups.TryGetValue(key, out List<LayoutValidationIssue> list))
                {
                    list = new List<LayoutValidationIssue>();
                    groups[key] = list;
                    order.Add(key);
                }

                list.Add(issue);
            }

            for (int i = 0; i < order.Count; i++)
            {
                string key = order[i];
                List<LayoutValidationIssue> list = groups[key];

                var header = new Label($"{key} ({list.Count})");
                header.style.unityFontStyleAndWeight = FontStyle.Bold;
                header.style.fontSize = 11f;
                header.style.marginTop = 4f;
                header.style.marginBottom = 2f;
                resultsContainer.Add(header);

                for (int j = 0; j < list.Count; j++)
                {
                    resultsContainer.Add(CreateIssueRow(list[j]));
                }
            }
        }

        private static VisualElement CreateIssueRow(LayoutValidationIssue issue)
        {
            var box = new VisualElement();
            box.style.backgroundColor = new Color(0.15f, 0.15f, 0.16f, 1f);
            box.style.borderLeftWidth = 3f;
            box.style.borderLeftColor = GetSeverityColor(issue.Severity);
            box.style.borderTopLeftRadius = 3f;
            box.style.borderBottomLeftRadius = 3f;
            box.style.borderTopRightRadius = 3f;
            box.style.borderBottomRightRadius = 3f;
            box.style.paddingLeft = 8f;
            box.style.paddingRight = 8f;
            box.style.paddingTop = 5f;
            box.style.paddingBottom = 5f;
            box.style.marginBottom = 4f;

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;

            var tagLabel = new Label($"[{issue.Severity}] {issue.Category} — {issue.AffectedObjectName}");
            tagLabel.style.fontSize = 10f;
            tagLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            tagLabel.style.color = GetSeverityColor(issue.Severity);
            topRow.Add(tagLabel);

            if (issue.AffectedObject != null)
            {
                var actions = new VisualElement();
                actions.style.flexDirection = FlexDirection.Row;

                var selectBtn = new Button(() =>
                {
                    Selection.activeGameObject = issue.AffectedObject;
                    EditorGUIUtility.PingObject(issue.AffectedObject);
                })
                { text = "Select" };
                selectBtn.style.fontSize = 10f;
                selectBtn.style.height = 18f;
                selectBtn.style.marginRight = 3f;
                actions.Add(selectBtn);

                var focusBtn = new Button(() =>
                {
                    Selection.activeGameObject = issue.AffectedObject;
                    EditorGUIUtility.PingObject(issue.AffectedObject);
                    if (SceneView.lastActiveSceneView != null)
                    {
                        SceneView.lastActiveSceneView.FrameSelected();
                    }
                })
                { text = "Focus" };
                focusBtn.style.fontSize = 10f;
                focusBtn.style.height = 18f;
                actions.Add(focusBtn);

                topRow.Add(actions);
            }

            box.Add(topRow);

            var msgLabel = new Label(issue.Message);
            msgLabel.style.fontSize = 11f;
            msgLabel.style.whiteSpace = WhiteSpace.Normal;
            msgLabel.style.marginTop = 2f;
            box.Add(msgLabel);

            if (!string.IsNullOrEmpty(issue.SuggestedFix))
            {
                var fixLabel = new Label($"Fix: {issue.SuggestedFix}");
                fixLabel.style.fontSize = 10f;
                fixLabel.style.color = new Color(0.68f, 0.72f, 0.76f, 1f);
                fixLabel.style.whiteSpace = WhiteSpace.Normal;
                fixLabel.style.marginTop = 2f;
                box.Add(fixLabel);
            }

            return box;
        }

        private static Color GetSeverityColor(LayoutIssueSeverity severity)
        {
            switch (severity)
            {
                case LayoutIssueSeverity.Error:
                    return new Color(0.95f, 0.35f, 0.32f, 1f);
                case LayoutIssueSeverity.Warning:
                    return new Color(0.96f, 0.75f, 0.25f, 1f);
                case LayoutIssueSeverity.Info:
                default:
                    return new Color(0.45f, 0.78f, 0.98f, 1f);
            }
        }
    }
}
