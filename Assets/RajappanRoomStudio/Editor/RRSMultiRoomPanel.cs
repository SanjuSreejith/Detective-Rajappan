using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Lightweight multi-room scene management and safe room duplication panel.
    /// </summary>
    public sealed class RRSMultiRoomPanel
    {
        private readonly Action<RoomDefinition> onLoadRoomRequested;
        private readonly Action onCreateRoomRequested;
        private readonly RRSSceneViewLayoutOverlay layoutOverlay;
        private readonly List<RRSRoomRoot> sceneRooms = new List<RRSRoomRoot>();

        private RoomDefinition activeRoom;
        private RRSRoomRoot selectedSourceRoot;

        private Label summaryLabel;
        private VisualElement roomListContainer;
        private Label duplicateSourceLabel;
        private TextField duplicateNameField;
        private Vector3Field duplicateOffsetField;
        private Button duplicateButton;
        private Label layoutConflictSummaryLabel;
        private VisualElement layoutConflictContainer;
        private Label selectedTransformLabel;
        private HelpBox feedbackBox;

        public RRSMultiRoomPanel(
            Action<RoomDefinition> onLoadRoomRequested,
            Action onCreateRoomRequested,
            RRSSceneViewLayoutOverlay layoutOverlay = null)
        {
            this.onLoadRoomRequested = onLoadRoomRequested;
            this.onCreateRoomRequested = onCreateRoomRequested;
            this.layoutOverlay = layoutOverlay;
        }

        public VisualElement Build(VisualElement panel)
        {
            var topActions = new VisualElement();
            topActions.style.flexDirection = FlexDirection.Row;
            topActions.style.marginBottom = 6f;

            var refreshBtn = new Button(Refresh) { text = "Refresh Rooms" };
            refreshBtn.style.flexGrow = 1f;
            refreshBtn.style.marginRight = 4f;
            topActions.Add(refreshBtn);

            var createBtn = new Button(() => onCreateRoomRequested?.Invoke()) { text = "+ Create Room" };
            createBtn.style.width = 110f;
            topActions.Add(createBtn);

            panel.Add(topActions);

            summaryLabel = new Label("No RRS rooms in active scene.");
            summaryLabel.style.fontSize = 11f;
            summaryLabel.style.color = new Color(0.75f, 0.77f, 0.80f, 1f);
            summaryLabel.style.marginBottom = 4f;
            panel.Add(summaryLabel);

            roomListContainer = new VisualElement();
            roomListContainer.style.marginBottom = 8f;
            panel.Add(roomListContainer);

            // Duplicate Room sub-section
            var dupBox = new VisualElement();
            dupBox.style.backgroundColor = new Color(0.15f, 0.15f, 0.16f, 1f);
            dupBox.style.borderTopLeftRadius = 4f;
            dupBox.style.borderTopRightRadius = 4f;
            dupBox.style.borderBottomLeftRadius = 4f;
            dupBox.style.borderBottomRightRadius = 4f;
            dupBox.style.paddingLeft = 8f;
            dupBox.style.paddingRight = 8f;
            dupBox.style.paddingTop = 6f;
            dupBox.style.paddingBottom = 6f;

            var dupHeader = new Label("Duplicate Room");
            dupHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            dupHeader.style.fontSize = 11f;
            dupHeader.style.marginBottom = 4f;
            dupBox.Add(dupHeader);

            duplicateSourceLabel = new Label("Source: None selected");
            duplicateSourceLabel.style.fontSize = 10f;
            duplicateSourceLabel.style.color = new Color(0.70f, 0.74f, 0.78f, 1f);
            duplicateSourceLabel.style.marginBottom = 4f;
            dupBox.Add(duplicateSourceLabel);

            duplicateNameField = new TextField("New Room Name");
            duplicateNameField.style.marginBottom = 4f;
            dupBox.Add(duplicateNameField);

            var offsetRow = new VisualElement();
            offsetRow.style.flexDirection = FlexDirection.Row;
            offsetRow.style.alignItems = Align.Center;
            offsetRow.style.marginBottom = 6f;

            duplicateOffsetField = new Vector3Field("Offset (m)") { value = new Vector3(7f, 0f, 0f) };
            duplicateOffsetField.style.flexGrow = 1f;
            offsetRow.Add(duplicateOffsetField);

            var zeroOffsetBtn = new Button(() =>
            {
                if (duplicateOffsetField != null)
                {
                    duplicateOffsetField.value = Vector3.zero;
                }
            })
            { text = "Zero" };
            zeroOffsetBtn.style.width = 48f;
            zeroOffsetBtn.style.marginLeft = 4f;
            offsetRow.Add(zeroOffsetBtn);

            dupBox.Add(offsetRow);

            duplicateButton = new Button(ExecuteDuplicate) { text = "Duplicate Selected Room" };
            duplicateButton.style.height = 24f;
            dupBox.Add(duplicateButton);

            panel.Add(dupBox);
            panel.Add(BuildLayoutPlannerSection());

            feedbackBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            feedbackBox.style.marginTop = 6f;
            feedbackBox.style.display = DisplayStyle.None;
            panel.Add(feedbackBox);

            Refresh();
            return panel;
        }

        public void SetActiveRoom(RoomDefinition room)
        {
            activeRoom = room;
            Refresh();
        }

        public void Refresh()
        {
            if (roomListContainer == null || summaryLabel == null)
            {
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            RoomRootManager.FindAllRoomRootsInScene(activeScene, sceneRooms);

            // Keep selectedSourceRoot valid or default to activeRoom's root / first scene room.
            if (selectedSourceRoot == null || !sceneRooms.Contains(selectedSourceRoot))
            {
                RRSRoomRoot matchingActive = FindRootForActiveRoom();
                SetDuplicateSource(matchingActive != null ? matchingActive : (sceneRooms.Count > 0 ? sceneRooms[0] : null), updateInputs: true);
            }
            else
            {
                UpdateDuplicateControlsState();
            }

            roomListContainer.Clear();

            if (sceneRooms.Count == 0)
            {
                summaryLabel.text = $"Scene '{activeScene.name}' has 0 RRS room(s).";
                return;
            }

            summaryLabel.text = $"Scene '{activeScene.name}' — {sceneRooms.Count} RRS room(s):";

            for (int i = 0; i < sceneRooms.Count; i++)
            {
                RRSRoomRoot root = sceneRooms[i];
                if (root == null) continue;
                roomListContainer.Add(CreateRoomRow(root));
            }

            RefreshLayoutState();
        }

        public void RefreshLayoutState()
        {
            if (layoutOverlay == null)
            {
                return;
            }

            layoutOverlay.RefreshConflictsNow();
            RefreshSelectedTransformLabel();
            RefreshConflictsUI();
        }

        private VisualElement BuildLayoutPlannerSection()
        {
            var box = new VisualElement();
            box.style.backgroundColor = new Color(0.15f, 0.15f, 0.16f, 1f);
            box.style.borderTopLeftRadius = 4f;
            box.style.borderTopRightRadius = 4f;
            box.style.borderBottomLeftRadius = 4f;
            box.style.borderBottomRightRadius = 4f;
            box.style.paddingLeft = 8f;
            box.style.paddingRight = 8f;
            box.style.paddingTop = 6f;
            box.style.paddingBottom = 6f;
            box.style.marginTop = 6f;

            var header = new Label("Spatial Layout Planner (Phase 5C)");
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.fontSize = 11f;
            header.style.marginBottom = 4f;
            box.Add(header);

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 4f;

            var layoutViewToggle = new Toggle("Room Layout View")
            {
                value = layoutOverlay != null && layoutOverlay.IsEnabled
            };
            layoutViewToggle.style.flexGrow = 1f;
            layoutViewToggle.RegisterValueChangedCallback(evt =>
            {
                if (layoutOverlay != null)
                {
                    layoutOverlay.IsEnabled = evt.newValue;
                    RefreshLayoutState();
                }
            });
            topRow.Add(layoutViewToggle);

            var topDownBtn = new Button(() => layoutOverlay?.AlignTopDownView()) { text = "Top-Down View" };
            topDownBtn.style.width = 104f;
            topRow.Add(topDownBtn);
            box.Add(topRow);

            var gridRow = new VisualElement();
            gridRow.style.flexDirection = FlexDirection.Row;
            gridRow.style.alignItems = Align.Center;
            gridRow.style.marginBottom = 3f;

            var gridSnapToggle = new Toggle("Grid Snap")
            {
                value = layoutOverlay == null || layoutOverlay.EnableGridSnap
            };
            gridSnapToggle.style.width = 96f;
            gridSnapToggle.RegisterValueChangedCallback(evt =>
            {
                if (layoutOverlay != null) layoutOverlay.EnableGridSnap = evt.newValue;
            });
            gridRow.Add(gridSnapToggle);

            var gridSizeField = new FloatField("Size (m)")
            {
                value = layoutOverlay != null ? layoutOverlay.GridSnapSize : 0.5f
            };
            gridSizeField.style.flexGrow = 1f;
            gridSizeField.RegisterValueChangedCallback(evt =>
            {
                if (layoutOverlay != null) layoutOverlay.GridSnapSize = Mathf.Max(0.05f, evt.newValue);
            });
            gridRow.Add(gridSizeField);
            box.Add(gridRow);

            var rotRow = new VisualElement();
            rotRow.style.flexDirection = FlexDirection.Row;
            rotRow.style.alignItems = Align.Center;
            rotRow.style.marginBottom = 3f;

            var rotSnapToggle = new Toggle("Rot Snap")
            {
                value = layoutOverlay == null || layoutOverlay.EnableRotationSnap
            };
            rotSnapToggle.style.width = 96f;
            rotSnapToggle.RegisterValueChangedCallback(evt =>
            {
                if (layoutOverlay != null) layoutOverlay.EnableRotationSnap = evt.newValue;
            });
            rotRow.Add(rotSnapToggle);

            var rotStepField = new FloatField("Step (°)")
            {
                value = layoutOverlay != null ? layoutOverlay.RotationSnapStep : 15f
            };
            rotStepField.style.flexGrow = 1f;
            rotStepField.RegisterValueChangedCallback(evt =>
            {
                if (layoutOverlay != null) layoutOverlay.RotationSnapStep = Mathf.Clamp(evt.newValue, 1f, 90f);
            });
            rotRow.Add(rotStepField);
            box.Add(rotRow);

            var gapField = new FloatField("Min Room Gap (m)")
            {
                value = layoutOverlay != null ? layoutOverlay.MinClearanceMargin : 0f
            };
            gapField.style.marginBottom = 4f;
            gapField.RegisterValueChangedCallback(evt =>
            {
                if (layoutOverlay != null)
                {
                    layoutOverlay.MinClearanceMargin = Mathf.Max(0f, evt.newValue);
                    RefreshLayoutState();
                    SceneView.RepaintAll();
                }
            });
            box.Add(gapField);

            selectedTransformLabel = new Label("Selected Room: None");
            selectedTransformLabel.style.fontSize = 10f;
            selectedTransformLabel.style.color = new Color(0.70f, 0.74f, 0.78f, 1f);
            selectedTransformLabel.style.marginBottom = 4f;
            box.Add(selectedTransformLabel);

            var quickRotRow = new VisualElement();
            quickRotRow.style.flexDirection = FlexDirection.Row;
            quickRotRow.style.marginBottom = 6f;

            var rotLeftBtn = new Button(() => RotateSelectedRoom(-90f)) { text = "Rotate -90°" };
            rotLeftBtn.style.flexGrow = 1f;
            rotLeftBtn.style.marginRight = 4f;
            quickRotRow.Add(rotLeftBtn);

            var rotRightBtn = new Button(() => RotateSelectedRoom(90f)) { text = "Rotate +90°" };
            rotRightBtn.style.flexGrow = 1f;
            quickRotRow.Add(rotRightBtn);
            box.Add(quickRotRow);

            layoutConflictSummaryLabel = new Label("Spatial Conflicts: None");
            layoutConflictSummaryLabel.style.fontSize = 10f;
            layoutConflictSummaryLabel.style.marginBottom = 2f;
            box.Add(layoutConflictSummaryLabel);

            layoutConflictContainer = new VisualElement();
            box.Add(layoutConflictContainer);

            return box;
        }

        private void RotateSelectedRoom(float deltaYaw)
        {
            RRSRoomRoot selected = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponentInParent<RRSRoomRoot>()
                : null;
            if (selected == null)
            {
                ShowFeedback("Select an RRS room in the Scene or list to rotate.", HelpBoxMessageType.Info);
                return;
            }

            Quaternion targetRot = selected.transform.rotation * Quaternion.Euler(0f, deltaYaw, 0f);
            RRSLayoutPlannerUtility.RotateRoomRootWithUndo(selected, targetRot);
            RefreshLayoutState();
            SceneView.RepaintAll();
        }

        private void RefreshSelectedTransformLabel()
        {
            if (selectedTransformLabel == null) return;
            RRSRoomRoot selected = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponentInParent<RRSRoomRoot>()
                : null;
            if (selected == null)
            {
                selectedTransformLabel.text = "Selected Room: None";
                return;
            }

            Vector3 p = selected.transform.position;
            float yaw = selected.transform.eulerAngles.y;
            selectedTransformLabel.text = $"Selected: {selected.name} | Pos ({p.x:0.00}, {p.y:0.00}, {p.z:0.00}) | Yaw {yaw:0.#}°";
        }

        private void RefreshConflictsUI()
        {
            if (layoutConflictSummaryLabel == null || layoutConflictContainer == null || layoutOverlay == null)
            {
                return;
            }

            layoutConflictContainer.Clear();
            IReadOnlyList<RoomSpatialConflict> conflicts = layoutOverlay.LatestConflicts;
            if (conflicts == null || conflicts.Count == 0)
            {
                layoutConflictSummaryLabel.text = "Spatial Conflicts: None";
                layoutConflictSummaryLabel.style.color = new Color(0.45f, 0.85f, 0.55f, 1f);
                return;
            }

            layoutConflictSummaryLabel.text = $"Spatial Warnings ({conflicts.Count}):";
            layoutConflictSummaryLabel.style.color = new Color(0.96f, 0.72f, 0.25f, 1f);

            for (int i = 0; i < conflicts.Count; i++)
            {
                var lbl = new Label($"• {conflicts[i].Message}");
                lbl.style.fontSize = 10f;
                lbl.style.whiteSpace = WhiteSpace.Normal;
                lbl.style.color = conflicts[i].IsOverlap
                    ? new Color(0.96f, 0.45f, 0.42f, 1f)
                    : new Color(0.96f, 0.78f, 0.35f, 1f);
                layoutConflictContainer.Add(lbl);
            }
        }

        private RRSRoomRoot FindRootForActiveRoom()
        {
            if (activeRoom == null) return null;
            for (int i = 0; i < sceneRooms.Count; i++)
            {
                if (sceneRooms[i] != null && sceneRooms[i].Matches(activeRoom))
                {
                    return sceneRooms[i];
                }
            }

            return null;
        }

        private void SetDuplicateSource(RRSRoomRoot root, bool updateInputs)
        {
            selectedSourceRoot = root;
            if (updateInputs && root != null)
            {
                if (duplicateNameField != null)
                {
                    duplicateNameField.SetValueWithoutNotify(
                        RRSRoomDuplicationUtility.BuildUniqueRoomName(null, root, root.gameObject.scene));
                }

                if (duplicateOffsetField != null)
                {
                    duplicateOffsetField.SetValueWithoutNotify(
                        RRSRoomDuplicationUtility.GetDefaultDuplicateOffset(root));
                }
            }

            UpdateDuplicateControlsState();
        }

        private void UpdateDuplicateControlsState()
        {
            bool hasSource = selectedSourceRoot != null;
            if (duplicateSourceLabel != null)
            {
                duplicateSourceLabel.text = hasSource
                    ? $"Source: {selectedSourceRoot.name}"
                    : "Source: None (create or select an RRS room in the scene)";
            }

            duplicateButton?.SetEnabled(hasSource);
        }

        private void ExecuteDuplicate()
        {
            if (selectedSourceRoot == null)
            {
                ShowFeedback("Select an RRS room in the scene before duplicating.", HelpBoxMessageType.Warning);
                return;
            }

            string requestedName = duplicateNameField != null ? duplicateNameField.value : null;
            Vector3 offset = duplicateOffsetField != null
                ? duplicateOffsetField.value
                : RRSRoomDuplicationUtility.GetDefaultDuplicateOffset(selectedSourceRoot);

            DuplicateRoomResult result = RRSRoomDuplicationUtility.DuplicateRoom(
                selectedSourceRoot,
                requestedName,
                offset,
                persistDefinitionAsset: true,
                targetAssetFolder: null,
                selectInEditor: true);

            if (!result.Success)
            {
                ShowFeedback(result.Message, HelpBoxMessageType.Error);
                return;
            }

            if (result.DuplicatedDefinition != null)
            {
                onLoadRoomRequested?.Invoke(result.DuplicatedDefinition);
            }

            SetDuplicateSource(result.DuplicatedRoot, updateInputs: true);
            Refresh();
            ShowFeedback(
                result.Message,
                result.DuplicatedDefinition != null ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning);
        }

        private VisualElement CreateRoomRow(RRSRoomRoot root)
        {
            RoomDefinition def = root.RoomDefinition;
            bool isActive = def != null && def == activeRoom;
            bool isDupSource = root == selectedSourceRoot;

            var row = new VisualElement();
            row.style.backgroundColor = isActive
                ? new Color(0.20f, 0.25f, 0.30f, 1f)
                : new Color(0.15f, 0.15f, 0.16f, 1f);
            row.style.borderLeftWidth = isActive ? 3f : 1f;
            row.style.borderLeftColor = isActive
                ? new Color(0.35f, 0.72f, 0.98f, 1f)
                : new Color(0.24f, 0.24f, 0.26f, 1f);
            row.style.borderTopLeftRadius = 3f;
            row.style.borderTopRightRadius = 3f;
            row.style.borderBottomLeftRadius = 3f;
            row.style.borderBottomRightRadius = 3f;
            row.style.paddingLeft = 8f;
            row.style.paddingRight = 8f;
            row.style.paddingTop = 5f;
            row.style.paddingBottom = 5f;
            row.style.marginBottom = 4f;

            var infoRow = new VisualElement();
            infoRow.style.flexDirection = FlexDirection.Row;
            infoRow.style.justifyContent = Justify.SpaceBetween;
            infoRow.style.alignItems = Align.Center;

            string displayName = def != null && !string.IsNullOrWhiteSpace(def.RoomName)
                ? def.RoomName
                : root.name;
            string meta = def != null
                ? $"{def.RoomType} | {def.Width:0.#}x{def.Length:0.#}x{def.WallHeight:0.#}m"
                : "Missing RoomDefinition";

            var titleLabel = new Label($"{displayName}{(isActive ? " [Active]" : string.Empty)}");
            titleLabel.style.fontSize = 11f;
            titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            infoRow.Add(titleLabel);

            var statusLabel = BuildLightweightStatusLabel(def);
            infoRow.Add(statusLabel);

            row.Add(infoRow);

            var metaLabel = new Label($"{root.name} — {meta}");
            metaLabel.style.fontSize = 10f;
            metaLabel.style.color = new Color(0.68f, 0.71f, 0.75f, 1f);
            metaLabel.style.marginBottom = 4f;
            row.Add(metaLabel);

            var actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;

            var selectBtn = new Button(() =>
            {
                Selection.activeGameObject = root.gameObject;
                if (def != null)
                {
                    onLoadRoomRequested?.Invoke(def);
                }
            })
            { text = "Select" };
            selectBtn.style.fontSize = 10f;
            selectBtn.style.height = 18f;
            selectBtn.style.marginRight = 3f;
            actions.Add(selectBtn);

            var pingBtn = new Button(() => EditorGUIUtility.PingObject(root.gameObject)) { text = "Ping" };
            pingBtn.style.fontSize = 10f;
            pingBtn.style.height = 18f;
            pingBtn.style.marginRight = 3f;
            actions.Add(pingBtn);

            var focusBtn = new Button(() => RoomRootManager.FocusRoomInSceneView(root)) { text = "Focus" };
            focusBtn.style.fontSize = 10f;
            focusBtn.style.height = 18f;
            focusBtn.style.marginRight = 3f;
            actions.Add(focusBtn);

            var dupTargetBtn = new Button(() =>
            {
                SetDuplicateSource(root, updateInputs: true);
                Refresh();
            })
            { text = isDupSource ? "Dup Source*" : "Set Dup Source" };
            dupTargetBtn.style.fontSize = 10f;
            dupTargetBtn.style.height = 18f;
            actions.Add(dupTargetBtn);

            row.Add(actions);
            return row;
        }

        private static Label BuildLightweightStatusLabel(RoomDefinition def)
        {
            if (def == null)
            {
                var missing = new Label("Missing Def");
                missing.style.fontSize = 10f;
                missing.style.color = new Color(0.95f, 0.65f, 0.25f, 1f);
                return missing;
            }

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(def);
            if (issues == null || issues.Count == 0)
            {
                var ok = new Label("Valid");
                ok.style.fontSize = 10f;
                ok.style.color = new Color(0.45f, 0.85f, 0.55f, 1f);
                return ok;
            }

            var warn = new Label($"{issues.Count} Def Issue(s)");
            warn.style.fontSize = 10f;
            warn.style.color = new Color(0.96f, 0.72f, 0.28f, 1f);
            return warn;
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
