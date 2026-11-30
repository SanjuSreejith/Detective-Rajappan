# Rajappan Room Studio (RRS) — Development Log

---

## 2026-11-28 — Session 1: Architecture & Planning

- **Author:** Antigravity (Planning Session)
- **Status:** Planning Complete — **Implementation Not Yet Started**
- **Summary:**
  - Inspected the existing `Detective-Rajappan` Unity project (`6000.3.5f2`, URP `17.3.0`, ProBuilder `6.0.9`, Input System `1.17.0`, AI Navigation `2.0.9`, Test Framework `1.6.0`).
  - Audited existing Editor scripts (`Assets/Editor/GenerateRoomScene.cs`, `GeneratePrototypeHouseScene.cs`, `SetupMaidsRoom.cs`, `Assets/PivotEditor/`), clue/investigation scripts (`ClueData`, `ClueManager`, `PickupableItem`, `OpenableFurniture`, `HouseholdRoomZone`), and asset folders (`Assets/Models/`, `Assets/Objects/`, `Assets/Clues/`, `Assets/Materials/`).
  - Confirmed hero name: **Rajappan / Arjun**.
  - Authored the complete RRS planning and architecture documentation suite under `Assets/RajappanRoomStudio/Documentation/`:
    - `README.md`
    - `ARCHITECTURE.md`
    - `ROADMAP.md`
    - `UI_DESIGN.md`
    - `TESTING.md`
    - `IMPLEMENTATION_RULES.md`
    - `DEVELOPMENT_LOG.md`
    - `CHANGELOG.md`
  - Verified that **zero** gameplay scripts, scenes, prefabs, project settings, or existing assets were modified.
- **Next Recommended Action:** Begin **Phase 1 (RRS v0.1 Foundation)** by creating `Assets/RajappanRoomStudio/Editor/RajappanRoomStudio.Editor.asmdef` and the `RoomDefinition` `ScriptableObject`.

---

## 2026-11-28 — Session 2: Phase 1A — Foundation & Data Model

- **Author:** Antigravity
- **Status:** Phase 1A Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - Created assembly definitions:
    - `Assets/RajappanRoomStudio/Runtime/RajappanRoomStudio.Runtime.asmdef`
    - `Assets/RajappanRoomStudio/Editor/RajappanRoomStudio.Editor.asmdef`
    - `Assets/RajappanRoomStudio/Tests/Editor/RajappanRoomStudio.Tests.Editor.asmdef`
  - Implemented Phase 1A data model & lightweight validation in `Runtime/`:
    - `RoomType.cs` (1990s Kerala house room categories)
    - `RoomDefinition.cs` (`ScriptableObject` with GUID auto-generation, sensible defaults, dimensions, ceiling toggle, material slots)
    - `RoomValidationIssue.cs` & `RoomDefinitionValidator.cs` (stateless validation for ID, name, dimensions, and wall thickness)
  - Implemented 8 EditMode unit tests in `Tests/Editor/RoomDefinitionTests.cs`.
  - Verified C# compilation against `UnityEngine.CoreModule.dll` and `nunit.framework.dll` (`0 Error(s)`). Batchmode Unity test runner exited immediately because Unity Editor `6000.3.5f2` is currently open on the project.

---

## 2026-11-28 — Session 3: Phase 1B — Editor Window Shell

- **Author:** Antigravity
- **Status:** Phase 1B Implemented (Pending interactive UI verification in open Unity Editor)
- **Summary:**
  - Implemented `Assets/RajappanRoomStudio/Editor/RajappanRoomStudioWindow.cs` using UI Toolkit (`EditorWindow` + `SerializedObject` binding).
  - Added menu entry `Tools/Rajappan Room Studio/Open Studio`.
  - Implemented Header (`Rajappan Room Studio`, `Version: 0.1`, `Room Prototyping Studio`), Room Management (`Create New Room` via `EditorUtility.SaveFilePanelInProject`, `Save Asset`, `ObjectField`, `Room ID`, `Room Name`, `Room Type`), Room Dimensions (`Width`, `Length`, `Wall Height`, `Wall Thickness`), Structure (`Generate Ceiling`, `Floor/Wall/Ceiling Material`), Validation Panel (powered by `RoomDefinitionValidator.Validate`), and Footer (`Rajappan Room Studio | Prototype Tool`).
  - Added `Undo.undoRedoPerformed` sync and dirty-asset flushing before switching/creating assets.
  - Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-28 — Session 4: Phase 2A — Scene & Room Root Foundation

- **Author:** Antigravity
- **Status:** Phase 2A Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - Implemented `Assets/RajappanRoomStudio/Runtime/RRSRoomRoot.cs`: lightweight `[DisallowMultipleComponent]` scene marker storing `RoomDefinition`, cached `roomId`, `toolVersion`, and references to `_Generated_Structure`, `_Manual_Furniture`, `_Manual_Props`, `_Manual_Clues`, and `_Manual_Lighting`.
  - Implemented `Assets/RajappanRoomStudio/Editor/RoomRootManager.cs`: safe creation, lookup, duplicate prevention, Hierarchy selection/pinging, `Undo.RegisterCreatedObjectUndo`, and `EditorSceneManager.MarkSceneDirty`.
  - Updated `Assets/RajappanRoomStudio/Editor/RajappanRoomStudioWindow.cs` with a **Scene Integration** section (`Create Room in Scene`, `Select Existing Room`, live scene status, and feedback box) synced via `EditorApplication.hierarchyChanged` and `Undo.undoRedoPerformed`.
  - Added 7 EditMode unit tests in `Assets/RajappanRoomStudio/Tests/Editor/RoomRootManagerTests.cs`.
  - Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-28 — Session 5: Phase 2B — Floor Generator

