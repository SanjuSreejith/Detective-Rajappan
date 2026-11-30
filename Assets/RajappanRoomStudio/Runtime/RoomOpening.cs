using System;
using UnityEngine;

namespace RajappanRoomStudio
{
    /// <summary>
    /// Supported architectural opening types for rectangular room walls.
    /// </summary>
    public enum RoomOpeningType
    {
        Door = 0,
        Window = 1
    }

    /// <summary>
    /// Identifies which perimeter wall an opening belongs to.
    /// </summary>
    public enum RoomWallSide
    {
        North = 0, // +Z
        South = 1, // -Z
        East = 2,  // +X
        West = 3   // -X
    }

    /// <summary>
    /// Serializable definition of a rectangular wall opening (door or window).
    /// HorizontalOffset is measured from the center of the corresponding wall.
    /// VerticalOffset is measured upward from the floor surface (local Y = 0).
    /// </summary>
    [Serializable]
    public class RoomOpening
    {
        [SerializeField] private string openingId = string.Empty;
        [SerializeField] private RoomOpeningType openingType = RoomOpeningType.Door;
        [SerializeField] private RoomWallSide wall = RoomWallSide.North;
        [SerializeField] private float horizontalOffset;
        [SerializeField] private float width = 1.0f;
        [SerializeField] private float height = 2.1f;
        [SerializeField] private float verticalOffset;
        [SerializeField] private GameObject prefab;
        [SerializeField] private bool flipFacing;
        [SerializeField] private string notes = string.Empty;
        [SerializeField] private RoomOpeningFrameConfig frameConfig = new RoomOpeningFrameConfig();
        [SerializeField] private RoomOpeningTrimConfig trimConfig = new RoomOpeningTrimConfig();
        [SerializeField] private RoomDoorThresholdConfig thresholdConfig = new RoomDoorThresholdConfig();

        public RoomOpening()
        {
            EnsureOpeningId();
        }

        public RoomOpening(
            RoomOpeningType openingType,
            RoomWallSide wall,
            float horizontalOffset,
            float width,
            float height,
            float verticalOffset = 0f,
            string openingId = null)
        {
            this.openingId = string.IsNullOrWhiteSpace(openingId) ? GenerateNewId() : openingId;
            this.openingType = openingType;
            this.wall = wall;
            this.horizontalOffset = horizontalOffset;
            this.width = width;
            this.height = height;
            this.verticalOffset = verticalOffset;
        }

        public string OpeningId
        {
            get => openingId;
            set => openingId = value ?? string.Empty;
        }

        public RoomOpeningType OpeningType
        {
            get => openingType;
            set => openingType = value;
        }

        public RoomWallSide Wall
        {
            get => wall;
            set => wall = value;
        }

        public float HorizontalOffset
        {
            get => horizontalOffset;
            set => horizontalOffset = value;
        }

        public float Width
        {
            get => width;
            set => width = value;
        }

        public float Height
        {
            get => height;
            set => height = value;
        }

        public float VerticalOffset
        {
            get => verticalOffset;
            set => verticalOffset = value;
        }

        public GameObject Prefab
        {
            get => prefab;
            set => prefab = value;
        }

        public bool FlipFacing
        {
            get => flipFacing;
            set => flipFacing = value;
        }

        public string Notes
        {
            get => notes;
            set => notes = value ?? string.Empty;
        }

        public RoomOpeningFrameConfig FrameConfig
        {
            get => frameConfig ?? (frameConfig = new RoomOpeningFrameConfig());
            set => frameConfig = value ?? new RoomOpeningFrameConfig();
        }

        public RoomOpeningTrimConfig TrimConfig
        {
            get => trimConfig ?? (trimConfig = new RoomOpeningTrimConfig());
            set => trimConfig = value ?? new RoomOpeningTrimConfig();
        }

        public RoomDoorThresholdConfig ThresholdConfig
        {
            get => thresholdConfig ?? (thresholdConfig = new RoomDoorThresholdConfig());
            set => thresholdConfig = value ?? new RoomDoorThresholdConfig();
        }

        public void EnsureOpeningId()
        {
            if (string.IsNullOrWhiteSpace(openingId))
            {
                openingId = GenerateNewId();
            }
        }

        private static string GenerateNewId()
        {
            return Guid.NewGuid().ToString("N");
        }
    }
}
