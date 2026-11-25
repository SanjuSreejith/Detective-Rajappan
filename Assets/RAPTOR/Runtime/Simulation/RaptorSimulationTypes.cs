using System;
using UnityEngine;

namespace RAPTOR
{
    /// <summary>
    /// Simulation detail tiers managed by <see cref="RaptorAdaptiveManager"/>.
    /// Lower numeric values represent higher simulation fidelity.
    /// </summary>
    public enum RaptorSimulationTier
    {
        Full = 0,
        Reduced = 1,
        Lightweight = 2,
        Dormant = 3
    }

    /// <summary>
    /// Generational handle identifying an adaptive entity registered with <see cref="RaptorAdaptiveManager"/>.
    /// </summary>
    public readonly struct RaptorAdaptiveHandle : IEquatable<RaptorAdaptiveHandle>
    {
        internal readonly int Index;
        internal readonly int Version;

        public static readonly RaptorAdaptiveHandle Invalid = new RaptorAdaptiveHandle(-1, 0);

        public bool IsValid => Index >= 0 && Version > 0;

        internal RaptorAdaptiveHandle(int index, int version)
        {
            Index = index;
            Version = version;
        }

        public bool Equals(RaptorAdaptiveHandle other)
        {
            return Index == other.Index && Version == other.Version;
        }

        public override bool Equals(object obj)
        {
            return obj is RaptorAdaptiveHandle other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Index * 397) ^ Version;
            }
        }

        public static bool operator ==(RaptorAdaptiveHandle left, RaptorAdaptiveHandle right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(RaptorAdaptiveHandle left, RaptorAdaptiveHandle right)
        {
            return !left.Equals(right);
        }
    }

    /// <summary>
    /// Reusable contract implemented by game adapters or custom adaptive components.
    /// RAPTOR adjusts only explicitly registered workloads and tier notifications without
    /// forcibly disabling Unity objects, colliders, cameras, or gameplay scripts.
    /// </summary>
    public interface IRaptorAdaptiveEntity
    {
        string EntityName { get; }
        bool IsEntityValid { get; }

        Vector3 WorldPosition { get; }
        Vector3 VisibilityTargetPosition { get; }
        Transform VisibilityRootTransform { get; }
        bool SupportsVisibilityCheck { get; }

        /// <summary>
        /// Normalized baseline relevance factor in [0, 1] reflecting current gameplay importance.
        /// </summary>
        float GameplayRelevance { get; }

        /// <summary>
        /// True when the player is actively interacting with or inspecting this entity.
        /// </summary>
        bool IsInActiveInteraction { get; }

        /// <summary>
        /// True when the entity is participating in an active encounter or sequence.
        /// </summary>
        bool IsInActiveEncounter { get; }

        /// <summary>
        /// Explicit override forcing Full simulation immediately regardless of distance or cooldowns.
        /// </summary>
        bool ForceFullSimulation { get; }

        /// <summary>
        /// Optional workload registered in <see cref="RaptorBudgetManager"/> whose execution cadence
        /// and priority automatically scale with this entity's assigned <see cref="RaptorSimulationTier"/>.
        /// May be null if the entity handles tier changes directly via <see cref="OnSimulationTierChanged"/>.
        /// </summary>
        IRaptorWorkload AdaptiveWorkload { get; }

        /// <summary>
        /// Desired scheduler priority when operating at <see cref="RaptorSimulationTier.Full"/>.
        /// </summary>
        RaptorWorkloadPriority BasePriority { get; }

        /// <summary>
        /// Invoked whenever the adaptive manager transitions this entity to a new simulation tier
        /// (including restoration back to Full when RAPTOR is disabled).
        /// </summary>
        void OnSimulationTierChanged(RaptorSimulationTier previousTier, RaptorSimulationTier newTier, float relevanceScore);
    }

    /// <summary>
    /// Snapshot of the player/camera observer state used to score adaptive entities.
    /// </summary>
    public struct RaptorPerceptualObserver
    {
        public Vector3 position;
        public Vector3 forward;
        public float fieldOfViewDegrees;
        public bool hasObserver;
    }

    /// <summary>
    /// Detailed factor breakdown produced by <see cref="RaptorPerceptualScorer"/>.
    /// </summary>
    public struct RaptorPerceptualScoreResult
    {
        public float finalScore;
        public float distance;
        public float distanceFactor;
        public float fovFactor;
        public float visibilityFactor;
        public float gameplayFactor;
        public float boostApplied;
        public bool lineOfSightClear;
        public bool visibilityCheckedNow;
        public bool forcedFull;
    }

    /// <summary>
    /// Non-allocating diagnostics summary emitted by <see cref="RaptorAdaptiveManager"/>.
    /// </summary>
    public struct RaptorAdaptiveStats
    {
        public int RegisteredEntities;
        public int FullCount;
        public int ReducedCount;
        public int LightweightCount;
        public int DormantCount;
        public int ForcedFullCount;
        public int TransitionsLastStep;
        public long TotalTierTransitions;
        public int VisibilityChecksLastStep;
        public float AverageRelevanceScore;
        public float MinRelevanceScore;
        public float MaxRelevanceScore;
        public double LastEvaluationMs;
    }

    /// <summary>
    /// Per-entity diagnostic state queryable without heap allocations.
    /// </summary>
    public struct RaptorEntityDiagnostics
    {
        public RaptorAdaptiveHandle Handle;
        public string EntityName;
        public RaptorSimulationTier CurrentTier;
        public float LastScore;
        public float LastDistance;
        public bool LastVisible;
        public bool ForcedFull;
        public float LastTierChangeTime;
        public bool HasBoundWorkload;
    }

    /// <summary>
    /// Optional pluggable visibility query abstraction so unit tests can simulate
    /// occlusion and assert raycast staggering counts deterministically.
    /// </summary>
    public interface IRaptorVisibilityQuery
    {
        bool IsLineOfSightClear(Vector3 origin, Vector3 target, Transform ignoreTargetRoot, int blockerLayerMask);
    }
}
