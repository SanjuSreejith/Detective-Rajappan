# Rajappan Room Studio (RRS) — Changelog

All notable changes to Rajappan Room Studio will be documented in this file.

---

## [0.1.0-meshcraft-repair] — 2026-11-30

### Fixed
- `RRSMeshCraftIntegration`: `AttachEditableMeshIfEnabled` now attaches `MeshCraftEditableMesh` (preserving `SourceMesh`) instead of `MeshCraftShape`.
- `MeshCraftWindow`: `HandleSelectionChanged` now recognizes `MeshCraftEditableMesh` targets directly.
- `RRSGenerationUtility`: preserves customized `MeshCraftEditableMesh` objects under `_RRS_MeshCraft_Customized` during regeneration.

### Added
- `PrepareSelectedForMeshCraft`, `CanPrepareForMeshCraft`, `RestoreRRSOriginalMesh`, and `PreserveCustomizedMeshCraftObjects` in `RRSMeshCraftIntegration` + UI buttons in `RRSMeshCraftSection`.
- Updated `RRSMeshCraftIntegrationTests.cs` (201 total RRS EditMode tests).

---

## [0.1.0-phase10] — 2026-11-30

### Added
- `RRSMeshCuttingUtility` & `RRSSceneViewMeshCutOverlay`: optional non-destructive rectangular mesh cutting (window, door, custom) with interior reveal geometry, repeated cuts, `Undo`, and SceneView preview/handles.
- `RRSMeshMergeUtility`: optional material-preserving architectural mesh merge with manual/light exclusion and vertex-limit chunking.
- `RRSUVToolkitUtility`: UV transform, Continuous Wall UV projection, UV diagnostics, and restore.
- `RRSMeshOptimizationUtility`: selective category combining, material/collider audits, and measured vs. estimated construction performance analysis.
- `RRSArchitecturalToolsPanel` (`RRSStudioSection.ArchTools` / **Arch Tools** tab).
- `RRSPhase10ArchMeshToolsTests` (5 EditMode tests; 199 total RRS EditMode tests) and `ARCHITECTURAL_MESH_TOOLS.md`.

---

## [0.1.0-phase9] — 2026-11-30

### Added
- `RELEASE_READINESS.md` (`Assets/RajappanRoomStudio/Documentation/RELEASE_READINESS.md`): consolidated release guide, workflow summary, known limitations, and release checklist.

### Changed
- `RajappanRoomStudioWindow`: added `toolCoordinator?.DeactivateAllTools()` in `OnDisable()` and scoped `HandleHierarchyChanged` / `HandleSelectionChanged` refreshes to the active section.

---

## [0.1.0-phase8b] — 2026-11-30

### Added
- `RRSExportConfig` & `RRSExportValidator` (`Assets/RajappanRoomStudio/Editor/RRSExportConfig.cs`, `RRSExportValidator.cs`): export configuration (`SceneHierarchy`, `PrefabAsset`, `DuplicateCopy` modes; `ActiveRoom`, `SelectedRooms`, `ActiveHouse` scopes) and pre-export validation.
- `RRSExportUtility` (`Assets/RajappanRoomStudio/Editor/RRSExportUtility.cs`): dry-run `BuildPreview` and non-destructive `ExecuteExport` organizing exported rooms (`Structure`, `ArchitecturalDetails`, `Furniture`, `ManualFurniture`, `ManualProps`, `ManualClues`, `Lighting`) while preserving source rooms.
- `RRSExportPanel` (`Assets/RajappanRoomStudio/Editor/RRSExportPanel.cs`): **Export** section in `RajappanRoomStudioWindow`.
- `RRSPhase8BExportTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase8BExportTests.cs`, 4 EditMode tests; 194 total RRS EditMode tests).

### Changed
- Extended `RRSStudioSection` (`RRSOverviewPanel.cs`) and `RajappanRoomStudioWindow` with the **Export** sidebar section.

---

## [0.1.0-phase8a] — 2026-11-30

### Added
- `HouseDefinition` & `HouseDefinitionValidator` (`Assets/RajappanRoomStudio/Runtime/HouseDefinition.cs`, `HouseDefinitionValidator.cs`): ScriptableObject-based house project data model with independent `RoomDefinition` references, metadata, settings, presets, and validation.
- `RRSHouseManager` & `RRSHouseValidator` (`Assets/RajappanRoomStudio/Editor/RRSHouseManager.cs`, `RRSHouseValidator.cs`): non-destructive house creation, room association/removal, overview metrics, optional `Undo`-safe `House Root` grouping, and severity-based house validation.
- `RRSHousePanel` (`Assets/RajappanRoomStudio/Editor/RRSHousePanel.cs`): **House** section in `RajappanRoomStudioWindow` with House Overview, House Room List, Spatial Layout integration, Validation, and Settings.
- `RRSPhase8AHouseWorkflowTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase8AHouseWorkflowTests.cs`, 5 EditMode tests; 190 total RRS EditMode tests).

