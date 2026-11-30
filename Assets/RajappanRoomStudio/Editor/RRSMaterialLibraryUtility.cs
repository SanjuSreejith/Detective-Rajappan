using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    public enum RRSMaterialAssignmentTarget
    {
        GlobalFloor = 0,
        GlobalWall = 1,
        GlobalCeiling = 2,
        WallOverride = 3,
        WallLower = 4,
        WallUpper = 5,
        WallTransitionTrim = 6,
        WallPanels = 7,
        FloorTile = 8,
        FloorGrout = 9,
        Skirting = 10,
        Cornice = 11,
        DecorativeWallTrim = 12,
        CeilingBeam = 13,
        CeilingPanel = 14,
        CeilingInset = 15,
        CeilingDecorative = 16
    }

    /// <summary>
    /// Editor utility for discovering project materials, caching previews, assigning materials
    /// non-destructively with Undo, applying material presets, and validating library references.
    /// </summary>
    public static class RRSMaterialLibraryUtility
    {
        private static readonly Dictionary<int, Texture2D> PreviewCache = new Dictionary<int, Texture2D>();

        public static void ClearPreviewCache()
        {
            PreviewCache.Clear();
        }

        public static Texture2D GetCachedPreview(Material mat)
        {
            if (mat == null)
            {
                return null;
            }

            int id = mat.GetInstanceID();
            if (PreviewCache.TryGetValue(id, out Texture2D cached) && cached != null)
            {
                return cached;
            }

            Texture2D preview = AssetPreview.GetAssetPreview(mat);
            if (preview != null)
            {
                PreviewCache[id] = preview;
                return preview;
            }

            return AssetPreview.GetMiniThumbnail(mat);
        }

        public static int DiscoverProjectMaterials(RRSMaterialLibrary library)
        {
            if (library == null)
            {
                return 0;
            }

            var existing = new HashSet<Material>();
            for (int i = 0; i < library.Entries.Count; i++)
            {
                if (library.Entries[i] != null && library.Entries[i].Material != null)
                {
                    existing.Add(library.Entries[i].Material);
                }
            }

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
            int addedCount = 0;

            Undo.RecordObject(library, "Discover Project Materials");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path) ||
                    path.IndexOf("/Editor/", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || existing.Contains(mat))
                {
                    continue;
                }

                existing.Add(mat);
                library.Entries.Add(new RRSMaterialEntry
                {
                    Material = mat,
                    DisplayName = mat.name,
                    Category = InferCategory(mat.name, path),
                    Tags = string.Empty
                });
                addedCount++;
            }

            if (addedCount > 0)
            {
                EditorUtility.SetDirty(library);
            }

            return addedCount;
        }

        public static string InferCategory(string name, string assetPath)
        {
            string combined = $"{name} {assetPath}".ToLowerInvariant();
            if (combined.Contains("floor") || combined.Contains("tile") || combined.Contains("carpet")) return "Floor";
            if (combined.Contains("wall") || combined.Contains("plaster") || combined.Contains("brick")) return "Wall";
            if (combined.Contains("ceiling") || combined.Contains("roof")) return "Ceiling";
            if (combined.Contains("wood") || combined.Contains("timber") || combined.Contains("teak")) return "Wood";
            if (combined.Contains("metal") || combined.Contains("brass") || combined.Contains("iron") || combined.Contains("steel")) return "Metal";
            if (combined.Contains("glass") || combined.Contains("window")) return "Glass";
            if (combined.Contains("stone") || combined.Contains("marble") || combined.Contains("granite")) return "Stone";
            if (combined.Contains("decor") || combined.Contains("trim") || combined.Contains("gold")) return "Decorative";
            return "Other";
        }

        public static bool AssignMaterial(
            RoomDefinition room,
            RRSMaterialAssignmentTarget target,
            RoomWallSide wallSide,
            Material material,
            out string feedback)
        {
            if (room == null)
            {
                feedback = "No active RoomDefinition loaded.";
                return false;
            }

            Undo.RecordObject(room, $"Assign Material ({target})");

            switch (target)
            {
                case RRSMaterialAssignmentTarget.GlobalFloor:
                    room.FloorMaterial = material;
                    break;
                case RRSMaterialAssignmentTarget.GlobalWall:
                    room.WallMaterial = material;
                    break;
                case RRSMaterialAssignmentTarget.GlobalCeiling:
                    room.CeilingMaterial = material;
                    break;
                case RRSMaterialAssignmentTarget.WallOverride:
                    RoomWallConfig wc = room.GetWallConfig(wallSide);
                    wc.OverrideMaterial = material != null;
                    wc.MaterialOverride = material;
                    break;
                case RRSMaterialAssignmentTarget.WallLower:
                    room.GetWallConfig(wallSide).SurfaceSettings.LowerMaterial = material;
                    break;
                case RRSMaterialAssignmentTarget.WallUpper:
                    room.GetWallConfig(wallSide).SurfaceSettings.UpperMaterial = material;
                    break;
                case RRSMaterialAssignmentTarget.WallTransitionTrim:
                    room.GetWallConfig(wallSide).SurfaceSettings.TrimMaterial = material;
                    break;
                case RRSMaterialAssignmentTarget.WallPanels:
                    room.GetWallConfig(wallSide).SurfaceSettings.PanelMaterial = material;
                    break;
                case RRSMaterialAssignmentTarget.FloorTile:
                    room.FloorSurface.PrimarySurface.TileMaterial = material;
                    break;
                case RRSMaterialAssignmentTarget.FloorGrout:
                    room.FloorSurface.PrimarySurface.GroutMaterial = material;
                    break;
                case RRSMaterialAssignmentTarget.Skirting:
                    room.ArchitecturalDetails.Skirting.Material = material;
                    break;
                case RRSMaterialAssignmentTarget.Cornice:
                    room.ArchitecturalDetails.Cornice.Material = material;
                    break;
                case RRSMaterialAssignmentTarget.DecorativeWallTrim:
                    room.ArchitecturalDetails.WallTrim.Material = material;
                    break;
                case RRSMaterialAssignmentTarget.CeilingBeam:
                    room.CeilingDesign.BeamMaterial = material;
                    break;
                case RRSMaterialAssignmentTarget.CeilingPanel:
                    room.CeilingDesign.PanelMaterial = material;
                    break;
                case RRSMaterialAssignmentTarget.CeilingInset:
                    room.CeilingDesign.InsetMaterial = material;
                    break;
                case RRSMaterialAssignmentTarget.CeilingDecorative:
                    room.CeilingDesign.DecorativeMaterial = material;
                    break;
            }

            EditorUtility.SetDirty(room);
            string matName = material != null ? material.name : "None";
            feedback = $"Assigned '{matName}' to {target}" +
                       (target >= RRSMaterialAssignmentTarget.WallOverride && target <= RRSMaterialAssignmentTarget.WallPanels ? $" ({wallSide})." : ".");
            return true;
        }

        public static bool ApplyMaterialPreset(RoomDefinition room, RRSMaterialPreset preset, out string feedback)
        {
            if (room == null)
            {
                feedback = "No active RoomDefinition loaded.";
                return false;
            }

            if (preset == null)
            {
                feedback = "No material preset selected.";
                return false;
            }

            Undo.RecordObject(room, $"Apply Material Preset ({preset.PresetName})");

            switch (preset.Scope)
            {
                case RRSMaterialPresetScope.EntireRoom:
                    if (preset.FloorMaterial != null) room.FloorMaterial = preset.FloorMaterial;
                    if (preset.WallMaterial != null) room.WallMaterial = preset.WallMaterial;
                    if (preset.CeilingMaterial != null) room.CeilingMaterial = preset.CeilingMaterial;
                    if (preset.DetailMaterial != null)
                    {
                        room.ArchitecturalDetails.Skirting.Material = preset.DetailMaterial;
                        room.ArchitecturalDetails.Cornice.Material = preset.DetailMaterial;
                        room.ArchitecturalDetails.WallTrim.Material = preset.DetailMaterial;
                    }
                    break;
                case RRSMaterialPresetScope.Walls:
                    if (preset.WallMaterial != null) room.WallMaterial = preset.WallMaterial;
                    break;
                case RRSMaterialPresetScope.Floor:
                    if (preset.FloorMaterial != null) room.FloorMaterial = preset.FloorMaterial;
                    break;
                case RRSMaterialPresetScope.Ceiling:
                    if (preset.CeilingMaterial != null) room.CeilingMaterial = preset.CeilingMaterial;
                    break;
                case RRSMaterialPresetScope.Details:
                    if (preset.DetailMaterial != null)
                    {
                        room.ArchitecturalDetails.Skirting.Material = preset.DetailMaterial;
                        room.ArchitecturalDetails.Cornice.Material = preset.DetailMaterial;
                        room.ArchitecturalDetails.WallTrim.Material = preset.DetailMaterial;
                    }
                    break;
            }

            EditorUtility.SetDirty(room);
            feedback = $"Applied material preset '{preset.PresetName}' ({preset.Scope}).";
            return true;
        }

        public static List<RoomValidationIssue> ValidateMaterialLibrary(RRSMaterialLibrary library)
        {
            var issues = new List<RoomValidationIssue>();
            if (library == null)
            {
                return issues;
            }

            for (int i = 0; i < library.Entries.Count; i++)
            {
                RRSMaterialEntry e = library.Entries[i];
                if (e == null || e.Material == null)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        $"Entries[{i}]",
                        $"Material Library entry '{(e != null ? e.DisplayName : "Null")}' has a missing Material reference."));
                }
            }

            for (int i = 0; i < library.Presets.Count; i++)
            {
                RRSMaterialPreset p = library.Presets[i];
                if (p == null) continue;

                bool hasAnyMat = p.FloorMaterial != null || p.WallMaterial != null ||
                                 p.CeilingMaterial != null || p.DetailMaterial != null;
                if (!hasAnyMat)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        $"Presets[{i}]",
                        $"Material Preset '{p.PresetName}' has no Material references assigned."));
                }
            }

            return issues;
        }
    }
}
