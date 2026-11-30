using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    public enum FurnitureAlignMode
    {
        Left = 0,
        Right = 1,
        Front = 2,
        Back = 3,
        CenterX = 4,
        CenterZ = 5,
        RoomCenter = 6
    }

    /// <summary>
    /// Selection-based multi-object arrangement utilities operating strictly on furniture inside
    /// the active <see cref="RRSRoomRoot"/>'s <c>_RRS_Placed_Furniture</c> container in room-local space.
    /// </summary>
    public static class RRSFurnitureArrangementUtility
    {
        public static List<GameObject> GetSelectedFurnitureInRoom(
            RRSRoomRoot roomRoot,
            out GameObject referenceObject)
        {
            var result = new List<GameObject>();
            referenceObject = null;

            if (roomRoot == null)
            {
                return result;
            }

            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                return result;
            }

            var seen = new HashSet<int>();
            for (int i = 0; i < selected.Length; i++)
            {
                GameObject go = selected[i];
                if (go == null || !seen.Add(go.GetInstanceID()))
                {
                    continue;
                }

                if (RRSFurniturePlacementUtility.IsPlacedFurnitureInRoom(go, roomRoot))
                {
                    result.Add(go);
                }
            }

            if (result.Count > 0)
            {
                GameObject active = Selection.activeGameObject;
                referenceObject = (active != null && result.Contains(active)) ? active : result[0];
            }

            return result;
        }

        public static FurnitureActionResult AlignSelected(RRSRoomRoot roomRoot, FurnitureAlignMode mode)
        {
            List<GameObject> items = GetSelectedFurnitureInRoom(roomRoot, out GameObject reference);
            return AlignItems(roomRoot, items, reference, mode);
        }

        public static FurnitureActionResult AlignItems(
            RRSRoomRoot roomRoot,
            IReadOnlyList<GameObject> items,
            GameObject reference,
            FurnitureAlignMode mode)
        {
            if (roomRoot == null || items == null || items.Count == 0)
            {
                return new FurnitureActionResult(false, null, "Select furniture inside _RRS_Placed_Furniture first.");
            }

            if (mode != FurnitureAlignMode.RoomCenter && items.Count < 2)
            {
                return new FurnitureActionResult(false, null, "Select at least 2 furniture objects to align.");
            }

            GameObject refObj = (reference != null) ? reference : items[0];
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Align Furniture ({mode})");

            if (mode == FurnitureAlignMode.RoomCenter)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    Transform t = items[i].transform;
                    Undo.RecordObject(t, $"Align Furniture ({mode})");
                    Vector3 pos = t.localPosition;
                    t.localPosition = new Vector3(0f, pos.y, 0f);
                }
            }
            else if (mode == FurnitureAlignMode.CenterX || mode == FurnitureAlignMode.CenterZ)
            {
                Vector3 refPos = refObj.transform.localPosition;
                for (int i = 0; i < items.Count; i++)
                {
                    Transform t = items[i].transform;
                    Undo.RecordObject(t, $"Align Furniture ({mode})");
                    Vector3 pos = t.localPosition;
                    t.localPosition = mode == FurnitureAlignMode.CenterX
                        ? new Vector3(refPos.x, pos.y, pos.z)
                        : new Vector3(pos.x, pos.y, refPos.z);
                }
            }
            else
            {
                float targetEdge = GetWorldEdgeInRoomLocal(refObj, mode);
                for (int i = 0; i < items.Count; i++)
                {
                    GameObject item = items[i];
                    if (item == refObj) continue;

                    Transform t = item.transform;
                    Undo.RecordObject(t, $"Align Furniture ({mode})");
                    float currentEdge = GetWorldEdgeInRoomLocal(item, mode);
                    float delta = targetEdge - currentEdge;
                    Vector3 pos = t.localPosition;
                    t.localPosition = (mode == FurnitureAlignMode.Left || mode == FurnitureAlignMode.Right)
                        ? new Vector3(pos.x + delta, pos.y, pos.z)
                        : new Vector3(pos.x, pos.y, pos.z + delta);
                }
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            return new FurnitureActionResult(true, refObj, $"Aligned {items.Count} object(s) ({mode}).");
        }

        public static FurnitureActionResult DistributeSelected(RRSRoomRoot roomRoot, bool alongX)
        {
            List<GameObject> items = GetSelectedFurnitureInRoom(roomRoot, out _);
            return DistributeItems(roomRoot, items, alongX);
        }

        public static FurnitureActionResult DistributeItems(
            RRSRoomRoot roomRoot,
            IReadOnlyList<GameObject> items,
            bool alongX)
        {
            if (roomRoot == null || items == null || items.Count < 3)
            {
                return new FurnitureActionResult(false, null, "Select at least 3 furniture objects to distribute.");
            }

            var sorted = SortByRoomAxis(items, alongX);
            float startVal = GetAxisValue(sorted[0].transform.localPosition, alongX);
            float endVal = GetAxisValue(sorted[sorted.Count - 1].transform.localPosition, alongX);
            float step = (endVal - startVal) / (sorted.Count - 1);

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            string axisLabel = alongX ? "X" : "Z";
            Undo.SetCurrentGroupName($"Distribute Furniture ({axisLabel})");

            for (int i = 1; i < sorted.Count - 1; i++)
            {
                Transform t = sorted[i].transform;
                Undo.RecordObject(t, $"Distribute Furniture ({axisLabel})");
                t.localPosition = SetAxisValue(t.localPosition, alongX, startVal + step * i);
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            return new FurnitureActionResult(true, sorted[0], $"Distributed {sorted.Count} object(s) along {axisLabel}.");
        }

        public static FurnitureActionResult SpaceSelected(RRSRoomRoot roomRoot, bool alongX, float spacingMeters)
        {
            List<GameObject> items = GetSelectedFurnitureInRoom(roomRoot, out _);
            return SpaceItems(roomRoot, items, alongX, spacingMeters);
        }

        public static FurnitureActionResult SpaceItems(
            RRSRoomRoot roomRoot,
            IReadOnlyList<GameObject> items,
            bool alongX,
            float spacingMeters)
        {
            if (roomRoot == null || items == null || items.Count < 2)
            {
                return new FurnitureActionResult(false, null, "Select at least 2 furniture objects to apply spacing.");
            }

            if (spacingMeters < 0f || float.IsNaN(spacingMeters) || float.IsInfinity(spacingMeters))
            {
                return new FurnitureActionResult(false, null, "Spacing must be a finite number >= 0.");
            }

            var sorted = SortByRoomAxis(items, alongX);
            float anchorVal = GetAxisValue(sorted[0].transform.localPosition, alongX);

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            string axisLabel = alongX ? "X" : "Z";
            Undo.SetCurrentGroupName($"Space Furniture ({axisLabel})");

            for (int i = 1; i < sorted.Count; i++)
            {
                Transform t = sorted[i].transform;
                Undo.RecordObject(t, $"Space Furniture ({axisLabel})");
                t.localPosition = SetAxisValue(t.localPosition, alongX, anchorVal + spacingMeters * i);
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            return new FurnitureActionResult(true, sorted[0], $"Spaced {sorted.Count} object(s) by {spacingMeters:0.##}m along {axisLabel}.");
        }

        public static FurnitureActionResult RotateSelectedRelative(RRSRoomRoot roomRoot, float deltaYawDegrees)
        {
            List<GameObject> items = GetSelectedFurnitureInRoom(roomRoot, out GameObject reference);
            return RotateItemsRelative(roomRoot, items, reference, deltaYawDegrees);
        }

        public static FurnitureActionResult RotateItemsRelative(
            RRSRoomRoot roomRoot,
            IReadOnlyList<GameObject> items,
            GameObject reference,
            float deltaYawDegrees)
        {
            if (roomRoot == null || items == null || items.Count == 0)
            {
                return new FurnitureActionResult(false, null, "Select furniture inside _RRS_Placed_Furniture first.");
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Rotate Furniture ({deltaYawDegrees:+0;-0;0}°)");

            for (int i = 0; i < items.Count; i++)
            {
                Transform t = items[i].transform;
                Undo.RecordObject(t, "Rotate Furniture");
                Vector3 euler = t.localEulerAngles;
                t.localRotation = Quaternion.Euler(euler.x, euler.y + deltaYawDegrees, euler.z);
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            return new FurnitureActionResult(true, reference ?? items[0], $"Rotated {items.Count} object(s) by {deltaYawDegrees:+0;-0;0}°.");
        }

        public static FurnitureActionResult SetSelectedRoomYaw(RRSRoomRoot roomRoot, float targetYawDegrees)
        {
            List<GameObject> items = GetSelectedFurnitureInRoom(roomRoot, out GameObject reference);
            return SetItemsRoomYaw(roomRoot, items, reference, targetYawDegrees);
        }

        public static FurnitureActionResult SetItemsRoomYaw(
            RRSRoomRoot roomRoot,
            IReadOnlyList<GameObject> items,
            GameObject reference,
            float targetYawDegrees)
        {
            if (roomRoot == null || items == null || items.Count == 0)
            {
                return new FurnitureActionResult(false, null, "Select furniture inside _RRS_Placed_Furniture first.");
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Set Furniture Rotation ({targetYawDegrees:0}°)");

            for (int i = 0; i < items.Count; i++)
            {
                Transform t = items[i].transform;
                Undo.RecordObject(t, "Set Furniture Rotation");
                Vector3 euler = t.localEulerAngles;
                t.localRotation = Quaternion.Euler(euler.x, targetYawDegrees, euler.z);
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            return new FurnitureActionResult(true, reference ?? items[0], $"Set {items.Count} object(s) to {targetYawDegrees:0}°.");
        }

        public static FurnitureActionResult ArrangeSelectedAgainstWall(
            RRSRoomRoot roomRoot,
            RoomWallSide wall,
            float wallOffsetMeters,
            bool orientTowardRoom)
        {
            List<GameObject> items = GetSelectedFurnitureInRoom(roomRoot, out GameObject reference);
            return ArrangeItemsAgainstWall(roomRoot, items, reference, wall, wallOffsetMeters, orientTowardRoom);
        }

        public static FurnitureActionResult ArrangeItemsAgainstWall(
            RRSRoomRoot roomRoot,
            IReadOnlyList<GameObject> items,
            GameObject reference,
            RoomWallSide wall,
            float wallOffsetMeters,
            bool orientTowardRoom)
        {
            if (roomRoot == null || roomRoot.RoomDefinition == null || items == null || items.Count == 0)
            {
                return new FurnitureActionResult(false, null, "Select furniture inside _RRS_Placed_Furniture first.");
            }

            float offset = Mathf.Max(0f, wallOffsetMeters);
            RoomDefinition def = roomRoot.RoomDefinition;
            float halfW = def.Width * 0.5f;
            float halfL = def.Length * 0.5f;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Arrange Furniture Against {wall} Wall");

            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                Transform t = item.transform;
                Undo.RecordObject(t, $"Arrange Furniture Against {wall} Wall");

                Quaternion targetRot = orientTowardRoom
                    ? RRSOpeningPlacementUtility.ComputeOpeningLocalRotation(wall, flipFacing: false)
                    : t.localRotation;

                FurnitureFootprint footprint = RRSFurniturePlacementUtility.ComputePrefabLocalFootprint(item);
                ComputeRotatedXZBounds(footprint, targetRot, out float halfX, out float halfZ, out Vector3 centerOffset);

                Vector3 pos = t.localPosition;
                switch (wall)
                {
                    case RoomWallSide.North:
                        pos.z = halfL - offset - halfZ - centerOffset.z;
                        break;
                    case RoomWallSide.South:
                        pos.z = -halfL + offset + halfZ - centerOffset.z;
                        break;
                    case RoomWallSide.East:
                        pos.x = halfW - offset - halfX - centerOffset.x;
                        break;
                    case RoomWallSide.West:
                        pos.x = -halfW + offset + halfX - centerOffset.x;
                        break;
                }

                t.localRotation = targetRot;
                t.localPosition = pos;
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            return new FurnitureActionResult(true, reference ?? items[0], $"Placed {items.Count} object(s) near {wall} wall (offset {offset:0.##}m).");
        }

        public static FurnitureActionResult ArrangeSelectedToNearestWall(
            RRSRoomRoot roomRoot,
            float wallOffsetMeters,
            bool orientTowardRoom)
        {
            List<GameObject> items = GetSelectedFurnitureInRoom(roomRoot, out GameObject reference);
            if (roomRoot == null || roomRoot.RoomDefinition == null || items.Count == 0)
            {
                return new FurnitureActionResult(false, null, "Select furniture inside _RRS_Placed_Furniture first.");
            }

            RoomWallSide nearest = FindNearestWall(roomRoot.RoomDefinition, reference.transform.localPosition);
            return ArrangeItemsAgainstWall(roomRoot, items, reference, nearest, wallOffsetMeters, orientTowardRoom);
        }

        public static RoomWallSide FindNearestWall(RoomDefinition def, Vector3 localPos)
        {
            float halfW = def.Width * 0.5f;
            float halfL = def.Length * 0.5f;

            float dNorth = Mathf.Abs(halfL - localPos.z);
            float dSouth = Mathf.Abs(localPos.z + halfL);
            float dEast = Mathf.Abs(halfW - localPos.x);
            float dWest = Mathf.Abs(localPos.x + halfW);

            float min = Mathf.Min(Mathf.Min(dNorth, dSouth), Mathf.Min(dEast, dWest));
            if (Mathf.Approximately(min, dNorth)) return RoomWallSide.North;
            if (Mathf.Approximately(min, dSouth)) return RoomWallSide.South;
            if (Mathf.Approximately(min, dEast)) return RoomWallSide.East;
            return RoomWallSide.West;
        }

        private static float GetWorldEdgeInRoomLocal(GameObject item, FurnitureAlignMode mode)
        {
            FurnitureFootprint fp = RRSFurniturePlacementUtility.ComputePrefabLocalFootprint(item);
            ComputeRotatedXZBounds(fp, item.transform.localRotation, out float halfX, out float halfZ, out Vector3 centerOffset);
            Vector3 p = item.transform.localPosition + centerOffset;

            switch (mode)
            {
                case FurnitureAlignMode.Left:
                    return p.x - halfX;
                case FurnitureAlignMode.Right:
                    return p.x + halfX;
                case FurnitureAlignMode.Back:
                    return p.z - halfZ;
                case FurnitureAlignMode.Front:
                    return p.z + halfZ;
                default:
                    return p.x;
            }
        }

        private static void ComputeRotatedXZBounds(
            FurnitureFootprint footprint,
            Quaternion rotation,
            out float halfX,
            out float halfZ,
            out Vector3 rotatedCenter)
        {
            if (!footprint.HasBounds)
            {
                halfX = 0f;
                halfZ = 0f;
                rotatedCenter = Vector3.zero;
                return;
            }

            rotatedCenter = rotation * new Vector3(footprint.LocalCenter.x, 0f, footprint.LocalCenter.z);
            Vector3 e = footprint.LocalSize * 0.5f;
            float maxX = 0f;
            float maxZ = 0f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 r = rotation * new Vector3(e.x * sx, 0f, e.z * sz);
                    maxX = Mathf.Max(maxX, Mathf.Abs(r.x));
                    maxZ = Mathf.Max(maxZ, Mathf.Abs(r.z));
                }
            }

            halfX = maxX;
            halfZ = maxZ;
        }

        private static List<GameObject> SortByRoomAxis(IReadOnlyList<GameObject> items, bool alongX)
        {
            var sorted = new List<GameObject>(items);
            sorted.Sort((a, b) =>
            {
                float va = GetAxisValue(a.transform.localPosition, alongX);
                float vb = GetAxisValue(b.transform.localPosition, alongX);
                int cmp = va.CompareTo(vb);
                return cmp != 0 ? cmp : a.GetInstanceID().CompareTo(b.GetInstanceID());
            });
            return sorted;
        }

        private static float GetAxisValue(Vector3 pos, bool alongX) => alongX ? pos.x : pos.z;

        private static Vector3 SetAxisValue(Vector3 pos, bool alongX, float value)
        {
            return alongX ? new Vector3(value, pos.y, pos.z) : new Vector3(pos.x, pos.y, value);
        }
    }
}