### Changed
- Extended `RRSStudioSection` (`RRSOverviewPanel.cs`) and `RajappanRoomStudioWindow` with the **House** sidebar section.

---

## [0.1.0-phase7c] — 2026-11-30

### Added
- `RRSSceneViewToolCoordinator` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewToolCoordinator.cs`): single active-tool coordination, `RRSSceneViewStyles` color palette, reversible `IsolateRoom`/`RestoreAllRooms`, and `ToggleContainerVisibility`.
- `RRSSceneViewToolbarOverlay` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewToolbarOverlay.cs`): compact SceneView HUD toolbar with `Focus`, `Isolate/Restore`, tool pills, and `Escape` cancellation.
- `RRSPhase7CScenePolishTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase7CScenePolishTests.cs`, 4 EditMode tests; 185 total RRS EditMode tests).

### Changed
- Integrated `RRSSceneViewToolCoordinator`, `RRSSceneViewToolbarOverlay`, and header active-tool badge into `RajappanRoomStudioWindow` with automatic cleanup in `OnDisable()`.

---

## [0.1.0-phase7b] — 2026-11-30

### Added
- `RRSDecorationPlacementUtility` (`Assets/RajappanRoomStudio/Editor/RRSDecorationPlacementUtility.cs`): `Floor`, `Wall`, `Ceiling`, `Surface`, and `Free` placement modes plus `Undo`-safe `GroupSelectedDecorations` and `UngroupSelectedDecorationGroup`.
- `RRSDecorationView` (`Assets/RajappanRoomStudio/Editor/RRSDecorationView.cs`) integrated into `RRSFurniturePanel`.
- `RRSPhase7BDecorationTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase7BDecorationTests.cs`, 4 EditMode tests; 181 total RRS EditMode tests).

### Changed
- Extended `RRSFurnitureCatalog` with `Props` and `WallDecorations` categories, `Tags`, `DefaultPlacementMode`, and `DefaultScale`.
- Extended `RRSLayoutValidator` to warn when placed objects extend vertically outside `[0, WallHeight]`.

---

## [0.1.0-phase7a] — 2026-11-30

### Added
- `RoomLightingConfig.cs` (`RRSLightType`, `RRSColorTemperaturePreset`, `RRSLightingPresetType`, `RoomLightEntry`, `RoomLightingConfig`, `RRSLightingPresetAsset`) and `RoomDefinition.Lighting`.
- `RRSRoomRoot.GeneratedLightingName` (`_RRS_Lighting`) and `RRSLightingGenerator` (`Assets/RajappanRoomStudio/Editor/RRSLightingGenerator.cs`) with 6 built-in presets and optional fixture prefab support.
- `RRSLightingPanel` (`Assets/RajappanRoomStudio/Editor/RRSLightingPanel.cs`) and `RRSSceneViewLightingOverlay` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewLightingOverlay.cs`) integrated as the **Lighting** section in `RajappanRoomStudioWindow`.
- `RRSPhase7ALightingTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase7ALightingTests.cs`, 6 EditMode tests; 177 total RRS EditMode tests).

### Changed
- Extended `RoomDefinitionValidator` (`Assets/RajappanRoomStudio/Runtime/RoomDefinitionValidator.cs`) with `ValidateLighting`.

---

## [0.1.0-phase6h] — 2026-11-30

### Added
- `RRSMaterialLibrary.cs` (`RRSMaterialLibrary`, `RRSMaterialEntry`, `RRSMaterialPreset`, `RRSMaterialPresetScope`) in `Assets/RajappanRoomStudio/Runtime/`.
- `RRSMaterialLibraryUtility` (`Assets/RajappanRoomStudio/Editor/RRSMaterialLibraryUtility.cs`): on-demand material discovery, cached `AssetPreview` thumbnails, 17-target Undo-safe assignment, preset application, and library validation.
- `RRSMaterialLibraryPanel` (`Assets/RajappanRoomStudio/Editor/RRSMaterialLibraryPanel.cs`) integrated as the **Materials** section in `RajappanRoomStudioWindow`.
- `RRSPhase6HMaterialLibraryTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase6HMaterialLibraryTests.cs`, 5 EditMode tests; 171 total RRS EditMode tests).

---

## [0.1.0-phase6g] — 2026-11-30

### Added
- `RoomWallSurfaceConfig.cs` (`RoomWallFinishMode`, `RoomWallPanelStyle`, `RoomWallSurfaceSettings`, `RoomWallSurfaceSectionConfig`), `RoomWallConfig.SurfaceSettings`, and `RoomDefinition.WallSurfaceSections`.
- `RoomWallSurfaceBuilder` (`Assets/RajappanRoomStudio/Editor/RoomWallSurfaceBuilder.cs`) for two-tone segment splitting, transition trim, combined paneling meshes, and UV tiling.
- `RRSWallSurfacesPanel` (`Assets/RajappanRoomStudio/Editor/RRSWallSurfacesPanel.cs`) and `RRSSceneViewWallSurfaceOverlay` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewWallSurfaceOverlay.cs`) integrated as the **Wall Surfaces** section in `RajappanRoomStudioWindow`.
- `RRSPhase6GWallSurfaceTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase6GWallSurfaceTests.cs`, 7 EditMode tests; 166 total RRS EditMode tests).

