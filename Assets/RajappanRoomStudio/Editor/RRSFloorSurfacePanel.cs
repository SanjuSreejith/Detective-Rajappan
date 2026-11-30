using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// UI Toolkit panel for Phase 6E Floor Design & Surface Customization.
    /// </summary>
    public sealed class RRSFloorSurfacePanel
    {
        private readonly RRSSceneViewFloorOverlay overlay;
        private readonly Action onFloorMutated;

        private RoomDefinition activeRoom;
        private VisualElement contentContainer;
        private HelpBox feedbackBox;

        public RRSFloorSurfacePanel(RRSSceneViewFloorOverlay overlay, Action onFloorMutated)
        {
            this.overlay = overlay;
            this.onFloorMutated = onFloorMutated;
        }

        public VisualElement Build(VisualElement panel)
        {
            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.marginBottom = 6f;

            var genBtn = RRSUIStyles.CreatePrimaryButton("Generate / Regen Floor", () =>
            {
                if (activeRoom == null) return;
                RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
                if (root == null)
                {
                    ShowFeedback("Create or generate the room in the scene first.", HelpBoxMessageType.Warning);
                    return;
                }

                FloorGenerationResult res = RoomFloorGenerator.GenerateFloor(root);
                ShowFeedback(res.Message, res.Success ? HelpBoxMessageType.Info : HelpBoxMessageType.Error);
            });
            genBtn.style.flexGrow = 1f;
            genBtn.style.marginRight = 4f;
            topRow.Add(genBtn);

            var resetBtn = RRSUIStyles.CreateSecondaryButton("Reset All", () =>
            {
                if (activeRoom == null) return;
                Undo.RecordObject(activeRoom, "Reset Floor Surface");
                activeRoom.FloorSurface.ResetAll();
                NotifyMutated(rebuildUI: true);
                ShowFeedback("Reset floor surface configuration to Standard.", HelpBoxMessageType.Info);
            });
            resetBtn.style.width = 76f;
            resetBtn.style.height = 24f;
            topRow.Add(resetBtn);

            panel.Add(topRow);

            var previewToggle = new Toggle("SceneView Pattern & Zone Preview")
            {
                value = overlay != null && overlay.ShowFloorPreview
            };
            previewToggle.style.marginBottom = 6f;
            previewToggle.RegisterValueChangedCallback(evt =>
            {
                if (overlay != null) overlay.ShowFloorPreview = evt.newValue;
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

            RoomFloorConfig floorCfg = activeRoom.FloorSurface;
            contentContainer.Add(BuildSurfaceSettingsCard("Primary Floor Surface", floorCfg.PrimarySurface, isPrimary: true));
            contentContainer.Add(BuildZonesCard(floorCfg));
        }

        private VisualElement BuildSurfaceSettingsCard(string title, RoomFloorSurfaceSettings s, bool isPrimary)
        {
            var card = RRSUIStyles.CreateSubCard(title);

            var modeField = new EnumField("Surface Mode", s.SurfaceMode);
            modeField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Change Floor Surface Mode");
                s.SurfaceMode = (RoomFloorSurfaceMode)evt.newValue;
                NotifyMutated(rebuildUI: true);
            });
            card.Add(modeField);

            if (s.SurfaceMode == RoomFloorSurfaceMode.Standard)
            {
                if (isPrimary)
                {
                    card.Add(RRSUIStyles.CreateEmptyState("Standard mode uses the global Floor Material and RoomFloorMeshBuilder slab."));
                }

                return card;
            }

            var patternField = new EnumField("Pattern Type", s.PatternType);
            patternField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Change Floor Pattern");
                s.PatternType = (RoomFloorPatternType)evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(patternField);

            var twField = new FloatField("Tile Width (m)") { value = s.TileWidth };
            twField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Tile Width");
                s.TileWidth = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(twField);

            var tlField = new FloatField("Tile Length (m)") { value = s.TileLength };
            tlField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Tile Length");
                s.TileLength = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(tlField);

            var groutField = new FloatField("Grout Width (m)") { value = s.GroutWidth };
            groutField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Grout Width");
                s.GroutWidth = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(groutField);

            var thickField = new FloatField("Tile Thickness (m)") { value = s.TileThickness };
            thickField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Tile Thickness");
                s.TileThickness = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(thickField);

            var rotField = new FloatField("Pattern Rotation (°)") { value = s.PatternRotationDegrees };
            rotField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Pattern Rotation");
                s.PatternRotationDegrees = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(rotField);

            var tileMatField = new ObjectField("Tile Material")
            {
                objectType = typeof(Material),
                allowSceneObjects = false,
                value = s.TileMaterial
            };
            tileMatField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Tile Material");
                s.TileMaterial = evt.newValue as Material;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(tileMatField);

            var groutMatField = new ObjectField("Grout Material")
            {
                objectType = typeof(Material),
                allowSceneObjects = false,
                value = s.GroutMaterial
            };
            groutMatField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, "Edit Grout Material");
                s.GroutMaterial = evt.newValue as Material;
                NotifyMutated(rebuildUI: false);
            });
            card.Add(groutMatField);

            return card;
        }

        private VisualElement BuildZonesCard(RoomFloorConfig floorCfg)
        {
            var card = RRSUIStyles.CreateSubCard($"Floor Surface Zones ({floorCfg.Zones.Count})");

            var addBtn = RRSUIStyles.CreateSecondaryButton("+ Add Floor Zone", () =>
            {
                Undo.RecordObject(activeRoom, "Add Floor Zone");
                var z = new RoomFloorZoneConfig
                {
                    ZoneName = $"Zone_{floorCfg.Zones.Count + 1}"
                };
                floorCfg.Zones.Add(z);
                overlay?.SelectZone(z.ZoneId);
                NotifyMutated(rebuildUI: true);
            });
            addBtn.style.marginBottom = 4f;
            card.Add(addBtn);

            for (int i = 0; i < floorCfg.Zones.Count; i++)
            {
                int idx = i;
                RoomFloorZoneConfig z = floorCfg.Zones[idx];
                var foldout = new Foldout { text = $"{z.ZoneName} ({z.Size.x:0.#}x{z.Size.y:0.#}m)", value = false };

                var nameField = new TextField("Zone Name") { value = z.ZoneName };
                nameField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Zone Name");
                    z.ZoneName = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(nameField);

                var centerField = new Vector2Field("Local Center (X, Z)") { value = z.LocalCenter };
                centerField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Zone Center");
                    z.LocalCenter = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(centerField);

                var sizeField = new Vector2Field("Size (W, L)") { value = z.Size };
                sizeField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Zone Size");
                    z.Size = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(sizeField);

                var yawField = new FloatField("Yaw (°)") { value = z.YawDegrees };
                yawField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Zone Yaw");
                    z.YawDegrees = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(yawField);

                foldout.Add(BuildSurfaceSettingsCard("Zone Surface", z.SurfaceSettings, isPrimary: false));

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.marginTop = 3f;

                var selBtn = RRSUIStyles.CreateSecondaryButton("Select in Scene", () => overlay?.SelectZone(z.ZoneId));
                selBtn.style.flexGrow = 1f;
                selBtn.style.marginRight = 4f;
                row.Add(selBtn);

                var delBtn = RRSUIStyles.CreateSecondaryButton("Delete", () =>
                {
                    Undo.RecordObject(activeRoom, "Delete Floor Zone");
                    floorCfg.Zones.RemoveAt(idx);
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

            onFloorMutated?.Invoke();
            SceneView.RepaintAll();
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
