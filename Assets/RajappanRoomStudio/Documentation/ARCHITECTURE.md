# Rajappan Room Studio (RRS) — System Architecture

**Target Unity Version:** `6000.3.5f2`  
**Render Pipeline:** Universal Render Pipeline (`com.unity.render-pipelines.universal` `17.3.0`)  
**Key Installed Packages:** `com.unity.probuilder` (`6.0.9`), `com.unity.ai.navigation` (`2.0.9`), `com.unity.inputsystem` (`1.17.0`), `com.unity.test-framework` (`1.6.0`), `com.unity.modules.uielements` (`1.0.0`).

---

## 1. Existing Project Context & Constraints

An inspection of `Detective-Rajappan` established the following verified facts that shape RRS:

1. **Protagonist & Setting:** First-person detective game set in 1990s Kerala; the hero is **Rajappan / Arjun**.
2. **Existing Assembly Pattern:** `Assets/PivotEditor/` demonstrates the project's clean modular pattern: separate `Runtime` (`.Runtime.asmdef`) and `Editor` (`.Editor.asmdef`) assemblies, with Editor windows and `SceneView` tools. By contrast, `Assets/Editor/` contains legacy one-off scene builders (`GenerateRoomScene.cs`, `GeneratePrototypeHouseScene.cs`, `SetupMaidsRoom.cs`). RRS will follow the modular `.asmdef` pattern under `Assets/RajappanRoomStudio/`.
3. **Existing Assets:**
   - **Models (`Assets/Models/`):** Traditional Kerala props (`Ammikall.fbx`, `DrawerMesha.fbx`, `Kindi.fbx`, `Kooja.fbx`, `MannennaVilakk.fbx`, `Pathayam.fbx`, `Petrolmax.fbx`, `PinjanamBowl.fbx`, `TransistorRadio.fbx`, `Trunk.fbx`, `WeavedChair.fbx`, `safe.fbx`, `WarDoor.fbx`, `WarDoor1.fbx`).
   - **Objects (`Assets/Objects/`):** PBR prop/furniture `.fbx` models (`WoodenTable_01_1k.fbx`, `GothicBed_01_1k.fbx`, `GothicCabinet_01_1k.fbx`, `Lantern_01_1k.fbx`, `alarm_clock_01_1k.fbx`, `binder_notebook_1k.fbx`, etc.).
   - **Materials (`Assets/Materials/`):** `RM_Wall.mat`, `RM_Floor.mat`, `RM_Wood.mat`, `RM_Brass.mat`, `RM_Clay.mat`, `RM_Glass.mat`, `Wall&FloorTexture1K/`, `Tiles066_1K-JPG/`, etc.
   - **Clues (`Assets/Clues/`):** Organized clue prefabs under `BigBrotherClues/`, `MaidClues/`, `MillMangerClues 1/` following naming conventions like `B_C-1.prefab`, `B_MC-1.prefab`, `B_UC-1.prefab`, `M_MC-1.prefab`.
   - **Gap Identified:** No dedicated reusable architectural door or window prefabs were found in `Assets/Prefabs/` (`WarDoor.fbx`/`WarDoor1.fbx` are wardrobe doors). RRS's Door and Window systems must support registering prefabs once created, and fall back gracefully to placeholder frames/openings when prefabs are unassigned.
4. **Existing Investigation & Room Scripts (`Assets/Scripts/`):**
   - `ClueData` (`DetectiveBoard/ClueDetails.cs`): `id`, `displayName`, `clueTag` (`B_MC`, `B_C`, `B_UC`, `MM_MC`, `MM_C`, `MM_UC`, `M_MC`, `M_C`, `M_UC`), `isUseless`, `isMainClue`, `isSuspect`, `discoveryLocation`, `detectiveNotes`.
   - `ClueManager` (`DetectiveBoard/ClueManager.cs`): Discovered clue tracking by `clueId`.
   - `PickupableItem` (`Interaction/pickupableItem.cs`): `itemName`, `clueId`, `canStore`.
   - `OpenableFurniture` (`Interaction/OpenableFurniture.cs`): `Rotate`/`Slide` motion, `isLocked`, `autoOpenForNPC`.
   - `HouseholdRoomZone` (`AICharacter/HouseholdRoomZone.cs`): `roomName`, `privacy` (`CommonArea`, `SemiPrivate`, `Private`, `Restricted`), `owner` (`HouseholdResidentAI`), `puzzleInteractionBehaviours`.

---

## 2. High-Level Modular Architecture