### Changed
- Extended `RoomWallGenerator` and `RoomDefinitionValidator` to support per-wall surface finishes, feature sections, and surface/section validation while preserving `StandardPainted` compatibility.

---

## [0.1.0-phase6f] — 2026-11-30

### Added
- `RoomCeilingDesignConfig.cs` (`RoomCeilingStyle`, `RoomCeilingBeamDirection`, `RoomCeilingDesignConfig`) and `RoomDefinition.CeilingDesign`.
- `RoomCeilingDesignMeshBuilder` (`Assets/RajappanRoomStudio/Editor/RoomCeilingDesignMeshBuilder.cs`) for combined-mesh Beam, Panel, Inset, and Decorative ceilings.
- `RRSCeilingDesignPanel` (`Assets/RajappanRoomStudio/Editor/RRSCeilingDesignPanel.cs`) and `RRSSceneViewCeilingOverlay` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewCeilingOverlay.cs`) integrated as the **Ceiling** section in `RajappanRoomStudioWindow`.
- `RRSPhase6FCeilingTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase6FCeilingTests.cs`, 7 EditMode tests; 159 total RRS EditMode tests).

### Changed
- Extended `RoomCeilingGenerator` and `RoomDefinitionValidator` to support all 5 ceiling styles and style-specific validation while preserving `Flat` ceiling compatibility.

---

## [0.1.0-phase6e] — 2026-11-30

### Added
- `RoomFloorSurfaceConfig.cs` (`RoomFloorSurfaceMode`, `RoomFloorPatternType`, `RoomFloorSurfaceSettings`, `RoomFloorZoneConfig`, `RoomFloorConfig`) and `RoomDefinition.FloorSurface`.
- `RoomFloorSurfaceMeshBuilder` (`Assets/RajappanRoomStudio/Editor/RoomFloorSurfaceMeshBuilder.cs`) for dual-submesh tiled/patterned floor meshes with 2D Sutherland-Hodgman clipping.
- `RRSFloorSurfacePanel` (`Assets/RajappanRoomStudio/Editor/RRSFloorSurfacePanel.cs`) and `RRSSceneViewFloorOverlay` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewFloorOverlay.cs`) integrated as the **Floor** section in `RajappanRoomStudioWindow`.
- `RRSPhase6EFloorSurfaceTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase6EFloorSurfaceTests.cs`, 5 EditMode tests; 152 total RRS EditMode tests).

### Changed
- Extended `RoomFloorGenerator` and `RoomDefinitionValidator` to support tiled/patterned floors, Floor Surface Zones, and tile/zone validation while preserving `Standard` floor compatibility.

---

## [0.1.0-phase6d] — 2026-11-30

### Added
- `RoomArchitecturalDetails.cs` (`RoomSkirtingConfig`, `RoomCorniceConfig`, `RoomWallTrimConfig`, `RoomPillarConfig`, `RoomBeamConfig`, `RoomWallMask`, `RoomTrimProfileType`, `RoomPillarShape`) and `RoomDefinition.ArchitecturalDetails`.
- `RRSRoomRoot.GeneratedDetailsName` (`_Generated_ArchitecturalDetails`) and `RRSArchitecturalDetailsGenerator` (`Assets/RajappanRoomStudio/Editor/RRSArchitecturalDetailsGenerator.cs`).
- `RRSArchitecturalDetailsPanel` (`Assets/RajappanRoomStudio/Editor/RRSArchitecturalDetailsPanel.cs`) and `RRSSceneViewDetailsOverlay` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewDetailsOverlay.cs`) integrated as the **Details** section in `RajappanRoomStudioWindow`.
- `RRSPhase6DArchitecturalDetailsTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase6DArchitecturalDetailsTests.cs`, 7 EditMode tests; 147 total RRS EditMode tests).

### Changed
- Extended `RoomDefinitionValidator` (`Assets/RajappanRoomStudio/Runtime/RoomDefinitionValidator.cs`) with `ValidateArchitecturalDetails`.

---

## [0.1.0-phase6c] — 2026-11-30

### Added
- `RoomOpeningConstruction.cs` (`RoomOpeningFrameConfig`, `RoomOpeningTrimConfig`, `RoomDoorThresholdConfig`) and `RoomOpening.Notes` (`Assets/RajappanRoomStudio/Runtime/RoomOpening.cs`).
- 7 new presets (`NarrowDoor`, `WideDoor`, `GuestRoomDoor`, `SmallWindow`, `LargeWindow`, `KeralaTraditionalWindow`, `HighWindow`) and `RoomOpeningPresets.ApplyPreset`.
- Optional Frame/Trim/Threshold prefab placement in `RRSOpeningPlacementUtility` and construction validation in `RoomDefinitionValidator`.
- SceneView Height and Window Sill Height `Handles.Slider` controls in `RRSSceneViewOpeningOverlay` and contextual Construction/Preset UI in `RRSOpeningsPanel`.
- `RRSPhase6COpeningConstructionTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase6COpeningConstructionTests.cs`, 7 EditMode tests; 140 total RRS EditMode tests).

---

## [0.1.0-phase6b] — 2026-11-30

### Added
- `RoomWallConfig` (`Assets/RajappanRoomStudio/Runtime/RoomWallConfig.cs`) and `RoomDefinition.WallConfigs` helpers (`GetWallConfig`, `TryGetWallConfig`, `GetResolvedWallEnabled/Height/Thickness/Material`).
- `RoomWallGenerator.RegenerateSingleWall` (`Assets/RajappanRoomStudio/Editor/RoomWallGenerator.cs`) and per-wall override support in `BuildWallSpecs` (enabled, height, thickness, material).
- `RRSWallEditorPanel` (`Assets/RajappanRoomStudio/Editor/RRSWallEditorPanel.cs`) and `RRSSceneViewWallOverlay` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewWallOverlay.cs`) integrated into `RajappanRoomStudioWindow`.
- `RRSPhase6BWallEditingTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase6BWallEditingTests.cs`, 7 EditMode tests; 133 total RRS EditMode tests).

