# Pivot Editor

Pivot Editor is a Unity 6 Editor package for moving the pivot of 3D GameObjects in the Scene view without changing mesh assets.

## Install

1. Open **Window > Package Manager** in Unity.
2. Click **+** and choose **Add package from disk...**.
3. Select this package's `package.json` file.

Unity 6.0 or newer is required.

## Use

1. Select one or more GameObjects in the Hierarchy.
2. Choose **Tools > Pivot Editor > Open Pivot Editor**.
3. Click **Create Pivot Handle(s)**. Unity creates a wrapper and selects it.
4. Drag the position gizmo in the Scene view to reposition the pivot. The original object and its children stay at their existing world positions while you edit.
5. Click **Remove Pivot Handle(s)** to restore the original hierarchy when finished.

You can also choose **Tools > Pivot Editor > Create Handles for Selection**. When multiple objects are selected, the tool moves their pivot handles by the same world-space delta. If both a parent and its child are selected, only the top-level selection is wrapped.

## What the package changes

The package inserts a parent GameObject above the selected object and adds a small `PivotRootMarker` component to that new wrapper. The original object, its components, its mesh references, and its child hierarchy remain intact. Moving the wrapper compensates the original object's local position, so the visible object does not move. Mesh assets are never edited or duplicated.

Create and remove operations use Unity Undo. Pivot drags are grouped as one Undo action. Prefab instance roots in scenes are supported through prefab overrides. For safety, objects nested inside a prefab instance cannot be wrapped directly; select the prefab instance root. Prefab assets and Prefab Mode contents are left untouched.

While a handle exists, the original object sits one level lower in the hierarchy and its local position, rotation, and scale are normalized under the wrapper. Its world transform and its children's world transforms stay fixed when the handle is created or moved. Extra objects parented directly to the wrapper also stay in place; removing the wrapper moves them under the original object. Review scripts that depend on the original object's direct parent or local transform values.

## Notes

- The pivot handle changes position; it does not change the object's orientation.
- Leave the original object as the wrapper's direct child. The editor checks this relationship before moving or removing a handle.
- The runtime marker has no runtime behavior. It only identifies the wrapper in the hierarchy and lets the Editor tool find the original object.
- Moving a parent pivot while preserving the complete child hierarchy keeps child world transforms unchanged at the time of editing. Future parent motion behaves as expected under the new pivot.
