# Pivot Editor

Pivot Editor is a Unity 6 Editor tool for repositioning and rotating the pivot of 3D GameObjects in the Scene view without modifying source mesh assets.

## How It Works

Pivot Editor inserts a parent wrapper GameObject (`[Pivot] <Name>`) above the selected object and attaches a `PivotRootMarker` component to identify it.

- **Unit-Scale Wrapper**: The wrapper always keeps `localScale = (1, 1, 1)` while the original object retains its own `localScale`. This prevents shear/skew and scale distortion when rotating around an offset pivot on non-uniformly scaled meshes (such as thin door or window panels).
- **Move Pivot**: Moving the wrapper compensates all direct children's `localPosition`, so the visible object stays fixed in world space while the pivot moves.
- **Rotate Around Pivot**: Rotating the wrapper in **Rotate Pivot** mode rotates the object around the edited pivot (e.g., swinging a door or window around its hinge).
- **Reorient Pivot Axes Only**: When enabled in **Rotate Pivot** mode, rotating adjusts the wrapper's local axes while compensating child world transforms so the mesh stays fixed.

## Quick Start

1. Select one or more GameObjects in the Hierarchy or Scene view.
2. Open **Tools > Pivot Editor > Open Pivot Editor** (or **Tools > Pivot Editor > Create Handles for Selection**).
3. Click **Create Pivot Handle** (or **Create & Center** / **Create at Bottom**).
4. Use the Scene view gizmos, clickable **Bounds Snap Dots**, **Bounds Snap** buttons, or **Precision Transform** fields.
5. Choose how to finish:
   - **Keep Pivot (Finalize & Remove Marker)**: Keeps the wrapper as a clean parent pivot GameObject and removes `PivotRootMarker`.
   - **Bake Pivot into New Mesh Asset...**: Creates a new `.asset` mesh with the pivot baked into its vertices, assigns it to `MeshFilter` (and matching `MeshCollider`), and restores the original hierarchy. Source mesh assets are never overwritten.
   - **Revert & Remove Handle(s)**: Restores the original hierarchy and removes the wrapper.

## Fixing a Window or Door Hinge Pivot

1. Select the window or door panel GameObject.
2. Click **Create Pivot Handle**.
3. Ensure **Local Space** is active so bounds and axes align with the rotated panel.
4. Click **Left** (or **Right**, **Front**, **Back**, or the corresponding **Bounds Snap Dot** in the Scene view) to place the pivot on the hinge-side edge.
5. Switch to **Rotate Pivot** mode and drag the vertical hinge axis (or use the `+45°` / `+90°` step buttons) to test the swing.
6. Click **Keep Pivot** to keep the hinge parent for runtime/animation, or **Bake Pivot into New Mesh Asset...** to bake it into a new mesh.

## Local vs. World Mode

- **Local Space**: Gizmo axes, numeric offset/rotation fields, wireframe bounds, and snap points align to the object's oriented local frame. Recommended for rotated objects like angled doors or windows.
- **World Space**: Gizmo axes, numeric offset/rotation fields, wireframe bounds, and snap points align to world axes.

## Bounds Sources

Bounds are resolved in priority order and displayed in the window header:
1. `MeshFilter` (`sharedMesh.bounds`)
2. `SkinnedMeshRenderer` (`localBounds`)
3. Generic `Renderer` (`localBounds`)
4. `Collider` (`BoxCollider`, `SphereCollider`, `CapsuleCollider`, `MeshCollider`, or world bounds fallback)

## Supported Objects & Prefab Limitations

- **Supported**: Single meshes, multi-mesh hierarchies, furniture, doors, windows, props, vehicles, imported FBX instances in scenes, prefab instance roots in scenes, and objects with rotated or scaled parents.
- **Prefab Restrictions**: Prefab assets on disk, Prefab Mode stages, and objects nested inside a prefab instance cannot be wrapped directly. Select the outermost prefab instance root instead.

## Undo, Redo & Safety

- All create, move, rotate, snap, finalize, bake, and revert operations support full Unity `Undo` / `Redo`.
- Scene view drags are collapsed into a single Undo step.
- Zero-scale axes are guarded against `NaN`/`Infinity` during move compensation.
- Selecting a wrapped child object detects its parent `PivotRootMarker` and offers **Select Parent Pivot Handle** instead of creating nested wrappers.

## Known Limitations

- If an **ancestor** above the pivot wrapper has non-uniform scale, rotating the wrapper relative to that ancestor can introduce shear due to Unity's `Transform` hierarchy math. A warning is shown in the UI when a non-uniformly scaled parent is detected.
- **Bake Pivot into New Mesh Asset** requires the source mesh to have **Read/Write** enabled in its import settings.

## Changelog

### v2.0.0
- **Core Rotation Fix**: Wrappers now maintain unit `localScale` while preserving `ContentRoot.localScale`, eliminating shear and drift when rotating non-uniformly scaled objects around offset pivots.
- **Rotate Around Pivot vs. Reorient Axes**: Rotate mode now rotates objects around the edited pivot by default, with an optional **Reorient Pivot Axes Only** toggle.
- **Oriented Local Bounds**: Added `MeshFilter` / `SkinnedMeshRenderer` / `Collider` oriented bounds calculation and `Bounds` source indicator.
- **UI Toolkit Overhaul**: Rebuilt `PivotEditorWindow` with UI Toolkit (`CreateGUI`), adding Local/World space switching, incremental rotation step buttons, precision fields, contextual warnings, confirmation dialogs, and an improved Active Handles list.
- **SceneView Improvements**: Added `CompareFunction.Always` pivot crosshair/triad visibility inside meshes, distinct `Origin` vs `Pivot` labels, oriented wireframe bounds, and `Local`/`World` HUD toggle.
- **Tests**: Expanded EditMode test suite to 10 tests covering window hinge regression, rotated parents, repeated rotation, Undo/Redo, bounds calculation, and mesh baking.