- **Author:** Antigravity
- **Status:** Phase 2B Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **Coordinate Convention:** Room root local `(0, 0, 0)` is the center of the floor footprint at floor surface level (`Y = 0`). `X` maps to `Width` (`-Width/2..+Width/2`), `Z` maps to `Length` (`-Length/2..+Length/2`), `Y` is vertical, and floor thickness extends downward (`0` to `-FloorThickness`).
  - **Floor Thickness:** Added `RoomDefinition.FloorThickness` (`DefaultFloorThickness = 0.1f`) and positive-finite validation in `RoomDefinitionValidator` instead of overloading `WallThickness`.
  - **Floor Generation Approach:** Implemented `RoomFloorMeshBuilder` (24-vertex procedural box `Mesh` with outward normals, upward `+Y` top-face winding, and world-meter UVs) + `RoomFloorGenerator` generating `_Generated_Structure/_Generated_Floor/Floor` with a lightweight `BoxCollider` (no `MeshCollider`).
  - **Fallback Material Behavior:** Implemented `RRSFallbackMaterials`, which resolves `RoomDefinition.FloorMaterial` when assigned, or falls back to `GraphicsSettings.defaultRenderPipeline.defaultMaterial` (URP Lit default) or a single cached transient neutral material (`HideFlags.HideAndDontSave`) without creating duplicate project assets or mutating global settings.
  - **Regeneration & Undo:** `RoomFloorGenerator` validates via `RoomDefinitionValidator`, requires an existing `RRSRoomRoot` (never auto-creates one), removes only `_Generated_Floor` children via `Undo.DestroyObjectImmediate`, registers the new `_Generated_Floor` via `Undo.RegisterCreatedObjectUndo`, collapses into one Undo group, and marks the scene dirty—leaving `_Manual_*` containers and unrelated scene objects untouched.
  - **Window & Tests:** Added `Floor Thickness (m)` and **Geometry Generation > Generate / Regenerate Floor** to `RajappanRoomStudioWindow`. Added 6 EditMode tests in `RoomFloorGeneratorTests.cs` and updated `RoomDefinitionTests.cs`.
  - **Compilation:** Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-28 — Session 6: Phase 2C — Wall Generator

- **Author:** Antigravity
- **Status:** Phase 2C Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **Wall Positioning & Thickness Convention:** Walls sit **outside** the `Width x Length` interior floor footprint (`Y = 0` to `Y = WallHeight`), preserving exact clear interior room dimensions without extending inward. `Wall_North` (`+Z`) and `Wall_South` (`-Z`) span `Width + 2 * WallThickness` along `X` (positioned at `Z = ±(Length/2 + WallThickness/2)`), while `Wall_East` (`+X`) and `Wall_West` (`-X`) span `Length` along `Z` (positioned at `X = ±(Width/2 + WallThickness/2)`), capping all four corners with zero overlap or z-fighting.
  - **Wall Geometry Implementation:** Extracted shared `RRSBoxMeshBuilder` (24-vertex procedural box mesh with outward normals and world-meter UVs) and `RRSGenerationUtility` (shared validation and container helpers). `RoomWallGenerator` generates `_Generated_Structure/_Generated_Walls/{Wall_North, Wall_South, Wall_East, Wall_West}` with `BoxCollider`s.
  - **Material Fallback:** Extended `RRSFallbackMaterials` with `ResolveWallMaterial` / `GetWallFallbackMaterial`, resolving `RoomDefinition.WallMaterial` or falling back to URP's pipeline default material / a single cached transient neutral wall material without creating duplicate assets.
  - **Regeneration & Undo Behavior:** `RoomWallGenerator` destroys only `_Generated_Walls` via `Undo.DestroyObjectImmediate`, registers the new `_Generated_Walls` via `Undo.RegisterCreatedObjectUndo`, collapses into one Undo group, and marks the scene dirty—leaving `_Generated_Floor`, `_Manual_*` containers, and unrelated scene objects untouched.
  - **Window & Tests:** Added **Generate / Regenerate Walls** to `RajappanRoomStudioWindow` under **Geometry Generation** and added 6 EditMode tests in `RoomWallGeneratorTests.cs`.
  - **Compilation:** Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-28 — Session 7: Phase 2D — Ceiling & Unified Room Shell Generation

- **Author:** Antigravity
- **Status:** Phase 2D Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **Ceiling Geometry (`RoomCeilingGenerator`):** Generates `_Generated_Structure/_Generated_Ceiling/Ceiling` at local `Y = WallHeight`, spanning `(Width + 2 * WallThickness)` by `(Length + 2 * WallThickness)` with `DefaultCeilingThickness = 0.1f` extending upward, `BoxCollider`, world-meter UVs, and `RRSFallbackMaterials.ResolveCeilingMaterial` fallback. When `RoomDefinition.GenerateCeiling` is `false`, skips generation and safely removes any existing `_Generated_Ceiling` via `Undo.DestroyObjectImmediate`.
  - **Unified Room Shell (`RoomShellGenerator`):** Orchestrates `RoomFloorGenerator`, `RoomWallGenerator`, and `RoomCeilingGenerator` via `internal` `manageUndoGroup` overloads so the entire shell generation/regeneration collapses into **one single Unity Undo operation**, while preserving standalone single-step Undo for individual Floor, Wall, and Ceiling buttons.
  - **Window & Tests:** Added emphasized **Generate Room Shell** button and compact **Floor | Walls | Ceiling** row to `RajappanRoomStudioWindow`. Added 6 EditMode tests in `RoomCeilingAndShellTests.cs` (33 total RRS EditMode tests).
  - **Compilation:** Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-28 — Session 8: Phase 3A — Opening System Foundation & Segmented Walls

- **Author:** Antigravity
- **Status:** Phase 3A Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **Opening Data Model (`RoomOpening.cs`, `RoomDefinition.Openings`):** Added serializable `RoomOpening` (`openingId`, `openingType` [Door/Window], `wall` [North/South/East/West], `horizontalOffset`, `width`, `height`, `verticalOffset`).
  - **Opening Coordinate Convention:** `horizontalOffset` is measured from the center of the corresponding wall (`+X` for North/South, `+Z` for East/West); `verticalOffset` is measured upward from floor `Y = 0` (`0` for doors, sill height for windows). Usable opening spans are `[-Width/2, +Width/2]` (North/South) and `[-Length/2, +Length/2]` (East/West) so openings never cut into East/West corner junctions.
  - **Segmentation Algorithm (`WallSegmentationUtility` + `RoomWallGenerator`):** Replaced single-box wall generation with 2D interval grid partitioning and per-column vertical coalescing. Walls with 0 openings still emit a single `Wall_<Side>` mesh; walls with openings emit a `Wall_<Side>` group with non-overlapping `Wall_<Side>_Seg_i` box meshes + `BoxCollider`s.
  - **Opening Validation (`RoomDefinitionValidator`):** Added checks for empty/duplicate `OpeningId`, valid `Wall` and `OpeningType`, finite `HorizontalOffset`, `Width > 0`, `Height > 0`, `VerticalOffset >= 0`, horizontal/vertical wall bounds, and pairwise same-wall overlaps.
  - **Regeneration & Limitations:** Regenerating `_Generated_Walls` preserves `_Generated_Floor`, `_Generated_Ceiling`, `_Manual_*` containers, and unrelated scene objects with Undo support. *Limitations:* No opening UI in `RajappanRoomStudioWindow` yet (inspectable via `RoomDefinition` asset Inspector) and no door/window prefab placement (scheduled for Phase 3B/3C).
  - **Tests & Compilation:** Added 6 EditMode tests in `RoomOpeningAndSegmentedWallTests.cs` (39 total RRS EditMode tests). Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-28 — Session 9: Phase 3B — Door Prefab Placement