RRS is split into an **Editor-only** assembly (`RajappanRoomStudio.Editor.asmdef`) and an optional, minimal **Runtime marker/metadata** assembly (`RajappanRoomStudio.Runtime.asmdef`) only if lightweight scene markers are needed in builds (e.g., `RrsGeneratedNode` or `RrsRoomRoot` with zero gameplay logic). In **v0.1**, even scene markers can be editor-only or minimal `MonoBehaviour` tags stripped/ignored at runtime.

```mermaid
flowchart TD
    UI["Room Studio UI (UI Toolkit + SceneView)"] --> Core["Room Studio Controller / Session"]
    Core --> Data["Room Data Model (ScriptableObject: RoomDefinition)"]
    Core --> Gen["Geometry Generator (Floor, Walls, Ceiling, Openings)"]
    Core --> SceneMgr["Scene Manager (Tracking, Regeneration, Undo)"]
    Core --> Cat["Asset Catalogue (Prefab Index & Preview Cache)"]
    Core --> Val["Validation Engine (Structure, Placement, Investigation)"]
    Core --> Inv["Investigation Metadata Adapter (Optional Bridge)"]
    Inv -.->|"Loose ID/Tag Reference (No hard compile coupling)"| Game["Existing Game Systems (ClueData, HouseholdRoomZone)"]
```

### Assembly & Folder Structure (Planned)

```text
Assets/RajappanRoomStudio/
├── Documentation/              # Planning & architecture docs (this folder)
├── Runtime/                    # Minimal runtime-safe markers (if needed; no editor APIs)
│   └── RajappanRoomStudio.Runtime.asmdef
├── Editor/                     # All RRS UI, generators, validators, catalogues
│   ├── RajappanRoomStudio.Editor.asmdef
│   ├── Core/                   # Session state, Undo helpers, constants
│   ├── Data/                   # RoomDefinition SO & serializable structs
│   ├── Generation/             # Floor, Wall, Ceiling, Opening builders
│   ├── Scene/                  # SceneRoot tracking, safe regeneration/cleanup
│   ├── Catalogue/              # AssetCatalogue SO, search, AssetPreview cache
│   ├── Validation/             # Validation rules & issue reporting
│   ├── Investigation/          # Clue/evidence placement & metadata helpers
│   └── UI/                     # EditorWindow, UXML/USS, SceneView overlay/tools
├── Data/                       # Saved RoomDefinition & AssetCatalogue .asset files
└── Tests/
    └── Editor/                 # EditMode unit tests (NUnit)
        └── RajappanRoomStudio.Tests.Editor.asmdef
```

---

## 3. Subsystem Designs

### A. Room Studio UI (`UI Toolkit` + `SceneView` Integration)

**Evaluation:**
- **IMGUI (`OnGUI`)**: Fast for simple 1-panel tools (like `PivotEditorWindow`), but becomes brittle and hard to maintain for multi-panel layouts (toolbar, hierarchy tree, asset grid, inspector, bottom validation drawer).
- **UI Toolkit (`UIToolkit` / `VisualElement` + UXML/USS)**: Native in Unity 6 (`6000.3.5f2`), supports flexbox docking, `TreeView`/`ListView` virtualization for large asset catalogues, clean USS styling, and `SerializedObject` data binding (`Bind()`).
- **Unity `SceneView` Integration**: Rather than building a custom 3D `PreviewRenderUtility` viewport from scratch (which duplicates camera navigation, gizmos, lighting, and selection), RRS should use **Unity's native `SceneView`** for 3D manipulation via `SceneView.duringSceneGui`, custom `EditorTool`s, and `Handles`—while the **Room Studio `EditorWindow`** acts as the command center (hierarchy, inspector, asset browser, validation, mode switching).

**Recommended Approach:** **UI Toolkit** for the `RajappanRoomStudioWindow` docked panels + **Unity `SceneView` (`duringSceneGui` / `Handles`)** for 3D editing, snapping, and gizmo overlays. (Detailed in [UI_DESIGN.md](UI_DESIGN.md).)

---

### B. Room Data Model

**Evaluation:**
- **`ScriptableObject` (`RoomDefinition`) + `[Serializable]` C# data classes**:
  - Native Unity asset serialization, Inspector/Undo support (`Undo.RecordObject`), version-controllable (`.asset` YAML with `Force Text`), and reusable across scenes.
  - Keeps **source-of-truth room data** completely independent of generated scene `GameObject`s.
- **JSON export/import**: Useful later as an interchange format, but unnecessary as primary storage in Unity.

