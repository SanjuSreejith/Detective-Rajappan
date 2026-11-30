using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Phase 7B placement modes and room-dressing helpers (Wall, Ceiling, Surface, Floor, Free, Grouping).
    /// Extends Phase 4A–4D without replacing existing furniture placement.
    /// </summary>
    public static class RRSDecorationPlacementUtility
    {
        public static FurnitureActionResult PlaceDecoration(
            RRSRoomRoot roomRoot,
            GameObject prefab,
            RRSDecorationPlacementMode mode,
            RoomWallSide wallSide,
            float horizontalOffset,
            float verticalOffset,
            Vector3 localPosition,
            float yawDegrees,
            Vector3 localScale,
            GameObject surfaceParent = null,
            bool selectInEditor = true)
        {
            if (roomRoot == null || roomRoot.RoomDefinition == null)
            {
                return new FurnitureActionResult(false, null, "No active RRSRoomRoot or RoomDefinition found.");
            }

            if (prefab == null)
            {
                return new FurnitureActionResult(false, null, "No decoration prefab selected.");
            }

            RoomDefinition def = roomRoot.RoomDefinition;
            Transform container = RRSFurniturePlacementUtility.EnsurePlacedFurnitureContainer(roomRoot);
            Transform targetParent = container;
            Vector3 finalLocalPos;
            Quaternion finalLocalRot;

            switch (mode)
            {
                case RRSDecorationPlacementMode.Wall:
                    finalLocalPos = ComputeWallDecorationLocalPosition(def, wallSide, horizontalOffset, verticalOffset);
                    finalLocalRot = RRSOpeningPlacementUtility.ComputeOpeningLocalRotation(wallSide, flipFacing: false);
                    break;

                case RRSDecorationPlacementMode.Ceiling:
                    float ceilY = def.CeilingDesign.ResolveCeilingHeight(def);
                    finalLocalPos = new Vector3(localPosition.x, ceilY, localPosition.z);
                    finalLocalRot = Quaternion.Euler(0f, yawDegrees, 0f);
                    break;

                case RRSDecorationPlacementMode.Surface:
                    if (surfaceParent != null && surfaceParent.transform.IsChildOf(container))
                    {
                        targetParent = surfaceParent.transform;
                        float topY = ComputeSurfaceTopLocalY(surfaceParent);
                        finalLocalPos = new Vector3(localPosition.x, topY + localPosition.y, localPosition.z);
                        finalLocalRot = Quaternion.Euler(0f, yawDegrees, 0f);
                    }
                    else
                    {
                        finalLocalPos = new Vector3(localPosition.x, 0f, localPosition.z);
                        finalLocalRot = Quaternion.Euler(0f, yawDegrees, 0f);
                    }
                    break;

                case RRSDecorationPlacementMode.Free:
                    finalLocalPos = localPosition;
                    finalLocalRot = Quaternion.Euler(0f, yawDegrees, 0f);
                    break;

                case RRSDecorationPlacementMode.Floor:
                default:
                    finalLocalPos = new Vector3(localPosition.x, 0f, localPosition.z);
                    finalLocalRot = Quaternion.Euler(0f, yawDegrees, 0f);
                    break;
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (instance == null)
            {
                instance = Object.Instantiate(prefab);
            }

            if (instance == null)
            {
                return new FurnitureActionResult(false, null, $"Failed to instantiate prefab '{prefab.name}'.");
            }

            instance.transform.SetParent(targetParent, false);
            instance.transform.localPosition = finalLocalPos;
            instance.transform.localRotation = finalLocalRot;
            instance.transform.localScale = localScale;

            Undo.IncrementCurrentGroup();
            Undo.RegisterCreatedObjectUndo(instance, $"Place Decoration ({instance.name})");
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            if (selectInEditor)
            {
                Selection.activeGameObject = instance;
                EditorGUIUtility.PingObject(instance);
            }

            return new FurnitureActionResult(true, instance, $"Placed '{instance.name}' ({mode} mode).");
        }

        public static Vector3 ComputeWallDecorationLocalPosition(
            RoomDefinition def,
            RoomWallSide side,
            float horizontalOffset,
            float verticalOffset)
        {
            float hx = def.Width * 0.5f;
            float hz = def.Length * 0.5f;
            const float inset = 0.01f;

            switch (side)
            {
                case RoomWallSide.North:
                    return new Vector3(horizontalOffset, verticalOffset, hz - inset);
                case RoomWallSide.South:
                    return new Vector3(horizontalOffset, verticalOffset, -(hz - inset));
                case RoomWallSide.East:
                    return new Vector3(hx - inset, verticalOffset, horizontalOffset);
                case RoomWallSide.West:
                default:
                    return new Vector3(-(hx - inset), verticalOffset, horizontalOffset);
            }
        }

        public static float ComputeSurfaceTopLocalY(GameObject surfaceObject)
        {
            if (surfaceObject == null) return 0f;

            Collider col = surfaceObject.GetComponentInChildren<Collider>(false);
            if (col != null)
            {
                float worldTop = col.bounds.max.y;
                return surfaceObject.transform.InverseTransformPoint(new Vector3(0f, worldTop, 0f)).y;
            }

            MeshFilter mf = surfaceObject.GetComponentInChildren<MeshFilter>(false);
            if (mf != null && mf.sharedMesh != null)
            {
                return mf.sharedMesh.bounds.max.y;
            }

            return 0.75f;
        }

        public static FurnitureActionResult GroupSelectedDecorations(RRSRoomRoot roomRoot, string groupName)
        {
            if (roomRoot == null)
            {
                return new FurnitureActionResult(false, null, "No active RRSRoomRoot.");
            }

            Transform container = roomRoot.transform.Find(RRSRoomRoot.PlacedFurnitureName);
            if (container == null)
            {
                return new FurnitureActionResult(false, null, "No placed furniture/decoration container found.");
            }

            List<GameObject> selected = CollectSelectedDirectChildren(container);
            if (selected.Count < 1)
            {
                return new FurnitureActionResult(false, null, "Select one or more placed objects inside the active room to group.");
            }

            Vector3 avgLocal = Vector3.zero;
            for (int i = 0; i < selected.Count; i++)
            {
                avgLocal += selected[i].transform.localPosition;
            }

            avgLocal /= selected.Count;
            avgLocal.y = 0f;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            string cleanName = string.IsNullOrWhiteSpace(groupName) ? "Decoration Group" : groupName.Trim();

            var groupGo = new GameObject(cleanName);
            groupGo.transform.SetParent(container, false);
            groupGo.transform.localPosition = avgLocal;
            Undo.RegisterCreatedObjectUndo(groupGo, $"Group Decorations ({cleanName})");

            for (int i = 0; i < selected.Count; i++)
            {
                Undo.SetTransformParent(selected[i].transform, groupGo.transform, $"Group Decorations ({cleanName})");
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            Selection.activeGameObject = groupGo;
            return new FurnitureActionResult(true, groupGo, $"Grouped {selected.Count} item(s) into '{cleanName}'.");
        }

        public static FurnitureActionResult UngroupSelectedDecorationGroup(RRSRoomRoot roomRoot)
        {
            if (roomRoot == null || Selection.activeGameObject == null)
            {
                return new FurnitureActionResult(false, null, "Select a decoration group to ungroup.");
            }

            Transform container = roomRoot.transform.Find(RRSRoomRoot.PlacedFurnitureName);
            Transform groupTf = Selection.activeGameObject.transform;
            if (container == null || groupTf.parent != container || groupTf.childCount == 0)
            {
                return new FurnitureActionResult(false, null, "Selected object is not a non-empty decoration group inside the active room.");
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();

            int childCount = groupTf.childCount;
            var children = new List<Transform>(childCount);
            for (int i = 0; i < childCount; i++)
            {
                children.Add(groupTf.GetChild(i));
            }

            for (int i = 0; i < children.Count; i++)
            {
                Undo.SetTransformParent(children[i], container, "Ungroup Decorations");
            }

            Undo.DestroyObjectImmediate(groupTf.gameObject);
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            return new FurnitureActionResult(true, null, $"Ungrouped {children.Count} item(s).");
        }

        private static List<GameObject> CollectSelectedDirectChildren(Transform container)
        {
            var result = new List<GameObject>();
            GameObject[] selection = Selection.gameObjects;
            for (int i = 0; i < selection.Length; i++)
            {
                GameObject go = selection[i];
                if (go != null && go.transform.parent == container)
                {
                    result.Add(go);
                }
            }

            return result;
        }
    }
}
