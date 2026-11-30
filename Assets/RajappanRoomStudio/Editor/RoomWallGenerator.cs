using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Outcome returned by <see cref="RoomWallGenerator"/>.
    /// </summary>
    public readonly struct WallGenerationResult
    {
        public bool Success { get; }
        public bool ReplacedExisting { get; }
        public bool UsedFallbackMaterial { get; }
        public GameObject WallsContainer { get; }
        public string Message { get; }

        public WallGenerationResult(
            bool success,
            bool replacedExisting,
            bool usedFallbackMaterial,
            GameObject wallsContainer,
            string message)
        {
            Success = success;
            ReplacedExisting = replacedExisting;
            UsedFallbackMaterial = usedFallbackMaterial;
            WallsContainer = wallsContainer;
            Message = message;
        }
    }

    /// <summary>
    /// Generates and safely regenerates the four perimeter walls inside an existing <see cref="RRSRoomRoot"/>,
    /// partitioning around rectangular <see cref="RoomOpening"/>s without boolean CSG.
    /// Walls sit outside the defined floor footprint so interior clear dimensions remain exact
    /// (<c>Width x Length</c>), with North/South spanning <c>Width + 2 * WallThickness</c> to cap corners cleanly.
    /// </summary>
    public static class RoomWallGenerator
    {
        public const string GeneratedWallsContainerName = "_Generated_Walls";
        public const string WallNorthName = "Wall_North";
        public const string WallSouthName = "Wall_South";
        public const string WallEastName = "Wall_East";
        public const string WallWestName = "Wall_West";

        private readonly struct WallSpec
        {
            public readonly RoomWallSide Side;
            public readonly string Name;
            public readonly Vector3 BaseLocalPosition;
            public readonly float UMin;
            public readonly float UMax;
            public readonly float Height;
            public readonly float Thickness;
            public readonly bool Enabled;
            public readonly Material MaterialOverride;
            public readonly bool RunsAlongX;

            public WallSpec(
                RoomWallSide side,
                string name,
                Vector3 baseLocalPosition,
                float uMin,
                float uMax,
                float height,
                float thickness,
                bool enabled,
                Material materialOverride,
                bool runsAlongX)
            {
                Side = side;
                Name = name;
                BaseLocalPosition = baseLocalPosition;
                UMin = uMin;
                UMax = uMax;
                Height = height;
                Thickness = thickness;
                Enabled = enabled;
                MaterialOverride = materialOverride;
                RunsAlongX = runsAlongX;
            }
        }

        /// <summary>
        /// Generates or regenerates the four walls for <paramref name="definition"/> in the active scene.
        /// Requires an existing <see cref="RRSRoomRoot"/>; does not create one automatically.
        /// </summary>
        public static WallGenerationResult GenerateWalls(RoomDefinition definition)
        {
            return GenerateWalls(definition, SceneManager.GetActiveScene());
        }

        /// <summary>
        /// Generates or regenerates the four walls for <paramref name="definition"/> in <paramref name="targetScene"/>.
        /// </summary>
        public static WallGenerationResult GenerateWalls(RoomDefinition definition, Scene targetScene)
        {
            if (!RRSGenerationUtility.TryResolveGenerationContext(
                    definition,
                    targetScene,
                    "generate walls",
                    out RRSRoomRoot roomRoot,
                    out _,
                    out string error))
            {
                return new WallGenerationResult(false, false, false, null, error);
            }

            return GenerateWalls(roomRoot);
        }

        /// <summary>
        /// Generates or regenerates the four walls inside the specified <paramref name="roomRoot"/>.
        /// </summary>
        public static WallGenerationResult GenerateWalls(RRSRoomRoot roomRoot)
        {
            return GenerateWallsInternal(roomRoot, manageUndoGroup: true);
        }

        internal static WallGenerationResult GenerateWallsInternal(RRSRoomRoot roomRoot, bool manageUndoGroup)
        {
            if (!RRSGenerationUtility.TryResolveGenerationContext(
                    roomRoot,
                    "generate walls",
                    out RoomDefinition definition,
                    out Transform generatedStructure,
                    out string error))
            {
                return new WallGenerationResult(false, false, false, null, error);
            }

            int undoGroup = 0;
            if (manageUndoGroup)
            {
                Undo.IncrementCurrentGroup();
                undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName($"Generate RRS Walls ({definition.RoomName})");
            }

            bool replacedExisting = RRSGenerationUtility.RemoveExistingChildContainers(
                generatedStructure,
                GeneratedWallsContainerName);

            var wallsContainer = new GameObject(GeneratedWallsContainerName);
            wallsContainer.transform.SetParent(generatedStructure, false);
            RRSGenerationUtility.ResetLocalTransform(wallsContainer.transform);

            bool anyFallback = false;
            int totalSegments = 0;
            int generatedWallCount = 0;
            WallSpec[] specs = BuildWallSpecs(definition);
            for (int i = 0; i < specs.Length; i++)
            {
                if (!specs[i].Enabled)
                {
                    continue;
                }

                Material resolvedMaterial = RRSFallbackMaterials.ResolveWallMaterial(
                    specs[i].MaterialOverride,
                    out bool wallUsedFallback);
                if (wallUsedFallback)
                {
                    anyFallback = true;
                }

                totalSegments += CreateWallWithOpenings(
                    wallsContainer.transform,
                    specs[i],
                    definition,
                    resolvedMaterial);
                generatedWallCount++;
            }

            Undo.RegisterCreatedObjectUndo(wallsContainer, $"Generate RRS Walls ({definition.RoomName})");
            if (manageUndoGroup)
            {
                Undo.CollapseUndoOperations(undoGroup);
            }

            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            string fallbackNote = anyFallback
                ? " (no Wall Material assigned; used neutral fallback material)"
                : string.Empty;
            string verb = replacedExisting ? "Regenerated" : "Generated";
            int openingCount = definition.Openings != null ? definition.Openings.Count : 0;

            return new WallGenerationResult(
                true,
                replacedExisting,
                anyFallback,
                wallsContainer,
                $"{verb} {generatedWallCount} wall(s) ({totalSegments} segment(s), {openingCount} opening(s)){fallbackNote}.");
        }

        /// <summary>
        /// Safely regenerates a single wall inside an existing <see cref="GeneratedWallsContainerName"/>,
        /// preserving sibling walls and all manual containers. Falls back to full wall generation if missing.
        /// </summary>
        public static WallGenerationResult RegenerateSingleWall(RRSRoomRoot roomRoot, RoomWallSide side)
        {
            if (!RRSGenerationUtility.TryResolveGenerationContext(
                    roomRoot,
                    "regenerate wall",
                    out RoomDefinition definition,
                    out Transform generatedStructure,
                    out string error))
            {
                return new WallGenerationResult(false, false, false, null, error);
            }

            Transform wallsContainer = generatedStructure.Find(GeneratedWallsContainerName);
            if (wallsContainer == null)
            {
                return GenerateWalls(roomRoot);
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Regenerate RRS {side} Wall ({definition.RoomName})");

            string wallName = GetWallName(side);
            bool replaced = RRSGenerationUtility.RemoveExistingChildContainers(wallsContainer, wallName);

            WallSpec[] specs = BuildWallSpecs(definition);
            WallSpec targetSpec = default;
            bool found = false;
            for (int i = 0; i < specs.Length; i++)
            {
                if (specs[i].Side == side)
                {
                    targetSpec = specs[i];
                    found = true;
                    break;
                }
            }

            if (!found || !targetSpec.Enabled)
            {
                Undo.CollapseUndoOperations(undoGroup);
                EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
                return new WallGenerationResult(
                    true,
                    replaced,
                    false,
                    wallsContainer.gameObject,
                    $"Updated {side} wall (disabled — no geometry generated).");
            }

            Material resolvedMaterial = RRSFallbackMaterials.ResolveWallMaterial(
                targetSpec.MaterialOverride,
                out bool usedFallback);

            int beforeCount = wallsContainer.childCount;
            int segments = CreateWallWithOpenings(wallsContainer, targetSpec, definition, resolvedMaterial);
            if (wallsContainer.childCount > beforeCount)
            {
                GameObject created = wallsContainer.GetChild(wallsContainer.childCount - 1).gameObject;
                Undo.RegisterCreatedObjectUndo(created, $"Regenerate RRS {side} Wall");
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            return new WallGenerationResult(
                true,
                replaced,
                usedFallback,
                wallsContainer.gameObject,
                $"Regenerated {side} wall ({segments} segment(s)).");
        }

        private static string GetWallName(RoomWallSide side)
        {
            switch (side)
            {
                case RoomWallSide.North: return WallNorthName;
                case RoomWallSide.South: return WallSouthName;
                case RoomWallSide.East: return WallEastName;
                case RoomWallSide.West:
                default: return WallWestName;
            }
        }

        private static WallSpec[] BuildWallSpecs(RoomDefinition definition)
        {
            float w = definition.Width;
            float l = definition.Length;
            float hx = w * 0.5f;
            float hz = l * 0.5f;

            bool northEnabled = definition.GetResolvedWallEnabled(RoomWallSide.North);
            bool southEnabled = definition.GetResolvedWallEnabled(RoomWallSide.South);
            bool eastEnabled = definition.GetResolvedWallEnabled(RoomWallSide.East);
            bool westEnabled = definition.GetResolvedWallEnabled(RoomWallSide.West);

            float northT = Mathf.Max(0.01f, definition.GetResolvedWallThickness(RoomWallSide.North));
            float southT = Mathf.Max(0.01f, definition.GetResolvedWallThickness(RoomWallSide.South));
            float eastT = Mathf.Max(0.01f, definition.GetResolvedWallThickness(RoomWallSide.East));
            float westT = Mathf.Max(0.01f, definition.GetResolvedWallThickness(RoomWallSide.West));

            float northH = Mathf.Max(0.05f, definition.GetResolvedWallHeight(RoomWallSide.North));
            float southH = Mathf.Max(0.05f, definition.GetResolvedWallHeight(RoomWallSide.South));
            float eastH = Mathf.Max(0.05f, definition.GetResolvedWallHeight(RoomWallSide.East));
            float westH = Mathf.Max(0.05f, definition.GetResolvedWallHeight(RoomWallSide.West));

            float nsMinU = westEnabled ? -(hx + westT) : -hx;
            float nsMaxU = eastEnabled ? (hx + eastT) : hx;

            return new[]
            {
                new WallSpec(
                    RoomWallSide.North,
                    WallNorthName,
                    new Vector3(0f, 0f, hz + northT * 0.5f),
                    nsMinU,
                    nsMaxU,
                    northH,
                    northT,
                    northEnabled,
                    definition.GetResolvedWallMaterial(RoomWallSide.North),
                    runsAlongX: true),
                new WallSpec(
                    RoomWallSide.South,
                    WallSouthName,
                    new Vector3(0f, 0f, -(hz + southT * 0.5f)),
                    nsMinU,
                    nsMaxU,
                    southH,
                    southT,
                    southEnabled,
                    definition.GetResolvedWallMaterial(RoomWallSide.South),
                    runsAlongX: true),
                new WallSpec(
                    RoomWallSide.East,
                    WallEastName,
                    new Vector3(hx + eastT * 0.5f, 0f, 0f),
                    -hz,
                    hz,
                    eastH,
                    eastT,
                    eastEnabled,
                    definition.GetResolvedWallMaterial(RoomWallSide.East),
                    runsAlongX: false),
                new WallSpec(
                    RoomWallSide.West,
                    WallWestName,
                    new Vector3(-(hx + westT * 0.5f), 0f, 0f),
                    -hz,
                    hz,
                    westH,
                    westT,
                    westEnabled,
                    definition.GetResolvedWallMaterial(RoomWallSide.West),
                    runsAlongX: false)
            };
        }

        private static int CreateWallWithOpenings(
            Transform wallsParent,
            WallSpec spec,
            RoomDefinition definition,
            Material material)
        {
            List<RoomOpening> wallOpenings = CollectOpeningsForWall(definition.Openings, spec.Side);
            List<WallSegmentRect> segments = WallSegmentationUtility.ComputeSegments(
                spec.UMin,
                spec.UMax,
                spec.Height,
                wallOpenings);

            definition.TryGetWallConfig(spec.Side, out RoomWallConfig wallConfig);
            RoomWallSurfaceSettings surf = wallConfig?.SurfaceSettings;
            bool hasSections = HasSectionsForWall(definition, spec.Side);
            bool isPlainStandard = (surf == null || (surf.FinishMode == RoomWallFinishMode.StandardPainted &&
                                                      Mathf.Approximately(surf.TextureTiling.x, 1f) &&
                                                      Mathf.Approximately(surf.TextureTiling.y, 1f))) &&
                                   !hasSections;

            if (isPlainStandard && segments.Count == 1 && wallOpenings.Count == 0)
            {
                WallSegmentRect single = segments[0];
                Vector3 singlePos = spec.BaseLocalPosition;
                if (spec.RunsAlongX && Mathf.Abs(single.UCenter) > 0.0001f)
                {
                    singlePos.x += single.UCenter;
                }

                CreateSegmentGameObject(
                    wallsParent,
                    spec.Name,
                    singlePos,
                    single,
                    spec.Thickness,
                    spec.RunsAlongX,
                    definition,
                    $"RRS_{definition.RoomName}_{spec.Name}",
                    material);
                return 1;
            }

            var wallGroup = new GameObject(spec.Name);
            wallGroup.transform.SetParent(wallsParent, false);
            wallGroup.transform.localPosition = spec.BaseLocalPosition;
            wallGroup.transform.localRotation = Quaternion.identity;
            wallGroup.transform.localScale = Vector3.one;

            Vector2 uvTiling = surf != null ? surf.TextureTiling : Vector2.one;
            Material baseSurfaceMat = (surf != null && surf.FinishMode == RoomWallFinishMode.TexturedWallpaper && surf.SurfaceMaterialOverride != null)
                ? surf.SurfaceMaterialOverride
                : material;

            int createdCount = 0;

            if (surf != null && surf.FinishMode == RoomWallFinishMode.TwoTone &&
                surf.SplitHeight > 0.05f && surf.SplitHeight < spec.Height - 0.05f)
            {
                RoomWallSurfaceBuilder.SplitSegmentsAtHeight(segments, surf.SplitHeight, out var lowerSegs, out var upperSegs);
                Material lowerMat = surf.LowerMaterial != null ? surf.LowerMaterial : baseSurfaceMat;
                Material upperMat = surf.UpperMaterial != null ? surf.UpperMaterial : baseSurfaceMat;

                createdCount += EmitSegmentList(wallGroup.transform, $"{spec.Name}_Lower", lowerSegs, spec, definition, lowerMat, uvTiling);
                createdCount += EmitSegmentList(wallGroup.transform, $"{spec.Name}_Upper", upperSegs, spec, definition, upperMat, uvTiling);

                if (surf.AddTransitionTrim)
                {
                    float innerSpan = spec.RunsAlongX ? definition.Width : definition.Length;
                    Mesh trimMesh = RoomWallSurfaceBuilder.BuildTwoToneTrimMesh(
                        innerSpan,
                        spec.Thickness,
                        spec.Side,
                        surf,
                        wallOpenings,
                        $"RRS_{definition.RoomName}_{spec.Name}_Trim");
                    if (trimMesh != null)
                    {
                        Material trimMat = surf.TrimMaterial != null ? surf.TrimMaterial : lowerMat;
                        CreateDetailChildObject(wallGroup.transform, $"{spec.Name}_TransitionTrim", trimMesh, trimMat);
                    }
                }
            }
            else
            {
                createdCount += EmitSegmentList(wallGroup.transform, spec.Name, segments, spec, definition, baseSurfaceMat, uvTiling);
            }

            if (surf != null && surf.FinishMode == RoomWallFinishMode.Paneled)
            {
                float innerSpan = spec.RunsAlongX ? definition.Width : definition.Length;
                Mesh panelMesh = RoomWallSurfaceBuilder.BuildWallPanelMesh(
                    innerSpan,
                    spec.Height,
                    spec.Thickness,
                    spec.Side,
                    surf,
                    wallOpenings,
                    $"RRS_{definition.RoomName}_{spec.Name}_Panels");
                if (panelMesh != null)
                {
                    Material panelMat = surf.PanelMaterial != null ? surf.PanelMaterial : baseSurfaceMat;
                    CreateDetailChildObject(wallGroup.transform, $"{spec.Name}_Panels", panelMesh, panelMat);
                }
            }

            if (hasSections)
            {
                EmitWallSections(wallGroup.transform, spec, definition, baseSurfaceMat);
            }

            return createdCount;
        }

        private static int EmitSegmentList(
            Transform wallGroupTransform,
            string prefix,
            List<WallSegmentRect> segments,
            WallSpec spec,
            RoomDefinition definition,
            Material material,
            Vector2 uvTiling)
        {
            for (int i = 0; i < segments.Count; i++)
            {
                WallSegmentRect seg = segments[i];
                Vector3 segLocalPos = spec.RunsAlongX
                    ? new Vector3(seg.UCenter, seg.VMin, 0f)
                    : new Vector3(0f, seg.VMin, seg.UCenter);

                string segName = $"{prefix}_Seg_{i}";
                CreateSegmentGameObject(
                    wallGroupTransform,
                    segName,
                    segLocalPos,
                    seg,
                    spec.Thickness,
                    spec.RunsAlongX,
                    definition,
                    $"RRS_{definition.RoomName}_{segName}",
                    material,
                    uvTiling);
            }

            return segments.Count;
        }

        private static bool HasSectionsForWall(RoomDefinition definition, RoomWallSide side)
        {
            if (definition.WallSurfaceSections == null || definition.WallSurfaceSections.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < definition.WallSurfaceSections.Count; i++)
            {
                if (definition.WallSurfaceSections[i] != null && definition.WallSurfaceSections[i].WallSide == side)
                {
                    return true;
                }
            }

            return false;
        }

        private static void EmitWallSections(
            Transform wallGroupTransform,
            WallSpec spec,
            RoomDefinition definition,
            Material fallbackMat)
        {
            float depth = 0.01f;
            float innerOffset = (spec.Side == RoomWallSide.North || spec.Side == RoomWallSide.East)
                ? -(spec.Thickness * 0.5f + depth * 0.5f)
                : (spec.Thickness * 0.5f + depth * 0.5f);

            for (int i = 0; i < definition.WallSurfaceSections.Count; i++)
            {
                RoomWallSurfaceSectionConfig sec = definition.WallSurfaceSections[i];
                if (sec == null || sec.WallSide != spec.Side || sec.Width <= 0.02f || sec.Height <= 0.02f)
                {
                    continue;
                }

                Vector3 center = spec.RunsAlongX
                    ? new Vector3(sec.HorizontalOffset, sec.VerticalOffset + sec.Height * 0.5f, innerOffset)
                    : new Vector3(innerOffset, sec.VerticalOffset + sec.Height * 0.5f, sec.HorizontalOffset);
                Vector3 size = spec.RunsAlongX
                    ? new Vector3(sec.Width, sec.Height, depth)
                    : new Vector3(depth, sec.Height, sec.Width);

                Mesh secMesh = RRSBoxMeshBuilder.BuildBoxMesh(size, center, $"RRS_WallSection_{sec.SectionName}");
                Material secMat = sec.Material != null ? sec.Material : fallbackMat;
                string safeName = string.IsNullOrWhiteSpace(sec.SectionName) ? $"Section_{i}" : sec.SectionName;
                CreateDetailChildObject(wallGroupTransform, $"{spec.Name}_Section_{safeName}", secMesh, secMat);
            }
        }

        private static void CreateDetailChildObject(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static List<RoomOpening> CollectOpeningsForWall(IReadOnlyList<RoomOpening> allOpenings, RoomWallSide side)
        {
            var result = new List<RoomOpening>();
            if (allOpenings == null)
            {
                return result;
            }

            for (int i = 0; i < allOpenings.Count; i++)
            {
                RoomOpening opening = allOpenings[i];
                if (opening != null && opening.Wall == side)
                {
                    result.Add(opening);
                }
            }

            return result;
        }

        private static void CreateSegmentGameObject(
            Transform parent,
            string objectName,
            Vector3 localPosition,
            WallSegmentRect seg,
            float wallThickness,
            bool runsAlongX,
            RoomDefinition definition,
            string meshName,
            Material material,
            Vector2? uvTiling = null)
        {
            var segGo = new GameObject(objectName);
            segGo.transform.SetParent(parent, false);
            segGo.transform.localPosition = localPosition;
            segGo.transform.localRotation = Quaternion.identity;
            segGo.transform.localScale = Vector3.one;

            Vector3 size = runsAlongX
                ? new Vector3(seg.Width, seg.Height, wallThickness)
                : new Vector3(wallThickness, seg.Height, seg.Width);

            var centerOffset = new Vector3(0f, size.y * 0.5f, 0f);
            Mesh wallMesh = RRSBoxMeshBuilder.BuildBoxMesh(size, centerOffset, meshName);
            if (uvTiling.HasValue)
            {
                RoomWallSurfaceBuilder.ApplyUVTiling(wallMesh, uvTiling.Value);
            }

            var meshFilter = segGo.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = wallMesh;

            var meshRenderer = segGo.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;

            var boxCollider = segGo.AddComponent<BoxCollider>();
            boxCollider.center = centerOffset;
            boxCollider.size = size;

            RRSMeshCraftIntegration.AttachEditableMeshIfEnabled(segGo, definition, wallMesh, RRSMeshCraftSurface.Wall);
        }
    }
}
