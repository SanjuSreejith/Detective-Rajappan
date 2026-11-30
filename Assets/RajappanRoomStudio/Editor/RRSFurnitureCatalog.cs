using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Categories for organizing discovered furniture and interior prefabs.
    /// </summary>
    public enum RRSDecorationPlacementMode
    {
        Floor = 0,
        Wall = 1,
        Ceiling = 2,
        Surface = 3,
        Free = 4
    }

    public enum RRSFurnitureCategory
    {
        All = 0,
        Furniture = 1,
        Seating = 2,
        Tables = 3,
        Beds = 4,
        Storage = 5,
        Lighting = 6,
        Kitchen = 7,
        Decorations = 8,
        Miscellaneous = 9,
        Props = 10,
        WallDecorations = 11
    }

    /// <summary>
    /// Represents a discovered prefab asset in the unified interior catalog.
    /// </summary>
    public sealed class RRSFurnitureCatalogEntry
    {
        public string Guid { get; }
        public string AssetPath { get; }
        public string Name { get; }
        public RRSFurnitureCategory Category { get; }
        public GameObject Prefab { get; }
        public string Tags { get; }
        public RRSDecorationPlacementMode DefaultPlacementMode { get; }
        public Vector3 DefaultScale { get; }

        public RRSFurnitureCatalogEntry(
            string guid,
            string assetPath,
            string name,
            RRSFurnitureCategory category,
            GameObject prefab,
            string tags = "",
            RRSDecorationPlacementMode defaultPlacementMode = RRSDecorationPlacementMode.Floor,
            Vector3? defaultScale = null)
        {
            Guid = guid;
            AssetPath = assetPath;
            Name = name;
            Category = category;
            Prefab = prefab;
            Tags = tags ?? string.Empty;
            DefaultPlacementMode = defaultPlacementMode;
            DefaultScale = defaultScale ?? Vector3.one;
        }
    }

    /// <summary>
    /// Editor-only catalog that discovers, filters, and categorizes furniture-relevant prefabs
    /// via <see cref="AssetDatabase"/> without instantiating prefabs or modifying source assets.
    /// </summary>
    public sealed class RRSFurnitureCatalog
    {
        private static readonly string[] ExcludedPathSegments =
        {
            "/Editor/",
            "/Scripts/",
            "/Materials/",
            "/Scenes/",
            "/TextMesh Pro/",
            "/RealisticRain/",
            "/_Recovery/",
            "/Test/",
            "/Tests/",
            "/Test-Characters/",
            "/DEMO/",
            "/TutorialInfo/",
            "/Dialogue/",
            "/Resources/",
            "/RajappanRoomStudio/"
        };

        private static readonly string[] ExcludedNameTokens =
        {
            "canvas",
            "slider",
            "player",
            "enemy",
            "dialoguemanager",
            "dialougetree",
            "dialoguetree",
            "detectiveboard",
            "textcanvas",
            "vfx_"
        };

        private readonly List<RRSFurnitureCatalogEntry> entries = new List<RRSFurnitureCatalogEntry>();
        private bool hasScanned;

        public IReadOnlyList<RRSFurnitureCatalogEntry> Entries => entries;
        public bool HasScanned => hasScanned;

        public void EnsureScanned()
        {
            if (!hasScanned)
            {
                Refresh();
            }
        }

        public void Refresh()
        {
            entries.Clear();
            hasScanned = true;

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string guid = guids[i];
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(assetPath) || ShouldExcludeAssetPath(assetPath))
                {
                    continue;
                }

                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab == null)
                {
                    continue;
                }

                string prefabName = Path.GetFileNameWithoutExtension(assetPath);
                RRSFurnitureCategory category = CategorizePrefab(assetPath, prefabName);
                RRSDecorationPlacementMode defaultMode = InferPlacementMode(category, prefabName);
                entries.Add(new RRSFurnitureCatalogEntry(guid, assetPath, prefabName, category, prefab, category.ToString(), defaultMode));
            }

            entries.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        }

        public List<RRSFurnitureCatalogEntry> Filter(RRSFurnitureCategory category, string searchQuery)
        {
            var results = new List<RRSFurnitureCatalogEntry>();
            string query = string.IsNullOrWhiteSpace(searchQuery) ? string.Empty : searchQuery.Trim();

            for (int i = 0; i < entries.Count; i++)
            {
                RRSFurnitureCatalogEntry entry = entries[i];
                if (entry == null || entry.Prefab == null)
                {
                    continue;
                }

                if (category != RRSFurnitureCategory.All && entry.Category != category)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(query) &&
                    entry.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    entry.Category.ToString().IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                results.Add(entry);
            }

            return results;
        }

        public static bool ShouldExcludeAssetPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) ||
                !assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string normalized = assetPath.Replace('\\', '/');
            for (int i = 0; i < ExcludedPathSegments.Length; i++)
            {
                if (normalized.IndexOf(ExcludedPathSegments[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            string fileName = Path.GetFileNameWithoutExtension(normalized);
            for (int i = 0; i < ExcludedNameTokens.Length; i++)
            {
                if (fileName.IndexOf(ExcludedNameTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static RRSFurnitureCategory CategorizePrefab(string assetPath, string prefabName)
        {
            string combined = $"{assetPath} {prefabName}";

            if (ContainsAny(combined, "chair", "sofa", "couch", "bench", "stool", "jhoola", "settee"))
                return RRSFurnitureCategory.Seating;
            if (ContainsAny(combined, "table", "desk", "mesha", "stand", "counter"))
                return RRSFurnitureCategory.Tables;
            if (ContainsAny(combined, "bed", "cot", "mattress"))
                return RRSFurnitureCategory.Beds;
            if (ContainsAny(combined, "cabinet", "almirah", "wardrobe", "cupboard", "shelf", "rack", "trunk", "crate", "safe", "chest", "drawer", "pathayam"))
                return RRSFurnitureCategory.Storage;
            if (ContainsAny(combined, "lamp", "light", "lantern", "vilakk", "petrolmax", "candle", "chandelier"))
                return RRSFurnitureCategory.Lighting;
            if (ContainsAny(combined, "stove", "kitchen", "vessel", "pot", "pan", "jar", "ammikall", "kindi", "kooja", "bowl"))
                return RRSFurnitureCategory.Kitchen;
            if (ContainsAny(combined, "painting", "portrait", "wallframe", "wall_frame", "walldecor", "calendar", "mirror"))
                return RRSFurnitureCategory.WallDecorations;
            if (ContainsAny(combined, "decor", "frame", "photo", "statue", "vase", "rug", "curtain"))
                return RRSFurnitureCategory.Decorations;
            if (ContainsAny(combined, "clock", "radio", "book", "notebook", "diary", "ink", "pen", "prop"))
                return RRSFurnitureCategory.Props;
            if (ContainsAny(combined, "/furniture/"))
                return RRSFurnitureCategory.Furniture;

            return RRSFurnitureCategory.Miscellaneous;
        }

        public static RRSDecorationPlacementMode InferPlacementMode(RRSFurnitureCategory category, string prefabName)
        {
            switch (category)
            {
                case RRSFurnitureCategory.WallDecorations:
                    return RRSDecorationPlacementMode.Wall;
                case RRSFurnitureCategory.Props:
                    return RRSDecorationPlacementMode.Surface;
                case RRSFurnitureCategory.Lighting:
                    return ContainsAny(prefabName ?? string.Empty, "ceiling", "hanging", "chandelier", "fan")
                        ? RRSDecorationPlacementMode.Ceiling
                        : RRSDecorationPlacementMode.Surface;
                default:
                    return RRSDecorationPlacementMode.Floor;
            }
        }

        private static bool ContainsAny(string text, params string[] keywords)
        {
            for (int i = 0; i < keywords.Length; i++)
            {
                if (text.IndexOf(keywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
