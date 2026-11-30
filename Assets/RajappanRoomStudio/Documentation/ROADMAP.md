# Rajappan Room Studio (RRS) — Development Roadmap

This roadmap defines an incremental, 8-phase build plan from **RRS v0.1 (MVP)** to a full **1990s Kerala House Builder**. Each phase must pass its acceptance tests before the next phase begins.

---

## Phase Overview

```mermaid
flowchart LR
    P1["Phase 1: Foundation (v0.1)"] --> P2["Phase 2: Basic Structural Generator (v0.1)"]
    P2 --> P3["Phase 3: Doors & Windows"]
    P3 --> P4["Phase 4: Furniture & Asset Browser"]
    P4 --> P5["Phase 5: Investigation Layer"]
    P4 --> P6["Phase 6: Validation"]
    P5 --> P6
    P6 --> P7["Phase 7: Advanced Room Layout"]
    P7 --> P8["Phase 8: House Builder"]
```

---

## Phase 1 — Foundation *(Part of RRS v0.1 MVP)*

- **Objective:** Establish the RRS folder/assembly structure, `RoomDefinition` data model, asset creation/saving, and the base `RajappanRoomStudioWindow`.
- **Scope:**
  - `RajappanRoomStudio.Editor.asmdef` setup.
  - `RoomDefinition` (`ScriptableObject`) with `roomId`, `roomName`, `roomType`, `width`, `length`, `wallHeight`, `wallThickness`, `generateCeiling`, and material slots.
  - Editor window (`Tools/Rajappan Room Studio/Open Studio`) with Create Room, Load Room, Save Room, and basic dimension/type editing.
  - Basic wireframe/bounds preview in Unity `SceneView` (`Handles.DrawWireCube`).
- **Dependencies:** None.
- **Expected Output:** Designers can create, name, configure, preview bounds for, and save `RoomDefinition` `.asset` files with full `Undo` support.
- **Acceptance Tests:**
  - Create a new `RoomDefinition` from the studio window; verify `.asset` persists across Unity domain reloads.
  - Modify dimensions; verify `Ctrl+Z` (Undo) reverts both asset and SceneView wireframe preview.
  - Open window with no asset selected; verify no exceptions or crashes.
- **Risks:** Over-engineering UI Toolkit UXML/USS before core data is stable. *Mitigation:* Keep v0.1 UI clean and minimal.

---

## Phase 2 — Basic Structural Generator *(Part of RRS v0.1 MVP)*

- **Objective:** Generate, update, regenerate, and safely remove the 4-wall room shell (floor, walls, optional ceiling) in the active scene while preserving manual objects.
- **Scope:**
  - `RoomSceneManager` creating `RRS_Room_<Name>` with `_Generated_Structure` and `_Manual_*` containers.
  - `FloorGenerator`, `WallGenerator` (4 perimeter walls), `CeilingGenerator` (toggleable).
  - Material assignment (`floorMaterial`, `wallInteriorMaterial`/`wallMaterial`, `ceilingMaterial`) with safe default URP material fallback.
  - "Generate / Regenerate Structure" and "Remove Generated Geometry" actions.
- **Dependencies:** Phase 1.
- **Expected Output:** Working **RRS v0.1** capable of building and updating a 4-walled room shell in any open scene without disturbing manually placed objects.
- **Acceptance Tests:**
  - Generate a `6m x 5m x 3m` room; verify floor, 4 walls, and ceiling match exact dimensions and have colliders.
  - Place a test cube inside `_Manual_Props`, change room dimensions, click Regenerate; verify structure updates and test cube remains untouched.
  - Click "Remove Generated Geometry"; verify `_Generated_Structure` is removed, `_Manual_Props` and `RoomDefinition` remain intact, and `Undo` restores the geometry.
- **Risks:** Wall corner overlap/z-fighting if thickness offsets are inconsistent. *Mitigation:* Define explicit exterior/interior wall alignment math and test with EditMode unit tests.

---

## Phase 3 — Doors and Windows

- **Objective:** Support non-boolean segmented wall openings and prefab placement for doors and windows.
- **Scope:**
  - `DoorPlacement` and `WindowPlacement` data structures on `RoomDefinition`.
  - `DoorPreset` and `WindowPreset` definitions.
  - Segmented `WallGenerator` (solid spans, door headers, window sills + headers).
  - Opening placement along North/South/East/West walls, orientation/flipping, and placeholder fallback when prefab is null.
  - Basic opening bounds validation (cannot exceed wall length or height).
