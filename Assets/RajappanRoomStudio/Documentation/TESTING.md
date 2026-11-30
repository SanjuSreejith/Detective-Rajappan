# Rajappan Room Studio (RRS) — Testing Strategy & Acceptance Criteria

**Test Framework:** `com.unity.test-framework` (`1.6.0`), already installed in `Packages/manifest.json`.  
**Test Assembly:** `Assets/RajappanRoomStudio/Tests/Editor/RajappanRoomStudio.Tests.Editor.asmdef` (EditMode tests, matching the `RAPTOR.Tests.Editor.asmdef` pattern in the project).

---

## 1. Testing Philosophy

1. **Pure Logic in EditMode Tests:** Geometry math (wall segment splitting, opening interval clamping, AABB bounds checks), `RoomDefinition` validation rules, and `RoomSceneManager` hierarchy preservation must be covered by automated **EditMode NUnit tests**.
2. **Manual Editor Verification:** UI Toolkit window rendering, `SceneView` `Handles`, `AssetPreview` thumbnails, `Undo`/`Redo` (`Ctrl+Z` / `Ctrl+Y`), and Play Mode walkthroughs with `FirstPersonController` are verified via structured manual checklists per phase.
3. **Zero-Trash Guarantee:** All EditMode tests that create temporary `GameObject`s or `ScriptableObject`s in memory must clean them up in `[TearDown]` so scenes and `Assets/` remain clean.

---

## 2. Automated EditMode Test Categories

| Test Suite | Target Subsystem | Key Assertions |
| :--- | :--- | :--- |
| `RoomDefinitionTests` | Data Model | Default values are valid; `roomId` auto-generates; dimensions clamp or validate cleanly. |
| `WallSegmentationTests` | Geometry Math (Phase 3) | Solid wall with 0 openings -> 1 segment; 1 door -> left + header + right segments; 1 window -> left + sill + header + right; overlapping openings detected. |
| `RoomSceneManagerTests` | Scene Generation & Preservation | Generating creates `RRS_Room_*` + `_Generated_Structure`; regenerating destroys old `_Generated_Structure` and keeps `_Manual_Props` child count & transforms intact; `ClearGenerated` leaves manual objects untouched. |
| `RoomValidatorTests` | Validation Engine (Phase 6) | Detects `width <= 0`, out-of-bounds opening, overlapping openings, out-of-bounds furniture, duplicate `clueId`s, and missing prefabs without throwing `NullReferenceException`. |

---

## 3. Phase-by-Phase Acceptance Criteria

### Phase 1 — Foundation (`RRS v0.1`)
- [ ] `Tools > Rajappan Room Studio > Open Studio` opens `RajappanRoomStudioWindow` cleanly with zero Console errors.
- [ ] Creating a new room saves a `RoomDefinition` `.asset` under `Assets/RajappanRoomStudio/Data/` (or user-chosen path).
- [ ] Editing `roomName`, `roomType`, `width`, `length`, `wallHeight`, `wallThickness` persists across domain reload / Unity restart.
- [ ] `Undo` (`Ctrl+Z`) reverts dimension and property edits on `RoomDefinition`.
- [ ] `SceneView` displays a wireframe bounding box matching `width x wallHeight x length` when a `RoomDefinition` is active.

### Phase 2 — Basic Structural Generator (`RRS v0.1`)
- [ ] Clicking **Generate Structure** creates `RRS_Room_<RoomName>` containing `_Generated_Structure` (`Floor`, `Wall_North`, `Wall_South`, `Wall_East`, `Wall_West`, and optional `Ceiling`).
- [ ] Floor top surface sits at `y = 0`; wall inner/outer faces match `width`, `length`, `wallHeight`, and `wallThickness` accurately.
- [ ] Toggling `generateCeiling` and clicking **Regenerate** adds or removes `Ceiling` cleanly.
- [ ] Assigning custom `Material`s applies them; leaving material slots `null` falls back to default URP Lit material without errors.
- [ ] Placing a test object under `_Manual_Props` and regenerating structure preserves the test object's position, rotation, and components.
- [ ] Clicking **Remove Generated Geometry** deletes `_Generated_Structure` only; `Undo` restores it.

