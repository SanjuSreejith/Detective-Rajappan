# Rajappan Room Studio (RRS) — UI & Workflow Design

---

## 1. UI Technology Decision

- **Editor Window (`RajappanRoomStudioWindow`):** **UI Toolkit** (`VisualElement`, UXML, USS, `SerializedObject` bindings) for crisp, resizable, multi-panel docking and virtualized lists/grids.
- **3D Viewport:** **Unity `SceneView`** integrated via `SceneView.duringSceneGui`, custom `Handles`, and `EditorTool`s. Using the native `SceneView` avoids reinventing 3D camera controls, lighting previews, gizmos, and selection, while keeping the studio lightweight.

---

## 2. Editor Window Layout & Panels

```text
+---------------------------------------------------------------------------------------------------+
| [RRS]  Room: [Master_Bedroom_01 v]  [New] [Save]  |  Mode: [Layout|Structure|Openings|Furn|Inv|Val] |
|        [Generate / Regenerate]  [Clear Generated] |  Snap: [0.25m v]  Rot: [15° v]  [Overlay: ON] |
+--------------------+---------------------------------------------------+--------------------------+
| ROOM HIERARCHY     |                                                   | INSPECTOR / PROPERTIES   |
|                    |                                                   |                          |
| > Room Definition  |           UNITY SCENEVIEW (3D VIEWPORT)           | [Selected: Room / Wall / |
|   - Structure      |                                                   |  Door / Furniture / Clue]|
|     - Floor        |   +-------------------------------------------+   |                          |
|     - Ceiling      |   |  3D Room Shell + Interactive Handles      |   | Name:   Master Bedroom   |
|     - Wall_North   |   |  - Dimension drag handles (Layout mode)   |   | Type:   Bedroom          |
|     - Wall_South   |   |  - Opening slide handles (Openings mode)  |   | Width:  [ 6.0 ] m        |
|     - Wall_East    |   |  - Placement raycast preview (Furn mode)  |   | Length: [ 5.0 ] m        |
|     - Wall_West    |   |  - Clue badges [MC] [C] [UC] (Inv mode)   |   | Height: [ 3.2 ] m        |
|   - Openings       |   +-------------------------------------------+   | Thick:  [ 0.2 ] m        |
|     - Door_01      |                                                   | Ceiling:[x]              |
|     - Window_01    |   [SceneView Floating Overlay: Quick Mode / Snap] |                          |
|   - Furniture (4)  +---------------------------------------------------+ Floor Mat: [RM_Floor]    |
|   - Props (7)      | ASSET BROWSER (Dockable Bottom/Tab)               | Wall Mat:  [RM_Wall]     |
|   - Clues (3)      | [All|Furn|Props|Doors|Windows|Clues] [Search...]  |                          |
|                    | [img] DrawerMesha  [img] WeavedChair  [img] Kindi | Metadata:                |
|                    | [img] Petrolmax    [img] Radio        [img] Trunk | Owner: [BigBrother]      |
+--------------------+---------------------------------------------------+ Privacy: [Private v]     |
| VALIDATION PANEL   [Errors: 0] [Warnings: 2] [Info: 1]   [Validate Now]                          |
|  [!] Warning: Window_01 has no prefab assigned (using structural opening fallback).   [Select]    |
|  [!] Warning: Clue "B_MC-1" is within 0.2m of DrawerMesha bounds.                     [Focus]     |
+---------------------------------------------------------------------------------------------------+
```

---

## 3. Panel Responsibilities

| Panel | Purpose | v0.1 Scope |
| :--- | :--- | :--- |
| **Main Toolbar** | Active `RoomDefinition` selector, New/Save, Mode tabs, Generate/Regenerate, Clear Generated, Snap settings, Overlay toggle. | Room selector, New/Save, Generate/Regenerate, Clear Generated. |
| **Left: Room Hierarchy** | Tree view of `RoomDefinition` structure, openings, furniture, props, and clues; clicking selects both data entry and scene `GameObject`. | Basic section list (Structure, Floor, Walls, Ceiling). |
| **Center: SceneView** | Live 3D editing via `Handles` and raycast placement. | Wireframe bounds preview + generated mesh inspection. |
| **Right: Inspector Panel** | Context-sensitive properties for whatever is selected (Room dimensions/materials, Wall, Door, Furniture, Clue, or Metadata). | Room identity, dimensions, materials, ceiling toggle. |
| **Bottom: Asset Browser** | Searchable, categorized prefab grid using `AssetPreview` thumbnails. Click or drag to place in SceneView. | *Deferred to Phase 4.* |
| **Bottom: Validation Panel** | Collapsible list of `Error`/`Warning`/`Info` items with `[Select]` / `[Focus]` actions. | *Deferred to Phase 6 (v0.1 logs warnings to Console).* |

---

## 4. Editing Modes

