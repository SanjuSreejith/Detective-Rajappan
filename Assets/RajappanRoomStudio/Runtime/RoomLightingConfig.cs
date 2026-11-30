using System;
using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio
{
    public enum RRSLightType
    {
        Point = 0,
        Spot = 1,
        Directional = 2,
        Area = 3
    }

    public enum RRSColorTemperaturePreset
    {
        Custom = 0,
        Candle1900K = 1,
        WarmTungsten2700K = 2,
        WarmWhite3200K = 3,
        Neutral4500K = 4,
        Daylight6000K = 5,
        CoolOvercast7500K = 6
    }

    public enum RRSLightingPresetType
    {
        DaylightInterior = 0,
        WarmEvening = 1,
        DimInterior = 2,
        CandleAtmosphere = 3,
        InvestigationLighting = 4,
        NeutralLighting = 5
    }

    [Serializable]
    public sealed class RoomLightEntry
    {
        [SerializeField] private string lightId = string.Empty;
        [SerializeField] private string lightName = "Room Light";
        [SerializeField] private RRSLightType lightType = RRSLightType.Point;
        [SerializeField] private Vector3 localPosition = new Vector3(0f, 2.4f, 0f);
        [SerializeField] private Vector3 localEulerAngles = new Vector3(90f, 0f, 0f);
        [SerializeField] private float intensity = 2.0f;
        [SerializeField] private float range = 7.0f;
        [SerializeField] private float spotAngle = 55f;
        [SerializeField] private Color color = new Color(1f, 0.94f, 0.85f, 1f);
        [SerializeField] private LightShadows shadows = LightShadows.Soft;
        [SerializeField] private GameObject fixturePrefab;
        [SerializeField] private Vector3 fixtureScale = Vector3.one;
        [SerializeField] private Vector3 fixtureLocalEulerAngles = Vector3.zero;

        public RoomLightEntry()
        {
            lightId = Guid.NewGuid().ToString("N");
        }

        public string LightId { get => lightId; set => lightId = value ?? string.Empty; }
        public string LightName { get => lightName; set => lightName = value ?? string.Empty; }
        public RRSLightType LightType { get => lightType; set => lightType = value; }
        public Vector3 LocalPosition { get => localPosition; set => localPosition = value; }
        public Vector3 LocalEulerAngles { get => localEulerAngles; set => localEulerAngles = value; }
        public float Intensity { get => intensity; set => intensity = value; }
        public float Range { get => range; set => range = value; }
        public float SpotAngle { get => spotAngle; set => spotAngle = value; }
        public Color Color { get => color; set => color = value; }
        public LightShadows Shadows { get => shadows; set => shadows = value; }
        public GameObject FixturePrefab { get => fixturePrefab; set => fixturePrefab = value; }
        public Vector3 FixtureScale { get => fixtureScale; set => fixtureScale = value; }
        public Vector3 FixtureLocalEulerAngles { get => fixtureLocalEulerAngles; set => fixtureLocalEulerAngles = value; }

        public RoomLightEntry Clone()
        {
            return new RoomLightEntry
            {
                lightId = Guid.NewGuid().ToString("N"),
                lightName = $"{lightName} Copy",
                lightType = lightType,
                localPosition = localPosition,
                localEulerAngles = localEulerAngles,
                intensity = intensity,
                range = range,
                spotAngle = spotAngle,
                color = color,
                shadows = shadows,
                fixturePrefab = fixturePrefab,
                fixtureScale = fixtureScale,
                fixtureLocalEulerAngles = fixtureLocalEulerAngles
            };
        }
    }

    [Serializable]
    public sealed class RoomLightingConfig
    {
        [SerializeField] private List<RoomLightEntry> lights = new List<RoomLightEntry>();
        [SerializeField] private RRSColorTemperaturePreset recommendedColorTemp = RRSColorTemperaturePreset.WarmWhite3200K;
        [SerializeField] private Color recommendedAmbientTint = new Color(0.22f, 0.22f, 0.25f, 1f);

        public List<RoomLightEntry> Lights => lights ?? (lights = new List<RoomLightEntry>());
        public RRSColorTemperaturePreset RecommendedColorTemp { get => recommendedColorTemp; set => recommendedColorTemp = value; }
        public Color RecommendedAmbientTint { get => recommendedAmbientTint; set => recommendedAmbientTint = value; }
    }

    /// <summary>
    /// Reusable ScriptableObject lighting preset asset for Rajappan Room Studio.
    /// </summary>
    [CreateAssetMenu(fileName = "RRS_LightingPreset", menuName = "Rajappan Room Studio/Lighting Preset")]
    public sealed class RRSLightingPresetAsset : ScriptableObject
    {
        [SerializeField] private string presetName = "Custom Lighting Preset";
        [SerializeField] private RRSColorTemperaturePreset recommendedColorTemp = RRSColorTemperaturePreset.WarmWhite3200K;
        [SerializeField] private List<RoomLightEntry> lights = new List<RoomLightEntry>();

        public string PresetName { get => presetName; set => presetName = value ?? string.Empty; }
        public RRSColorTemperaturePreset RecommendedColorTemp { get => recommendedColorTemp; set => recommendedColorTemp = value; }
        public List<RoomLightEntry> Lights => lights ?? (lights = new List<RoomLightEntry>());
    }
}
