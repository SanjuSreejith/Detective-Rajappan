using System;
using UnityEngine;

namespace RAPTOR
{
    /// <summary>
    /// Categories of explicitly opted-in non-primary camera workloads managed by RAPTOR Phase 4.
    /// Primary gameplay, player, puzzle, encounter, and cutscene cameras are never optimized.
    /// </summary>
    public enum RaptorCameraWorkloadKind
    {
        SecondaryRenderTexture = 0,
        Mirror = 1,
        ReflectionProbe = 2,
        Custom = 3
    }

    /// <summary>
    /// Active rendering mode applied by <see cref="RaptorCameraManager"/> for a secondary camera workload.
    /// </summary>
    public enum RaptorCameraRenderAction
    {
        FullContinuous = 0,
        ThrottledManualRender = 1,
        LightweightManualRender = 2,
        Suspended = 3
    }

    /// <summary>
    /// Generational handle identifying a camera workload registered with <see cref="RaptorCameraManager"/>.
    /// Stale handles invalidate automatically after unregistration.
    /// </summary>
    public readonly struct RaptorCameraHandle : IEquatable<RaptorCameraHandle>
    {
        internal readonly int Index;
        internal readonly int Version;

        public static readonly RaptorCameraHandle Invalid = new RaptorCameraHandle(-1, 0);

        public bool IsValid => Index >= 0 && Version > 0;

        internal RaptorCameraHandle(int index, int version)
        {
            Index = index;
            Version = version;
        }

        public bool Equals(RaptorCameraHandle other)
        {
            return Index == other.Index && Version == other.Version;
        }

        public override bool Equals(object obj)
        {
            return obj is RaptorCameraHandle other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Index * 397) ^ Version;
            }
        }

        public static bool operator ==(RaptorCameraHandle left, RaptorCameraHandle right) => left.Equals(right);
        public static bool operator !=(RaptorCameraHandle left, RaptorCameraHandle right) => !left.Equals(right);
    }

    /// <summary>
    /// Contract implemented by secondary camera adapters (mirrors, security feeds, auxiliary RenderTexture cameras)
    /// registered with <see cref="RaptorCameraManager"/>. Kept strictly decoupled from game-specific scripts.
    /// </summary>
    public interface IRaptorCameraWorkload
    {
        string CameraWorkloadName { get; }
        bool IsCameraWorkloadValid { get; }

        Camera TargetCamera { get; }
        RaptorCameraWorkloadKind WorkloadKind { get; }

        Vector3 WorldPosition { get; }
        float GameplayRelevance { get; }
        bool IsVisibleToObserver { get; }
        bool HasDynamicActivity { get; }

        IRaptorZone AssignedZone { get; }
        bool ForceFullExecution { get; }
        RaptorWorkloadPriority BasePriority { get; }

        /// <summary>
        /// Applies the resolved tier, scheduling mode, target interval, and RenderTexture resolution scale.
        /// Must never forcibly destroy assets or overwrite captured baseline values.
        /// </summary>
        void ApplyCameraSchedule(
            RaptorSimulationTier tier,
            RaptorCameraRenderAction renderAction,
            float targetIntervalSeconds,
            float resolutionScale,
            float relevanceScore);

        /// <summary>
        /// Executes one scheduled render tick when operating in throttled manual mode.
        /// Returns true if a render pass was executed/queued, false if skipped cleanly.
        /// </summary>
        bool ExecuteScheduledRender(float elapsedSinceLastRender);

        /// <summary>
        /// Restores the camera's exact pre-RAPTOR enabled flag, RenderTexture binding, and scheduling state.
        /// </summary>
        void RestoreCameraState();
    }

    /// <summary>
    /// Non-allocating aggregate diagnostics snapshot emitted by <see cref="RaptorCameraManager"/>.
    /// </summary>
    public struct RaptorCameraStats
    {
        public int RegisteredCameras;
        public int FullCount;
        public int ReducedCount;
        public int LightweightCount;
        public int DormantCount;
        public int ForcedFullCount;
        public int TransitionsLastStep;
        public long TotalCameraTransitions;
        public long ScheduledUpdatesTotal;
        public long SkippedUpdatesTotal;
        public double LastEvaluationMs;
    }

    /// <summary>
    /// Per-camera diagnostic record queryable without heap allocations.
    /// </summary>
    public struct RaptorCameraDiagnostics
    {
        public RaptorCameraHandle Handle;
        public string CameraWorkloadName;
        public string ZoneName;
        public RaptorCameraWorkloadKind WorkloadKind;
        public RaptorSimulationTier CurrentTier;
        public RaptorCameraRenderAction RenderAction;
        public float RelevanceScore;
        public float DistanceToObserver;
        public float UpdateIntervalSeconds;
        public float EffectiveHz;
        public float ResolutionScale;
        public long ScheduledUpdates;
        public long SkippedUpdates;
        public long Transitions;
        public bool ForcedFull;
        public bool IsVisible;
    }
}
