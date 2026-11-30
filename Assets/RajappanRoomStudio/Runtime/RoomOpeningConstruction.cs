using System;
using UnityEngine;

namespace RajappanRoomStudio
{
    /// <summary>
    /// Optional frame prefab and dimension configuration for a <see cref="RoomOpening"/>.
    /// </summary>
    [Serializable]
    public sealed class RoomOpeningFrameConfig
    {
        [SerializeField] private bool enabled;
        [SerializeField] private GameObject framePrefab;
        [SerializeField] private float frameThickness = 0.06f;
        [SerializeField] private float frameDepthOffset;

        public bool Enabled
        {
            get => enabled;
            set => enabled = value;
        }

        public GameObject FramePrefab
        {
            get => framePrefab;
            set => framePrefab = value;
        }

        public float FrameThickness
        {
            get => frameThickness;
            set => frameThickness = value;
        }

        public float FrameDepthOffset
        {
            get => frameDepthOffset;
            set => frameDepthOffset = value;
        }

        public RoomOpeningFrameConfig Clone()
        {
            return new RoomOpeningFrameConfig
            {
                enabled = enabled,
                framePrefab = framePrefab,
                frameThickness = frameThickness,
                frameDepthOffset = frameDepthOffset
            };
        }

        public void Reset()
        {
            enabled = false;
            framePrefab = null;
            frameThickness = 0.06f;
            frameDepthOffset = 0f;
        }
    }

    /// <summary>
    /// Optional trim/casing prefab and dimension configuration for a <see cref="RoomOpening"/>.
    /// </summary>
    [Serializable]
    public sealed class RoomOpeningTrimConfig
    {
        [SerializeField] private bool enabled;
        [SerializeField] private GameObject trimPrefab;
        [SerializeField] private float trimWidth = 0.08f;
        [SerializeField] private float trimThickness = 0.02f;

        public bool Enabled
        {
            get => enabled;
            set => enabled = value;
        }

        public GameObject TrimPrefab
        {
            get => trimPrefab;
            set => trimPrefab = value;
        }

        public float TrimWidth
        {
            get => trimWidth;
            set => trimWidth = value;
        }

        public float TrimThickness
        {
            get => trimThickness;
            set => trimThickness = value;
        }

        public RoomOpeningTrimConfig Clone()
        {
            return new RoomOpeningTrimConfig
            {
                enabled = enabled,
                trimPrefab = trimPrefab,
                trimWidth = trimWidth,
                trimThickness = trimThickness
            };
        }

        public void Reset()
        {
            enabled = false;
            trimPrefab = null;
            trimWidth = 0.08f;
            trimThickness = 0.02f;
        }
    }

    /// <summary>
    /// Optional door threshold prefab and dimension configuration for <see cref="RoomOpeningType.Door"/>.
    /// </summary>
    [Serializable]
    public sealed class RoomDoorThresholdConfig
    {
        [SerializeField] private bool enabled;
        [SerializeField] private GameObject thresholdPrefab;
        [SerializeField] private float thresholdHeight = 0.02f;
        [SerializeField] private float thresholdDepth = 0.22f;

        public bool Enabled
        {
            get => enabled;
            set => enabled = value;
        }

        public GameObject ThresholdPrefab
        {
            get => thresholdPrefab;
            set => thresholdPrefab = value;
        }

        public float ThresholdHeight
        {
            get => thresholdHeight;
            set => thresholdHeight = value;
        }

        public float ThresholdDepth
        {
            get => thresholdDepth;
            set => thresholdDepth = value;
        }

        public RoomDoorThresholdConfig Clone()
        {
            return new RoomDoorThresholdConfig
            {
                enabled = enabled,
                thresholdPrefab = thresholdPrefab,
                thresholdHeight = thresholdHeight,
                thresholdDepth = thresholdDepth
            };
        }

        public void Reset()
        {
            enabled = false;
            thresholdPrefab = null;
            thresholdHeight = 0.02f;
            thresholdDepth = 0.22f;
        }
    }
}