| Mode | Purpose | SceneView Interaction |
| :--- | :--- | :--- |
| **Layout** | Define room footprint (`width`, `length`), origin, and (Phase 7+) custom wall vertices. | Drag edge/corner `Handles` to resize room dimensions. |
| **Structure** | Configure `wallHeight`, `wallThickness`, ceiling toggle, and floor/wall/ceiling materials. | Visualizes wall thickness & ceiling height guides. |
| **Openings** *(Phase 3)* | Place, slide, resize, and flip doors and windows along walls. | Slide openings along wall axis; displays door swing arc gizmo. |
| **Furniture** *(Phase 4)* | Place and arrange large furniture (`DrawerMesha`, beds, cupboards, tables). | Floor-snapped raycast placement, grid/angle snap, `Ctrl+D` duplicate. |
| **Props** *(Phase 4–5)* | Place household props & decorations (`Kindi`, `Petrolmax`, `TransistorRadio`, `Ammikall`). | Surface-snapped raycast (places on top of tables/shelves as well as floor). |
| **Investigation** *(Phase 5)* | Place clues, evidence, documents, hidden items, and decoys; edit `clueId`/`clueTag`. | Displays color-coded clue badges (`MC` gold, `C` cyan, `UC` gray, `Hidden` purple). |
| **Validation** *(Phase 6)* | Inspect spatial & data issues. | Highlights out-of-bounds objects, overlaps, and blocked door clearances in red/amber. |

---

## 5. End-to-End Designer Workflow

```mermaid
sequenceDiagram
    participant D as Designer
    participant UI as RRS Window
    participant Data as RoomDefinition (.asset)
    participant Gen as Geometry Generator
    participant Scene as Unity SceneView

    D->>UI: Click "New Room" ("MaidRoom_01", MaidRoom)
    UI->>Data: Create & save RoomDefinition asset
    D->>UI: Set 4m x 3.5m, Height 3.0m, Thick 0.2m, Materials
    D->>UI: Click "Generate Structure"
    UI->>Gen: Build Floor, 4 Walls, Ceiling
    Gen->>Scene: Spawn under RRS_Room_MaidRoom_01/_Generated_Structure
    D->>UI: Switch to Openings Mode -> Add Door & Window
    UI->>Gen: Regenerate segmented walls + place openings
    D->>UI: Switch to Furniture/Props -> Place Trunk, Chair, Lamp
    UI->>Scene: Instantiate under _Manual_Furniture / _Manual_Props
    D->>UI: Switch to Investigation -> Place Clue M_MC-1
    UI->>Scene: Instantiate under _Manual_Clues
    D->>UI: Click "Validate" -> Fix 1 overlap warning
    D->>UI: Click "Save" -> Ready for Play Mode
```

---

## 5. Spatial Layout Planner UI (Phase 5C)
- Located inside the **Scene Rooms & Duplication** section of `RajappanRoomStudioWindow`:
  - **Room Layout View** toggle enables/disables `RRSSceneViewLayoutOverlay`.
  - **Top-Down View** frames all active-scene `RRSRoomRoot`s from above.
  - **Grid Snap** (`Size (m)`), **Rot Snap** (`Step (°)`), and **Min Room Gap (m)** controls configure snapping and proximity checks.
  - **Rotate -90° / +90°** quick actions and live selected room transform readout synchronize with `Selection.selectionChanged` and `SceneView` `Handles`.

---

## 6. Room Connections Panel (Phase 5D)
- **Room Connections (Phase 5D)** sits in `RajappanRoomStudioWindow` with **Analyze Connections**, **Clear**, **Show Connections in SceneView**, summary counts, and clickable **Select** / **Ping** rows for detected connections, isolated rooms, and unmatched doors.

---

## 7. Phase 6A Navigation & Dashboard Overhaul
- **Compact Header:** Displays title, active room badge, quick **Save** button, and version pill.
- **Left Sidebar Navigation:** **Overview** (`RRSOverviewPanel`), **Room** (Management, Dimensions, Structure, Scene Integration, Geometry), **Openings**, **Furniture**, **Layout** (Multi-Room, Duplication, Spatial Planner), and **Analysis** (Layout Validation, Room Connections, Definition Validation).
- **Context-Aware Empty States:** Room-dependent tabs (**Room**, **Openings**, **Furniture**) show clear empty states when no `RoomDefinition` is loaded, while **Overview**, **Layout**, and **Analysis** remain accessible.

---

## 8. Wall Editing UI & SceneView Selection (Phase 6B)
- **Wall Editing (Per-Wall Overrides)** inside the **Room** section provides a 4-wall selector (`North`, `South`, `East`, `West`), **SceneView Wall Highlights** toggle, **Wall Enabled** toggle, **Wall Label**, per-property **Override** toggles with `"Inherited"`/`"Overridden"` status labels and **Reset** buttons, **Reset Wall to Defaults**, and **Regenerate Wall**.

---

