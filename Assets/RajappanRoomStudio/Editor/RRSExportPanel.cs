using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Editor UI panel for Phase 8B non-destructive room and house export.
    /// </summary>
    public sealed class RRSExportPanel
    {
        private readonly Func<RoomDefinition> getActiveRoom;
        private readonly Func<HouseDefinition> getActiveHouse;
        private readonly RRSExportConfig config = new RRSExportConfig();
        private readonly List<RRSRoomRoot> sceneRoomsCache = new List<RRSRoomRoot>();

        private EnumField scopeField;
        private EnumField modeField;
        private TextField exportNameField;
        private TextField destinationFolderField;
        private VisualElement selectedRoomsBox;
        private VisualElement selectedRoomsList;

        private Toggle preserveRootsToggle;
        private Toggle includeGeneratedToggle;
        private Toggle includeManualToggle;
        private Toggle includeFurnitureToggle;
        private Toggle includeLightingToggle;
        private Toggle simplifyHierarchyToggle;

        private Label previewMetaLabel;
        private Label previewTreeLabel;
        private Label validationSummaryLabel;
        private VisualElement validationListContainer;
        private Button exportButton;
        private Button locateButton;
        private HelpBox feedbackBox;

        private UnityEngine.Object lastExportedAsset;

        public RRSExportPanel(Func<RoomDefinition> getActiveRoom, Func<HouseDefinition> getActiveHouse)
        {
            this.getActiveRoom = getActiveRoom;
            this.getActiveHouse = getActiveHouse;
        }

        public VisualElement Build(VisualElement panel)
        {
            // 1. Target Scope & Quick Presets
            var targetCard = RRSUIStyles.CreateCard(
                "Export Target & Mode",
                "Prepare an individual room, selected rooms, or an entire house for gameplay integration without modifying source objects.");

            var quickRow = new VisualElement();
            quickRow.style.flexDirection = FlexDirection.Row;
            quickRow.style.marginBottom = 6f;
            quickRow.Add(CreateFlexBtn("Export Room", () => SetScopeAndRefresh(RRSExportTargetScope.ActiveRoom), 3f));
            quickRow.Add(CreateFlexBtn("Selected Rooms", () => SetScopeAndRefresh(RRSExportTargetScope.SelectedRooms), 3f));
            quickRow.Add(CreateFlexBtn("Export House", () => SetScopeAndRefresh(RRSExportTargetScope.ActiveHouse), 0f));
            targetCard.Add(quickRow);

            scopeField = new EnumField("Target Scope", config.TargetScope);
            scopeField.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue == null) return;
                config.TargetScope = (RRSExportTargetScope)evt.newValue;
                Refresh();
            });
            targetCard.Add(scopeField);

            modeField = new EnumField("Export Mode", config.ExportMode);
            modeField.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue == null) return;
                config.ExportMode = (RRSExportMode)evt.newValue;
                RefreshPreviewAndValidation();
            });
            targetCard.Add(modeField);

            exportNameField = new TextField("Export Name") { value = config.ExportName };
            exportNameField.RegisterValueChangedCallback(evt =>
            {
                config.ExportName = evt.newValue;
                RefreshPreviewAndValidation();
            });
            targetCard.Add(exportNameField);

            var folderRow = new VisualElement();
            folderRow.style.flexDirection = FlexDirection.Row;
            folderRow.style.alignItems = Align.Center;
            folderRow.style.marginTop = 2f;

            destinationFolderField = new TextField("Destination") { value = config.DestinationFolder };
            destinationFolderField.style.flexGrow = 1f;
            destinationFolderField.style.marginRight = 4f;
            destinationFolderField.RegisterValueChangedCallback(evt =>
            {
                config.DestinationFolder = evt.newValue;
                RefreshPreviewAndValidation();
            });
            folderRow.Add(destinationFolderField);

            var browseBtn = RRSUIStyles.CreateSecondaryButton("Browse", BrowseDestinationFolder);
            browseBtn.style.width = 64f;
            folderRow.Add(browseBtn);
            targetCard.Add(folderRow);

            selectedRoomsBox = RRSUIStyles.CreateSubCard("Select Scene Rooms to Export");
            selectedRoomsList = new VisualElement();
            selectedRoomsBox.Add(selectedRoomsList);
            targetCard.Add(selectedRoomsBox);

            panel.Add(targetCard);

            // 2. Configuration Toggles
            var cfgCard = RRSUIStyles.CreateCard("Export Configuration");
            preserveRootsToggle = CreateConfigToggle("Preserve RRSRoomRoot Components", config.PreserveRoomRoots, v => config.PreserveRoomRoots = v);
            includeGeneratedToggle = CreateConfigToggle("Include Generated Structure & Details", config.IncludeGeneratedContent, v => config.IncludeGeneratedContent = v);
            includeManualToggle = CreateConfigToggle("Include Manual Containers (Props, Clues, etc.)", config.IncludeManualContent, v => config.IncludeManualContent = v);
            includeFurnitureToggle = CreateConfigToggle("Include Furniture & Decorations", config.IncludeFurnitureAndDecorations, v => config.IncludeFurnitureAndDecorations = v);
            includeLightingToggle = CreateConfigToggle("Include Lighting", config.IncludeLighting, v => config.IncludeLighting = v);
            simplifyHierarchyToggle = CreateConfigToggle("Simplify Hierarchy (Flatten Categories)", config.SimplifyHierarchy, v => config.SimplifyHierarchy = v);

            cfgCard.Add(preserveRootsToggle);
            cfgCard.Add(includeGeneratedToggle);
            cfgCard.Add(includeManualToggle);
            cfgCard.Add(includeFurnitureToggle);
            cfgCard.Add(includeLightingToggle);
            cfgCard.Add(simplifyHierarchyToggle);
            panel.Add(cfgCard);

            // 3. Preview & Validation
            var previewCard = RRSUIStyles.CreateCard(
                "Export Preview & Pre-Export Validation",
                "Non-destructive dry run of the export hierarchy and asset checks.");

            var refreshBtn = RRSUIStyles.CreateSecondaryButton("Preview & Validate", Refresh);
            refreshBtn.style.marginBottom = 6f;
            previewCard.Add(refreshBtn);

            previewMetaLabel = new Label("-");
            previewMetaLabel.style.fontSize = 10f;
            previewMetaLabel.style.color = RRSUIStyles.PrimaryText;
            previewMetaLabel.style.whiteSpace = WhiteSpace.Normal;
            previewMetaLabel.style.marginBottom = 4f;
            previewCard.Add(previewMetaLabel);

            var treeBox = RRSUIStyles.CreateSubCard("Hierarchy Preview");
            previewTreeLabel = new Label("-");
            previewTreeLabel.style.fontSize = 10f;
            previewTreeLabel.style.color = RRSUIStyles.MutedText;
            previewTreeLabel.style.whiteSpace = WhiteSpace.Normal;
            treeBox.Add(previewTreeLabel);
            previewCard.Add(treeBox);

            validationSummaryLabel = new Label("Validation: -");
            validationSummaryLabel.style.fontSize = 10f;
            validationSummaryLabel.style.color = RRSUIStyles.MutedText;
            validationSummaryLabel.style.marginTop = 4f;
            validationSummaryLabel.style.marginBottom = 4f;
            previewCard.Add(validationSummaryLabel);

            validationListContainer = new VisualElement();
            previewCard.Add(validationListContainer);
            panel.Add(previewCard);

            // 4. Execute Export
            var execRow = new VisualElement();
            execRow.style.flexDirection = FlexDirection.Row;
            execRow.style.marginBottom = 6f;

            exportButton = RRSUIStyles.CreatePrimaryButton("Confirm & Export", ExecuteExport);
            exportButton.style.flexGrow = 1f;
            exportButton.style.height = 28f;
            exportButton.style.marginRight = 4f;
            execRow.Add(exportButton);

            locateButton = RRSUIStyles.CreateSecondaryButton("Locate Exported", LocateLastExported);
            locateButton.style.width = 115f;
            locateButton.style.height = 28f;
            locateButton.SetEnabled(false);
            execRow.Add(locateButton);
            panel.Add(execRow);

            feedbackBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            feedbackBox.style.display = DisplayStyle.None;
            panel.Add(feedbackBox);

            Refresh();
            return panel;
        }

        public void Refresh()
        {
            if (selectedRoomsList == null) return;

            Scene activeScene = SceneManager.GetActiveScene();
            RoomRootManager.FindAllRoomRootsInScene(activeScene, sceneRoomsCache);

            config.TargetHouse = getActiveHouse?.Invoke();
            if (config.TargetScope == RRSExportTargetScope.ActiveHouse && config.TargetHouse != null)
            {
                if (string.IsNullOrWhiteSpace(config.ExportName) || config.ExportName == "RRS_Export")
                {
                    config.ExportName = string.IsNullOrWhiteSpace(config.TargetHouse.HouseName)
                        ? "House"
                        : config.TargetHouse.HouseName;
                    exportNameField?.SetValueWithoutNotify(config.ExportName);
                }
            }

            bool showSelection = config.TargetScope == RRSExportTargetScope.SelectedRooms;
            selectedRoomsBox.style.display = showSelection ? DisplayStyle.Flex : DisplayStyle.None;

            if (showSelection)
            {
                selectedRoomsList.Clear();
                if (sceneRoomsCache.Count == 0)
                {
                    selectedRoomsList.Add(RRSUIStyles.CreateEmptyState("No RRSRoomRoot objects in active scene."));
                }
                else
                {
                    for (int i = 0; i < sceneRoomsCache.Count; i++)
                    {
                        RRSRoomRoot rr = sceneRoomsCache[i];
                        if (rr == null) continue;
                        string label = rr.RoomDefinition != null ? rr.RoomDefinition.RoomName : rr.name;
                        var toggle = new Toggle(label) { value = config.SelectedRooms.Contains(rr) };
                        toggle.RegisterValueChangedCallback(evt =>
                        {
                            if (evt.newValue)
                            {
                                if (!config.SelectedRooms.Contains(rr)) config.SelectedRooms.Add(rr);
                            }
                            else
                            {
                                config.SelectedRooms.Remove(rr);
                            }
                            RefreshPreviewAndValidation();
                        });
                        selectedRoomsList.Add(toggle);
                    }
                }
            }

            RefreshPreviewAndValidation();
        }

        private void RefreshPreviewAndValidation()
        {
            if (previewMetaLabel == null || previewTreeLabel == null || validationListContainer == null) return;

            config.TargetHouse = getActiveHouse?.Invoke();
            List<RRSRoomRoot> resolved = RRSExportUtility.ResolveTargetRooms(
                config,
                getActiveRoom?.Invoke(),
                SceneManager.GetActiveScene());

            RRSExportPreview preview = RRSExportUtility.BuildPreview(config, resolved);

            previewMetaLabel.text =
                $"Target Rooms: {preview.RoomCount}  |  Root: {preview.ExpectedRootName}\n" +
                $"Destination: {preview.ExpectedAssetPath}";

            previewTreeLabel.text = string.Join("\n", preview.HierarchyLines);

            validationListContainer.Clear();
            ExportValidationReport report = preview.ValidationReport;
            if (report == null)
            {
                validationSummaryLabel.text = "Validation: -";
                exportButton?.SetEnabled(false);
                return;
            }

            validationSummaryLabel.text =
                $"Validation: {report.ErrorCount} Errors, {report.WarningCount} Warnings, {report.InfoCount} Info";

            for (int i = 0; i < report.Issues.Count; i++)
            {
                ExportValidationIssue issue = report.Issues[i];
                var msgType = issue.Severity == ExportIssueSeverity.Error
                    ? HelpBoxMessageType.Error
                    : (issue.Severity == ExportIssueSeverity.Warning ? HelpBoxMessageType.Warning : HelpBoxMessageType.Info);
                var box = new HelpBox(issue.Message, msgType);
                box.style.marginBottom = 2f;
                validationListContainer.Add(box);
            }

            exportButton?.SetEnabled(report.CanProceed);
        }

        private void ExecuteExport()
        {
            config.TargetHouse = getActiveHouse?.Invoke();
            List<RRSRoomRoot> resolved = RRSExportUtility.ResolveTargetRooms(
                config,
                getActiveRoom?.Invoke(),
                SceneManager.GetActiveScene());

            RRSExportResult result = RRSExportUtility.ExecuteExport(config, resolved);
            ShowFeedback(result.Message, result.Success ? HelpBoxMessageType.Info : HelpBoxMessageType.Error);

            lastExportedAsset = result.ExportedPrefabAsset != null
                ? (UnityEngine.Object)result.ExportedPrefabAsset
                : result.ExportedSceneRoot;
            locateButton?.SetEnabled(lastExportedAsset != null);

            RefreshPreviewAndValidation();
        }

        private void LocateLastExported()
        {
            if (lastExportedAsset == null) return;
            Selection.activeObject = lastExportedAsset;
            EditorGUIUtility.PingObject(lastExportedAsset);
        }

        private void SetScopeAndRefresh(RRSExportTargetScope scope)
        {
            config.TargetScope = scope;
            scopeField?.SetValueWithoutNotify(scope);
            Refresh();
        }

        private void BrowseDestinationFolder()
        {
            string selected = EditorUtility.OpenFolderPanel("Select Export Destination Folder", Application.dataPath, string.Empty);
            if (string.IsNullOrEmpty(selected)) return;

            string dataPath = Application.dataPath.Replace("\\", "/");
            string norm = selected.Replace("\\", "/");
            if (norm.StartsWith(dataPath, StringComparison.OrdinalIgnoreCase))
            {
                string rel = "Assets" + norm.Substring(dataPath.Length);
                config.DestinationFolder = rel;
                destinationFolderField?.SetValueWithoutNotify(rel);
                RefreshPreviewAndValidation();
            }
            else
            {
                ShowFeedback("Please choose a folder inside the Unity project's 'Assets/' directory.", HelpBoxMessageType.Warning);
            }
        }

        private Toggle CreateConfigToggle(string label, bool initial, Action<bool> setter)
        {
            var t = new Toggle(label) { value = initial };
            t.RegisterValueChangedCallback(evt =>
            {
                setter(evt.newValue);
                RefreshPreviewAndValidation();
            });
            return t;
        }

        private void ShowFeedback(string msg, HelpBoxMessageType type)
        {
            if (feedbackBox == null) return;
            feedbackBox.text = msg;
            feedbackBox.messageType = type;
            feedbackBox.style.display = string.IsNullOrEmpty(msg) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static Button CreateFlexBtn(string text, Action onClick, float marginRight)
        {
            var b = RRSUIStyles.CreateSecondaryButton(text, onClick);
            b.style.flexGrow = 1f;
            b.style.marginRight = marginRight;
            return b;
        }
    }
}
