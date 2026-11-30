using UnityEngine;
using UnityEngine.Rendering;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Provides neutral, URP-compatible fallback materials without creating duplicate project assets
    /// or modifying global project graphics settings.
    /// </summary>
    public static class RRSFallbackMaterials
    {
        private static readonly Color NeutralFloorColor = new Color(0.55f, 0.53f, 0.50f, 1f);
        private static readonly Color NeutralWallColor = new Color(0.85f, 0.83f, 0.78f, 1f);
        private static readonly Color NeutralCeilingColor = new Color(0.90f, 0.89f, 0.86f, 1f);

        private static Material cachedNeutralFloorMaterial;
        private static Material cachedNeutralWallMaterial;
        private static Material cachedNeutralCeilingMaterial;

        /// <summary>
        /// Returns <paramref name="assignedMaterial"/> if non-null; otherwise returns the active
        /// render pipeline's default material or a single cached transient neutral floor material.
        /// </summary>
        public static Material ResolveFloorMaterial(Material assignedMaterial, out bool usedFallback)
        {
            return ResolveMaterial(
                assignedMaterial,
                ref cachedNeutralFloorMaterial,
                "RRS_Fallback_Floor_Runtime",
                NeutralFloorColor,
                out usedFallback);
        }

        /// <summary>
        /// Returns <paramref name="assignedMaterial"/> if non-null; otherwise returns the active
        /// render pipeline's default material or a single cached transient neutral wall material.
        /// </summary>
        public static Material ResolveWallMaterial(Material assignedMaterial, out bool usedFallback)
        {
            return ResolveMaterial(
                assignedMaterial,
                ref cachedNeutralWallMaterial,
                "RRS_Fallback_Wall_Runtime",
                NeutralWallColor,
                out usedFallback);
        }

        /// <summary>
        /// Returns <paramref name="assignedMaterial"/> if non-null; otherwise returns the active
        /// render pipeline's default material or a single cached transient neutral ceiling material.
        /// </summary>
        public static Material ResolveCeilingMaterial(Material assignedMaterial, out bool usedFallback)
        {
            return ResolveMaterial(
                assignedMaterial,
                ref cachedNeutralCeilingMaterial,
                "RRS_Fallback_Ceiling_Runtime",
                NeutralCeilingColor,
                out usedFallback);
        }

        /// <summary>
        /// Returns the default URP material when available, or a single cached in-memory neutral floor material.
        /// </summary>
        public static Material GetFloorFallbackMaterial()
        {
            return GetOrCreateFallback(ref cachedNeutralFloorMaterial, "RRS_Fallback_Floor_Runtime", NeutralFloorColor);
        }

        /// <summary>
        /// Returns the default URP material when available, or a single cached in-memory neutral wall material.
        /// </summary>
        public static Material GetWallFallbackMaterial()
        {
            return GetOrCreateFallback(ref cachedNeutralWallMaterial, "RRS_Fallback_Wall_Runtime", NeutralWallColor);
        }

        /// <summary>
        /// Returns the default URP material when available, or a single cached in-memory neutral ceiling material.
        /// </summary>
        public static Material GetCeilingFallbackMaterial()
        {
            return GetOrCreateFallback(ref cachedNeutralCeilingMaterial, "RRS_Fallback_Ceiling_Runtime", NeutralCeilingColor);
        }

        private static Material ResolveMaterial(
            Material assignedMaterial,
            ref Material cachedFallback,
            string fallbackName,
            Color fallbackColor,
            out bool usedFallback)
        {
            if (assignedMaterial != null)
            {
                usedFallback = false;
                return assignedMaterial;
            }

            usedFallback = true;
            return GetOrCreateFallback(ref cachedFallback, fallbackName, fallbackColor);
        }

        private static Material GetOrCreateFallback(ref Material cached, string materialName, Color fallbackColor)
        {
            RenderPipelineAsset pipeline = GraphicsSettings.defaultRenderPipeline;
            if (pipeline != null && pipeline.defaultMaterial != null)
            {
                return pipeline.defaultMaterial;
            }

            if (cached == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Standard")
                    ?? Shader.Find("Sprites/Default");

                cached = new Material(shader)
                {
                    name = materialName,
                    color = fallbackColor,
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            return cached;
        }
    }
}
