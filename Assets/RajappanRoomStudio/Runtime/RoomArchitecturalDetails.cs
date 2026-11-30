using System;
using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio
{
    [Flags]
    public enum RoomWallMask
    {
        None = 0,
        North = 1 << 0,
        South = 1 << 1,
        East = 1 << 2,
        West = 1 << 3,
        All = North | South | East | West
    }

    public enum RoomTrimProfileType
    {
        Flat = 0,
        Stepped = 1,
        Beveled = 2
    }

    public enum RoomPillarShape
    {
        Rectangular = 0,
        Square = 1,
        Cylindrical = 2
    }

    [Serializable]
    public sealed class RoomSkirtingConfig
    {
        [SerializeField] private bool enabled;
        [SerializeField] private float height = 0.12f;
        [SerializeField] private float thickness = 0.025f;
        [SerializeField] private float wallOffset;
        [SerializeField] private RoomWallMask walls = RoomWallMask.All;
        [SerializeField] private Material material;
        [SerializeField] private GameObject prefabOverride;

        public bool Enabled { get => enabled; set => enabled = value; }
        public float Height { get => height; set => height = value; }
        public float Thickness { get => thickness; set => thickness = value; }
        public float WallOffset { get => wallOffset; set => wallOffset = value; }
        public RoomWallMask Walls { get => walls; set => walls = value; }
        public Material Material { get => material; set => material = value; }
        public GameObject PrefabOverride { get => prefabOverride; set => prefabOverride = value; }

        public void Reset()
        {
            enabled = false;
            height = 0.12f;
            thickness = 0.025f;
            wallOffset = 0f;
            walls = RoomWallMask.All;
            material = null;
            prefabOverride = null;
        }
    }

    [Serializable]
    public sealed class RoomCorniceConfig
    {
        [SerializeField] private bool enabled;
        [SerializeField] private float height = 0.12f;
        [SerializeField] private float depth = 0.08f;
        [SerializeField] private RoomTrimProfileType profile = RoomTrimProfileType.Stepped;
        [SerializeField] private RoomWallMask walls = RoomWallMask.All;
        [SerializeField] private Material material;
        [SerializeField] private GameObject prefabOverride;

        public bool Enabled { get => enabled; set => enabled = value; }
        public float Height { get => height; set => height = value; }
        public float Depth { get => depth; set => depth = value; }
        public RoomTrimProfileType Profile { get => profile; set => profile = value; }
        public RoomWallMask Walls { get => walls; set => walls = value; }
        public Material Material { get => material; set => material = value; }
        public GameObject PrefabOverride { get => prefabOverride; set => prefabOverride = value; }

        public void Reset()
        {
            enabled = false;
            height = 0.12f;
            depth = 0.08f;
            profile = RoomTrimProfileType.Stepped;
            walls = RoomWallMask.All;
            material = null;
            prefabOverride = null;
        }
    }

    [Serializable]
    public sealed class RoomWallTrimConfig
    {
        [SerializeField] private bool enabled;
        [SerializeField] private float heightFromFloor = 1.05f;
        [SerializeField] private float bandHeight = 0.06f;
        [SerializeField] private float thickness = 0.025f;
        [SerializeField] private RoomTrimProfileType profile = RoomTrimProfileType.Flat;
        [SerializeField] private RoomWallMask walls = RoomWallMask.All;
        [SerializeField] private Material material;
        [SerializeField] private GameObject prefabOverride;

        public bool Enabled { get => enabled; set => enabled = value; }
        public float HeightFromFloor { get => heightFromFloor; set => heightFromFloor = value; }
        public float BandHeight { get => bandHeight; set => bandHeight = value; }
        public float Thickness { get => thickness; set => thickness = value; }
        public RoomTrimProfileType Profile { get => profile; set => profile = value; }
        public RoomWallMask Walls { get => walls; set => walls = value; }
        public Material Material { get => material; set => material = value; }
        public GameObject PrefabOverride { get => prefabOverride; set => prefabOverride = value; }

        public void Reset()
        {
            enabled = false;
            heightFromFloor = 1.05f;
            bandHeight = 0.06f;
            thickness = 0.025f;
            profile = RoomTrimProfileType.Flat;
            walls = RoomWallMask.All;
            material = null;
            prefabOverride = null;
        }
    }

    [Serializable]
    public sealed class RoomPillarConfig
    {
        [SerializeField] private string pillarId = string.Empty;
        [SerializeField] private string pillarName = "Pillar";
        [SerializeField] private RoomPillarShape shape = RoomPillarShape.Square;
        [SerializeField] private Vector3 localPosition;
        [SerializeField] private float width = 0.35f;
        [SerializeField] private float depth = 0.35f;
        [SerializeField] private float height = 3.0f;
        [SerializeField] private float yawDegrees;
        [SerializeField] private Material material;
        [SerializeField] private GameObject prefabOverride;

        public RoomPillarConfig()
        {
            pillarId = Guid.NewGuid().ToString("N");
        }

        public string PillarId { get => pillarId; set => pillarId = value ?? string.Empty; }
        public string PillarName { get => pillarName; set => pillarName = value ?? string.Empty; }
        public RoomPillarShape Shape { get => shape; set => shape = value; }
        public Vector3 LocalPosition { get => localPosition; set => localPosition = value; }
        public float Width { get => width; set => width = value; }
        public float Depth { get => depth; set => depth = value; }
        public float Height { get => height; set => height = value; }
        public float YawDegrees { get => yawDegrees; set => yawDegrees = value; }
        public Material Material { get => material; set => material = value; }
        public GameObject PrefabOverride { get => prefabOverride; set => prefabOverride = value; }
    }

    [Serializable]
    public sealed class RoomBeamConfig
    {
        [SerializeField] private string beamId = string.Empty;
        [SerializeField] private string beamName = "Beam";
        [SerializeField] private Vector3 localPosition = new Vector3(0f, 2.7f, 0f);
        [SerializeField] private float length = 4.0f;
        [SerializeField] private float width = 0.25f;
        [SerializeField] private float height = 0.30f;
        [SerializeField] private float yawDegrees;
        [SerializeField] private Material material;
        [SerializeField] private GameObject prefabOverride;

        public RoomBeamConfig()
        {
            beamId = Guid.NewGuid().ToString("N");
        }

        public string BeamId { get => beamId; set => beamId = value ?? string.Empty; }
        public string BeamName { get => beamName; set => beamName = value ?? string.Empty; }
        public Vector3 LocalPosition { get => localPosition; set => localPosition = value; }
        public float Length { get => length; set => length = value; }
        public float Width { get => width; set => width = value; }
        public float Height { get => height; set => height = value; }
        public float YawDegrees { get => yawDegrees; set => yawDegrees = value; }
        public Material Material { get => material; set => material = value; }
        public GameObject PrefabOverride { get => prefabOverride; set => prefabOverride = value; }
    }

    [Serializable]
    public sealed class RoomArchitecturalDetailsConfig
    {
        [SerializeField] private RoomSkirtingConfig skirting = new RoomSkirtingConfig();
        [SerializeField] private RoomCorniceConfig cornice = new RoomCorniceConfig();
        [SerializeField] private RoomWallTrimConfig wallTrim = new RoomWallTrimConfig();
        [SerializeField] private List<RoomPillarConfig> pillars = new List<RoomPillarConfig>();
        [SerializeField] private List<RoomBeamConfig> beams = new List<RoomBeamConfig>();

        public RoomSkirtingConfig Skirting => skirting ?? (skirting = new RoomSkirtingConfig());
        public RoomCorniceConfig Cornice => cornice ?? (cornice = new RoomCorniceConfig());
        public RoomWallTrimConfig WallTrim => wallTrim ?? (wallTrim = new RoomWallTrimConfig());
        public List<RoomPillarConfig> Pillars => pillars ?? (pillars = new List<RoomPillarConfig>());
        public List<RoomBeamConfig> Beams => beams ?? (beams = new List<RoomBeamConfig>());

        public void ResetAll()
        {
            Skirting.Reset();
            Cornice.Reset();
            WallTrim.Reset();
            Pillars.Clear();
            Beams.Clear();
        }
    }
}
