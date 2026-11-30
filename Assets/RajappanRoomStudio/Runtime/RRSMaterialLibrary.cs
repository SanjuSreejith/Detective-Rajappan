using System;
using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio
{
    public enum RRSMaterialPresetScope
    {
        EntireRoom = 0,
        Walls = 1,
        Floor = 2,
        Ceiling = 3,
        Details = 4
    }

    [Serializable]
    public sealed class RRSMaterialEntry
    {
        [SerializeField] private Material material;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private string category = "Other";
        [SerializeField] private string tags = string.Empty;

        public Material Material { get => material; set => material = value; }
        public string DisplayName { get => displayName; set => displayName = value ?? string.Empty; }
        public string Category { get => category; set => category = string.IsNullOrWhiteSpace(value) ? "Other" : value.Trim(); }
        public string Tags { get => tags; set => tags = value ?? string.Empty; }
    }

    [Serializable]
    public sealed class RRSMaterialPreset
    {
        [SerializeField] private string presetName = "Material Preset";
        [SerializeField] private RRSMaterialPresetScope scope = RRSMaterialPresetScope.EntireRoom;
        [SerializeField] private Material floorMaterial;
        [SerializeField] private Material wallMaterial;
        [SerializeField] private Material ceilingMaterial;
        [SerializeField] private Material detailMaterial;

        public string PresetName { get => presetName; set => presetName = value ?? string.Empty; }
        public RRSMaterialPresetScope Scope { get => scope; set => scope = value; }
        public Material FloorMaterial { get => floorMaterial; set => floorMaterial = value; }
        public Material WallMaterial { get => wallMaterial; set => wallMaterial = value; }
        public Material CeilingMaterial { get => ceilingMaterial; set => ceilingMaterial = value; }
        public Material DetailMaterial { get => detailMaterial; set => detailMaterial = value; }
    }

    /// <summary>
    /// Centralized data-driven Material Library and Material Preset asset for Rajappan Room Studio.
    /// </summary>
    [CreateAssetMenu(fileName = "RRS_MaterialLibrary", menuName = "Rajappan Room Studio/Material Library")]
    public sealed class RRSMaterialLibrary : ScriptableObject
    {
        public static readonly string[] DefaultCategories =
        {
            "Wall", "Floor", "Ceiling", "Wood", "Metal", "Glass", "Stone", "Decorative", "Other"
        };

        [SerializeField] private List<RRSMaterialEntry> entries = new List<RRSMaterialEntry>();
        [SerializeField] private List<RRSMaterialPreset> presets = new List<RRSMaterialPreset>();

        public List<RRSMaterialEntry> Entries => entries ?? (entries = new List<RRSMaterialEntry>());
        public List<RRSMaterialPreset> Presets => presets ?? (presets = new List<RRSMaterialPreset>());

        public void FilterEntries(string searchQuery, string categoryFilter, List<RRSMaterialEntry> results)
        {
            if (results == null) return;
            results.Clear();

            string query = string.IsNullOrWhiteSpace(searchQuery) ? string.Empty : searchQuery.Trim();
            bool hasQuery = query.Length > 0;
            bool filterCategory = !string.IsNullOrWhiteSpace(categoryFilter) &&
                                  !string.Equals(categoryFilter, "All", StringComparison.OrdinalIgnoreCase);

            for (int i = 0; i < Entries.Count; i++)
            {
                RRSMaterialEntry entry = Entries[i];
                if (entry == null) continue;

                if (filterCategory && !string.Equals(entry.Category, categoryFilter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (hasQuery)
                {
                    bool matchesName = entry.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchesTags = entry.Tags.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchesCat = entry.Category.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchesName && !matchesTags && !matchesCat)
                    {
                        continue;
                    }
                }

                results.Add(entry);
            }
        }
    }
}