- **Author:** Antigravity
- **Status:** Phase 3B Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **Existing Asset Inspection:** Searched `Assets/` for door assets; only `Assets/Models/WarDoor.fbx` and `WarDoor1.fbx` (wardrobe doors per `OpenableFurniture.cs`) exist. No reusable architectural room door prefabs exist in the project yet.
  - **Door Data (`RoomOpening.cs`):** Added `prefab` (`GameObject`) and `flipFacing` (`bool`) directly to `RoomOpening` without duplicating width/height/wall/offset fields.
  - **Alignment Convention (`RoomDoorGenerator.cs`):**
    - Door prefabs are expected to have a **bottom-center pivot** (`local Y = 0` at opening base) and **local `+Z` facing inward** into the room (`FlipFacing = true` rotates `180°` around Y).
    - Placed inside `_Generated_Structure/_Generated_Doors/Door_<OpeningID>` using `PrefabUtility.InstantiatePrefab` (for prefab assets) without modifying or scaling the prefab.
    - Non-destructive compatibility checks emit warnings when a prefab's bounds differ from `Opening.Width`/`Opening.Height` (`> 0.15m`) or its pivot is offset from bottom-center (`> 0.05m`).
  - **Missing Prefab, Regeneration & Undo:** Door openings with `Prefab == null` are skipped with explicit warnings; `Window` openings are ignored. Regeneration replaces only `_Generated_Doors` in a single collapsed Undo group and marks the scene dirty, preserving Floor, Walls, Ceiling, and `_Manual_*` containers.
  - **Window & Tests:** Added **Door Placement > Generate / Regenerate Doors** to `RajappanRoomStudioWindow`. Added 5 EditMode tests in `RoomDoorGeneratorTests.cs` (44 total RRS EditMode tests).
  - **Compilation:** Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-28 — Session 10: Phase 3C — Window Prefab Placement

- **Author:** Antigravity
- **Status:** Phase 3C Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **Existing Asset Inspection:** Searched `Assets/` for window prefabs/models; no architectural window prefabs or models currently exist in the project.
  - **Data Model:** Reused `RoomOpening.Prefab` and `RoomOpening.FlipFacing` (no duplicate fields; Window and Door openings remain isolated per entry). Also added `RoomOpeningPresets` (`StandardInteriorDoor`, `MainEntryDoor`, `DoubleDoor`, `BathroomDoor`, `StandardWindow`, `TallWindow`, `KitchenWindow`, `Ventilator`) and inline preset/offset controls in `RajappanRoomStudioWindow`.
  - **Shared Placement & Window Generator (`RRSOpeningPlacementUtility.cs`, `RoomWindowGenerator.cs`):**
    - Extracted `RRSOpeningPlacementUtility` so `RoomDoorGenerator` and `RoomWindowGenerator` share placement, alignment, `PrefabUtility.InstantiatePrefab`, compatibility warnings, and Undo grouping without duplicating code.
    - **Window Alignment Convention:** Bottom-center pivot at `Y = VerticalOffset` (sill height), local `+Y` vertical up, local `+Z` inward into the room (`FlipFacing = true` rotates `180°` around `Y`).
    - Places `Window_<OpeningID>` under `_Generated_Structure/_Generated_Windows`, ignoring `Door` openings and skipping missing prefabs with warnings.
    - Regeneration replaces only `_Generated_Windows` in a single Undo group, preserving `_Generated_Doors`, `_Generated_Walls`, `_Generated_Floor`, `_Generated_Ceiling`, and `_Manual_*` containers.
  - **Window & Tests:** Added **Generate / Regenerate Windows** to `RajappanRoomStudioWindow` and added 4 EditMode tests in `RoomWindowGeneratorTests.cs` (49 total RRS EditMode tests).
  - **Compilation:** Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-28 — Session 11: Phase 3D — Opening Management UI

- **Author:** Antigravity
- **Status:** Phase 3D Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **Modular Opening Management (`RRSOpeningEditorUtility.cs`, `RRSOpeningsPanel.cs`):**
    - Extracted opening creation (`+ Add Door`, `+ Add Window`, `Add Preset` with non-overlapping offset search), removal, Undo recording, and `RoomDefinitionValidator` issue filtering into `RRSOpeningEditorUtility`.
    - Built `RRSOpeningsPanel` with separate **Doors** and **Windows** sections, persistent `Foldout` cards per opening (exposing read-only `Opening ID`, `Opening Type`, `Wall Side`, `Horizontal Offset`, `Width`, `Height`, `Vertical Offset / Sill`, `Prefab`, `Flip Facing`, and `Remove Opening`), inline validation `HelpBox`es, and explicit **Regen Walls | Gen Doors | Gen Windows** buttons (never auto-regenerating scene geometry on field edits).
  - **Window & Docs:** Integrated `RRSOpeningsPanel` into `RajappanRoomStudioWindow.cs` and updated `README.md`, `TESTING.md`, `DEVELOPMENT_LOG.md`, and `CHANGELOG.md`.
  - **Tests & Compilation:** Added 5 EditMode tests in `RRSOpeningManagementTests.cs` (54 total RRS EditMode tests). Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-29 — Session 12: Phase 3E — SceneView Opening Visualization

