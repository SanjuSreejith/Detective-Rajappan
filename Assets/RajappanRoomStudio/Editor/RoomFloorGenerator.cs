using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Outcome returned by <see cref="RoomFloorGenerator"/>.
    /// </summary>
    public readonly struct FloorGenerationResult
    {
        public bool Success { get; }
        public bool ReplacedExisting { get; }
        public bool UsedFallbackMaterial { get; }
        public GameObject FloorObject { get; }
        public string Message { get; }

        public FloorGenerationResult(
            bool success,
            bool replacedExisting,
            bool usedFallbackMaterial,
            GameObject floorObject,
            string message)
        {
            Success = success;
            ReplacedExisting = replacedExisting;
            UsedFallbackMaterial = usedFallbackMaterial;
            FloorObject = floorObject;
            Message = message;
        }
    }

    /// <summary>
    /// Generates and safely regenerates the floor slab inside an existing <see cref="RRSRoomRoot"/>.
    /// Only replaces <c>_Generated_Structure/_Generated_Floor</c>, preserving all manual containers
    /// and unrelated scene objects with full Unity Undo support.
    /// </summary>
    public static class RoomFloorGenerator
    {
        public const string GeneratedFloorContainerName = "_Generated_Floor";
        public const string FloorObjectName = "Floor";

        /// <summary>
        /// Generates or regenerates the floor for <paramref name="definition"/> in the active scene.
        /// Requires an existing <see cref="RRSRoomRoot"/>; does not create one automatically.
        /// </summary>
        public static FloorGenerationResult GenerateFloor(RoomDefinition definition)
        {
            return GenerateFloor(definition, SceneManager.GetActiveScene());
        }

        /// <summary>
        /// Generates or regenerates the floor for <paramref name="definition"/> in <paramref name="targetScene"/>.
        /// </summary>
        public static FloorGenerationResult GenerateFloor(RoomDefinition definition, Scene targetScene)
        {
            if (!RRSGenerationUtility.TryResolveGenerationContext(
                    definition,
                    targetScene,
                    "generate floor",
                    out RRSRoomRoot roomRoot,
                    out _,
                    out string error))
            {
                return new FloorGenerationResult(false, false, false, null, error);
            }

            return GenerateFloor(roomRoot);
        }

        /// <summary>
        /// Generates or regenerates the floor inside the specified <paramref name="roomRoot"/>.
        /// </summary>
        public static FloorGenerationResult GenerateFloor(RRSRoomRoot roomRoot)
        {
            return GenerateFloorInternal(roomRoot, manageUndoGroup: true);
        }

        internal static FloorGenerationResult GenerateFloorInternal(RRSRoomRoot roomRoot, bool manageUndoGroup)
        {
            if (!RRSGenerationUtility.TryResolveGenerationContext(
                    roomRoot,
                    "generate floor",
                    out RoomDefinition definition,
                    out Transform generatedStructure,
                    out string error))
            {
                return new FloorGenerationResult(false, false, false, null, error);
            }

            int undoGroup = 0;
            if (manageUndoGroup)
            {
                Undo.IncrementCurrentGroup();
                undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName($"Generate RRS Floor ({definition.RoomName})");
            }

            bool replacedExisting = RRSGenerationUtility.RemoveExistingChildContainers(
                generatedStructure,
                GeneratedFloorContainerName);

            var floorContainer = new GameObject(GeneratedFloorContainerName);
            floorContainer.transform.SetParent(generatedStructure, false);
            RRSGenerationUtility.ResetLocalTransform(floorContainer.transform);

            var floorGo = new GameObject(FloorObjectName);
            floorGo.transform.SetParent(floorContainer.transform, false);
            RRSGenerationUtility.ResetLocalTransform(floorGo.transform);

            RoomFloorConfig floorCfg = definition.FloorSurface;
            RoomFloorSurfaceSettings primary = floorCfg.PrimarySurface;
            bool isStandard = primary.SurfaceMode == RoomFloorSurfaceMode.Standard;

            Mesh floorMesh;
            int tileCount = 0;
            bool hitCap = false;

            if (isStandard)
            {
                floorMesh = RoomFloorMeshBuilder.BuildFloorMesh(
                    definition.Width,
                    definition.Length,
                    definition.FloorThickness,
                    $"RRS_Floor_{definition.RoomName}");
            }
            else
            {
                floorMesh = RoomFloorSurfaceMeshBuilder.BuildSurfaceMesh(
                    definition.Width,
                    definition.Length,
                    definition.FloorThickness,
                    primary,
                    $"RRS_Floor_{definition.RoomName}",
                    out tileCount,
                    out hitCap);
            }

            var meshFilter = floorGo.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = floorMesh;

            Material baseMat = RRSFallbackMaterials.ResolveFloorMaterial(
                primary.GroutMaterial != null ? primary.GroutMaterial : definition.FloorMaterial,
                out bool usedFallback);

            var meshRenderer = floorGo.AddComponent<MeshRenderer>();
            if (isStandard)
            {
                meshRenderer.sharedMaterial = baseMat;
            }
            else
            {
                Material tileMat = RRSFallbackMaterials.ResolveFloorMaterial(
                    primary.TileMaterial != null ? primary.TileMaterial : definition.FloorMaterial,
                    out bool tileFallback);
                usedFallback |= tileFallback;
                meshRenderer.sharedMaterials = new[] { baseMat, tileMat };
            }

            var boxCollider = floorGo.AddComponent<BoxCollider>();
            boxCollider.center = new Vector3(0f, -definition.FloorThickness * 0.5f, 0f);
            boxCollider.size = new Vector3(definition.Width, definition.FloorThickness, definition.Length);

            RRSMeshCraftIntegration.AttachEditableMeshIfEnabled(floorGo, definition, floorMesh, RRSMeshCraftSurface.Floor);

            // Optional Floor Surface Zones
            int zoneCount = 0;
            for (int z = 0; z < floorCfg.Zones.Count; z++)
            {
                RoomFloorZoneConfig zone = floorCfg.Zones[z];
                if (zone == null || zone.Size.x <= 0.05f || zone.Size.y <= 0.05f) continue;

                var zoneGo = new GameObject(string.IsNullOrWhiteSpace(zone.ZoneName) ? $"Zone_{z}" : $"Zone_{zone.ZoneName}");
                zoneGo.transform.SetParent(floorContainer.transform, false);
                zoneGo.transform.localPosition = new Vector3(zone.LocalCenter.x, 0.003f, zone.LocalCenter.y);
                zoneGo.transform.localRotation = Quaternion.Euler(0f, zone.YawDegrees, 0f);

                Mesh zoneMesh = RoomFloorSurfaceMeshBuilder.BuildSurfaceMesh(
                    zone.Size.x,
                    zone.Size.y,
                    0.004f,
                    zone.SurfaceSettings,
                    $"RRS_FloorZone_{z}",
                    out _,
                    out _);

                var zmf = zoneGo.AddComponent<MeshFilter>();
                zmf.sharedMesh = zoneMesh;

                var zmr = zoneGo.AddComponent<MeshRenderer>();
                Material zGrout = RRSFallbackMaterials.ResolveFloorMaterial(
                    zone.SurfaceSettings.GroutMaterial != null ? zone.SurfaceSettings.GroutMaterial : definition.FloorMaterial,
                    out _);
                if (zone.SurfaceSettings.SurfaceMode == RoomFloorSurfaceMode.Standard)
                {
                    zmr.sharedMaterial = zGrout;
                }
                else
                {
                    Material zTile = RRSFallbackMaterials.ResolveFloorMaterial(
                        zone.SurfaceSettings.TileMaterial != null ? zone.SurfaceSettings.TileMaterial : definition.FloorMaterial,
                        out _);
                    zmr.sharedMaterials = new[] { zGrout, zTile };
                }

                zoneCount++;
            }

            Undo.RegisterCreatedObjectUndo(floorContainer, $"Generate RRS Floor ({definition.RoomName})");
            if (manageUndoGroup)
            {
                Undo.CollapseUndoOperations(undoGroup);
            }

            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            string fallbackNote = usedFallback
                ? " (no Floor Material assigned; used neutral fallback material)"
                : string.Empty;
            string capNote = hitCap ? $" (tile count capped at {RoomFloorSurfaceMeshBuilder.MaxTileCount})" : string.Empty;
            string modeNote = isStandard ? string.Empty : $", {primary.SurfaceMode}/{primary.PatternType} ({tileCount} tiles)";
            string zoneNote = zoneCount > 0 ? $", {zoneCount} zone(s)" : string.Empty;
            string verb = replacedExisting ? "Regenerated" : "Generated";

            return new FloorGenerationResult(
                true,
                replacedExisting,
                usedFallback,
                floorGo,
                $"{verb} floor ({definition.Width:0.##}m x {definition.Length:0.##}m{modeNote}{zoneNote}){fallbackNote}{capNote}.");
        }
    }
}
