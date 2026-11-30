using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// UI Toolkit panel for Phase 6D Architectural Details & Interior Construction Elements.
    /// </summary>
    public sealed class RRSArchitecturalDetailsPanel
    {
        private readonly RRSSceneViewDetailsOverlay overlay;
        private readonly Action onDetailsMutated;

        private RoomDefinition activeRoom;
        private VisualElement contentContainer;
        private HelpBox feedbackBox;

        public RRSArchitecturalDetailsPanel(RRSSceneViewDetailsOverlay overlay, Action onDetailsMutated)
        {
            this.overlay = overlay;
            this.onDetailsMutated = onDetailsMutated;
        }

        public VisualElement Build(VisualElement panel)
        {
            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.marginBottom = 6f;

            var genBtn = RRSUIStyles.CreatePrimaryButton("Generate / Regen Details", () =>
            {
                if (activeRoom == null) return;
                RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
                if (root == null)
                {
                    ShowFeedback("Create or generate the room in the scene first.", HelpBoxMessageType.Warning);
                    return;
                }

                ArchitecturalDetailsResult res = RRSArchitecturalDetailsGenerator.GenerateDetails(root);
                ShowFeedback(res.Message, res.Success ? HelpBoxMessageType.Info : HelpBoxMessageType.Error);
            });
            genBtn.style.flexGrow = 1f;
            genBtn.style.marginRight = 4f;
            topRow.Add(genBtn);

            var clearBtn = RRSUIStyles.CreateSecondaryButton("Clear", () =>
            {
                if (activeRoom == null) return;
                RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
                if (root == null) return;
                ArchitecturalDetailsResult res = RRSArchitecturalDetailsGenerator.ClearDetails(root);
                ShowFeedback(res.Message, HelpBoxMessageType.Info);
            });
            clearBtn.style.width = 64f;
            clearBtn.style.height = 24f;
            clearBtn.style.marginRight = 4f;
            topRow.Add(clearBtn);

            var resetBtn = RRSUIStyles.CreateSecondaryButton("Reset All", () =>
            {
                if (activeRoom == null) return;
                Undo.RecordObject(activeRoom, "Reset Architectural Details");
                activeRoom.ArchitecturalDetails.ResetAll();
                NotifyMutated(rebuildUI: true);
                ShowFeedback("Reset all architectural detail settings.", HelpBoxMessageType.Info);
            });
            resetBtn.style.width = 76f;
            resetBtn.style.height = 24f;
            topRow.Add(resetBtn);

            panel.Add(topRow);

            var handlesToggle = new Toggle("SceneView Pillar & Beam Handles")
            {
                value = overlay != null && overlay.ShowDetailsHandles
            };
            handlesToggle.style.marginBottom = 6f;
            handlesToggle.RegisterValueChangedCallback(evt =>
            {
                if (overlay != null) overlay.ShowDetailsHandles = evt.newValue;
            });
            panel.Add(handlesToggle);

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

            RoomArchitecturalDetailsConfig details = activeRoom.ArchitecturalDetails;

            contentContainer.Add(BuildSkirtingCard(details.Skirting));
            contentContainer.Add(BuildCorniceCard(details.Cornice));
            contentContainer.Add(BuildWallTrimCard(details.WallTrim));
            contentContainer.Add(BuildPillarsCard(details));
            contentContainer.Add(BuildBeamsCard(details));
        }

        private VisualElement BuildSkirtingCard(RoomSkirtingConfig cfg)
        {
            var card = RRSUIStyles.CreateSubCard("Skirting Boards");

            var enabled = new Toggle("Enable Skirting") { value = cfg.Enabled };
            enabled.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Toggle Skirting");
                cfg.Enabled = evt.newValue;
                NotifyMutated(rebuildUI: true);
            });
            card.Add(enabled);

            if (!cfg.Enabled) return card;

            var walls = new EnumFlagsField("Walls", cfg.Walls);
            walls.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Skirting Walls");
                cfg.Walls = (RoomWallMask)evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(walls);

            var height = new FloatField("Height (m)") { value = cfg.Height };
            height.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Skirting Height");
                cfg.Height = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(height);

            var thick = new FloatField("Thickness (m)") { value = cfg.Thickness };
            thick.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Skirting Thickness");
                cfg.Thickness = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(thick);

            var offset = new FloatField("Wall Offset (m)") { value = cfg.WallOffset };
            offset.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Skirting Offset");
                cfg.WallOffset = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(offset);

            card.Add(CreateMaterialField("Material", cfg.Material, m =>
            {
                Undo.RecordObject(activeRoom, "Edit Skirting Material");
                cfg.Material = m;
                NotifyMutated(rebuildUI: false);
            }));

            card.Add(CreatePrefabField("Prefab Override", cfg.PrefabOverride, p =>
            {
                Undo.RecordObject(activeRoom, "Edit Skirting Prefab");
                cfg.PrefabOverride = p;
                NotifyMutated(rebuildUI: false);
            }));

            return card;
        }

        private VisualElement BuildCorniceCard(RoomCorniceConfig cfg)
        {
            var card = RRSUIStyles.CreateSubCard("Cornices");

            var enabled = new Toggle("Enable Cornices") { value = cfg.Enabled };
            enabled.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Toggle Cornices");
                cfg.Enabled = evt.newValue;
                NotifyMutated(rebuildUI: true);
            });
            card.Add(enabled);

            if (!cfg.Enabled) return card;

            var walls = new EnumFlagsField("Walls", cfg.Walls);
            walls.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Cornice Walls");
                cfg.Walls = (RoomWallMask)evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(walls);

            var profile = new EnumField("Profile", cfg.Profile);
            profile.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Cornice Profile");
                cfg.Profile = (RoomTrimProfileType)evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(profile);

            var height = new FloatField("Height (m)") { value = cfg.Height };
            height.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Cornice Height");
                cfg.Height = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(height);

            var depth = new FloatField("Depth (m)") { value = cfg.Depth };
            depth.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Cornice Depth");
                cfg.Depth = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(depth);

            card.Add(CreateMaterialField("Material", cfg.Material, m =>
            {
                Undo.RecordObject(activeRoom, "Edit Cornice Material");
                cfg.Material = m;
                NotifyMutated(rebuildUI: false);
            }));

            card.Add(CreatePrefabField("Prefab Override", cfg.PrefabOverride, p =>
            {
                Undo.RecordObject(activeRoom, "Edit Cornice Prefab");
                cfg.PrefabOverride = p;
                NotifyMutated(rebuildUI: false);
            }));

            return card;
        }

        private VisualElement BuildWallTrimCard(RoomWallTrimConfig cfg)
        {
            var card = RRSUIStyles.CreateSubCard("Wall Decorative Trim");

            var enabled = new Toggle("Enable Wall Trim") { value = cfg.Enabled };
            enabled.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Toggle Wall Trim");
                cfg.Enabled = evt.newValue;
                NotifyMutated(rebuildUI: true);
            });
            card.Add(enabled);

            if (!cfg.Enabled) return card;

            var walls = new EnumFlagsField("Walls", cfg.Walls);
            walls.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Wall Trim Walls");
                cfg.Walls = (RoomWallMask)evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(walls);

            var heightFromFloor = new FloatField("Height From Floor (m)") { value = cfg.HeightFromFloor };
            heightFromFloor.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Wall Trim Height");
                cfg.HeightFromFloor = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(heightFromFloor);

            var bandHeight = new FloatField("Band Height (m)") { value = cfg.BandHeight };
            bandHeight.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Wall Trim Band Height");
                cfg.BandHeight = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(bandHeight);

            var thick = new FloatField("Thickness (m)") { value = cfg.Thickness };
            thick.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Wall Trim Thickness");
                cfg.Thickness = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(thick);

            card.Add(CreateMaterialField("Material", cfg.Material, m =>
            {
                Undo.RecordObject(activeRoom, "Edit Wall Trim Material");
                cfg.Material = m;
                NotifyMutated(rebuildUI: false);
            }));

            card.Add(CreatePrefabField("Prefab Override", cfg.PrefabOverride, p =>
            {
                Undo.RecordObject(activeRoom, "Edit Wall Trim Prefab");
                cfg.PrefabOverride = p;
                NotifyMutated(rebuildUI: false);
            }));

            return card;
        }

        private VisualElement BuildPillarsCard(RoomArchitecturalDetailsConfig details)
        {
            var card = RRSUIStyles.CreateSubCard($"Pillars & Columns ({details.Pillars.Count})");

            var addBtn = RRSUIStyles.CreateSecondaryButton("+ Add Pillar", () =>
            {
                Undo.RecordObject(activeRoom, "Add Pillar");
                var p = new RoomPillarConfig
                {
                    PillarName = $"Pillar_{details.Pillars.Count + 1}",
                    Height = activeRoom.WallHeight
                };
                details.Pillars.Add(p);
                overlay?.SelectElement(p.PillarId);
                NotifyMutated(rebuildUI: true);
            });
            addBtn.style.marginBottom = 4f;
            card.Add(addBtn);

            for (int i = 0; i < details.Pillars.Count; i++)
            {
                int idx = i;
                RoomPillarConfig p = details.Pillars[idx];
                var foldout = new Foldout { text = $"{p.PillarName} ({p.Shape})", value = false };

                var nameField = new TextField("Name") { value = p.PillarName };
                nameField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Pillar Name");
                    p.PillarName = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(nameField);

                var shapeField = new EnumField("Shape", p.Shape);
                shapeField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Pillar Shape");
                    p.Shape = (RoomPillarShape)evt.newValue;
                    NotifyMutated(rebuildUI: true);
                });
                foldout.Add(shapeField);

                var posField = new Vector3Field("Local Pos") { value = p.LocalPosition };
                posField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Pillar Position");
                    p.LocalPosition = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(posField);

                var wField = new FloatField("Width (m)") { value = p.Width };
                wField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Pillar Width");
                    p.Width = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(wField);

                if (p.Shape != RoomPillarShape.Square)
                {
                    var dField = new FloatField("Depth (m)") { value = p.Depth };
                    dField.RegisterValueChangedCallback(evt =>
                    {
                        Undo.RecordObject(activeRoom, "Edit Pillar Depth");
                        p.Depth = evt.newValue;
                        NotifyMutated(rebuildUI: false);
                    });
                    foldout.Add(dField);
                }

                var hField = new FloatField("Height (m)") { value = p.Height };
                hField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Pillar Height");
                    p.Height = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(hField);

                var yawField = new FloatField("Yaw (°)") { value = p.YawDegrees };
                yawField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Pillar Yaw");
                    p.YawDegrees = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(yawField);

                foldout.Add(CreateMaterialField("Material", p.Material, m =>
                {
                    Undo.RecordObject(activeRoom, "Edit Pillar Material");
                    p.Material = m;
                    NotifyMutated(rebuildUI: false);
                }));

                foldout.Add(CreatePrefabField("Prefab Override", p.PrefabOverride, pf =>
                {
                    Undo.RecordObject(activeRoom, "Edit Pillar Prefab");
                    p.PrefabOverride = pf;
                    NotifyMutated(rebuildUI: false);
                }));

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.marginTop = 3f;

                var selBtn = RRSUIStyles.CreateSecondaryButton("Select in Scene", () => overlay?.SelectElement(p.PillarId));
                selBtn.style.flexGrow = 1f;
                selBtn.style.marginRight = 4f;
                row.Add(selBtn);

                var delBtn = RRSUIStyles.CreateSecondaryButton("Delete", () =>
                {
                    Undo.RecordObject(activeRoom, "Delete Pillar");
                    details.Pillars.RemoveAt(idx);
                    NotifyMutated(rebuildUI: true);
                });
                delBtn.style.width = 64f;
                row.Add(delBtn);
                foldout.Add(row);

                card.Add(foldout);
            }

            return card;
        }

        private VisualElement BuildBeamsCard(RoomArchitecturalDetailsConfig details)
        {
            var card = RRSUIStyles.CreateSubCard($"Decorative Beams ({details.Beams.Count})");

            var addBtn = RRSUIStyles.CreateSecondaryButton("+ Add Beam", () =>
            {
                Undo.RecordObject(activeRoom, "Add Beam");
                var b = new RoomBeamConfig
                {
                    BeamName = $"Beam_{details.Beams.Count + 1}",
                    LocalPosition = new Vector3(0f, Mathf.Max(0.5f, activeRoom.WallHeight - 0.3f), 0f),
                    Length = activeRoom.Length
                };
                details.Beams.Add(b);
                overlay?.SelectElement(b.BeamId);
                NotifyMutated(rebuildUI: true);
            });
            addBtn.style.marginBottom = 4f;
            card.Add(addBtn);

            for (int i = 0; i < details.Beams.Count; i++)
            {
                int idx = i;
                RoomBeamConfig b = details.Beams[idx];
                var foldout = new Foldout { text = $"{b.BeamName} ({b.Length:0.#}m)", value = false };

                var nameField = new TextField("Name") { value = b.BeamName };
                nameField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Beam Name");
                    b.BeamName = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(nameField);

                var posField = new Vector3Field("Local Pos") { value = b.LocalPosition };
                posField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Beam Position");
                    b.LocalPosition = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(posField);

                var lenField = new FloatField("Length (m)") { value = b.Length };
                lenField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Beam Length");
                    b.Length = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(lenField);

                var wField = new FloatField("Width (m)") { value = b.Width };
                wField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Beam Width");
                    b.Width = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(wField);

                var hField = new FloatField("Height (m)") { value = b.Height };
                hField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Beam Height");
                    b.Height = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(hField);

                var yawField = new FloatField("Yaw (°)") { value = b.YawDegrees };
                yawField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Beam Yaw");
                    b.YawDegrees = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(yawField);

                foldout.Add(CreateMaterialField("Material", b.Material, m =>
                {
                    Undo.RecordObject(activeRoom, "Edit Beam Material");
                    b.Material = m;
                    NotifyMutated(rebuildUI: false);
                }));

                foldout.Add(CreatePrefabField("Prefab Override", b.PrefabOverride, pf =>
                {
                    Undo.RecordObject(activeRoom, "Edit Beam Prefab");
                    b.PrefabOverride = pf;
                    NotifyMutated(rebuildUI: false);
                }));

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.marginTop = 3f;

                var selBtn = RRSUIStyles.CreateSecondaryButton("Select in Scene", () => overlay?.SelectElement(b.BeamId));
                selBtn.style.flexGrow = 1f;
                selBtn.style.marginRight = 4f;
                row.Add(selBtn);

                var delBtn = RRSUIStyles.CreateSecondaryButton("Delete", () =>
                {
                    Undo.RecordObject(activeRoom, "Delete Beam");
                    details.Beams.RemoveAt(idx);
                    NotifyMutated(rebuildUI: true);
                });
                delBtn.style.width = 64f;
                row.Add(delBtn);
                foldout.Add(row);

                card.Add(foldout);
            }

            return card;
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

            onDetailsMutated?.Invoke();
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