## 9. Advanced Openings UI & SceneView Handles (Phase 6C)
- Each opening card in **Openings** includes an **Apply Preset** selector, optional **Notes**, and a **Construction (Frame / Trim)** sub-card (exposing **Door Threshold** controls only when `OpeningType == Door`).
- `RRSSceneViewOpeningOverlay` adds top-center Height and (for Windows) bottom-center Sill Height `Handles.Slider` controls alongside the horizontal wall slider.

---

## 10. Architectural Details UI & SceneView (Phase 6D)
- Added the **Details** sidebar section (`RRSArchitecturalDetailsPanel`) with **Generate / Regen Details**, **Clear**, **Reset All**, **SceneView Pillar & Beam Handles** toggle, and organized sub-cards for Skirting, Cornices, Wall Trim, Pillars & Columns, and Decorative Beams.

---

## 11. Floor / Surfaces UI & SceneView Preview (Phase 6E)
- Added the **Floor** sidebar section (`RRSFloorSurfacePanel`) with **Generate / Regenerate Floor**, **Reset All**, **SceneView Pattern & Zone Preview** toggle, Primary Floor Surface controls, and Floor Surface Zones management (`RRSSceneViewFloorOverlay`).

---

## 12. Ceiling Design UI & SceneView Preview (Phase 6F)
- Added the **Ceiling** sidebar section (`RRSCeilingDesignPanel`) showing only controls relevant to the selected `RoomCeilingStyle` (`Flat`, `Beam`, `Panel`, `Inset`, `Decorative`), plus **SceneView Ceiling Preview** (`RRSSceneViewCeilingOverlay`) with Inset resize handles.

---

## 13. Wall Surfaces UI & SceneView Preview (Phase 6G)
- Added the **Wall Surfaces** sidebar section (`RRSWallSurfacesPanel`) with wall selector, contextual finish mode settings, **Wall Surface Sections** list, **SceneView Wall Surface Preview** (`RRSSceneViewWallSurfaceOverlay`), and **Regen Selected Wall** / **Regen All Walls**.

---

## 14. Material Library & Browser UI (Phase 6H)
- Added the **Materials** sidebar section (`RRSMaterialLibraryPanel`) with library asset management, **Scan Project Materials**, search + category filter, virtualized `ListView` with cached thumbnails, preview/assignment card, and **Material Presets** card.

---

## 15. Lighting & Atmosphere UI (Phase 7A)
- Added the **Lighting** sidebar section (`RRSLightingPanel`) with **Generate / Regen Lights**, **Clear**, **SceneView Lighting Guides** (`RRSSceneViewLightingOverlay`), built-in/asset presets, light list (**Add**, **Dup**, **Focus**, **Del**), and contextual light inspector.

---

## 16. Interior Decoration & Grouping UI (Phase 7B)
- Added **Interior Decoration & Grouping (Phase 7B)** (`RRSDecorationView`) inside `RRSFurniturePanel` with **Placement Mode** selector (`Floor`, `Wall`, `Ceiling`, `Surface`, `Free`), contextual Wall/Surface/Position controls, and **Group Selected** / **Ungroup Selected** with quick arrangement name chips.

---

## 17. SceneView Toolbar & Active-Tool Header (Phase 7C)
- Added `RRSSceneViewToolbarOverlay` in the top-left of `SceneView` with **Focus**, **Isolate / Restore**, tool pills (**Off**, **Layout**, **Walls**, **Details**, **Floor**, **Ceiling**, **Lights**), and **Cancel** (`Escape`), plus an active-tool badge in `RajappanRoomStudioWindow`'s header.

---

## 18. House Project & Multi-Room Workflow UI (Phase 8A)
- Added the **House** sidebar section (`RRSStudioSection.House`, `RRSHousePanel`) inside `RajappanRoomStudioWindow`.
- Includes **House Project** selector/creator, **House Overview** (status badge, room counts, approx. floor area, room type distribution, connectivity & spatial conflict summary), **House Rooms** list (**Select**, **Ping**, **Focus**, **Dup**, **Spawn**, **Remove**), **House Spatial Layout** (reusing `RRSSceneViewLayoutOverlay` and `RRSLayoutPlannerUtility`), **House Validation** (severity-based issues with **Select** / **Ping** / **Focus**), and **House Metadata, Settings & Organization** (including optional **Group Under House Root** / **Unpack House Root**).

---

## 19. Export & Gameplay Integration UI (Phase 8B)
- Added the **Export** sidebar section (`RRSStudioSection.Export`, `RRSExportPanel`) inside `RajappanRoomStudioWindow`.
- Includes quick scope buttons (**Export Room**, **Selected Rooms**, **Export House**), **Export Mode** (`SceneHierarchy`, `PrefabAsset`, `DuplicateCopy`), destination folder browser, inclusion/simplification toggles, non-destructive **Hierarchy Preview & Pre-Export Validation**, **Confirm & Export**, and **Locate Exported**.
