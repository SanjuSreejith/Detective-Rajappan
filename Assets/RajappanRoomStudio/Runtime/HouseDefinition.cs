using System;
using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio
{
    /// <summary>
    /// Optional high-level house configuration preset/archetype.
    /// </summary>
    public enum HousePresetType
    {
        Custom = 0,
        Apartment = 1,
        Cottage = 2,
        Villa = 3,
        Office = 4,
        Studio = 5
    }

    /// <summary>
    /// Optional house-level metadata stored on <see cref="HouseDefinition"/>.
    /// </summary>
    [Serializable]
    public sealed class HouseMetadata
    {
        [SerializeField] private string author = string.Empty;
        [SerializeField] private string notes = string.Empty;
        [SerializeField] private List<string> tags = new List<string>();

        public string Author
        {
            get => author;
            set => author = value ?? string.Empty;
        }

        public string Notes
        {
            get => notes;
            set => notes = value ?? string.Empty;
        }

        public List<string> Tags => tags ?? (tags = new List<string>());
    }

    /// <summary>
    /// House-level default settings and optional scene organization preferences.
    /// </summary>
    [Serializable]
    public sealed class HouseSettings
    {
        [SerializeField] private float defaultWallHeight = RoomDefinition.DefaultWallHeight;
        [SerializeField] private float defaultWallThickness = RoomDefinition.DefaultWallThickness;
        [SerializeField] private float defaultFloorThickness = RoomDefinition.DefaultFloorThickness;
        [SerializeField] private bool preferVirtualAssociation = true;

        public float DefaultWallHeight
        {
            get => defaultWallHeight;
            set => defaultWallHeight = value;
        }

        public float DefaultWallThickness
        {
            get => defaultWallThickness;
            set => defaultWallThickness = value;
        }

        public float DefaultFloorThickness
        {
            get => defaultFloorThickness;
            set => defaultFloorThickness = value;
        }

        public bool PreferVirtualAssociation
        {
            get => preferVirtualAssociation;
            set => preferVirtualAssociation = value;
        }
    }

    /// <summary>
    /// Data-driven ScriptableObject representing a house project composed of independent
    /// <see cref="RoomDefinition"/> assets. Rooms remain reusable and unaware of houses.
    /// </summary>
    [CreateAssetMenu(fileName = "NewHouseDefinition", menuName = "Rajappan Room Studio/House Definition")]
    public class HouseDefinition : ScriptableObject
    {
        public const string CurrentSchemaVersion = "1.0";

        [Header("Identity")]
        [SerializeField] private string houseId = string.Empty;
        [SerializeField] private string houseName = "New House";
        [SerializeField, TextArea(2, 4)] private string description = string.Empty;
        [SerializeField] private Texture2D thumbnail;

        [Header("Preset & Version")]
        [SerializeField] private HousePresetType presetType = HousePresetType.Custom;
        [SerializeField] private string version = CurrentSchemaVersion;
        [SerializeField] private string toolVersion = RRSRoomRoot.CurrentToolVersion;

        [Header("Metadata & Settings")]
        [SerializeField] private HouseMetadata metadata = new HouseMetadata();
        [SerializeField] private HouseSettings settings = new HouseSettings();

        [Header("Associated Rooms")]
        [SerializeField] private List<RoomDefinition> rooms = new List<RoomDefinition>();

        public string HouseId
        {
            get => houseId;
            set => houseId = value ?? string.Empty;
        }

        public string HouseName
        {
            get => houseName;
            set => houseName = value ?? string.Empty;
        }

        public string Description
        {
            get => description;
            set => description = value ?? string.Empty;
        }

        public Texture2D Thumbnail
        {
            get => thumbnail;
            set => thumbnail = value;
        }

        public HousePresetType PresetType
        {
            get => presetType;
            set => presetType = value;
        }

        public string Version
        {
            get => version;
            set => version = value ?? string.Empty;
        }

        public string ToolVersion
        {
            get => toolVersion;
            set => toolVersion = value ?? string.Empty;
        }

        public HouseMetadata Metadata => metadata ?? (metadata = new HouseMetadata());
        public HouseSettings Settings => settings ?? (settings = new HouseSettings());
        public List<RoomDefinition> Rooms => rooms ?? (rooms = new List<RoomDefinition>());

        public void EnsureValidIdentity()
        {
            if (string.IsNullOrWhiteSpace(houseId))
            {
                houseId = Guid.NewGuid().ToString("N");
            }

            if (string.IsNullOrWhiteSpace(houseName))
            {
                houseName = "New House";
            }

            if (string.IsNullOrWhiteSpace(version))
            {
                version = CurrentSchemaVersion;
            }

            if (string.IsNullOrWhiteSpace(toolVersion))
            {
                toolVersion = RRSRoomRoot.CurrentToolVersion;
            }
        }

        public bool ContainsRoom(RoomDefinition room)
        {
            if (room == null || rooms == null)
            {
                return false;
            }

            return rooms.Contains(room);
        }

        /// <summary>
        /// Associates an existing <see cref="RoomDefinition"/> with this house without modifying the room asset.
        /// Returns false if null or already associated.
        /// </summary>
        public bool AddRoom(RoomDefinition room)
        {
            if (room == null)
            {
                return false;
            }

            if (rooms == null)
            {
                rooms = new List<RoomDefinition>();
            }

            if (rooms.Contains(room))
            {
                return false;
            }

            rooms.Add(room);
            return true;
        }

        /// <summary>
        /// Removes the association to <paramref name="room"/> without deleting the room asset or scene object.
        /// </summary>
        public bool RemoveRoom(RoomDefinition room)
        {
            if (room == null || rooms == null)
            {
                return false;
            }

            return rooms.Remove(room);
        }

        /// <summary>
        /// Removes the room association at <paramref name="index"/> (safe for null/missing entries).
        /// </summary>
        public bool RemoveRoomAt(int index)
        {
            if (rooms == null || index < 0 || index >= rooms.Count)
            {
                return false;
            }

            rooms.RemoveAt(index);
            return true;
        }

        private void OnValidate()
        {
            EnsureValidIdentity();
            if (metadata == null)
            {
                metadata = new HouseMetadata();
            }

            if (settings == null)
            {
                settings = new HouseSettings();
            }

            if (rooms == null)
            {
                rooms = new List<RoomDefinition>();
            }
        }
    }
}
