# Rajappan Room Studio (RRS)

**Status:** Phase 10 Complete (Optional Architectural Mesh Cutting, UV Tools & Optimization)  
**Target Project:** *Detective Rajappan* (protagonist: **Rajappan / Arjun**)  
**Target Engine:** Unity `6000.3.5f2` (URP `17.3.0`)  
**Documentation Root:** `Assets/RajappanRoomStudio/Documentation/`

---

## 1. Purpose & Overview

**Rajappan Room Studio (RRS)** is a planned internal Unity Editor tool purpose-built for *Detective Rajappan*, a first-person detective investigation game set in **1990s Kerala**.

Previously, rooms and house prototypes in the project were assembled either manually in scenes (`Room1.unity`, `RoomElderson.unity`, `ProtoScene.unity`) or via monolithic, hard-coded editor scripts (`Assets/Editor/GenerateRoomScene.cs`, `Assets/Editor/GeneratePrototypeHouseScene.cs`, `Assets/Editor/SetupMaidsRoom.cs`). Those scripts proved the 1990s Kerala aesthetic and zone layout, but hard-coded coordinates make iterative level design, clue placement, and structural edits slow and error-prone.

RRS replaces ad-hoc scene-generation scripts with a **data-driven, non-destructive Unity Editor studio** tailored to *Detective Rajappan*'s rooms:

- Large traditional Kerala house (e.g., *Nadumuttam* / *Poomukham* / *Motta Maadi* zones)
- Suspect bedrooms, guest rooms, formal rooms, living rooms, dining rooms
- Kitchens, corridors, pooja rooms, maid's rooms, store rooms, and study/office spaces

---

## 2. Core Objectives

RRS is designed to let designers and developers:

1. **Author room layouts rapidly** using declarative `RoomDefinition` assets (dimensions, wall height/thickness, materials, ceiling toggle).
2. **Generate and regenerate room shells** (floor, walls, ceiling, wall segments, door/window openings) predictably without destroying manually arranged furniture, props, or clues.
3. **Place doors, windows, furniture, and props** from a searchable, categorized prefab catalogue without instantiating prefabs just to render previews.
4. **Author the investigation layer** (clues, evidence markers, documents, interactive/hidden objects, decoys, and room privacy/ownership metadata) in a way that cleanly bridges to `ClueData`, `ClueManager`, `PickupableItem`, and `HouseholdRoomZone` without coupling the editor tool to gameplay runtime logic.
5. **Validate layouts early** with clear, actionable warnings (missing prefabs, invalid openings, out-of-bounds objects, overlaps, blocked door clearances).
6. **Scale incrementally** from a single-room MVP (`RRS v0.1`) to multi-room connected house layouts and scene export.

---

## 3. Intended Workflow (End-State Vision)

```text
[Create / Open RoomDefinition (.asset)]
        │
        ▼
[Configure Dimensions, Materials & Metadata]
        │
        ▼
[Generate / Regenerate Structural Shell]  ──► Floor, Walls, Ceiling (tracked under GeneratedRoot)
        │
        ▼
[Place Doors & Windows]                   ──► Wall-segment openings + Door/Window prefabs
        │
        ▼
[Populate Furniture, Props & Clues]       ──► Placed under Manual/Preserved containers
        │
        ▼
[Run Layout & Investigation Validation]   ──► Actionable warnings in Validation Panel
        │
        ▼
[Save Room Asset & Export/Build to Scene] ──► Ready for Play Mode & lighting/navmesh bake
```

---

## 4. Current Development Status