### Changed
- Extended `RoomDefinitionValidator` (`Assets/RajappanRoomStudio/Runtime/RoomDefinitionValidator.cs`) to validate per-wall overrides, disabled walls with openings, and opening height against resolved per-wall height.

---

## [0.1.0-phase6a] — 2026-11-30

### Added
- `RRSUIStyles` (`Assets/RajappanRoomStudio/Editor/RRSUIStyles.cs`): lightweight UI Toolkit design system (cards, sub-cards, primary/secondary buttons, badges, separators, empty states).
- `RRSOverviewPanel` (`Assets/RajappanRoomStudio/Editor/RRSOverviewPanel.cs`): Overview Dashboard with scene/room summary, quick actions, and context-aware Unity Selection shortcuts.
- `RRSPhase6AUITests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase6AUITests.cs`, 3 EditMode tests; 126 total RRS EditMode tests).

### Changed
- Redesigned `RajappanRoomStudioWindow` (`Assets/RajappanRoomStudio/Editor/RajappanRoomStudioWindow.cs`) with a compact header (active room badge + quick Save) and 6-section sidebar navigation (**Overview**, **Room**, **Openings**, **Furniture**, **Layout**, **Analysis**).

---

## [0.1.0-phase5d] — 2026-11-30

### Added
- `RRSRoomConnectivityUtility` (`Assets/RajappanRoomStudio/Editor/RRSRoomConnectivityUtility.cs`): transient room connectivity graph and doorway matching (`MaxCenterDistance = 0.85m`, `MaxAngleDeviationDegrees = 20°`, `MinHorizontalOverlap = 0.30m`, `MaxVerticalOffsetDifference = 0.50m`), ignoring windows and flagging ambiguous/unmatched doors and isolated rooms.
- Connectivity visualization in `RRSSceneViewLayoutOverlay` (`ShowConnections`, `SetConnectivityGraph`).
- `RRSConnectionsPanel` (`Assets/RajappanRoomStudio/Editor/RRSConnectionsPanel.cs`) integrated as **Room Connections (Phase 5D)** in `RajappanRoomStudioWindow`.
- `RRSPhase5DConnectivityTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase5DConnectivityTests.cs`, 11 EditMode tests; 123 total RRS EditMode tests).

---

## [0.1.0-phase5c] — 2026-11-30

