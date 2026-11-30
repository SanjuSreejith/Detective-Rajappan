using System;
using UnityEngine;

namespace RajappanRoomStudio
{
    public enum RoomCeilingStyle
    {
        Flat = 0,
        Beam = 1,
        Panel = 2,
        Inset = 3,
        Decorative = 4
    }

    public enum RoomCeilingBeamDirection
    {
        AlongX = 0,
        AlongZ = 1,
        CrossGrid = 2
    }

    [Serializable]
    public sealed class RoomCeilingDesignConfig
    {
        [SerializeField] private RoomCeilingStyle style = RoomCeilingStyle.Flat;
        [SerializeField] private bool overrideHeight;
        [SerializeField] private float ceilingHeight = RoomDefinition.DefaultWallHeight;
        [SerializeField] private float ceilingThickness = 0.10f;
        [SerializeField] private float patternRotationDegrees;

        // Beam style
        [SerializeField] private RoomCeilingBeamDirection beamDirection = RoomCeilingBeamDirection.AlongX;
        [SerializeField] private float beamWidth = 0.18f;
        [SerializeField] private float beamDepth = 0.22f;
        [SerializeField] private float beamSpacing = 1.20f;
        [SerializeField] private Material beamMaterial;
        [SerializeField] private GameObject beamPrefabOverride;

        // Panel style
        [SerializeField] private float panelWidth = 0.80f;
        [SerializeField] private float panelLength = 0.80f;
        [SerializeField] private float panelSpacing = 0.06f;
        [SerializeField] private float panelDepth = 0.03f;
        [SerializeField] private Material panelMaterial;

        // Inset style
        [SerializeField] private float insetWidth = 2.50f;
        [SerializeField] private float insetLength = 2.00f;
        [SerializeField] private float insetDepth = 0.18f;
        [SerializeField] private float borderWidth = 0.50f;
        [SerializeField] private Material insetMaterial;

        // Decorative style
        [SerializeField] private float decorativeBandWidth = 0.16f;
        [SerializeField] private float decorativeDrop = 0.05f;
        [SerializeField] private Material decorativeMaterial;
        [SerializeField] private GameObject decorativePrefabOverride;

        public RoomCeilingStyle Style { get => style; set => style = value; }
        public bool OverrideHeight { get => overrideHeight; set => overrideHeight = value; }
        public float CeilingHeight { get => ceilingHeight; set => ceilingHeight = value; }
        public float CeilingThickness { get => ceilingThickness; set => ceilingThickness = value; }
        public float PatternRotationDegrees { get => patternRotationDegrees; set => patternRotationDegrees = value; }

        public RoomCeilingBeamDirection BeamDirection { get => beamDirection; set => beamDirection = value; }
        public float BeamWidth { get => beamWidth; set => beamWidth = value; }
        public float BeamDepth { get => beamDepth; set => beamDepth = value; }
        public float BeamSpacing { get => beamSpacing; set => beamSpacing = value; }
        public Material BeamMaterial { get => beamMaterial; set => beamMaterial = value; }
        public GameObject BeamPrefabOverride { get => beamPrefabOverride; set => beamPrefabOverride = value; }

        public float PanelWidth { get => panelWidth; set => panelWidth = value; }
        public float PanelLength { get => panelLength; set => panelLength = value; }
        public float PanelSpacing { get => panelSpacing; set => panelSpacing = value; }
        public float PanelDepth { get => panelDepth; set => panelDepth = value; }
        public Material PanelMaterial { get => panelMaterial; set => panelMaterial = value; }

        public float InsetWidth { get => insetWidth; set => insetWidth = value; }
        public float InsetLength { get => insetLength; set => insetLength = value; }
        public float InsetDepth { get => insetDepth; set => insetDepth = value; }
        public float BorderWidth { get => borderWidth; set => borderWidth = value; }
        public Material InsetMaterial { get => insetMaterial; set => insetMaterial = value; }

        public float DecorativeBandWidth { get => decorativeBandWidth; set => decorativeBandWidth = value; }
        public float DecorativeDrop { get => decorativeDrop; set => decorativeDrop = value; }
        public Material DecorativeMaterial { get => decorativeMaterial; set => decorativeMaterial = value; }
        public GameObject DecorativePrefabOverride { get => decorativePrefabOverride; set => decorativePrefabOverride = value; }

        public float ResolveCeilingHeight(RoomDefinition definition)
        {
            if (overrideHeight)
            {
                return ceilingHeight;
            }

            return definition != null ? definition.WallHeight : RoomDefinition.DefaultWallHeight;
        }

        public void Reset(RoomDefinition definition = null)
        {
            style = RoomCeilingStyle.Flat;
            overrideHeight = false;
            ceilingHeight = definition != null ? definition.WallHeight : RoomDefinition.DefaultWallHeight;
            ceilingThickness = 0.10f;
            patternRotationDegrees = 0f;

            beamDirection = RoomCeilingBeamDirection.AlongX;
            beamWidth = 0.18f;
            beamDepth = 0.22f;
            beamSpacing = 1.20f;
            beamMaterial = null;
            beamPrefabOverride = null;

            panelWidth = 0.80f;
            panelLength = 0.80f;
            panelSpacing = 0.06f;
            panelDepth = 0.03f;
            panelMaterial = null;

            insetWidth = 2.50f;
            insetLength = 2.00f;
            insetDepth = 0.18f;
            borderWidth = 0.50f;
            insetMaterial = null;

            decorativeBandWidth = 0.16f;
            decorativeDrop = 0.05f;
            decorativeMaterial = null;
            decorativePrefabOverride = null;
        }
    }
}