| Milestone | Status | Notes |
| :--- | :--- | :--- |
| Project Inspection & Audit | **Completed** | Verified Unity `6000.3.5f2`, URP `17.3.0`, ProBuilder `6.0.9`, existing clues/models/scripts. |
| Architecture & Planning Docs | **Completed** | All 8 planning documents authored in `Assets/RajappanRoomStudio/Documentation/`. |
| **RRS v0.1 (MVP — Phases 1–2)** | **Implemented** | RoomDefinition, Studio Window, Room Root, Floor, Walls, Ceiling, Unified Shell, Undo, EditMode tests. |
| **Phase 3 (Openings, Doors & Windows)** | **Implemented** | Segmented walls, `RoomOpening` + presets, Door & Window prefab placement, Opening Management UI, SceneView visualization. |
| **Phase 4 (Furniture Placement, Snapping, Browser, Arrangement & Layout Validation)** | **Implemented** | `_RRS_Placed_Furniture`, SceneView placement, grid/rotation snapping, virtualized prefab catalog, multi-selection alignment/distribution/wall arrangement, and Phase 4E diagnostic room layout validation. |
| **Phase 5B (Room Duplication & Multi-Room Workflow)** | **Implemented** | Safe room duplication (`RRSRoomDuplicationUtility`), independent `RoomDefinition` asset cloning, and **Scene Rooms & Duplication** multi-room panel. |
| **Phase 5C (Spatial Layout & Scene Planning)** | **Implemented** | Toggleable **Room Layout View** (`RRSSceneViewLayoutOverlay`), 2D oriented footprints, XZ move + Yaw disc handles, grid/rotation snapping, and 2D SAT overlap/proximity warnings. |
| **Phase 5D (Room Connections & Doorway Planning)** | **Implemented** | On-demand door connectivity graph (`RRSRoomConnectivityUtility`), SceneView connection/unmatched-door/isolated-room visualization, and **Room Connections (Phase 5D)** panel. |
| **Phase 6A (UI/UX Overhaul)** | **Implemented** | Compact header, 6-section sidebar navigation (**Overview**, **Room**, **Openings**, **Furniture**, **Layout**, **Analysis**), `RRSOverviewPanel` dashboard, and `RRSUIStyles` design system. |
| **Phase 6B (Architectural Wall Editing)** | **Implemented** | Per-wall `RoomWallConfig` overrides (enabled, label, height, thickness, material), **Wall Editing** UI, SceneView wall selection (`RRSSceneViewWallOverlay`), and `RegenerateSingleWall`. |
| **Phase 6C (Advanced Door & Window Construction)** | **Implemented** | `RoomOpeningConstruction` (`FrameConfig`, `TrimConfig`, `ThresholdConfig`), expanded `RoomOpeningPresets`, per-opening **Apply Preset**, Frame/Trim/Threshold placement, and SceneView height/sill handles. |
| **Phase 6D (Architectural Details)** | **Implemented** | `RoomArchitecturalDetails` & `RRSArchitecturalDetailsGenerator` (Skirting, Cornices, Wall Trim, Pillars, Beams) under `_Generated_ArchitecturalDetails`, **Details** tab, and SceneView handles. |
| **Phase 6E (Floor Design & Surface Customization)** | **Implemented** | Dual-submesh tiled/patterned floors (`Grid`, `OffsetBrick`, `Diagonal`), Floor Surface Zones, **Floor / Surfaces** tab, SceneView zone handles, and tile/zone validation. |
| **Phase 6F (Ceiling Design & Interior Ceilings)** | **Implemented** | Configurable ceiling styles (`Flat`, `Beam`, `Panel`, `Inset`, `Decorative`), combined-mesh ceiling builder, **Ceiling Design** tab, and SceneView ceiling preview/inset handles. |
| **Phase 6G (Wall Surface Design & Material Editing)** | **Implemented** | Per-wall `RoomWallSurfaceSettings` (`StandardPainted`, `TexturedWallpaper`, `TwoTone`, `Paneled`), `WallSurfaceSections`, **Wall Surfaces** tab, and SceneView split/section handles. |
| **Phase 6H (Room Visual Polish & Material Library)** | **Implemented** | Centralized `RRSMaterialLibrary` asset, virtualized Material Browser (`RRSMaterialLibraryPanel`) with cached `AssetPreview` thumbnails, unified material assignment, and material presets. |
| **Phase 7A (Lighting & Atmosphere Tools)** | **Implemented** | Room-level lighting (`Point`, `Spot`, `Directional`, `Area`) under `_RRS_Lighting`, optional fixture prefabs, built-in/asset lighting presets, **Lighting** tab, and SceneView guides/handles. |
| **Phase 7B (Furniture & Interior Decoration)** | **Implemented** | Expanded unified interior catalog (`Props`, `WallDecorations`, placement modes), `RRSDecorationPlacementUtility` (`Floor`, `Wall`, `Ceiling`, `Surface`, `Free`), and decoration grouping. |
| **Phase 7C (Scene Polish & Composition)** | **Implemented** | `RRSSceneViewToolCoordinator` (single active tool + `Escape` cancel + reversible room isolation), `RRSSceneViewToolbarOverlay` SceneView HUD, and standardized SceneView palette. |