### Added
- `RRSLayoutPlannerUtility` (`Assets/RajappanRoomStudio/Editor/RRSLayoutPlannerUtility.cs`): oriented 2D footprint calculation, 2D SAT room overlap and proximity conflict detection, XZ/Yaw snapping reusing `RRSFurniturePlacementUtility`, hit testing, and Undo-safe `MoveRoomRootWithUndo` / `RotateRoomRootWithUndo`.
- `RRSSceneViewLayoutOverlay` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewLayoutOverlay.cs`): toggleable SceneView layout planner overlay with 2D footprints, orientation arrows, conflict highlights, click-to-select, XZ move + Yaw rotate handles, and **Top-Down View** framing.
- **Spatial Layout Planner (Phase 5C)** UI controls inside `RRSMultiRoomPanel` (`Assets/RajappanRoomStudio/Editor/RRSMultiRoomPanel.cs`) and `RajappanRoomStudioWindow` (`Assets/RajappanRoomStudio/Editor/RajappanRoomStudioWindow.cs`).
- `RRSPhase5CLayoutPlannerTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase5CLayoutPlannerTests.cs`, 10 EditMode tests; 112 total RRS EditMode tests).

---

## [0.1.0-phase5b] — 2026-11-30

### Added
- `RRSRoomDuplicationUtility` (`Assets/RajappanRoomStudio/Editor/RRSRoomDuplicationUtility.cs`): safe room duplication with independent `RoomDefinition` cloning, unique `RoomId`s and `OpeningId`s, `AssetDatabase.GenerateUniqueAssetPath` persistence, container rebinding, configurable world offset (default `Width + 2m` on X), Undo support, and graceful handling of missing `RoomDefinition`s.
- `RoomRootManager.FindAllRoomRootsInScene` and `RoomRootManager.FocusRoomInSceneView` (`Assets/RajappanRoomStudio/Editor/RoomRootManager.cs`).
- `RRSMultiRoomPanel` (`Assets/RajappanRoomStudio/Editor/RRSMultiRoomPanel.cs`) integrated as **Scene Rooms & Duplication** in `RajappanRoomStudioWindow`.
- `RRSPhase5BRoomDuplicationTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSPhase5BRoomDuplicationTests.cs`, 8 EditMode tests; 102 total RRS EditMode tests).

---

## [0.1.0-phase4e] — 2026-11-30

### Added
- `RRSLayoutValidator` (`Assets/RajappanRoomStudio/Editor/RRSLayoutValidator.cs`): non-destructive Editor-only diagnostic validator (`LayoutValidationReport`, `LayoutValidationIssue`, `LayoutIssueSeverity`, `LayoutIssueCategory`) checking room boundaries, pairwise furniture AABB overlaps (collider-first with `MeshFilter` fallback, ignoring same-object child colliders), door/window clearance zones, and perimeter wall intersections in room-local coordinates.
- `RRSSceneViewValidationOverlay` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewValidationOverlay.cs`): toggleable non-persistent `SceneView.duringSceneGui` wireframe highlight overlay for validation issues.
- `RRSLayoutValidationPanel` (`Assets/RajappanRoomStudio/Editor/RRSLayoutValidationPanel.cs`) integrated as **Room Layout Validation** in `RajappanRoomStudioWindow` with **Validate Room**, **Clear Results**, **SceneView Highlights** toggle, **Group by Object** toggle, and per-issue **Select** / **Focus** actions.
- `RRSLayoutValidationTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSLayoutValidationTests.cs`, 11 EditMode tests; 94 total RRS EditMode tests).

---

## [0.1.0-meshcraft] — 2026-11-29

### Added
- Optional `MeshCraft.Runtime` integration (`RRS_HAS_MESHCRAFT` versionDefine) in `RajappanRoomStudio.Editor.asmdef` and `RajappanRoomStudio.Tests.Editor.asmdef`.
- `RRSMeshCraftIntegration` (`Assets/RajappanRoomStudio/Editor/RRSMeshCraftIntegration.cs`) to create & place `MeshCraftShape` objects directly into `_RRS_Placed_Furniture` (with `BoxCollider`, grid snapping, footprint validation, and Undo) or adopt existing scene MeshCraft objects.
- `RRSMeshCraftSection` (`Assets/RajappanRoomStudio/Editor/RRSMeshCraftSection.cs`) collapsible UI inside `RRSFurniturePanel` with shape type, W/H/D dimensions, **Add MeshCraft Shape to Room**, **Adopt Selected MeshCraft Object**, and **Open MeshCraft Window**.
- `RRSMeshCraftIntegrationTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSMeshCraftIntegrationTests.cs`, 5 EditMode tests).
- `RoomDefinition.GenerateAsMeshCraftObjects` and **Make MeshCraft Editable (Optional)** toggle in **Structure** so generated Floor, Walls, and Ceiling can optionally receive `MeshCraftEditableMesh` automatically on generation.

---

## [0.1.0-phase4d] — 2026-11-29

### Added
- `RRSFurnitureArrangementUtility` (`Assets/RajappanRoomStudio/Editor/RRSFurnitureArrangementUtility.cs`) for multi-selection filtering scoped to `_RRS_Placed_Furniture`, room-local bounds-aware alignment (`Left`, `Right`, `Front`, `Back`, `CenterX`, `CenterZ`, `RoomCenter`), `DistributeSelected` (3+ objects), `SpaceSelected` (2+ objects), relative/absolute room-local rotation (`-90°`, `+90°`, `0°`, `90°`, `180°`, `270°`), and wall arrangement (`North`, `South`, `East`, `West`, `Nearest` with offset & inward orientation).
- `RRSFurnitureArrangementView` (`Assets/RajappanRoomStudio/Editor/RRSFurnitureArrangementView.cs`) integrated as a collapsible **Furniture Arrangement Tools** section inside `RRSFurniturePanel`.
- `RRSFurnitureArrangementTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSFurnitureArrangementTests.cs`, 5 EditMode tests).

---

## [0.1.0-phase4c] — 2026-11-29

