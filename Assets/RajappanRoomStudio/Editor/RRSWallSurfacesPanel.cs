using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// UI Toolkit panel for Phase 6G Wall Surface Design & Material Editing.
    /// </summary>
    public sealed class RRSWallSurfacesPanel
    {
        private readonly RRSSceneViewWallSurfaceOverlay overlay;
        private readonly Action onSurfaceMutated;
        private readonly Button[] wallButtons = new Button[4];

        private RoomDefinition activeRoom;
        private RoomWallSide selectedWall = RoomWallSide.North;
        private VisualElement contentContainer;
        private HelpBox feedbackBox;

        public RRSWallSurfacesPanel(RRSSceneViewWallSurfaceOverlay overlay, Action onSurfaceMutated)
        {
            this.overlay = overlay;
            this.onSurfaceMutated = onSurfaceMutated;
        }

        public VisualElement Build(VisualElement panel)
        {
            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.marginBottom = 6f;

            var regenWallBtn = RRSUIStyles.CreatePrimaryButton("Regen Selected Wall", () =>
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
            regenWallBtn.style.marginRight = 4f;
            topRow.Add(regenWallBtn);

            var regenAllBtn = RRSUIStyles.CreateSecondaryButton("Regen All Walls", () =>
            {
                if (activeRoom == null) return;
                RRSRoomRoot root = RoomRootManager.FindRoomRoot(activeRoom);
                if (root == null) return;
                WallGenerationResult res = RoomWallGenerator.GenerateWalls(root);
                ShowFeedback(res.Message, res.Success ? HelpBoxMessageType.Info : HelpBoxMessageType.Error);
            });
            regenAllBtn.style.width = 110f;
            regenAllBtn.style.height = 24f;
            topRow.Add(regenAllBtn);

            panel.Add(topRow);

            var previewToggle = new Toggle("SceneView Wall Surface Preview")
            {
                value = overlay != null && overlay.ShowSurfacePreview
            };
            previewToggle.style.marginBottom = 6f;
            previewToggle.RegisterValueChangedCallback(evt =>
            {
                if (overlay != null) overlay.ShowSurfacePreview = evt.newValue;
            });
            panel.Add(previewToggle);

            // Wall Selector Bar
            var selectorRow = new VisualElement();
            selectorRow.style.flexDirection = FlexDirection.Row;
            selectorRow.style.marginBottom = 6f;

            RoomWallSide[] sides = { RoomWallSide.North, RoomWallSide.South, RoomWallSide.East, RoomWallSide.West };
            for (int i = 0; i < sides.Length; i++)
            {
                RoomWallSide side = sides[i];
                var btn = new Button(() =>
                {
                    selectedWall = side;
                    overlay?.SetSelectedWall(side);
                    RebuildUI();
                })
                { text = side.ToString() };
                btn.style.flexGrow = 1f;
                btn.style.height = 24f;
                if (i < sides.Length - 1) btn.style.marginRight = 4f;
                wallButtons[i] = btn;
                selectorRow.Add(btn);
            }

            panel.Add(selectorRow);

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
            UpdateWallButtons();
            if (contentContainer == null) return;
            contentContainer.Clear();
            if (activeRoom == null) return;

            RoomWallConfig wc = activeRoom.GetWallConfig(selectedWall);
            RoomWallSurfaceSettings s = wc.SurfaceSettings;

            var finishCard = RRSUIStyles.CreateSubCard($"{selectedWall} Wall Finish");

            var modeField = new EnumField("Finish Mode", s.FinishMode);
            modeField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, $"Change {selectedWall} Finish Mode");
                s.FinishMode = (RoomWallFinishMode)evt.newValue;
                NotifyMutated(rebuildUI: true);
            });
            finishCard.Add(modeField);

            var tilingField = new Vector2Field("Texture Tiling") { value = s.TextureTiling };
            tilingField.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(activeRoom, $"Edit {selectedWall} Texture Tiling");
                s.TextureTiling = evt.newValue;
                NotifyMutated(rebuildUI: false);
            });
            finishCard.Add(tilingField);

            if (s.FinishMode == RoomWallFinishMode.StandardPainted || s.FinishMode == RoomWallFinishMode.TexturedWallpaper)
            {
                finishCard.Add(CreateMaterialField("Surface Material Override", s.SurfaceMaterialOverride, m =>
                {
                    Undo.RecordObject(activeRoom, $"Edit {selectedWall} Surface Material");
                    s.SurfaceMaterialOverride = m;
                    NotifyMutated(rebuildUI: false);
                }));
            }
            else if (s.FinishMode == RoomWallFinishMode.TwoTone)
            {
                var splitField = new FloatField("Split Height (m)") { value = s.SplitHeight };
                splitField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, $"Edit {selectedWall} Split Height");
                    s.SplitHeight = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                finishCard.Add(splitField);

                finishCard.Add(CreateMaterialField("Lower Material", s.LowerMaterial, m =>
                {
                    Undo.RecordObject(activeRoom, $"Edit {selectedWall} Lower Material");
                    s.LowerMaterial = m;
                    NotifyMutated(rebuildUI: false);
                }));

                finishCard.Add(CreateMaterialField("Upper Material", s.UpperMaterial, m =>
                {
                    Undo.RecordObject(activeRoom, $"Edit {selectedWall} Upper Material");
                    s.UpperMaterial = m;
                    NotifyMutated(rebuildUI: false);
                }));

                var trimToggle = new Toggle("Add Transition Trim") { value = s.AddTransitionTrim };
                trimToggle.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, $"Toggle {selectedWall} Transition Trim");
                    s.AddTransitionTrim = evt.newValue;
                    NotifyMutated(rebuildUI: true);
                });
                finishCard.Add(trimToggle);

                if (s.AddTransitionTrim)
                {
                    var thField = new FloatField("Trim Height (m)") { value = s.TrimHeight };
                    thField.RegisterValueChangedCallback(evt =>
                    {
                        Undo.RecordObject(activeRoom, $"Edit {selectedWall} Trim Height");
                        s.TrimHeight = evt.newValue;
                        NotifyMutated(rebuildUI: false);
                    });
                    finishCard.Add(thField);

                    finishCard.Add(CreateMaterialField("Trim Material", s.TrimMaterial, m =>
                    {
                        Undo.RecordObject(activeRoom, $"Edit {selectedWall} Trim Material");
                        s.TrimMaterial = m;
                        NotifyMutated(rebuildUI: false);
                    }));
                }
            }
            else if (s.FinishMode == RoomWallFinishMode.Paneled)
            {
                var pStyle = new EnumField("Panel Style", s.PanelStyle);
                pStyle.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, $"Edit {selectedWall} Panel Style");
                    s.PanelStyle = (RoomWallPanelStyle)evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                finishCard.Add(pStyle);

                var pw = new FloatField("Panel Width (m)") { value = s.PanelWidth };
                pw.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, $"Edit {selectedWall} Panel Width");
                    s.PanelWidth = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                finishCard.Add(pw);

                var ph = new FloatField("Panel Height (m)") { value = s.PanelHeight };
                ph.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, $"Edit {selectedWall} Panel Height");
                    s.PanelHeight = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                finishCard.Add(ph);

                var ps = new FloatField("Panel Spacing (m)") { value = s.PanelSpacing };
                ps.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, $"Edit {selectedWall} Panel Spacing");
                    s.PanelSpacing = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                finishCard.Add(ps);

                var pd = new FloatField("Panel Depth (m)") { value = s.PanelDepth };
                pd.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, $"Edit {selectedWall} Panel Depth");
                    s.PanelDepth = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                finishCard.Add(pd);

                finishCard.Add(CreateMaterialField("Panel Material", s.PanelMaterial, m =>
                {
                    Undo.RecordObject(activeRoom, $"Edit {selectedWall} Panel Material");
                    s.PanelMaterial = m;
                    NotifyMutated(rebuildUI: false);
                }));
            }

            var resetSurfaceBtn = RRSUIStyles.CreateSecondaryButton($"Reset {selectedWall} Surface", () =>
            {
                Undo.RecordObject(activeRoom, $"Reset {selectedWall} Surface");
                s.Reset();
                NotifyMutated(rebuildUI: true);
            });
            resetSurfaceBtn.style.marginTop = 4f;
            finishCard.Add(resetSurfaceBtn);

            contentContainer.Add(finishCard);
            contentContainer.Add(BuildSectionsCard());
        }

        private VisualElement BuildSectionsCard()
        {
            var card = RRSUIStyles.CreateSubCard($"Wall Surface Sections ({activeRoom.WallSurfaceSections.Count})");

            var addBtn = RRSUIStyles.CreateSecondaryButton($"+ Add Feature Section ({selectedWall})", () =>
            {
                Undo.RecordObject(activeRoom, "Add Wall Surface Section");
                var sec = new RoomWallSurfaceSectionConfig
                {
                    SectionName = $"Feature_{activeRoom.WallSurfaceSections.Count + 1}",
                    WallSide = selectedWall
                };
                activeRoom.WallSurfaceSections.Add(sec);
                overlay?.SelectSection(sec.SectionId);
                NotifyMutated(rebuildUI: true);
            });
            addBtn.style.marginBottom = 4f;
            card.Add(addBtn);

            for (int i = 0; i < activeRoom.WallSurfaceSections.Count; i++)
            {
                int idx = i;
                RoomWallSurfaceSectionConfig sec = activeRoom.WallSurfaceSections[idx];
                var foldout = new Foldout { text = $"{sec.SectionName} ({sec.WallSide})", value = false };

                var nameField = new TextField("Name") { value = sec.SectionName };
                nameField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Section Name");
                    sec.SectionName = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(nameField);

                var wallField = new EnumField("Wall Side", sec.WallSide);
                wallField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Section Wall");
                    sec.WallSide = (RoomWallSide)evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(wallField);

                var hOff = new FloatField("Horizontal Offset (m)") { value = sec.HorizontalOffset };
                hOff.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Section H Offset");
                    sec.HorizontalOffset = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(hOff);

                var vOff = new FloatField("Vertical Offset (m)") { value = sec.VerticalOffset };
                vOff.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Section V Offset");
                    sec.VerticalOffset = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(vOff);

                var wField = new FloatField("Width (m)") { value = sec.Width };
                wField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Section Width");
                    sec.Width = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(wField);

                var hField = new FloatField("Height (m)") { value = sec.Height };
                hField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(activeRoom, "Edit Section Height");
                    sec.Height = evt.newValue;
                    NotifyMutated(rebuildUI: false);
                });
                foldout.Add(hField);

                foldout.Add(CreateMaterialField("Material", sec.Material, m =>
                {
                    Undo.RecordObject(activeRoom, "Edit Section Material");
                    sec.Material = m;
                    NotifyMutated(rebuildUI: false);
                }));

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.marginTop = 3f;

                var selBtn = RRSUIStyles.CreateSecondaryButton("Select in Scene", () => overlay?.SelectSection(sec.SectionId));
                selBtn.style.flexGrow = 1f;
                selBtn.style.marginRight = 4f;
                row.Add(selBtn);

                var delBtn = RRSUIStyles.CreateSecondaryButton("Delete", () =>
                {
                    Undo.RecordObject(activeRoom, "Delete Wall Surface Section");
                    activeRoom.WallSurfaceSections.RemoveAt(idx);
                    NotifyMutated(rebuildUI: true);
                });
                delBtn.style.width = 64f;
                row.Add(delBtn);
                foldout.Add(row);

                card.Add(foldout);
            }

            return card;
        }

        private void UpdateWallButtons()
        {
            RoomWallSide[] sides = { RoomWallSide.North, RoomWallSide.South, RoomWallSide.East, RoomWallSide.West };
            for (int i = 0; i < sides.Length; i++)
            {
                Button btn = wallButtons[i];
                if (btn == null) continue;
                bool isSel = sides[i] == selectedWall;
                btn.style.backgroundColor = isSel ? RRSUIStyles.PrimaryButtonBg : new Color(0.24f, 0.25f, 0.27f, 1f);
                btn.style.color = isSel ? Color.white : RRSUIStyles.PrimaryText;
                btn.style.unityFontStyleAndWeight = isSel ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        private void NotifyMutated(bool rebuildUI)
        {
            if (activeRoom != null)
            {
                EditorUtility.SetDirty(activeRoom);
            }

            if (rebuildUI) RebuildUI();
            onSurfaceMutated?.Invoke();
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
    }
}
