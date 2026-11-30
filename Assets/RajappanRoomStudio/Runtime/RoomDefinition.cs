using System;
using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio
{
    /// <summary>
    /// Source-of-truth data asset describing a single room's identity, dimensions, and structural materials.
    /// Kept independent of generated scene GameObjects so room structure can be regenerated safely.
    /// </summary>
    [CreateAssetMenu(fileName = "NewRoomDefinition", menuName = "Rajappan Room Studio/Room Definition")]
    public class RoomDefinition : ScriptableObject
    {
        public const float DefaultWidth = 5.0f;
        public const float DefaultLength = 4.0f;
        public const float DefaultWallHeight = 3.0f;
        public const float DefaultWallThickness = 0.2f;
        public const float DefaultFloorThickness = 0.1f;

        [Header("Identity")]
        [SerializeField] private string roomId = string.Empty;
        [SerializeField] private string roomName = "New Room";
        [SerializeField] private RoomType roomType = RoomType.Bedroom;

        [Header("Dimensions (Meters)")]
        [SerializeField] private float width = DefaultWidth;
        [SerializeField] private float length = DefaultLength;
        [SerializeField] private float wallHeight = DefaultWallHeight;
        [SerializeField] private float wallThickness = DefaultWallThickness;
        [SerializeField] private float floorThickness = DefaultFloorThickness;

        [Header("Structure & Materials")]
        [SerializeField] private bool generateCeiling = true;
        [SerializeField] private bool generateAsMeshCraftObjects;
        [SerializeField] private Material floorMaterial;
        [SerializeField] private Material wallMaterial;
        [SerializeField] private Material ceilingMaterial;

        [Header("Openings")]
        [SerializeField] private List<RoomOpening> openings = new List<RoomOpening>();

        [Header("Per-Wall Configuration")]
        [SerializeField] private List<RoomWallConfig> wallConfigs = new List<RoomWallConfig>();

        [Header("Architectural Details")]
        [SerializeField] private RoomArchitecturalDetailsConfig architecturalDetails = new RoomArchitecturalDetailsConfig();

        [Header("Floor Surface")]
        [SerializeField] private RoomFloorConfig floorSurface = new RoomFloorConfig();

        [Header("Ceiling Design")]
        [SerializeField] private RoomCeilingDesignConfig ceilingDesign = new RoomCeilingDesignConfig();

        [Header("Wall Surface Sections")]
        [SerializeField] private List<RoomWallSurfaceSectionConfig> wallSurfaceSections = new List<RoomWallSurfaceSectionConfig>();

        [Header("Lighting")]
        [SerializeField] private RoomLightingConfig lighting = new RoomLightingConfig();

        public string RoomId
        {
            get => roomId;
            set => roomId = value ?? string.Empty;
        }

        public string RoomName
        {
            get => roomName;
            set => roomName = value ?? string.Empty;
        }

        public RoomType RoomType
        {
            get => roomType;
            set => roomType = value;
        }

        public float Width
        {
            get => width;
            set => width = value;
        }

        public float Length
        {
            get => length;
            set => length = value;
        }

        public float WallHeight
        {
            get => wallHeight;
            set => wallHeight = value;
        }

        public float WallThickness
        {
            get => wallThickness;
            set => wallThickness = value;
        }

        public float FloorThickness
        {
            get => floorThickness;
            set => floorThickness = value;
        }

        public bool GenerateCeiling
        {
            get => generateCeiling;
            set => generateCeiling = value;
        }

        public bool GenerateAsMeshCraftObjects
        {
            get => generateAsMeshCraftObjects;
            set => generateAsMeshCraftObjects = value;
        }

        public Material FloorMaterial
        {
            get => floorMaterial;
            set => floorMaterial = value;
        }

        public Material WallMaterial
        {
            get => wallMaterial;
            set => wallMaterial = value;
        }

        public Material CeilingMaterial
        {
            get => ceilingMaterial;
            set => ceilingMaterial = value;
        }

        public List<RoomOpening> Openings => openings;
        public List<RoomWallConfig> WallConfigs => wallConfigs;
        public RoomArchitecturalDetailsConfig ArchitecturalDetails => architecturalDetails ?? (architecturalDetails = new RoomArchitecturalDetailsConfig());
        public RoomFloorConfig FloorSurface => floorSurface ?? (floorSurface = new RoomFloorConfig());
        public RoomCeilingDesignConfig CeilingDesign => ceilingDesign ?? (ceilingDesign = new RoomCeilingDesignConfig());
        public List<RoomWallSurfaceSectionConfig> WallSurfaceSections => wallSurfaceSections ?? (wallSurfaceSections = new List<RoomWallSurfaceSectionConfig>());
        public RoomLightingConfig Lighting => lighting ?? (lighting = new RoomLightingConfig());

        public bool TryGetWallConfig(RoomWallSide side, out RoomWallConfig config)
        {
            if (wallConfigs != null)
            {
                for (int i = 0; i < wallConfigs.Count; i++)
                {
                    if (wallConfigs[i] != null && wallConfigs[i].WallSide == side)
                    {
                        config = wallConfigs[i];
                        return true;
                    }
                }
            }

            config = null;
            return false;
        }

        public RoomWallConfig GetWallConfig(RoomWallSide side)
        {
            if (wallConfigs == null)
            {
                wallConfigs = new List<RoomWallConfig>();
            }

            if (TryGetWallConfig(side, out RoomWallConfig existing))
            {
                return existing;
            }

            var created = new RoomWallConfig(side)
            {
                HeightOverride = wallHeight,
                ThicknessOverride = wallThickness
            };
            wallConfigs.Add(created);
            return created;
        }

        public bool GetResolvedWallEnabled(RoomWallSide side)
        {
            return !TryGetWallConfig(side, out RoomWallConfig cfg) || cfg.Enabled;
        }

        public float GetResolvedWallHeight(RoomWallSide side)
        {
            return TryGetWallConfig(side, out RoomWallConfig cfg) ? cfg.ResolveHeight(this) : wallHeight;
        }

        public float GetResolvedWallThickness(RoomWallSide side)
        {
            return TryGetWallConfig(side, out RoomWallConfig cfg) ? cfg.ResolveThickness(this) : wallThickness;
        }

        public Material GetResolvedWallMaterial(RoomWallSide side)
        {
            return TryGetWallConfig(side, out RoomWallConfig cfg) ? cfg.ResolveMaterial(this) : wallMaterial;
        }

        private void OnEnable()
        {
            EnsureRoomId();
            if (openings == null)
            {
                openings = new List<RoomOpening>();
            }

            if (wallConfigs == null)
            {
                wallConfigs = new List<RoomWallConfig>();
            }
        }

        private void Reset()
        {
            roomId = GenerateNewId();
            roomName = "New Room";
            roomType = RoomType.Bedroom;
            width = DefaultWidth;
            length = DefaultLength;
            wallHeight = DefaultWallHeight;
            wallThickness = DefaultWallThickness;
            floorThickness = DefaultFloorThickness;
            generateCeiling = true;
            generateAsMeshCraftObjects = false;
            if (openings == null)
            {
                openings = new List<RoomOpening>();
            }

            if (wallConfigs == null)
            {
                wallConfigs = new List<RoomWallConfig>();
            }
            else
            {
                openings.Clear();
            }

            if (wallConfigs == null)
            {
                wallConfigs = new List<RoomWallConfig>();
            }
            else
            {
                wallConfigs.Clear();
            }
        }

        /// <summary>
        /// Assigns a new unique room identifier if the current one is empty or whitespace.
        /// </summary>
        public void EnsureRoomId()
        {
            if (string.IsNullOrWhiteSpace(roomId))
            {
                roomId = GenerateNewId();
            }
        }

        private static string GenerateNewId()
        {
            return Guid.NewGuid().ToString("N");
        }
    }
}