- **Author:** Antigravity
- **Status:** Phase 3E Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **SceneView Math (`RRSSceneViewOpeningMath.cs`):** Implemented pure coordinate mapping for wall horizontal axes, inward normals, opening center/corners, and world-to-horizontal-offset conversion.
  - **SceneView Overlay (`RRSSceneViewOpeningOverlay.cs`):** Implemented Editor-only `SceneView.duringSceneGui` visualizer scoped to the active `RoomDefinition`'s `RRSRoomRoot` (registered/unregistered cleanly on Studio `OnEnable`/`OnDisable`). Draws distinct Door (cyan) and Window (amber + dotted sill height line) outlines, red invalid highlights from `RoomDefinitionValidator`, clickable center selection dots, dimension/validation `Handles.Label`, and a wall-constrained `Handles.Slider` with `Undo.RecordObject` (without auto-regenerating geometry).
  - **Bidirectional Selection Sync:** Synchronized `RRSOpeningsPanel` foldout selection and `RRSSceneViewOpeningOverlay` selection inside `RajappanRoomStudioWindow`.
  - **Tests & Docs:** Added 4 EditMode tests in `RRSSceneViewOpeningMathTests.cs` (59 total RRS EditMode tests). Updated `README.md`, `TESTING.md`, `DEVELOPMENT_LOG.md`, and `CHANGELOG.md`.
  - **Compilation:** Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-29 — Session 13: Phase 4A — Furniture Placement Foundation

- **Author:** Antigravity
- **Status:** Phase 4A Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **Furniture Container (`RRSRoomRoot.PlacedFurnitureName`):** Added `_RRS_Placed_Furniture` container directly under `RRS_Room_<RoomName>`, created automatically if missing and preserved across regeneration without touching `_Manual_Furniture` or `_Manual_Props`.
  - **Placement Utility (`RRSFurniturePlacementUtility.cs`):** Implemented Undo-safe `EnsurePlacedFurnitureContainer`, `PlaceFurniture` (with `PrefabUtility.InstantiatePrefab`), rotated-room floor plane ray projection (`TryProjectRayOntoRoomFloor`), footprint bounds validation, and selection-restricted `DuplicateSelectedFurniture` / `DeleteSelectedFurniture`.
  - **SceneView Placement (`RRSSceneViewFurnitureOverlay.cs`):** Implemented Editor-only `SceneView.duringSceneGui` mode drawing the room footprint and a lightweight wireframe bounds preview (zero persistent scene preview objects), placing on left-click within bounds and cancelling on `Esc`/right-click/window close.
  - **Studio UI (`RRSFurniturePanel.cs`):** Added **Furniture Placement** section to `RajappanRoomStudioWindow` with target room indicator, `Furniture Prefab` field, **Place Furniture (SceneView)**, **Cancel**, **Place at Room Center**, and **Duplicate Selected / Delete Selected** controls.
  - **Limitations:** No asset catalog/category browser, grid snapping, or furniture collision avoidance yet (deferred to Phase 4B+).
  - **Tests & Docs:** Added 6 EditMode tests in `RRSFurniturePlacementTests.cs` (65 total RRS EditMode tests). Updated `README.md`, `TESTING.md`, `DEVELOPMENT_LOG.md`, and `CHANGELOG.md`.
  - **Compilation:** Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-29 — Session 14: Phase 4B — Furniture Snapping & Placement Constraints

- **Author:** Antigravity
- **Status:** Phase 4B Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **Snapping Settings (`RRSFurniturePlacementSettings`):** Centralized `EnableGridSnap` (`true`), `GridSize` (`0.25m`), `ShowGrid` (`true`), `EnableRotationSnap` (`true`), and `RotationIncrement` (`15°`).
  - **Snapping & Footprint Constraints (`RRSFurniturePlacementUtility`):** Added room-local `SnapLocalPosition`, `SnapYaw`, `SnapLocalRotation`, `ComputePrefabLocalFootprint` (inspecting `MeshFilter.sharedMesh` bounds and `Collider` fallbacks without instantiating or modifying prefabs), and rotated-footprint boundary validation `IsFootprintWithinRoom` (falling back to pivot check for empty prefabs).
  - **SceneView Preview (`RRSSceneViewFurnitureOverlay`):** Added floor grid rendering, `R`-key rotation during placement, snapped rotated wireframe bounds preview, and clear valid/invalid boundary labels without interfering with `RRSSceneViewOpeningOverlay` or Unity's native Move/Rotate tools.
  - **Alignment Helpers & UI (`RRSFurniturePanel`):** Added compact Grid/Rotation snap controls and explicit **Align Center**, **Nearest Wall**, and **Align 90°** actions (with `Undo.RecordObject`). *Limitation:* Nearest-wall alignment uses local bounding-box extents, so prefabs with non-standard off-center pivots align by their `LocalCenter` bounds.
  - **Tests & Docs:** Added 5 EditMode tests in `RRSFurnitureSnappingTests.cs` (70 total RRS EditMode tests). Updated `README.md`, `TESTING.md`, `DEVELOPMENT_LOG.md`, and `CHANGELOG.md`.
  - **Compilation:** Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-29 — Session 15: Phase 4C — Furniture Catalog & Prefab Browser

- **Author:** Antigravity
- **Status:** Phase 4C Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **Prefab Discovery (`RRSFurnitureCatalog`):** Scans `Assets/` via `AssetDatabase.FindAssets("t:Prefab")` only on browser expand or explicit **Refresh** (never on UI repaint). Excludes `Packages/`, `Editor/`, `Scripts/`, `Materials/`, `Scenes/`, `TextMesh Pro/`, `RealisticRain/`, `_Recovery/`, `Test*/`, `Dialogue/`, `Resources/`, `RajappanRoomStudio/`, and non-furniture tokens (`canvas`, `slider`, `player`, `enemy`, etc.).
  - **Categorization:** Assigns `Seating`, `Tables`, `Beds`, `Storage`, `Lighting`, `Kitchen`, `Decorations`, `Furniture`, or `Miscellaneous` via folder/name keywords, with `All` filter always available.
  - **Virtualized Browser UI (`RRSFurnitureBrowserView`):** Uses UI Toolkit `ListView` so only visible rows request `AssetPreview.GetAssetPreview` (with non-blocking async poll and `GetMiniThumbnail` fallback, zero scene instantiation). Selecting an entry populates `RRSFurniturePanel`'s `Furniture Prefab` for Phase 4A/4B placement.
  - **Limitations:** Currently discovers `.prefab` assets (`t:Prefab`); raw `.fbx` models in `Assets/Models/` and `Assets/Objects/` must be wrapped as `.prefab`s to appear in the catalog.
  - **Tests & Docs:** Added 3 EditMode tests in `RRSFurnitureCatalogTests.cs` (73 total RRS EditMode tests). Updated `README.md`, `TESTING.md`, `DEVELOPMENT_LOG.md`, and `CHANGELOG.md`.
  - **Compilation:** Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-29 — Session 16: Phase 4D — Furniture Arrangement & Alignment Tools