- **Dependencies:** Phase 2.
- **Expected Output:** Rooms with accurate doorways and windows (e.g., Kerala wooden shutter windows, bedroom doors) ready for first-person walkthrough.
- **Acceptance Tests:**
  - Add 1 door (`1.0m x 2.1m`) and 1 window (`1.2m x 1.2m`, sill `0.9m`) to a wall; verify segmented wall meshes leave exact openings with no z-fighting.
  - Walk through doorway in Play Mode with `FirstPersonController`; verify player passes cleanly through collider gap.
  - Place opening with `prefab == null`; verify structural opening still generates and a clear warning is logged.
- **Risks:** No reusable architectural door/window prefabs currently exist in `Assets/Prefabs/`. *Mitigation:* Use placeholder frame gizmos/meshes until art prefabs are added.

---

## Phase 4 — Furniture and Asset Browser

- **Objective:** Provide a searchable, categorized prefab catalogue and `SceneView` placement tools for 1990s Kerala furniture and props.
- **Scope:**
  - `AssetCatalogue` (`ScriptableObject`) indexing prefabs from `Assets/Models/`, `Assets/Objects/`, `Assets/Prefabs/`, etc.
  - Asset Browser panel with category tabs, text search, and `AssetPreview` thumbnails (no scene instantiation for previews).
  - Click/drag placement into `SceneView` under `_Manual_Furniture` / `_Manual_Props` / `_Manual_Decorations`.
  - Grid snapping, rotation snapping, duplication, floor/wall surface alignment.
- **Dependencies:** Phase 2 (Phase 3 recommended).
- **Expected Output:** Designers can furnish a Kerala room (e.g., `DrawerMesha`, `WeavedChair`, `TransistorRadio`, `MannennaVilakk`) in minutes.
- **Acceptance Tests:**
  - Browse 20+ prefabs in Asset Browser; verify zero temporary `GameObject`s are spawned in the Hierarchy for thumbnails.
  - Place, snap, rotate, and duplicate a `DrawerMesha` prefab; verify `Undo` works and structural regeneration preserves it.
- **Risks:** `AssetPreview.GetAssetPreview` returns null while async-loading thumbnails. *Mitigation:* Implement repaint callback on preview load + `GetMiniThumbnail` fallback.

---

## Phase 5 — Investigation Layer

- **Objective:** Enable placing and tagging clues, evidence, documents, interactive objects, hidden items, and decoys directly inside RRS.
- **Scope:**
  - `CluePlacementData` and investigation metadata on `RoomDefinition`.
  - Investigation mode in RRS UI + `SceneView` overlay badges (color-coded by Main Clue `MC`, Clue `C`, Useless/Decoy `UC`, Hidden, Interactive).
  - Support existing `Assets/Clues/` prefabs (`B_MC-*`, `M_MC-*`, etc.) and `PickupableItem` / `OpenableFurniture` workflows via loose ID/tag matching.
  - Room metadata panel (`owner`, `privacyLevel`, `storySignificance`, `designerNotes`).
- **Dependencies:** Phase 4.
- **Expected Output:** Designers can author both the physical room and its detective gameplay layer in one unified tool.
- **Acceptance Tests:**
  - Place a clue prefab (`B_MC-1`) in Investigation mode, assign `clueId` and `clueTag`, toggle Investigation Overlay; verify marker appears in SceneView.
  - Verify RRS compiles cleanly with zero hard dependency on gameplay scripts in `Assets/Scripts/`.
- **Risks:** Clue IDs drifting out of sync with `ClueData` in scenes. *Mitigation:* Add validation warning for empty or duplicate `clueId`s within a room.

---

## Phase 6 — Validation

- **Objective:** Catch structural, placement, and investigation errors before Play Mode.
- **Scope:**
  - `RoomValidator` rule engine + bottom Validation Panel.
  - Checks: invalid dimensions, missing prefabs/materials, invalid/overlapping wall openings, objects outside room bounds, furniture AABB overlaps, door clearance (`1.0m`), duplicate/empty clue IDs.
  - Click-to-focus offending object or property.
- **Dependencies:** Phase 3, Phase 4 (Phase 5 for investigation rules).
- **Expected Output:** Real-time or on-demand validation list with `Error`, `Warning`, and `Info` severities.
- **Acceptance Tests:**
  - Move a chair outside room bounds -> Validation Panel reports "Object outside room" warning; clicking it selects the chair.
  - Overlap two doors on the same wall -> Validation Panel reports "Overlapping openings" error and blocks invalid wall build.
- **Risks:** False-positive overlap warnings on props resting on tables (e.g., `TransistorRadio` on `DrawerMesha`). *Mitigation:* Distinguish `Furniture` vs `Prop`/`Surface` layers or check horizontal/vertical containment.

---

## Phase 7 — Advanced Room Layout

