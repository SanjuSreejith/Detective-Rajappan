# Rajappan Room Studio (RRS) — Release Readiness Guide

**Version:** `0.1.0-phase9`  
**Target Engine:** Unity `6000.3.5f2` (URP `17.3.0`)  
**Scope:** Internal Editor Tool (`Assets/RajappanRoomStudio/`)

---

## 1. RRS Overview
**Rajappan Room Studio (RRS)** is a data-driven, non-destructive Unity Editor studio for designing rooms, interiors, multi-room layouts, houses, and gameplay-ready exports for *Detective Rajappan*. It separates declarative `ScriptableObject` definitions (`RoomDefinition`, `HouseDefinition`) from generated scene hierarchies (`RRSRoomRoot`) so structural regeneration never destroys manually placed furniture, props, clues, or lighting.

---

## 2. System Architecture
- **`RajappanRoomStudio.Runtime`** (`Assets/RajappanRoomStudio/Runtime/`): Zero-dependency runtime data models (`RoomDefinition`, `HouseDefinition`, `RoomOpening`, `RoomWallConfig`, `RoomArchitecturalDetailsConfig`, `RoomFloorConfig`, `RoomCeilingDesignConfig`, `RoomWallSurfaceSectionConfig`, `RoomLightingConfig`, `RRSMaterialLibrary`, `RRSRoomRoot`) and stateless validators (`RoomDefinitionValidator`, `HouseDefinitionValidator`).
- **`RajappanRoomStudio.Editor`** (`Assets/RajappanRoomStudio/Editor/`): Procedural generators, SceneView overlays coordinated by `RRSSceneViewToolCoordinator`, UI Toolkit panels hosted in `RajappanRoomStudioWindow` (`Tools > Rajappan Room Studio > Open Studio`), house management (`RRSHouseManager`), and non-destructive export (`RRSExportUtility`).
- **`RajappanRoomStudio.Tests.Editor`** (`Assets/RajappanRoomStudio/Tests/Editor/`): 194 EditMode NUnit tests covering Phases 1 through 8B.

---

## 3. Main Workflows & Setup
1. **Open Studio:** `Tools > Rajappan Room Studio > Open Studio`.
2. **Create a Room:** Use **Overview** or **Room** to create a `RoomDefinition` asset and spawn its `RRSRoomRoot` (`RRS_Room_<Name>`) in the active scene.
3. **Generate Shell & Components:** Generate full shell (`Floor`, `Walls`, `Ceiling`) or regenerate individual parts; manual containers (`_Manual_Furniture`, `_Manual_Props`, `_Manual_Clues`, `_Manual_Lighting`) remain untouched.
4. **Openings:** Add/edit doors and windows in **Openings** using presets or custom dimensions/offsets, with live SceneView handles and wall segmentation.
5. **Furniture & Decoration:** Browse prefabs in **Furniture**, place with snapping (`Floor`, `Wall`, `Ceiling`, `Surface`, `Free`), align/distribute, and group/ungroup with `Undo`.
6. **Architectural Details & Surfaces:** Configure skirting, cornices, wall trim, pillars, beams (**Details**), floor tiles/patterns/zones (**Floor**), ceiling styles (**Ceiling**), wall finishes/sections (**Wall Surfaces**), and centralized materials (**Materials**).
7. **Lighting:** Configure `Point`, `Spot`, `Directional`, and `Area` lights and presets under `_RRS_Lighting` (**Lighting**).
8. **Layout Planning:** Manage multi-room placement, 2D SAT footprint overlap checks, and doorway connectivity analysis (**Layout**, **Analysis**).
9. **House Management:** Create or open a `HouseDefinition` in **House**, associate independent `RoomDefinition`s, review dashboard metrics, validate the house, and optionally group rooms under `RRS_House_<Name>`.
10. **Export & Integration:** Open **Export**, choose scope (**Room**, **Selected Rooms**, **House**) and mode (**SceneHierarchy**, **PrefabAsset**, **DuplicateCopy**), review the dry-run hierarchy preview and validation report, and export without modifying source rooms.

---

## 4. Validation, Undo & Data Safety Notes
- **Validation:** `RoomDefinitionValidator`, `RRSLayoutValidator`, `HouseDefinitionValidator`, `RRSHouseValidator`, and `RRSExportValidator` report severity-based issues (`Info`, `Warning`, `Error`) without auto-fixing user data.
- **Undo/Redo:** Scene transforms, room/house associations, material assignments, grouping, and exports register `Undo` records.
- **Protected Containers:** `_Manual_Furniture`, `_Manual_Props`, `_Manual_Clues`, and `_Manual_Lighting` are never cleared during regeneration.
- **Decoupled Assets:** Removing a room from a `HouseDefinition` only removes the list reference; it never deletes `RoomDefinition` assets or scene GameObjects.

---

## 5. Known Limitations
- **Unity Test Runner Execution:** In the Phase 9 audit environment, the Unity Editor held the project lock, so the 194 EditMode tests were verified via full `dotnet build` compilation (`0 Warning(s), 0 Error(s)`) and must be executed inside Unity's **Test Runner (EditMode)** window.
- **Single Active Scene Scope:** `RoomRootManager`, `RRSHouseManager`, and `RRSExportUtility` resolve `RRSRoomRoot` instances in `SceneManager.GetActiveScene()`.
- **No Multi-Storey / Structural Engineering:** Vertical stacking of full multi-storey buildings, roofs, staircases, plumbing, and electrical routing are intentionally out of scope.

---

## 6. Final Release Checklist
- [x] Compilation verified (`dotnet build` -> `0 Warning(s), 0 Error(s)`)
- [x] Assembly isolation verified (`RajappanRoomStudio.Runtime` has zero `UnityEditor` references)
- [ ] All existing tests executed in Unity Test Runner (194 EditMode tests authored & compiled; in-editor Test Runner execution pending user run)
- [x] Regression bugs fixed (`RajappanRoomStudioWindow` active-section filtering on hierarchy/selection changes & `DeactivateAllTools()` on close)
- [ ] Room creation verified interactively in Unity Editor
- [ ] Room generation verified interactively in Unity Editor
- [ ] Opening workflow verified interactively in Unity Editor
- [ ] Furniture workflow verified interactively in Unity Editor
- [ ] Architectural details verified interactively in Unity Editor
- [ ] Surface customization verified interactively in Unity Editor
- [ ] Lighting and decoration verified interactively in Unity Editor
- [ ] Layout planning verified interactively in Unity Editor
- [ ] House workflow verified interactively in Unity Editor
- [ ] Export workflow verified interactively in Unity Editor
- [ ] Undo/Redo verified interactively in Unity Editor
- [x] Data safety verified by code audit (protected `_Manual_*` containers, non-destructive house removal, non-destructive export)
- [x] UI reviewed (14 sidebar sections wired, empty states & active-section refresh verified)
- [x] Performance reviewed (zero `FindObjectsOfType`/`FindObjectsByType` calls; hidden-tab refresh skipped during `hierarchyChanged`)
- [x] Documentation updated
- [x] Known limitations documented
