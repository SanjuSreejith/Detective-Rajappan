using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// House-level management, dashboard, room list, spatial layout integration,
    /// validation, and settings panel for Rajappan Room Studio (Phase 8A).
    /// </summary>
    public sealed class RRSHousePanel
    {
        private readonly Action<RoomDefinition> onLoadRoomRequested;
        private readonly Action<HouseDefinition> onActiveHouseChanged;
        private readonly RRSSceneViewLayoutOverlay layoutOverlay;
        private readonly RRSSceneViewToolCoordinator toolCoordinator;

        private readonly List<RRSRoomRoot> cachedSceneRooms = new List<RRSRoomRoot>();
        private HouseDefinition activeHouse;
        private HouseOverviewSummary lastSummary;
        private HouseValidationReport lastValidationReport;
        private RRSRoomRoot selectedLayoutRoot;

        // Header / Selection
        private ObjectField houseAssetField;
        private TextField newHouseNameField;
        private VisualElement houseBodyContainer;
        private HelpBox emptyHouseBox;
        private HelpBox feedbackBox;

        // Overview
        private Label overviewStatusBadge;
        private Label overviewStatsLabel;
        private Label overviewTypesLabel;
        private Label overviewConnectionsLabel;

        // Room List & Association
        private ObjectField addExistingRoomField;
        private TextField createRoomNameField;
        private EnumField createRoomTypeField;
        private VisualElement roomListContainer;

        // Layout
        private Toggle showLayoutOverlayToggle;
        private Label layoutSelectedRoomLabel;
        private Vector3Field layoutPosField;
        private FloatField layoutYawField;
        private VisualElement layoutIssuesContainer;

        // Validation
        private Label validationSummaryLabel;
        private VisualElement validationListContainer;

        // Metadata & Settings
        private TextField houseNameField;
        private TextField houseDescField;
        private EnumField presetTypeField;
        private ObjectField thumbnailField;
        private TextField authorField;
        private TextField notesField;
        private FloatField defaultHeightField;
        private FloatField defaultWallThickField;
        private FloatField defaultFloorThickField;
        private Toggle preferVirtualToggle;

        public HouseDefinition ActiveHouse => activeHouse;

        public RRSHousePanel(
            Action<RoomDefinition> onLoadRoomRequested,
            Action<HouseDefinition> onActiveHouseChanged,
            RRSSceneViewLayoutOverlay layoutOverlay = null,
            RRSSceneViewToolCoordinator toolCoordinator = null)
        {
            this.onLoadRoomRequested = onLoadRoomRequested;
            this.onActiveHouseChanged = onActiveHouseChanged;
            this.layoutOverlay = layoutOverlay;
            this.toolCoordinator = toolCoordinator;
        }

        public VisualElement Build(VisualElement panel)
        {
            // 1. House Project Selector & Creation
            var projectCard = RRSUIStyles.CreateCard(
                "House Project",
                "Select an existing HouseDefinition or create a new house project. Rooms remain independent assets.");

            houseAssetField = new ObjectField("Active House")
            {
                objectType = typeof(HouseDefinition),
                allowSceneObjects = false,
                value = activeHouse
            };
            houseAssetField.RegisterValueChangedCallback(evt => SetActiveHouse(evt.newValue as HouseDefinition));
            projectCard.Add(houseAssetField);

            var createRow = new VisualElement();
            createRow.style.flexDirection = FlexDirection.Row;
            createRow.style.marginTop = 4f;
            createRow.style.marginBottom = 4f;

            newHouseNameField = new TextField { value = "New House" };
            newHouseNameField.style.flexGrow = 1f;
            newHouseNameField.style.marginRight = 4f;
            createRow.Add(newHouseNameField);

            var createHouseBtn = RRSUIStyles.CreatePrimaryButton("+ New House", CreateNewHouse);
            createHouseBtn.style.width = 96f;
            createRow.Add(createHouseBtn);
            projectCard.Add(createRow);

            var actionRow = new VisualElement();
            actionRow.style.flexDirection = FlexDirection.Row;
            actionRow.Add(CreateFlexButton("Refresh House", Refresh, 4f));
            actionRow.Add(CreateFlexButton("Save House", SaveActiveHouse, 0f));
            projectCard.Add(actionRow);

            panel.Add(projectCard);

            emptyHouseBox = RRSUIStyles.CreateEmptyState(
                "No HouseDefinition selected. Create a new house or assign an existing HouseDefinition asset above.");
            panel.Add(emptyHouseBox);

            houseBodyContainer = new VisualElement();
            panel.Add(houseBodyContainer);

            BuildOverviewCard(houseBodyContainer);
            BuildRoomListCard(houseBodyContainer);
            BuildLayoutCard(houseBodyContainer);
            BuildValidationCard(houseBodyContainer);
            BuildSettingsAndHierarchyCard(houseBodyContainer);

            feedbackBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            feedbackBox.style.marginTop = 4f;
            feedbackBox.style.display = DisplayStyle.None;
            panel.Add(feedbackBox);

            Refresh();
            return panel;
        }

        public void SetActiveHouse(HouseDefinition house)
        {
            if (activeHouse == house)
            {
                Refresh();
                return;
            }

            activeHouse = house;
            if (houseAssetField != null && houseAssetField.value != house)
            {
                houseAssetField.SetValueWithoutNotify(house);
            }

            lastValidationReport = null;
            onActiveHouseChanged?.Invoke(activeHouse);
            Refresh();
        }

        public void Refresh()
        {
            if (houseBodyContainer == null || emptyHouseBox == null)
            {
                return;
            }

            bool hasHouse = activeHouse != null;
            emptyHouseBox.style.display = hasHouse ? DisplayStyle.None : DisplayStyle.Flex;
            houseBodyContainer.style.display = hasHouse ? DisplayStyle.Flex : DisplayStyle.None;

            if (!hasHouse)
            {
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            RoomRootManager.FindAllRoomRootsInScene(activeScene, cachedSceneRooms);
            lastSummary = RRSHouseManager.BuildHouseSummary(activeHouse, activeScene, cachedSceneRooms, includeValidation: true);
            lastValidationReport = lastSummary.ValidationReport;

            RefreshOverviewUI();
            RefreshRoomListUI();
            RefreshLayoutUI();
            RefreshValidationUI();
            RefreshSettingsUI();
        }

        private void BuildOverviewCard(VisualElement parent)
        {
            var card = RRSUIStyles.CreateCard(
                "House Overview",
                "Live metrics calculated from the active HouseDefinition and scene room instances.");

            var statusRow = new VisualElement();
            statusRow.style.flexDirection = FlexDirection.Row;
            statusRow.style.alignItems = Align.Center;
            statusRow.style.marginBottom = 6f;

            var statusLabel = new Label("Project Status:");
            statusLabel.style.fontSize = 11f;
            statusLabel.style.color = RRSUIStyles.MutedText;
            statusLabel.style.marginRight = 6f;
            statusRow.Add(statusLabel);

            overviewStatusBadge = RRSUIStyles.CreateBadge("Empty", RRSUIStyles.SubCardBg, RRSUIStyles.MutedText);
            statusRow.Add(overviewStatusBadge);
            card.Add(statusRow);

            overviewStatsLabel = new Label("-");
            overviewStatsLabel.style.fontSize = 11f;
            overviewStatsLabel.style.color = RRSUIStyles.PrimaryText;
            overviewStatsLabel.style.whiteSpace = WhiteSpace.Normal;
            overviewStatsLabel.style.marginBottom = 4f;
            card.Add(overviewStatsLabel);

            overviewTypesLabel = new Label("-");
            overviewTypesLabel.style.fontSize = 10f;
            overviewTypesLabel.style.color = RRSUIStyles.MutedText;
            overviewTypesLabel.style.whiteSpace = WhiteSpace.Normal;
            overviewTypesLabel.style.marginBottom = 4f;
            card.Add(overviewTypesLabel);

            overviewConnectionsLabel = new Label("-");
            overviewConnectionsLabel.style.fontSize = 10f;
            overviewConnectionsLabel.style.color = RRSUIStyles.MutedText;
            overviewConnectionsLabel.style.whiteSpace = WhiteSpace.Normal;
            card.Add(overviewConnectionsLabel);

            parent.Add(card);
        }

        private void BuildRoomListCard(VisualElement parent)
        {
            var card = RRSUIStyles.CreateCard(
                "House Rooms",
                "Associate existing RoomDefinitions or create new rooms. Removing an association never deletes assets or scene objects.");

            // Add existing room
            var addRow = new VisualElement();
            addRow.style.flexDirection = FlexDirection.Row;
            addRow.style.alignItems = Align.Center;
            addRow.style.marginBottom = 4f;

            addExistingRoomField = new ObjectField("Existing Room")
            {
                objectType = typeof(RoomDefinition),
                allowSceneObjects = false
            };
            addExistingRoomField.style.flexGrow = 1f;
            addExistingRoomField.style.marginRight = 4f;
            addRow.Add(addExistingRoomField);

            var addBtn = RRSUIStyles.CreateSecondaryButton("Add", AssociateSelectedRoom);
            addBtn.style.width = 56f;
            addRow.Add(addBtn);
            card.Add(addRow);

            // Create new room inside house
            var createBox = RRSUIStyles.CreateSubCard("Create New Room in House");
            createRoomNameField = new TextField("Room Name") { value = "Living Room" };
            createRoomNameField.style.marginBottom = 3f;
            createBox.Add(createRoomNameField);

            var typeRow = new VisualElement();
            typeRow.style.flexDirection = FlexDirection.Row;
            typeRow.style.alignItems = Align.Center;

            createRoomTypeField = new EnumField("Type", RoomType.LivingRoom);
            createRoomTypeField.style.flexGrow = 1f;
            createRoomTypeField.style.marginRight = 4f;
            typeRow.Add(createRoomTypeField);

            var createRoomBtn = RRSUIStyles.CreatePrimaryButton("+ Create", CreateRoomInHouse);
            createRoomBtn.style.width = 76f;
            typeRow.Add(createRoomBtn);
            createBox.Add(typeRow);
            card.Add(createBox);

            var importSceneBtn = RRSUIStyles.CreateSecondaryButton(
                "Associate Unlinked Scene Rooms",
                AssociateUnlinkedSceneRooms,
                "Adds any RRSRoomRoot RoomDefinitions in the active scene not yet listed in this house.");
            importSceneBtn.style.marginBottom = 6f;
            card.Add(importSceneBtn);

            roomListContainer = new VisualElement();
            card.Add(roomListContainer);

            parent.Add(card);
        }

        private void BuildLayoutCard(VisualElement parent)
        {
            var card = RRSUIStyles.CreateCard(
                "House Spatial Layout",
                "Uses the existing RRS spatial layout and doorway connectivity tools across associated scene rooms.");

            showLayoutOverlayToggle = new Toggle("Show Layout & Connections in SceneView")
            {
                value = layoutOverlay != null && layoutOverlay.IsEnabled
            };
            showLayoutOverlayToggle.RegisterValueChangedCallback(evt =>
            {
                if (layoutOverlay == null) return;
                if (evt.newValue)
                {
                    if (toolCoordinator != null)
                    {
                        toolCoordinator.ActivateTool(RRSSceneViewToolMode.Layout);
                    }
                    else
                    {
                        layoutOverlay.IsEnabled = true;
                    }
                    layoutOverlay.ShowConnections = true;
                }
                else
                {
                    if (toolCoordinator != null && toolCoordinator.ActiveTool == RRSSceneViewToolMode.Layout)
                    {
                        toolCoordinator.DeactivateAllTools();
                    }
                    else
                    {
                        layoutOverlay.IsEnabled = false;
                    }
                }
            });
            card.Add(showLayoutOverlayToggle);

            layoutSelectedRoomLabel = new Label("Selected Scene Room: None (click Select on a room above)");
            layoutSelectedRoomLabel.style.fontSize = 10f;
            layoutSelectedRoomLabel.style.color = RRSUIStyles.MutedText;
            layoutSelectedRoomLabel.style.marginTop = 4f;
            layoutSelectedRoomLabel.style.marginBottom = 4f;
            card.Add(layoutSelectedRoomLabel);

            layoutPosField = new Vector3Field("World Position");
            layoutPosField.style.marginBottom = 3f;
            card.Add(layoutPosField);

            layoutYawField = new FloatField("Yaw (Degrees)");
            layoutYawField.style.marginBottom = 4f;
            card.Add(layoutYawField);

            var transformBtns = new VisualElement();
            transformBtns.style.flexDirection = FlexDirection.Row;
            transformBtns.style.marginBottom = 6f;
            transformBtns.Add(CreateFlexButton("Apply Move", ApplySelectedRoomMove, 3f));
            transformBtns.Add(CreateFlexButton("Apply Yaw", ApplySelectedRoomYaw, 3f));
            transformBtns.Add(CreateFlexButton("Snap 0.5m", SnapSelectedRoomPosition, 3f));
            transformBtns.Add(CreateFlexButton("Snap 90°", SnapSelectedRoomYaw, 0f));
            card.Add(transformBtns);

            layoutIssuesContainer = new VisualElement();
            card.Add(layoutIssuesContainer);

            parent.Add(card);
        }

        private void BuildValidationCard(VisualElement parent)
        {
            var card = RRSUIStyles.CreateCard(
                "House Validation",
                "Checks missing references, scene presence, duplicate IDs, spatial overlaps, connectivity, and room data.");

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 6f;

            var runBtn = RRSUIStyles.CreatePrimaryButton("Run House Validation", RunValidation);
            runBtn.style.width = 145f;
            runBtn.style.marginRight = 8f;
            row.Add(runBtn);

            validationSummaryLabel = new Label("Not run");
            validationSummaryLabel.style.fontSize = 10f;
            validationSummaryLabel.style.color = RRSUIStyles.MutedText;
            validationSummaryLabel.style.flexGrow = 1f;
            row.Add(validationSummaryLabel);
            card.Add(row);

            validationListContainer = new VisualElement();
            card.Add(validationListContainer);

            parent.Add(card);
        }

        private void BuildSettingsAndHierarchyCard(VisualElement parent)
        {
            var card = RRSUIStyles.CreateCard(
                "House Metadata, Settings & Organization",
                "Configure house defaults and optional non-destructive scene hierarchy grouping.");

            houseNameField = new TextField("House Name");
            houseNameField.RegisterValueChangedCallback(evt =>
            {
                if (activeHouse == null) return;
                Undo.RecordObject(activeHouse, "Rename House");
                activeHouse.HouseName = evt.newValue;
                EditorUtility.SetDirty(activeHouse);
                onActiveHouseChanged?.Invoke(activeHouse);
            });
            card.Add(houseNameField);

            houseDescField = new TextField("Description") { multiline = true };
            houseDescField.RegisterValueChangedCallback(evt =>
            {
                if (activeHouse == null) return;
                Undo.RecordObject(activeHouse, "Edit House Description");
                activeHouse.Description = evt.newValue;
                EditorUtility.SetDirty(activeHouse);
            });
            card.Add(houseDescField);

            presetTypeField = new EnumField("Preset", HousePresetType.Custom);
            presetTypeField.RegisterValueChangedCallback(evt =>
            {
                if (activeHouse == null || evt.newValue == null) return;
                Undo.RecordObject(activeHouse, "Change House Preset");
                activeHouse.PresetType = (HousePresetType)evt.newValue;
                EditorUtility.SetDirty(activeHouse);
            });
            card.Add(presetTypeField);

            thumbnailField = new ObjectField("Thumbnail") { objectType = typeof(Texture2D), allowSceneObjects = false };
            thumbnailField.RegisterValueChangedCallback(evt =>
            {
                if (activeHouse == null) return;
                Undo.RecordObject(activeHouse, "Change House Thumbnail");
                activeHouse.Thumbnail = evt.newValue as Texture2D;
                EditorUtility.SetDirty(activeHouse);
            });
            card.Add(thumbnailField);

            authorField = new TextField("Author");
            authorField.RegisterValueChangedCallback(evt =>
            {
                if (activeHouse == null) return;
                Undo.RecordObject(activeHouse, "Edit House Author");
                activeHouse.Metadata.Author = evt.newValue;
                EditorUtility.SetDirty(activeHouse);
            });
            card.Add(authorField);

            notesField = new TextField("Notes") { multiline = true };
            notesField.RegisterValueChangedCallback(evt =>
            {
                if (activeHouse == null) return;
                Undo.RecordObject(activeHouse, "Edit House Notes");
                activeHouse.Metadata.Notes = evt.newValue;
                EditorUtility.SetDirty(activeHouse);
            });
            card.Add(notesField);

            defaultHeightField = new FloatField("Default Wall Height (m)");
            defaultHeightField.RegisterValueChangedCallback(evt =>
            {
                if (activeHouse == null) return;
                Undo.RecordObject(activeHouse, "Edit House Default Wall Height");
                activeHouse.Settings.DefaultWallHeight = Mathf.Max(0.5f, evt.newValue);
                EditorUtility.SetDirty(activeHouse);
            });
            card.Add(defaultHeightField);

            defaultWallThickField = new FloatField("Default Wall Thickness (m)");
            defaultWallThickField.RegisterValueChangedCallback(evt =>
            {
                if (activeHouse == null) return;
                Undo.RecordObject(activeHouse, "Edit House Default Wall Thickness");
                activeHouse.Settings.DefaultWallThickness = Mathf.Clamp(evt.newValue, 0.05f, 2f);
                EditorUtility.SetDirty(activeHouse);
            });
            card.Add(defaultWallThickField);

            defaultFloorThickField = new FloatField("Default Floor Thickness (m)");
            defaultFloorThickField.RegisterValueChangedCallback(evt =>
            {
                if (activeHouse == null) return;
                Undo.RecordObject(activeHouse, "Edit House Default Floor Thickness");
                activeHouse.Settings.DefaultFloorThickness = Mathf.Clamp(evt.newValue, 0.02f, 2f);
                EditorUtility.SetDirty(activeHouse);
            });
            card.Add(defaultFloorThickField);

            preferVirtualToggle = new Toggle("Prefer Virtual Association (No Reparenting)");
            preferVirtualToggle.RegisterValueChangedCallback(evt =>
            {
                if (activeHouse == null) return;
                Undo.RecordObject(activeHouse, "Toggle Virtual Association Preference");
                activeHouse.Settings.PreferVirtualAssociation = evt.newValue;
                EditorUtility.SetDirty(activeHouse);
            });
            card.Add(preferVirtualToggle);

            var orgRow = new VisualElement();
            orgRow.style.flexDirection = FlexDirection.Row;
            orgRow.style.marginTop = 6f;
            orgRow.Add(CreateFlexButton("Group Under House Root", GroupRoomsUnderHouseRoot, 4f));
            orgRow.Add(CreateFlexButton("Unpack House Root", UnpackHouseRoot, 0f));
            card.Add(orgRow);

            parent.Add(card);
        }

        private void RefreshOverviewUI()
        {
            if (lastSummary == null || overviewStatsLabel == null) return;

            int errCount = lastSummary.ValidationReport != null ? lastSummary.ValidationReport.ErrorCount : 0;
            int warnCount = lastSummary.ValidationReport != null ? lastSummary.ValidationReport.WarningCount : 0;

            string badgeText;
            Color badgeColor;
            if (lastSummary.TotalAssociatedEntries == 0)
            {
                badgeText = "Empty";
                badgeColor = RRSUIStyles.MutedText;
            }
            else if (errCount > 0)
            {
                badgeText = $"Errors ({errCount})";
                badgeColor = RRSUIStyles.ErrorRed;
            }
            else if (warnCount > 0 || lastSummary.RoomsAbsentFromScene > 0)
            {
                badgeText = $"Needs Attention ({warnCount} warn)";
                badgeColor = RRSUIStyles.WarningAmber;
            }
            else
            {
                badgeText = "Ready";
                badgeColor = RRSUIStyles.SuccessGreen;
            }

            overviewStatusBadge.text = badgeText;
            overviewStatusBadge.style.color = badgeColor;

            overviewStatsLabel.text =
                $"Associated Rooms: {lastSummary.ValidRoomReferences}" +
                (lastSummary.MissingRoomReferences > 0 ? $" ({lastSummary.MissingRoomReferences} missing ref)" : string.Empty) +
                $"  |  In Scene: {lastSummary.RoomsInScene}  |  Absent: {lastSummary.RoomsAbsentFromScene}\n" +
                $"Approx. Total Floor Area: {lastSummary.TotalApproximateFloorArea:0.##} m²";

            if (lastSummary.RoomTypeDistribution.Count == 0)
            {
                overviewTypesLabel.text = "Room Types: None";
            }
            else
            {
                var sb = new StringBuilder("Room Types: ");
                bool first = true;
                foreach (var kvp in lastSummary.RoomTypeDistribution)
                {
                    if (!first) sb.Append(", ");
                    sb.Append(kvp.Key).Append(" (").Append(kvp.Value).Append(")");
                    first = false;
                }
                overviewTypesLabel.text = sb.ToString();
            }

            overviewConnectionsLabel.text =
                $"Connections: {lastSummary.DoorConnectionCount} door links  |  " +
                $"Connected Rooms: {lastSummary.ConnectedRoomCount}  |  Isolated: {lastSummary.IsolatedRoomCount}  |  " +
                $"Spatial Conflicts: {lastSummary.SpatialConflictCount}";
        }

        private void RefreshRoomListUI()
        {
            if (roomListContainer == null || lastSummary == null) return;
            roomListContainer.Clear();

            if (lastSummary.RoomStatuses.Count == 0)
            {
                roomListContainer.Add(RRSUIStyles.CreateEmptyState("No rooms associated with this house yet."));
                return;
            }

            for (int i = 0; i < lastSummary.RoomStatuses.Count; i++)
            {
                HouseRoomStatus st = lastSummary.RoomStatuses[i];
                var rowCard = RRSUIStyles.CreateSubCard();

                var topRow = new VisualElement();
                topRow.style.flexDirection = FlexDirection.Row;
                topRow.style.justifyContent = Justify.SpaceBetween;
                topRow.style.alignItems = Align.Center;

                string titleText = st.IsMissingReference
                    ? $"[Missing Reference #{st.Index}]"
                    : $"{st.RoomDefinition.RoomName} ({st.RoomDefinition.RoomType})";
                var nameLabel = new Label(titleText);
                nameLabel.style.fontSize = 11f;
                nameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLabel.style.color = st.IsMissingReference ? RRSUIStyles.ErrorRed : RRSUIStyles.PrimaryText;
                topRow.Add(nameLabel);

                string sceneText = st.IsMissingReference
                    ? "Missing Asset"
                    : (st.IsPresentInScene ? "In Scene" : "Not in Scene");
                Color sceneColor = st.IsMissingReference
                    ? RRSUIStyles.ErrorRed
                    : (st.IsPresentInScene ? RRSUIStyles.SuccessGreen : RRSUIStyles.WarningAmber);
                var sceneBadge = RRSUIStyles.CreateBadge(sceneText, RRSUIStyles.CardBg, sceneColor);
                topRow.Add(sceneBadge);
                rowCard.Add(topRow);

                if (!st.IsMissingReference)
                {
                    string connText = !st.IsPresentInScene
                        ? "Conn: -"
                        : (st.IsIsolated ? "Isolated" : $"Connected ({st.ConnectionCount})");
                    string valText = st.ValidationErrorCount == 0 && st.ValidationWarningCount == 0
                        ? "Valid"
                        : $"{st.ValidationErrorCount}E / {st.ValidationWarningCount}W";

                    var meta = new Label(
                        $"{st.RoomDefinition.Width:0.##}m × {st.RoomDefinition.Length:0.##}m × {st.RoomDefinition.WallHeight:0.##}m  |  {connText}  |  {valText}");
                    meta.style.fontSize = 10f;
                    meta.style.color = RRSUIStyles.MutedText;
                    meta.style.marginTop = 2f;
                    meta.style.marginBottom = 4f;
                    rowCard.Add(meta);
                }

                var btnRow = new VisualElement();
                btnRow.style.flexDirection = FlexDirection.Row;
                btnRow.style.flexWrap = Wrap.Wrap;

                if (!st.IsMissingReference)
                {
                    RoomDefinition capturedRoom = st.RoomDefinition;
                    RRSRoomRoot capturedRoot = st.SceneRoot;

                    btnRow.Add(CreateSmallButton("Select", () => SelectHouseRoom(capturedRoom, capturedRoot)));
                    btnRow.Add(CreateSmallButton("Ping", () => PingHouseRoom(capturedRoom, capturedRoot)));

                    if (capturedRoot != null)
                    {
                        btnRow.Add(CreateSmallButton("Focus", () =>
                        {
                            selectedLayoutRoot = capturedRoot;
                            RoomRootManager.FocusRoomInSceneView(capturedRoot);
                            RefreshLayoutUI();
                        }));
                        btnRow.Add(CreateSmallButton("Dup", () => DuplicateHouseRoom(capturedRoot)));
                    }
                    else
                    {
                        btnRow.Add(CreateSmallButton("Spawn", () => SpawnMissingRoomInScene(capturedRoom)));
                    }

                    btnRow.Add(CreateSmallButton("Remove", () =>
                    {
                        if (RRSHouseManager.RemoveRoomAssociation(activeHouse, capturedRoom))
                        {
                            ShowFeedback($"Removed '{capturedRoom.RoomName}' association from house (asset & scene untouched).", HelpBoxMessageType.Info);
                            Refresh();
                        }
                    }));
                }
                else
                {
                    int capturedIdx = st.Index;
                    btnRow.Add(CreateSmallButton("Remove Missing Ref", () =>
                    {
                        if (RRSHouseManager.RemoveRoomAssociationAt(activeHouse, capturedIdx))
                        {
                            ShowFeedback("Removed missing room reference.", HelpBoxMessageType.Info);
                            Refresh();
                        }
                    }));
                }

                rowCard.Add(btnRow);
                roomListContainer.Add(rowCard);
            }
        }

        private void RefreshLayoutUI()
        {
            if (layoutSelectedRoomLabel == null || layoutIssuesContainer == null) return;

            if (showLayoutOverlayToggle != null && layoutOverlay != null)
            {
                showLayoutOverlayToggle.SetValueWithoutNotify(layoutOverlay.IsEnabled);
            }

            if (selectedLayoutRoot == null && lastSummary != null)
            {
                for (int i = 0; i < lastSummary.RoomStatuses.Count; i++)
                {
                    if (lastSummary.RoomStatuses[i].SceneRoot != null)
                    {
                        selectedLayoutRoot = lastSummary.RoomStatuses[i].SceneRoot;
                        break;
                    }
                }
            }

            if (selectedLayoutRoot != null)
            {
                string rName = selectedLayoutRoot.RoomDefinition != null
                    ? selectedLayoutRoot.RoomDefinition.RoomName
                    : selectedLayoutRoot.name;
                layoutSelectedRoomLabel.text = $"Selected Scene Room: {rName}";
                layoutPosField?.SetValueWithoutNotify(selectedLayoutRoot.transform.position);
                layoutYawField?.SetValueWithoutNotify(selectedLayoutRoot.transform.eulerAngles.y);
            }
            else
            {
                layoutSelectedRoomLabel.text = "Selected Scene Room: None in scene";
            }

            layoutIssuesContainer.Clear();
            if (lastValidationReport == null) return;

            for (int i = 0; i < lastValidationReport.Issues.Count; i++)
            {
                HouseValidationIssue issue = lastValidationReport.Issues[i];
                if (issue.Category != HouseIssueCategory.SpatialOverlap && issue.Category != HouseIssueCategory.Connectivity)
                {
                    continue;
                }

                var msgType = issue.Severity == HouseIssueSeverity.Error
                    ? HelpBoxMessageType.Error
                    : (issue.Severity == HouseIssueSeverity.Warning ? HelpBoxMessageType.Warning : HelpBoxMessageType.Info);
                var box = new HelpBox(issue.Message, msgType);
                box.style.marginBottom = 3f;
                layoutIssuesContainer.Add(box);
            }
        }

        private void RefreshValidationUI()
        {
            if (validationListContainer == null || validationSummaryLabel == null) return;
            validationListContainer.Clear();

            if (lastValidationReport == null)
            {
                validationSummaryLabel.text = "Not run";
                return;
            }

            validationSummaryLabel.text =
                $"{lastValidationReport.ErrorCount} Errors, {lastValidationReport.WarningCount} Warnings, {lastValidationReport.InfoCount} Info";

            if (lastValidationReport.Issues.Count == 0)
            {
                validationListContainer.Add(new HelpBox("No house validation issues found.", HelpBoxMessageType.Info));
                return;
            }

            for (int i = 0; i < lastValidationReport.Issues.Count; i++)
            {
                HouseValidationIssue issue = lastValidationReport.Issues[i];
                var msgType = issue.Severity == HouseIssueSeverity.Error
                    ? HelpBoxMessageType.Error
                    : (issue.Severity == HouseIssueSeverity.Warning ? HelpBoxMessageType.Warning : HelpBoxMessageType.Info);

                var row = RRSUIStyles.CreateSubCard();
                row.Add(new HelpBox(issue.Message, msgType));

                if (issue.AffectedRoom != null || issue.AffectedRoomRoot != null)
                {
                    var actions = new VisualElement();
                    actions.style.flexDirection = FlexDirection.Row;
                    actions.style.marginTop = 2f;

                    RoomDefinition r = issue.AffectedRoom;
                    RRSRoomRoot rr = issue.AffectedRoomRoot;
                    actions.Add(CreateSmallButton("Select", () => SelectHouseRoom(r, rr)));
                    actions.Add(CreateSmallButton("Ping", () => PingHouseRoom(r, rr)));
                    if (rr != null)
                    {
                        actions.Add(CreateSmallButton("Focus", () => RoomRootManager.FocusRoomInSceneView(rr)));
                    }

                    row.Add(actions);
                }

                validationListContainer.Add(row);
            }
        }

        private void RefreshSettingsUI()
        {
            if (activeHouse == null) return;

            houseNameField?.SetValueWithoutNotify(activeHouse.HouseName);
            houseDescField?.SetValueWithoutNotify(activeHouse.Description);
            presetTypeField?.SetValueWithoutNotify(activeHouse.PresetType);
            thumbnailField?.SetValueWithoutNotify(activeHouse.Thumbnail);
            authorField?.SetValueWithoutNotify(activeHouse.Metadata.Author);
            notesField?.SetValueWithoutNotify(activeHouse.Metadata.Notes);
            defaultHeightField?.SetValueWithoutNotify(activeHouse.Settings.DefaultWallHeight);
            defaultWallThickField?.SetValueWithoutNotify(activeHouse.Settings.DefaultWallThickness);
            defaultFloorThickField?.SetValueWithoutNotify(activeHouse.Settings.DefaultFloorThickness);
            preferVirtualToggle?.SetValueWithoutNotify(activeHouse.Settings.PreferVirtualAssociation);
        }

        private void CreateNewHouse()
        {
            string requested = newHouseNameField != null ? newHouseNameField.value : "New House";
            HouseDefinition created = RRSHouseManager.CreateHouseAsset(requested);
            SetActiveHouse(created);
            Selection.activeObject = created;
            EditorGUIUtility.PingObject(created);
            ShowFeedback($"Created HouseDefinition '{created.HouseName}'.", HelpBoxMessageType.Info);
        }

        private void SaveActiveHouse()
        {
            if (activeHouse == null) return;
            RRSHouseManager.SaveHouseAsset(activeHouse);
            ShowFeedback($"Saved '{activeHouse.HouseName}'.", HelpBoxMessageType.Info);
        }

        private void AssociateSelectedRoom()
        {
            if (activeHouse == null || addExistingRoomField == null) return;
            var room = addExistingRoomField.value as RoomDefinition;
            if (room == null)
            {
                ShowFeedback("Select a RoomDefinition asset to add.", HelpBoxMessageType.Warning);
                return;
            }

            if (RRSHouseManager.AssociateRoom(activeHouse, room))
            {
                addExistingRoomField.value = null;
                ShowFeedback($"Associated '{room.RoomName}' with '{activeHouse.HouseName}'.", HelpBoxMessageType.Info);
                Refresh();
            }
            else
            {
                ShowFeedback($"'{room.RoomName}' is already associated with this house.", HelpBoxMessageType.Warning);
            }
        }

        private void CreateRoomInHouse()
        {
            if (activeHouse == null) return;
            string roomName = createRoomNameField != null ? createRoomNameField.value : "New Room";
            RoomType roomType = createRoomTypeField != null && createRoomTypeField.value != null
                ? (RoomType)createRoomTypeField.value
                : RoomType.Bedroom;

            RoomDefinition created = RRSHouseManager.CreateAndAssociateRoom(activeHouse, roomName, roomType, createInScene: true);
            onLoadRoomRequested?.Invoke(created);
            ShowFeedback($"Created and associated room '{created.RoomName}'.", HelpBoxMessageType.Info);
            Refresh();
        }

        private void AssociateUnlinkedSceneRooms()
        {
            if (activeHouse == null) return;
            RoomRootManager.FindAllRoomRootsInScene(SceneManager.GetActiveScene(), cachedSceneRooms);
            int added = 0;
            for (int i = 0; i < cachedSceneRooms.Count; i++)
            {
                RRSRoomRoot rr = cachedSceneRooms[i];
                if (rr != null && rr.RoomDefinition != null && RRSHouseManager.AssociateRoom(activeHouse, rr.RoomDefinition))
                {
                    added++;
                }
            }

            ShowFeedback(
                added > 0 ? $"Associated {added} scene room(s) with '{activeHouse.HouseName}'." : "All scene rooms are already associated.",
                HelpBoxMessageType.Info);
            Refresh();
        }

        private void DuplicateHouseRoom(RRSRoomRoot sourceRoot)
        {
            if (activeHouse == null || sourceRoot == null) return;
            Vector3 offset = RRSRoomDuplicationUtility.GetDefaultDuplicateOffset(sourceRoot);
            DuplicateRoomResult res = RRSHouseManager.DuplicateAssociatedRoom(activeHouse, sourceRoot, null, offset);
            ShowFeedback(res.Message, res.Success ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning);
            if (res.Success && res.DuplicatedRoot != null)
            {
                selectedLayoutRoot = res.DuplicatedRoot;
            }
            Refresh();
        }

        private void SpawnMissingRoomInScene(RoomDefinition room)
        {
            if (room == null) return;
            RoomRootResult res = RoomRootManager.CreateRoomInScene(room, true);
            if (res.RoomRoot != null)
            {
                selectedLayoutRoot = res.RoomRoot;
            }
            ShowFeedback(res.Message, res.Success ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning);
            Refresh();
        }

        private void SelectHouseRoom(RoomDefinition room, RRSRoomRoot root)
        {
            if (room != null)
            {
                onLoadRoomRequested?.Invoke(room);
            }

            if (root != null)
            {
                selectedLayoutRoot = root;
                Selection.activeGameObject = root.gameObject;
                RefreshLayoutUI();
            }
            else if (room != null)
            {
                Selection.activeObject = room;
            }
        }

        private static void PingHouseRoom(RoomDefinition room, RRSRoomRoot root)
        {
            if (root != null)
            {
                Selection.activeGameObject = root.gameObject;
                EditorGUIUtility.PingObject(root.gameObject);
            }
            else if (room != null)
            {
                EditorGUIUtility.PingObject(room);
            }
        }

        private void ApplySelectedRoomMove()
        {
            if (selectedLayoutRoot == null || layoutPosField == null) return;
            RRSLayoutPlannerUtility.MoveRoomRootWithUndo(selectedLayoutRoot, layoutPosField.value, preserveHeight: false);
            Refresh();
        }

        private void ApplySelectedRoomYaw()
        {
            if (selectedLayoutRoot == null || layoutYawField == null) return;
            Quaternion targetRot = Quaternion.Euler(0f, layoutYawField.value, 0f);
            RRSLayoutPlannerUtility.RotateRoomRootWithUndo(selectedLayoutRoot, targetRot);
            Refresh();
        }

        private void SnapSelectedRoomPosition()
        {
            if (selectedLayoutRoot == null) return;
            Vector3 snapped = RRSLayoutPlannerUtility.SnapRoomWorldPositionXZ(selectedLayoutRoot.transform.position, true, 0.5f);
            RRSLayoutPlannerUtility.MoveRoomRootWithUndo(selectedLayoutRoot, snapped, preserveHeight: true);
            Refresh();
        }

        private void SnapSelectedRoomYaw()
        {
            if (selectedLayoutRoot == null) return;
            Quaternion snapped = RRSLayoutPlannerUtility.SnapRoomWorldRotation(selectedLayoutRoot.transform.rotation, true, 90f);
            RRSLayoutPlannerUtility.RotateRoomRootWithUndo(selectedLayoutRoot, snapped);
            Refresh();
        }

        private void RunValidation()
        {
            Refresh();
            if (lastValidationReport != null)
            {
                ShowFeedback(
                    $"Validation complete: {lastValidationReport.ErrorCount} errors, {lastValidationReport.WarningCount} warnings.",
                    lastValidationReport.ErrorCount > 0 ? HelpBoxMessageType.Error : HelpBoxMessageType.Info);
            }
        }

        private void GroupRoomsUnderHouseRoot()
        {
            if (activeHouse == null || lastSummary == null) return;
            var roots = new List<RRSRoomRoot>();
            for (int i = 0; i < lastSummary.RoomStatuses.Count; i++)
            {
                if (lastSummary.RoomStatuses[i].SceneRoot != null)
                {
                    roots.Add(lastSummary.RoomStatuses[i].SceneRoot);
                }
            }

            GameObject houseRoot = RRSHouseManager.OrganizeRoomsUnderHouseRoot(activeHouse, roots);
            if (houseRoot != null)
            {
                EditorGUIUtility.PingObject(houseRoot);
                ShowFeedback($"Grouped {roots.Count} room(s) under '{houseRoot.name}' (Undo-safe).", HelpBoxMessageType.Info);
            }
            else
            {
                ShowFeedback("No associated scene rooms available to group.", HelpBoxMessageType.Warning);
            }
        }

        private void UnpackHouseRoot()
        {
            if (activeHouse == null) return;
            string rootName = $"{RRSHouseManager.HouseRootPrefix}{(string.IsNullOrWhiteSpace(activeHouse.HouseName) ? "House" : activeHouse.HouseName.Trim())}";
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded) return;

            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == rootName)
                {
                    RRSHouseManager.UnpackRoomsFromHouseRoot(roots[i]);
                    ShowFeedback($"Unpacked rooms from '{rootName}' while preserving world transforms.", HelpBoxMessageType.Info);
                    return;
                }
            }

            ShowFeedback($"No '{rootName}' object found in active scene.", HelpBoxMessageType.Info);
        }

        private void ShowFeedback(string message, HelpBoxMessageType type)
        {
            if (feedbackBox == null) return;
            feedbackBox.text = message;
            feedbackBox.messageType = type;
            feedbackBox.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static Button CreateFlexButton(string text, Action onClick, float marginRight)
        {
            var btn = RRSUIStyles.CreateSecondaryButton(text, onClick);
            btn.style.flexGrow = 1f;
            btn.style.marginRight = marginRight;
            return btn;
        }

        private static Button CreateSmallButton(string text, Action onClick)
        {
            var btn = RRSUIStyles.CreateSecondaryButton(text, onClick);
            btn.style.height = 20f;
            btn.style.fontSize = 10f;
            btn.style.marginRight = 3f;
            btn.style.marginBottom = 2f;
            btn.style.paddingLeft = 6f;
            btn.style.paddingRight = 6f;
            return btn;
        }
    }
}