- **Author:** Antigravity
- **Status:** Phase 4D Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **Selection Filtering (`RRSFurnitureArrangementUtility.GetSelectedFurnitureInRoom`):** Integrates with Unity's `Selection.gameObjects` and `Selection.activeGameObject` (reference object, falling back to `selected[0]`), strictly filtering to objects inside the active `RRSRoomRoot._RRS_Placed_Furniture` container.
  - **Alignment, Distribution & Spacing:** Implemented bounds-aware room-local `Left`, `Right`, `Front`, `Back`, `CenterX`, `CenterZ`, and `RoomCenter` alignment; deterministic `DistributeSelected` along X/Z (3+ objects, preserving outermost objects and Y); and `SpaceSelected` along X/Z (2+ objects).
  - **Rotation & Wall Arrangement:** Implemented room-local relative (`-90°`, `+90°`) and absolute (`0°`, `90°`, `180°`, `270°`) yaw tools, plus bounds-aware `ArrangeSelectedAgainstWall` (`North`, `South`, `East`, `West`) and `ArrangeSelectedToNearestWall` with adjustable wall offset and optional inward orientation. *Limitation:* Wall offset alignment uses local bounding-box extents (or `0` fallback when no MeshFilter/Collider exists), so off-center pivots align by their bounds center.
  - **Undo & UI (`RRSFurnitureArrangementView`):** All operations group into single atomic `Undo.RecordObject` steps and mark the scene dirty. Embedded a collapsible **Furniture Arrangement Tools** section in `RRSFurniturePanel` with selection count and context-aware button enabling.
  - **Tests & Docs:** Added 5 EditMode tests in `RRSFurnitureArrangementTests.cs` (78 total RRS EditMode tests). Updated `README.md`, `TESTING.md`, `DEVELOPMENT_LOG.md`, and `CHANGELOG.md`.
  - **Compilation:** Verified C# compilation (`0 Warning(s)`, `0 Error(s)`) against Unity `6000.3.5f2` managed assemblies.

---

## 2026-11-29 — Session 17: MeshCraft Procedural Modeling Integration

- **Author:** Antigravity
- **Status:** Implemented (Pending EditMode Test Runner execution in open Unity Editor)
- **Summary:**
  - **Optional Package Integration (`RajappanRoomStudio.Editor.asmdef`, `RajappanRoomStudio.Tests.Editor.asmdef`):** Added `MeshCraft.Runtime` reference with `versionDefines` (`com.meshcraft.procedural-modeling` -> `RRS_HAS_MESHCRAFT`) so RRS integrates cleanly when MeshCraft is installed and still compiles if removed.
  - **MeshCraft Bridge (`RRSMeshCraftIntegration.cs` & `RRSMeshCraftSection.cs`):** Added collapsible **MeshCraft Procedural Shapes** section in `RRSFurniturePanel` allowing users to generate any `MeshCraftShapeType` (`Cube`, `RoundedCube`, `Cylinder`, `Pillar`, `Plane`, `Stairs`, `Wall`, `CustomProfile`) directly into `_RRS_Placed_Furniture` (respecting snapping, footprint bounds, `BoxCollider`, URP fallback material, and Undo), **Adopt Selected MeshCraft Object** from the scene into the active room, and **Open MeshCraft Window** for live face editing/Booleans/UV Studio.
  - **Tests:** Added 3 EditMode tests in `RRSMeshCraftIntegrationTests.cs` (81 total RRS EditMode tests). Verified C# compilation (`0 Warning(s)`, `0 Error(s)`).
  - **Optional Auto-Editable Shell:** Added `RoomDefinition.GenerateAsMeshCraftObjects` (default `false`), **Make MeshCraft Editable (Optional)** toggle in the **Structure** panel, and `RRSMeshCraftIntegration.AttachEditableMeshIfEnabled` inside `RoomFloorGenerator`, `RoomWallGenerator`, and `RoomCeilingGenerator` (attaching `MeshCraftEditableMesh` with `Floor`/`Wall`/`Box` UV projection). Added 2 EditMode tests (83 total RRS EditMode tests).

---

### Session — Phase 4E: Room Layout Validation (2026-11-30)
- **Diagnostic Layout Validator (`RRSLayoutValidator`):** Implemented non-destructive room-local validation over `_RRS_Placed_Furniture` supporting rotated/translated room roots, collider-first (`BoxCollider`, `SphereCollider`, `CapsuleCollider`, `MeshCollider`) with `MeshFilter` fallback (`Info` when neither exists), room boundary checks (`Error` / `Warning`), pairwise AABB overlap checks (`Warning`, ignoring compound child colliders on the same furniture item), door/window clearance zone checks (`Warning`, respecting window sill height), and perimeter wall intersection checks (`Warning`).
- **Validation UI & SceneView Highlights:** Added `RRSLayoutValidationPanel` (**Room Layout Validation** in `RajappanRoomStudioWindow`) with explicit **Validate Room** / **Clear Results** buttons, **SceneView Highlights** toggle (`RRSSceneViewValidationOverlay`), **Group by Object** toggle, and **Select** / **Focus** buttons.
- **EditMode Tests:** Added `RRSLayoutValidationTests.cs` (11 tests, bringing RRS EditMode suite to 94 tests).

---

