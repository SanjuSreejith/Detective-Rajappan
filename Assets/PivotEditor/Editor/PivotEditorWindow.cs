using System;
using System.Collections.Generic;
using DetectiveRajappan.PivotEditor;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace DetectiveRajappan.PivotEditor.Editor
{
    public sealed class PivotEditorWindow : EditorWindow
    {
        private ScrollView rootScroll;

        // Header / Status
        private Label statusBadge;
        private Label selectionInfoLabel;
        private Label boundsSourceLabel;
        private HelpBox warningBox;
        private HelpBox statusMessageBox;

        // Sections
        private VisualElement childDetectedCard;
        private Button selectParentHandleBtn;

        private VisualElement setupCard;
        private Button createBtn;
        private Button createCenterBtn;
        private Button createBottomBtn;

        private VisualElement manipulationCard;
        private Button moveModeBtn;
        private Button rotateModeBtn;
        private Button localSpaceBtn;
        private Button worldSpaceBtn;
        private Button activateToolBtn;
        private Toggle reorientAxesToggle;
        private Toggle snapDotsToggle;
        private Toggle wireframeToggle;
        private Toggle labelsToggle;
        private Vector3Field worldPosField;
        private Vector3Field offsetField;
        private Vector3Field rotationField;
        private VisualElement precisionFieldsContainer;
        private Label multiSelectPrecisionHint;
        private DropdownField rotateAxisDropdown;

        private VisualElement boundsSnapCard;
        private VisualElement finishCard;
        private Button keepPivotBtn;
        private Button bakeMeshBtn;
        private Button revertBtn;

        private Foldout activeHandlesFoldout;
        private VisualElement activeHandlesList;

        private bool isRefreshingUi;

        [MenuItem("Tools/Pivot Editor/Open Pivot Editor")]
        private static void Open()
        {
            var window = GetWindow<PivotEditorWindow>("Pivot Editor");
            window.minSize = new Vector2(320f, 400f);
        }

        [MenuItem("Tools/Pivot Editor/Create Handles for Selection")]
        private static void CreateHandlesForSelection()
        {
            var window = GetWindow<PivotEditorWindow>("Pivot Editor");
            window.minSize = new Vector2(320f, 400f);
            window.CreateHandles(null);
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += OnExternalChange;
            PivotEditorTool.ToolStateChanged += OnExternalChange;
            ToolManager.activeToolChanged += OnExternalChange;
            EditorSceneManager.sceneOpened += OnSceneChanged;
            EditorSceneManager.sceneClosed += OnSceneClosed;
            EditorApplication.hierarchyChanged += OnExternalChange;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnExternalChange;
            PivotEditorTool.ToolStateChanged -= OnExternalChange;
            ToolManager.activeToolChanged -= OnExternalChange;
            EditorSceneManager.sceneOpened -= OnSceneChanged;
            EditorSceneManager.sceneClosed -= OnSceneClosed;
            EditorApplication.hierarchyChanged -= OnExternalChange;
        }

        private void OnSelectionChange()
        {
            ClearStatusMessage();
            RefreshUI();
        }

        private void OnSceneChanged(Scene scene, OpenSceneMode mode) => RefreshUI();
        private void OnSceneClosed(Scene scene) => RefreshUI();
        private void OnExternalChange() => RefreshUI();

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            root.style.paddingLeft = 6;
            root.style.paddingRight = 6;
            root.style.paddingTop = 6;
            root.style.paddingBottom = 6;

            rootScroll = new ScrollView(ScrollViewMode.Vertical);
            rootScroll.style.flexGrow = 1;
            root.Add(rootScroll);

            BuildHeaderSection(rootScroll);
            BuildChildDetectedSection(rootScroll);
            BuildSetupSection(rootScroll);
            BuildManipulationSection(rootScroll);
            BuildBoundsSnapSection(rootScroll);
            BuildFinishSection(rootScroll);

            warningBox = new HelpBox(string.Empty, HelpBoxMessageType.Warning);
            warningBox.style.display = DisplayStyle.None;
            warningBox.style.marginTop = 4;
            rootScroll.Add(warningBox);

            statusMessageBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            statusMessageBox.style.display = DisplayStyle.None;
            statusMessageBox.style.marginTop = 4;
            rootScroll.Add(statusMessageBox);

            BuildActiveHandlesSection(rootScroll);

            RefreshUI();
        }

        private void BuildHeaderSection(VisualElement parent)
        {
            var card = CreateCard();
            var topRow = CreateRow();
            topRow.style.alignItems = Align.Center;

            var icon = new Image { image = EditorGUIUtility.IconContent("MoveTool").image };
            icon.style.width = 22;
            icon.style.height = 22;
            icon.style.marginRight = 8;
            topRow.Add(icon);

            var titleCol = new VisualElement { style = { flexGrow = 1 } };
            var title = new Label("Pivot Editor")
            {
                style =
                {
                    fontSize = 15,
                    unityFontStyleAndWeight = FontStyle.Bold
                }
            };
            var subtitle = new Label("Reposition or rotate pivots without modifying source meshes.")
            {
                style =
                {
                    fontSize = 11,
                    whiteSpace = WhiteSpace.Normal,
                    opacity = 0.78f
                }
            };
            titleCol.Add(title);
            titleCol.Add(subtitle);
            topRow.Add(titleCol);
            card.Add(topRow);

            statusBadge = new Label("No object selected")
            {
                style =
                {
                    marginTop = 6,
                    paddingLeft = 8,
                    paddingRight = 8,
                    paddingTop = 3,
                    paddingBottom = 3,
                    borderTopLeftRadius = 4,
                    borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4,
                    borderBottomRightRadius = 4,
                    fontSize = 11,
                    unityFontStyleAndWeight = FontStyle.Bold
                }
            };
            card.Add(statusBadge);

            var metaRow = CreateRow();
            metaRow.style.marginTop = 4;
            metaRow.style.justifyContent = Justify.SpaceBetween;
            selectionInfoLabel = new Label("Selection: None") { style = { fontSize = 11, opacity = 0.85f } };
            boundsSourceLabel = new Label("Bounds: —") { style = { fontSize = 11, opacity = 0.75f } };
            metaRow.Add(selectionInfoLabel);
            metaRow.Add(boundsSourceLabel);
            card.Add(metaRow);

            parent.Add(card);
        }

        private void BuildChildDetectedSection(VisualElement parent)
        {
            childDetectedCard = CreateCard();
            childDetectedCard.Add(CreateSectionTitle("Pivot Handle Detected"));
            childDetectedCard.Add(new Label("You selected a child object inside an existing Pivot Handle. Select the parent handle to edit or finish its pivot.")
            {
                style = { fontSize = 11, whiteSpace = WhiteSpace.Normal, marginBottom = 6, opacity = 0.85f }
            });

            selectParentHandleBtn = new Button(() =>
            {
                var parents = PivotWrapperUtility.GetParentMarkersOfSelection();
                if (parents.Count == 0)
                    return;
                var objs = new Object[parents.Count];
                for (var i = 0; i < parents.Count; i++)
                    objs[i] = parents[i].gameObject;
                Selection.objects = objs;
                ActivateTool();
                RefreshUI();
            })
            {
                text = "Select Parent Pivot Handle",
                tooltip = "Select the parent [Pivot] wrapper and activate the Pivot Editor Scene tool."
            };
            selectParentHandleBtn.style.height = 26;
            childDetectedCard.Add(selectParentHandleBtn);
            parent.Add(childDetectedCard);
        }

        private void BuildSetupSection(VisualElement parent)
        {
            setupCard = CreateCard();
            setupCard.Add(CreateSectionTitle("Selection & Setup"));

            createBtn = new Button(() => CreateHandles(null))
            {
                text = "Create Pivot Handle",
                tooltip = "Wrap selected object(s) in a non-destructive pivot handle."
            };
            createBtn.style.height = 28;
            createBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            setupCard.Add(createBtn);

            var quickRow = CreateRow();
            quickRow.style.marginTop = 4;
            createCenterBtn = new Button(() => CreateHandles(Vector3.zero))
            {
                text = "Create & Center",
                tooltip = "Create a pivot handle and snap it to the object's bounds center."
            };
            createCenterBtn.style.flexGrow = 1;
            createCenterBtn.style.height = 23;

            createBottomBtn = new Button(() => CreateHandles(Vector3.down))
            {
                text = "Create at Bottom",
                tooltip = "Create a pivot handle and snap it to the bottom center of bounds."
            };
            createBottomBtn.style.flexGrow = 1;
            createBottomBtn.style.height = 23;

            quickRow.Add(createCenterBtn);
            quickRow.Add(createBottomBtn);
            setupCard.Add(quickRow);

            parent.Add(setupCard);
        }

        private void BuildManipulationSection(VisualElement parent)
        {
            manipulationCard = CreateCard();

            var headerRow = CreateRow();
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.alignItems = Align.Center;
            headerRow.Add(CreateSectionTitle("Pivot Manipulation"));

            activateToolBtn = new Button(() =>
            {
                ActivateTool();
                RefreshUI();
            })
            {
                text = "Activate Scene Tool",
                tooltip = "Switch to the Pivot Editor SceneView gizmo tool."
            };
            activateToolBtn.style.height = 20;
            activateToolBtn.style.fontSize = 11;
            headerRow.Add(activateToolBtn);
            manipulationCard.Add(headerRow);

            // Mode & Space row
            var modeRow = CreateRow();
            modeRow.style.marginBottom = 4;

            moveModeBtn = new Button(() => SetMode(PivotHandleMode.Move))
            {
                text = "Move Pivot",
                tooltip = "Move the pivot point without moving the visible object."
            };
            moveModeBtn.style.flexGrow = 1;
            moveModeBtn.style.height = 24;

            rotateModeBtn = new Button(() => SetMode(PivotHandleMode.Rotate))
            {
                text = "Rotate Pivot",
                tooltip = "Rotate the object around the edited pivot (or reorient pivot axes)."
            };
            rotateModeBtn.style.flexGrow = 1;
            rotateModeBtn.style.height = 24;

            modeRow.Add(moveModeBtn);
            modeRow.Add(rotateModeBtn);
            manipulationCard.Add(modeRow);

            var spaceRow = CreateRow();
            spaceRow.style.marginBottom = 6;

            localSpaceBtn = new Button(() => SetSpace(PivotSpace.Local))
            {
                text = "Local Space",
                tooltip = "Use object-local axes and oriented bounds."
            };
            localSpaceBtn.style.flexGrow = 1;
            localSpaceBtn.style.height = 22;

            worldSpaceBtn = new Button(() => SetSpace(PivotSpace.World))
            {
                text = "World Space",
                tooltip = "Use world axes and world-aligned bounds."
            };
            worldSpaceBtn.style.flexGrow = 1;
            worldSpaceBtn.style.height = 22;

            spaceRow.Add(localSpaceBtn);
            spaceRow.Add(worldSpaceBtn);
            manipulationCard.Add(spaceRow);

            // Toggles
            reorientAxesToggle = new Toggle("Reorient Pivot Axes Only (Keep Mesh Fixed)")
            {
                tooltip = "When enabled in Rotate mode, rotating adjusts the pivot's local axes without rotating the object."
            };
            reorientAxesToggle.RegisterValueChangedCallback(evt =>
            {
                if (isRefreshingUi) return;
                PivotEditorTool.ReorientAxesOnly = evt.newValue;
                SceneView.RepaintAll();
            });
            manipulationCard.Add(reorientAxesToggle);

            var guideRow = CreateRow();
            guideRow.style.marginTop = 2;
            guideRow.style.marginBottom = 6;
            snapDotsToggle = new Toggle("Snap Dots") { style = { flexGrow = 1 } };
            snapDotsToggle.RegisterValueChangedCallback(evt =>
            {
                if (isRefreshingUi) return;
                PivotEditorTool.ShowBoundsSnapDots = evt.newValue;
                SceneView.RepaintAll();
            });

            wireframeToggle = new Toggle("Bounds") { style = { flexGrow = 1 } };
            wireframeToggle.RegisterValueChangedCallback(evt =>
            {
                if (isRefreshingUi) return;
                PivotEditorTool.ShowBoundsWireframe = evt.newValue;
                SceneView.RepaintAll();
            });

            labelsToggle = new Toggle("Labels") { style = { flexGrow = 1 } };
            labelsToggle.RegisterValueChangedCallback(evt =>
            {
                if (isRefreshingUi) return;
                PivotEditorTool.ShowAxisLabels = evt.newValue;
                SceneView.RepaintAll();
            });

            guideRow.Add(snapDotsToggle);
            guideRow.Add(wireframeToggle);
            guideRow.Add(labelsToggle);
            manipulationCard.Add(guideRow);

            // Precision transform fields
            precisionFieldsContainer = new VisualElement();
            worldPosField = new Vector3Field("World Position")
            {
                tooltip = "Exact world-space position of the pivot."
            };
            worldPosField.RegisterValueChangedCallback(evt =>
            {
                if (isRefreshingUi) return;
                var markers = PivotWrapperUtility.GetSelectedTopLevelMarkers();
                if (markers.Count == 1)
                {
                    PivotWrapperUtility.SetPivotWorldPositionWithUndo(markers[0], evt.newValue);
                    SceneView.RepaintAll();
                }
            });

            offsetField = new Vector3Field("Offset from Origin")
            {
                tooltip = "Pivot offset relative to the object's original local origin (in the selected Local/World space)."
            };
            offsetField.RegisterValueChangedCallback(evt =>
            {
                if (isRefreshingUi) return;
                var markers = PivotWrapperUtility.GetSelectedTopLevelMarkers();
                if (markers.Count == 1)
                {
                    PivotWrapperUtility.SetPivotOffsetFromContentWithUndo(markers[0], evt.newValue, PivotEditorTool.Space);
                    SceneView.RepaintAll();
                }
            });

            rotationField = new Vector3Field("Rotation (Euler)")
            {
                tooltip = "Wrapper rotation in Local or World space."
            };
            rotationField.RegisterValueChangedCallback(evt =>
            {
                if (isRefreshingUi) return;
                var markers = PivotWrapperUtility.GetSelectedTopLevelMarkers();
                if (markers.Count == 1)
                {
                    var q = Quaternion.Euler(evt.newValue);
                    if (PivotEditorTool.ReorientAxesOnly)
                        PivotWrapperUtility.ReorientPivotAxesWithUndo(markers[0], q, PivotEditorTool.Space);
                    else
                        PivotWrapperUtility.SetPivotRotationWithUndo(markers[0], q, PivotEditorTool.Space);
                    SceneView.RepaintAll();
                }
            });

            precisionFieldsContainer.Add(worldPosField);
            precisionFieldsContainer.Add(offsetField);
            precisionFieldsContainer.Add(rotationField);

            // Incremental rotation step row
            var stepRow = CreateRow();
            stepRow.style.marginTop = 4;
            stepRow.style.alignItems = Align.Center;
            rotateAxisDropdown = new DropdownField(new List<string> { "X", "Y", "Z" }, 1)
            {
                tooltip = "Axis for incremental rotation steps."
            };
            rotateAxisDropdown.style.width = 48;
            stepRow.Add(new Label("Step:") { style = { fontSize = 11, marginRight = 4 } });
            stepRow.Add(rotateAxisDropdown);
            stepRow.Add(CreateStepButton(-90f));
            stepRow.Add(CreateStepButton(-45f));
            stepRow.Add(CreateStepButton(45f));
            stepRow.Add(CreateStepButton(90f));
            precisionFieldsContainer.Add(stepRow);

            manipulationCard.Add(precisionFieldsContainer);

            multiSelectPrecisionHint = new Label("Select a single Pivot Handle to edit numeric position/rotation fields.")
            {
                style = { fontSize = 11, opacity = 0.75f, whiteSpace = WhiteSpace.Normal, marginTop = 4 }
            };
            manipulationCard.Add(multiSelectPrecisionHint);

            // Reset controls
            var resetRow = CreateRow();
            resetRow.style.marginTop = 6;
            var resetPosBtn = new Button(() =>
            {
                foreach (var m in PivotWrapperUtility.GetSelectedTopLevelMarkers())
                    PivotWrapperUtility.ResetPivotPositionWithUndo(m);
                RefreshUI();
                SceneView.RepaintAll();
            })
            {
                text = "Reset Position",
                tooltip = "Move the pivot back to the object's original origin."
            };
            resetPosBtn.style.flexGrow = 1;

            var resetAxesBtn = new Button(() =>
            {
                foreach (var m in PivotWrapperUtility.GetSelectedTopLevelMarkers())
                    PivotWrapperUtility.ResetPivotAxesToContentWithUndo(m);
                RefreshUI();
                SceneView.RepaintAll();
            })
            {
                text = "Reset Axes",
                tooltip = "Align the pivot axes back to the object's local orientation."
            };
            resetAxesBtn.style.flexGrow = 1;

            resetRow.Add(resetPosBtn);
            resetRow.Add(resetAxesBtn);
            manipulationCard.Add(resetRow);

            parent.Add(manipulationCard);
        }

        private void BuildBoundsSnapSection(VisualElement parent)
        {
            boundsSnapCard = CreateCard();
            boundsSnapCard.Add(CreateSectionTitle("Bounds Snap"));

            var row1 = CreateRow();
            row1.Add(CreateSnapButton("Center", Vector3.zero, "Snap pivot to bounds center."));
            row1.Add(CreateSnapButton("Bottom", Vector3.down, "Snap pivot to bottom center of bounds."));
            row1.Add(CreateSnapButton("Top", Vector3.up, "Snap pivot to top center of bounds."));
            boundsSnapCard.Add(row1);

            var row2 = CreateRow();
            row2.style.marginTop = 3;
            row2.Add(CreateSnapButton("Left", Vector3.left, "Snap pivot to left (-X) face center."));
            row2.Add(CreateSnapButton("Right", Vector3.right, "Snap pivot to right (+X) face center."));
            row2.Add(CreateSnapButton("Front", Vector3.forward, "Snap pivot to front (+Z) face center."));
            row2.Add(CreateSnapButton("Back", Vector3.back, "Snap pivot to back (-Z) face center."));
            boundsSnapCard.Add(row2);

            var row3 = CreateRow();
            row3.style.marginTop = 4;
            var worldOriginBtn = new Button(() =>
            {
                foreach (var m in PivotWrapperUtility.GetSelectedTopLevelMarkers())
                    PivotWrapperUtility.SetPivotWorldPositionWithUndo(m, Vector3.zero, "Snap Pivot to World Origin");
                RefreshUI();
                SceneView.RepaintAll();
            })
            {
                text = "World Origin (0,0,0)",
                tooltip = "Move pivot to world coordinates (0, 0, 0) while keeping the object in place."
            };
            worldOriginBtn.style.flexGrow = 1;

            var resetAllBtn = new Button(() =>
            {
                foreach (var m in PivotWrapperUtility.GetSelectedTopLevelMarkers())
                    PivotWrapperUtility.ResetPivotWithUndo(m);
                RefreshUI();
                SceneView.RepaintAll();
            })
            {
                text = "Reset Pivot",
                tooltip = "Reset pivot position and axes back to the object's original origin."
            };
            resetAllBtn.style.flexGrow = 1;

            row3.Add(worldOriginBtn);
            row3.Add(resetAllBtn);
            boundsSnapCard.Add(row3);

            parent.Add(boundsSnapCard);
        }

        private void BuildFinishSection(VisualElement parent)
        {
            finishCard = CreateCard();
            finishCard.Add(CreateSectionTitle("Finish Editing"));

            keepPivotBtn = new Button(() => FinalizeHandles(PivotWrapperUtility.GetSelectedTopLevelMarkers()))
            {
                text = "Keep Pivot (Finalize & Remove Marker)",
                tooltip = "Keep the wrapper as a clean parent pivot GameObject and remove the PivotRootMarker component."
            };
            keepPivotBtn.style.height = 26;
            keepPivotBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            finishCard.Add(keepPivotBtn);

            bakeMeshBtn = new Button(() =>
            {
                var markers = PivotWrapperUtility.GetSelectedTopLevelMarkers();
                if (markers.Count == 1)
                    BakeToNewMesh(markers[0]);
            })
            {
                text = "Bake Pivot into New Mesh Asset...",
                tooltip = "Create a new .asset mesh with the pivot baked into its vertices, keeping the source mesh intact."
            };
            bakeMeshBtn.style.height = 23;
            bakeMeshBtn.style.marginTop = 4;
            finishCard.Add(bakeMeshBtn);

            revertBtn = new Button(() =>
            {
                var markers = PivotWrapperUtility.GetSelectedTopLevelMarkers();
                if (markers.Count == 0)
                    return;

                if (EditorUtility.DisplayDialog(
                    "Revert Pivot Handle(s)",
                    $"Revert {markers.Count} pivot handle(s) and restore the original hierarchy?",
                    "Revert",
                    "Cancel"))
                {
                    RemoveHandles(markers);
                }
            })
            {
                text = "Revert & Remove Handle(s)",
                tooltip = "Restore the original hierarchy and discard the pivot wrapper."
            };
            revertBtn.style.height = 23;
            revertBtn.style.marginTop = 4;
            finishCard.Add(revertBtn);

            parent.Add(finishCard);
        }

        private void BuildActiveHandlesSection(VisualElement parent)
        {
            var card = CreateCard();
            var headerRow = CreateRow();
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.alignItems = Align.Center;

            activeHandlesFoldout = new Foldout { text = "Active Handles in Scene (0)", value = true };
            activeHandlesFoldout.style.flexGrow = 1;

            var refreshBtn = new Button(RefreshUI)
            {
                text = "Refresh",
                tooltip = "Refresh the list of active pivot handles in loaded scenes."
            };
            refreshBtn.style.height = 19;
            refreshBtn.style.fontSize = 11;

            headerRow.Add(activeHandlesFoldout);
            headerRow.Add(refreshBtn);
            card.Add(headerRow);

            activeHandlesList = new VisualElement();
            activeHandlesFoldout.Add(activeHandlesList);

            parent.Add(card);
        }

        private void RefreshUI()
        {
            if (rootScroll == null)
                return;

            isRefreshingUi = true;
            try
            {
                var selectedObjects = PivotWrapperUtility.GetTopLevelSelectedObjects();
                var selectionCount = selectedObjects.Count;
                var markers = PivotWrapperUtility.GetSelectedTopLevelMarkers();
                var parentMarkers = PivotWrapperUtility.GetParentMarkersOfSelection();

                var allAreHandles = selectionCount > 0 && markers.Count == selectionCount;
                var insideExistingHandle = !allAreHandles && parentMarkers.Count > 0;
                var isToolActive = ToolManager.activeToolType == typeof(PivotEditorTool);

                UpdateStatusHeader(selectedObjects, markers, allAreHandles, insideExistingHandle, isToolActive);

                childDetectedCard.style.display = insideExistingHandle ? DisplayStyle.Flex : DisplayStyle.None;
                setupCard.style.display = (!allAreHandles && !insideExistingHandle) ? DisplayStyle.Flex : DisplayStyle.None;
                manipulationCard.style.display = allAreHandles ? DisplayStyle.Flex : DisplayStyle.None;
                boundsSnapCard.style.display = allAreHandles ? DisplayStyle.Flex : DisplayStyle.None;
                finishCard.style.display = allAreHandles ? DisplayStyle.Flex : DisplayStyle.None;

                if (!allAreHandles && !insideExistingHandle)
                {
                    var canCreateAny = false;
                    string firstBlockReason = null;
                    foreach (var obj in selectedObjects)
                    {
                        if (PivotWrapperUtility.CanEdit(obj, out var reason))
                            canCreateAny = true;
                        else if (firstBlockReason == null)
                            firstBlockReason = reason;
                    }

                    createBtn.SetEnabled(canCreateAny);
                    createCenterBtn.SetEnabled(canCreateAny);
                    createBottomBtn.SetEnabled(canCreateAny);

                    if (selectionCount > 0 && !canCreateAny && !string.IsNullOrEmpty(firstBlockReason))
                    {
                        warningBox.text = firstBlockReason;
                        warningBox.style.display = DisplayStyle.Flex;
                    }
                    else
                    {
                        warningBox.style.display = DisplayStyle.None;
                    }
                }
                else if (allAreHandles)
                {
                    UpdateManipulationControls(markers, isToolActive);
                    UpdateFinishControls(markers);
                    UpdateContextualWarnings(markers);
                }
                else
                {
                    warningBox.style.display = DisplayStyle.None;
                }

                RefreshActiveHandlesList();
            }
            finally
            {
                isRefreshingUi = false;
            }
        }

        private void UpdateStatusHeader(
            List<GameObject> selectedObjects,
            List<PivotRootMarker> markers,
            bool allAreHandles,
            bool insideExistingHandle,
            bool isToolActive)
        {
            if (allAreHandles)
            {
                statusBadge.text = markers.Count == 1
                    ? (isToolActive ? "● Active Pivot Handle (Scene Tool On)" : "● Active Pivot Handle")
                    : $"● {markers.Count} Active Pivot Handles";
                statusBadge.style.backgroundColor = new Color(0.18f, 0.45f, 0.28f, 0.45f);
                statusBadge.style.color = new Color(0.55f, 0.95f, 0.65f);

                selectionInfoLabel.text = markers.Count == 1 && markers[0].ContentRoot != null
                    ? $"Target: {markers[0].ContentRoot.name}"
                    : $"Targets: {markers.Count} handles";

                if (markers.Count == 1 && markers[0].ContentRoot != null &&
                    PivotWrapperUtility.TryGetBoundsInfo(markers[0].ContentRoot.gameObject, out var info))
                {
                    boundsSourceLabel.text = $"Bounds: {info.Source}";
                }
                else
                {
                    boundsSourceLabel.text = markers.Count > 1 ? "Bounds: Multi" : "Bounds: None";
                }
            }
            else if (insideExistingHandle)
            {
                statusBadge.text = "▲ Child of Pivot Handle Selected";
                statusBadge.style.backgroundColor = new Color(0.55f, 0.38f, 0.12f, 0.45f);
                statusBadge.style.color = new Color(1f, 0.8f, 0.35f);
                selectionInfoLabel.text = $"Selected: {selectedObjects[0].name}";
                boundsSourceLabel.text = "Bounds: —";
            }
            else if (selectedObjects.Count > 0)
            {
                statusBadge.text = $"◆ Ready to Wrap ({selectedObjects.Count} selected)";
                statusBadge.style.backgroundColor = new Color(0.16f, 0.36f, 0.55f, 0.45f);
                statusBadge.style.color = new Color(0.55f, 0.85f, 1f);
                selectionInfoLabel.text = selectedObjects.Count == 1
                    ? $"Selected: {selectedObjects[0].name}"
                    : $"Selected: {selectedObjects.Count} objects";

                if (selectedObjects.Count == 1 && PivotWrapperUtility.TryGetBoundsInfo(selectedObjects[0], out var info))
                    boundsSourceLabel.text = $"Bounds: {info.Source}";
                else
                    boundsSourceLabel.text = "Bounds: —";
            }
            else
            {
                statusBadge.text = "○ No Scene Object Selected";
                statusBadge.style.backgroundColor = new Color(0.3f, 0.3f, 0.3f, 0.35f);
                statusBadge.style.color = new Color(0.75f, 0.75f, 0.75f);
                selectionInfoLabel.text = "Selection: None";
                boundsSourceLabel.text = "Bounds: —";
            }
        }

        private void UpdateManipulationControls(List<PivotRootMarker> markers, bool isToolActive)
        {
            activateToolBtn.style.display = isToolActive ? DisplayStyle.None : DisplayStyle.Flex;

            var isMove = PivotEditorTool.HandleMode == PivotHandleMode.Move;
            StyleToggleButton(moveModeBtn, isMove);
            StyleToggleButton(rotateModeBtn, !isMove);

            var isLocal = PivotEditorTool.Space == PivotSpace.Local;
            StyleToggleButton(localSpaceBtn, isLocal);
            StyleToggleButton(worldSpaceBtn, !isLocal);

            reorientAxesToggle.style.display = isMove ? DisplayStyle.None : DisplayStyle.Flex;
            reorientAxesToggle.SetValueWithoutNotify(PivotEditorTool.ReorientAxesOnly);
            snapDotsToggle.SetValueWithoutNotify(PivotEditorTool.ShowBoundsSnapDots);
            wireframeToggle.SetValueWithoutNotify(PivotEditorTool.ShowBoundsWireframe);
            labelsToggle.SetValueWithoutNotify(PivotEditorTool.ShowAxisLabels);

            var single = markers.Count == 1 && markers[0] != null && markers[0].ContentRoot != null;
            precisionFieldsContainer.style.display = single ? DisplayStyle.Flex : DisplayStyle.None;
            multiSelectPrecisionHint.style.display = single ? DisplayStyle.None : DisplayStyle.Flex;

            if (single)
            {
                var marker = markers[0];
                worldPosField.SetValueWithoutNotify(marker.transform.position);

                var offset = isLocal
                    ? marker.transform.InverseTransformVector(marker.transform.position - marker.ContentRoot.position)
                    : marker.transform.position - marker.ContentRoot.position;
                offsetField.SetValueWithoutNotify(offset);

                var euler = isLocal ? marker.transform.localEulerAngles : marker.transform.eulerAngles;
                rotationField.SetValueWithoutNotify(euler);
            }
        }

        private void UpdateFinishControls(List<PivotRootMarker> markers)
        {
            var canBake = markers.Count == 1 &&
                          markers[0] != null &&
                          markers[0].ContentRoot != null &&
                          markers[0].ContentRoot.TryGetComponent<MeshFilter>(out var mf) &&
                          mf.sharedMesh != null;

            bakeMeshBtn.SetEnabled(canBake);
            bakeMeshBtn.tooltip = canBake
                ? "Create a new .asset mesh with the pivot baked into its vertices."
                : "Requires a single Pivot Handle whose content has a MeshFilter with a valid mesh.";
        }

        private void UpdateContextualWarnings(List<PivotRootMarker> markers)
        {
            foreach (var marker in markers)
            {
                if (marker != null && PivotWrapperUtility.HasNonUniformParentScale(marker.transform))
                {
                    warningBox.text = "A parent object has non-uniform scale. Rotating under a non-uniformly scaled parent may introduce shear in Unity transforms.";
                    warningBox.style.display = DisplayStyle.Flex;
                    return;
                }
            }

            warningBox.style.display = DisplayStyle.None;
        }

        private void RefreshActiveHandlesList()
        {
            activeHandlesList.Clear();
            var allMarkers = PivotWrapperUtility.FindAllMarkersInLoadedScenes();
            activeHandlesFoldout.text = $"Active Handles in Scene ({allMarkers.Count})";

            if (allMarkers.Count == 0)
            {
                activeHandlesList.Add(new Label("No active pivot handles in loaded scenes.")
                {
                    style = { fontSize = 11, opacity = 0.7f, marginTop = 2 }
                });
                return;
            }

            foreach (var marker in allMarkers)
            {
                if (marker == null)
                    continue;

                var row = CreateRow();
                row.style.alignItems = Align.Center;
                row.style.marginTop = 2;

                var isValid = marker.ContentRoot != null && marker.ContentRoot.parent == marker.transform;
                var nameLabel = new Label(isValid ? marker.name : $"{marker.name} (Damaged)")
                {
                    style =
                    {
                        flexGrow = 1,
                        fontSize = 11,
                        overflow = Overflow.Hidden,
                        textOverflow = TextOverflow.Ellipsis,
                        color = isValid ? StyleKeyword.Null : new Color(1f, 0.55f, 0.45f)
                    }
                };
                row.Add(nameLabel);

                var selBtn = new Button(() =>
                {
                    Selection.activeGameObject = marker.gameObject;
                    ActivateTool();
                    RefreshUI();
                }) { text = "Select", tooltip = "Select handle" };
                selBtn.style.height = 18;
                selBtn.style.fontSize = 10;

                var pingBtn = new Button(() => EditorGUIUtility.PingObject(marker.gameObject))
                {
                    text = "Ping",
                    tooltip = "Ping handle in Hierarchy"
                };
                pingBtn.style.height = 18;
                pingBtn.style.fontSize = 10;

                var focusBtn = new Button(() =>
                {
                    Selection.activeGameObject = marker.gameObject;
                    if (SceneView.lastActiveSceneView != null)
                        SceneView.lastActiveSceneView.FrameSelected();
                }) { text = "Focus", tooltip = "Focus SceneView on handle" };
                focusBtn.style.height = 18;
                focusBtn.style.fontSize = 10;

                var revBtn = new Button(() => RemoveHandles(new[] { marker }))
                {
                    text = "Revert",
                    tooltip = "Restore original hierarchy"
                };
                revBtn.style.height = 18;
                revBtn.style.fontSize = 10;

                row.Add(selBtn);
                row.Add(pingBtn);
                row.Add(focusBtn);
                row.Add(revBtn);
                activeHandlesList.Add(row);
            }
        }

        private Button CreateStepButton(float angle)
        {
            var label = angle > 0 ? $"+{angle:0}°" : $"{angle:0}°";
            var btn = new Button(() =>
            {
                var axisIdx = rotateAxisDropdown != null ? rotateAxisDropdown.index : 1;
                var euler = axisIdx switch
                {
                    0 => new Vector3(angle, 0f, 0f),
                    1 => new Vector3(0f, angle, 0f),
                    _ => new Vector3(0f, 0f, angle)
                };

                foreach (var m in PivotWrapperUtility.GetSelectedTopLevelMarkers())
                {
                    if (PivotEditorTool.ReorientAxesOnly)
                    {
                        var q = PivotEditorTool.Space == PivotSpace.Local
                            ? m.transform.localRotation * Quaternion.Euler(euler)
                            : Quaternion.Euler(euler) * m.transform.rotation;
                        PivotWrapperUtility.ReorientPivotAxesWithUndo(m, q, PivotEditorTool.Space);
                    }
                    else
                    {
                        PivotWrapperUtility.RotateAroundPivotWithUndo(m, euler, PivotEditorTool.Space);
                    }
                }

                RefreshUI();
                SceneView.RepaintAll();
            })
            {
                text = label,
                tooltip = $"Rotate {label} around the selected axis."
            };
            btn.style.flexGrow = 1;
            btn.style.height = 20;
            btn.style.fontSize = 10;
            return btn;
        }

        private Button CreateSnapButton(string text, Vector3 normalizedOffset, string tooltip)
        {
            var btn = new Button(() =>
            {
                var markers = PivotWrapperUtility.GetSelectedTopLevelMarkers();
                var anyFailed = false;
                foreach (var m in markers)
                {
                    if (!PivotWrapperUtility.SnapPivotToBoundsNormalized(m, normalizedOffset, PivotEditorTool.Space, $"Snap Pivot to {text}"))
                        anyFailed = true;
                }

                if (anyFailed)
                    ShowStatusMessage("One or more objects have no Renderer or Collider bounds to snap to.", HelpBoxMessageType.Info);
                else
                    ClearStatusMessage();

                RefreshUI();
                SceneView.RepaintAll();
            })
            {
                text = text,
                tooltip = tooltip
            };
            btn.style.flexGrow = 1;
            btn.style.height = 22;
            return btn;
        }

        private void SetMode(PivotHandleMode mode)
        {
            PivotEditorTool.HandleMode = mode;
            RefreshUI();
            SceneView.RepaintAll();
        }

        private void SetSpace(PivotSpace space)
        {
            PivotEditorTool.Space = space;
            RefreshUI();
            SceneView.RepaintAll();
        }

        private void CreateHandles(Vector3? snapNormalizedOffset)
        {
            var selectedObjects = PivotWrapperUtility.GetTopLevelSelectedObjects();
            if (selectedObjects.Count == 0)
            {
                ShowStatusMessage("Select one or more GameObjects in the Hierarchy.", HelpBoxMessageType.Warning);
                return;
            }

            var wrappers = new List<GameObject>();
            var failures = new List<string>();
            foreach (var selected in selectedObjects)
            {
                if (!PivotWrapperUtility.TryCreateWrapper(selected, out var marker, out var error))
                {
                    failures.Add($"{selected.name}: {error}");
                    continue;
                }

                if (snapNormalizedOffset.HasValue)
                    PivotWrapperUtility.SnapPivotToBoundsNormalized(marker, snapNormalizedOffset.Value, PivotEditorTool.Space, "Snap Pivot to Bounds");

                wrappers.Add(marker.gameObject);
            }

            if (wrappers.Count > 0)
            {
                Selection.objects = wrappers.ToArray();
                ActivateTool();
            }

            if (failures.Count > 0)
                ShowStatusMessage(string.Join("\n", failures), HelpBoxMessageType.Warning);
            else
                ClearStatusMessage();

            RefreshUI();
            SceneView.RepaintAll();
        }

        private void FinalizeHandles(IReadOnlyList<PivotRootMarker> markers)
        {
            var failures = new List<string>();
            var finalized = new List<GameObject>();

            foreach (var marker in markers)
            {
                if (!PivotWrapperUtility.TryFinalizeWrapper(marker, out var go, out var error))
                {
                    failures.Add(error);
                    continue;
                }

                if (go != null)
                    finalized.Add(go);
            }

            if (finalized.Count > 0)
                Selection.objects = finalized.ToArray();

            if (failures.Count > 0)
                ShowStatusMessage(string.Join("\n", failures), HelpBoxMessageType.Warning);
            else
                ClearStatusMessage();

            RefreshUI();
            SceneView.RepaintAll();
        }

        private void BakeToNewMesh(PivotRootMarker marker)
        {
            var bakedMesh = PivotWrapperUtility.CreateBakedMeshCopy(marker, out var error);
            if (bakedMesh == null)
            {
                ShowStatusMessage(error, HelpBoxMessageType.Error);
                return;
            }

            var defaultName = bakedMesh.name;
            var path = EditorUtility.SaveFilePanelInProject(
                "Save Baked Mesh",
                defaultName,
                "asset",
                "Choose a location to save the mesh with the new pivot baked in.");

            if (string.IsNullOrEmpty(path))
            {
                DestroyImmediate(bakedMesh);
                return;
            }

            AssetDatabase.CreateAsset(bakedMesh, path);
            AssetDatabase.SaveAssets();

            var contentGo = marker.ContentRoot != null ? marker.ContentRoot.gameObject : null;
            if (!PivotWrapperUtility.ApplyBakedMeshAndRestore(marker, bakedMesh, out error))
            {
                ShowStatusMessage(error, HelpBoxMessageType.Error);
                return;
            }

            if (contentGo != null)
                Selection.activeGameObject = contentGo;

            ShowStatusMessage($"Baked pivot into '{path}' and restored hierarchy.", HelpBoxMessageType.Info);
            RefreshUI();
            SceneView.RepaintAll();
        }

        private void RemoveHandles(IReadOnlyList<PivotRootMarker> markers)
        {
            var failures = new List<string>();
            var restored = new List<GameObject>();
            foreach (var marker in markers)
            {
                var content = marker != null ? marker.ContentRoot : null;
                var contentObject = content != null ? content.gameObject : null;
                if (!PivotWrapperUtility.TryRestoreWrapper(marker, out var error))
                {
                    failures.Add(error);
                    continue;
                }

                if (contentObject != null)
                    restored.Add(contentObject);
            }

            if (restored.Count > 0)
                Selection.objects = restored.ToArray();

            if (failures.Count > 0)
                ShowStatusMessage(string.Join("\n", failures), HelpBoxMessageType.Warning);
            else
                ClearStatusMessage();

            RefreshUI();
            SceneView.RepaintAll();
        }

        private void ShowStatusMessage(string message, HelpBoxMessageType type)
        {
            if (statusMessageBox == null) return;
            statusMessageBox.text = message;
            statusMessageBox.messageType = type;
            statusMessageBox.style.display = DisplayStyle.Flex;
        }

        private void ClearStatusMessage()
        {
            if (statusMessageBox == null) return;
            statusMessageBox.style.display = DisplayStyle.None;
        }

        private static void ActivateTool()
        {
            ToolManager.SetActiveTool<PivotEditorTool>();
        }

        private static VisualElement CreateCard()
        {
            var box = new VisualElement();
            box.style.marginTop = 5;
            box.style.paddingLeft = 8;
            box.style.paddingRight = 8;
            box.style.paddingTop = 7;
            box.style.paddingBottom = 7;
            box.style.borderTopLeftRadius = 5;
            box.style.borderTopRightRadius = 5;
            box.style.borderBottomLeftRadius = 5;
            box.style.borderBottomRightRadius = 5;
            box.style.borderLeftWidth = 1;
            box.style.borderRightWidth = 1;
            box.style.borderTopWidth = 1;
            box.style.borderBottomWidth = 1;
            var border = EditorGUIUtility.isProSkin ? new Color(0.16f, 0.16f, 0.16f) : new Color(0.72f, 0.72f, 0.72f);
            var bg = EditorGUIUtility.isProSkin ? new Color(0.24f, 0.24f, 0.24f, 0.65f) : new Color(0.88f, 0.88f, 0.88f, 0.65f);
            box.style.borderLeftColor = border;
            box.style.borderRightColor = border;
            box.style.borderTopColor = border;
            box.style.borderBottomColor = border;
            box.style.backgroundColor = bg;
            return box;
        }

        private static VisualElement CreateRow()
        {
            return new VisualElement { style = { flexDirection = FlexDirection.Row } };
        }

        private static Label CreateSectionTitle(string text)
        {
            return new Label(text)
            {
                style =
                {
                    fontSize = 11,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    marginBottom = 4
                }
            };
        }

        private static void StyleToggleButton(Button btn, bool active)
        {
            if (active)
            {
                btn.style.backgroundColor = new Color(0.22f, 0.48f, 0.76f, 0.85f);
                btn.style.color = Color.white;
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            }
            else
            {
                btn.style.backgroundColor = StyleKeyword.Null;
                btn.style.color = StyleKeyword.Null;
                btn.style.unityFontStyleAndWeight = FontStyle.Normal;
            }
        }
    }
}