**Planned `RoomDefinition` Schema:**

| Field Group | Fields | Notes |
| :--- | :--- | :--- |
| **Identity** | `roomId` (GUID/string), `roomName`, `roomType` (enum: `LivingRoom`, `Bedroom`, `GuestRoom`, `FormalRoom`, `DiningRoom`, `Kitchen`, `Corridor`, `PoojaRoom`, `MaidRoom`, `StoreRoom`, `Study`, `Bathroom`, `Other`) | Matches 1990s Kerala house zones. |
| **Dimensions** | `width` (X, meters), `length` (Z, meters), `wallHeight` (Y, meters), `wallThickness` (meters) | Validated positive ranges. |
| **Structure** | `generateCeiling` (bool), `floorMaterial`, `wallInteriorMaterial`, `wallExteriorMaterial`, `ceilingMaterial` | `Material` references; null-safe fallback to default URP Lit. |
| **Walls (Phase 2/7)** | `walls[]` (`WallSegmentData`: `id`, `start`, `end`, `heightOverride`, `thicknessOverride`, `materialOverride`) | In v0.1/Phase 2, derived from `width`/`length` (North, South, East, West). Phase 7 unlocks arbitrary polygons. |
| **Openings (Phase 3)** | `doors[]` (`DoorPlacement`: `id`, `wallId`, `offsetAlongWall`, `width`, `height`, `presetId`, `prefab`, `flipSwing`, `isLocked`), `windows[]` (`WindowPlacement`: `id`, `wallId`, `offsetAlongWall`, `sillHeight`, `width`, `height`, `presetId`, `prefab`) | Stored in wall-relative coordinates so resizing a wall or regenerating geometry preserves openings predictably. |
| **Placed Objects (Phase 4)** | `furniture[]`, `props[]`, `decorations[]` (`PlacedAssetData`: `instanceId`, `catalogueItemId`, `prefab`, `localPosition`, `localRotation`, `localScale`, `placementSurface`) | Relative to Room origin. |
| **Investigation (Phase 5)** | `clues[]` (`CluePlacementData`: `clueId`, `clueTag`, `category` [Evidence, Document, Photo, Interactive, Hidden, Decoy, Story], `prefab`, `localPosition`, `localRotation`, `notes`), `interactiveObjects[]` | Loose string IDs (`clueId`, `clueTag`) match `ClueData` without assembly dependency. |
| **Metadata** | `ownerName`, `description`, `storySignificance`, `privacyLevel` (mirrors `CommonArea`/`SemiPrivate`/`Private`/`Restricted`), `investigationRelevance`, `tags[]`, `designerNotes` | Lightweight editor metadata; can optionally sync to `HouseholdRoomZone`. |
| **Generation** | `generationSettings` (`addBoxColliders`, `convertToProBuilder` [optional future], `navMeshStaticFlag`, `lightmapStaticFlag`) | Controls scene output flags. |

**Data vs. Geometry Independence:**
The `RoomDefinition` `.asset` never stores references to scene `GameObject`s. Instead, the scene contains a `RoomInstance` root (`RRS_<RoomId>_<RoomName>`) with deterministic child naming/tagging (`_Generated_Structure` vs `_Manual_Props`). Deleting or regenerating `_Generated_Structure` reads `RoomDefinition` and rebuilds meshes cleanly without touching `_Manual_Props` or altering `RoomDefinition`.

---

### C. Room Geometry Generation

**Modular Builders:**
- `FloorGenerator`: Generates floor slab (top surface at `y = 0`, thickness extending downward `-0.1f` or configurable) with proper UVs scaled to world meters.
- `CeilingGenerator`: Optional ceiling slab at `y = wallHeight`, toggled via `generateCeiling`.
- `WallGenerator`: Generates each wall segment with `wallThickness` and `wallHeight`.

