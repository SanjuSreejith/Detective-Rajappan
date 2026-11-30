# Rajappan Room Studio — Architectural Mesh Tools (Phase 10)

**Version:** `0.1.0-phase10`  
**Panel:** `Tools > Rajappan Room Studio > Open Studio` → **Arch Tools** (`RRSStudioSection.ArchTools`)

---

## 1. Overview
The **Architectural Mesh Tools** suite extends Rajappan Room Studio with optional, non-destructive mesh cutting, mesh merging, UV editing/diagnostics, selective construction optimization, and room-level performance analysis. Existing room generation, segmented walls, openings, furniture, house workflows, and exports remain untouched.

---

## 2. Architectural Mesh Cutting (Phase 10A)
- **Utility:** `RRSMeshCuttingUtility` (`Assets/RajappanRoomStudio/Editor/RRSMeshCuttingUtility.cs`)
- **Overlay:** `RRSSceneViewMeshCutOverlay` (`Assets/RajappanRoomStudio/Editor/RRSSceneViewMeshCutOverlay.cs`)
- **How it works:**
  1. Select a readable wall `MeshFilter` (objects inside `_Manual_*` or `_RRS_Placed_Furniture` are protected).
  2. Choose opening type (`Window`, `Door`, `Custom`), `Width`, `Height`, `Horizontal Offset`, `Y / Sill Height`, `Cut Depth` (`0` = full through-wall cut), and `Cut Axis` (`Auto`, `WallAlongX_CutThroughZ`, `WallAlongZ_CutThroughX`).
  3. Preview the cut rectangle and drag horizontal/vertical handles in `SceneView`.
  4. Click **Cut Opening** to run exact 4-strip Sutherland-Hodgman triangle clipping around the rectangle and generate interior reveal faces (left/right jambs, sill, header), preserving normals, UVs, submeshes, and syncing `MeshCollider` if present.
  5. Repeated cuts on the same wall preserve previous openings.
  6. Click **Restore Original** (or use `Undo`) to revert to the cached original `Mesh`.
- **Supported Mesh Types & Limitations:**
  - Requires CPU-readable meshes (`mesh.isReadable == true`) with at least 4 vertices and 2 triangles.
  - Optimized for planar/axis-aligned architectural slabs and walls; curved or highly organic non-planar meshes are not recommended.
  - Cut meshes are created as scene-owned `Mesh` instances with `Undo` support rather than overwriting source `.asset`/`.fbx` meshes.

---

## 3. Opening Placement
- After cutting an opening, **Opening Prefab Placement** can instantiate a Door or Window prefab centered at the cut opening's world position and orientation with `Undo` support.

---

## 4. Optional Mesh Merge (Phase 10B)
- **Utility:** `RRSMeshMergeUtility`
- Combines 2+ selected readable architectural meshes into `<OutputName>` while preserving material separation (submeshes per unique `Material`), UVs, normals, and tangents.
- Automatically excludes `_Manual_*`, `_RRS_Placed_Furniture`, `_RRS_Lighting`, and `Light` objects.
- Splits output into multiple chunks if vertex count exceeds `65,000` vertices.
- Non-destructive: source objects remain intact (optionally deactivated) and can be restored via `RestoreSourceObjects` / `Undo`.

---

## 5. UV Toolkit & Diagnostics (Phase 10C)
- **Utility:** `RRSUVToolkitUtility`
- **UV Transform:** Non-destructive `Scale`, `Offset`, `RotationDegrees`, and `TextureDensity` with `Undo` and `RestoreOriginalUVs`.
- **Continuous Wall UVs:** Projects world-meter planar UVs relative to `RRSRoomRoot.transform` across segmented walls so textures align seamlessly horizontally and vertically across openings.
- **UV Diagnostics:** Checks for non-readable meshes, missing/mismatched UV0 channels, `NaN`/`Infinity` coordinates, and degenerate/zero-area UV triangles.

---

## 6. Selective Construction Optimization & Performance Analysis (Phase 10D–10E)
- **Utility:** `RRSMeshOptimizationUtility`
- **Selective Combining:** Combines generated `Walls`, `Floors`, `Ceilings`, `ArchitecturalDetails`, or `AllGenerated` into `_RRS_Optimized_Copy_<Category>` with `Undo` and `RestoreOriginalStructure`.
- **Performance Analysis:** Reports **Measured** counts (GameObjects, generated architectural objects, Meshes, Renderers, Material slots, Unique materials, Colliders, Vertices, Triangles) separately from **Estimated** opportunities (combinable draw calls, shareable material pairs, collider simplification candidates), with baseline capture and before/after delta comparison.
- **Material & Collider Audits:** Read-only diagnostic findings; never auto-deletes or auto-replaces user materials or colliders.

---

## 7. Testing Results & Known Limitations
- **EditMode Tests:** `RRSPhase10ArchMeshToolsTests.cs` adds 5 tests (199 total RRS EditMode tests).
- **Compilation:** Verified `0 Warning(s), 0 Error(s)` via `dotnet build`.
- **Pending In-Editor Verification:** Because the Unity Editor instance holds the project lock in this environment, the 199 EditMode tests must be executed inside Unity's **Test Runner (EditMode)**.