### Session — Phase 5B: Room Duplication & Multi-Room Workflow (2026-11-30)
- **Safe Room Duplication (`RRSRoomDuplicationUtility`):** Implemented `DuplicateRoom`, `CloneRoomDefinition`, `BuildUniqueRoomName`, and `GetDefaultDuplicateOffset` with fresh `RoomId`s, deep-copied `RoomOpening`s (fresh `OpeningId`s), `AssetDatabase.GenerateUniqueAssetPath` persistence, container rebinding on the duplicated `RRSRoomRoot`, Undo registration, and graceful handling of missing `RoomDefinition` references.
- **Multi-Room Scene Management (`RoomRootManager`, `RRSMultiRoomPanel`):** Added `RoomRootManager.FindAllRoomRootsInScene` and `FocusRoomInSceneView`, plus the **Scene Rooms & Duplication** panel in `RajappanRoomStudioWindow` with **Select**, **Ping**, **Focus**, **Set Dup Source**, **Refresh Rooms**, **+ Create Room**, and inline duplicate name/offset controls.
- **EditMode Tests:** Added `RRSPhase5BRoomDuplicationTests.cs` (8 tests, bringing RRS EditMode suite to 102 tests).

---

### Session — Phase 5C: Spatial Layout & Scene Planning (2026-11-30)
- **Footprint Math & 2D SAT Conflict Detection (`RRSLayoutPlannerUtility`):** Implemented oriented footprint corner calculation, 2D SAT overlap + configurable proximity detection for rotated rooms, XZ/Yaw snapping reusing `RRSFurniturePlacementUtility`, and Undo-safe room root move/rotate helpers.
- **SceneView Layout Overlay (`RRSSceneViewLayoutOverlay`):** Added toggleable non-persistent 2D footprint rendering (room name, type, dimensions, North orientation arrow, conflict highlights), click-to-select, XZ `Slider2D` + Yaw `Disc` handles, and **Top-Down View** framing.
- **Studio UI Integration (`RRSMultiRoomPanel`, `RajappanRoomStudioWindow`):** Added the **Spatial Layout Planner (Phase 5C)** controls and synchronized selection/cleanup callbacks.
- **EditMode Tests:** Added `RRSPhase5CLayoutPlannerTests.cs` (10 tests, bringing RRS EditMode suite to 112 tests).

---

### Session — Phase 5D: Room Connections & Doorway Planning (2026-11-30)
- **Connectivity Graph & Detection (`RRSRoomConnectivityUtility`):** Implemented transient doorway connectivity graph (`RoomConnectivityGraph`, `RoomDoorEndpoint`, `RoomDoorConnection`, `RoomConnectivityWarning`, `RoomConnectionTolerances`) reusing `RRSSceneViewOpeningMath` in world space for rotated/translated room roots.
- **SceneView & Studio UI (`RRSSceneViewLayoutOverlay`, `RRSConnectionsPanel`, `RajappanRoomStudioWindow`):** Added toggleable connection lines, unmatched-door discs, isolated-room labels, and on-demand **Analyze Connections** UI with **Select** / **Ping** actions.
- **EditMode Tests:** Added `RRSPhase5DConnectivityTests.cs` (11 tests, bringing RRS EditMode suite to 123 tests).

---

### Session — Phase 6A: Rajappan Room Studio UI/UX Overhaul (2026-11-30)
- **Design System & Overview (`RRSUIStyles`, `RRSOverviewPanel`):** Added unified dark-editor UI Toolkit helpers and an Overview Dashboard with scene summary, active room card, quick actions, and context-aware selection shortcuts.
- **6-Section Navigation (`RajappanRoomStudioWindow`):** Replaced the single long `ScrollView` with a compact header + 6-section sidebar (**Overview**, **Room**, **Openings**, **Furniture**, **Layout**, **Analysis**) using `DisplayStyle` visibility switching to preserve `SerializedObject` bindings and panel state.
- **EditMode Tests:** Added `RRSPhase6AUITests.cs` (3 tests, bringing RRS EditMode suite to 126 tests).

---

### Session — Phase 6B: Architectural Wall Editing & Construction Tools (2026-11-30)
- **Per-Wall Data & Validation (`RoomWallConfig`, `RoomDefinition`, `RoomDefinitionValidator`):** Added per-wall enabled, label, height, thickness, and material overrides with global inheritance, plus validation for override bounds, disabled walls with openings, and opening height vs wall height override.
- **Wall Generation (`RoomWallGenerator`):** Extended `BuildWallSpecs` for per-wall resolved dimensions/materials/enabled state and added `RegenerateSingleWall` with Undo support.
- **UI & SceneView (`RRSWallEditorPanel`, `RRSSceneViewWallOverlay`):** Added 4-wall selector, override/reset controls, and toggleable SceneView wireframe wall selection synchronized with the Room tab.
- **EditMode Tests:** Added `RRSPhase6BWallEditingTests.cs` (7 tests, bringing RRS EditMode suite to 133 tests).

---

### Session — Phase 6C: Advanced Door & Window Construction (2026-11-30)
- **Construction Data & Presets (`RoomOpeningConstruction`, `RoomOpening`, `RoomOpeningPresets`):** Added `RoomOpeningFrameConfig`, `RoomOpeningTrimConfig`, `RoomDoorThresholdConfig`, optional `Notes`, 7 new `RoomOpeningPreset`s (`NarrowDoor`, `WideDoor`, `GuestRoomDoor`, `SmallWindow`, `LargeWindow`, `KeralaTraditionalWindow`, `HighWindow`), and `ApplyPreset`.
- **Placement & Validation (`RRSOpeningPlacementUtility`, `RoomDefinitionValidator`):** Added optional Frame/Trim/Threshold prefab instantiation, per-wall thickness positioning, and construction validation.
- **UI & SceneView (`RRSOpeningsPanel`, `RRSSceneViewOpeningOverlay`):** Added per-opening preset application, contextual Frame/Trim/Threshold controls (threshold hidden for Windows), and SceneView Height + Sill Height handles.
- **EditMode Tests:** Added `RRSPhase6COpeningConstructionTests.cs` (7 tests, bringing RRS EditMode suite to 140 tests).

---

