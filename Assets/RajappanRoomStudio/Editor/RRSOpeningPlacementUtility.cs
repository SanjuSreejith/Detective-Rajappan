using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Shared result structure for placing typed architectural openings (doors or windows).
    /// </summary>
    public readonly struct OpeningPlacementResult
    {
        public bool Success { get; }
        public bool ReplacedExisting { get; }
        public int PlacedCount { get; }
        public int SkippedCount { get; }
        public GameObject Container { get; }
        public IReadOnlyList<string> Warnings { get; }
        public string Message { get; }

        public OpeningPlacementResult(
            bool success,
            bool replacedExisting,
            int placedCount,
            int skippedCount,
            GameObject container,
            IReadOnlyList<string> warnings,
            string message)
        {
            Success = success;
            ReplacedExisting = replacedExisting;
            PlacedCount = placedCount;
            SkippedCount = skippedCount;
            Container = container;
            Warnings = warnings;
            Message = message;
        }
    }

    /// <summary>
    /// Shared placement, alignment, prefab instantiation, and compatibility checking utility
    /// for <see cref="RoomDoorGenerator"/> and <see cref="RoomWindowGenerator"/>.
    ///
    /// Alignment convention:
    /// - Prefab local pivot is expected at bottom-center (local Y = 0 at opening base / sill height).
    /// - Prefab local +Y is vertical up; local +Z faces inward into the room (reversed 180 deg if FlipFacing is true).
    /// </summary>
    public static class RRSOpeningPlacementUtility
    {
        private const float DimensionMismatchTolerance = 0.15f;
        private const float PivotOffsetWarningTolerance = 0.05f;

        public static OpeningPlacementResult PlaceOpenings(
            RoomDefinition definition,
            Scene targetScene,
            RoomOpeningType targetType,
            string containerName,
            string objectPrefix,
            string singularLabel,
            string pluralLabel)
        {
            if (!RRSGenerationUtility.TryResolveGenerationContext(
                    definition,
                    targetScene,
                    $"generate {pluralLabel}",
                    out RRSRoomRoot roomRoot,
                    out _,
                    out string error))
            {
                return new OpeningPlacementResult(false, false, 0, 0, null, System.Array.Empty<string>(), error);
            }

            return PlaceOpenings(
                roomRoot,
                targetType,
                containerName,
                objectPrefix,
                singularLabel,
                pluralLabel);
        }

        public static OpeningPlacementResult PlaceOpenings(
            RRSRoomRoot roomRoot,
            RoomOpeningType targetType,
            string containerName,
            string objectPrefix,
            string singularLabel,
            string pluralLabel)
        {
            if (!RRSGenerationUtility.TryResolveGenerationContext(
                    roomRoot,
                    $"generate {pluralLabel}",
                    out RoomDefinition definition,
                    out Transform generatedStructure,
                    out string error))
            {
                return new OpeningPlacementResult(false, false, 0, 0, null, System.Array.Empty<string>(), error);
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Generate RRS {pluralLabel} ({definition.RoomName})");

            bool replacedExisting = RRSGenerationUtility.RemoveExistingChildContainers(
                generatedStructure,
                containerName);

            var container = new GameObject(containerName);
            container.transform.SetParent(generatedStructure, false);
            RRSGenerationUtility.ResetLocalTransform(container.transform);

            int placedCount = 0;
            int skippedCount = 0;
            var warnings = new List<string>();
            string capitalizedSingular = char.ToUpperInvariant(singularLabel[0]) + singularLabel.Substring(1);

            IReadOnlyList<RoomOpening> openings = definition.Openings;
            if (openings != null)
            {
                for (int i = 0; i < openings.Count; i++)
                {
                    RoomOpening opening = openings[i];
                    if (opening == null || opening.OpeningType != targetType)
                    {
                        continue;
                    }

                    if (opening.Prefab == null)
                    {
                        skippedCount++;
                        string warn = $"{capitalizedSingular} opening '{opening.OpeningId}' on {opening.Wall} wall has no prefab assigned and was skipped.";
                        warnings.Add(warn);
                        Debug.LogWarning($"[RRS] {warn}", definition);
                        continue;
                    }

                    GameObject wrapper = CreateOpeningWrapper(container.transform, objectPrefix, definition, opening);
                    GameObject instance = InstantiateOpeningPrefab(opening.Prefab, wrapper.transform);
                    if (instance == null)
                    {
                        skippedCount++;
                        Object.DestroyImmediate(wrapper);
                        string warn = $"Failed to instantiate {singularLabel} prefab '{opening.Prefab.name}' for opening '{opening.OpeningId}'.";
                        warnings.Add(warn);
                        Debug.LogWarning($"[RRS] {warn}", definition);
                        continue;
                    }

                    CheckPrefabCompatibility(wrapper, opening, capitalizedSingular, warnings, definition);
                    PlaceOptionalConstructionPrefabs(wrapper.transform, opening, warnings);
                    placedCount++;
                }
            }

            Undo.RegisterCreatedObjectUndo(container, $"Generate RRS {pluralLabel} ({definition.RoomName})");
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            string verb = replacedExisting ? "Regenerated" : "Generated";
            string message = $"{verb} {pluralLabel}: {placedCount} placed, {skippedCount} skipped.";
            if (warnings.Count > 0)
            {
                message += $"\nWarnings ({warnings.Count}): {string.Join(" ", warnings)}";
            }

            return new OpeningPlacementResult(
                true,
                replacedExisting,
                placedCount,
                skippedCount,
                container,
                warnings,
                message);
        }

        public static Vector3 ComputeOpeningLocalPosition(RoomDefinition definition, RoomOpening opening)
        {
            float halfW = definition.Width * 0.5f;
            float halfL = definition.Length * 0.5f;
            float halfT = definition.GetResolvedWallThickness(opening.Wall) * 0.5f;

            switch (opening.Wall)
            {
                case RoomWallSide.North:
                    return new Vector3(opening.HorizontalOffset, opening.VerticalOffset, halfL + halfT);
                case RoomWallSide.South:
                    return new Vector3(opening.HorizontalOffset, opening.VerticalOffset, -(halfL + halfT));
                case RoomWallSide.East:
                    return new Vector3(halfW + halfT, opening.VerticalOffset, opening.HorizontalOffset);
                case RoomWallSide.West:
                    return new Vector3(-(halfW + halfT), opening.VerticalOffset, opening.HorizontalOffset);
                default:
                    return new Vector3(0f, opening.VerticalOffset, 0f);
            }
        }

        public static Quaternion ComputeOpeningLocalRotation(RoomWallSide wall, bool flipFacing)
        {
            float baseYaw;
            switch (wall)
            {
                case RoomWallSide.North:
                    baseYaw = 180f;
                    break;
                case RoomWallSide.South:
                    baseYaw = 0f;
                    break;
                case RoomWallSide.East:
                    baseYaw = 270f;
                    break;
                case RoomWallSide.West:
                    baseYaw = 90f;
                    break;
                default:
                    baseYaw = 0f;
                    break;
            }

            if (flipFacing)
            {
                baseYaw = (baseYaw + 180f) % 360f;
            }

            return Quaternion.Euler(0f, baseYaw, 0f);
        }

        private static void PlaceOptionalConstructionPrefabs(
            Transform wrapperTransform,
            RoomOpening opening,
            List<string> warnings)
        {
            if (wrapperTransform == null || opening == null)
            {
                return;
            }

            RoomOpeningFrameConfig frame = opening.FrameConfig;
            if (frame != null && frame.Enabled)
            {
                if (frame.FramePrefab == null)
                {
                    warnings.Add($"Frame is enabled on opening '{opening.OpeningId}' ({opening.Wall}) but no Frame Prefab is assigned.");
                }
                else
                {
                    GameObject frameInst = InstantiateOpeningPrefab(frame.FramePrefab, wrapperTransform);
                    if (frameInst != null)
                    {
                        frameInst.name = $"{wrapperTransform.name}_Frame";
                        frameInst.transform.localPosition = new Vector3(0f, 0f, frame.FrameDepthOffset);
                    }
                }
            }

            RoomOpeningTrimConfig trim = opening.TrimConfig;
            if (trim != null && trim.Enabled)
            {
                if (trim.TrimPrefab == null)
                {
                    warnings.Add($"Trim is enabled on opening '{opening.OpeningId}' ({opening.Wall}) but no Trim Prefab is assigned.");
                }
                else
                {
                    GameObject trimInst = InstantiateOpeningPrefab(trim.TrimPrefab, wrapperTransform);
                    if (trimInst != null)
                    {
                        trimInst.name = $"{wrapperTransform.name}_Trim";
                    }
                }
            }

            RoomDoorThresholdConfig threshold = opening.ThresholdConfig;
            if (opening.OpeningType == RoomOpeningType.Door && threshold != null && threshold.Enabled)
            {
                if (threshold.ThresholdPrefab == null)
                {
                    warnings.Add($"Threshold is enabled on door '{opening.OpeningId}' ({opening.Wall}) but no Threshold Prefab is assigned.");
                }
                else
                {
                    GameObject thresholdInst = InstantiateOpeningPrefab(threshold.ThresholdPrefab, wrapperTransform);
                    if (thresholdInst != null)
                    {
                        thresholdInst.name = $"{wrapperTransform.name}_Threshold";
                    }
                }
            }
        }

        private static GameObject CreateOpeningWrapper(
            Transform parent,
            string objectPrefix,
            RoomDefinition definition,
            RoomOpening opening)
        {
            var wrapper = new GameObject($"{objectPrefix}{opening.OpeningId}");
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.localPosition = ComputeOpeningLocalPosition(definition, opening);
            wrapper.transform.localRotation = ComputeOpeningLocalRotation(opening.Wall, opening.FlipFacing);
            wrapper.transform.localScale = Vector3.one;
            return wrapper;
        }

        private static GameObject InstantiateOpeningPrefab(GameObject prefab, Transform parent)
        {
            GameObject instance = PrefabUtility.IsPartOfPrefabAsset(prefab)
                ? PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject
                : Object.Instantiate(prefab, parent, false);

            if (instance != null)
            {
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = prefab.transform.localScale;
            }

            return instance;
        }

        private static void CheckPrefabCompatibility(
            GameObject wrapper,
            RoomOpening opening,
            string label,
            List<string> warnings,
            RoomDefinition context)
        {
            if (!TryComputeLocalBounds(wrapper, out Bounds localBounds))
            {
                return;
            }

            if (Mathf.Abs(localBounds.size.x - opening.Width) > DimensionMismatchTolerance ||
                Mathf.Abs(localBounds.size.y - opening.Height) > DimensionMismatchTolerance)
            {
                string warn = $"{label} '{opening.OpeningId}' prefab '{opening.Prefab.name}' size ({localBounds.size.x:0.##}m x {localBounds.size.y:0.##}m) differs from opening ({opening.Width:0.##}m x {opening.Height:0.##}m).";
                warnings.Add(warn);
                Debug.LogWarning($"[RRS] {warn}", context);
            }

            if (Mathf.Abs(localBounds.min.y) > PivotOffsetWarningTolerance ||
                Mathf.Abs(localBounds.center.x) > PivotOffsetWarningTolerance)
            {
                string warn = $"{label} '{opening.OpeningId}' prefab '{opening.Prefab.name}' pivot is offset from bottom-center (minY={localBounds.min.y:0.##}m, centerX={localBounds.center.x:0.##}m).";
                warnings.Add(warn);
                Debug.LogWarning($"[RRS] {warn}", context);
            }
        }

        private static bool TryComputeLocalBounds(GameObject root, out Bounds localBounds)
        {
            Matrix4x4 rootWorldToLocal = root.transform.worldToLocalMatrix;
            bool hasBounds = false;
            localBounds = default;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                EncapsulateWorldBounds(ref localBounds, ref hasBounds, rootWorldToLocal, renderers[i].bounds);
            }

            if (hasBounds)
            {
                return true;
            }

            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] == null) continue;
                EncapsulateWorldBounds(ref localBounds, ref hasBounds, rootWorldToLocal, colliders[i].bounds);
            }

            return hasBounds;
        }

        private static void EncapsulateWorldBounds(
            ref Bounds localBounds,
            ref bool hasBounds,
            Matrix4x4 worldToLocal,
            Bounds worldBounds)
        {
            Vector3 c = worldBounds.center;
            Vector3 e = worldBounds.extents;

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 worldCorner = c + new Vector3(e.x * sx, e.y * sy, e.z * sz);
                        Vector3 localCorner = worldToLocal.MultiplyPoint3x4(worldCorner);
                        if (!hasBounds)
                        {
                            localBounds = new Bounds(localCorner, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            localBounds.Encapsulate(localCorner);
                        }
                    }
                }
            }
        }
    }
}
