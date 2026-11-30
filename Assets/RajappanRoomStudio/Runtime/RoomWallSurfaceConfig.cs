using System;
using UnityEngine;

namespace RajappanRoomStudio
{
    public enum RoomWallFinishMode
    {
        StandardPainted = 0,
        TexturedWallpaper = 1,
        TwoTone = 2,
        Paneled = 3
    }

    public enum RoomWallPanelStyle
    {
        Rectangular = 0,
        Vertical = 1,
        Horizontal = 2,
        Decorative = 3
    }

    [Serializable]
    public sealed class RoomWallSurfaceSettings
    {
        [SerializeField] private RoomWallFinishMode finishMode = RoomWallFinishMode.StandardPainted;
        [SerializeField] private Vector2 textureTiling = Vector2.one;
        [SerializeField] private Material surfaceMaterialOverride;

        // Two-Tone
        [SerializeField] private float splitHeight = 1.10f;
        [SerializeField] private Material lowerMaterial;
        [SerializeField] private Material upperMaterial;
        [SerializeField] private bool addTransitionTrim = true;
        [SerializeField] private float trimHeight = 0.05f;
        [SerializeField] private float trimDepth = 0.025f;
        [SerializeField] private Material trimMaterial;

        // Paneling
        [SerializeField] private RoomWallPanelStyle panelStyle = RoomWallPanelStyle.Rectangular;
        [SerializeField] private float panelWidth = 0.65f;
        [SerializeField] private float panelHeight = 0.90f;
        [SerializeField] private float panelSpacing = 0.08f;
        [SerializeField] private float panelDepth = 0.02f;
        [SerializeField] private float startOffset = 0.25f;
        [SerializeField] private float endOffset = 0.25f;
        [SerializeField] private float baseHeight = 0.15f;
        [SerializeField] private Material panelMaterial;

        [SerializeField] private GameObject surfacePrefabOverride;

        public RoomWallFinishMode FinishMode { get => finishMode; set => finishMode = value; }
        public Vector2 TextureTiling { get => textureTiling; set => textureTiling = value; }
        public Material SurfaceMaterialOverride { get => surfaceMaterialOverride; set => surfaceMaterialOverride = value; }

        public float SplitHeight { get => splitHeight; set => splitHeight = value; }
        public Material LowerMaterial { get => lowerMaterial; set => lowerMaterial = value; }
        public Material UpperMaterial { get => upperMaterial; set => upperMaterial = value; }
        public bool AddTransitionTrim { get => addTransitionTrim; set => addTransitionTrim = value; }
        public float TrimHeight { get => trimHeight; set => trimHeight = value; }
        public float TrimDepth { get => trimDepth; set => trimDepth = value; }
        public Material TrimMaterial { get => trimMaterial; set => trimMaterial = value; }

        public RoomWallPanelStyle PanelStyle { get => panelStyle; set => panelStyle = value; }
        public float PanelWidth { get => panelWidth; set => panelWidth = value; }
        public float PanelHeight { get => panelHeight; set => panelHeight = value; }
        public float PanelSpacing { get => panelSpacing; set => panelSpacing = value; }
        public float PanelDepth { get => panelDepth; set => panelDepth = value; }
        public float StartOffset { get => startOffset; set => startOffset = value; }
        public float EndOffset { get => endOffset; set => endOffset = value; }
        public float BaseHeight { get => baseHeight; set => baseHeight = value; }
        public Material PanelMaterial { get => panelMaterial; set => panelMaterial = value; }

        public GameObject SurfacePrefabOverride { get => surfacePrefabOverride; set => surfacePrefabOverride = value; }

        public void Reset()
        {
            finishMode = RoomWallFinishMode.StandardPainted;
            textureTiling = Vector2.one;
            surfaceMaterialOverride = null;
            splitHeight = 1.10f;
            lowerMaterial = null;
            upperMaterial = null;
            addTransitionTrim = true;
            trimHeight = 0.05f;
            trimDepth = 0.025f;
            trimMaterial = null;
            panelStyle = RoomWallPanelStyle.Rectangular;
            panelWidth = 0.65f;
            panelHeight = 0.90f;
            panelSpacing = 0.08f;
            panelDepth = 0.02f;
            startOffset = 0.25f;
            endOffset = 0.25f;
            baseHeight = 0.15f;
            panelMaterial = null;
            surfacePrefabOverride = null;
        }
    }

    [Serializable]
    public sealed class RoomWallSurfaceSectionConfig
    {
        [SerializeField] private string sectionId = string.Empty;
        [SerializeField] private string sectionName = "Feature Section";
        [SerializeField] private RoomWallSide wallSide = RoomWallSide.North;
        [SerializeField] private float horizontalOffset;
        [SerializeField] private float width = 1.60f;
        [SerializeField] private float height = 1.80f;
        [SerializeField] private float verticalOffset = 0.20f;
        [SerializeField] private Material material;
        [SerializeField] private bool addPanelBorder;
        [SerializeField] private RoomWallPanelStyle panelStyle = RoomWallPanelStyle.Rectangular;

        public RoomWallSurfaceSectionConfig()
        {
            sectionId = Guid.NewGuid().ToString("N");
        }

        public string SectionId { get => sectionId; set => sectionId = value ?? string.Empty; }
        public string SectionName { get => sectionName; set => sectionName = value ?? string.Empty; }
        public RoomWallSide WallSide { get => wallSide; set => wallSide = value; }
        public float HorizontalOffset { get => horizontalOffset; set => horizontalOffset = value; }
        public float Width { get => width; set => width = value; }
        public float Height { get => height; set => height = value; }
        public float VerticalOffset { get => verticalOffset; set => verticalOffset = value; }
        public Material Material { get => material; set => material = value; }
        public bool AddPanelBorder { get => addPanelBorder; set => addPanelBorder = value; }
        public RoomWallPanelStyle PanelStyle { get => panelStyle; set => panelStyle = value; }
    }
}