### Managing Openings in the Studio
1. Open **Tools > Rajappan Room Studio > Open Studio** and select or create a `RoomDefinition`.
2. In the **Openings** section, choose a **Target Wall** (`North`, `South`, `East`, `West`) and click **+ Add Door**, **+ Add Window**, or **Add Preset**.
3. Expand any opening foldout under **Doors** or **Windows** to edit its type, wall side, horizontal offset, width, height, vertical/sill offset, prefab reference, or facing flip, or click **Remove Opening**.
4. **SceneView Visualization & Positioning (Phase 3E):** When the Studio window is open and the room exists in the active scene, doors (cyan) and windows (amber + sill line) appear as interactive outlines on the walls. Click an opening's center dot in `SceneView` to select it (syncing with the Studio panel) and drag its constrained horizontal arrow slider to reposition it along the wall with `Undo`.
5. Review inline validation messages, then click **Regen Walls**, **Gen Doors**, or **Gen Windows** (or **Generate Room Shell** above) when ready to update scene geometry.

### Room Layout Validation (Phase 4E)
1. In the **Room Layout Validation** section of the Studio window, click **Validate Room** to run a non-destructive diagnostic check on `_RRS_Placed_Furniture` (click **Clear Results** to dismiss).
2. **Checks & Severities:**
   - **Error:** Furniture pivot outside the room footprint, or footprint extending > `0.10m` outside `Width × Length`.
   - **Warning:** Slight boundary crossing (> `0.005m`), pairwise furniture AABB overlap, doorway clearance obstruction (`0.80m` approximate zone), window clearance obstruction (`0.25m` approximate zone, respecting sill height), and perimeter wall intersection/encroachment (`0.02m` margin).
   - **Info:** Furniture with no active `Collider` or `MeshFilter` bounds (spatial checks skipped).
3. **Approximations & Known Limitations:** Bounds are computed in room-local space (supporting translated/rotated room roots) using active non-trigger `Collider`s first and falling back to `MeshFilter.sharedMesh` bounds. Pairwise overlaps and opening/wall clearances use axis-aligned bounding boxes (AABB) in room-local space, and doorway checks do not simulate door swing arcs.
4. **Inspecting Results:** Toggle **Group by Object** to switch between severity grouping and per-object grouping, toggle **SceneView Highlights** for optional non-persistent wireframe outlines, and click **Select** or **Focus** on any issue to ping or frame the affected furniture in `SceneView`.

### Multi-Room Workflow & Room Duplication (Phase 5B)
1. Use the **Scene Rooms & Duplication** panel (always visible at the top of the Studio window) to view all `RRSRoomRoot` instances in the active scene, their room types, dimensions, and lightweight `RoomDefinition` validation status.
2. Click **Select**, **Ping**, or **Focus** on any room row to navigate between rooms in the Hierarchy, Studio Inspector, and `SceneView`, or click **Refresh Rooms** / **+ Create Room**.
3. To duplicate a room safely, click **Set Dup Source** on a room row (or use the active room), enter a **New Room Name** and optional **Offset (m)** (defaults to `Width + 2m` on X; click **Zero** for `0, 0, 0`), and click **Duplicate Selected Room**.
4. Duplication clones the `RoomDefinition` with a new `RoomId`, new `OpeningId`s, and a unique `.asset` path (never overwriting existing assets), rebinds all `_Generated_Structure`, `_Manual_*`, and `_RRS_Placed_Furniture` references on the duplicated root, registers `Undo`, and leaves the original room untouched.