### Added
- `RRSFurnitureCatalog` (`Assets/RajappanRoomStudio/Editor/RRSFurnitureCatalog.cs`) for Editor-only `.prefab` discovery via `AssetDatabase`, exclusion of non-furniture folders/tokens, keyword-based categorization (`Seating`, `Tables`, `Beds`, `Storage`, `Lighting`, `Kitchen`, `Decorations`, `Furniture`, `Miscellaneous`), and explicit `Refresh`.
- `RRSFurnitureBrowserView` (`Assets/RajappanRoomStudio/Editor/RRSFurnitureBrowserView.cs`) virtualized `ListView` browser using `AssetPreview` thumbnails with `GetMiniThumbnail` fallback and zero scene instantiation.
- Integrated `RRSFurnitureBrowserView` into `RRSFurniturePanel` so selecting a catalog entry populates `Furniture Prefab` for Phase 4A/4B placement.
- `RRSFurnitureCatalogTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSFurnitureCatalogTests.cs`, 3 EditMode tests).

---

## [0.1.0-phase4b] — 2026-11-29

### Added
- `RRSFurniturePlacementSettings` and `FurnitureFootprint` in `RRSFurniturePlacementUtility.cs`.
- Room-local grid snapping (`0.25m` default), rotation snapping (`15°` default), prefab footprint bounds calculation (`MeshFilter` / `Collider` / point fallback), and `IsFootprintWithinRoom` boundary validation.
- Explicit alignment helpers (`AlignSelectedToRoomCenter`, `AlignSelectedToNearestWall`, `AlignSelectedRotationToRoomAxes`) with Undo support.
- Floor grid visualization, `R`-key preview rotation, and snapped footprint validation in `RRSSceneViewFurnitureOverlay`.
- Compact snapping and alignment controls in `RRSFurniturePanel`.
- `RRSFurnitureSnappingTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSFurnitureSnappingTests.cs`, 5 EditMode tests).

---

## [0.1.0-phase4a] — 2026-11-29

