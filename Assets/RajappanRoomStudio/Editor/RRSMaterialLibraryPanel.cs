using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// UI Toolkit panel for Phase 6H Centralized Material Library, Browser, Assignment, and Presets.
    /// </summary>
    public sealed class RRSMaterialLibraryPanel
    {
        private readonly Action onRoomMaterialsChanged;
        private readonly List<RRSMaterialEntry> filteredEntries = new List<RRSMaterialEntry>();

        private RoomDefinition activeRoom;
        private RRSMaterialLibrary activeLibrary;
        private RRSMaterialEntry selectedEntry;
        private string searchQuery = string.Empty;
        private string selectedCategory = "All";

        private ObjectField libraryField;
        private Button scanButton;
        private TextField searchField;
        private DropdownField categoryDropdown;
        private ListView materialListView;
        private Label emptyListLabel;

        private Image previewImage;
        private Label selectedTitleLabel;
        private Label selectedMetaLabel;
        private EnumField targetField;
        private EnumField wallSideField;
        private Button assignButton;
        private Button clearSelectionButton;

        private TextField newPresetNameField;
        private EnumField newPresetScopeField;
        private DropdownField presetDropdown;
        private Button applyPresetButton;
        private Button savePresetButton;
        private VisualElement validationBannerContainer;
        private HelpBox feedbackBox;

        public RRSMaterialLibraryPanel(Action onRoomMaterialsChanged)
        {
            this.onRoomMaterialsChanged = onRoomMaterialsChanged;
        }

        public VisualElement Build(VisualElement panel)
        {
            // Library Selection & Discovery
            var libRow = new VisualElement();
            libRow.style.flexDirection = FlexDirection.Row;
            libRow.style.marginBottom = 4f;

            libraryField = new ObjectField("Material Library")
            {
                objectType = typeof(RRSMaterialLibrary),
                allowSceneObjects = false,
                value = activeLibrary
            };
            libraryField.style.flexGrow = 1f;
            libraryField.RegisterValueChangedCallback(evt =>
            {
                SetLibrary(evt.newValue as RRSMaterialLibrary);
            });
            libRow.Add(libraryField);
            panel.Add(libRow);

            var libActions = new VisualElement();
            libActions.style.flexDirection = FlexDirection.Row;
            libActions.style.marginBottom = 6f;

            var createLibBtn = RRSUIStyles.CreateSecondaryButton("+ New Library", CreateNewLibraryAsset);
            createLibBtn.style.flexGrow = 1f;
            createLibBtn.style.marginRight = 4f;
            libActions.Add(createLibBtn);

            scanButton = RRSUIStyles.CreatePrimaryButton("Scan Project Materials", () =>
            {
                if (activeLibrary == null) return;
                int added = RRSMaterialLibraryUtility.DiscoverProjectMaterials(activeLibrary);
                AssetDatabase.SaveAssets();
                RefreshList();
                ShowFeedback($"Scanned Assets/: added {added} material(s) to '{activeLibrary.name}'.", HelpBoxMessageType.Info);
            });
            scanButton.style.flexGrow = 1f;
            libActions.Add(scanButton);
            panel.Add(libActions);

            validationBannerContainer = new VisualElement();
            panel.Add(validationBannerContainer);

            // Search & Filter
            var filterRow = new VisualElement();
            filterRow.style.flexDirection = FlexDirection.Row;
            filterRow.style.marginBottom = 4f;

            searchField = new TextField("Search") { value = string.Empty };
            searchField.style.flexGrow = 1f;
            searchField.style.marginRight = 4f;
            searchField.RegisterValueChangedCallback(evt =>
            {
                searchQuery = evt.newValue;
                RefreshList();
            });
            filterRow.Add(searchField);

            var categories = new List<string> { "All" };
            categories.AddRange(RRSMaterialLibrary.DefaultCategories);
            categoryDropdown = new DropdownField(categories, 0);
            categoryDropdown.style.width = 104f;
            categoryDropdown.RegisterValueChangedCallback(evt =>
            {
                selectedCategory = evt.newValue;
                RefreshList();
            });
            filterRow.Add(categoryDropdown);
            panel.Add(filterRow);

            // Virtualized Material List
            materialListView = new ListView(
                filteredEntries,
                itemHeight: 38f,
                makeItem: MakeMaterialRow,
                bindItem: BindMaterialRow);
            materialListView.selectionType = SelectionType.Single;
            materialListView.style.height = 170f;
            materialListView.style.backgroundColor = RRSUIStyles.SubCardBg;
            materialListView.style.borderTopLeftRadius = 4f;
            materialListView.style.borderTopRightRadius = 4f;
            materialListView.style.borderBottomLeftRadius = 4f;
            materialListView.style.borderBottomRightRadius = 4f;
            materialListView.style.marginBottom = 6f;
            materialListView.selectionChanged += OnMaterialSelectionChanged;
            panel.Add(materialListView);

            emptyListLabel = new Label("Select or create a Material Library, then click 'Scan Project Materials'.");
            emptyListLabel.style.fontSize = 10f;
            emptyListLabel.style.color = RRSUIStyles.MutedText;
            emptyListLabel.style.marginBottom = 6f;
            panel.Add(emptyListLabel);

            // Selected Material Preview & Assignment
            var assignCard = RRSUIStyles.CreateSubCard("Material Preview & Assignment");
            var previewRow = new VisualElement();
            previewRow.style.flexDirection = FlexDirection.Row;
            previewRow.style.alignItems = Align.Center;
            previewRow.style.marginBottom = 6f;

            previewImage = new Image();
            previewImage.style.width = 48f;
            previewImage.style.height = 48f;
            previewImage.style.backgroundColor = RRSUIStyles.HeaderBg;
            previewImage.style.marginRight = 8f;
            previewRow.Add(previewImage);

            var previewMetaCol = new VisualElement();
            previewMetaCol.style.flexGrow = 1f;
            selectedTitleLabel = new Label("No Material Selected");
            selectedTitleLabel.style.fontSize = 11f;
            selectedTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            previewMetaCol.Add(selectedTitleLabel);

            selectedMetaLabel = new Label("Pick a material from the browser above.");
            selectedMetaLabel.style.fontSize = 10f;
            selectedMetaLabel.style.color = RRSUIStyles.MutedText;
            previewMetaCol.Add(selectedMetaLabel);
            previewRow.Add(previewMetaCol);

            clearSelectionButton = RRSUIStyles.CreateSecondaryButton("Clear", () =>
            {
                materialListView.ClearSelection();
                selectedEntry = null;
                RefreshSelectionPreview();
            });
            clearSelectionButton.style.width = 52f;
            previewRow.Add(clearSelectionButton);
            assignCard.Add(previewRow);

            targetField = new EnumField("Assign To", RRSMaterialAssignmentTarget.GlobalWall);
            targetField.RegisterValueChangedCallback(_ => RefreshAssignmentControls());
            assignCard.Add(targetField);

            wallSideField = new EnumField("Wall Side", RoomWallSide.North);
            assignCard.Add(wallSideField);

            assignButton = RRSUIStyles.CreatePrimaryButton("Assign Material to Active Room", ExecuteAssignMaterial);
            assignButton.style.marginTop = 4f;
            assignCard.Add(assignButton);
            panel.Add(assignCard);

            // Material Presets Card
            var presetCard = RRSUIStyles.CreateSubCard("Material Presets");
            presetDropdown = new DropdownField("Preset", new List<string> { "(None)" }, 0);
            presetCard.Add(presetDropdown);

            applyPresetButton = RRSUIStyles.CreateSecondaryButton("Apply Preset to Active Room", ExecuteApplyPreset);
            applyPresetButton.style.marginTop = 4f;
            applyPresetButton.style.marginBottom = 6f;
            presetCard.Add(applyPresetButton);

            presetCard.Add(RRSUIStyles.CreateSeparator());

            newPresetNameField = new TextField("New Preset Name") { value = "Kerala Room Preset" };
            presetCard.Add(newPresetNameField);
            newPresetScopeField = new EnumField("Scope", RRSMaterialPresetScope.EntireRoom);
            presetCard.Add(newPresetScopeField);

            savePresetButton = RRSUIStyles.CreateSecondaryButton("Save Active Room Materials as Preset", ExecuteSavePreset);
            savePresetButton.style.marginTop = 4f;
            presetCard.Add(savePresetButton);

            panel.Add(presetCard);

            feedbackBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            feedbackBox.style.marginTop = 6f;
            feedbackBox.style.display = DisplayStyle.None;
            panel.Add(feedbackBox);

            RefreshAll();
            return panel;
        }

        public void SetRoom(RoomDefinition room)
        {
            activeRoom = room;
            RefreshAssignmentControls();
        }

        public void SetLibrary(RRSMaterialLibrary library)
        {
            activeLibrary = library;
            if (libraryField != null && libraryField.value != library)
            {
                libraryField.SetValueWithoutNotify(library);
            }

            selectedEntry = null;
            RefreshAll();
        }

        private void RefreshAll()
        {
            scanButton?.SetEnabled(activeLibrary != null);
            RefreshList();
            RefreshPresetsDropdown();
            RefreshSelectionPreview();
            RefreshAssignmentControls();
            RefreshLibraryValidation();
        }

        private void RefreshList()
        {
            filteredEntries.Clear();
            if (activeLibrary != null)
            {
                activeLibrary.FilterEntries(searchQuery, selectedCategory, filteredEntries);
            }

            materialListView?.RefreshItems();
            if (emptyListLabel != null)
            {
                emptyListLabel.style.display = filteredEntries.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                emptyListLabel.text = activeLibrary == null
                    ? "Select or create a Material Library asset to browse materials."
                    : "No materials match the current search/category filter.";
            }
        }

        private void RefreshPresetsDropdown()
        {
            if (presetDropdown == null) return;
            var names = new List<string>();
            if (activeLibrary != null && activeLibrary.Presets.Count > 0)
            {
                for (int i = 0; i < activeLibrary.Presets.Count; i++)
                {
                    names.Add($"{activeLibrary.Presets[i].PresetName} ({activeLibrary.Presets[i].Scope})");
                }
            }
            else
            {
                names.Add("(No presets)");
            }

            presetDropdown.choices = names;
            presetDropdown.index = 0;
            bool hasPresets = activeLibrary != null && activeLibrary.Presets.Count > 0;
            applyPresetButton?.SetEnabled(hasPresets && activeRoom != null);
        }

        private void RefreshLibraryValidation()
        {
            if (validationBannerContainer == null) return;
            validationBannerContainer.Clear();
            if (activeLibrary == null) return;

            List<RoomValidationIssue> issues = RRSMaterialLibraryUtility.ValidateMaterialLibrary(activeLibrary);
            if (issues.Count > 0)
            {
                validationBannerContainer.Add(new HelpBox(
                    $"{issues.Count} missing or incomplete material reference(s) detected in '{activeLibrary.name}'.",
                    HelpBoxMessageType.Warning));
            }
        }

        private void OnMaterialSelectionChanged(IEnumerable<object> items)
        {
            selectedEntry = null;
            foreach (object obj in items)
            {
                selectedEntry = obj as RRSMaterialEntry;
                break;
            }

            RefreshSelectionPreview();
            RefreshAssignmentControls();
        }

        private void RefreshSelectionPreview()
        {
            if (previewImage == null || selectedTitleLabel == null || selectedMetaLabel == null) return;

            if (selectedEntry == null)
            {
                previewImage.image = null;
                selectedTitleLabel.text = "No Material Selected";
                selectedMetaLabel.text = "Pick a material from the list above.";
                clearSelectionButton?.SetEnabled(false);
                return;
            }

            clearSelectionButton?.SetEnabled(true);
            previewImage.image = RRSMaterialLibraryUtility.GetCachedPreview(selectedEntry.Material);
            selectedTitleLabel.text = string.IsNullOrWhiteSpace(selectedEntry.DisplayName) ? "(Unnamed)" : selectedEntry.DisplayName;
            selectedMetaLabel.text = selectedEntry.Material != null
                ? $"Category: {selectedEntry.Category}"
                : $"Category: {selectedEntry.Category} [Missing Material]";
        }

        private void RefreshAssignmentControls()
        {
            if (targetField == null || wallSideField == null) return;
            var target = (RRSMaterialAssignmentTarget)targetField.value;
            bool needsWall = target >= RRSMaterialAssignmentTarget.WallOverride &&
                             target <= RRSMaterialAssignmentTarget.WallPanels;
            wallSideField.style.display = needsWall ? DisplayStyle.Flex : DisplayStyle.None;

            bool canAssign = activeRoom != null && selectedEntry != null && selectedEntry.Material != null;
            assignButton?.SetEnabled(canAssign);
            savePresetButton?.SetEnabled(activeLibrary != null && activeRoom != null);
            bool hasPresets = activeLibrary != null && activeLibrary.Presets.Count > 0;
            applyPresetButton?.SetEnabled(hasPresets && activeRoom != null);
        }

        private void ExecuteAssignMaterial()
        {
            if (activeRoom == null || selectedEntry == null || selectedEntry.Material == null) return;
            var target = (RRSMaterialAssignmentTarget)targetField.value;
            var side = (RoomWallSide)wallSideField.value;

            if (RRSMaterialLibraryUtility.AssignMaterial(activeRoom, target, side, selectedEntry.Material, out string msg))
            {
                onRoomMaterialsChanged?.Invoke();
                ShowFeedback(msg, HelpBoxMessageType.Info);
            }
            else
            {
                ShowFeedback(msg, HelpBoxMessageType.Warning);
            }
        }

        private void ExecuteApplyPreset()
        {
            if (activeLibrary == null || activeRoom == null || activeLibrary.Presets.Count == 0) return;
            int idx = Mathf.Clamp(presetDropdown.index, 0, activeLibrary.Presets.Count - 1);
            RRSMaterialPreset preset = activeLibrary.Presets[idx];

            if (RRSMaterialLibraryUtility.ApplyMaterialPreset(activeRoom, preset, out string msg))
            {
                onRoomMaterialsChanged?.Invoke();
                ShowFeedback(msg, HelpBoxMessageType.Info);
            }
            else
            {
                ShowFeedback(msg, HelpBoxMessageType.Warning);
            }
        }

        private void ExecuteSavePreset()
        {
            if (activeLibrary == null || activeRoom == null) return;
            string name = string.IsNullOrWhiteSpace(newPresetNameField.value) ? $"{activeRoom.RoomName} Preset" : newPresetNameField.value.Trim();
            var scope = (RRSMaterialPresetScope)newPresetScopeField.value;

            Undo.RecordObject(activeLibrary, "Save Material Preset");
            activeLibrary.Presets.Add(new RRSMaterialPreset
            {
                PresetName = name,
                Scope = scope,
                FloorMaterial = activeRoom.FloorMaterial,
                WallMaterial = activeRoom.WallMaterial,
                CeilingMaterial = activeRoom.CeilingMaterial,
                DetailMaterial = activeRoom.ArchitecturalDetails.Skirting.Material
            });
            EditorUtility.SetDirty(activeLibrary);
            AssetDatabase.SaveAssets();
            RefreshPresetsDropdown();
            RefreshLibraryValidation();
            ShowFeedback($"Saved preset '{name}' ({scope}) to '{activeLibrary.name}'.", HelpBoxMessageType.Info);
        }

        private void CreateNewLibraryAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Material Library",
                "RRS_MaterialLibrary",
                "asset",
                "Choose a location to save the RRS Material Library asset.",
                "Assets/RajappanRoomStudio/Data");
            if (string.IsNullOrEmpty(path)) return;

            var lib = ScriptableObject.CreateInstance<RRSMaterialLibrary>();
            AssetDatabase.CreateAsset(lib, path);
            AssetDatabase.SaveAssets();
            SetLibrary(lib);
            ShowFeedback($"Created Material Library at '{path}'.", HelpBoxMessageType.Info);
        }

        private static VisualElement MakeMaterialRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 6f;
            row.style.paddingRight = 6f;

            var icon = new Image { name = "icon" };
            icon.style.width = 28f;
            icon.style.height = 28f;
            icon.style.marginRight = 8f;
            row.Add(icon);

            var col = new VisualElement();
            col.style.flexGrow = 1f;
            var title = new Label { name = "title" };
            title.style.fontSize = 11f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            col.Add(title);

            var sub = new Label { name = "sub" };
            sub.style.fontSize = 9f;
            sub.style.color = RRSUIStyles.MutedText;
            col.Add(sub);

            row.Add(col);
            return row;
        }

        private void BindMaterialRow(VisualElement element, int index)
        {
            if (index < 0 || index >= filteredEntries.Count) return;
            RRSMaterialEntry entry = filteredEntries[index];
            var icon = element.Q<Image>("icon");
            var title = element.Q<Label>("title");
            var sub = element.Q<Label>("sub");

            icon.image = RRSMaterialLibraryUtility.GetCachedPreview(entry.Material);
            title.text = string.IsNullOrWhiteSpace(entry.DisplayName) ? "(Unnamed)" : entry.DisplayName;
            sub.text = entry.Material != null
                ? entry.Category
                : $"{entry.Category} [Missing Material]";
            sub.style.color = entry.Material != null ? RRSUIStyles.MutedText : RRSUIStyles.WarningAmber;
        }

        private void ShowFeedback(string message, HelpBoxMessageType type)
        {
            if (feedbackBox == null) return;
            feedbackBox.text = message;
            feedbackBox.messageType = type;
            feedbackBox.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
