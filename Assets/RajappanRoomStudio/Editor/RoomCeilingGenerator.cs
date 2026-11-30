using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Outcome returned by <see cref="RoomCeilingGenerator"/>.
    /// </summary>
    public readonly struct CeilingGenerationResult
    {
        public bool Success { get; }
        public bool Generated { get; }
        public bool RemovedExisting { get; }
        public bool ReplacedExisting { get; }
        public bool UsedFallbackMaterial { get; }
        public GameObject CeilingObject { get; }
        public string Message { get; }

        public CeilingGenerationResult(
            bool success,
            bool generated,
            bool removedExisting,
            bool replacedExisting,
            bool usedFallbackMaterial,
            GameObject ceilingObject,
            string message)
        {
            Success = success;
            Generated = generated;
            RemovedExisting = removedExisting;
            ReplacedExisting = replacedExisting;
            UsedFallbackMaterial = usedFallbackMaterial;
            CeilingObject = ceilingObject;
            Message = message;
        }
    }

    /// <summary>
    /// Generates, regenerates, or safely removes the room ceiling inside an existing <see cref="RRSRoomRoot"/>.
    /// Ceiling bottom surface sits at local <c>Y = WallHeight</c>, spanning the exterior perimeter
    /// (<c>Width + 2 * WallThickness</c> by <c>Length + 2 * WallThickness</c>) to cap all four walls cleanly.
    /// </summary>
    public static class RoomCeilingGenerator
    {
        public const string GeneratedCeilingContainerName = "_Generated_Ceiling";
        public const string CeilingObjectName = "Ceiling";
        public const float DefaultCeilingThickness = 0.1f;

        /// <summary>
        /// Generates, updates, or removes the ceiling for <paramref name="definition"/> in the active scene.
        /// </summary>
        public static CeilingGenerationResult GenerateCeiling(RoomDefinition definition)
        {
            return GenerateCeiling(definition, SceneManager.GetActiveScene());
        }

        /// <summary>
        /// Generates, updates, or removes the ceiling for <paramref name="definition"/> in <paramref name="targetScene"/>.
        /// </summary>
        public static CeilingGenerationResult GenerateCeiling(RoomDefinition definition, Scene targetScene)
        {
            if (!RRSGenerationUtility.TryResolveGenerationContext(
                    definition,
                    targetScene,
                    "generate ceiling",
                    out RRSRoomRoot roomRoot,
                    out _,
                    out string error))
            {
                return new CeilingGenerationResult(false, false, false, false, false, null, error);
            }

            return GenerateCeiling(roomRoot);
        }

        /// <summary>
        /// Generates, updates, or removes the ceiling inside <paramref name="roomRoot"/>.
        /// </summary>
        public static CeilingGenerationResult GenerateCeiling(RRSRoomRoot roomRoot)
        {
            return GenerateCeilingInternal(roomRoot, manageUndoGroup: true);
        }

        internal static CeilingGenerationResult GenerateCeilingInternal(RRSRoomRoot roomRoot, bool manageUndoGroup)
        {
            if (!RRSGenerationUtility.TryResolveGenerationContext(
                    roomRoot,
                    "generate ceiling",
                    out RoomDefinition definition,
                    out Transform generatedStructure,
                    out string error))
            {
                return new CeilingGenerationResult(false, false, false, false, false, null, error);
            }

            int undoGroup = 0;
            if (manageUndoGroup)
            {
                Undo.IncrementCurrentGroup();
                undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName($"Generate RRS Ceiling ({definition.RoomName})");
            }

            bool hadExisting = RRSGenerationUtility.RemoveExistingChildContainers(
                generatedStructure,
                GeneratedCeilingContainerName);

            if (!definition.GenerateCeiling)
            {
                if (manageUndoGroup)
                {
                    Undo.CollapseUndoOperations(undoGroup);
                }

                if (hadExisting)
                {
                    EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
                }

                string disabledMsg = hadExisting
                    ? "Ceiling disabled; removed previously generated ceiling."
                    : "Ceiling generation is disabled on RoomDefinition.";

                return new CeilingGenerationResult(
                    true,
                    false,
                    hadExisting,
                    false,
                    false,
                    null,
                    disabledMsg);
            }

            var ceilingContainer = new GameObject(GeneratedCeilingContainerName);
            ceilingContainer.transform.SetParent(generatedStructure, false);
            RRSGenerationUtility.ResetLocalTransform(ceilingContainer.transform);

            RoomCeilingDesignConfig design = definition.CeilingDesign;
            float resolvedHeight = design.ResolveCeilingHeight(definition);
            float resolvedThickness = Mathf.Max(0.02f, design.CeilingThickness);

            var ceilingGo = new GameObject(CeilingObjectName);
            ceilingGo.transform.SetParent(ceilingContainer.transform, false);
            ceilingGo.transform.localPosition = new Vector3(0f, resolvedHeight, 0f);
            ceilingGo.transform.localRotation = Quaternion.identity;
            ceilingGo.transform.localScale = Vector3.one;

            float spanX = definition.Width + 2f * definition.WallThickness;
            float spanZ = definition.Length + 2f * definition.WallThickness;
            var size = new Vector3(spanX, resolvedThickness, spanZ);
            var centerOffset = new Vector3(0f, resolvedThickness * 0.5f, 0f);

            Mesh ceilingMesh = RRSBoxMeshBuilder.BuildBoxMesh(
                size,
                centerOffset,
                $"RRS_Ceiling_{definition.RoomName}");

            var meshFilter = ceilingGo.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = ceilingMesh;

            Material resolvedMaterial = RRSFallbackMaterials.ResolveCeilingMaterial(
                definition.CeilingMaterial,
                out bool usedFallback);

            var meshRenderer = ceilingGo.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = resolvedMaterial;

            var boxCollider = ceilingGo.AddComponent<BoxCollider>();
            boxCollider.center = centerOffset;
            boxCollider.size = size;

            RRSMeshCraftIntegration.AttachEditableMeshIfEnabled(ceilingGo, definition, ceilingMesh, RRSMeshCraftSurface.Box);

            // Phase 6F: Style-specific ceiling details
            GenerateCeilingStyleExtras(ceilingContainer.transform, ceilingGo.transform, definition, design, resolvedHeight, resolvedMaterial);

            Undo.RegisterCreatedObjectUndo(ceilingContainer, $"Generate RRS Ceiling ({definition.RoomName})");
            if (manageUndoGroup)
            {
                Undo.CollapseUndoOperations(undoGroup);
            }

            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            string fallbackNote = usedFallback
                ? " (no Ceiling Material assigned; used neutral fallback material)"
                : string.Empty;
            string styleNote = design.Style == RoomCeilingStyle.Flat ? string.Empty : $", style {design.Style}";
            string verb = hadExisting ? "Regenerated" : "Generated";

            return new CeilingGenerationResult(
                true,
                true,
                false,
                hadExisting,
                usedFallback,
                ceilingGo,
                $"{verb} ceiling ({spanX:0.##}m x {spanZ:0.##}m at Y = {resolvedHeight:0.##}m{styleNote}){fallbackNote}.");
        }

        private static void GenerateCeilingStyleExtras(
            Transform ceilingContainer,
            Transform ceilingBaseTransform,
            RoomDefinition definition,
            RoomCeilingDesignConfig design,
            float resolvedHeight,
            Material baseMaterial)
        {
            if (design.Style == RoomCeilingStyle.Flat)
            {
                return;
            }

            Quaternion patternRot = Quaternion.Euler(0f, design.PatternRotationDegrees, 0f);

            switch (design.Style)
            {
                case RoomCeilingStyle.Beam:
                {
                    Material beamMat = RRSFallbackMaterials.ResolveCeilingMaterial(
                        design.BeamMaterial != null ? design.BeamMaterial : definition.CeilingMaterial,
                        out _);
                    if (design.BeamPrefabOverride != null)
                    {
                        GameObject inst = PrefabUtility.InstantiatePrefab(design.BeamPrefabOverride) as GameObject
                                          ?? Object.Instantiate(design.BeamPrefabOverride);
                        inst.name = "Ceiling_Beams";
                        inst.transform.SetParent(ceilingContainer, false);
                        inst.transform.localPosition = new Vector3(0f, resolvedHeight, 0f);
                        inst.transform.localRotation = patternRot;
                    }
                    else
                    {
                        Mesh beamMesh = RoomCeilingDesignMeshBuilder.BuildBeamCeilingMesh(
                            definition.Width,
                            definition.Length,
                            design,
                            $"RRS_CeilingBeams_{definition.RoomName}");
                        CreateDetailChild(ceilingContainer, "Ceiling_Beams", new Vector3(0f, resolvedHeight, 0f), patternRot, beamMesh, beamMat);
                    }
                    break;
                }

                case RoomCeilingStyle.Panel:
                {
                    Material panelMat = RRSFallbackMaterials.ResolveCeilingMaterial(
                        design.PanelMaterial != null ? design.PanelMaterial : definition.CeilingMaterial,
                        out _);
                    Mesh panelMesh = RoomCeilingDesignMeshBuilder.BuildPanelCeilingMesh(
                        definition.Width,
                        definition.Length,
                        design,
                        $"RRS_CeilingPanels_{definition.RoomName}");
                    CreateDetailChild(ceilingContainer, "Ceiling_Panels", new Vector3(0f, resolvedHeight, 0f), patternRot, panelMesh, panelMat);
                    break;
                }

                case RoomCeilingStyle.Inset:
                {
                    Mesh borderMesh = RoomCeilingDesignMeshBuilder.BuildInsetBorderMesh(
                        definition.Width,
                        definition.Length,
                        design,
                        $"RRS_CeilingInsetBorder_{definition.RoomName}");
                    CreateDetailChild(ceilingContainer, "Ceiling_InsetBorder", new Vector3(0f, resolvedHeight, 0f), Quaternion.identity, borderMesh, baseMaterial);

                    if (design.InsetMaterial != null)
                    {
                        float iw = Mathf.Clamp(design.InsetWidth, 0.2f, Mathf.Max(0.2f, definition.Width - 0.1f));
                        float il = Mathf.Clamp(design.InsetLength, 0.2f, Mathf.Max(0.2f, definition.Length - 0.1f));
                        Mesh insetMesh = RRSBoxMeshBuilder.BuildBoxMesh(
                            new Vector3(iw, 0.01f, il),
                            new Vector3(0f, -0.005f, 0f),
                            $"RRS_CeilingInset_{definition.RoomName}");
                        CreateDetailChild(ceilingContainer, "Ceiling_Inset", new Vector3(0f, resolvedHeight, 0f), Quaternion.identity, insetMesh, design.InsetMaterial);
                    }
                    break;
                }

                case RoomCeilingStyle.Decorative:
                {
                    Material decMat = RRSFallbackMaterials.ResolveCeilingMaterial(
                        design.DecorativeMaterial != null ? design.DecorativeMaterial : definition.CeilingMaterial,
                        out _);
                    if (design.DecorativePrefabOverride != null)
                    {
                        GameObject inst = PrefabUtility.InstantiatePrefab(design.DecorativePrefabOverride) as GameObject
                                          ?? Object.Instantiate(design.DecorativePrefabOverride);
                        inst.name = "Ceiling_Decorative";
                        inst.transform.SetParent(ceilingContainer, false);
                        inst.transform.localPosition = new Vector3(0f, resolvedHeight, 0f);
                        inst.transform.localRotation = patternRot;
                    }
                    else
                    {
                        Mesh decMesh = RoomCeilingDesignMeshBuilder.BuildDecorativeBorderMesh(
                            definition.Width,
                            definition.Length,
                            design,
                            $"RRS_CeilingDecorative_{definition.RoomName}");
                        CreateDetailChild(ceilingContainer, "Ceiling_Decorative", new Vector3(0f, resolvedHeight, 0f), patternRot, decMesh, decMat);
                    }
                    break;
                }
            }
        }

        private static void CreateDetailChild(
            Transform parent,
            string name,
            Vector3 localPos,
            Quaternion localRot,
            Mesh mesh,
            Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = Vector3.one;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
