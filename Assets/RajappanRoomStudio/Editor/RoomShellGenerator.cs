using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Outcome returned by <see cref="RoomShellGenerator"/>.
    /// </summary>
    public readonly struct RoomShellGenerationResult
    {
        public bool Success { get; }
        public FloorGenerationResult FloorResult { get; }
        public WallGenerationResult WallResult { get; }
        public CeilingGenerationResult CeilingResult { get; }
        public string Message { get; }

        public RoomShellGenerationResult(
            bool success,
            FloorGenerationResult floorResult,
            WallGenerationResult wallResult,
            CeilingGenerationResult ceilingResult,
            string message)
        {
            Success = success;
            FloorResult = floorResult;
            WallResult = wallResult;
            CeilingResult = ceilingResult;
            Message = message;
        }
    }

    /// <summary>
    /// Orchestrates unified room shell generation (Floor + Walls + Ceiling) in a single
    /// Undo operation using the modular individual generators.
    /// </summary>
    public static class RoomShellGenerator
    {
        /// <summary>
        /// Generates or regenerates the complete room shell for <paramref name="definition"/> in the active scene.
        /// Requires an existing <see cref="RRSRoomRoot"/>; does not create one automatically.
        /// </summary>
        public static RoomShellGenerationResult GenerateRoomShell(RoomDefinition definition)
        {
            return GenerateRoomShell(definition, SceneManager.GetActiveScene());
        }

        /// <summary>
        /// Generates or regenerates the complete room shell for <paramref name="definition"/> in <paramref name="targetScene"/>.
        /// </summary>
        public static RoomShellGenerationResult GenerateRoomShell(RoomDefinition definition, Scene targetScene)
        {
            if (!RRSGenerationUtility.TryResolveGenerationContext(
                    definition,
                    targetScene,
                    "generate room shell",
                    out RRSRoomRoot roomRoot,
                    out _,
                    out string error))
            {
                return new RoomShellGenerationResult(false, default, default, default, error);
            }

            return GenerateRoomShell(roomRoot);
        }

        /// <summary>
        /// Generates or regenerates the complete room shell inside <paramref name="roomRoot"/>
        /// as a single collapsed Unity Undo operation.
        /// </summary>
        public static RoomShellGenerationResult GenerateRoomShell(RRSRoomRoot roomRoot)
        {
            if (!RRSGenerationUtility.TryResolveGenerationContext(
                    roomRoot,
                    "generate room shell",
                    out RoomDefinition definition,
                    out _,
                    out string error))
            {
                return new RoomShellGenerationResult(false, default, default, default, error);
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Generate RRS Room Shell ({definition.RoomName})");

            FloorGenerationResult floorResult = RoomFloorGenerator.GenerateFloorInternal(roomRoot, manageUndoGroup: false);
            if (!floorResult.Success)
            {
                Undo.CollapseUndoOperations(undoGroup);
                return new RoomShellGenerationResult(false, floorResult, default, default, floorResult.Message);
            }

            WallGenerationResult wallResult = RoomWallGenerator.GenerateWallsInternal(roomRoot, manageUndoGroup: false);
            if (!wallResult.Success)
            {
                Undo.CollapseUndoOperations(undoGroup);
                return new RoomShellGenerationResult(false, floorResult, wallResult, default, wallResult.Message);
            }

            CeilingGenerationResult ceilingResult = RoomCeilingGenerator.GenerateCeilingInternal(roomRoot, manageUndoGroup: false);
            if (!ceilingResult.Success)
            {
                Undo.CollapseUndoOperations(undoGroup);
                return new RoomShellGenerationResult(false, floorResult, wallResult, ceilingResult, ceilingResult.Message);
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            string ceilingSummary = ceilingResult.Generated
                ? "ceiling generated"
                : (ceilingResult.RemovedExisting ? "ceiling removed (disabled)" : "ceiling disabled");

            return new RoomShellGenerationResult(
                true,
                floorResult,
                wallResult,
                ceilingResult,
                $"Generated room shell for '{definition.RoomName}' ({definition.Width:0.##}m x {definition.Length:0.##}m x {definition.WallHeight:0.##}m): floor, 4 walls, {ceilingSummary}.");
        }
    }
}
