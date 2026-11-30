using UnityEngine;

namespace RajappanRoomStudio
{
    /// <summary>
    /// Lightweight scene marker linking a room GameObject hierarchy to its source <see cref="RoomDefinition"/> asset.
    /// Holds zero gameplay logic and keeps generated structure separate from manual containers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RRSRoomRoot : MonoBehaviour
    {
        public const string CurrentToolVersion = "0.1";

        public const string GeneratedStructureName = "_Generated_Structure";
        public const string GeneratedDetailsName = "_Generated_ArchitecturalDetails";
        public const string GeneratedLightingName = "_RRS_Lighting";
        public const string ManualFurnitureName = "_Manual_Furniture";
        public const string ManualPropsName = "_Manual_Props";
        public const string ManualCluesName = "_Manual_Clues";
        public const string ManualLightingName = "_Manual_Lighting";
        public const string PlacedFurnitureName = "_RRS_Placed_Furniture";

        [SerializeField] private RoomDefinition roomDefinition;
        [SerializeField] private string roomId = string.Empty;
        [SerializeField] private string toolVersion = CurrentToolVersion;

        [SerializeField] private Transform generatedStructureRoot;
        [SerializeField] private Transform manualFurnitureRoot;
        [SerializeField] private Transform manualPropsRoot;
        [SerializeField] private Transform manualCluesRoot;
        [SerializeField] private Transform manualLightingRoot;
        [SerializeField] private Transform placedFurnitureRoot;

        public RoomDefinition RoomDefinition => roomDefinition;
        public string RoomId => roomId;
        public string ToolVersion => toolVersion;

        public Transform GeneratedStructureRoot => generatedStructureRoot;
        public Transform ManualFurnitureRoot => manualFurnitureRoot;
        public Transform ManualPropsRoot => manualPropsRoot;
        public Transform ManualCluesRoot => manualCluesRoot;
        public Transform ManualLightingRoot => manualLightingRoot;
        public Transform PlacedFurnitureRoot => placedFurnitureRoot;

        public void SetPlacedFurnitureRoot(Transform container)
        {
            placedFurnitureRoot = container;
        }

        /// <summary>
        /// Assigns the source definition and standard container references during root creation.
        /// </summary>
        public void Initialize(
            RoomDefinition definition,
            Transform generatedStructure,
            Transform manualFurniture,
            Transform manualProps,
            Transform manualClues,
            Transform manualLighting)
        {
            roomDefinition = definition;
            roomId = definition != null ? definition.RoomId : string.Empty;
            toolVersion = CurrentToolVersion;

            generatedStructureRoot = generatedStructure;
            manualFurnitureRoot = manualFurniture;
            manualPropsRoot = manualProps;
            manualCluesRoot = manualClues;
            manualLightingRoot = manualLighting;
        }

        /// <summary>
        /// Returns true when this scene root represents the specified <see cref="RoomDefinition"/> asset.
        /// </summary>
        public bool Matches(RoomDefinition definition)
        {
            return definition != null && roomDefinition == definition;
        }
    }
}