### Spatial Layout Planner (Phase 5C)
1. In **Scene Rooms & Duplication**, toggle **Room Layout View** ON to render 2D footprints (name, type, dimensions, North orientation arrow, and conflict highlights) for all `RRSRoomRoot`s in the active scene.
2. Click **Top-Down View** to frame all scene rooms from above.
3. Click any footprint in `SceneView` to select its `RRSRoomRoot` and sync with the Studio window; drag the XZ handle to move the entire room (preserving Y height) or drag the green Yaw disc / click **Rotate -90°** / **Rotate +90°** to rotate with `Undo`.
4. Configure **Grid Snap** (`Size (m)`), **Rot Snap** (`Step (°)`), and **Min Room Gap (m)**; 2D SAT overlap and proximity warnings are displayed visually without blocking editing or auto-moving rooms.

### Room Connections & Doorway Planning (Phase 5D)
1. In **Room Connections (Phase 5D)**, click **Analyze Connections** to inspect all `RRSRoomRoot`s and `RoomOpeningType.Door` openings in the active scene (windows are ignored).
2. View total/connected/isolated room counts, detected doorway connections, unmatched doors, and non-blocking warnings.
3. Toggle **Show Connections in SceneView** to visualize green/amber connection lines between rooms, orange unmatched-door discs, and `[ISOLATED]` labels; click **Select** or **Ping** on any result to jump to the corresponding room root.

### Studio Navigation & Overview (Phase 6A)
- Use the left sidebar to switch between **Overview**, **Room**, **Openings**, **Furniture**, **Layout**, and **Analysis** without losing `SerializedObject` bindings or panel state.
- **Overview** summarizes the active scene, active room status, quick actions (**+ Create Room**, **Generate Shell**, **Layout Planner**, **Validate Room**, **Analyze Connections**), and context-aware shortcuts for the current Unity Selection.

### Per-Wall Editing & Construction (Phase 6B)
1. In the **Room** section, use **Wall Editing (Per-Wall Overrides)** to select **North**, **South**, **East**, or **West** (or toggle **SceneView Wall Highlights** and click a wall directly in `SceneView`).
2. Toggle **Wall Enabled**, set an optional **Wall Label**, or enable explicit overrides for **Height (m)**, **Thickness (m)**, and **Wall Material** (inherited values remain clearly labeled and can be reset individually or via **Reset Wall to Defaults**).
3. Click **Regenerate Wall** to safely rebuild only the selected wall (preserving sibling walls and manual containers) or use **Generate Room Shell** / **Walls** to rebuild the full structure. Disabling a wall skips its geometry while preserving any `RoomOpening` data and emitting a validation warning.

### Advanced Opening Construction & Presets (Phase 6C)
- In the **Openings** section, expand any Door or Window card to apply a **RoomOpeningPreset** (e.g., `GuestRoomDoor`, `KeralaTraditionalWindow`, `LargeWindow`), edit optional **Notes**, or enable **Frame**, **Trim**, and (for Doors) **Threshold** sub-prefabs.
- In `SceneView`, select an opening to drag its horizontal position arrow, top-center **Height** cube handle, or (for Windows) bottom-center **Sill Height** cube handle with `Undo`.

### Architectural Details (Phase 6D)
- Open the **Details** tab in the Studio sidebar to configure **Skirting Boards**, **Cornices**, **Wall Decorative Trim**, **Pillars & Columns** (Square, Rectangular, Cylindrical), and **Decorative Beams**.
- Click **Generate / Regen Details** to build geometry under `_Generated_ArchitecturalDetails` (automatically skipping disabled walls and opening intervals for skirting/wall trim), or toggle **SceneView Pillar & Beam Handles** to position and rotate pillars/beams directly in `SceneView`.

### Floor Design & Surface Customization (Phase 6E)
- Open the **Floor** tab to switch between **Standard**, **Tiled**, and **Patterned** modes (`Grid`, `OffsetBrick`, `Diagonal`), configure tile dimensions, grout width, rotation, and tile/grout materials, and add **Floor Surface Zones**.
- Toggle **SceneView Pattern & Zone Preview** to preview tile grids and move/rotate zones with `Undo`, then click **Generate / Regen Floor** to build a single dual-submesh floor mesh (preserving the standard `BoxCollider` and `Standard` mode compatibility).

