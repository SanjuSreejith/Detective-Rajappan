using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Modular UI Toolkit panel for Phase 4A/4B Furniture Placement, Snapping, and Alignment
    /// inside <see cref="RajappanRoomStudioWindow"/>.
    /// </summary>
    public sealed class RRSFurniturePanel
    {
        private readonly RRSSceneViewFurnitureOverlay sceneViewOverlay;
        private readonly RRSFurniturePlacementSettings settings;
        private readonly RRSFurnitureCatalog catalog = new RRSFurnitureCatalog();
        private RRSFurnitureBrowserView browserView;
        private RRSFurnitureArrangementView arrangementView;
        private RRSMeshCraftSection meshCraftSection;
        private RRSDecorationView decorationView;

        private RoomDefinition activeRoom;
        private GameObject selectedPrefab;

        private Label targetRoomLabel;
        private ObjectField prefabField;
        private Toggle gridSnapToggle;
        private FloatField gridSizeField;
        private Toggle showGridToggle;
        private Toggle rotationSnapToggle;
        private FloatField rotationIncrementField;

        private Button placeInSceneViewButton;
        private Button cancelPlacementButton;
        private Button placeAtCenterButton;
        private Label placementStatusLabel;

        private Label selectedFurnitureLabel;
        private Button duplicateButton;
        private Button deleteButton;
        private Button alignCenterButton;
        private Button alignWallButton;
        private Button alignAxesButton;
        private HelpBox feedbackBox;

        public RRSFurniturePanel(RRSSceneViewFurnitureOverlay sceneViewOverlay)
        {
            this.sceneViewOverlay = sceneViewOverlay;
            settings = sceneViewOverlay.Settings;
        }

        public VisualElement Build(VisualElement panelContainer)
        {
            targetRoomLabel = new Label("Target Room: None");
            targetRoomLabel.style.fontSize = 11f;
            targetRoomLabel.style.color = new Color(0.75f, 0.77f, 0.80f, 1f);
            targetRoomLabel.style.marginBottom = 6f;
            panelContainer.Add(targetRoomLabel);

            prefabField = new ObjectField("Furniture Prefab")
            {
                objectType = typeof(GameObject),
                allowSceneObjects = false,
                value = selectedPrefab
            };
            prefabField.RegisterValueChangedCallback(evt =>
            {
                selectedPrefab = evt.newValue as GameObject;
                if (sceneViewOverlay.IsActive)
                {
                    sceneViewOverlay.CancelPlacement(notify: false);
                }

                browserView?.SetSelectedPrefab(selectedPrefab);
                RefreshState();
            });
            panelContainer.Add(prefabField);

            browserView = new RRSFurnitureBrowserView(catalog, prefab =>
            {
                selectedPrefab = prefab;
                prefabField?.SetValueWithoutNotify(prefab);
                if (sceneViewOverlay.IsActive)
                {
                    sceneViewOverlay.CancelPlacement(notify: false);
                }

                RefreshState();
            });
            panelContainer.Add(browserView.Build());

            BuildSnappingControls(panelContainer);

            var placeRow = new VisualElement();
            placeRow.style.flexDirection = FlexDirection.Row;
            placeRow.style.marginTop = 6f;

            placeInSceneViewButton = new Button(HandleStartSceneViewPlacement)
            {
                text = "Place Furniture (SceneView)"
            };
            placeInSceneViewButton.style.flexGrow = 1f;
            placeInSceneViewButton.style.height = 26f;
            placeInSceneViewButton.style.marginRight = 4f;

            cancelPlacementButton = new Button(HandleCancelPlacement)
            {
                text = "Cancel"
            };
            cancelPlacementButton.style.width = 72f;
            cancelPlacementButton.style.height = 26f;

            placeRow.Add(placeInSceneViewButton);
            placeRow.Add(cancelPlacementButton);
            panelContainer.Add(placeRow);

            placeAtCenterButton = new Button(HandlePlaceAtCenter)
            {
                text = "Place at Room Center"
            };
            placeAtCenterButton.style.height = 22f;
            placeAtCenterButton.style.marginTop = 4f;
            panelContainer.Add(placeAtCenterButton);

            placementStatusLabel = new Label("Placement Mode: Inactive");
            placementStatusLabel.style.fontSize = 10f;
            placementStatusLabel.style.color = new Color(0.65f, 0.67f, 0.70f, 1f);
            placementStatusLabel.style.marginTop = 4f;
            placementStatusLabel.style.marginBottom = 6f;
            panelContainer.Add(placementStatusLabel);

            selectedFurnitureLabel = new Label("Selected Furniture: None");
            selectedFurnitureLabel.style.fontSize = 11f;
            selectedFurnitureLabel.style.color = new Color(0.80f, 0.82f, 0.85f, 1f);
            selectedFurnitureLabel.style.marginBottom = 4f;
            panelContainer.Add(selectedFurnitureLabel);

            var selectionRow = new VisualElement();
            selectionRow.style.flexDirection = FlexDirection.Row;

            duplicateButton = new Button(HandleDuplicateSelected)
            {
                text = "Duplicate"
            };
            duplicateButton.style.flexGrow = 1f;
            duplicateButton.style.height = 22f;
            duplicateButton.style.marginRight = 4f;

            deleteButton = new Button(HandleDeleteSelected)
            {
                text = "Delete"
            };
            deleteButton.style.flexGrow = 1f;
            deleteButton.style.height = 22f;
            deleteButton.style.backgroundColor = new Color(0.45f, 0.22f, 0.22f, 1f);

            selectionRow.Add(duplicateButton);
            selectionRow.Add(deleteButton);
            panelContainer.Add(selectionRow);

            var alignRow = new VisualElement();
            alignRow.style.flexDirection = FlexDirection.Row;
            alignRow.style.marginTop = 4f;

            alignCenterButton = new Button(HandleAlignCenter) { text = "Align Center" };
            alignCenterButton.style.flexGrow = 1f;
            alignCenterButton.style.height = 21f;
            alignCenterButton.style.marginRight = 4f;

            alignWallButton = new Button(HandleAlignNearestWall) { text = "Nearest Wall" };
            alignWallButton.style.flexGrow = 1f;
            alignWallButton.style.height = 21f;
            alignWallButton.style.marginRight = 4f;

            alignAxesButton = new Button(HandleAlignAxes) { text = "Align 90°" };
            alignAxesButton.style.flexGrow = 1f;
            alignAxesButton.style.height = 21f;

            alignRow.Add(alignCenterButton);
            alignRow.Add(alignWallButton);
            alignRow.Add(alignAxesButton);
            panelContainer.Add(alignRow);

            arrangementView = new RRSFurnitureArrangementView(
                () => activeRoom != null ? RoomRootManager.FindRoomRoot(activeRoom) : null,
                ShowResultFeedback);
            panelContainer.Add(arrangementView.Build());

            meshCraftSection = new RRSMeshCraftSection(
                () => activeRoom != null ? RoomRootManager.FindRoomRoot(activeRoom) : null,
                settings,
                result =>
                {
                    ShowResultFeedback(result);
                    RefreshState();
                });
            panelContainer.Add(meshCraftSection.Build());

            decorationView = new RRSDecorationView(
                () => activeRoom != null ? RoomRootManager.FindRoomRoot(activeRoom) : null,
                () => selectedPrefab,
                result =>
                {
                    ShowResultFeedback(result);
                    RefreshState();
                });
            panelContainer.Add(decorationView.Build());

            feedbackBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            feedbackBox.style.marginTop = 6f;
            feedbackBox.style.display = DisplayStyle.None;
            panelContainer.Add(feedbackBox);

            RefreshState();
            return panelContainer;
        }

        private void BuildSnappingControls(VisualElement panelContainer)
        {
            var gridRow = new VisualElement();
            gridRow.style.flexDirection = FlexDirection.Row;
            gridRow.style.alignItems = Align.Center;
            gridRow.style.marginTop = 4f;

            gridSnapToggle = new Toggle("Grid Snap") { value = settings.EnableGridSnap };
            gridSnapToggle.labelElement.style.minWidth = 70f;
            gridSnapToggle.style.marginRight = 8f;
            gridSnapToggle.RegisterValueChangedCallback(evt =>
            {
                settings.EnableGridSnap = evt.newValue;
                gridSizeField?.SetEnabled(settings.EnableGridSnap);
                showGridToggle?.SetEnabled(settings.EnableGridSnap);
                SceneView.RepaintAll();
            });

            gridSizeField = new FloatField("Size (m)") { value = settings.GridSize };
            gridSizeField.labelElement.style.minWidth = 48f;
            gridSizeField.style.flexGrow = 1f;
            gridSizeField.style.marginRight = 6f;
            gridSizeField.RegisterValueChangedCallback(evt =>
            {
                float clamped = Mathf.Max(0.05f, evt.newValue);
                settings.GridSize = clamped;
                if (!Mathf.Approximately(clamped, evt.newValue))
                {
                    gridSizeField.SetValueWithoutNotify(clamped);
                }

                SceneView.RepaintAll();
            });

            showGridToggle = new Toggle("Show Grid") { value = settings.ShowGrid };
            showGridToggle.labelElement.style.minWidth = 64f;
            showGridToggle.RegisterValueChangedCallback(evt =>
            {
                settings.ShowGrid = evt.newValue;
                SceneView.RepaintAll();
            });

            gridRow.Add(gridSnapToggle);
            gridRow.Add(gridSizeField);
            gridRow.Add(showGridToggle);
            panelContainer.Add(gridRow);

            var rotRow = new VisualElement();
            rotRow.style.flexDirection = FlexDirection.Row;
            rotRow.style.alignItems = Align.Center;
            rotRow.style.marginTop = 2f;

            rotationSnapToggle = new Toggle("Rot Snap") { value = settings.EnableRotationSnap };
            rotationSnapToggle.labelElement.style.minWidth = 70f;
            rotationSnapToggle.style.marginRight = 8f;
            rotationSnapToggle.RegisterValueChangedCallback(evt =>
            {
                settings.EnableRotationSnap = evt.newValue;
                rotationIncrementField?.SetEnabled(settings.EnableRotationSnap);
            });

            rotationIncrementField = new FloatField("Step (°)") { value = settings.RotationIncrement };
            rotationIncrementField.labelElement.style.minWidth = 48f;
            rotationIncrementField.style.flexGrow = 1f;
            rotationIncrementField.RegisterValueChangedCallback(evt =>
            {
                float clamped = Mathf.Clamp(evt.newValue, 1f, 180f);
                settings.RotationIncrement = clamped;
                if (!Mathf.Approximately(clamped, evt.newValue))
                {
                    rotationIncrementField.SetValueWithoutNotify(clamped);
                }
            });

            rotRow.Add(rotationSnapToggle);
            rotRow.Add(rotationIncrementField);
            panelContainer.Add(rotRow);
        }

        public void SetRoom(RoomDefinition room, bool clearFeedback = true)
        {
            activeRoom = room;
            sceneViewOverlay.SetRoom(room);

            if (clearFeedback && feedbackBox != null)
            {
                feedbackBox.style.display = DisplayStyle.None;
            }

            RefreshState();
        }

        public void RefreshState()
        {
            if (targetRoomLabel == null)
            {
                return;
            }

            RRSRoomRoot roomRoot = activeRoom != null ? RoomRootManager.FindRoomRoot(activeRoom) : null;
            bool hasRoomInScene = roomRoot != null;
            bool hasPrefab = selectedPrefab != null;
            bool placing = sceneViewOverlay.IsActive;

            if (activeRoom == null)
            {
                targetRoomLabel.text = "Target Room: None";
                targetRoomLabel.style.color = new Color(0.65f, 0.67f, 0.70f, 1f);
            }
            else if (hasRoomInScene)
            {
                targetRoomLabel.text = $"Target Room: {roomRoot.name}";
                targetRoomLabel.style.color = new Color(0.48f, 0.82f, 0.55f, 1f);
            }
            else
            {
                targetRoomLabel.text = $"Target Room: '{activeRoom.RoomName}' not yet created in active scene";
                targetRoomLabel.style.color = new Color(0.95f, 0.78f, 0.35f, 1f);
            }

            placeInSceneViewButton?.SetEnabled(hasRoomInScene && hasPrefab && !placing);
            cancelPlacementButton?.SetEnabled(placing);
            placeAtCenterButton?.SetEnabled(hasRoomInScene && hasPrefab);

            if (placementStatusLabel != null)
            {
                placementStatusLabel.text = placing
                    ? "Placement Mode: ACTIVE — Left-click inside room to place, R to rotate, Esc to cancel."
                    : "Placement Mode: Inactive (select a prefab and click Place Furniture).";
                placementStatusLabel.style.color = placing
                    ? new Color(0.48f, 0.82f, 0.55f, 1f)
                    : new Color(0.65f, 0.67f, 0.70f, 1f);
            }

            GameObject selectedFurniture = hasRoomInScene
                ? RRSFurniturePlacementUtility.GetSelectedFurnitureInRoom(roomRoot)
                : null;
            bool hasSelectedFurniture = selectedFurniture != null;

            if (selectedFurnitureLabel != null)
            {
                selectedFurnitureLabel.text = hasSelectedFurniture
                    ? $"Selected Furniture: {selectedFurniture.name}"
                    : "Selected Furniture: None (select an object inside _RRS_Placed_Furniture)";
            }

            duplicateButton?.SetEnabled(hasSelectedFurniture);
            deleteButton?.SetEnabled(hasSelectedFurniture);
            alignCenterButton?.SetEnabled(hasSelectedFurniture);
            alignWallButton?.SetEnabled(hasSelectedFurniture);
            alignAxesButton?.SetEnabled(hasSelectedFurniture);
            arrangementView?.RefreshState();
            meshCraftSection?.RefreshState();
        }

        public void ShowResultFeedback(FurnitureActionResult result)
        {
            ShowFeedback(result.Success, result.Message);
        }

        private void HandleStartSceneViewPlacement()
        {
            if (activeRoom == null || selectedPrefab == null)
            {
                ShowFeedback(false, "Select a RoomDefinition and assign a Furniture Prefab first.");
                return;
            }

            if (!sceneViewOverlay.StartPlacement(activeRoom, selectedPrefab))
            {
                ShowFeedback(false, $"No room root found in the active scene for '{activeRoom.RoomName}'.");
                return;
            }

            ShowFeedback(true, $"SceneView placement active for '{selectedPrefab.name}'. Click inside the room floor to place (press R to rotate).");
            RefreshState();
        }

        private void HandleCancelPlacement()
        {
            sceneViewOverlay.CancelPlacement(notify: false);
            ShowFeedback(true, "Furniture placement cancelled.");
            RefreshState();
        }

        private void HandlePlaceAtCenter()
        {
            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(activeRoom);
            FurnitureActionResult result = RRSFurniturePlacementUtility.PlaceFurniture(
                roomRoot,
                selectedPrefab,
                Vector3.zero,
                Quaternion.identity,
                settings,
                selectInEditor: true);
            ShowResultFeedback(result);
            RefreshState();
        }

        private void HandleDuplicateSelected()
        {
            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(activeRoom);
            ShowResultFeedback(RRSFurniturePlacementUtility.DuplicateSelectedFurniture(roomRoot));
            RefreshState();
        }

        private void HandleDeleteSelected()
        {
            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(activeRoom);
            ShowResultFeedback(RRSFurniturePlacementUtility.DeleteSelectedFurniture(roomRoot));
            RefreshState();
        }

        private void HandleAlignCenter()
        {
            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(activeRoom);
            ShowResultFeedback(RRSFurniturePlacementUtility.AlignSelectedToRoomCenter(roomRoot));
        }

        private void HandleAlignNearestWall()
        {
            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(activeRoom);
            ShowResultFeedback(RRSFurniturePlacementUtility.AlignSelectedToNearestWall(roomRoot));
        }

        private void HandleAlignAxes()
        {
            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(activeRoom);
            ShowResultFeedback(RRSFurniturePlacementUtility.AlignSelectedRotationToRoomAxes(roomRoot));
        }

        private void ShowFeedback(bool success, string message)
        {
            if (feedbackBox == null) return;

            if (string.IsNullOrEmpty(message))
            {
                feedbackBox.style.display = DisplayStyle.None;
                return;
            }

            feedbackBox.text = message;
            feedbackBox.messageType = success ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning;
            feedbackBox.style.display = DisplayStyle.Flex;
        }
    }
}
