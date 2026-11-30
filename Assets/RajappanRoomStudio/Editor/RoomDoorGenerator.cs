using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Outcome returned by <see cref="RoomDoorGenerator"/>.
    /// </summary>
    public readonly struct DoorGenerationResult
    {
        public bool Success { get; }
        public bool ReplacedExisting { get; }
        public int PlacedCount { get; }
        public int SkippedCount { get; }
        public GameObject DoorsContainer { get; }
        public IReadOnlyList<string> Warnings { get; }
        public string Message { get; }

        public DoorGenerationResult(
            bool success,
            bool replacedExisting,
            int placedCount,
            int skippedCount,
            GameObject doorsContainer,
            IReadOnlyList<string> warnings,
            string message)
        {
            Success = success;
            ReplacedExisting = replacedExisting;
            PlacedCount = placedCount;
            SkippedCount = skippedCount;
            DoorsContainer = doorsContainer;
            Warnings = warnings;
            Message = message;
        }
    }

    /// <summary>
    /// Places and regenerates door prefabs for <see cref="RoomOpeningType.Door"/> openings
    /// inside <c>_Generated_Structure/_Generated_Doors</c>.
    /// </summary>
    public static class RoomDoorGenerator
    {
        public const string GeneratedDoorsContainerName = "_Generated_Doors";
        public const string DoorObjectPrefix = "Door_";

        public static DoorGenerationResult GenerateDoors(RoomDefinition definition)
        {
            return GenerateDoors(definition, SceneManager.GetActiveScene());
        }

        public static DoorGenerationResult GenerateDoors(RoomDefinition definition, Scene targetScene)
        {
            OpeningPlacementResult result = RRSOpeningPlacementUtility.PlaceOpenings(
                definition,
                targetScene,
                RoomOpeningType.Door,
                GeneratedDoorsContainerName,
                DoorObjectPrefix,
                "door",
                "doors");

            return ToDoorResult(result);
        }

        public static DoorGenerationResult GenerateDoors(RRSRoomRoot roomRoot)
        {
            OpeningPlacementResult result = RRSOpeningPlacementUtility.PlaceOpenings(
                roomRoot,
                RoomOpeningType.Door,
                GeneratedDoorsContainerName,
                DoorObjectPrefix,
                "door",
                "doors");

            return ToDoorResult(result);
        }

        public static Vector3 ComputeOpeningLocalPosition(RoomDefinition definition, RoomOpening opening)
        {
            return RRSOpeningPlacementUtility.ComputeOpeningLocalPosition(definition, opening);
        }

        public static Quaternion ComputeOpeningLocalRotation(RoomWallSide wall, bool flipFacing)
        {
            return RRSOpeningPlacementUtility.ComputeOpeningLocalRotation(wall, flipFacing);
        }

        private static DoorGenerationResult ToDoorResult(OpeningPlacementResult r)
        {
            return new DoorGenerationResult(
                r.Success,
                r.ReplacedExisting,
                r.PlacedCount,
                r.SkippedCount,
                r.Container,
                r.Warnings,
                r.Message);
        }
    }
}