### Ceiling Design & Interior Ceilings (Phase 6F)
- Open the **Ceiling** tab to choose between **Flat** (classic slab), **Beam** (AlongX, AlongZ, CrossGrid), **Panel** (coffered grid), **Inset** (recessed center + border), and **Decorative** ceiling styles.
- Configure height override, thickness, style-specific dimensions/materials/prefabs, toggle **SceneView Ceiling Preview** (with interactive Inset width/length handles), and click **Generate / Regen Ceiling**.

### Wall Surface Design & Material Editing (Phase 6G)
- Open the **Wall Surfaces** tab to customize each wall (`North`, `South`, `East`, `West`) independently: **StandardPainted**, **TexturedWallpaper** (with UV tiling), **TwoTone** (split height, lower/upper materials, transition trim), or **Paneled** (`Rectangular`, `Vertical`, `Horizontal`, `Decorative`), plus **Wall Surface Sections**.
- Toggle **SceneView Wall Surface Preview** to view two-tone split lines and position feature sections along the wall with `Undo`, then click **Regen Selected Wall** or **Regen All Walls**.

### Material Library & Presets (Phase 6H)
- Open the **Materials** tab to create or load an `RRSMaterialLibrary` asset and click **Scan Project Materials** to index project `.mat` files into categories (`Wall`, `Floor`, `Ceiling`, `Wood`, `Metal`, `Glass`, `Stone`, `Decorative`, `Other`).
- Search, filter, preview thumbnails, and assign any material to global surfaces, per-wall overrides, two-tone/panel surfaces, floor tiles/grout, architectural details, or ceiling styles with `Undo`, or save/apply **Material Presets**.

### Lighting & Atmosphere Tools (Phase 7A)
- Open the **Lighting** tab to add, duplicate, focus, or configure room lights (`Point`, `Spot`, `Directional`, `Area`) with optional fixture prefabs and Kelvin color temperature presets, or apply built-in/custom `RRSLightingPresetAsset`s.
- Toggle **SceneView Lighting Guides** to preview light ranges/cones and move/rotate lights in `SceneView` with `Undo`, then click **Generate / Regen Lights** to build them under `_RRS_Lighting` (preserving `_Manual_Lighting` and global `RenderSettings`).

### Furniture & Interior Decoration Workflow (Phase 7B)
- In the **Furniture** tab, browse the expanded interior catalog (`Props`, `WallDecorations`, `Lighting`, `Decorations`, etc.) and expand **Interior Decoration & Grouping (Phase 7B)** to place prefabs using **Floor**, **Wall**, **Ceiling**, **Surface** (parented on top of a target table/shelf), or **Free** mode.
- Select multiple placed items and click **Group Selected** (e.g., `Bed Setup`, `Desk Arrangement`) or **Ungroup Selected** with `Undo` support.

### SceneView Workflow & Composition (Phase 7C)
- Use the compact **RRS SceneView Toolbar** (top-left of `SceneView` while the Studio window is open) to switch active tools (**Off**, **Layout**, **Walls**, **Details**, **Floor**, **Ceiling**, **Lights**), **Focus** or **Isolate / Restore** the active room, or press **Escape** / click **Cancel** to deactivate the active tool.
- Only one interactive SceneView tool is active at a time (`RRSSceneViewToolCoordinator`), preventing handle conflicts and preserving Unity transform tools when `Tool: None`.

---

## 5. Documentation Index

| Document | Description |
| :--- | :--- |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Modular subsystems, data model, geometry/opening strategy, investigation decoupling, and technical decisions. |
| [UI_DESIGN.md](UI_DESIGN.md) | Editor window layout, UI Toolkit + SceneView integration, editing modes, wireframe, and workflow. |
| [ROADMAP.md](ROADMAP.md) | Phased development plan (Phases 1–8) with scope, dependencies, outputs, acceptance tests, and risks. |
| [TESTING.md](TESTING.md) | Testing strategy (EditMode tests + manual Editor checklists) and per-phase acceptance criteria. |
| [IMPLEMENTATION_RULES.md](IMPLEMENTATION_RULES.md) | Guardrails for future AI-assisted and human development (scope, Undo, assembly boundaries, safety). |
| [DEVELOPMENT_LOG.md](DEVELOPMENT_LOG.md) | Chronological project log of planning and implementation sessions. |
| [CHANGELOG.md](CHANGELOG.md) | Versioned change history starting from `0.0.1-planning`. |
