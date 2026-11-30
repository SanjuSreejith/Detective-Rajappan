using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Modular UI Toolkit controller for the Openings management section inside <see cref="RajappanRoomStudioWindow"/>.
    /// Separates Doors and Windows, exposes all editable <see cref="RoomOpening"/> fields with Undo support,
    /// displays <see cref="RoomDefinitionValidator"/> findings, and triggers explicit regeneration on demand.
    /// </summary>
    public sealed class RRSOpeningsPanel
    {
        private readonly Action onRoomDataMutated;
        private readonly Action<string> onOpeningSelected;
        private readonly HashSet<string> expandedOpeningIds = new HashSet<string>();

        private RoomDefinition activeRoom;
        private SerializedObject serializedRoom;
        private string selectedOpeningId = string.Empty;

        private Label summaryLabel;
        private EnumField wallSelectorField;
        private EnumField presetSelectorField;
        private Button addDoorButton;
        private Button addWindowButton;
        private Button addPresetButton;

        private VisualElement doorsListContainer;
        private VisualElement windowsListContainer;
        private Label emptyOpeningsLabel;
        private VisualElement openingValidationContainer;

        private Button regenerateWallsButton;
        private Button generateDoorsButton;
        private Button generateWindowsButton;
        private HelpBox actionFeedbackBox;

        public RRSOpeningsPanel(Action onRoomDataMutated, Action<string> onOpeningSelected = null)
        {
            this.onRoomDataMutated = onRoomDataMutated;
            this.onOpeningSelected = onOpeningSelected;
        }

        public void SelectOpening(string openingId)
        {
            selectedOpeningId = openingId ?? string.Empty;
            if (!string.IsNullOrEmpty(selectedOpeningId))
            {
                expandedOpeningIds.Add(selectedOpeningId);
            }

            Refresh();
        }

        public VisualElement Build(VisualElement panelContainer)
        {
            summaryLabel = new Label("Openings: 0");
            summaryLabel.style.fontSize = 11f;
            summaryLabel.style.color = new Color(0.75f, 0.77f, 0.80f, 1f);
            summaryLabel.style.marginBottom = 6f;
            panelContainer.Add(summaryLabel);

            wallSelectorField = new EnumField("Target Wall", RoomWallSide.North);
            panelContainer.Add(wallSelectorField);

            var quickAddRow = new VisualElement();
            quickAddRow.style.flexDirection = FlexDirection.Row;
            quickAddRow.style.marginTop = 4f;
            quickAddRow.style.marginBottom = 4f;

            addDoorButton = new Button(() => HandleAddOpening(RoomOpeningType.Door))
            {
                text = "+ Add Door"
            };
            addDoorButton.style.flexGrow = 1f;
            addDoorButton.style.height = 24f;
            addDoorButton.style.marginRight = 4f;

            addWindowButton = new Button(() => HandleAddOpening(RoomOpeningType.Window))
            {
                text = "+ Add Window"
            };
            addWindowButton.style.flexGrow = 1f;
            addWindowButton.style.height = 24f;

            quickAddRow.Add(addDoorButton);
            quickAddRow.Add(addWindowButton);
            panelContainer.Add(quickAddRow);

            var presetRow = new VisualElement();
            presetRow.style.flexDirection = FlexDirection.Row;
            presetRow.style.alignItems = Align.Center;
            presetRow.style.marginBottom = 8f;

            presetSelectorField = new EnumField("Preset", RoomOpeningPreset.StandardInteriorDoor);
            presetSelectorField.labelElement.style.minWidth = 48f;
            presetSelectorField.style.flexGrow = 1f;
            presetSelectorField.style.marginRight = 4f;

            addPresetButton = new Button(HandleAddPresetOpening)
            {
                text = "Add Preset"
            };
            addPresetButton.style.width = 86f;
            addPresetButton.style.height = 22f;

            presetRow.Add(presetSelectorField);
            presetRow.Add(addPresetButton);
            panelContainer.Add(presetRow);

            emptyOpeningsLabel = new Label("No openings defined yet. Add a Door or Window above.");
            emptyOpeningsLabel.style.fontSize = 11f;
            emptyOpeningsLabel.style.color = new Color(0.62f, 0.64f, 0.68f, 1f);
            emptyOpeningsLabel.style.marginBottom = 6f;
            panelContainer.Add(emptyOpeningsLabel);

            doorsListContainer = new VisualElement();
            doorsListContainer.style.marginBottom = 6f;
            panelContainer.Add(doorsListContainer);

            windowsListContainer = new VisualElement();
            windowsListContainer.style.marginBottom = 6f;
            panelContainer.Add(windowsListContainer);

            openingValidationContainer = new VisualElement();
            openingValidationContainer.style.marginBottom = 6f;
            panelContainer.Add(openingValidationContainer);

            var regenRow = new VisualElement();
            regenRow.style.flexDirection = FlexDirection.Row;

            regenerateWallsButton = new Button(HandleRegenerateWalls)
            {
                text = "Regen Walls"
            };
            regenerateWallsButton.tooltip = "Regenerate segmented walls for current openings";
            regenerateWallsButton.style.flexGrow = 1f;
            regenerateWallsButton.style.height = 24f;
            regenerateWallsButton.style.marginRight = 4f;

            generateDoorsButton = new Button(HandleGenerateDoors)
            {
                text = "Gen Doors"
            };
            generateDoorsButton.tooltip = "Generate / Regenerate Door prefabs";
            generateDoorsButton.style.flexGrow = 1f;
            generateDoorsButton.style.height = 24f;
            generateDoorsButton.style.marginRight = 4f;

            generateWindowsButton = new Button(HandleGenerateWindows)
            {
                text = "Gen Windows"
            };
            generateWindowsButton.tooltip = "Generate / Regenerate Window prefabs";
            generateWindowsButton.style.flexGrow = 1f;
            generateWindowsButton.style.height = 24f;

            regenRow.Add(regenerateWallsButton);
            regenRow.Add(generateDoorsButton);
            regenRow.Add(generateWindowsButton);
            panelContainer.Add(regenRow);

            actionFeedbackBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            actionFeedbackBox.style.marginTop = 6f;
            actionFeedbackBox.style.display = DisplayStyle.None;
            panelContainer.Add(actionFeedbackBox);

            return panelContainer;
        }

        public void SetRoom(RoomDefinition room, SerializedObject roomSerializedObject, bool clearFeedback = true)
        {
            activeRoom = room;
            serializedRoom = roomSerializedObject;

            bool hasRoom = activeRoom != null;
            addDoorButton?.SetEnabled(hasRoom);
            addWindowButton?.SetEnabled(hasRoom);
            addPresetButton?.SetEnabled(hasRoom);
            regenerateWallsButton?.SetEnabled(hasRoom);
            generateDoorsButton?.SetEnabled(hasRoom);
            generateWindowsButton?.SetEnabled(hasRoom);

            if (clearFeedback && actionFeedbackBox != null)
            {
                actionFeedbackBox.style.display = DisplayStyle.None;
            }

            Refresh();
        }

        public void Refresh()
        {
            if (summaryLabel == null || doorsListContainer == null || windowsListContainer == null)
            {
                return;
            }

            doorsListContainer.Clear();
            windowsListContainer.Clear();
            openingValidationContainer?.Clear();

            if (activeRoom == null || activeRoom.Openings == null)
            {
                summaryLabel.text = "Openings: 0";
                if (emptyOpeningsLabel != null) emptyOpeningsLabel.style.display = DisplayStyle.Flex;
                return;
            }

            List<RoomValidationIssue> openingIssues = RRSOpeningEditorUtility.GetOpeningValidationIssues(activeRoom);

            int doorCount = 0;
            int windowCount = 0;
            var doorIndices = new List<int>();
            var windowIndices = new List<int>();

            for (int i = 0; i < activeRoom.Openings.Count; i++)
            {
                RoomOpening opening = activeRoom.Openings[i];
                if (opening == null) continue;
                if (opening.OpeningType == RoomOpeningType.Door)
                {
                    doorCount++;
                    doorIndices.Add(i);
                }
                else
                {
                    windowCount++;
                    windowIndices.Add(i);
                }
            }

            summaryLabel.text = $"Openings: {activeRoom.Openings.Count} ({doorCount} Door(s), {windowCount} Window(s))";
            if (emptyOpeningsLabel != null)
            {
                emptyOpeningsLabel.style.display = activeRoom.Openings.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (doorIndices.Count > 0)
            {
                doorsListContainer.Add(CreateCategoryHeader($"Doors ({doorIndices.Count})"));
                for (int i = 0; i < doorIndices.Count; i++)
                {
                    int idx = doorIndices[i];
                    doorsListContainer.Add(BuildOpeningFoldout(idx, activeRoom.Openings[idx], openingIssues));
                }
            }

            if (windowIndices.Count > 0)
            {
                windowsListContainer.Add(CreateCategoryHeader($"Windows ({windowIndices.Count})"));
                for (int i = 0; i < windowIndices.Count; i++)
                {
                    int idx = windowIndices[i];
                    windowsListContainer.Add(BuildOpeningFoldout(idx, activeRoom.Openings[idx], openingIssues));
                }
            }

            RenderOpeningValidationSummary(openingIssues);
        }

        private static Label CreateCategoryHeader(string text)
        {
            var label = new Label(text);
            label.style.fontSize = 11f;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.color = new Color(0.84f, 0.86f, 0.90f, 1f);
            label.style.marginTop = 2f;
            label.style.marginBottom = 3f;
            return label;
        }

        private VisualElement BuildOpeningFoldout(
            int index,
            RoomOpening opening,
            IReadOnlyList<RoomValidationIssue> allOpeningIssues)
        {
            List<RoomValidationIssue> itemIssues = RRSOpeningEditorUtility.GetIssuesForOpeningIndex(allOpeningIssues, index);
            bool hasErrors = itemIssues.Exists(i => i.Severity == RoomValidationSeverity.Error);
            string shortId = !string.IsNullOrEmpty(opening.OpeningId) && opening.OpeningId.Length > 6
                ? opening.OpeningId.Substring(0, 6)
                : opening.OpeningId;

            string prefabTag = opening.Prefab == null ? " [No Prefab]" : string.Empty;
            string errorTag = hasErrors ? " [!]" : string.Empty;
            string yTag = opening.OpeningType == RoomOpeningType.Window ? $", Y={opening.VerticalOffset:0.##}m" : string.Empty;
            string headerText = $"{opening.OpeningType} • {opening.Wall} ({opening.Width:0.##}x{opening.Height:0.##}m @ {opening.HorizontalOffset:0.##}m{yTag}) #{shortId}{prefabTag}{errorTag}";

            bool isSelected = !string.IsNullOrEmpty(selectedOpeningId) && opening.OpeningId == selectedOpeningId;

            var card = new VisualElement();
            card.style.backgroundColor = isSelected
                ? new Color(0.22f, 0.24f, 0.28f, 1f)
                : new Color(0.18f, 0.18f, 0.19f, 1f);
            if (isSelected)
            {
                var highlight = new Color(0.95f, 0.85f, 0.35f, 1f);
                card.style.borderLeftWidth = 2f;
                card.style.borderLeftColor = highlight;
            }
            card.style.borderTopLeftRadius = 3f;
            card.style.borderTopRightRadius = 3f;
            card.style.borderBottomLeftRadius = 3f;
            card.style.borderBottomRightRadius = 3f;
            card.style.paddingLeft = 6f;
            card.style.paddingRight = 6f;
            card.style.paddingTop = 3f;
            card.style.paddingBottom = 3f;
            card.style.marginBottom = 4f;

            var foldout = new Foldout
            {
                text = headerText,
                value = expandedOpeningIds.Contains(opening.OpeningId)
            };
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue)
                {
                    expandedOpeningIds.Add(opening.OpeningId);
                    selectedOpeningId = opening.OpeningId;
                    onOpeningSelected?.Invoke(selectedOpeningId);
                }
                else
                {
                    expandedOpeningIds.Remove(opening.OpeningId);
                }
            });

            var idField = new TextField("Opening ID")
            {
                value = opening.OpeningId,
                isReadOnly = true
            };
            idField.SetEnabled(false);
            foldout.Add(idField);

            var typeField = new EnumField("Opening Type", opening.OpeningType);
            typeField.RegisterValueChangedCallback(evt =>
            {
                MutateOpening(index, "Change Opening Type", o => o.OpeningType = (RoomOpeningType)evt.newValue, rebuildList: true);
            });
            foldout.Add(typeField);

            var wallField = new EnumField("Wall Side", opening.Wall);
            wallField.RegisterValueChangedCallback(evt =>
            {
                MutateOpening(index, "Change Opening Wall", o => o.Wall = (RoomWallSide)evt.newValue, rebuildList: true);
            });
            foldout.Add(wallField);

            var hOffsetField = new FloatField("Horizontal Offset (m)") { value = opening.HorizontalOffset };
            hOffsetField.RegisterValueChangedCallback(evt =>
            {
                MutateOpening(index, "Edit Opening Horizontal Offset", o => o.HorizontalOffset = evt.newValue, rebuildList: false);
            });
            foldout.Add(hOffsetField);

            var widthField = new FloatField("Width (m)") { value = opening.Width };
            widthField.RegisterValueChangedCallback(evt =>
            {
                MutateOpening(index, "Edit Opening Width", o => o.Width = evt.newValue, rebuildList: false);
            });
            foldout.Add(widthField);

            var heightField = new FloatField("Height (m)") { value = opening.Height };
            heightField.RegisterValueChangedCallback(evt =>
            {
                MutateOpening(index, "Edit Opening Height", o => o.Height = evt.newValue, rebuildList: false);
            });
            foldout.Add(heightField);

            float maxSill = activeRoom != null
                ? Mathf.Max(0.1f, activeRoom.WallHeight - Mathf.Max(0.1f, opening.Height))
                : 3.0f;
            var vOffsetSlider = new Slider("Y Position / Sill (m)", 0f, maxSill)
            {
                value = Mathf.Clamp(opening.VerticalOffset, 0f, maxSill),
                showInputField = true
            };
            vOffsetSlider.RegisterValueChangedCallback(evt =>
            {
                float rounded = Mathf.Round(evt.newValue * 100f) * 0.01f;
                MutateOpening(index, "Edit Opening Y / Sill Height", o => o.VerticalOffset = rounded, rebuildList: false);
                SceneView.RepaintAll();
            });
            foldout.Add(vOffsetSlider);

            if (opening.OpeningType == RoomOpeningType.Window)
            {
                var sillPresetRow = new VisualElement();
                sillPresetRow.style.flexDirection = FlexDirection.Row;
                sillPresetRow.style.marginBottom = 4f;
                sillPresetRow.style.marginLeft = 122f;

                float[] sillPresets = { 0.45f, 0.9f, 1.2f };
                for (int p = 0; p < sillPresets.Length; p++)
                {
                    float targetSill = sillPresets[p];
                    var btn = RRSUIStyles.CreateSecondaryButton($"{targetSill:0.##}m", () =>
                    {
                        vOffsetSlider.value = Mathf.Clamp(targetSill, 0f, maxSill);
                    });
                    btn.style.flexGrow = 1f;
                    btn.style.height = 18f;
                    btn.style.fontSize = 10f;
                    if (p < sillPresets.Length - 1) btn.style.marginRight = 3f;
                    sillPresetRow.Add(btn);
                }

                foldout.Add(sillPresetRow);
            }

            var prefabField = new ObjectField("Prefab")
            {
                objectType = typeof(GameObject),
                allowSceneObjects = false,
                value = opening.Prefab
            };
            prefabField.RegisterValueChangedCallback(evt =>
            {
                MutateOpening(index, "Assign Opening Prefab", o => o.Prefab = evt.newValue as GameObject, rebuildList: true);
            });
            foldout.Add(prefabField);

            var flipToggle = new Toggle("Flip Facing") { value = opening.FlipFacing };
            flipToggle.RegisterValueChangedCallback(evt =>
            {
                MutateOpening(index, "Toggle Opening Flip Facing", o => o.FlipFacing = evt.newValue, rebuildList: false);
            });
            foldout.Add(flipToggle);

            var notesField = new TextField("Notes (Optional)") { value = opening.Notes };
            notesField.RegisterValueChangedCallback(evt =>
            {
                MutateOpening(index, "Edit Opening Notes", o => o.Notes = evt.newValue, rebuildList: false);
            });
            foldout.Add(notesField);

            // Apply Preset row
            var applyPresetRow = new VisualElement();
            applyPresetRow.style.flexDirection = FlexDirection.Row;
            applyPresetRow.style.marginTop = 4f;
            applyPresetRow.style.marginBottom = 4f;

            RoomOpeningPreset defaultPreset = opening.OpeningType == RoomOpeningType.Door
                ? RoomOpeningPreset.StandardInteriorDoor
                : RoomOpeningPreset.StandardWindow;
            var itemPresetField = new EnumField("Apply Preset", defaultPreset);
            itemPresetField.style.flexGrow = 1f;
            itemPresetField.style.marginRight = 4f;
            applyPresetRow.Add(itemPresetField);

            var applyPresetBtn = RRSUIStyles.CreateSecondaryButton("Apply", () =>
            {
                RoomOpeningPreset chosen = (RoomOpeningPreset)itemPresetField.value;
                MutateOpening(index, $"Apply Opening Preset ({chosen})", o => RoomOpeningPresets.ApplyPreset(o, chosen), rebuildList: true);
            });
            applyPresetBtn.style.width = 56f;
            applyPresetBtn.style.height = 20f;
            applyPresetRow.Add(applyPresetBtn);
            foldout.Add(applyPresetRow);

            // Construction: Frame, Trim & Door-Only Threshold
            foldout.Add(BuildConstructionSubSection(index, opening));

            if (opening.Prefab == null)
            {
                var noPrefabNote = new HelpBox("No prefab assigned (wall opening will generate; prefab placement will skip).", HelpBoxMessageType.Info);
                noPrefabNote.style.marginTop = 3f;
                foldout.Add(noPrefabNote);
            }

            for (int i = 0; i < itemIssues.Count; i++)
            {
                HelpBoxMessageType msgType = itemIssues[i].Severity == RoomValidationSeverity.Error
                    ? HelpBoxMessageType.Error
                    : HelpBoxMessageType.Warning;
                var issueBox = new HelpBox(itemIssues[i].Message, msgType);
                issueBox.style.marginTop = 2f;
                foldout.Add(issueBox);
            }

            var removeBtn = new Button(() => HandleRemoveOpening(index))
            {
                text = "Remove Opening"
            };
            removeBtn.style.marginTop = 4f;
            removeBtn.style.height = 20f;
            removeBtn.style.backgroundColor = new Color(0.45f, 0.22f, 0.22f, 1f);
            foldout.Add(removeBtn);

            card.Add(foldout);
            return card;
        }

        private VisualElement BuildConstructionSubSection(int index, RoomOpening opening)
        {
            var container = RRSUIStyles.CreateSubCard("Construction (Frame / Trim)");

            // Frame
            var frameToggle = new Toggle("Enable Frame") { value = opening.FrameConfig.Enabled };
            frameToggle.RegisterValueChangedCallback(evt =>
            {
                MutateOpening(index, "Toggle Opening Frame", o => o.FrameConfig.Enabled = evt.newValue, rebuildList: true);
            });
            container.Add(frameToggle);

            if (opening.FrameConfig.Enabled)
            {
                var framePrefabField = new ObjectField("Frame Prefab")
                {
                    objectType = typeof(GameObject),
                    allowSceneObjects = false,
                    value = opening.FrameConfig.FramePrefab
                };
                framePrefabField.RegisterValueChangedCallback(evt =>
                {
                    MutateOpening(index, "Assign Frame Prefab", o => o.FrameConfig.FramePrefab = evt.newValue as GameObject, rebuildList: false);
                });
                container.Add(framePrefabField);

                var frameThickField = new FloatField("Frame Thickness (m)") { value = opening.FrameConfig.FrameThickness };
                frameThickField.RegisterValueChangedCallback(evt =>
                {
                    MutateOpening(index, "Edit Frame Thickness", o => o.FrameConfig.FrameThickness = evt.newValue, rebuildList: false);
                });
                container.Add(frameThickField);

                var frameDepthField = new FloatField("Frame Depth Offset (m)") { value = opening.FrameConfig.FrameDepthOffset };
                frameDepthField.RegisterValueChangedCallback(evt =>
                {
                    MutateOpening(index, "Edit Frame Depth Offset", o => o.FrameConfig.FrameDepthOffset = evt.newValue, rebuildList: false);
                });
                container.Add(frameDepthField);
            }

            // Trim
            var trimToggle = new Toggle("Enable Trim") { value = opening.TrimConfig.Enabled };
            trimToggle.RegisterValueChangedCallback(evt =>
            {
                MutateOpening(index, "Toggle Opening Trim", o => o.TrimConfig.Enabled = evt.newValue, rebuildList: true);
            });
            container.Add(trimToggle);

            if (opening.TrimConfig.Enabled)
            {
                var trimPrefabField = new ObjectField("Trim Prefab")
                {
                    objectType = typeof(GameObject),
                    allowSceneObjects = false,
                    value = opening.TrimConfig.TrimPrefab
                };
                trimPrefabField.RegisterValueChangedCallback(evt =>
                {
                    MutateOpening(index, "Assign Trim Prefab", o => o.TrimConfig.TrimPrefab = evt.newValue as GameObject, rebuildList: false);
                });
                container.Add(trimPrefabField);

                var trimWidthField = new FloatField("Trim Width (m)") { value = opening.TrimConfig.TrimWidth };
                trimWidthField.RegisterValueChangedCallback(evt =>
                {
                    MutateOpening(index, "Edit Trim Width", o => o.TrimConfig.TrimWidth = evt.newValue, rebuildList: false);
                });
                container.Add(trimWidthField);

                var trimThickField = new FloatField("Trim Thickness (m)") { value = opening.TrimConfig.TrimThickness };
                trimThickField.RegisterValueChangedCallback(evt =>
                {
                    MutateOpening(index, "Edit Trim Thickness", o => o.TrimConfig.TrimThickness = evt.newValue, rebuildList: false);
                });
                container.Add(trimThickField);
            }

            // Door-only Threshold
            if (opening.OpeningType == RoomOpeningType.Door)
            {
                var thresholdToggle = new Toggle("Enable Door Threshold") { value = opening.ThresholdConfig.Enabled };
                thresholdToggle.RegisterValueChangedCallback(evt =>
                {
                    MutateOpening(index, "Toggle Door Threshold", o => o.ThresholdConfig.Enabled = evt.newValue, rebuildList: true);
                });
                container.Add(thresholdToggle);

                if (opening.ThresholdConfig.Enabled)
                {
                    var thresholdPrefabField = new ObjectField("Threshold Prefab")
                    {
                        objectType = typeof(GameObject),
                        allowSceneObjects = false,
                        value = opening.ThresholdConfig.ThresholdPrefab
                    };
                    thresholdPrefabField.RegisterValueChangedCallback(evt =>
                    {
                        MutateOpening(index, "Assign Threshold Prefab", o => o.ThresholdConfig.ThresholdPrefab = evt.newValue as GameObject, rebuildList: false);
                    });
                    container.Add(thresholdPrefabField);

                    var threshHeightField = new FloatField("Threshold Height (m)") { value = opening.ThresholdConfig.ThresholdHeight };
                    threshHeightField.RegisterValueChangedCallback(evt =>
                    {
                        MutateOpening(index, "Edit Threshold Height", o => o.ThresholdConfig.ThresholdHeight = evt.newValue, rebuildList: false);
                    });
                    container.Add(threshHeightField);

                    var threshDepthField = new FloatField("Threshold Depth (m)") { value = opening.ThresholdConfig.ThresholdDepth };
                    threshDepthField.RegisterValueChangedCallback(evt =>
                    {
                        MutateOpening(index, "Edit Threshold Depth", o => o.ThresholdConfig.ThresholdDepth = evt.newValue, rebuildList: false);
                    });
                    container.Add(threshDepthField);
                }
            }

            var resetConstrBtn = RRSUIStyles.CreateSecondaryButton("Reset Construction", () =>
            {
                MutateOpening(index, "Reset Opening Construction", o =>
                {
                    o.FrameConfig.Reset();
                    o.TrimConfig.Reset();
                    o.ThresholdConfig.Reset();
                }, rebuildList: true);
            });
            resetConstrBtn.style.marginTop = 4f;
            resetConstrBtn.style.height = 18f;
            container.Add(resetConstrBtn);

            return container;
        }

        private void RenderOpeningValidationSummary(List<RoomValidationIssue> openingIssues)
        {
            if (openingValidationContainer == null || openingIssues.Count == 0)
            {
                return;
            }

            var header = new Label($"Opening Validation ({openingIssues.Count} issue(s))");
            header.style.fontSize = 11f;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.color = new Color(0.95f, 0.55f, 0.45f, 1f);
            header.style.marginBottom = 3f;
            openingValidationContainer.Add(header);

            for (int i = 0; i < openingIssues.Count; i++)
            {
                HelpBoxMessageType type = openingIssues[i].Severity == RoomValidationSeverity.Error
                    ? HelpBoxMessageType.Error
                    : HelpBoxMessageType.Warning;
                var box = new HelpBox($"{openingIssues[i].Field}: {openingIssues[i].Message}", type);
                box.style.marginBottom = 2f;
                openingValidationContainer.Add(box);
            }
        }

        private void MutateOpening(int index, string undoLabel, Action<RoomOpening> mutator, bool rebuildList)
        {
            if (activeRoom == null || activeRoom.Openings == null || index < 0 || index >= activeRoom.Openings.Count)
            {
                return;
            }

            RoomOpening target = activeRoom.Openings[index];
            if (target == null) return;

            Undo.RecordObject(activeRoom, undoLabel);
            mutator(target);
            EditorUtility.SetDirty(activeRoom);

            if (serializedRoom != null)
            {
                serializedRoom.Update();
            }

            if (rebuildList)
            {
                Refresh();
            }
            else
            {
                RefreshOpeningValidationOnly();
            }

            onRoomDataMutated?.Invoke();
        }

        private void RefreshOpeningValidationOnly()
        {
            if (openingValidationContainer == null || activeRoom == null)
            {
                return;
            }

            openingValidationContainer.Clear();
            List<RoomValidationIssue> openingIssues = RRSOpeningEditorUtility.GetOpeningValidationIssues(activeRoom);
            RenderOpeningValidationSummary(openingIssues);
        }

        private void HandleAddOpening(RoomOpeningType type)
        {
            if (activeRoom == null) return;
            serializedRoom?.ApplyModifiedProperties();

            var wall = (RoomWallSide)wallSelectorField.value;
            if (RRSOpeningEditorUtility.TryAddOpening(activeRoom, type, wall, out RoomOpening added, out string error))
            {
                expandedOpeningIds.Add(added.OpeningId);
                serializedRoom?.Update();
                Refresh();
                onRoomDataMutated?.Invoke();
                ShowFeedback(true, null, $"Added {type} ({added.Width:0.##}m x {added.Height:0.##}m, Offset={added.HorizontalOffset:0.##}m) on {wall} wall. Regenerate walls/openings when ready.");
            }
            else
            {
                ShowFeedback(false, null, error);
            }
        }

        private void HandleAddPresetOpening()
        {
            if (activeRoom == null) return;
            serializedRoom?.ApplyModifiedProperties();

            var preset = (RoomOpeningPreset)presetSelectorField.value;
            var wall = (RoomWallSide)wallSelectorField.value;
            if (RRSOpeningEditorUtility.TryAddPresetOpening(activeRoom, preset, wall, out RoomOpening added, out string error))
            {
                expandedOpeningIds.Add(added.OpeningId);
                serializedRoom?.Update();
                Refresh();
                onRoomDataMutated?.Invoke();
                ShowFeedback(true, null, $"Added {preset} ({added.Width:0.##}m x {added.Height:0.##}m, Offset={added.HorizontalOffset:0.##}m) on {wall} wall. Regenerate walls/openings when ready.");
            }
            else
            {
                ShowFeedback(false, null, error);
            }
        }

        private void HandleRemoveOpening(int index)
        {
            if (activeRoom == null) return;
            serializedRoom?.ApplyModifiedProperties();

            if (RRSOpeningEditorUtility.RemoveOpeningAt(activeRoom, index))
            {
                serializedRoom?.Update();
                Refresh();
                onRoomDataMutated?.Invoke();
                ShowFeedback(true, null, "Removed opening. Regenerate walls/doors/windows to update scene geometry.");
            }
        }

        private void HandleRegenerateWalls()
        {
            serializedRoom?.ApplyModifiedProperties();
            WallGenerationResult result = RoomWallGenerator.GenerateWalls(activeRoom);
            ShowFeedback(result.Success, null, result.Message);
        }

        private void HandleGenerateDoors()
        {
            serializedRoom?.ApplyModifiedProperties();
            DoorGenerationResult result = RoomDoorGenerator.GenerateDoors(activeRoom);
            ShowFeedback(result.Success, result.Warnings, result.Message);
        }

        private void HandleGenerateWindows()
        {
            serializedRoom?.ApplyModifiedProperties();
            WindowGenerationResult result = RoomWindowGenerator.GenerateWindows(activeRoom);
            ShowFeedback(result.Success, result.Warnings, result.Message);
        }

        private void ShowFeedback(bool success, IReadOnlyList<string> warnings, string message)
        {
            if (actionFeedbackBox == null) return;

            if (string.IsNullOrEmpty(message))
            {
                actionFeedbackBox.style.display = DisplayStyle.None;
                return;
            }

            actionFeedbackBox.text = message;
            actionFeedbackBox.messageType = (!success || (warnings != null && warnings.Count > 0))
                ? HelpBoxMessageType.Warning
                : HelpBoxMessageType.Info;
            actionFeedbackBox.style.display = DisplayStyle.Flex;
        }
    }
}
