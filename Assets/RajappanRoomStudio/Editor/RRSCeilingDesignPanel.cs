using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// UI Toolkit panel for Phase 6F Ceiling Design & Interior Ceiling Systems.
    /// Exposes only controls relevant to the selected ceiling style.
    /// </summary>
    public sealed class RRSCeilingDesignPanel
    {
        private readonly RRSSceneViewCeilingOverlay overlay;
        private readonly Action onCeilingMutated;

        private RoomDefinition activeRoom;
        private VisualElement contentContainer;
        private HelpBox feedbackBox;

        public RRSCeilingDesignPanel(RRSSceneViewCeilingOverlay overlay, Action onCeilingMutated)
        {
            this.overlay = overlay;
            this.onCeilingMutated = onCeilingMutated;
        }

        public VisualElement Build(VisualElement panel)
        {
            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.marginBottom = 6f;

            var genBtn = RRSUIStyles.CreatePrimaryButton("Generate / Regen Ceiling", () =>
            {
                if (activeRoom == null) return;
                RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
                if (root == null)
                {
                    ShowFeedback("Create or generate the room in the scene first.", HelpBoxMessageType.Warning);
                    return;
                }

                CeilingGenerationResult res = RoomCeilingGenerator.GenerateCeiling(root);
                ShowFeedback(res.Message, res.Success ? HelpBoxMessageType.Info : HelpBoxMessageType.Error);
            });
            genBtn.style.flexGrow = 1f;
            genBtn.style.marginRight = 4f;
            topRow.Add(genBtn);

            var resetBtn = RRSUIStyles.CreateSecondaryButton("Reset All", () =>
            {
                if (activeRoom == null) return;
                Undo.RecordObject(activeRoom, "Reset Ceiling Design");
                activeRoom.CeilingDesign.Reset(activeRoom);
                NotifyMutated(rebuildUI: true);
                ShowFeedback("Reset ceiling design to Flat defaults.", HelpBoxMessageType.Info);
            });
            resetBtn.style.width = 76f;
            resetBtn.style.height = 24f;
            topRow.Add(resetBtn);

            panel.Add(topRow);

            var previewToggle = new Toggle("SceneView Ceiling Preview")
            {
                value = overlay != null && overlay.ShowCeilingPreview
            };
            previewToggle.style.marginBottom = 6f;
            previewToggle.RegisterValueChangedCallback(evt =>
            {
                if (overlay != null) overlay.ShowCeilingPreview = evt.newValue;
            });
            panel.Add(previewToggle);

            feedbackBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            feedbackBox.style.marginBottom = 6f;
            feedbackBox.style.display = DisplayStyle.None;
            panel.Add(feedbackBox);

            contentContainer = new VisualElement();
            panel.Add(contentContainer);

            RebuildUI();
            return panel;
        }

        public void SetRoom(RoomDefinition room)
        {
            activeRoom = room;
            if (feedbackBox != null) feedbackBox.style.display = DisplayStyle.None;
            RebuildUI();
        }

        public void RebuildUI()
        {
            if (contentContainer == null) return;
            contentContainer.Clear();
            if (activeRoom == null) return;

            RoomCeilingDesignConfig c = activeRoom.CeilingDesign;

            var baseCard = RRSUIStyles.CreateSubCard("Ceiling Base Settings");

            var enabledToggle = new Toggle("Generate Ceiling") { value = activeRoom.GenerateCeiling };
            enabledToggle.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Toggle Generate Ceiling");
                activeRoom.GenerateCeiling = evt.newValue;
                NotifyMutated(rebuildUI: true);
            });
            baseCard.Add(enabledToggle);

            if (!activeRoom.GenerateCeiling)
            {
                contentContainer.Add(baseCard);
                return;
            }

            var styleField = new EnumField("Ceiling Style", c.Style);
            styleField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Change Ceiling Style");
                c.Style = (RoomCeilingStyle)evt.newValue;
                NotifyMutated(rebuildUI: true);
            });
            baseCard.Add(styleField);

            var overrideHToggle = new Toggle("Override Height") { value = c.OverrideHeight };
            overrideHToggle.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Toggle Ceiling Height Override");
                c.OverrideHeight = evt.newValue;
                if (evt.newValue && c.CeilingHeight <= 0f) c.CeilingHeight = activeRoom.WallHeight;
                NotifyMutated(rebuildUI: true);
            });
            baseCard.Add(overrideHToggle);

            var heightField = new FloatField("Ceiling Height (m)") { value = c.ResolveCeilingHeight(activeRoom) };
            heightField.SetEnabled(c.OverrideHeight);
            heightField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Ceiling Height");
                c.CeilingHeight = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            baseCard.Add(heightField);

            var thickField = new FloatField("Ceiling Thickness (m)") { value = c.CeilingThickness };
            thickField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Ceiling Thickness");
                c.CeilingThickness = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            baseCard.Add(thickField);

            baseCard.Add(CreateMaterialField("Base Ceiling Material", activeRoom.CeilingMaterial, m =>
            {
                Undo.RecordObject(activeRoom, "Edit Ceiling Material");
                activeRoom.CeilingMaterial = m;
                NotifyMutated(rebuildUI: false);
            }));

            contentContainer.Add(baseCard);

            if (c.Style != RoomCeilingStyle.Flat)
            {
                contentContainer.Add(BuildStyleCard(c));
            }
        }

        private VisualElement BuildStyleCard(RoomCeilingDesignConfig c)
        {
            var card = RRSUIStyles.CreateSubCard($"{c.Style} Ceiling Settings");

            if (c.Style == RoomCeilingStyle.Beam || c.Style == RoomCeilingStyle.Panel || c.Style == RoomCeilingStyle.Decorative)
            {
                var rotField = new FloatField("Pattern Rotation (°)") { value = c.PatternRotationDegrees };
                rotField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Ceiling Rotation");
                    c.PatternRotationDegrees = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                card.Add(rotField);
            }

            switch (c.Style)
            {
                case RoomCeilingStyle.Beam:
                {
                    var dirField = new EnumField("Beam Direction", c.BeamDirection);
                    dirField.RegisterValueChangedCallback(evt =>
                    {
                        Undo.RecordObject(activeRoom, "Edit Beam Direction");
                        c.BeamDirection = (RoomCeilingBeamDirection)evt.newValue;
                        NotifyMutated(rebuildUI: false);
                    });
                    card.Add(dirField);

                    card.Add(CreateFloatField("Beam Width (m)", c.BeamWidth, v => c.BeamWidth = v, "Edit Beam Width"));
                    card.Add(CreateFloatField("Beam Depth (m)", c.BeamDepth, v => c.BeamDepth = v, "Edit Beam Depth"));
                    card.Add(CreateFloatField("Beam Spacing (m)", c.BeamSpacing, v => c.BeamSpacing = v, "Edit Beam Spacing"));
                    card.Add(CreateMaterialField("Beam Material", c.BeamMaterial, m =>
                    {
                        Undo.RecordObject(activeRoom, "Edit Beam Material");
                        c.BeamMaterial = m;
                        NotifyMutated(rebuildUI: false);
                    }));
                    card.Add(CreatePrefabField("Beam Prefab Override", c.BeamPrefabOverride, p =>
                    {
                        Undo.RecordObject(activeRoom, "Edit Beam Prefab");
                        c.BeamPrefabOverride = p;
                        NotifyMutated(rebuildUI: false);
                    }));
                    break;
                }

                case RoomCeilingStyle.Panel:
                {
                    card.Add(CreateFloatField("Panel Width (m)", c.PanelWidth, v => c.PanelWidth = v, "Edit Panel Width"));
                    card.Add(CreateFloatField("Panel Length (m)", c.PanelLength, v => c.PanelLength = v, "Edit Panel Length"));
                    card.Add(CreateFloatField("Panel Spacing (m)", c.PanelSpacing, v => c.PanelSpacing = v, "Edit Panel Spacing"));
                    card.Add(CreateFloatField("Panel Depth (m)", c.PanelDepth, v => c.PanelDepth = v, "Edit Panel Depth"));
                    card.Add(CreateMaterialField("Panel Material", c.PanelMaterial, m =>
                    {
                        Undo.RecordObject(activeRoom, "Edit Panel Material");
                        c.PanelMaterial = m;
                        NotifyMutated(rebuildUI: false);
                    }));
                    break;
                }

                case RoomCeilingStyle.Inset:
                {
                    card.Add(CreateFloatField("Inset Width (m)", c.InsetWidth, v => c.InsetWidth = v, "Edit Inset Width"));
                    card.Add(CreateFloatField("Inset Length (m)", c.InsetLength, v => c.InsetLength = v, "Edit Inset Length"));
                    card.Add(CreateFloatField("Inset Depth (m)", c.InsetDepth, v => c.InsetDepth = v, "Edit Inset Depth"));
                    card.Add(CreateMaterialField("Inset Material", c.InsetMaterial, m =>
                    {
                        Undo.RecordObject(activeRoom, "Edit Inset Material");
                        c.InsetMaterial = m;
                        NotifyMutated(rebuildUI: false);
                    }));
                    break;
                }

                case RoomCeilingStyle.Decorative:
                {
                    card.Add(CreateFloatField("Band Width (m)", c.DecorativeBandWidth, v => c.DecorativeBandWidth = v, "Edit Band Width"));
                    card.Add(CreateFloatField("Drop Depth (m)", c.DecorativeDrop, v => c.DecorativeDrop = v, "Edit Drop Depth"));
                    card.Add(CreateMaterialField("Decorative Material", c.DecorativeMaterial, m =>
                    {
                        Undo.RecordObject(activeRoom, "Edit Decorative Material");
                        c.DecorativeMaterial = m;
                        NotifyMutated(rebuildUI: false);
                    }));
                    card.Add(CreatePrefabField("Prefab Override", c.DecorativePrefabOverride, p =>
                    {
                        Undo.RecordObject(activeRoom, "Edit Decorative Prefab");
                        c.DecorativePrefabOverride = p;
                        NotifyMutated(rebuildUI: false);
                    }));
                    break;
                }
            }

            return card;
        }

        private FloatField CreateFloatField(string label, float value, Action<float> setter, string undoName)
        {
            var field = new FloatField(label) { value = value };
            field.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, undoName);
                setter(evt.newValue);
                NotifyMutated(rebuildUI: false);
            });
            return field;
        }

        private void NotifyMutated(bool rebuildUI)
        {
            if (activeRoom != null)
            {
                EditorUtility.SetDirty(activeRoom);
            }

            if (rebuildUI)
            {
                RebuildUI();
            }

            onCeilingMutated?.Invoke();
            SceneView.RepaintAll();
        }

        private void ShowFeedback(string message, HelpBoxMessageType type)
        {
            if (feedbackBox == null) return;
            feedbackBox.text = message;
            feedbackBox.messageType = type;
            feedbackBox.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static ObjectField CreateMaterialField(string label, Material value, Action<Material> onChanged)
        {
            var field = new ObjectField(label) { objectType = typeof(Material), allowSceneObjects = false, value = value };
            field.RegisterValueChangedCallback(evt => onChanged?.Invoke(evt.newValue as Material));
            return field;
        }

        private static ObjectField CreatePrefabField(string label, GameObject value, Action<GameObject> onChanged)
        {
            var field = new ObjectField(label) { objectType = typeof(GameObject), allowSceneObjects = false, value = value };
            field.RegisterValueChangedCallback(evt => onChanged?.Invoke(evt.newValue as GameObject));
            return field;
        }
    }
}
