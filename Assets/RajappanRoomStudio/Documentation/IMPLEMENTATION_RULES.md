# Rajappan Room Studio (RRS) — Implementation Rules

These rules govern all future human and AI-assisted development of **Rajappan Room Studio** inside `Detective-Rajappan`.

---

## 1. Strict Scope & Incremental Development

1. **One Phase at a Time:** Implement only the active phase (starting with **RRS v0.1 = Phase 1 + Phase 2**). Do not build Phase 3–8 features prematurely.
2. **No Speculative Infrastructure:** Do not create empty placeholder `.cs` files, unused interfaces, or stub classes for future phases.
3. **RRS v0.1 Explicit Non-Goals (DO NOT IMPLEMENT in v0.1):**
   - No doors, windows, or wall opening booleans/segmentation (Phase 3).
   - No Asset Browser or furniture/prop placement tools (Phase 4).
   - No clue placement, investigation overlays, or `ClueManager` integration (Phase 5).
   - No Validation Panel UI (Phase 6 — v0.1 only logs basic Console warnings).
   - No L-shaped/custom-polygon rooms (Phase 7).
   - No multi-room House Builder or scene exporter (Phase 8).
   - No ProBuilder live conversion during regeneration.

---

## 2. Project Safety & File Boundaries

1. **Isolation Directory:** All new RRS code, assets, and tests must live inside `Assets/RajappanRoomStudio/`.
2. **Do Not Touch Existing Game Systems:** Never modify existing gameplay scripts (`Assets/Scripts/`), scenes (`Assets/Scenes/`), prefabs (`Assets/Prefabs/`, `Assets/Clues/`), `Assets/Editor/` scripts, or `ProjectSettings/` unless a future integration task explicitly requires it and is approved.
3. **No Hard Coupling to `Assembly-CSharp`:** `RajappanRoomStudio.Editor.asmdef` must not reference `Assembly-CSharp`. Any future bridge to `ClueData` or `HouseholdRoomZone` must use loose string IDs (`clueId`, `clueTag`) or a separate optional adapter.

---

## 3. Unity Compatibility & Technical Standards

1. **Target Engine:** Unity `6000.3.5f2` with URP `17.3.0`.
   - Default fallback materials must resolve URP's `"Universal Render Pipeline/Lit"` shader (never legacy `"Standard"` shader).
2. **Editor-Only Isolation:** All Editor windows, generators, `AssetPreview` calls, and `UnityEditor` APIs must live inside `Assets/RajappanRoomStudio/Editor/` (governed by `RajappanRoomStudio.Editor.asmdef` with `"includePlatforms": ["Editor"]`).
3. **Data Independence:** `RoomDefinition` (`ScriptableObject`) must never hold scene `GameObject` references.
4. **Non-Destructive Regeneration:** `RegenerateStructure()` may only destroy/rebuild children of `_Generated_Structure`. Objects under `_Manual_*` or outside the room root must never be modified or deleted.
5. **Undo Support:** Every `RoomDefinition` modification and scene `GameObject` creation/destruction must use `Undo.RecordObject`, `Undo.RegisterCreatedObjectUndo`, or `Undo.DestroyObjectImmediate`.
6. **Null Safety:** Missing `Material`s, `Prefab`s, or `RoomDefinition` references must degrade gracefully with clear `Debug.LogWarning` messages—never throw unhandled `NullReferenceException`s.
7. **No Preview Instantiation:** Asset Browser thumbnails (Phase 4+) must use `AssetPreview.GetAssetPreview()` / `GetMiniThumbnail()`, never `Instantiate()`.

---

## 4. Verification & Logging Discipline

1. Every completed phase or feature must be verified with:
   - Zero Unity compilation errors/warnings.
   - Passing EditMode tests in `RajappanRoomStudio.Tests.Editor`.
   - Manual checklist verification from [TESTING.md](TESTING.md).
2. Update [DEVELOPMENT_LOG.md](DEVELOPMENT_LOG.md) and [CHANGELOG.md](CHANGELOG.md) at the end of each implementation session.
3. **SceneView Tool Coordination (Phase 7C):** Interactive SceneView overlays must route activation through `RRSSceneViewToolCoordinator`, unregister in `OnDisable()`, and restore any isolated rooms before window close.
4. **House-Room Decoupling (Phase 8A):** `RoomDefinition` must never reference `HouseDefinition`. Removing a room from a `HouseDefinition` must only remove the association reference and never delete `RoomDefinition` assets or scene `RRSRoomRoot` objects.
5. **Non-Destructive Export (Phase 8B):** Export workflows (`RRSExportUtility`) must never delete or mutate source `RRSRoomRoot` hierarchies, modify Build Settings, or export temporary `_RRS_Preview` / `HideFlags.DontSave` objects.
