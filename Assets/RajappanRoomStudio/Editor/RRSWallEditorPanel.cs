using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Compact per-wall editing UI inside the Room section of Rajappan Room Studio.
    /// Supports North/South/East/West selection, global inheritance, explicit overrides,
    /// reset-to-inherited, and safe single-wall regeneration.
    /// </summary>
    public sealed class RRSWallEditorPanel
    {
        private readonly RRSSceneViewWallOverlay wallOverlay;
        private readonly Action onWallDataChanged;
        private readonly Button[] wallButtons = new Button[4];

        private RoomDefinition activeRoom;
        private RoomWallSide selectedWall = RoomWallSide.North;

        private Toggle sceneViewToggle;
        private Toggle enabledToggle;
        private TextField wallNameField;

        private Toggle heightOverrideToggle;
        private FloatField heightField;
        private Label heightInheritedLabel;
        private Button heightResetBtn;

        private Toggle thicknessOverrideToggle;
        private FloatField thicknessField;
        private Label thicknessInheritedLabel;
        private Button thicknessResetBtn;

        private Toggle materialOverrideToggle;
        private ObjectField materialField;
        private Label materialInheritedLabel;
        private Button materialResetBtn;

        private HelpBox feedbackBox;

        public RoomWallSide SelectedWall => selectedWall;

        public RRSWallEditorPanel(RRSSceneViewWallOverlay wallOverlay, Action onWallDataChanged)
        {
            this.wallOverlay = wallOverlay;
            this.onWallDataChanged = onWallDataChanged;
        }

        public VisualElement Build(VisualElement panel)
        {
            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 6f;

            sceneViewToggle = new Toggle("SceneView Wall Highlights")
            {
                value = wallOverlay != null && wallOverlay.ShowWalls
            };
            sceneViewToggle.RegisterValueChangedCallback(evt =>
            {
                if (wallOverlay != null)
                {
                    wallOverlay.ShowWalls = evt.newValue;
                }
            });
            topRow.Add(sceneViewToggle);
            panel.Add(topRow);

            // Wall selector bar
            var selectorRow = new VisualElement();
            selectorRow.style.flexDirection = FlexDirection.Row;
            selectorRow.style.marginBottom = 6f;

            RoomWallSide[] sides = { RoomWallSide.North, RoomWallSide.South, RoomWallSide.East, RoomWallSide.West };
            for (int i = 0; i < sides.Length; i++)
            {
                RoomWallSide side = sides[i];
                var btn = new Button(() => SelectWall(side)) { text = side.ToString() };
                btn.style.flexGrow = 1f;
                btn.style.height = 24f;
                if (i < sides.Length - 1) btn.style.marginRight = 4f;
                wallButtons[i] = btn;
                selectorRow.Add(btn);
            }

            panel.Add(selectorRow);

            var propsCard = RRSUIStyles.CreateSubCard();

            enabledToggle = new Toggle("Wall Enabled");
            enabledToggle.RegisterValueChangedCallback(evt =>
            {
                if (activeRoom == null) return;
                Undo.RecordObject(activeRoom, $"Toggle {selectedWall} Wall Enabled");
                activeRoom.GetWallConfig(selectedWall).Enabled = evt.newValue;
                NotifyRoomEdited();
            });
            propsCard.Add(enabledToggle);

            wallNameField = new TextField("Wall Label (Optional)");
            wallNameField.RegisterValueChangedCallback(evt =>
            {
                if (activeRoom == null) return;
                Undo.RecordObject(activeRoom, $"Edit {selectedWall} Wall Label");
                activeRoom.GetWallConfig(selectedWall).WallName = evt.newValue;
                NotifyRoomEdited();
            });
            propsCard.Add(wallNameField);

            propsCard.Add(RRSUIStyles.CreateSeparator());

            // Height Override Row
            propsCard.Add(BuildFloatOverrideRow(
                "Override Height",
                "Height (m)",
                out heightOverrideToggle,
                out heightField,
                out heightInheritedLabel,
                out heightResetBtn,
                overrideOn =>
                {
                    if (activeRoom == null) return;
                    Undo.RecordObject(activeRoom, $"Toggle {selectedWall} Height Override");
                    RoomWallConfig cfg = activeRoom.GetWallConfig(selectedWall);
                    cfg.OverrideHeight = overrideOn;
                    if (overrideOn && cfg.HeightOverride <= 0f) cfg.HeightOverride = activeRoom.WallHeight;
                    NotifyRoomEdited();
                },
                val =>
                {
                    if (activeRoom == null) return;
                    Undo.RecordObject(activeRoom, $"Edit {selectedWall} Wall Height");
                    RoomWallConfig cfg = activeRoom.GetWallConfig(selectedWall);
                    cfg.OverrideHeight = true;
                    cfg.HeightOverride = val;
                    NotifyRoomEdited();
                },
                () =>
                {
                    if (activeRoom == null) return;
                    Undo.RecordObject(activeRoom, $"Reset {selectedWall} Wall Height");
                    RoomWallConfig cfg = activeRoom.GetWallConfig(selectedWall);
                    cfg.OverrideHeight = false;
                    cfg.HeightOverride = activeRoom.WallHeight;
                    NotifyRoomEdited();
                }));

            // Thickness Override Row
            propsCard.Add(BuildFloatOverrideRow(
                "Override Thickness",
                "Thickness (m)",
                out thicknessOverrideToggle,
                out thicknessField,
                out thicknessInheritedLabel,
                out thicknessResetBtn,
                overrideOn =>
                {
                    if (activeRoom == null) return;
                    Undo.RecordObject(activeRoom, $"Toggle {selectedWall} Thickness Override");
                    RoomWallConfig cfg = activeRoom.GetWallConfig(selectedWall);
                    cfg.OverrideThickness = overrideOn;
                    if (overrideOn && cfg.ThicknessOverride <= 0f) cfg.ThicknessOverride = activeRoom.WallThickness;
                    NotifyRoomEdited();
                },
                val =>
                {
                    if (activeRoom == null) return;
                    Undo.RecordObject(activeRoom, $"Edit {selectedWall} Wall Thickness");
                    RoomWallConfig cfg = activeRoom.GetWallConfig(selectedWall);
                    cfg.OverrideThickness = true;
                    cfg.ThicknessOverride = val;
                    NotifyRoomEdited();
                },
                () =>
                {
                    if (activeRoom == null) return;
                    Undo.RecordObject(activeRoom, $"Reset {selectedWall} Wall Thickness");
                    RoomWallConfig cfg = activeRoom.GetWallConfig(selectedWall);
                    cfg.OverrideThickness = false;
                    cfg.ThicknessOverride = activeRoom.WallThickness;
                    NotifyRoomEdited();
                }));

            // Material Override Row
            var matHeaderRow = new VisualElement();
            matHeaderRow.style.flexDirection = FlexDirection.Row;
            matHeaderRow.style.justifyContent = Justify.SpaceBetween;
            matHeaderRow.style.alignItems = Align.Center;
            matHeaderRow.style.marginTop = 4f;

            materialOverrideToggle = new Toggle("Override Material");
            materialOverrideToggle.RegisterValueChangedCallback(evt =>
            {
                if (activeRoom == null) return;
                Undo.RecordObject(activeRoom, $"Toggle {selectedWall} Material Override");
                RoomWallConfig cfg = activeRoom.GetWallConfig(selectedWall);
                cfg.OverrideMaterial = evt.newValue;
                NotifyRoomEdited();
            });
            matHeaderRow.Add(materialOverrideToggle);

            materialInheritedLabel = new Label("Inherited");
            materialInheritedLabel.style.fontSize = 10f;
            materialInheritedLabel.style.color = RRSUIStyles.MutedText;
            matHeaderRow.Add(materialInheritedLabel);

            materialResetBtn = RRSUIStyles.CreateSecondaryButton("Reset", () =>
            {
                if (activeRoom == null) return;
                Undo.RecordObject(activeRoom, $"Reset {selectedWall} Material");
                RoomWallConfig cfg = activeRoom.GetWallConfig(selectedWall);
                cfg.OverrideMaterial = false;
                cfg.MaterialOverride = null;
                NotifyRoomEdited();
            });
            materialResetBtn.style.height = 18f;
            materialResetBtn.style.width = 48f;
            matHeaderRow.Add(materialResetBtn);
            propsCard.Add(matHeaderRow);

            materialField = new ObjectField("Wall Material")
            {
                objectType = typeof(Material),
                allowSceneObjects = false
            };
            materialField.RegisterValueChangedCallback(evt =>
            {
                if (activeRoom == null) return;
                Undo.RecordObject(activeRoom, $"Edit {selectedWall} Wall Material");
                RoomWallConfig cfg = activeRoom.GetWallConfig(selectedWall);
                cfg.OverrideMaterial = true;
                cfg.MaterialOverride = evt.newValue as Material;
                NotifyRoomEdited();
            });
            propsCard.Add(materialField);

            panel.Add(propsCard);

            var actionRow = new VisualElement();
            actionRow.style.flexDirection = FlexDirection.Row;
            actionRow.style.marginTop = 4f;

            var resetAllBtn = RRSUIStyles.CreateSecondaryButton("Reset Wall to Defaults", () =>
            {
                if (activeRoom == null) return;
                Undo.RecordObject(activeRoom, $"Reset {selectedWall} Wall Config");
                activeRoom.GetWallConfig(selectedWall).ResetToDefaults(activeRoom);
                NotifyRoomEdited();
                ShowFeedback($"Reset {selectedWall} wall configuration to inherited defaults.", HelpBoxMessageType.Info);
            });
            resetAllBtn.style.flexGrow = 1f;
            resetAllBtn.style.marginRight = 4f;
            actionRow.Add(resetAllBtn);

            var regenWallBtn = RRSUIStyles.CreatePrimaryButton("Regenerate Wall", () =>
            {
                if (activeRoom == null) return;
                RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
                if (root == null)
                {
                    ShowFeedback("Create or generate the room in the scene first.", HelpBoxMessageType.Warning);
                    return;
                }

                WallGenerationResult res = RoomWallGenerator.RegenerateSingleWall(root, selectedWall);
                ShowFeedback(res.Message, res.Success ? HelpBoxMessageType.Info : HelpBoxMessageType.Error);
            });
            regenWallBtn.style.flexGrow = 1f;
            actionRow.Add(regenWallBtn);

            panel.Add(actionRow);

            feedbackBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            feedbackBox.style.marginTop = 6f;
            feedbackBox.style.display = DisplayStyle.None;
            panel.Add(feedbackBox);

            Refresh();
            return panel;
        }

        public void SetRoom(RoomDefinition room)
        {
            activeRoom = room;
            if (feedbackBox != null) feedbackBox.style.display = DisplayStyle.None;
            Refresh();
        }

        public void SelectWall(RoomWallSide wall)
        {
            selectedWall = wall;
            wallOverlay?.SetSelectedWall(wall);
            Refresh();
        }

        public void Refresh()
        {
            if (enabledToggle == null)
            {
                return;
            }

            RoomWallSide[] sides = { RoomWallSide.North, RoomWallSide.South, RoomWallSide.East, RoomWallSide.West };
            for (int i = 0; i < sides.Length; i++)
            {
                Button btn = wallButtons[i];
                if (btn == null) continue;

                RoomWallSide side = sides[i];
                bool isSelected = side == selectedWall;
                bool hasOverride = activeRoom != null && activeRoom.TryGetWallConfig(side, out RoomWallConfig c) && c.HasAnyOverride;
                bool isEnabled = activeRoom == null || activeRoom.GetResolvedWallEnabled(side);

                string suffix = !isEnabled ? " [Off]" : (hasOverride ? " *" : string.Empty);
                btn.text = $"{side}{suffix}";
                btn.style.backgroundColor = isSelected ? RRSUIStyles.PrimaryButtonBg : new Color(0.24f, 0.25f, 0.27f, 1f);
                btn.style.color = isSelected ? Color.white : RRSUIStyles.PrimaryText;
                btn.style.unityFontStyleAndWeight = isSelected ? FontStyle.Bold : FontStyle.Normal;
            }

            if (activeRoom == null)
            {
                enabledToggle.SetEnabled(false);
                wallNameField.SetEnabled(false);
                heightOverrideToggle.SetEnabled(false);
                heightField.SetEnabled(false);
                thicknessOverrideToggle.SetEnabled(false);
                thicknessField.SetEnabled(false);
                materialOverrideToggle.SetEnabled(false);
                materialField.SetEnabled(false);
                return;
            }

            enabledToggle.SetEnabled(true);
            wallNameField.SetEnabled(true);
            heightOverrideToggle.SetEnabled(true);
            thicknessOverrideToggle.SetEnabled(true);
            materialOverrideToggle.SetEnabled(true);

            activeRoom.TryGetWallConfig(selectedWall, out RoomWallConfig cfg);
            bool wallEnabled = cfg == null || cfg.Enabled;
            string wallLabel = cfg != null ? cfg.WallName : string.Empty;

            enabledToggle.SetValueWithoutNotify(wallEnabled);
            wallNameField.SetValueWithoutNotify(wallLabel);

            bool hOver = cfg != null && cfg.OverrideHeight;
            heightOverrideToggle.SetValueWithoutNotify(hOver);
            heightField.SetEnabled(hOver);
            heightField.SetValueWithoutNotify(activeRoom.GetResolvedWallHeight(selectedWall));
            heightInheritedLabel.text = hOver ? "Overridden" : $"Inherited ({activeRoom.WallHeight:0.##}m)";
            heightInheritedLabel.style.color = hOver ? RRSUIStyles.WarningAmber : RRSUIStyles.MutedText;
            heightResetBtn.SetEnabled(hOver);

            bool tOver = cfg != null && cfg.OverrideThickness;
            thicknessOverrideToggle.SetValueWithoutNotify(tOver);
            thicknessField.SetEnabled(tOver);
            thicknessField.SetValueWithoutNotify(activeRoom.GetResolvedWallThickness(selectedWall));
            thicknessInheritedLabel.text = tOver ? "Overridden" : $"Inherited ({activeRoom.WallThickness:0.##}m)";
            thicknessInheritedLabel.style.color = tOver ? RRSUIStyles.WarningAmber : RRSUIStyles.MutedText;
            thicknessResetBtn.SetEnabled(tOver);

            bool mOver = cfg != null && cfg.OverrideMaterial;
            materialOverrideToggle.SetValueWithoutNotify(mOver);
            materialField.SetEnabled(mOver);
            materialField.SetValueWithoutNotify(activeRoom.GetResolvedWallMaterial(selectedWall));
            materialInheritedLabel.text = mOver ? "Overridden" : "Inherited";
            materialInheritedLabel.style.color = mOver ? RRSUIStyles.WarningAmber : RRSUIStyles.MutedText;
            materialResetBtn.SetEnabled(mOver);
        }

        private void NotifyRoomEdited()
        {
            if (activeRoom != null)
            {
                EditorUtility.SetDirty(activeRoom);
            }

            Refresh();
            onWallDataChanged?.Invoke();
            SceneView.RepaintAll();
        }

        private void ShowFeedback(string message, HelpBoxMessageType type)
        {
            if (feedbackBox == null) return;
            feedbackBox.text = message;
            feedbackBox.messageType = type;
            feedbackBox.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static VisualElement BuildFloatOverrideRow(
            string toggleLabel,
            string fieldLabel,
            out Toggle overrideToggle,
            out FloatField valueField,
            out Label statusLabel,
            out Button resetButton,
            Action<bool> onToggleChanged,
            Action<float> onValueChanged,
            Action onReset)
        {
            var container = new VisualElement();
            container.style.marginBottom = 4f;

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.Center;

            overrideToggle = new Toggle(toggleLabel);
            overrideToggle.RegisterValueChangedCallback(evt => onToggleChanged?.Invoke(evt.newValue));
            header.Add(overrideToggle);

            statusLabel = new Label("Inherited");
            statusLabel.style.fontSize = 10f;
            statusLabel.style.color = RRSUIStyles.MutedText;
            header.Add(statusLabel);

            resetButton = RRSUIStyles.CreateSecondaryButton("Reset", onReset);
            resetButton.style.height = 18f;
            resetButton.style.width = 48f;
            header.Add(resetButton);

            container.Add(header);

            valueField = new FloatField(fieldLabel);
            valueField.RegisterValueChangedCallback(evt => onValueChanged?.Invoke(evt.newValue));
            container.Add(valueField);

            return container;
        }
    }
}
