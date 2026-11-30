using System;
using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio
{
    public enum RoomFloorSurfaceMode
    {
        Standard = 0,
        Tiled = 1,
        Patterned = 2
    }

    public enum RoomFloorPatternType
    {
        Grid = 0,
        OffsetBrick = 1,
        Diagonal = 2
    }

    [Serializable]
    public sealed class RoomFloorSurfaceSettings
    {
        [SerializeField] private RoomFloorSurfaceMode surfaceMode = RoomFloorSurfaceMode.Standard;
        [SerializeField] private float tileWidth = 0.50f;
        [SerializeField] private float tileLength = 0.50f;
        [SerializeField] private float groutWidth = 0.015f;
        [SerializeField] private float tileThickness = 0.005f;
        [SerializeField] private RoomFloorPatternType patternType = RoomFloorPatternType.Grid;
        [SerializeField] private float patternRotationDegrees;
        [SerializeField] private Material tileMaterial;
        [SerializeField] private Material groutMaterial;

        public RoomFloorSurfaceMode SurfaceMode { get => surfaceMode; set => surfaceMode = value; }
        public float TileWidth { get => tileWidth; set => tileWidth = value; }
        public float TileLength { get => tileLength; set => tileLength = value; }
        public float GroutWidth { get => groutWidth; set => groutWidth = value; }
        public float TileThickness { get => tileThickness; set => tileThickness = value; }
        public RoomFloorPatternType PatternType { get => patternType; set => patternType = value; }
        public float PatternRotationDegrees { get => patternRotationDegrees; set => patternRotationDegrees = value; }
        public Material TileMaterial { get => tileMaterial; set => tileMaterial = value; }
        public Material GroutMaterial { get => groutMaterial; set => groutMaterial = value; }

        public void Reset()
        {
            surfaceMode = RoomFloorSurfaceMode.Standard;
            tileWidth = 0.50f;
            tileLength = 0.50f;
            groutWidth = 0.015f;
            tileThickness = 0.005f;
            patternType = RoomFloorPatternType.Grid;
            patternRotationDegrees = 0f;
            tileMaterial = null;
            groutMaterial = null;
        }
    }

    [Serializable]
    public sealed class RoomFloorZoneConfig
    {
        [SerializeField] private string zoneId = string.Empty;
        [SerializeField] private string zoneName = "Floor Zone";
        [SerializeField] private Vector2 localCenter;
        [SerializeField] private Vector2 size = new Vector2(2f, 2f);
        [SerializeField] private float yawDegrees;
        [SerializeField] private RoomFloorSurfaceSettings surfaceSettings = new RoomFloorSurfaceSettings();

        public RoomFloorZoneConfig()
        {
            zoneId = Guid.NewGuid().ToString("N");
            surfaceSettings.SurfaceMode = RoomFloorSurfaceMode.Tiled;
        }

        public string ZoneId { get => zoneId; set => zoneId = value ?? string.Empty; }
        public string ZoneName { get => zoneName; set => zoneName = value ?? string.Empty; }
        public Vector2 LocalCenter { get => localCenter; set => localCenter = value; }
        public Vector2 Size { get => size; set => size = value; }
        public float YawDegrees { get => yawDegrees; set => yawDegrees = value; }
        public RoomFloorSurfaceSettings SurfaceSettings => surfaceSettings ?? (surfaceSettings = new RoomFloorSurfaceSettings());
    }

    [Serializable]
    public sealed class RoomFloorConfig
    {
        [SerializeField] private RoomFloorSurfaceSettings primarySurface = new RoomFloorSurfaceSettings();
        [SerializeField] private List<RoomFloorZoneConfig> zones = new List<RoomFloorZoneConfig>();

        public RoomFloorSurfaceSettings PrimarySurface => primarySurface ?? (primarySurface = new RoomFloorSurfaceSettings());
        public List<RoomFloorZoneConfig> Zones => zones ?? (zones = new List<RoomFloorZoneConfig>());

        public void ResetAll()
        {
            PrimarySurface.Reset();
            Zones.Clear();
        }
    }
}