- **Objective:** Move beyond 4-wall rectangles to L-shaped, T-shaped, and custom-polygon rooms (e.g., *Nadumuttam* courtyard rooms, angled corridors).
- **Scope:**
  - Replace fixed 4-wall generator with arbitrary `WallSegmentData[]` polyline/polygon editor in `SceneView`.
  - Triangulated or multi-quad floor/ceiling mesh generation for non-rectangular footprints.
  - Corner miter/cap handling for angled or L-shaped wall junctions.
- **Dependencies:** Phase 2, Phase 3, Phase 6.
- **Expected Output:** Support for non-rectangular 1990s Kerala room footprints.
- **Acceptance Tests:**
  - Author an L-shaped corridor; verify floor, ceiling, and all 6 wall segments generate cleanly with a door on an inner corner wall.
- **Risks:** Polygon triangulation bugs with self-intersecting walls. *Mitigation:* Add polygon self-intersection validation rule before mesh generation.

---

## Phase 8 — House Builder

- **Objective:** Compose multiple `RoomDefinition` assets into a connected multi-room Kerala house layout and export/build into Unity scenes.
- **Scope:**
  - `HouseLayoutDefinition` (`ScriptableObject`) referencing multiple `RoomDefinition`s with world offsets/rotations.
  - Room adjacency & shared-doorway connection metadata (corridors connecting bedrooms, kitchen, pooja room, maid's room).
  - Whole-house preview, multi-room validation (room-to-room overlap, disconnected rooms), and one-click "Build House to Scene".
  - Optional NavMesh bake trigger (`com.unity.ai.navigation`) for `HouseholdResidentAI`.
- **Dependencies:** Phase 6, Phase 7.
- **Expected Output:** Complete multi-room house authoring pipeline replacing `GeneratePrototypeHouseScene.cs`.
- **Acceptance Tests:**
  - Assemble a 4-room house slice (Hall + Corridor + Bedroom + Kitchen) with shared doorways; build into a clean Unity scene and verify seamless first-person navigation between rooms.
- **Risks:** Double-wall thickness or z-fighting at shared room boundaries. *Mitigation:* Support shared-wall or zero-gap snap rules in `HouseLayoutDefinition`.

---

### Implemented Extensions (Phases 5–6)
- **Phase 5B–5D:** Room duplication, multi-room management, spatial layout planner (2D SAT), and doorway connectivity graph.
- **Phase 6A–6E:** UI/UX overhaul (8-section sidebar), per-wall overrides, advanced opening construction & presets, architectural details (skirting, cornices, wall trim, pillars, beams), and floor surface customization (`Standard`, `Tiled`, `Patterned`, and Floor Surface Zones).
- **Phase 6F:** Interior ceiling design (`Flat`, `Beam`, `Panel`, `Inset`, `Decorative`) with combined-mesh generation, contextual **Ceiling** tab, and SceneView preview/inset handles.
- **Phase 6G:** Per-wall surface finishes (`StandardPainted`, `TexturedWallpaper`, `TwoTone`, `Paneled`), feature surface sections, contextual **Wall Surfaces** tab, and SceneView split/section handles.
- **Phase 6H:** Centralized `RRSMaterialLibrary`, virtualized Material Browser with cached previews, unified 17-target assignment, and scoped Material Presets.
- **Phase 7A:** Room-level Lighting & Atmosphere Tools (`Point`, `Spot`, `Directional`, `Area` under `_RRS_Lighting`), optional fixture prefabs, built-in/custom presets, **Lighting** tab, and SceneView guides/handles.
- **Phase 7B:** Interior Decoration Workflow with expanded catalog (`Props`, `WallDecorations`), 5 placement modes (`Floor`, `Wall`, `Ceiling`, `Surface`, `Free`), and `Undo`-safe decoration grouping.
- **Phase 7C:** Scene Polish & Composition (`RRSSceneViewToolCoordinator`, compact SceneView HUD toolbar, `Escape` cancel, and reversible room isolation).
- **Phase 8A:** House-Level Workflow (`HouseDefinition`, `HouseDefinitionValidator`, `RRSHouseManager`, `RRSHouseValidator`, `RRSHousePanel`, virtual room association, house overview dashboard, spatial layout & connectivity integration, and optional `Undo`-safe `House Root` grouping).
- **Phase 8B:** Export & Integration (`RRSExportConfig`, `RRSExportValidator`, `RRSExportUtility`, `RRSExportPanel` with `SceneHierarchy`, `PrefabAsset`, and `DuplicateCopy` modes, dry-run hierarchy preview, pre-export validation, and non-destructive asset/scene export).
- **Phase 10:** Optional Architectural Mesh Cutting, UV Tools & Construction Optimization (`RRSMeshCuttingUtility`, `RRSMeshMergeUtility`, `RRSUVToolkitUtility`, `RRSMeshOptimizationUtility`, `RRSArchitecturalToolsPanel`, `RRSSceneViewMeshCutOverlay`).