### Phase 3 — Doors, Windows & Opening Management UI
- [ ] Adding a door creates a clean segmented wall opening (no collider blocking the doorway) and places the door prefab (or skips with warning if null).
- [ ] Adding a window creates sill + header wall segments at `sillHeight` and places the window prefab.
- [ ] Player (`FirstPersonController`) can walk through generated doorways in Play Mode.
- [ ] In the Studio **Openings** panel, Doors and Windows appear in separate categorized lists with expandable foldouts.
- [ ] Editing opening properties persists to `RoomDefinition`, preserves `OpeningId`, supports `Ctrl+Z` Undo, and displays `RoomDefinitionValidator` errors/warnings inline without auto-regenerating scene geometry.
- [ ] In `SceneView`, Door (cyan) and Window (amber + sill indicator) markers render on the active room's walls; clicking a marker selects and highlights it in both `SceneView` and the Studio **Openings** panel, and dragging the constrained horizontal slider updates `HorizontalOffset` with `Undo` without auto-regenerating geometry.

### Phase 4 — Furniture and Asset Browser
- [ ] **Phase 4A (Placement Foundation):** Assigning a prefab and placing in `SceneView` (or **Place at Room Center**) creates the object under `_RRS_Placed_Furniture` within the room footprint (including rotated rooms).
- [ ] Placed furniture can be moved/rotated with Unity's native tools, duplicated, and deleted with `Ctrl+Z` Undo without affecting `_Generated_Structure` or `_Manual_*` containers.
- [ ] **Phase 4B (Snapping & Constraints):** Grid snapping (`0.25m` default, configurable), floor grid visibility, rotation snapping (`15°` default, `R` key in SceneView), footprint-aware boundary checks (including rotated rooms), and alignment helpers (**Align Center**, **Nearest Wall**, **Align 90°**) work with `Undo` and do not interfere with Unity's native Move/Rotate tools.
- [ ] **Phase 4C (Catalog & Browser):** Expanding **Furniture Catalog Browser** (or clicking **Refresh**) discovers `.prefab` assets, filters by category and search text, renders thumbnails via `AssetPreview` without scene instantiation, and selecting an entry populates `Furniture Prefab` for SceneView/Center placement.
- [ ] **Phase 4D (Arrangement Tools):** Selecting 1+ objects inside `_RRS_Placed_Furniture` updates the selection count and enables room-local Alignment (`Left/Right/Front/Back/CenterX/CenterZ/RoomCenter`), Distribution (`X/Z` for 3+ objects), Spacing (`X/Z` for 2+ objects), Rotation (`-90°/+90°/0°/90°/180°/270°`), and Wall Arrangement (`North/South/East/West` + offset + inward orientation) with `Undo`.
- [ ] *(Phase 4B)* Thumbnails render via `AssetPreview` with **zero** temporary `GameObject`s created in the active scene hierarchy.

### Phase 5 — Investigation Layer
- [ ] Clues can be placed in Investigation mode with `clueId`, `clueTag`, and category (`MainClue`, `Clue`, `Decoy`, `Hidden`, `Interactive`).
- [ ] Investigation Overlay renders color-coded markers in `SceneView`.
- [ ] Room metadata (`owner`, `privacyLevel`, `storySignificance`, `designerNotes`) saves on `RoomDefinition`.

### Phase 6 — Validation
- [ ] Validation Panel lists `Error`, `Warning`, and `Info` issues with accurate counts.
- [ ] Clicking an issue selects/frames the offending scene object or highlights the property.

