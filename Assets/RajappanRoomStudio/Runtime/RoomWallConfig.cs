using System;
using UnityEngine;

namespace RajappanRoomStudio
{
    /// <summary>
    /// Per-wall configuration and optional overrides for a single perimeter wall of a <see cref="RoomDefinition"/>.
    /// When an override flag is false, the wall inherits the corresponding global setting from <see cref="RoomDefinition"/>.
    /// </summary>
    [Serializable]
    public sealed class RoomWallConfig
    {
        [SerializeField] private RoomWallSide wallSide = RoomWallSide.North;
        [SerializeField] private bool enabled = true;
        [SerializeField] private string wallName = string.Empty;

        [SerializeField] private bool overrideHeight;
        [SerializeField] private float heightOverride = RoomDefinition.DefaultWallHeight;

        [SerializeField] private bool overrideThickness;
        [SerializeField] private float thicknessOverride = RoomDefinition.DefaultWallThickness;

        [SerializeField] private bool overrideMaterial;
        [SerializeField] private Material materialOverride;

        [SerializeField] private RoomWallSurfaceSettings surfaceSettings = new RoomWallSurfaceSettings();

        public RoomWallConfig()
        {
        }

        public RoomWallConfig(RoomWallSide side)
        {
            wallSide = side;
            enabled = true;
        }

        public RoomWallSide WallSide
        {
            get => wallSide;
            set => wallSide = value;
        }

        public bool Enabled
        {
            get => enabled;
            set => enabled = value;
        }

        public string WallName
        {
            get => wallName;
            set => wallName = value ?? string.Empty;
        }

        public bool OverrideHeight
        {
            get => overrideHeight;
            set => overrideHeight = value;
        }

        public float HeightOverride
        {
            get => heightOverride;
            set => heightOverride = value;
        }

        public bool OverrideThickness
        {
            get => overrideThickness;
            set => overrideThickness = value;
        }

        public float ThicknessOverride
        {
            get => thicknessOverride;
            set => thicknessOverride = value;
        }

        public bool OverrideMaterial
        {
            get => overrideMaterial;
            set => overrideMaterial = value;
        }

        public Material MaterialOverride
        {
            get => materialOverride;
            set => materialOverride = value;
        }

        public RoomWallSurfaceSettings SurfaceSettings
        {
            get => surfaceSettings ?? (surfaceSettings = new RoomWallSurfaceSettings());
            set => surfaceSettings = value ?? new RoomWallSurfaceSettings();
        }

        public bool HasAnyOverride => !enabled || overrideHeight || overrideThickness || overrideMaterial || !string.IsNullOrWhiteSpace(wallName);

        public float ResolveHeight(RoomDefinition definition)
        {
            if (overrideHeight)
            {
                return heightOverride;
            }

            return definition != null ? definition.WallHeight : RoomDefinition.DefaultWallHeight;
        }

        public float ResolveThickness(RoomDefinition definition)
        {
            if (overrideThickness)
            {
                return thicknessOverride;
            }

            return definition != null ? definition.WallThickness : RoomDefinition.DefaultWallThickness;
        }

        public Material ResolveMaterial(RoomDefinition definition)
        {
            if (overrideMaterial)
            {
                return materialOverride;
            }

            return definition != null ? definition.WallMaterial : null;
        }

        public void ResetToDefaults(RoomDefinition definition = null)
        {
            enabled = true;
            wallName = string.Empty;
            overrideHeight = false;
            heightOverride = definition != null ? definition.WallHeight : RoomDefinition.DefaultWallHeight;
            overrideThickness = false;
            thicknessOverride = definition != null ? definition.WallThickness : RoomDefinition.DefaultWallThickness;
            overrideMaterial = false;
            materialOverride = null;
        }
    }
}