### Session — Phase 6D: Architectural Details & Interior Construction Elements (2026-11-30)
- **Data Model & Validation (`RoomArchitecturalDetails`, `RoomDefinitionValidator`):** Added `RoomSkirtingConfig`, `RoomCorniceConfig`, `RoomWallTrimConfig`, `RoomPillarConfig`, and `RoomBeamConfig` under `RoomDefinition.ArchitecturalDetails`, plus dimension/boundary/disabled-wall validation.
- **Generator (`RRSArchitecturalDetailsGenerator`):** Implemented procedural & prefab-override generation under `_Generated_ArchitecturalDetails/{Skirting, Cornices, WallTrim, Pillars, Beams}` with opening interval subtraction, Undo support, and clean regeneration.
- **UI & SceneView (`RRSArchitecturalDetailsPanel`, `RRSSceneViewDetailsOverlay`, `RajappanRoomStudioWindow`):** Added the **Details** sidebar section and toggleable SceneView Pillar/Beam selection + `PositionHandle`/`Disc` editing.
- **EditMode Tests:** Added `RRSPhase6DArchitecturalDetailsTests.cs` (7 tests, bringing RRS EditMode suite to 147 tests).

---

### Session — Phase 6E: Floor Design & Surface Customization (2026-11-30)
- **Data Model & Validation (`RoomFloorSurfaceConfig`, `RoomDefinitionValidator`):** Added `RoomFloorSurfaceSettings` (`Standard`, `Tiled`, `Patterned`; `Grid`, `OffsetBrick`, `Diagonal`; tile/grout dimensions, rotation, materials) and `RoomFloorZoneConfig`, plus validation for tile/grout dimensions, out-of-bounds zones, and overlapping zones.
- **Mesh Builder & Generator (`RoomFloorSurfaceMeshBuilder`, `RoomFloorGenerator`):** Implemented single-mesh dual-submesh tile/grout generation with 2D Sutherland-Hodgman polygon clipping (capped at `2500` tiles) and zone overlay generation, preserving `Standard` floor compatibility.
- **UI & SceneView (`RRSFloorSurfacePanel`, `RRSSceneViewFloorOverlay`, `RajappanRoomStudioWindow`):** Added the **Floor** sidebar section and toggleable SceneView pattern grid + zone move/rotate handles.
- **EditMode Tests:** Added `RRSPhase6EFloorSurfaceTests.cs` (5 tests, bringing RRS EditMode suite to 152 tests).

---

### Session — Phase 6F: Ceiling Design & Interior Ceiling Systems (2026-11-30)
- **Data Model & Validation (`RoomCeilingDesignConfig`, `RoomDefinitionValidator`):** Added `RoomCeilingStyle` (`Flat`, `Beam`, `Panel`, `Inset`, `Decorative`), height override, thickness, style-specific settings, and validation rules.
- **Mesh Builder & Generator (`RoomCeilingDesignMeshBuilder`, `RoomCeilingGenerator`):** Implemented combined-mesh generation for Beam, Panel, Inset, and Decorative ceilings under `_Generated_Ceiling`, preserving `Flat` ceiling compatibility and Undo.
- **UI & SceneView (`RRSCeilingDesignPanel`, `RRSSceneViewCeilingOverlay`, `RajappanRoomStudioWindow`):** Added the **Ceiling** sidebar section (contextual to selected style) and toggleable SceneView ceiling guides + Inset resize handles.
- **EditMode Tests:** Added `RRSPhase6FCeilingTests.cs` (7 tests, bringing RRS EditMode suite to 159 tests).

---

### Session — Phase 6G: Wall Surface Design & Material Editing (2026-11-30)
- **Data Model & Validation (`RoomWallSurfaceConfig`, `RoomWallConfig`, `RoomDefinitionValidator`):** Added `RoomWallFinishMode` (`StandardPainted`, `TexturedWallpaper`, `TwoTone`, `Paneled`), `RoomWallPanelStyle`, `RoomWallSurfaceSectionConfig`, and surface/section validation rules.
- **Builder & Generator (`RoomWallSurfaceBuilder`, `RoomWallGenerator`):** Implemented opening-aware two-tone segment splitting + transition trim, combined paneling mesh, UV tiling, and feature surface sections while preserving `StandardPainted` compatibility.
- **UI & SceneView (`RRSWallSurfacesPanel`, `RRSSceneViewWallSurfaceOverlay`, `RajappanRoomStudioWindow`):** Added the **Wall Surfaces** sidebar section and toggleable SceneView split-line preview + section positioning handles.
- **EditMode Tests:** Added `RRSPhase6GWallSurfaceTests.cs` (7 tests, bringing RRS EditMode suite to 166 tests).

---

### Session — Phase 6H: Room Visual Polish & Material Library (2026-11-30)
- **Data Model (`RRSMaterialLibrary`):** Added `RRSMaterialEntry`, `RRSMaterialPreset` (`EntireRoom`, `Walls`, `Floor`, `Ceiling`, `Details`), and `FilterEntries`.
- **Utility & UI (`RRSMaterialLibraryUtility`, `RRSMaterialLibraryPanel`, `RajappanRoomStudioWindow`):** Added on-demand project material scanning, cached `AssetPreview` thumbnails, unified 17-target assignment with `Undo`, preset save/apply, missing-reference warnings, and the **Materials** sidebar tab.
- **EditMode Tests:** Added `RRSPhase6HMaterialLibraryTests.cs` (5 tests, bringing RRS EditMode suite to 171 tests).

---

### Session — Phase 7A: Lighting & Atmosphere Tools (2026-11-30)
- **Data Model & Validation (`RoomLightingConfig`, `RRSLightingPresetAsset`, `RoomDefinitionValidator`):** Added `RoomLightEntry` (`Point`, `Spot`, `Directional`, `Area`), Kelvin presets, built-in preset enum, and intensity/range/angle/bounds/advisory-count validation.
- **Generator & SceneView (`RRSLightingGenerator`, `RRSSceneViewLightingOverlay`, `RRSLightingPanel`):** Implemented `_RRS_Lighting` generation preserving `_Manual_Lighting`, optional fixture prefab instantiation, 6 built-in presets, custom preset asset save/apply, **Lighting** tab, and SceneView range/cone guides + handles.
- **EditMode Tests:** Added `RRSPhase7ALightingTests.cs` (6 tests, bringing RRS EditMode suite to 177 tests).

---