### Phase 7 & 8 — Advanced Layout & House Builder
- [ ] L-shaped/custom-polygon rooms generate watertight floors, walls, and ceilings without self-intersection crashes.
- [ ] Multi-room `HouseLayoutDefinition` builds connected rooms into a target scene cleanly.
- [x] Phase 4E (`RRSLayoutValidationTests`): room boundaries, rotated room roots, pairwise furniture AABB overlaps, compound child colliders, door/window clearance zones, wall intersections, collider/mesh fallback, and non-destructive validation.
- [x] Phase 5B (`RRSPhase5BRoomDuplicationTests`): room duplication, unique `RoomId`s, independent `RoomDefinition` assets & unique `.asset` paths, opening/furniture/container preservation, duplicate name handling, default/zero offsets, missing `RoomDefinition` fallback, and multi-room scene discovery.
- [x] Phase 5C (`RRSPhase5CLayoutPlannerTests`): oriented footprint corner calculation, missing `RoomDefinition` fallback, 2D SAT overlap and proximity detection for rotated rooms, XZ/Yaw snapping, Undo-safe room movement/rotation preserving child structure, and rotated footprint hit testing.
- [x] Phase 5D (`RRSPhase5DConnectivityTests`): adjacent aligned doors, rotated room doors, incompatible orientations, distant doors, partial overlap tolerance, windows ignored, isolated rooms, ambiguous candidates, multi-room chains, missing `RoomDefinition`s, and transform updates.
- [x] Phase 6A (`RRSPhase6AUITests`): `RRSUIStyles` component helpers, `RRSOverviewPanel` empty/populated refresh, and `RajappanRoomStudioWindow` 6-section navigation & clean close.
- [x] Phase 6B (`RRSPhase6BWallEditingTests`): per-wall defaults & global inheritance, height/thickness/material overrides & reset, disabled walls preserving openings & emitting warnings, single-wall regeneration, validation of overrides vs openings, and rotated room roots.
- [x] Phase 6C (`RRSPhase6COpeningConstructionTests`): preset application & independence, Kerala/guest presets, frame/trim/threshold cloning & reset, optional prefab placement & missing-prefab warnings, construction validation, and per-wall thickness opening positioning.
- [x] Phase 6D (`RRSPhase6DArchitecturalDetailsTests`): skirting around doors & disabled walls, stepped cornices respecting wall height overrides, wall trim skipping windows, square/rectangular/cylindrical pillars, beams, rotated rooms, safe regeneration/cleanup, and detail validation.
- [x] Phase 6E (`RRSPhase6EFloorSurfaceTests`): standard floor compatibility, tiled/patterned dual-submesh generation (`Grid`, `OffsetBrick`, `Diagonal`), Floor Surface Zones, rotated room regeneration, and tile/grout/zone validation.
- [x] Phase 6F (`RRSPhase6FCeilingTests`): flat ceiling backward compatibility, beam/panel/inset/decorative ceiling generation, rotated room & Undo safety, and ceiling design validation.
- [x] Phase 6G (`RRSPhase6GWallSurfaceTests`): standard painted compatibility, two-tone segment splitting & trim around openings, combined wall paneling, wallpaper UV tiling, feature surface sections, rotated room & Undo safety, and surface/section validation.
- [x] Phase 6H (`RRSPhase6HMaterialLibraryTests`): material library category/search filtering, non-destructive Undo-safe material assignment, scoped material presets, missing reference validation, and category inference.
- [x] Phase 7A (`RRSPhase7ALightingTests`): Point/Spot light generation under `_RRS_Lighting`, `_Manual_Lighting` preservation, fixture prefab instantiation, rotated room coordinates, preset application, Clear + Undo, and lighting validation.
- [x] Phase 7B (`RRSPhase7BDecorationTests`): unified catalog categorization & placement mode inference, Wall/Ceiling/Surface/Floor placement modes, decoration grouping/ungrouping, and vertical bounds layout validation.
- [x] Phase 7C (`RRSPhase7CScenePolishTests`): active-tool mutual exclusion, `DeactivateAllTools`, reversible room isolation/restoration preserving unrelated scene objects, container visibility Undo, and Studio window coordinator cleanup.
- [x] Phase 8A (`RRSPhase8AHouseWorkflowTests`): `HouseDefinition` creation & validation, non-destructive room association/removal, `BuildHouseSummary` overview metrics, `RRSHouseValidator` duplicate `RoomId` / spatial overlap / isolation detection, and `Undo`-safe `House Root` grouping/unpacking.
- [x] Phase 8B (`RRSPhase8BExportTests`): pre-export validation (`DestinationFolder`, missing `RoomDefinition`), non-destructive `BuildPreview`, `SceneHierarchy` room export skipping `_RRS_Preview` and respecting `PreserveRoomRoots`/`IncludeLighting`, and `DuplicateCopy` house export.
- [x] Phase 10 (`RRSPhase10ArchMeshToolsTests`): rectangular window/door mesh cutting, repeated cuts on the same wall, original mesh restoration, `_Manual_*` protection, mesh merge exclusion & chunking, Continuous Wall UVs & diagnostics, and selective optimization/restoration.
