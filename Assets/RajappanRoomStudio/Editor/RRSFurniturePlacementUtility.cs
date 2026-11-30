using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Configurable snapping and preview settings for furniture placement.
    /// Single source of truth shared between the UI panel and SceneView overlay.
    /// </summary>
    [Serializable]
    public sealed class RRSFurniturePlacementSettings
    {
        public bool EnableGridSnap = true;
        public float GridSize = 0.25f;
        public bool ShowGrid = true;
        public bool EnableRotationSnap = true;
        public float RotationIncrement = 15f;
    }

    /// <summary>
    /// Approximate local-space bounding box of a furniture prefab for boundary checks.
    /// </summary>
    public readonly struct FurnitureFootprint
    {
        public bool HasBounds { get; }
        public Vector3 LocalCenter { get; }
        public Vector3 LocalSize { get; }

        public FurnitureFootprint(bool hasBounds, Vector3 localCenter, Vector3 localSize)
        {
            HasBounds = hasBounds;
            LocalCenter = localCenter;
            LocalSize = localSize;
        }
    }

    /// <summary>
    /// Outcome returned by <see cref="RRSFurniturePlacementUtility"/>.
    /// </summary>
    public readonly struct FurnitureActionResult
    {
        public bool Success { get; }
        public GameObject TargetObject { get; }
        public string Message { get; }

        public FurnitureActionResult(bool success, GameObject targetObject, string message)
        {
            Success = success;
            TargetObject = targetObject;
            Message = message;
        }
    }

    /// <summary>
    /// Focused, Undo-safe utility for placing, duplicating, and deleting furniture prefabs
    /// inside <see cref="RRSRoomRoot.PlacedFurnitureName"/> without touching generated structure
    /// or manual containers.
    /// </summary>
    public static class RRSFurniturePlacementUtility
    {
        private const float FootprintEpsilon = 0.0001f;

        /// <summary>
        /// Resolves the <c>_RRS_Placed_Furniture</c> container under <paramref name="roomRoot"/>,
        /// creating it automatically if missing and preserving it if it already exists.
        /// </summary>
        public static Transform EnsurePlacedFurnitureContainer(RRSRoomRoot roomRoot, bool registerUndo = true)
        {
            if (roomRoot == null)
            {
                return null;
            }

            Transform existing = ResolvePlacedFurnitureContainer(roomRoot);
            if (existing != null)
            {
                if (roomRoot.PlacedFurnitureRoot != existing)
                {
                    roomRoot.SetPlacedFurnitureRoot(existing);
                }

                return existing;
            }

            var containerGo = new GameObject(RRSRoomRoot.PlacedFurnitureName);
            containerGo.transform.SetParent(roomRoot.transform, false);
            RRSGenerationUtility.ResetLocalTransform(containerGo.transform);

            if (registerUndo)
            {
                Undo.RegisterCreatedObjectUndo(containerGo, "Create RRS Placed Furniture Container");
            }

            Undo.RecordObject(roomRoot, "Link RRS Placed Furniture Container");
            roomRoot.SetPlacedFurnitureRoot(containerGo.transform);
            EditorUtility.SetDirty(roomRoot);
            return containerGo.transform;
        }

        public static Transform ResolvePlacedFurnitureContainer(RRSRoomRoot roomRoot)
        {
            if (roomRoot == null)
            {
                return null;
            }

            if (roomRoot.PlacedFurnitureRoot != null)
            {
                return roomRoot.PlacedFurnitureRoot;
            }

            return roomRoot.transform.Find(RRSRoomRoot.PlacedFurnitureName);
        }

        public static bool IsLocalPointWithinRoomFootprint(RoomDefinition definition, Vector3 localPoint)
        {
            if (definition == null)
            {
                return false;
            }

            float halfW = definition.Width * 0.5f + FootprintEpsilon;
            float halfL = definition.Length * 0.5f + FootprintEpsilon;
            return Mathf.Abs(localPoint.x) <= halfW && Mathf.Abs(localPoint.z) <= halfL;
        }

        public static Vector3 SnapLocalPosition(Vector3 localPos, bool enableGridSnap, float gridSize)
        {
            if (!enableGridSnap || gridSize <= FootprintEpsilon || float.IsNaN(gridSize) || float.IsInfinity(gridSize))
            {
                return localPos;
            }

            return new Vector3(
                Mathf.Round(localPos.x / gridSize) * gridSize,
                localPos.y,
                Mathf.Round(localPos.z / gridSize) * gridSize);
        }

        public static float SnapYaw(float yawDegrees, bool enableRotationSnap, float incrementDegrees)
        {
            if (!enableRotationSnap || incrementDegrees <= FootprintEpsilon || float.IsNaN(incrementDegrees) || float.IsInfinity(incrementDegrees))
            {
                return yawDegrees;
            }

            return Mathf.Round(yawDegrees / incrementDegrees) * incrementDegrees;
        }

        public static Quaternion SnapLocalRotation(Quaternion localRotation, bool enableRotationSnap, float incrementDegrees)
        {
            if (!enableRotationSnap || incrementDegrees <= FootprintEpsilon)
            {
                return localRotation;
            }

            Vector3 euler = localRotation.eulerAngles;
            float snappedYaw = SnapYaw(euler.y, true, incrementDegrees);
            return Quaternion.Euler(euler.x, snappedYaw, euler.z);
        }

        public static FurnitureFootprint ComputePrefabLocalFootprint(GameObject prefab)
        {
            if (prefab == null)
            {
                return new FurnitureFootprint(false, Vector3.zero, Vector3.zero);
            }

            Matrix4x4 rootWorldToLocal = prefab.transform.worldToLocalMatrix;
            bool hasBounds = false;
            Bounds combined = default;

            MeshFilter[] meshFilters = prefab.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Matrix4x4 meshToRoot = rootWorldToLocal * mf.transform.localToWorldMatrix;
                EncapsulateTransformedBounds(ref combined, ref hasBounds, meshToRoot, mf.sharedMesh.bounds);
            }

            if (hasBounds)
            {
                return new FurnitureFootprint(true, combined.center, combined.size);
            }

            Collider[] colliders = prefab.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider col = colliders[i];
                if (col == null) continue;
                if (TryGetColliderLocalBounds(col, out Bounds colLocal))
                {
                    Matrix4x4 colToRoot = rootWorldToLocal * col.transform.localToWorldMatrix;
                    EncapsulateTransformedBounds(ref combined, ref hasBounds, colToRoot, colLocal);
                }
            }

            if (hasBounds)
            {
                return new FurnitureFootprint(true, combined.center, combined.size);
            }

            return new FurnitureFootprint(false, Vector3.zero, Vector3.zero);
        }

        public static bool IsFootprintWithinRoom(
            RoomDefinition definition,
            Vector3 localPosition,
            Quaternion localRotation,
            FurnitureFootprint footprint)
        {
            if (definition == null)
            {
                return false;
            }

            if (!footprint.HasBounds)
            {
                return IsLocalPointWithinRoomFootprint(definition, localPosition);
            }

            float halfW = definition.Width * 0.5f + FootprintEpsilon;
            float halfL = definition.Length * 0.5f + FootprintEpsilon;
            Vector3 c = footprint.LocalCenter;
            Vector3 e = footprint.LocalSize * 0.5f;

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var localCorner = new Vector3(c.x + e.x * sx, 0f, c.z + e.z * sz);
                    Vector3 roomCorner = localPosition + (localRotation * localCorner);
                    if (Mathf.Abs(roomCorner.x) > halfW || Mathf.Abs(roomCorner.z) > halfL)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool TryGetColliderLocalBounds(Collider col, out Bounds bounds)
        {
            if (col is BoxCollider box)
            {
                bounds = new Bounds(box.center, box.size);
                return true;
            }

            if (col is SphereCollider sphere)
            {
                float d = sphere.radius * 2f;
                bounds = new Bounds(sphere.center, new Vector3(d, d, d));
                return true;
            }

            if (col is CapsuleCollider capsule)
            {
                float d = capsule.radius * 2f;
                bounds = new Bounds(capsule.center, new Vector3(d, Mathf.Max(d, capsule.height), d));
                return true;
            }

            if (col is MeshCollider meshCol && meshCol.sharedMesh != null)
            {
                bounds = meshCol.sharedMesh.bounds;
                return true;
            }

            bounds = default;
            return false;
        }

        private static void EncapsulateTransformedBounds(
            ref Bounds target,
            ref bool hasBounds,
            Matrix4x4 matrix,
            Bounds source)
        {
            Vector3 c = source.center;
            Vector3 e = source.extents;

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 corner = matrix.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                        if (!hasBounds)
                        {
                            target = new Bounds(corner, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            target.Encapsulate(corner);
                        }
                    }
                }
            }
        }

        public static bool TryProjectRayOntoRoomFloor(
            Ray ray,
            RRSRoomRoot roomRoot,
            out Vector3 worldPoint,
            out Vector3 localPoint,
            out bool isWithinBounds)
        {
            worldPoint = Vector3.zero;
            localPoint = Vector3.zero;
            isWithinBounds = false;

            if (roomRoot == null || roomRoot.RoomDefinition == null)
            {
                return false;
            }

            var floorPlane = new Plane(roomRoot.transform.up, roomRoot.transform.position);
            if (!floorPlane.Raycast(ray, out float enter) || enter < 0f)
            {
                return false;
            }

            worldPoint = ray.GetPoint(enter);
            localPoint = roomRoot.transform.InverseTransformPoint(worldPoint);
            localPoint.y = 0f;
            worldPoint = roomRoot.transform.TransformPoint(localPoint);
            isWithinBounds = IsLocalPointWithinRoomFootprint(roomRoot.RoomDefinition, localPoint);
            return true;
        }

        public static FurnitureActionResult PlaceFurniture(
            RoomDefinition definition,
            GameObject prefab,
            Vector3 localPosition,
            Quaternion localRotation,
            bool selectInEditor = true)
        {
            return PlaceFurniture(definition, prefab, localPosition, localRotation, SceneManager.GetActiveScene(), selectInEditor);
        }

        public static FurnitureActionResult PlaceFurniture(
            RoomDefinition definition,
            GameObject prefab,
            Vector3 localPosition,
            Quaternion localRotation,
            Scene targetScene,
            bool selectInEditor = true)
        {
            if (definition == null)
            {
                return new FurnitureActionResult(false, null, "No RoomDefinition selected.");
            }

            if (prefab == null)
            {
                return new FurnitureActionResult(false, null, "No furniture prefab assigned.");
            }

            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(definition, targetScene);
            if (roomRoot == null)
            {
                return new FurnitureActionResult(
                    false,
                    null,
                    $"No room root found in the active scene for '{definition.RoomName}'. Create the room root first.");
            }

            return PlaceFurniture(roomRoot, prefab, localPosition, localRotation, selectInEditor);
        }

        public static FurnitureActionResult PlaceFurniture(
            RRSRoomRoot roomRoot,
            GameObject prefab,
            Vector3 localPosition,
            Quaternion localRotation,
            bool selectInEditor = true)
        {
            return PlaceFurniture(roomRoot, prefab, localPosition, localRotation, settings: null, selectInEditor);
        }

        public static FurnitureActionResult PlaceFurniture(
            RRSRoomRoot roomRoot,
            GameObject prefab,
            Vector3 localPosition,
            Quaternion localRotation,
            RRSFurniturePlacementSettings settings,
            bool selectInEditor = true)
        {
            if (roomRoot == null || roomRoot.RoomDefinition == null)
            {
                return new FurnitureActionResult(false, null, "Valid RRSRoomRoot with RoomDefinition is required.");
            }

            if (prefab == null)
            {
                return new FurnitureActionResult(false, null, "No furniture prefab assigned.");
            }

            Vector3 finalPos = settings != null
                ? SnapLocalPosition(localPosition, settings.EnableGridSnap, settings.GridSize)
                : localPosition;
            Quaternion finalRot = settings != null
                ? SnapLocalRotation(localRotation, settings.EnableRotationSnap, settings.RotationIncrement)
                : localRotation;

            FurnitureFootprint footprint = ComputePrefabLocalFootprint(prefab);
            if (!IsFootprintWithinRoom(roomRoot.RoomDefinition, finalPos, finalRot, footprint))
            {
                return new FurnitureActionResult(
                    false,
                    null,
                    $"Placement footprint at ({finalPos.x:0.##}, {finalPos.z:0.##}) extends outside room boundaries ({roomRoot.RoomDefinition.Width:0.##}m x {roomRoot.RoomDefinition.Length:0.##}m).");
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Place Furniture ({prefab.name})");

            Transform container = EnsurePlacedFurnitureContainer(roomRoot, registerUndo: true);
            GameObject instance = PrefabUtility.IsPartOfPrefabAsset(prefab)
                ? PrefabUtility.InstantiatePrefab(prefab, container) as GameObject
                : UnityEngine.Object.Instantiate(prefab, container, false);

            if (instance == null)
            {
                Undo.CollapseUndoOperations(undoGroup);
                return new FurnitureActionResult(false, null, $"Failed to instantiate prefab '{prefab.name}'.");
            }

            instance.transform.localPosition = finalPos;
            instance.transform.localRotation = finalRot;
            instance.transform.localScale = prefab.transform.localScale;

            Undo.RegisterCreatedObjectUndo(instance, $"Place Furniture ({prefab.name})");
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            if (selectInEditor)
            {
                Selection.activeGameObject = instance;
                EditorGUIUtility.PingObject(instance);
            }

            return new FurnitureActionResult(true, instance, $"Placed '{instance.name}' in '{roomRoot.name}'.");
        }

        public static bool IsPlacedFurnitureInRoom(GameObject candidate, RRSRoomRoot roomRoot)
        {
            if (candidate == null || roomRoot == null)
            {
                return false;
            }

            Transform container = ResolvePlacedFurnitureContainer(roomRoot);
            if (container == null || candidate.transform == container)
            {
                return false;
            }

            return candidate.transform.IsChildOf(container);
        }

        public static GameObject GetSelectedFurnitureInRoom(RRSRoomRoot roomRoot)
        {
            GameObject selected = Selection.activeGameObject;
            return IsPlacedFurnitureInRoom(selected, roomRoot) ? selected : null;
        }

        public static FurnitureActionResult DuplicateSelectedFurniture(RRSRoomRoot roomRoot, bool selectDuplicate = true)
        {
            GameObject selected = GetSelectedFurnitureInRoom(roomRoot);
            if (selected == null)
            {
                return new FurnitureActionResult(false, null, "Select a placed furniture object inside this room's _RRS_Placed_Furniture container first.");
            }

            Transform container = ResolvePlacedFurnitureContainer(roomRoot);
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Duplicate Furniture ({selected.name})");

            GameObject duplicate = null;
            GameObject prefabSource = PrefabUtility.GetCorrespondingObjectFromSource(selected);
            if (prefabSource != null)
            {
                duplicate = PrefabUtility.InstantiatePrefab(prefabSource, container) as GameObject;
            }
            else
            {
                duplicate = UnityEngine.Object.Instantiate(selected, container, false);
            }

            if (duplicate == null)
            {
                Undo.CollapseUndoOperations(undoGroup);
                return new FurnitureActionResult(false, null, "Failed to duplicate selected furniture.");
            }

            duplicate.name = selected.name;
            Vector3 offsetPos = selected.transform.localPosition + new Vector3(0.25f, 0f, 0f);
            if (!IsLocalPointWithinRoomFootprint(roomRoot.RoomDefinition, offsetPos))
            {
                offsetPos = selected.transform.localPosition;
            }

            duplicate.transform.localPosition = offsetPos;
            duplicate.transform.localRotation = selected.transform.localRotation;
            duplicate.transform.localScale = selected.transform.localScale;

            Undo.RegisterCreatedObjectUndo(duplicate, $"Duplicate Furniture ({selected.name})");
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            if (selectDuplicate)
            {
                Selection.activeGameObject = duplicate;
                EditorGUIUtility.PingObject(duplicate);
            }

            return new FurnitureActionResult(true, duplicate, $"Duplicated '{selected.name}'.");
        }

        public static FurnitureActionResult DeleteSelectedFurniture(RRSRoomRoot roomRoot)
        {
            GameObject selected = GetSelectedFurnitureInRoom(roomRoot);
            if (selected == null)
            {
                return new FurnitureActionResult(false, null, "Select a placed furniture object inside this room's _RRS_Placed_Furniture container first.");
            }

            string deletedName = selected.name;
            Undo.DestroyObjectImmediate(selected);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            return new FurnitureActionResult(true, null, $"Deleted '{deletedName}' (Undoable).");
        }

        public static FurnitureActionResult AlignSelectedToRoomCenter(RRSRoomRoot roomRoot)
        {
            GameObject selected = GetSelectedFurnitureInRoom(roomRoot);
            if (selected == null)
            {
                return new FurnitureActionResult(false, null, "Select a placed furniture object inside _RRS_Placed_Furniture first.");
            }

            Undo.RecordObject(selected.transform, "Align Furniture to Room Center");
            Vector3 pos = selected.transform.localPosition;
            selected.transform.localPosition = new Vector3(0f, pos.y, 0f);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            return new FurnitureActionResult(true, selected, $"Aligned '{selected.name}' to room center.");
        }

        public static FurnitureActionResult AlignSelectedRotationToRoomAxes(RRSRoomRoot roomRoot)
        {
            GameObject selected = GetSelectedFurnitureInRoom(roomRoot);
            if (selected == null)
            {
                return new FurnitureActionResult(false, null, "Select a placed furniture object inside _RRS_Placed_Furniture first.");
            }

            Undo.RecordObject(selected.transform, "Align Furniture to Room Axes");
            Vector3 euler = selected.transform.localEulerAngles;
            float snappedYaw = Mathf.Round(euler.y / 90f) * 90f;
            selected.transform.localRotation = Quaternion.Euler(0f, snappedYaw, 0f);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            return new FurnitureActionResult(true, selected, $"Aligned '{selected.name}' rotation to {snappedYaw % 360f:0}°.");
        }

        public static FurnitureActionResult AlignSelectedToNearestWall(RRSRoomRoot roomRoot)
        {
            GameObject selected = GetSelectedFurnitureInRoom(roomRoot);
            if (selected == null || roomRoot.RoomDefinition == null)
            {
                return new FurnitureActionResult(false, null, "Select a placed furniture object inside _RRS_Placed_Furniture first.");
            }

            RoomDefinition def = roomRoot.RoomDefinition;
            float halfW = def.Width * 0.5f;
            float halfL = def.Length * 0.5f;
            Vector3 pos = selected.transform.localPosition;

            FurnitureFootprint footprint = ComputePrefabLocalFootprint(selected);
            ComputeRotatedXZExtents(footprint, selected.transform.localRotation, out float halfSizeX, out float halfSizeZ, out Vector3 rotatedCenterOffset);

            float distNorth = Mathf.Abs(halfL - pos.z);
            float distSouth = Mathf.Abs(pos.z + halfL);
            float distEast = Mathf.Abs(halfW - pos.x);
            float distWest = Mathf.Abs(pos.x + halfW);

            float minDist = Mathf.Min(Mathf.Min(distNorth, distSouth), Mathf.Min(distEast, distWest));
            Vector3 targetPos = pos;

            if (Mathf.Approximately(minDist, distNorth))
            {
                targetPos.z = halfL - halfSizeZ - rotatedCenterOffset.z;
            }
            else if (Mathf.Approximately(minDist, distSouth))
            {
                targetPos.z = -halfL + halfSizeZ - rotatedCenterOffset.z;
            }
            else if (Mathf.Approximately(minDist, distEast))
            {
                targetPos.x = halfW - halfSizeX - rotatedCenterOffset.x;
            }
            else
            {
                targetPos.x = -halfW + halfSizeX - rotatedCenterOffset.x;
            }

            Undo.RecordObject(selected.transform, "Align Furniture to Nearest Wall");
            selected.transform.localPosition = targetPos;
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            return new FurnitureActionResult(true, selected, $"Aligned '{selected.name}' to nearest wall.");
        }

        private static void ComputeRotatedXZExtents(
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
    }
}