### Added
- `RRSRoomRoot.PlacedFurnitureName` (`_RRS_Placed_Furniture`) container support.
- `RRSFurniturePlacementUtility` (`Assets/RajappanRoomStudio/Editor/RRSFurniturePlacementUtility.cs`) for Undo-safe container creation, rotated-room footprint projection, prefab placement, duplication, and deletion.
- `RRSSceneViewFurnitureOverlay` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewFurnitureOverlay.cs`) for wireframe floor-plane placement mode in `SceneView`.
- `RRSFurniturePanel` (`Assets/RajappanRoomStudio/Editor/RRSFurniturePanel.cs`) integrated into `RajappanRoomStudioWindow`.
- `RRSFurniturePlacementTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSFurniturePlacementTests.cs`, 6 EditMode tests).

---

## [0.1.0-phase3e] — 2026-11-29

### Added
- `RRSSceneViewOpeningMath` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewOpeningMath.cs`) for wall-axis, corner, and world-to-offset coordinate math.
- `RRSSceneViewOpeningOverlay` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewOpeningOverlay.cs`) rendering Door/Window outlines, window sill lines, validation highlights, click-to-select dots, and wall-constrained horizontal `Handles.Slider` with Undo.
- Bidirectional opening selection sync between `RRSOpeningsPanel` and `RRSSceneViewOpeningOverlay` in `RajappanRoomStudioWindow`.
- `RRSSceneViewOpeningMathTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSSceneViewOpeningMathTests.cs`, 4 EditMode tests).

---

## [0.1.0-phase3d] — 2026-11-28

### Added
- `RRSOpeningEditorUtility` (`Assets/RajappanRoomStudio/Editor/RRSOpeningEditorUtility.cs`) for Undo-safe Door/Window/Preset creation, removal, non-overlapping offset placement, and filtered `RoomDefinitionValidator` issue lookup.
- `RRSOpeningsPanel` (`Assets/RajappanRoomStudio/Editor/RRSOpeningsPanel.cs`) providing categorized **Doors** and **Windows** foldouts with full property editing, inline validation, and explicit **Regen Walls | Gen Doors | Gen Windows** actions.
- `RRSOpeningManagementTests` (`Assets/RajappanRoomStudio/Tests/Editor/RRSOpeningManagementTests.cs`, 5 EditMode tests).

### Changed
- Refactored `RajappanRoomStudioWindow` to delegate opening management to `RRSOpeningsPanel`.
- Updated `README.md` and `TESTING.md` with Opening Management UI workflow and acceptance criteria.

---

## [0.1.0-phase3c] — 2026-11-28

### Added
- `RRSOpeningPlacementUtility` (`Assets/RajappanRoomStudio/Editor/RRSOpeningPlacementUtility.cs`) shared alignment, prefab instantiation, compatibility warning, and Undo placement helper.
- `RoomWindowGenerator` (`Assets/RajappanRoomStudio/Editor/RoomWindowGenerator.cs`) placing window prefabs into `_Generated_Structure/_Generated_Windows/Window_<OpeningID>` at sill height (`VerticalOffset`) with inward-facing alignment.
- `RoomOpeningPresets` (`Assets/RajappanRoomStudio/Runtime/RoomOpeningPresets.cs`) and **Openings, Doors & Windows** preset/offset/remove UI + **Generate / Regenerate Windows** button in `RajappanRoomStudioWindow`.
- `RoomWindowGeneratorTests` (`Assets/RajappanRoomStudio/Tests/Editor/RoomWindowGeneratorTests.cs`, 4 EditMode tests).

### Changed
- Refactored `RoomDoorGenerator` to delegate to `RRSOpeningPlacementUtility` with zero code duplication.

---

## [0.1.0-phase3b] — 2026-11-28

### Added
- `RoomOpening.Prefab` and `RoomOpening.FlipFacing` on `Assets/RajappanRoomStudio/Runtime/RoomOpening.cs`.
- `RoomDoorGenerator` (`Assets/RajappanRoomStudio/Editor/RoomDoorGenerator.cs`) placing door prefabs into `_Generated_Structure/_Generated_Doors/Door_<OpeningID>` with inward-facing wall alignment, non-destructive dimension/pivot compatibility warnings, missing-prefab warnings, and Undo support.
- **Door Placement** section (**Generate / Regenerate Doors**) in `RajappanRoomStudioWindow`.
- `RoomDoorGeneratorTests` (`Assets/RajappanRoomStudio/Tests/Editor/RoomDoorGeneratorTests.cs`, 5 EditMode tests).

---

## [0.1.0-phase3a] — 2026-11-28

### Added
- `RoomOpening`, `RoomOpeningType` (`Door`, `Window`), and `RoomWallSide` (`North`, `South`, `East`, `West`) in `Assets/RajappanRoomStudio/Runtime/RoomOpening.cs`, stored as `RoomDefinition.Openings`.
- Opening validation in `RoomDefinitionValidator` (IDs, enums, dimensions, bounds, and same-wall overlap detection).
- `WallSegmentationUtility` (`Assets/RajappanRoomStudio/Editor/WallSegmentationUtility.cs`) implementing 2D interval partitioning with vertical coalescing around rectangular openings.
- `RoomOpeningAndSegmentedWallTests` (`Assets/RajappanRoomStudio/Tests/Editor/RoomOpeningAndSegmentedWallTests.cs`, 6 EditMode tests).

### Changed
- Updated `RoomWallGenerator` to emit segmented wall meshes (`Wall_<Side>_Seg_i`) with `BoxCollider`s around openings while keeping 0-opening walls identical to Phase 2C.

---

## [0.1.0-phase2d] — 2026-11-28

### Added
- `RoomCeilingGenerator` (`Assets/RajappanRoomStudio/Editor/RoomCeilingGenerator.cs`) generating `_Generated_Structure/_Generated_Ceiling/Ceiling` at `Y = WallHeight` aligned to the exterior wall perimeter, or removing it cleanly when `GenerateCeiling` is `false`.
- `RoomShellGenerator` (`Assets/RajappanRoomStudio/Editor/RoomShellGenerator.cs`) orchestrating Floor + Walls + Ceiling in a single collapsed Undo operation.
- `RRSFallbackMaterials.ResolveCeilingMaterial` / `GetCeilingFallbackMaterial`.
- Emphasized **Generate Room Shell** button and compact **Floor | Walls | Ceiling** buttons in `RajappanRoomStudioWindow`.
- `RoomCeilingAndShellTests` (`Assets/RajappanRoomStudio/Tests/Editor/RoomCeilingAndShellTests.cs`, 6 EditMode tests).

### Changed
- Refactored `RoomFloorGenerator` and `RoomWallGenerator` with `internal` `manageUndoGroup` parameters so standalone and orchestrated shell Undo both operate as single atomic Undo steps.

---

## [0.1.0-phase2c] — 2026-11-28

### Added
- `RRSBoxMeshBuilder` (`Assets/RajappanRoomStudio/Editor/RRSBoxMeshBuilder.cs`) shared box mesh builder with outward normals and world-meter UVs; `RoomFloorMeshBuilder` now delegates to it.
- `RRSGenerationUtility` (`Assets/RajappanRoomStudio/Editor/RRSGenerationUtility.cs`) shared validation, room root resolution, and container replacement helpers.
- `RoomWallGenerator` (`Assets/RajappanRoomStudio/Editor/RoomWallGenerator.cs`) generating `Wall_North`, `Wall_South`, `Wall_East`, and `Wall_West` inside `_Generated_Structure/_Generated_Walls` with `BoxCollider`s, exterior-aligned thickness, and clean corner capping.
- `RRSFallbackMaterials.ResolveWallMaterial` for URP-compatible neutral wall fallback without creating duplicate assets.
- **Generate / Regenerate Walls** button in `RajappanRoomStudioWindow` under **Geometry Generation**.
- `RoomWallGeneratorTests` (`Assets/RajappanRoomStudio/Tests/Editor/RoomWallGeneratorTests.cs`, 6 EditMode tests).

---

## [0.1.0-phase2b] — 2026-11-28

### Added
- `RoomDefinition.FloorThickness` (`DefaultFloorThickness = 0.1f`) and `RoomDefinitionValidator` check.
- `RoomFloorMeshBuilder` (`Assets/RajappanRoomStudio/Editor/RoomFloorMeshBuilder.cs`) generating local-space procedural slab meshes (`Y = 0` top surface, downward thickness, world-meter UVs, outward normals).
- `RRSFallbackMaterials` (`Assets/RajappanRoomStudio/Editor/RRSFallbackMaterials.cs`) resolving assigned materials or URP-compatible neutral fallback without creating duplicate assets.
- `RoomFloorGenerator` (`Assets/RajappanRoomStudio/Editor/RoomFloorGenerator.cs`) generating/regenerating `_Generated_Structure/_Generated_Floor/Floor` with `BoxCollider`, Undo collapse, and preservation of manual containers.
- **Geometry Generation** section (**Generate / Regenerate Floor**) and `Floor Thickness (m)` field in `RajappanRoomStudioWindow`.
- `RoomFloorGeneratorTests` (`Assets/RajappanRoomStudio/Tests/Editor/RoomFloorGeneratorTests.cs`, 6 tests) and `FloorThickness` assertions in `RoomDefinitionTests`.

---

## [0.1.0-phase2a] — 2026-11-28

### Added
- `RRSRoomRoot` (`Assets/RajappanRoomStudio/Runtime/RRSRoomRoot.cs`) linking `RRS_Room_<RoomName>` scene roots to `RoomDefinition` assets and standard child containers (`_Generated_Structure`, `_Manual_Furniture`, `_Manual_Props`, `_Manual_Clues`, `_Manual_Lighting`).
- `RoomRootManager` (`Assets/RajappanRoomStudio/Editor/RoomRootManager.cs`) with duplicate prevention, active-scene lookup, `Undo` registration, scene dirty marking, and Hierarchy selection.
- **Scene Integration** panel in `RajappanRoomStudioWindow` (`Create Room in Scene`, `Select Existing Room`, live active-scene link status).
- `RoomRootManagerTests` (`Assets/RajappanRoomStudio/Tests/Editor/RoomRootManagerTests.cs`) EditMode test suite (7 tests).

---

## [0.1.0-phase1b] — 2026-11-28

### Added
- `RajappanRoomStudioWindow` (`Assets/RajappanRoomStudio/Editor/RajappanRoomStudioWindow.cs`) built with UI Toolkit.
- Menu item `Tools > Rajappan Room Studio > Open Studio`.
- Header (`Rajappan Room Studio`, `Version: 0.1`, `Room Prototyping Studio`) and Footer (`Rajappan Room Studio | Prototype Tool`).
- Room Management panel with `Create New Room` (`EditorUtility.SaveFilePanelInProject`), `Save Asset`, `RoomDefinition` asset picker, read-only `Room ID`, `Room Name`, and `Room Type`.
- Room Dimensions and Structure panels bound to `RoomDefinition` via `SerializedObject` with `Undo` support and automatic dirty-asset flushing when switching rooms.
- Validation panel displaying live `RoomDefinitionValidator` findings.

---

## [0.1.0-phase1a] — 2026-11-28

### Added
- Assembly isolation under `Assets/RajappanRoomStudio/`:
  - `RajappanRoomStudio.Runtime.asmdef` (pure data & validation, zero `UnityEditor` dependencies)
  - `RajappanRoomStudio.Editor.asmdef` (`Editor` platform only, references `RajappanRoomStudio.Runtime`)
  - `RajappanRoomStudio.Tests.Editor.asmdef` (EditMode NUnit test assembly)
- `RoomType` enum tailored to *Detective Rajappan*'s 1990s Kerala environments.
- `RoomDefinition` `ScriptableObject` with auto-generated `roomId`, sensible defaults (`5m x 4m x 3m`, `0.2m` wall thickness, `generateCeiling = true`), and floor/wall/ceiling material slots.
- `RoomValidationIssue` and `RoomDefinitionValidator` for lightweight data-model validation.
- `RoomDefinitionTests` EditMode NUnit test suite (8 tests).

---

## [0.0.1-planning] — 2026-11-28

### Added
- Created `Assets/RajappanRoomStudio/Documentation/` planning suite:
  - `README.md`: Project overview, 1990s Kerala context, objectives, and status.
  - `ARCHITECTURE.md`: Modular subsystem design, `RoomDefinition` data model, segmented wall opening strategy, investigation decoupling, and technical decisions.
  - `ROADMAP.md`: 8-phase roadmap from `RRS v0.1` MVP to multi-room House Builder.
  - `UI_DESIGN.md`: UI Toolkit + `SceneView` architecture, wireframe, editing modes, and designer workflow.
  - `TESTING.md`: EditMode NUnit test plan and per-phase acceptance criteria.
  - `IMPLEMENTATION_RULES.md`: Strict incremental development guardrails and `v0.1` non-goals.
  - `DEVELOPMENT_LOG.md`: Initial planning session log.
  - `CHANGELOG.md`: Initialized changelog.

### Notes
- No C# source code, `.asmdef` files, scenes, prefabs, or existing project assets were created or modified in this stage.