**Handling Wall Openings Without Complex Boolean CSG:**
Boolean mesh CSG is fragile, produces messy topology, and is unnecessary for rectangular 1990s Kerala rooms. Instead, RRS uses **Segmented Wall Decomposition** (1D interval splitting along the wall's length axis):
1. Collect all `DoorPlacement` and `WindowPlacement` intervals `[startX, endX]` along the wall.
2. Sort and validate non-overlapping intervals.
3. For each solid span between openings, emit a full-height rectangular wall prism.
4. For each **door** span `[x0, x1]` of height `hDoor`: emit a **header/lintel** prism from `y = hDoor` to `y = wallHeight`.
5. For each **window** span `[x0, x1]` with sill `ySill` and height `hWin`: emit a **sill** prism (`0` to `ySill`) and a **header** prism (`ySill + hWin` to `wallHeight`).

**Benefits:** Clean box UVs, trivial `BoxCollider` generation per segment, zero non-manifold boolean errors, deterministic `Undo`/regeneration, and compatible with optional ProBuilder conversion later if desired.

---

### D. Door System (Phase 3)

- **`DoorPreset` (`ScriptableObject` or struct):** `presetId`, `displayName`, `defaultWidth`, `defaultHeight`, `doorType` (`MainEntry`, `InteriorWood`, `PoojaCarved`, `Kitchen`, `Bathroom`, `DoubleDoor`), `prefab`.
- **Placement:** Anchored by `wallId` + `offsetAlongWall` (distance from wall start to opening center) + `flipOrientation` (inward/outward swing).
- **Structural Integration:** Automatically reserves an opening in `WallGenerator` and instantiates the door prefab centered in the opening at `y = 0`.
- **Fallback:** If `prefab == null`, generates a clean wireframe/gizmo or placeholder frame in the opening and logs a validation warning.

---

### E. Window System (Phase 3)

- **`WindowPreset`:** `presetId`, `displayName`, `defaultWidth`, `defaultHeight`, `defaultSillHeight` (e.g., `0.9m` from floor), `windowType` (`WoodenShutter`, `IronGrillKerala`, `Ventilator`, `FixedGlass`), `prefab`.
- **Placement:** Anchored by `wallId` + `offsetAlongWall` + `sillHeight` + `orientation`.
- **Structural Integration:** `WallGenerator` emits sill + header segments; prefab instantiates at `y = sillHeight`.

---

### F. Furniture & Asset Catalogue (Phase 4)

- **`AssetCatalogue` (`ScriptableObject`):** Holds `CatalogueEntry` items (`id`, `displayName`, `category` [`Furniture`, `Prop`, `Decoration`, `Door`, `Window`, `Clue`, `Lighting`], `tags[]`, `prefab`, `defaultPlacementMode` [`Floor`, `Wall`, `Surface`], `boundsSize`).
- **Search & Filtering:** Instant in-memory filtering by category, tag, and substring match.
- **Thumbnails Without Instantiation:** Uses Unity's `AssetPreview.GetAssetPreview(prefab)` (with `AssetPreview.IsLoadingAssetPreview` async polling and `AssetPreview.GetMiniThumbnail` fallback). **Never** instantiates prefabs into the scene just to render browser thumbnails.
- **Placement Tools:** Click-to-place or drag-from-browser into `SceneView` using raycast against `_Generated_Structure` floor/walls, with grid snapping (`0.1m` / `0.25m` / `0.5m`), angle snapping (`15°` / `45°` / `90°`), duplication (`Ctrl+D`), and surface/wall alignment.

---

### G. Investigation System (Phase 5)

To keep RRS decoupled from gameplay scripts (`Assets/Scripts/DetectiveBoard/`, `Assets/Scripts/Interaction/`):
- RRS stores **investigation placement metadata** (`clueId`, `clueTag`, `category`: `Evidence`, `Document`, `Photograph`, `InteractiveObject`, `HiddenObject`, `Decoy`, `StoryObject`, `interactionNotes`) in `RoomDefinition`.
- Placed clue prefabs (e.g., from `Assets/Clues/`) are instantiated under `_Manual_Clues` with their existing `PickupableItem` / `OpenableFurniture` components intact.
- An optional **Investigation Adapter** in `Editor/Investigation/` can *inspect* `PickupableItem.clueId` or `HouseholdRoomZone` in the scene to flag mismatches (e.g., empty `clueId`, duplicate `clueId` in room) without RRS Core depending on gameplay assemblies.

---

### H. Room Metadata (Phase 1 / 5)

Stored directly on `RoomDefinition`:
- `roomOwner` (e.g., `"BigBrother"`, `"Maid"`, `"MillManager"`, `"Rajappan/Arjun"`), `roomType`, `roomDescription`, `storySignificance`, `accessibility` (`Public`, `SemiPrivate`, `Private`, `Locked`), `investigationRelevance` (`High`, `Medium`, `Low`, `None`), `roomTags[]`, `designerNotes`.

---

### I. Validation System (Phase 6)

`RoomValidator` runs pure C# checks against `RoomDefinition` and (optionally) the active scene instance, returning `List<ValidationIssue>` (`Severity`: `Error`, `Warning`, `Info`; `Message`; `TargetId`; `FixAction`):
- **Errors:** Invalid dimensions (`<= 0`), wall opening exceeds wall bounds, overlapping door/window openings on the same wall, missing required prefab on a placed item.
- **Warnings:** Missing floor/wall materials (falling back to default), objects outside room AABB, furniture bounding-box overlap, blocked door clearance zone (`1.0m` swing arc), duplicate `clueId`s, unassigned `roomOwner` on private rooms.
- **UI:** Displayed in the bottom Validation Panel; clicking an issue selects/frames the offending object or opens the relevant property.

---

### J. Scene Generation & Management

**Deterministic Scene Hierarchy:**
```text
RRS_Room_<RoomName> [RoomInstanceMarker]
├── _Generated_Structure        <-- OWNED BY RRS (cleared & rebuilt on Regenerate)
│   ├── Floor
│   ├── Ceiling (if enabled)
│   ├── Wall_North / Wall_North_Seg01 ...
│   ├── Wall_South ...
│   ├── Wall_East ...
│   └── Wall_West ...
├── _Generated_Openings         <-- Door & Window prefabs placed by RRS
├── _Manual_Furniture           <-- PRESERVED on structural regeneration
├── _Manual_Props               <-- PRESERVED on structural regeneration
├── _Manual_Clues               <-- PRESERVED on structural regeneration
└── _Manual_Lighting            <-- PRESERVED on structural regeneration
```

**Key Guarantees:**
- **Preservation:** `RegenerateStructure()` ONLY destroys/recreates children of `_Generated_Structure` (and updates `_Generated_Openings` when openings change). Anything under `_Manual_*` or outside `RRS_Room_<RoomName>` is untouched.
- **Undo Support:** All object creation, deletion, and `RoomDefinition` edits use `Undo.RegisterCreatedObjectUndo`, `Undo.DestroyObjectImmediate`, and `Undo.RecordObject` grouped under `Undo.IncrementCurrentGroup()`.
- **Safe Cleanup:** "Remove Generated Geometry" deletes `_Generated_Structure` cleanly via Undo without deleting `RoomDefinition` or manual objects.
- **Multi-Room / House Export (Phase 8):** Each `RoomDefinition` can be positioned inside a `HouseLayoutDefinition` and built into a target Unity scene as sibling `RRS_Room_*` roots.

---

## 4. Technical Decisions & Open Uncertainties

| Topic | Decision / Recommendation | Uncertainty / Mitigation |
| :--- | :--- | :--- |
| **UI Framework** | UI Toolkit for `EditorWindow` + `SceneView` for 3D viewport. | If UI Toolkit binding edge cases slow down v0.1, IMGUI fallback is acceptable for simple inspectors, but UI Toolkit is recommended for the full multi-panel studio. |
| **Wall Geometry** | Primitive/procedural box segments (`Mesh` or `Cube` + `BoxCollider`) in v0.1–v0.3. | `ProBuilder` (`6.0.9`) is installed and used in `GeneratePrototypeHouseScene.cs`, but converting every regenerated wall to ProBuilder adds overhead. Keep ProBuilder conversion as an optional bake/export step, not the live regeneration path. |
| **Door/Window Prefabs** | Support prefab references + placeholder fallback. | No reusable architectural door/window prefabs exist yet in `Assets/Prefabs/`. Art/level team will need to author a starter set for Phase 3. |
| **Script Assembly Isolation** | `RajappanRoomStudio.Editor.asmdef` + optional `Runtime.asmdef`. | Existing `Assets/Scripts/` has no `.asmdef` (lives in `Assembly-CSharp`). RRS Editor can reference `Assembly-CSharp` *only* in a dedicated optional `InvestigationBridge` if needed, or avoid referencing it altogether and use `SerializedObject` / string IDs. Keeping zero compile dependency on `Assembly-CSharp` is strongly preferred. |

---

## 5. Multi-Room & Duplication Architecture (Phase 5B)
- **Asset Independence:** `RRSRoomDuplicationUtility.CloneRoomDefinition` creates a distinct `RoomDefinition` instance with a fresh `RoomId`, unique `RoomName`, and deep-copied `RoomOpening`s (fresh `OpeningId`s), saved via `AssetDatabase.GenerateUniqueAssetPath` so duplicated rooms never share mutable `RoomDefinition` assets or overwrite existing `.asset` files.
- **Hierarchy Rebinding:** `RRSRoomDuplicationUtility.DuplicateRoom` instantiates the source `RRSRoomRoot` hierarchy (preserving `_Generated_Structure`, `_Manual_*`, and `_RRS_Placed_Furniture`), applies the requested world offset, and rebinds `RRSRoomRoot` container references to the duplicated child transforms.
- **Lightweight Scene Discovery:** `RoomRootManager.FindAllRoomRootsInScene` enumerates `RRSRoomRoot`s into a caller-supplied list; `RRSMultiRoomPanel` displays lightweight `RoomDefinitionValidator` status without running full `RRSLayoutValidator` across all rooms on refresh.

---

## 6. Spatial Layout Planner (Phase 5C)
- **Footprint Calculation (`RRSLayoutPlannerUtility`):** Computes 4 world-space XZ corners from each `RRSRoomRoot`'s `RoomDefinition` dimensions (`Width`, `Length`) and `transform.position` / `eulerAngles.y`, falling back to `RoomDefinition.DefaultWidth`/`DefaultLength` if `RoomDefinition` is missing.
- **2D SAT Conflict Detection:** `CheckRoomSpatialConflicts` uses Separating Axis Theorem across the 4 oriented edge normals of each room pair to detect overlapping footprints and optional `minClearanceMargin` proximity warnings accurately for rotated rooms without physics overhead.
- **Snapping Reuse:** `SnapRoomWorldPositionXZ` and `SnapRoomWorldRotation` delegate to `RRSFurniturePlacementUtility.SnapLocalPosition` and `SnapLocalRotation` while preserving room Y height.

---

## 7. Room Connectivity Graph (Phase 5D)
- **Door Endpoint Extraction (`RRSRoomConnectivityUtility`):** Reuses `RRSSceneViewOpeningMath.GetOpeningCenterLocal`, `GetWallInwardNormal`, and `GetWallHorizontalAxis` transformed into world space via `RRSRoomRoot.transform` (ignoring `RoomOpeningType.Window`).
- **Matching Rules (`RoomConnectionTolerances`):** Two doors on different room roots connect when their world centers are within `MaxCenterDistance` (`0.85m`), vertical difference ≤ `MaxVerticalOffsetDifference` (`0.50m`), outward normals face opposite within `MaxAngleDeviationDegrees` (`20°`), and 1D horizontal overlap ≥ `MinHorizontalOverlap` (`0.30m`).
- **Graph Output (`RoomConnectivityGraph`):** Transient, recalculated on demand; exposes `Nodes`, `Connections`, `UnmatchedDoors`, `IsolatedRooms`, and `Warnings` (`Info`/`Warning`).

---

## 8. Studio UI Architecture (Phase 6A)
- **Design System (`RRSUIStyles`):** Shared dark-editor colors, cards, sub-cards, primary/secondary buttons, badges, separators, and empty states.
- **State-Preserving Navigation:** `RajappanRoomStudioWindow` builds all 6 section `ScrollView`s once in `CreateGUI()` and switches `DisplayStyle.Flex`/`None` on `SelectSection(RRSStudioSection)`, preserving `SerializedObject` bindings and panel state with zero callback leaks.

---

## 9. Per-Wall Configuration & Regeneration (Phase 6B)
- **Data Model (`RoomWallConfig`):** Stored in `RoomDefinition.WallConfigs` (`North`, `South`, `East`, `West`). Missing entries default to enabled + inherited global settings (`WallHeight`, `WallThickness`, `WallMaterial`) for full backward compatibility with existing `RoomDefinition` assets.
- **Segmented Generation (`RoomWallGenerator`):** `BuildWallSpecs` resolves per-wall `Enabled`, `Height`, `Thickness`, and `MaterialOverride`; `RegenerateSingleWall` replaces only `Wall_<Side>` under `_Generated_Walls` with `Undo` support, falling back to `GenerateWalls` if `_Generated_Walls` does not exist.
- **Validation (`RoomDefinitionValidator`):** Validates finite/positive height and thickness overrides, compares opening top height against `GetResolvedWallHeight(opening.Wall)`, and warns when a disabled wall still has openings assigned without deleting them.

---

## 10. Advanced Opening Construction (Phase 6C)
- **Modular Construction Structs (`RoomOpeningConstruction.cs`):** `RoomOpening` composes `RoomOpeningFrameConfig`, `RoomOpeningTrimConfig`, and `RoomDoorThresholdConfig` (plus `Notes`) without breaking existing `RoomDefinition` assets.
- **Prefab Alignment & Placement (`RRSOpeningPlacementUtility`):** Uses `definition.GetResolvedWallThickness(opening.Wall)` for wall-centerline placement and instantiates optional Frame/Trim/Threshold prefabs as children of each opening wrapper using the bottom-center, `+Z` inward convention (skipping gracefully with warnings when prefabs are unassigned).

---

## 11. Architectural Details System (Phase 6D)
- **Hierarchy:** Generated elements live under `RRSRoomRoot/_Generated_ArchitecturalDetails/{Skirting, Cornices, WallTrim, Pillars, Beams}` so `_Generated_Structure` and `_Manual_*` containers remain untouched.
- **Opening & Wall Awareness (`RRSArchitecturalDetailsGenerator`):** Skirting and Wall Trim subtract overlapping `RoomOpening` horizontal intervals and skip disabled walls; Cornices respect per-wall `GetResolvedWallHeight(side)` overrides; Pillars and Beams support procedural geometry or prefab overrides.

---

## 12. Floor Surface & Zone Architecture (Phase 6E)
- **Single-Mesh Dual-Submesh Tiles (`RoomFloorSurfaceMeshBuilder`):** Instead of spawning individual tile `GameObject`s, `BuildSurfaceMesh` outputs one `Mesh` with Submesh 0 (Grout/Base slab) and Submesh 1 (Sutherland-Hodgman clipped tile quads) capped at `2500` tiles for responsiveness.
- **Backward Compatibility:** `RoomFloorSurfaceMode.Standard` retains the exact `RoomFloorMeshBuilder` single-material slab path; `Floor Surface Zones` render as lightweight child overlays at `y = +0.003m` under `_Generated_Floor`.

---

## 13. Ceiling Design System (Phase 6F)
- **Combined Mesh Generation (`RoomCeilingDesignMeshBuilder`):** Beam grids, coffered panels, inset borders, and decorative bands are combined into single procedural meshes under `_Generated_Structure/_Generated_Ceiling` to avoid spawning excessive `GameObject`s.
- **Backward Compatibility:** `RoomCeilingStyle.Flat` preserves the exact single-slab ceiling behavior at `WallHeight` (`ResolveCeilingHeight`).

---

## 14. Wall Surface Design System (Phase 6G)
- **Per-Wall Finishes (`RoomWallSurfaceSettings`, `RoomWallSurfaceBuilder`):** Extends `RoomWallConfig` with `StandardPainted`, `TexturedWallpaper`, `TwoTone` (splitting `WallSegmentRect`s at `SplitHeight` and adding optional opening-aware transition trim), and `Paneled` (combined opening-aware panel mesh).
- **Feature Sections (`RoomWallSurfaceSectionConfig`):** Stored on `RoomDefinition.WallSurfaceSections` and emitted inside `Wall_<Side>` during `RoomWallGenerator` passes.

---

## 15. Centralized Material Library (Phase 6H)
- **Data Asset (`RRSMaterialLibrary`):** Stores `RRSMaterialEntry` (material reference, display name, flexible category, tags) and `RRSMaterialPreset` (`EntireRoom`, `Walls`, `Floor`, `Ceiling`, `Details`) without duplicating `.mat` assets.
- **Caching & Assignment (`RRSMaterialLibraryUtility`):** Caches `AssetPreview` thumbnails by `Material.GetInstanceID()`, discovers materials on demand, assigns to 17 room targets with `Undo`, and validates missing references.

---

## 16. Room Lighting & Atmosphere System (Phase 7A)
- **Container Ownership:** `RRSLightingGenerator` manages `RRSRoomRoot/_RRS_Lighting` exclusively, leaving `_Manual_Lighting` and unrelated scene lights untouched.
- **Data & Presets (`RoomLightingConfig`, `RRSLightingPresetAsset`):** Stores `RoomLightEntry` definitions in room-local space (`Point`, `Spot`, `Directional`, `Area`), optional fixture prefabs, and built-in/custom presets without modifying global `RenderSettings`.

---

## 17. Interior Decoration & Placement Modes (Phase 7B)
- **Unified Catalog (`RRSFurnitureCatalog`):** Extended with `Props` and `WallDecorations` categories, `Tags`, `DefaultPlacementMode`, and `DefaultScale`.
- **Placement Modes & Grouping (`RRSDecorationPlacementUtility`):** Places decorations in `Floor`, `Wall`, `Ceiling`, `Surface` (top-of-bounds relative to target surface), or `Free` mode inside `_RRS_Placed_Furniture`, with `Undo`-safe group/ungroup helpers.

---

## 18. Unified SceneView Coordinator & Toolbar (Phase 7C)
- **Active-Tool Coordination (`RRSSceneViewToolCoordinator`):** Enforces mutual exclusion across interactive SceneView overlays (`Layout`, `Walls`, `Furniture`, `Details`, `Floor`, `Ceiling`, `WallSurfaces`, `Lighting`), handles `Escape` cancellation, and provides reversible `IsolateRoom`/`RestoreAllRooms` and `ToggleContainerVisibility`.
- **SceneView HUD (`RRSSceneViewToolbarOverlay`):** Lightweight `Handles.BeginGUI()` toolbar bound to `RajappanRoomStudioWindow`'s `OnEnable`/`OnDisable` lifecycle with zero persistent scene objects.

---

## 19. House-Level Workflow & Virtual Association (Phase 8A)
- **Decoupled Data Model (`HouseDefinition`, `HouseDefinitionValidator`):** `HouseDefinition` (`ScriptableObject`) stores house identity (`HouseId`, `HouseName`, `Description`, `Thumbnail`), `HousePresetType`, `HouseMetadata`, `HouseSettings`, schema/tool versions, and an ordered list of independent `RoomDefinition` references. `RoomDefinition` remains completely unaware of houses so rooms stay reusable.
- **Non-Destructive Management (`RRSHouseManager`, `RRSHouseValidator`):** Supports house creation, room association/removal (without deleting room assets or scene objects), house overview metrics (total floor area, room type distribution, scene presence, connectivity, spatial conflicts), severity-based house validation, and optional `Undo`-safe `RRS_House_<Name>` hierarchy grouping that preserves world transforms.

---

## 20. Export & Gameplay Integration (Phase 8B)
- **Export Configuration & Validation (`RRSExportConfig`, `RRSExportValidator`):** Supports `ActiveRoom`, `SelectedRooms`, and `ActiveHouse` scopes across `SceneHierarchy`, `PrefabAsset`, and `DuplicateCopy` modes. Pre-export validation checks `RoomDefinition` presence, generated structure integrity, missing materials, broken prefab references, and multi-room connectivity without modifying source objects.
- **Non-Destructive Export Pipeline (`RRSExportUtility`):** Builds a dry-run `RRSExportPreview` and executes clean hierarchy exports (`<ExportName>_Export` / `Room_<Name>` with `Structure`, `ArchitecturalDetails`, `Furniture`, `ManualFurniture`, `ManualProps`, `ManualClues`, `Lighting`), preserving prefab instances and transforms while skipping temporary preview/tool objects (`_RRS_Preview`, `HideFlags.DontSave`).

---

## 21. Optional Architectural Mesh Cutting, UV & Optimization Tools (Phase 10)
- **Mesh Cutting (`RRSMeshCuttingUtility`, `RRSSceneViewMeshCutOverlay`):** Non-destructive 4-strip Sutherland-Hodgman triangle clipping with interior reveal generation (jambs, sill, header), repeated-cut support, `MeshCollider` sync, and original mesh backup/restoration.
- **Mesh Merge & UV Toolkit (`RRSMeshMergeUtility`, `RRSUVToolkitUtility`):** Selective material-preserving mesh combining with vertex-limit chunking, `ContinuousWallUV` projection, UV transform/restore, and UV diagnostics.
- **Optimization & Analysis (`RRSMeshOptimizationUtility`, `RRSArchitecturalToolsPanel`):** Category-based `_RRS_Optimized_Copy` generation/restoration, material/collider audits, and measured vs. estimated construction performance analysis.

---

## 22. MeshCraft ↔ RRS Integration Repair
- **Editable Mesh Attachment (`RRSMeshCraftIntegration`):** `AttachEditableMeshIfEnabled` and `PrepareSelectedForMeshCraft` attach `MeshCraftEditableMesh` (not `MeshCraftShape`) to RRS-generated walls/floors/ceilings, preserving the exact RRS `SourceMesh`, pivot, and UVs.
- **Regeneration Safety (`RRSGenerationUtility.RemoveExistingChildContainers`):** Calls `RRSMeshCraftIntegration.PreserveCustomizedMeshCraftObjects` before destroying old generated containers, moving any `MeshCraftEditableMesh` with modifiers or modified meshes to `_RRS_MeshCraft_Customized` with `Undo`.
- **Restoration:** `RestoreRRSOriginalMesh` reverts `MeshFilter.sharedMesh` and `MeshCollider.sharedMesh` back to `editable.SourceMesh` and clears modifiers.
