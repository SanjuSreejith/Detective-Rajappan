using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Main EditorWindow shell for Rajappan Room Studio (v0.1).
    /// Provides RoomDefinition asset management, dimension/structure editing,
    /// Undo-safe serialization, and live validation feedback.
    /// </summary>
    public sealed class RajappanRoomStudioWindow : EditorWindow
    {
        private const string DefaultDataFolder = "Assets/RajappanRoomStudio/Data";

        [SerializeField] private RoomDefinition activeRoom;
        [SerializeField] private HouseDefinition activeHouse;
        [SerializeField] private RRSStudioSection activeSection = RRSStudioSection.Overview;

        private SerializedObject serializedRoom;

        private ObjectField roomAssetField;
        private Button saveButton;
        private Button headerSaveButton;
        private Label headerRoomBadge;
        private VisualElement editorBody;
        private VisualElement emptyStateBox;
        private VisualElement openingsWrapper;
        private VisualElement openingsEmptyBox;
        private VisualElement furnitureWrapper;
        private VisualElement furnitureEmptyBox;
        private VisualElement detailsWrapper;
        private VisualElement detailsEmptyBox;
        private VisualElement floorWrapper;
        private VisualElement floorEmptyBox;
        private VisualElement ceilingWrapper;
        private VisualElement ceilingEmptyBox;
        private VisualElement wallSurfacesWrapper;
        private VisualElement wallSurfacesEmptyBox;
        private VisualElement lightingWrapper;
        private VisualElement lightingEmptyBox;

        private readonly ScrollView[] sectionContainers = new ScrollView[15];
        private readonly Button[] navButtons = new Button[15];
        private RRSOverviewPanel overviewPanel;

        public RRSStudioSection ActiveSection => activeSection;
        public RoomDefinition ActiveRoom => activeRoom;
        public HouseDefinition ActiveHouse => activeHouse;

        private TextField roomIdField;
        private TextField roomNameField;
        private EnumField roomTypeField;

        private FloatField widthField;
        private FloatField lengthField;
        private FloatField wallHeightField;
        private FloatField wallThicknessField;
        private FloatField floorThicknessField;

        private Toggle generateCeilingToggle;
        private Toggle generateAsMeshCraftToggle;
        private ObjectField floorMaterialField;
        private ObjectField wallMaterialField;
        private ObjectField ceilingMaterialField;

        private Label validationSummaryLabel;
        private VisualElement validationListContainer;

        private Button createSceneRoomButton;
        private Button selectSceneRoomButton;
        private Label sceneStatusLabel;
        private HelpBox sceneFeedbackBox;

        private Button generateShellButton;
        private Button generateFloorButton;
        private Button generateWallsButton;
        private Button generateCeilingButton;
        private HelpBox geometryFeedbackBox;

        private RRSOpeningsPanel openingsPanel;
        private RRSSceneViewOpeningOverlay sceneViewOpeningOverlay;
        private RRSFurniturePanel furniturePanel;
        private RRSSceneViewFurnitureOverlay sceneViewFurnitureOverlay;
        private RRSLayoutValidationPanel layoutValidationPanel;
        private RRSSceneViewValidationOverlay sceneViewValidationOverlay;
        private RRSMultiRoomPanel multiRoomPanel;
        private RRSSceneViewLayoutOverlay sceneViewLayoutOverlay;
        private RRSConnectionsPanel connectionsPanel;
        private RRSWallEditorPanel wallEditorPanel;
        private RRSSceneViewWallOverlay sceneViewWallOverlay;
        private RRSArchitecturalDetailsPanel detailsPanel;
        private RRSSceneViewDetailsOverlay sceneViewDetailsOverlay;
        private RRSFloorSurfacePanel floorSurfacePanel;
        private RRSSceneViewFloorOverlay sceneViewFloorOverlay;
        private RRSCeilingDesignPanel ceilingDesignPanel;
        private RRSSceneViewCeilingOverlay sceneViewCeilingOverlay;
        private RRSWallSurfacesPanel wallSurfacesPanel;
        private RRSSceneViewWallSurfaceOverlay sceneViewWallSurfaceOverlay;
        private RRSMaterialLibraryPanel materialLibraryPanel;
        private RRSLightingPanel lightingPanel;
        private RRSSceneViewLightingOverlay sceneViewLightingOverlay;
        private RRSSceneViewToolCoordinator toolCoordinator;
        private RRSSceneViewToolbarOverlay sceneViewToolbarOverlay;
        private Label headerToolBadge;
        private RRSHousePanel housePanel;
        private RRSExportPanel exportPanel;
        private RRSArchitecturalToolsPanel archToolsPanel;
        private RRSSceneViewMeshCutOverlay sceneViewMeshCutOverlay;

        public RRSSceneViewToolCoordinator ToolCoordinator => toolCoordinator;

        [MenuItem("Tools/Rajappan Room Studio/Open Studio")]
        public static void OpenStudio()
        {
            var window = GetWindow<RajappanRoomStudioWindow>("Rajappan Room Studio");
            window.minSize = new Vector2(420f, 560f);
            window.Show();
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += HandleUndoRedo;
            EditorApplication.hierarchyChanged += HandleHierarchyChanged;
            Selection.selectionChanged += HandleSelectionChanged;
            EnsureSceneViewOverlays();
            sceneViewOpeningOverlay.Register();
            sceneViewToolbarOverlay.Register();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= HandleUndoRedo;
            EditorApplication.hierarchyChanged -= HandleHierarchyChanged;
            Selection.selectionChanged -= HandleSelectionChanged;
            toolCoordinator?.DeactivateAllTools();
            toolCoordinator?.RestoreAllRooms();
            sceneViewToolbarOverlay?.Unregister();
            sceneViewOpeningOverlay?.Unregister();
            sceneViewFurnitureOverlay?.CancelPlacement(notify: false);
            sceneViewValidationOverlay?.Unregister();
            sceneViewLayoutOverlay?.Unregister();
            sceneViewWallOverlay?.Unregister();
            sceneViewDetailsOverlay?.Unregister();
            sceneViewFloorOverlay?.Unregister();
            sceneViewCeilingOverlay?.Unregister();
            sceneViewWallSurfaceOverlay?.Unregister();
            sceneViewLightingOverlay?.Unregister();
            sceneViewMeshCutOverlay?.Unregister();
        }

        private void EnsureSceneViewOverlays()
        {
            if (sceneViewOpeningOverlay == null)
            {
                sceneViewOpeningOverlay = new RRSSceneViewOpeningOverlay(
                    openingId =>
                    {
                        openingsPanel?.SelectOpening(openingId);
                        Repaint();
                    },
                    () =>
                    {
                        openingsPanel?.Refresh();
                        RefreshValidation();
                        Repaint();
                    });
            }

            if (sceneViewFurnitureOverlay == null)
            {
                sceneViewFurnitureOverlay = new RRSSceneViewFurnitureOverlay(
                    result =>
                    {
                        furniturePanel?.ShowResultFeedback(result);
                        furniturePanel?.RefreshState();
                        Repaint();
                    },
                    () =>
                    {
                        furniturePanel?.RefreshState();
                        Repaint();
                    });
            }

            if (sceneViewValidationOverlay == null)
            {
                sceneViewValidationOverlay = new RRSSceneViewValidationOverlay();
            }

            if (sceneViewLayoutOverlay == null)
            {
                sceneViewLayoutOverlay = new RRSSceneViewLayoutOverlay(
                    roomRoot =>
                    {
                        if (roomRoot != null && roomRoot.RoomDefinition != null)
                        {
                            LoadRoom(roomRoot.RoomDefinition, flushPrevious: true);
                        }

                        multiRoomPanel?.RefreshLayoutState();
                        Repaint();
                    },
                    () =>
                    {
                        multiRoomPanel?.RefreshLayoutState();
                        Repaint();
                    });
            }

            if (sceneViewWallOverlay == null)
            {
                sceneViewWallOverlay = new RRSSceneViewWallOverlay(side =>
                {
                    wallEditorPanel?.SelectWall(side);
                    Repaint();
                });
            }

            if (sceneViewDetailsOverlay == null)
            {
                sceneViewDetailsOverlay = new RRSSceneViewDetailsOverlay(() =>
                {
                    detailsPanel?.RebuildUI();
                    RefreshValidation();
                    Repaint();
                });
            }

            if (sceneViewFloorOverlay == null)
            {
                sceneViewFloorOverlay = new RRSSceneViewFloorOverlay(() =>
                {
                    floorSurfacePanel?.RebuildUI();
                    RefreshValidation();
                    Repaint();
                });
            }

            if (sceneViewCeilingOverlay == null)
            {
                sceneViewCeilingOverlay = new RRSSceneViewCeilingOverlay(() =>
                {
                    ceilingDesignPanel?.RebuildUI();
                    RefreshValidation();
                    Repaint();
                });
            }

            if (sceneViewWallSurfaceOverlay == null)
            {
                sceneViewWallSurfaceOverlay = new RRSSceneViewWallSurfaceOverlay(() =>
                {
                    wallSurfacesPanel?.RebuildUI();
                    RefreshValidation();
                    Repaint();
                });
            }

            if (sceneViewLightingOverlay == null)
            {
                sceneViewLightingOverlay = new RRSSceneViewLightingOverlay(
                    lightId =>
                    {
                        lightingPanel?.SelectLight(lightId);
                        Repaint();
                    },
                    () =>
                    {
                        lightingPanel?.RebuildUI();
                        RefreshValidation();
                        Repaint();
                    });
            }

            if (toolCoordinator == null)
            {
                toolCoordinator = new RRSSceneViewToolCoordinator();
                toolCoordinator.ActiveToolChanged += mode =>
                {
                    if (headerToolBadge != null)
                    {
                        headerToolBadge.text = mode == RRSSceneViewToolMode.None ? "Tool: None" : $"Tool: {mode}";
                        headerToolBadge.style.color = mode == RRSSceneViewToolMode.None ? RRSUIStyles.MutedText : Color.white;
                    }

                    Repaint();
                };
            }

            toolCoordinator.LayoutOverlay = sceneViewLayoutOverlay;
            toolCoordinator.WallOverlay = sceneViewWallOverlay;
            toolCoordinator.FurnitureOverlay = sceneViewFurnitureOverlay;
            toolCoordinator.DetailsOverlay = sceneViewDetailsOverlay;
            toolCoordinator.FloorOverlay = sceneViewFloorOverlay;
            toolCoordinator.CeilingOverlay = sceneViewCeilingOverlay;
            toolCoordinator.WallSurfaceOverlay = sceneViewWallSurfaceOverlay;
            toolCoordinator.LightingOverlay = sceneViewLightingOverlay;

            if (sceneViewToolbarOverlay == null)
            {
                sceneViewToolbarOverlay = new RRSSceneViewToolbarOverlay(
                    toolCoordinator,
                    () => activeRoom,
                    Repaint);
            }
        }

        private void HandleHierarchyChanged()
        {
            RefreshSceneStatus();
            switch (activeSection)
            {
                case RRSStudioSection.Overview:
                    overviewPanel?.Refresh(activeRoom);
                    break;
                case RRSStudioSection.Furniture:
                    furniturePanel?.RefreshState();
                    break;
                case RRSStudioSection.Layout:
                    multiRoomPanel?.Refresh();
                    break;
                case RRSStudioSection.House:
                    housePanel?.Refresh();
                    break;
                case RRSStudioSection.Export:
                    exportPanel?.Refresh();
                    break;
            }
        }

        private void HandleSelectionChanged()
        {
            switch (activeSection)
            {
                case RRSStudioSection.Overview:
                    overviewPanel?.RefreshContextSelection();
                    break;
                case RRSStudioSection.Furniture:
                    furniturePanel?.RefreshState();
                    break;
                case RRSStudioSection.Layout:
                    multiRoomPanel?.RefreshLayoutState();
                    break;
                case RRSStudioSection.ArchTools:
                    archToolsPanel?.RefreshFromSelection();
                    break;
            }
        }

        private void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.Clear();
            root.style.flexDirection = FlexDirection.Column;
            root.style.flexGrow = 1f;
            root.style.backgroundColor = RRSUIStyles.WindowBg;

            root.Add(BuildHeader());

            var mainBody = new VisualElement();
            mainBody.style.flexDirection = FlexDirection.Row;
            mainBody.style.flexGrow = 1f;

            mainBody.Add(BuildSidebar());

            var contentHost = new VisualElement();
            contentHost.style.flexGrow = 1f;
            contentHost.style.paddingLeft = 10f;
            contentHost.style.paddingRight = 10f;
            contentHost.style.paddingTop = 8f;
            contentHost.style.paddingBottom = 8f;

            // 0: Overview
            ScrollView overviewView = CreateSectionScrollView();
            overviewPanel = new RRSOverviewPanel(
                CreateNewRoomAsset,
                HandleGenerateRoomShell,
                SelectSection,
                () => layoutValidationPanel?.RunValidation(),
                () => connectionsPanel?.RunAnalysis());
            overviewView.Add(overviewPanel.Build());
            sectionContainers[(int)RRSStudioSection.Overview] = overviewView;
            contentHost.Add(overviewView);

            // 1: Room
            ScrollView roomView = CreateSectionScrollView();
            roomView.Add(BuildRoomManagementPanel());
            emptyStateBox = RRSUIStyles.CreateEmptyState(
                "Select an existing RoomDefinition asset or click 'Create New Room' to configure dimensions, structure, and geometry.");
            roomView.Add(emptyStateBox);

            editorBody = new VisualElement();
            editorBody.Add(BuildDimensionsPanel());
            editorBody.Add(BuildStructurePanel());
            editorBody.Add(BuildWallEditorPanel());
            editorBody.Add(BuildSceneIntegrationPanel());
            editorBody.Add(BuildGeometryGenerationPanel());
            roomView.Add(editorBody);
            sectionContainers[(int)RRSStudioSection.Room] = roomView;
            contentHost.Add(roomView);

            // 2: Openings
            ScrollView openingsView = CreateSectionScrollView();
            openingsEmptyBox = RRSUIStyles.CreateEmptyState(
                "Select or create a RoomDefinition in Overview or Room to manage doors and windows.");
            openingsView.Add(openingsEmptyBox);
            openingsWrapper = new VisualElement();
            openingsWrapper.Add(BuildDoorPlacementPanel());
            openingsView.Add(openingsWrapper);
            sectionContainers[(int)RRSStudioSection.Openings] = openingsView;
            contentHost.Add(openingsView);

            // 3: Furniture
            ScrollView furnitureView = CreateSectionScrollView();
            furnitureEmptyBox = RRSUIStyles.CreateEmptyState(
                "Select or create a RoomDefinition in Overview or Room to place and arrange furniture.");
            furnitureView.Add(furnitureEmptyBox);
            furnitureWrapper = new VisualElement();
            furnitureWrapper.Add(BuildFurniturePlacementPanel());
            furnitureView.Add(furnitureWrapper);
            sectionContainers[(int)RRSStudioSection.Furniture] = furnitureView;
            contentHost.Add(furnitureView);

            // 4: Layout
            ScrollView layoutView = CreateSectionScrollView();
            layoutView.Add(BuildMultiRoomPanel());
            sectionContainers[(int)RRSStudioSection.Layout] = layoutView;
            contentHost.Add(layoutView);

            // 5: Analysis
            ScrollView analysisView = CreateSectionScrollView();
            analysisView.Add(BuildLayoutValidationPanel());
            analysisView.Add(BuildConnectionsPanel());
            analysisView.Add(BuildValidationPanel());
            sectionContainers[(int)RRSStudioSection.Analysis] = analysisView;
            contentHost.Add(analysisView);

            // 6: Details
            ScrollView detailsView = CreateSectionScrollView();
            detailsEmptyBox = RRSUIStyles.CreateEmptyState(
                "Select or create a RoomDefinition in Overview or Room to configure architectural details.");
            detailsView.Add(detailsEmptyBox);
            detailsWrapper = new VisualElement();
            detailsWrapper.Add(BuildDetailsPanel());
            detailsView.Add(detailsWrapper);
            sectionContainers[(int)RRSStudioSection.Details] = detailsView;
            contentHost.Add(detailsView);

            // 7: Floor
            ScrollView floorView = CreateSectionScrollView();
            floorEmptyBox = RRSUIStyles.CreateEmptyState(
                "Select or create a RoomDefinition in Overview or Room to customize floor surfaces and zones.");
            floorView.Add(floorEmptyBox);
            floorWrapper = new VisualElement();
            floorWrapper.Add(BuildFloorSurfacePanel());
            floorView.Add(floorWrapper);
            sectionContainers[(int)RRSStudioSection.Floor] = floorView;
            contentHost.Add(floorView);

            // 8: Ceiling
            ScrollView ceilingView = CreateSectionScrollView();
            ceilingEmptyBox = RRSUIStyles.CreateEmptyState(
                "Select or create a RoomDefinition in Overview or Room to customize ceiling design.");
            ceilingView.Add(ceilingEmptyBox);
            ceilingWrapper = new VisualElement();
            ceilingWrapper.Add(BuildCeilingDesignPanel());
            ceilingView.Add(ceilingWrapper);
            sectionContainers[(int)RRSStudioSection.Ceiling] = ceilingView;
            contentHost.Add(ceilingView);

            // 9: Wall Surfaces
            ScrollView wallSurfacesView = CreateSectionScrollView();
            wallSurfacesEmptyBox = RRSUIStyles.CreateEmptyState(
                "Select or create a RoomDefinition in Overview or Room to customize wall finishes and feature sections.");
            wallSurfacesView.Add(wallSurfacesEmptyBox);
            wallSurfacesWrapper = new VisualElement();
            wallSurfacesWrapper.Add(BuildWallSurfacesPanel());
            wallSurfacesView.Add(wallSurfacesWrapper);
            sectionContainers[(int)RRSStudioSection.WallSurfaces] = wallSurfacesView;
            contentHost.Add(wallSurfacesView);

            // 10: Materials
            ScrollView materialsView = CreateSectionScrollView();
            materialsView.Add(BuildMaterialsPanel());
            sectionContainers[(int)RRSStudioSection.Materials] = materialsView;
            contentHost.Add(materialsView);

            // 11: Lighting
            ScrollView lightingView = CreateSectionScrollView();
            lightingEmptyBox = RRSUIStyles.CreateEmptyState(
                "Select or create a RoomDefinition in Overview or Room to configure room lighting and presets.");
            lightingView.Add(lightingEmptyBox);
            lightingWrapper = new VisualElement();
            lightingWrapper.Add(BuildLightingPanel());
            lightingView.Add(lightingWrapper);
            sectionContainers[(int)RRSStudioSection.Lighting] = lightingView;
            contentHost.Add(lightingView);

            // 12: House
            ScrollView houseView = CreateSectionScrollView();
            houseView.Add(BuildHousePanel());
            sectionContainers[(int)RRSStudioSection.House] = houseView;
            contentHost.Add(houseView);

            // 13: Export
            ScrollView exportView = CreateSectionScrollView();
            exportView.Add(BuildExportPanel());
            sectionContainers[(int)RRSStudioSection.Export] = exportView;
            contentHost.Add(exportView);

            // 14: Architectural Tools
            ScrollView archToolsView = CreateSectionScrollView();
            archToolsView.Add(BuildArchToolsPanel());
            sectionContainers[(int)RRSStudioSection.ArchTools] = archToolsView;
            contentHost.Add(archToolsView);

            mainBody.Add(contentHost);
            root.Add(mainBody);
            root.Add(BuildFooter());

            LoadRoom(activeRoom, flushPrevious: false);
            SelectSection(activeSection);
        }

        public void SelectSection(RRSStudioSection section)
        {
            activeSection = section;
            for (int i = 0; i < sectionContainers.Length; i++)
            {
                bool isSelected = i == (int)section;
                if (sectionContainers[i] != null)
                {
                    sectionContainers[i].style.display = isSelected ? DisplayStyle.Flex : DisplayStyle.None;
                }

                if (navButtons[i] != null)
                {
                    navButtons[i].style.backgroundColor = isSelected
                        ? new Color(0.22f, 0.27f, 0.34f, 1f)
                        : Color.clear;
                    navButtons[i].style.borderLeftWidth = isSelected ? 3f : 0f;
                    navButtons[i].style.borderLeftColor = RRSUIStyles.AccentBlue;
                    navButtons[i].style.color = isSelected ? Color.white : RRSUIStyles.MutedText;
                    navButtons[i].style.unityFontStyleAndWeight = isSelected ? FontStyle.Bold : FontStyle.Normal;
                }
            }

            if (section == RRSStudioSection.Overview)
            {
                overviewPanel?.Refresh(activeRoom);
            }
            else if (section == RRSStudioSection.Furniture)
            {
                furniturePanel?.RefreshState();
            }
            else if (section == RRSStudioSection.Layout)
            {
                multiRoomPanel?.Refresh();
            }
            else if (section == RRSStudioSection.House)
            {
                housePanel?.Refresh();
            }
            else if (section == RRSStudioSection.Export)
            {
                exportPanel?.Refresh();
            }
            else if (section == RRSStudioSection.ArchTools)
            {
                archToolsPanel?.RefreshFromSelection();
                sceneViewMeshCutOverlay?.Register();
            }

            if (section != RRSStudioSection.ArchTools)
            {
                sceneViewMeshCutOverlay?.Unregister();
            }
        }

        private static ScrollView CreateSectionScrollView()
        {
            var sv = new ScrollView(ScrollViewMode.Vertical);
            sv.style.flexGrow = 1f;
            return sv;
        }

        private VisualElement BuildSidebar()
        {
            var sidebar = new VisualElement();
            sidebar.style.width = 104f;
            sidebar.style.minWidth = 96f;
            sidebar.style.backgroundColor = RRSUIStyles.SidebarBg;
            sidebar.style.borderRightWidth = 1f;
            sidebar.style.borderRightColor = RRSUIStyles.BorderColor;
            sidebar.style.paddingTop = 8f;
            sidebar.style.paddingBottom = 8f;

            string[] labels = { "Overview", "Room", "Openings", "Furniture", "Layout", "Analysis", "Details", "Floor", "Ceiling", "Wall Surfaces", "Materials", "Lighting", "House", "Export", "Arch Tools" };
            for (int i = 0; i < labels.Length; i++)
            {
                RRSStudioSection target = (RRSStudioSection)i;
                var btn = new Button(() => SelectSection(target)) { text = labels[i] };
                btn.style.height = 28f;
                btn.style.marginLeft = 4f;
                btn.style.marginRight = 4f;
                btn.style.marginBottom = 2f;
                btn.style.unityTextAlign = TextAnchor.MiddleLeft;
                btn.style.paddingLeft = 10f;
                btn.style.borderTopWidth = 0f;
                btn.style.borderRightWidth = 0f;
                btn.style.borderBottomWidth = 0f;
                btn.style.borderTopLeftRadius = 3f;
                btn.style.borderTopRightRadius = 3f;
                btn.style.borderBottomLeftRadius = 3f;
                btn.style.borderBottomRightRadius = 3f;

                navButtons[i] = btn;
                sidebar.Add(btn);
            }

            return sidebar;
        }

        private VisualElement BuildHeader()
        {
            var header = new VisualElement();
            header.style.backgroundColor = RRSUIStyles.HeaderBg;
            header.style.paddingLeft = 12f;
            header.style.paddingRight = 12f;
            header.style.paddingTop = 8f;
            header.style.paddingBottom = 8f;
            header.style.borderBottomWidth = 1f;
            header.style.borderBottomColor = RRSUIStyles.BorderColor;

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;

            var leftGroup = new VisualElement();
            leftGroup.style.flexDirection = FlexDirection.Row;
            leftGroup.style.alignItems = Align.Center;

            var title = new Label("Rajappan Room Studio");
            title.style.fontSize = 14f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = RRSUIStyles.PrimaryText;
            title.style.marginRight = 8f;
            leftGroup.Add(title);

            headerRoomBadge = RRSUIStyles.CreateBadge(
                "No Room",
                new Color(0.22f, 0.24f, 0.27f, 1f),
                RRSUIStyles.MutedText);
            headerRoomBadge.style.marginRight = 6f;
            leftGroup.Add(headerRoomBadge);

            headerToolBadge = RRSUIStyles.CreateBadge(
                "Tool: None",
                new Color(0.19f, 0.22f, 0.26f, 1f),
                RRSUIStyles.MutedText);
            leftGroup.Add(headerToolBadge);

            var rightGroup = new VisualElement();
            rightGroup.style.flexDirection = FlexDirection.Row;
            rightGroup.style.alignItems = Align.Center;

            headerSaveButton = RRSUIStyles.CreateSecondaryButton("Save", SaveActiveRoom, "Save active RoomDefinition asset");
            headerSaveButton.style.height = 20f;
            headerSaveButton.style.marginRight = 6f;
            rightGroup.Add(headerSaveButton);

            var version = RRSUIStyles.CreateBadge(
                "v0.1",
                new Color(0.20f, 0.24f, 0.29f, 1f),
                new Color(0.75f, 0.78f, 0.82f, 1f));
            rightGroup.Add(version);

            topRow.Add(leftGroup);
            topRow.Add(rightGroup);
            header.Add(topRow);
            return header;
        }

        private VisualElement BuildRoomManagementPanel()
        {
            VisualElement panel = CreateSectionPanel("Room Management");

            var actionsRow = new VisualElement();
            actionsRow.style.flexDirection = FlexDirection.Row;
            actionsRow.style.marginBottom = 6f;

            var createButton = new Button(CreateNewRoomAsset)
            {
                text = "Create New Room"
            };
            createButton.style.flexGrow = 1f;
            createButton.style.height = 24f;
            createButton.style.marginRight = 4f;

            saveButton = new Button(SaveActiveRoom)
            {
                text = "Save Asset"
            };
            saveButton.style.width = 96f;
            saveButton.style.height = 24f;

            actionsRow.Add(createButton);
            actionsRow.Add(saveButton);
            panel.Add(actionsRow);

            roomAssetField = new ObjectField("Room Asset")
            {
                objectType = typeof(RoomDefinition),
                allowSceneObjects = false,
                value = activeRoom
            };
            roomAssetField.RegisterValueChangedCallback(evt =>
            {
                LoadRoom(evt.newValue as RoomDefinition, flushPrevious: true);
            });
            panel.Add(roomAssetField);

            roomIdField = new TextField("Room ID")
            {
                isReadOnly = true,
                bindingPath = "roomId"
            };
            roomIdField.SetEnabled(false);
            roomIdField.style.marginTop = 4f;
            panel.Add(roomIdField);

            roomNameField = new TextField("Room Name")
            {
                bindingPath = "roomName"
            };
            panel.Add(roomNameField);

            roomTypeField = new EnumField("Room Type", RoomType.Bedroom)
            {
                bindingPath = "roomType"
            };
            panel.Add(roomTypeField);

            return panel;
        }

        private VisualElement BuildDimensionsPanel()
        {
            VisualElement panel = CreateSectionPanel("Room Dimensions");

            widthField = new FloatField("Width (m)") { bindingPath = "width" };
            lengthField = new FloatField("Length (m)") { bindingPath = "length" };
            wallHeightField = new FloatField("Wall Height (m)") { bindingPath = "wallHeight" };
            wallThicknessField = new FloatField("Wall Thickness (m)") { bindingPath = "wallThickness" };
            floorThicknessField = new FloatField("Floor Thickness (m)") { bindingPath = "floorThickness" };

            panel.Add(widthField);
            panel.Add(lengthField);
            panel.Add(wallHeightField);
            panel.Add(wallThicknessField);
            panel.Add(floorThicknessField);

            return panel;
        }

        private VisualElement BuildStructurePanel()
        {
            VisualElement panel = CreateSectionPanel("Structure");

            generateCeilingToggle = new Toggle("Generate Ceiling")
            {
                bindingPath = "generateCeiling"
            };
            panel.Add(generateCeilingToggle);

            generateAsMeshCraftToggle = new Toggle("Make MeshCraft Editable (Optional)")
            {
                bindingPath = "generateAsMeshCraftObjects",
                tooltip = "Automatically attaches MeshCraftEditableMesh to generated Floor, Walls, and Ceiling so they can be edited in MeshCraft."
            };
            generateAsMeshCraftToggle.SetEnabled(RRSMeshCraftIntegration.IsMeshCraftAvailable);
            panel.Add(generateAsMeshCraftToggle);

            floorMaterialField = CreateMaterialField("Floor Material", "floorMaterial");
            wallMaterialField = CreateMaterialField("Wall Material", "wallMaterial");
            ceilingMaterialField = CreateMaterialField("Ceiling Material", "ceilingMaterial");

            panel.Add(floorMaterialField);
            panel.Add(wallMaterialField);
            panel.Add(ceilingMaterialField);

            return panel;
        }

        private VisualElement BuildSceneIntegrationPanel()
        {
            VisualElement panel = CreateSectionPanel("Scene Integration");

            sceneStatusLabel = new Label("No room loaded.");
            sceneStatusLabel.style.fontSize = 11f;
            sceneStatusLabel.style.marginBottom = 6f;
            panel.Add(sceneStatusLabel);

            var buttonRow = new VisualElement();
            buttonRow.style.flexDirection = FlexDirection.Row;

            createSceneRoomButton = new Button(HandleCreateRoomInScene)
            {
                text = "Create Room in Scene"
            };
            createSceneRoomButton.style.flexGrow = 1f;
            createSceneRoomButton.style.height = 24f;
            createSceneRoomButton.style.marginRight = 4f;

            selectSceneRoomButton = new Button(HandleSelectExistingRoom)
            {
                text = "Select Existing Room"
            };
            selectSceneRoomButton.style.flexGrow = 1f;
            selectSceneRoomButton.style.height = 24f;

            buttonRow.Add(createSceneRoomButton);
            buttonRow.Add(selectSceneRoomButton);
            panel.Add(buttonRow);

            sceneFeedbackBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            sceneFeedbackBox.style.marginTop = 6f;
            sceneFeedbackBox.style.display = DisplayStyle.None;
            panel.Add(sceneFeedbackBox);

            return panel;
        }

        private VisualElement BuildGeometryGenerationPanel()
        {
            VisualElement panel = CreateSectionPanel("Geometry Generation");

            generateShellButton = new Button(HandleGenerateRoomShell)
            {
                text = "Generate Room Shell"
            };
            generateShellButton.style.height = 28f;
            generateShellButton.style.marginBottom = 6f;
            generateShellButton.style.unityFontStyleAndWeight = FontStyle.Bold;
            generateShellButton.style.backgroundColor = new Color(0.24f, 0.42f, 0.62f, 1f);
            panel.Add(generateShellButton);

            var buttonRow = new VisualElement();
            buttonRow.style.flexDirection = FlexDirection.Row;

            generateFloorButton = new Button(HandleGenerateFloor)
            {
                text = "Floor"
            };
            generateFloorButton.tooltip = "Generate / Regenerate Floor";
            generateFloorButton.style.flexGrow = 1f;
            generateFloorButton.style.height = 24f;
            generateFloorButton.style.marginRight = 4f;

            generateWallsButton = new Button(HandleGenerateWalls)
            {
                text = "Walls"
            };
            generateWallsButton.tooltip = "Generate / Regenerate Walls";
            generateWallsButton.style.flexGrow = 1f;
            generateWallsButton.style.height = 24f;
            generateWallsButton.style.marginRight = 4f;

            generateCeilingButton = new Button(HandleGenerateCeiling)
            {
                text = "Ceiling"
            };
            generateCeilingButton.tooltip = "Generate / Regenerate / Sync Ceiling";
            generateCeilingButton.style.flexGrow = 1f;
            generateCeilingButton.style.height = 24f;

            buttonRow.Add(generateFloorButton);
            buttonRow.Add(generateWallsButton);
            buttonRow.Add(generateCeilingButton);
            panel.Add(buttonRow);

            geometryFeedbackBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            geometryFeedbackBox.style.marginTop = 6f;
            geometryFeedbackBox.style.display = DisplayStyle.None;
            panel.Add(geometryFeedbackBox);

            return panel;
        }

        private VisualElement BuildDoorPlacementPanel()
        {
            VisualElement panel = CreateSectionPanel("Openings");
            openingsPanel = new RRSOpeningsPanel(
                () =>
                {
                    RefreshValidation();
                    SceneView.RepaintAll();
                },
                openingId => sceneViewOpeningOverlay?.SetSelectedOpening(openingId));
            return openingsPanel.Build(panel);
        }

        private VisualElement BuildLightingPanel()
        {
            EnsureSceneViewOverlays();
            VisualElement panel = CreateSectionPanel("Lighting & Atmosphere");
            lightingPanel = new RRSLightingPanel(sceneViewLightingOverlay, RefreshValidation);
            return lightingPanel.Build(panel);
        }

        private VisualElement BuildArchToolsPanel()
        {
            if (sceneViewMeshCutOverlay == null)
            {
                sceneViewMeshCutOverlay = new RRSSceneViewMeshCutOverlay(() =>
                {
                    archToolsPanel?.SyncCutFieldsToUI();
                    Repaint();
                });
            }

            VisualElement panel = CreateSectionPanel("Architectural Mesh Tools (Optional)");
            archToolsPanel = new RRSArchitecturalToolsPanel(() => activeRoom, sceneViewMeshCutOverlay);
            return archToolsPanel.Build(panel);
        }

        private VisualElement BuildExportPanel()
        {
            VisualElement panel = CreateSectionPanel("Export & Gameplay Integration");
            exportPanel = new RRSExportPanel(() => activeRoom, () => activeHouse);
            return exportPanel.Build(panel);
        }

        private VisualElement BuildHousePanel()
        {
            EnsureSceneViewOverlays();
            VisualElement panel = CreateSectionPanel("House Project & Multi-Room Workflow");
            housePanel = new RRSHousePanel(
                room =>
                {
                    if (room != null)
                    {
                        LoadRoom(room, flushPrevious: true);
                    }
                },
                house => activeHouse = house,
                sceneViewLayoutOverlay,
                toolCoordinator);
            housePanel.SetActiveHouse(activeHouse);
            return housePanel.Build(panel);
        }

        private VisualElement BuildMaterialsPanel()
        {
            VisualElement panel = CreateSectionPanel("Material Library & Presets");
            materialLibraryPanel = new RRSMaterialLibraryPanel(() =>
            {
                RefreshValidation();
                wallEditorPanel?.Refresh();
                wallSurfacesPanel?.RebuildUI();
                floorSurfacePanel?.RebuildUI();
                ceilingDesignPanel?.RebuildUI();
                detailsPanel?.RebuildUI();
                overviewPanel?.Refresh(activeRoom);
            });
            return materialLibraryPanel.Build(panel);
        }

        private VisualElement BuildWallSurfacesPanel()
        {
            EnsureSceneViewOverlays();
            VisualElement panel = CreateSectionPanel("Wall Surfaces");
            wallSurfacesPanel = new RRSWallSurfacesPanel(sceneViewWallSurfaceOverlay, RefreshValidation);
            return wallSurfacesPanel.Build(panel);
        }

        private VisualElement BuildCeilingDesignPanel()
        {
            EnsureSceneViewOverlays();
            VisualElement panel = CreateSectionPanel("Ceiling Design");
            ceilingDesignPanel = new RRSCeilingDesignPanel(sceneViewCeilingOverlay, RefreshValidation);
            return ceilingDesignPanel.Build(panel);
        }

        private VisualElement BuildFloorSurfacePanel()
        {
            EnsureSceneViewOverlays();
            VisualElement panel = CreateSectionPanel("Floor / Surfaces");
            floorSurfacePanel = new RRSFloorSurfacePanel(sceneViewFloorOverlay, RefreshValidation);
            return floorSurfacePanel.Build(panel);
        }

        private VisualElement BuildDetailsPanel()
        {
            EnsureSceneViewOverlays();
            VisualElement panel = CreateSectionPanel("Architectural Details");
            detailsPanel = new RRSArchitecturalDetailsPanel(sceneViewDetailsOverlay, RefreshValidation);
            return detailsPanel.Build(panel);
        }

        private VisualElement BuildWallEditorPanel()
        {
            EnsureSceneViewOverlays();
            VisualElement panel = CreateSectionPanel("Wall Editing (Per-Wall Overrides)");
            wallEditorPanel = new RRSWallEditorPanel(sceneViewWallOverlay, () =>
            {
                RefreshValidation();
                openingsPanel?.Refresh();
                overviewPanel?.Refresh(activeRoom);
            });
            return wallEditorPanel.Build(panel);
        }

        private VisualElement BuildMultiRoomPanel()
        {
            EnsureSceneViewOverlays();
            VisualElement panel = CreateSectionPanel("Scene Rooms & Duplication");
            multiRoomPanel = new RRSMultiRoomPanel(
                room => LoadRoom(room, flushPrevious: true),
                CreateNewRoomAsset,
                sceneViewLayoutOverlay);
            return multiRoomPanel.Build(panel);
        }

        private VisualElement BuildConnectionsPanel()
        {
            EnsureSceneViewOverlays();
            VisualElement panel = CreateSectionPanel("Room Connections (Phase 5D)");
            connectionsPanel = new RRSConnectionsPanel(
                sceneViewLayoutOverlay,
                room => LoadRoom(room, flushPrevious: true));
            return connectionsPanel.Build(panel);
        }

        private VisualElement BuildFurniturePlacementPanel()
        {
            EnsureSceneViewOverlays();
            VisualElement panel = CreateSectionPanel("Furniture Placement");
            furniturePanel = new RRSFurniturePanel(sceneViewFurnitureOverlay);
            return furniturePanel.Build(panel);
        }

        private VisualElement BuildLayoutValidationPanel()
        {
            EnsureSceneViewOverlays();
            VisualElement panel = CreateSectionPanel("Room Layout Validation");
            layoutValidationPanel = new RRSLayoutValidationPanel(sceneViewValidationOverlay);
            return layoutValidationPanel.Build(panel);
        }

        private VisualElement BuildValidationPanel()
        {
            VisualElement panel = CreateSectionPanel("Validation");

            validationSummaryLabel = new Label("No room loaded.");
            validationSummaryLabel.style.fontSize = 11f;
            validationSummaryLabel.style.marginBottom = 4f;
            panel.Add(validationSummaryLabel);

            validationListContainer = new VisualElement();
            panel.Add(validationListContainer);

            return panel;
        }

        private VisualElement BuildFooter()
        {
            var footer = new VisualElement();
            footer.style.backgroundColor = new Color(0.14f, 0.14f, 0.15f, 1f);
            footer.style.borderTopWidth = 1f;
            footer.style.borderTopColor = new Color(0.08f, 0.08f, 0.09f, 1f);
            footer.style.paddingLeft = 14f;
            footer.style.paddingRight = 14f;
            footer.style.paddingTop = 6f;
            footer.style.paddingBottom = 6f;

            var label = new Label("Rajappan Room Studio | Prototype Tool");
            label.style.fontSize = 10f;
            label.style.color = new Color(0.6f, 0.62f, 0.65f, 1f);
            footer.Add(label);
            return footer;
        }

        private static VisualElement CreateSectionPanel(string titleText)
        {
            return RRSUIStyles.CreateCard(titleText);
        }

        private static ObjectField CreateMaterialField(string label, string bindingPath)
        {
            return new ObjectField(label)
            {
                objectType = typeof(Material),
                allowSceneObjects = false,
                bindingPath = bindingPath
            };
        }

        private void CreateNewRoomAsset()
        {
            FlushDirtyRoomIfNeeded();

            if (!AssetDatabase.IsValidFolder(DefaultDataFolder))
            {
                EnsureFolderExists(DefaultDataFolder);
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "Create Room Definition",
                "NewRoomDefinition",
                "asset",
                "Choose a location to save the new RoomDefinition asset.",
                DefaultDataFolder);

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var newRoom = CreateInstance<RoomDefinition>();
            newRoom.EnsureRoomId();
            string fileName = Path.GetFileNameWithoutExtension(path);
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                newRoom.RoomName = fileName;
            }

            AssetDatabase.CreateAsset(newRoom, path);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(newRoom);

            LoadRoom(newRoom, flushPrevious: false);
        }

        private void SaveActiveRoom()
        {
            if (activeRoom == null)
            {
                return;
            }

            if (serializedRoom != null)
            {
                serializedRoom.ApplyModifiedProperties();
            }

            EditorUtility.SetDirty(activeRoom);
            AssetDatabase.SaveAssetIfDirty(activeRoom);
            RefreshValidation();
        }

        private void LoadRoom(RoomDefinition targetRoom, bool flushPrevious)
        {
            if (flushPrevious && activeRoom != null && activeRoom != targetRoom)
            {
                FlushDirtyRoomIfNeeded();
            }

            rootVisualElement.Unbind();
            activeRoom = targetRoom;

            if (roomAssetField != null && roomAssetField.value != activeRoom)
            {
                roomAssetField.SetValueWithoutNotify(activeRoom);
            }

            bool hasRoom = activeRoom != null;
            if (saveButton != null) saveButton.SetEnabled(hasRoom);
            if (headerSaveButton != null) headerSaveButton.SetEnabled(hasRoom);
            if (headerRoomBadge != null)
            {
                headerRoomBadge.text = hasRoom
                    ? $"{(string.IsNullOrWhiteSpace(activeRoom.RoomName) ? activeRoom.name : activeRoom.RoomName)} ({activeRoom.RoomType})"
                    : "No Room";
            }
            if (createSceneRoomButton != null) createSceneRoomButton.SetEnabled(hasRoom);
            if (selectSceneRoomButton != null) selectSceneRoomButton.SetEnabled(hasRoom);
            if (generateShellButton != null) generateShellButton.SetEnabled(hasRoom);
            if (generateFloorButton != null) generateFloorButton.SetEnabled(hasRoom);
            if (generateWallsButton != null) generateWallsButton.SetEnabled(hasRoom);
            if (generateCeilingButton != null) generateCeilingButton.SetEnabled(hasRoom);
            if (sceneFeedbackBox != null) sceneFeedbackBox.style.display = DisplayStyle.None;
            if (geometryFeedbackBox != null) geometryFeedbackBox.style.display = DisplayStyle.None;
            if (roomIdField != null) roomIdField.SetEnabled(false);
            if (roomNameField != null) roomNameField.SetEnabled(hasRoom);
            if (roomTypeField != null) roomTypeField.SetEnabled(hasRoom);
            if (emptyStateBox != null) emptyStateBox.style.display = hasRoom ? DisplayStyle.None : DisplayStyle.Flex;
            if (editorBody != null) editorBody.style.display = hasRoom ? DisplayStyle.Flex : DisplayStyle.None;
            if (openingsEmptyBox != null) openingsEmptyBox.style.display = hasRoom ? DisplayStyle.None : DisplayStyle.Flex;
            if (openingsWrapper != null) openingsWrapper.style.display = hasRoom ? DisplayStyle.Flex : DisplayStyle.None;
            if (furnitureEmptyBox != null) furnitureEmptyBox.style.display = hasRoom ? DisplayStyle.None : DisplayStyle.Flex;
            if (furnitureWrapper != null) furnitureWrapper.style.display = hasRoom ? DisplayStyle.Flex : DisplayStyle.None;
            if (detailsEmptyBox != null) detailsEmptyBox.style.display = hasRoom ? DisplayStyle.None : DisplayStyle.Flex;
            if (detailsWrapper != null) detailsWrapper.style.display = hasRoom ? DisplayStyle.Flex : DisplayStyle.None;
            if (floorEmptyBox != null) floorEmptyBox.style.display = hasRoom ? DisplayStyle.None : DisplayStyle.Flex;
            if (floorWrapper != null) floorWrapper.style.display = hasRoom ? DisplayStyle.Flex : DisplayStyle.None;
            if (ceilingEmptyBox != null) ceilingEmptyBox.style.display = hasRoom ? DisplayStyle.None : DisplayStyle.Flex;
            if (ceilingWrapper != null) ceilingWrapper.style.display = hasRoom ? DisplayStyle.Flex : DisplayStyle.None;
            if (wallSurfacesEmptyBox != null) wallSurfacesEmptyBox.style.display = hasRoom ? DisplayStyle.None : DisplayStyle.Flex;
            if (wallSurfacesWrapper != null) wallSurfacesWrapper.style.display = hasRoom ? DisplayStyle.Flex : DisplayStyle.None;
            if (lightingEmptyBox != null) lightingEmptyBox.style.display = hasRoom ? DisplayStyle.None : DisplayStyle.Flex;
            if (lightingWrapper != null) lightingWrapper.style.display = hasRoom ? DisplayStyle.Flex : DisplayStyle.None;

            if (!hasRoom)
            {
                serializedRoom = null;
                if (roomIdField != null) roomIdField.value = string.Empty;
                if (roomNameField != null) roomNameField.value = string.Empty;
                RefreshSceneStatus();
                openingsPanel?.SetRoom(null, null, clearFeedback: true);
                sceneViewOpeningOverlay?.SetRoom(null, null);
                furniturePanel?.SetRoom(null, clearFeedback: true);
                layoutValidationPanel?.SetRoom(null);
                multiRoomPanel?.SetActiveRoom(null);
                wallEditorPanel?.SetRoom(null);
                sceneViewWallOverlay?.SetRoom(null);
                detailsPanel?.SetRoom(null);
                sceneViewDetailsOverlay?.SetRoom(null);
                floorSurfacePanel?.SetRoom(null);
                sceneViewFloorOverlay?.SetRoom(null);
                ceilingDesignPanel?.SetRoom(null);
                sceneViewCeilingOverlay?.SetRoom(null);
                wallSurfacesPanel?.SetRoom(null);
                sceneViewWallSurfaceOverlay?.SetRoom(null);
                materialLibraryPanel?.SetRoom(null);
                lightingPanel?.SetRoom(null);
                sceneViewLightingOverlay?.SetRoom(null);
                overviewPanel?.Refresh(null);
                RefreshValidation();
                return;
            }

            serializedRoom = new SerializedObject(activeRoom);
            rootVisualElement.Bind(serializedRoom);
            rootVisualElement.TrackSerializedObjectValue(serializedRoom, _ =>
            {
                EditorUtility.SetDirty(activeRoom);
                RefreshSceneStatus();
                openingsPanel?.Refresh();
                furniturePanel?.RefreshState();
                overviewPanel?.Refresh(activeRoom);
                RefreshValidation();
                SceneView.RepaintAll();
            });

            RefreshSceneStatus();
            openingsPanel?.SetRoom(activeRoom, serializedRoom, clearFeedback: true);
            sceneViewOpeningOverlay?.SetRoom(activeRoom, serializedRoom);
            furniturePanel?.SetRoom(activeRoom, clearFeedback: true);
            layoutValidationPanel?.SetRoom(activeRoom);
            multiRoomPanel?.SetActiveRoom(activeRoom);
            wallEditorPanel?.SetRoom(activeRoom);
            sceneViewWallOverlay?.SetRoom(activeRoom);
            detailsPanel?.SetRoom(activeRoom);
            sceneViewDetailsOverlay?.SetRoom(activeRoom);
            floorSurfacePanel?.SetRoom(activeRoom);
            sceneViewFloorOverlay?.SetRoom(activeRoom);
            ceilingDesignPanel?.SetRoom(activeRoom);
            sceneViewCeilingOverlay?.SetRoom(activeRoom);
            wallSurfacesPanel?.SetRoom(activeRoom);
            sceneViewWallSurfaceOverlay?.SetRoom(activeRoom);
            materialLibraryPanel?.SetRoom(activeRoom);
            lightingPanel?.SetRoom(activeRoom);
            sceneViewLightingOverlay?.SetRoom(activeRoom);
            overviewPanel?.Refresh(activeRoom);
            RefreshValidation();
        }

        private void FlushDirtyRoomIfNeeded()
        {
            if (activeRoom == null)
            {
                return;
            }

            if (serializedRoom != null)
            {
                serializedRoom.ApplyModifiedProperties();
            }

            if (EditorUtility.IsDirty(activeRoom))
            {
                AssetDatabase.SaveAssetIfDirty(activeRoom);
            }
        }

        private void HandleUndoRedo()
        {
            if (activeRoom != null && serializedRoom != null)
            {
                serializedRoom.Update();
            }

            RefreshSceneStatus();
            openingsPanel?.Refresh();
            furniturePanel?.RefreshState();
            RefreshValidation();
            SceneView.RepaintAll();
        }

        private void HandleCreateRoomInScene()
        {
            RoomRootResult result = RoomRootManager.CreateRoomInScene(activeRoom, selectInEditor: true);
            ShowSceneFeedback(result);
            RefreshSceneStatus();
        }

        private void HandleSelectExistingRoom()
        {
            RoomRootResult result = RoomRootManager.SelectExistingRoom(activeRoom, selectInEditor: true);
            ShowSceneFeedback(result);
            RefreshSceneStatus();
        }

        private void HandleGenerateRoomShell()
        {
            if (serializedRoom != null)
            {
                serializedRoom.ApplyModifiedProperties();
            }

            RoomShellGenerationResult result = RoomShellGenerator.GenerateRoomShell(activeRoom);
            ShowGeometryFeedback(result.Success, result.Message);
        }

        private void HandleGenerateFloor()
        {
            if (serializedRoom != null)
            {
                serializedRoom.ApplyModifiedProperties();
            }

            FloorGenerationResult result = RoomFloorGenerator.GenerateFloor(activeRoom);
            ShowGeometryFeedback(result.Success, result.Message);
        }

        private void HandleGenerateWalls()
        {
            if (serializedRoom != null)
            {
                serializedRoom.ApplyModifiedProperties();
            }

            WallGenerationResult result = RoomWallGenerator.GenerateWalls(activeRoom);
            ShowGeometryFeedback(result.Success, result.Message);
        }

        private void HandleGenerateCeiling()
        {
            if (serializedRoom != null)
            {
                serializedRoom.ApplyModifiedProperties();
            }

            CeilingGenerationResult result = RoomCeilingGenerator.GenerateCeiling(activeRoom);
            ShowGeometryFeedback(result.Success, result.Message);
        }

        private void ShowGeometryFeedback(bool success, string message)
        {
            if (geometryFeedbackBox == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(message))
            {
                geometryFeedbackBox.style.display = DisplayStyle.None;
                return;
            }

            geometryFeedbackBox.text = message;
            geometryFeedbackBox.messageType = success
                ? HelpBoxMessageType.Info
                : HelpBoxMessageType.Warning;
            geometryFeedbackBox.style.display = DisplayStyle.Flex;
        }

        private void ShowSceneFeedback(RoomRootResult result)
        {
            if (sceneFeedbackBox == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(result.Message))
            {
                sceneFeedbackBox.style.display = DisplayStyle.None;
                return;
            }

            sceneFeedbackBox.text = result.Message;
            if (!result.Success)
            {
                sceneFeedbackBox.messageType = HelpBoxMessageType.Warning;
            }
            else if (result.AlreadyExisted && !result.CreatedNew)
            {
                sceneFeedbackBox.messageType = HelpBoxMessageType.Info;
            }
            else
            {
                sceneFeedbackBox.messageType = HelpBoxMessageType.Info;
            }

            sceneFeedbackBox.style.display = DisplayStyle.Flex;
        }

        private void RefreshSceneStatus()
        {
            if (sceneStatusLabel == null)
            {
                return;
            }

            if (activeRoom == null)
            {
                sceneStatusLabel.text = "Active Scene: No RoomDefinition selected.";
                sceneStatusLabel.style.color = new Color(0.65f, 0.67f, 0.70f, 1f);
                return;
            }

            RRSRoomRoot existing = RoomRootManager.FindRoomRoot(activeRoom);
            if (existing != null)
            {
                sceneStatusLabel.text = $"Linked in Active Scene: {existing.name}";
                sceneStatusLabel.style.color = new Color(0.48f, 0.82f, 0.55f, 1f);
            }
            else
            {
                sceneStatusLabel.text = "Active Scene: Not yet placed in this scene.";
                sceneStatusLabel.style.color = new Color(0.75f, 0.77f, 0.80f, 1f);
            }
        }

        private void RefreshValidation()
        {
            if (validationListContainer == null || validationSummaryLabel == null)
            {
                return;
            }

            validationListContainer.Clear();

            if (activeRoom == null)
            {
                validationSummaryLabel.text = "No room loaded.";
                validationSummaryLabel.style.color = new Color(0.65f, 0.67f, 0.70f, 1f);
                return;
            }

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(activeRoom);
            if (issues.Count == 0)
            {
                validationSummaryLabel.text = "Valid — 0 issues detected.";
                validationSummaryLabel.style.color = new Color(0.48f, 0.82f, 0.55f, 1f);
                return;
            }

            int errors = 0;
            int warnings = 0;
            for (int i = 0; i < issues.Count; i++)
            {
                RoomValidationIssue issue = issues[i];
                if (issue.Severity == RoomValidationSeverity.Error) errors++;
                else if (issue.Severity == RoomValidationSeverity.Warning) warnings++;

                var box = new HelpBox($"{issue.Field}: {issue.Message}", ToHelpBoxType(issue.Severity));
                box.style.marginBottom = 3f;
                validationListContainer.Add(box);
            }

            validationSummaryLabel.text = $"{errors} Error(s), {warnings} Warning(s)";
            validationSummaryLabel.style.color = errors > 0
                ? new Color(0.95f, 0.45f, 0.45f, 1f)
                : new Color(0.95f, 0.78f, 0.35f, 1f);
        }

        private static HelpBoxMessageType ToHelpBoxType(RoomValidationSeverity severity)
        {
            switch (severity)
            {
                case RoomValidationSeverity.Error:
                    return HelpBoxMessageType.Error;
                case RoomValidationSeverity.Warning:
                    return HelpBoxMessageType.Warning;
                default:
                    return HelpBoxMessageType.Info;
            }
        }

        private static void EnsureFolderExists(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