### Session — Phase 7B: Furniture & Interior Decoration Workflow (2026-11-30)
- **Unified Catalog (`RRSFurnitureCatalog`):** Added `Props` and `WallDecorations` categories, `Tags`, `DefaultPlacementMode`, and `DefaultScale`.
- **Placement Modes & Grouping (`RRSDecorationPlacementUtility`, `RRSDecorationView`, `RRSLayoutValidator`):** Implemented `Floor`, `Wall`, `Ceiling`, `Surface`, and `Free` placement modes, `Undo`-safe grouping/ungrouping, and vertical room-height validation warnings.
- **EditMode Tests:** Added `RRSPhase7BDecorationTests.cs` (4 tests, bringing RRS EditMode suite to 181 tests).

---

### Session — Phase 7C: Scene Polish & Composition (2026-11-30)
- **Tool Coordinator & Composition (`RRSSceneViewToolCoordinator`):** Added centralized active-tool mutual exclusion, `RRSSceneViewStyles` palette, reversible `IsolateRoom` / `RestoreAllRooms`, and `ToggleContainerVisibility`.
- **SceneView HUD & Window Integration (`RRSSceneViewToolbarOverlay`, `RajappanRoomStudioWindow`):** Added the compact SceneView toolbar with `Escape` cancellation, header active-tool badge, and automatic isolation cleanup in `OnDisable()`.
- **EditMode Tests:** Added `RRSPhase7CScenePolishTests.cs` (4 tests, bringing RRS EditMode suite to 185 tests).

---

### Session — Phase 8A: House-Level Workflow (2026-11-30)
- **Data Model & Validation (`HouseDefinition`, `HouseDefinitionValidator`):** Added `HouseDefinition` (`HouseId`, `HouseName`, `Description`, `Thumbnail`, `HousePresetType`, `HouseMetadata`, `HouseSettings`, `Rooms`, schema/tool version) while keeping `RoomDefinition` independent.
- **House Management & UI (`RRSHouseManager`, `RRSHouseValidator`, `RRSHousePanel`, `RajappanRoomStudioWindow`):** Added the **House** sidebar section with House Overview dashboard, House Room List (with non-destructive association/removal, duplication, spawn, select/ping/focus), Spatial Layout & Connectivity integration, severity-based House Validation, and optional `Undo`-safe `RRS_House_<Name>` hierarchy grouping.
- **EditMode Tests:** Added `RRSPhase8AHouseWorkflowTests.cs` (5 tests, bringing RRS EditMode suite to 190 tests).

---

### Session — Phase 8B: Export & Integration (2026-11-30)
- **Export Pipeline (`RRSExportConfig`, `RRSExportValidator`, `RRSExportUtility`):** Implemented non-destructive export for individual rooms, selected rooms, and complete houses in `SceneHierarchy`, `PrefabAsset`, and `DuplicateCopy` modes, with pre-export validation, dry-run hierarchy preview, prefab-link preservation, and temporary preview exclusion.
- **UI Integration (`RRSExportPanel`, `RajappanRoomStudioWindow`):** Added the **Export** sidebar section with scope/mode controls, destination browser, inclusion toggles, validation report, hierarchy preview, and **Locate Exported**.
- **EditMode Tests:** Added `RRSPhase8BExportTests.cs` (4 tests, bringing RRS EditMode suite to 194 tests).

---

### Session — Phase 9: Final QA, Stability & Release Readiness (2026-11-30)
- **System & Assembly Audit:** Verified `RajappanRoomStudio.Runtime` has zero `UnityEditor` dependencies, zero `FindObjectsOfType`/`FindObjectsByType` calls across Editor scripts, and full `OnDisable()` unsubscription across all 11 `SceneView.duringSceneGui` overlays.
- **Stability & Performance Fixes (`RajappanRoomStudioWindow`):** Added `toolCoordinator?.DeactivateAllTools()` in `OnDisable()` and scoped `HandleHierarchyChanged` / `HandleSelectionChanged` refreshes to the currently active `RRSStudioSection` (with on-demand refresh in `SelectSection`) to eliminate hidden-tab rebuilds and redundant scene scans.
- **Release Readiness (`RELEASE_READINESS.md`):** Created the consolidated release guide and checklist covering all workflows, data safety, known limitations, and verification status.

---

### Session — Phase 10: Optional Architectural Mesh Cutting, UV Tools & Construction Optimization (2026-11-30)
- **Mesh Cutting (`RRSMeshCuttingUtility`, `RRSSceneViewMeshCutOverlay`):** Implemented non-destructive rectangular door/window/custom mesh cutting via 4-strip triangle clipping + interior reveal faces, repeated cuts, `Undo`, `MeshCollider` sync, and SceneView preview/handles.
- **Mesh Merge, UV Toolkit & Optimization (`RRSMeshMergeUtility`, `RRSUVToolkitUtility`, `RRSMeshOptimizationUtility`, `RRSArchitecturalToolsPanel`):** Added **Arch Tools** tab (`RRSStudioSection.ArchTools`) with selective merging, Continuous Wall UVs, UV diagnostics, category optimization/restoration, material/collider audits, and baseline/delta performance analysis.
- **EditMode Tests & Docs:** Added `RRSPhase10ArchMeshToolsTests.cs` (5 tests; 199 total RRS EditMode tests) and `ARCHITECTURAL_MESH_TOOLS.md`.

---

### Session — MeshCraft ↔ RRS Integration Repair (2026-11-30)
- **Root Cause Fixed:** `RRSMeshCraftIntegration.AttachEditableMeshIfEnabled` previously attached `MeshCraftShape` (which overwrote RRS geometry with a centered Cube), `MeshCraftWindow.HandleSelectionChanged` did not recognize `MeshCraftEditableMesh` as a primary editable target, and RRS regeneration silently destroyed MeshCraft-edited walls.
- **Repair:** Switched architectural attachment/handoff to `MeshCraftEditableMesh` preserving `SourceMesh`, added `Send Selected RRS Mesh to MeshCraft` & `Restore RRS Original Mesh` in `RRSMeshCraftSection`, updated `MeshCraftWindow.HandleSelectionChanged`, and hooked `PreserveCustomizedMeshCraftObjects` into `RRSGenerationUtility.RemoveExistingChildContainers`.
- **Tests:** Updated `RRSMeshCraftIntegrationTests.cs` (+2 new integration tests; 201 total RRS EditMode tests).
