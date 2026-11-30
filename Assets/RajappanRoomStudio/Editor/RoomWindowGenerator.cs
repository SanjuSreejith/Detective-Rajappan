using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Outcome returned by <see cref="RoomWindowGenerator"/>.
    /// </summary>
    public readonly struct WindowGenerationResult
    {
        public bool Success { get; }
        public bool ReplacedExisting { get; }
        public int PlacedCount { get; }
        public int SkippedCount { get; }
        public GameObject WindowsContainer { get; }
        public IReadOnlyList<string> Warnings { get; }
        public string Message { get; }

        public WindowGenerationResult(
            bool success,
            bool replacedExisting,
            int placedCount,
            int skippedCount,
            GameObject windowsContainer,
            IReadOnlyList<string> warnings,
            string message)
        {
            Success = success;
            ReplacedExisting = replacedExisting;
            PlacedCount = placedCount;
            SkippedCount = skippedCount;
            WindowsContainer = windowsContainer;
            Warnings = warnings;
            Message = message;
        }
    }

    /// <summary>
    /// Places and regenerates window prefabs for <see cref="RoomOpeningType.Window"/> openings
    /// inside <c>_Generated_Structure/_Generated_Windows</c>.
    ///
    /// Alignment convention:
    /// - Window prefab local pivot is expected at bottom-center (local Y = 0 at sill height / VerticalOffset).
    /// - Window prefab local +Y is vertical up; local +Z faces inward into the room (reversed 180 deg if FlipFacing is true).
    /// - Existing prefabs are never modified or distorted; dimension mismatches emit warnings.
    /// </summary>
    public static class RoomWindowGenerator
    {
        public const string GeneratedWindowsContainerName = "_Generated_Windows";
        public const string WindowObjectPrefix = "Window_";

        public static WindowGenerationResult GenerateWindows(RoomDefinition definition)
        {
            return GenerateWindows(definition, SceneManager.GetActiveScene());
        }

        public static WindowGenerationResult GenerateWindows(RoomDefinition definition, Scene targetScene)
        {
            OpeningPlacementResult result = RRSOpeningPlacementUtility.PlaceOpenings(
                definition,
                targetScene,
                RoomOpeningType.Window,
                GeneratedWindowsContainerName,
                WindowObjectPrefix,
                "window",
                "windows");

            return ToWindowResult(result);
        }

        public static WindowGenerationResult GenerateWindows(RRSRoomRoot roomRoot)
        {
            OpeningPlacementResult result = RRSOpeningPlacementUtility.PlaceOpenings(
                roomRoot,
                RoomOpeningType.Window,
                GeneratedWindowsContainerName,
                WindowObjectPrefix,
                "window",
                "windows");

            return ToWindowResult(result);
        }

        private static WindowGenerationResult ToWindowResult(OpeningPlacementResult r)
        {
            return new WindowGenerationResult(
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
