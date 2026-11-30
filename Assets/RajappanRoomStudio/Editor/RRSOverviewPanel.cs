using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    public enum RRSStudioSection
    {
        Overview = 0,
        Room = 1,
        Openings = 2,
        Furniture = 3,
        Layout = 4,
        Analysis = 5,
        Details = 6,
        Floor = 7,
        Ceiling = 8,
        WallSurfaces = 9,
        Materials = 10,
        Lighting = 11,
        House = 12,
        Export = 13,
        ArchTools = 14
    }

    /// <summary>
    /// Overview Dashboard for Rajappan Room Studio: scene summary, active room summary,
    /// quick actions, and context-aware selection shortcuts.
    /// </summary>
    public sealed class RRSOverviewPanel
    {
        private readonly Action onCreateNewRoom;
        private readonly Action onGenerateShell;
        private readonly Action<RRSStudioSection> onNavigateSection;
        private readonly Action onRunLayoutValidation;
        private readonly Action onRunConnectivityAnalysis;
        private readonly List<RRSRoomRoot> sceneRooms = new List<RRSRoomRoot>();

        private RoomDefinition activeRoom;
        private Label sceneSummaryLabel;
        private Label activeRoomTitleLabel;
        private Label activeRoomMetaLabel;
        private Label activeRoomStatusLabel;
        private HelpBox noRoomEmptyBox;
        private Button generateShellQuickBtn;
        private Button validateRoomQuickBtn;
        private Label contextTitleLabel;
        private VisualElement contextActionsContainer;

        public RRSOverviewPanel(
            Action onCreateNewRoom,
            Action onGenerateShell,
            Action<RRSStudioSection> onNavigateSection,
            Action onRunLayoutValidation,
            Action onRunConnectivityAnalysis)
        {
            this.onCreateNewRoom = onCreateNewRoom;
            this.onGenerateShell = onGenerateShell;
            this.onNavigateSection = onNavigateSection;
            this.onRunLayoutValidation = onRunLayoutValidation;
            this.onRunConnectivityAnalysis = onRunConnectivityAnalysis;
        }

        public VisualElement Build()
        {
            var container = new VisualElement();

            // 1. Scene & Active Room Summary
            var sceneCard = RRSUIStyles.CreateCard(
                "Scene & Room Overview",
                "High-level snapshot of RRS rooms in the active scene.");

            sceneSummaryLabel = new Label("Scene: -");
            sceneSummaryLabel.style.fontSize = 11f;
            sceneSummaryLabel.style.color = RRSUIStyles.PrimaryText;
            sceneSummaryLabel.style.marginBottom = 6f;
            sceneCard.Add(sceneSummaryLabel);

            var activeBox = RRSUIStyles.CreateSubCard("Active Room");
            activeRoomTitleLabel = new Label("None");
            activeRoomTitleLabel.style.fontSize = 12f;
            activeRoomTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            activeRoomTitleLabel.style.color = RRSUIStyles.PrimaryText;
            activeBox.Add(activeRoomTitleLabel);

            activeRoomMetaLabel = new Label(string.Empty);
            activeRoomMetaLabel.style.fontSize = 10f;
            activeRoomMetaLabel.style.color = RRSUIStyles.MutedText;
            activeRoomMetaLabel.style.whiteSpace = WhiteSpace.Normal;
            activeRoomMetaLabel.style.marginTop = 2f;
            activeBox.Add(activeRoomMetaLabel);

            activeRoomStatusLabel = new Label(string.Empty);
            activeRoomStatusLabel.style.fontSize = 10f;
            activeRoomStatusLabel.style.marginTop = 3f;
            activeBox.Add(activeRoomStatusLabel);

            noRoomEmptyBox = RRSUIStyles.CreateEmptyState(
                "No RoomDefinition is loaded. Create a new room or select one from the Layout tab.");
            activeBox.Add(noRoomEmptyBox);

            sceneCard.Add(activeBox);
            container.Add(sceneCard);

            // 2. Quick Actions
            var actionsCard = RRSUIStyles.CreateCard("Quick Actions");
            var row1 = new VisualElement();
            row1.style.flexDirection = FlexDirection.Row;
            row1.style.marginBottom = 4f;

            var createBtn = RRSUIStyles.CreatePrimaryButton("+ Create Room", () => onCreateNewRoom?.Invoke());
            createBtn.style.flexGrow = 1f;
            createBtn.style.marginRight = 4f;
            row1.Add(createBtn);

            generateShellQuickBtn = RRSUIStyles.CreateSecondaryButton("Generate Shell", () => onGenerateShell?.Invoke());
            generateShellQuickBtn.style.flexGrow = 1f;
            generateShellQuickBtn.style.height = 24f;
            row1.Add(generateShellQuickBtn);
            actionsCard.Add(row1);

            var row2 = new VisualElement();
            row2.style.flexDirection = FlexDirection.Row;

            var layoutBtn = RRSUIStyles.CreateSecondaryButton("Layout Planner", () => onNavigateSection?.Invoke(RRSStudioSection.Layout));
            layoutBtn.style.flexGrow = 1f;
            layoutBtn.style.marginRight = 4f;
            row2.Add(layoutBtn);

            validateRoomQuickBtn = RRSUIStyles.CreateSecondaryButton("Validate Room", () =>
            {
                onNavigateSection?.Invoke(RRSStudioSection.Analysis);
                onRunLayoutValidation?.Invoke();
            });
            validateRoomQuickBtn.style.flexGrow = 1f;
            validateRoomQuickBtn.style.marginRight = 4f;
            row2.Add(validateRoomQuickBtn);

            var connBtn = RRSUIStyles.CreateSecondaryButton("Analyze Connections", () =>
            {
                onNavigateSection?.Invoke(RRSStudioSection.Analysis);
                onRunConnectivityAnalysis?.Invoke();
            });
            connBtn.style.flexGrow = 1f;
            row2.Add(connBtn);
            actionsCard.Add(row2);

            container.Add(actionsCard);

            // 3. Context-Aware Selection Card
            var contextCard = RRSUIStyles.CreateCard("Context Actions", "Quick shortcuts based on your current Unity Selection.");
            contextTitleLabel = new Label("Nothing selected in Scene.");
            contextTitleLabel.style.fontSize = 11f;
            contextTitleLabel.style.color = RRSUIStyles.MutedText;
            contextTitleLabel.style.whiteSpace = WhiteSpace.Normal;
            contextTitleLabel.style.marginBottom = 6f;
            contextCard.Add(contextTitleLabel);

            contextActionsContainer = new VisualElement();
            contextActionsContainer.style.flexDirection = FlexDirection.Row;
            contextActionsContainer.style.flexWrap = Wrap.Wrap;
            contextCard.Add(contextActionsContainer);

            container.Add(contextCard);

            Refresh(activeRoom);
            return container;
        }

        public void Refresh(RoomDefinition currentRoom)
        {
            activeRoom = currentRoom;
            if (sceneSummaryLabel == null)
            {
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            RoomRootManager.FindAllRoomRootsInScene(activeScene, sceneRooms);
            sceneSummaryLabel.text = $"Active Scene: '{activeScene.name}' — {sceneRooms.Count} RRS room(s) in scene";

            bool hasRoom = activeRoom != null;
            generateShellQuickBtn?.SetEnabled(hasRoom);
            validateRoomQuickBtn?.SetEnabled(hasRoom);

            if (!hasRoom)
            {
                activeRoomTitleLabel.text = "No Room Selected";
                activeRoomMetaLabel.text = string.Empty;
                activeRoomStatusLabel.text = string.Empty;
                noRoomEmptyBox.style.display = DisplayStyle.Flex;
            }
            else
            {
                noRoomEmptyBox.style.display = DisplayStyle.None;
                activeRoomTitleLabel.text = string.IsNullOrWhiteSpace(activeRoom.RoomName) ? activeRoom.name : activeRoom.RoomName;
                int openingCount = activeRoom.Openings != null ? activeRoom.Openings.Count : 0;
                activeRoomMetaLabel.text =
                    $"{activeRoom.RoomType} | {activeRoom.Width:0.##}m × {activeRoom.Length:0.##}m × {activeRoom.WallHeight:0.##}m | {openingCount} opening(s)";

                RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
                List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(activeRoom);
                string sceneState = root != null ? $"In Scene ('{root.name}')" : "Not Yet in Scene";
                activeRoomStatusLabel.text = issues.Count == 0
                    ? $"Definition: Valid | {sceneState}"
                    : $"Definition: {issues.Count} issue(s) | {sceneState}";
                activeRoomStatusLabel.style.color = issues.Count == 0
                    ? RRSUIStyles.SuccessGreen
                    : RRSUIStyles.WarningAmber;
            }

            RefreshContextSelection();
        }

        public void RefreshContextSelection()
        {
            if (contextTitleLabel == null || contextActionsContainer == null)
            {
                return;
            }

            contextActionsContainer.Clear();
            GameObject selected = Selection.activeGameObject;

            if (selected == null)
            {
                contextTitleLabel.text = "No scene object selected. Select an RRS room or furniture item in the Scene/Hierarchy for contextual shortcuts.";
                return;
            }

            RRSRoomRoot parentRoot = selected.GetComponentInParent<RRSRoomRoot>();
            if (parentRoot == null)
            {
                contextTitleLabel.text = $"Selected '{selected.name}' is outside any RRS room root.";
                return;
            }

            Transform placedContainer = parentRoot.transform.Find(RRSRoomRoot.PlacedFurnitureName);
            bool isPlacedFurniture = placedContainer != null &&
                                     selected.transform != placedContainer &&
                                     selected.transform.IsChildOf(placedContainer);

            if (isPlacedFurniture)
            {
                contextTitleLabel.text = $"Selected Furniture: '{selected.name}' inside '{parentRoot.name}'";
                AddContextJumpButton("Furniture Tools", RRSStudioSection.Furniture);
                AddContextJumpButton("Validate Layout", RRSStudioSection.Analysis);
                return;
            }

            contextTitleLabel.text = $"Selected Room Root: '{parentRoot.name}'";
            AddContextJumpButton("Room Config", RRSStudioSection.Room);
            AddContextJumpButton("Openings", RRSStudioSection.Openings);
            AddContextJumpButton("Furniture", RRSStudioSection.Furniture);
            AddContextJumpButton("Layout Planner", RRSStudioSection.Layout);
        }

        private void AddContextJumpButton(string label, RRSStudioSection section)
        {
            var btn = RRSUIStyles.CreateSecondaryButton(label, () => onNavigateSection?.Invoke(section));
            btn.style.marginRight = 4f;
            btn.style.marginBottom = 4f;
            contextActionsContainer.Add(btn);
        }
    }
}
