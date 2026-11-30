using System;
using UnityEngine;

namespace RAPTOR
{
    /// <summary>
    /// Spatial/topological relevance classification for a registered <see cref="IRaptorZone"/>.
    /// Lower numeric values indicate higher immediate relevance to the player.
    /// </summary>
    public enum RaptorZoneRelevanceState
    {
        Current = 0,
        Connected = 1,
        Nearby = 2,
        Distant = 3
    }

    /// <summary>
    /// Generational handle identifying a zone registered with <see cref="RaptorZoneManager"/>.
    /// Stale handles become invalid automatically after unregistration.
    /// </summary>
    public readonly struct RaptorZoneHandle : IEquatable<RaptorZoneHandle>
    {
        internal readonly int Index;
        internal readonly int Version;

        public static readonly RaptorZoneHandle Invalid = new RaptorZoneHandle(-1, 0);

        public bool IsValid => Index >= 0 && Version > 0;

        internal RaptorZoneHandle(int index, int version)
        {
            Index = index;
            Version = version;
        }

        public bool Equals(RaptorZoneHandle other)
        {
            return Index == other.Index && Version == other.Version;
        }

        public override bool Equals(object obj)
        {
            return obj is RaptorZoneHandle other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Index * 397) ^ Version;
            }
        }

        public static bool operator ==(RaptorZoneHandle left, RaptorZoneHandle right) => left.Equals(right);
        public static bool operator !=(RaptorZoneHandle left, RaptorZoneHandle right) => !left.Equals(right);
    }

    /// <summary>
    /// Generational handle identifying an explicitly registered <see cref="IRaptorZoneWorkload"/>.
    /// </summary>
    public readonly struct RaptorZoneWorkloadHandle : IEquatable<RaptorZoneWorkloadHandle>
    {
        internal readonly int Index;
        internal readonly int Version;

        public static readonly RaptorZoneWorkloadHandle Invalid = new RaptorZoneWorkloadHandle(-1, 0);

        public bool IsValid => Index >= 0 && Version > 0;

        internal RaptorZoneWorkloadHandle(int index, int version)
        {
            Index = index;
            Version = version;
        }

        public bool Equals(RaptorZoneWorkloadHandle other)
        {
            return Index == other.Index && Version == other.Version;
        }

        public override bool Equals(object obj)
        {
            return obj is RaptorZoneWorkloadHandle other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Index * 397) ^ Version;
            }
        }

        public static bool operator ==(RaptorZoneWorkloadHandle left, RaptorZoneWorkloadHandle right) => left.Equals(right);
        public static bool operator !=(RaptorZoneWorkloadHandle left, RaptorZoneWorkloadHandle right) => !left.Equals(right);
    }

    /// <summary>
    /// Reusable contract representing a room or spatial zone tracked by <see cref="RaptorZoneManager"/>.
    /// Core runtime depends only on this abstraction and never references game-specific room classes.
    /// </summary>
    public interface IRaptorZone
    {
        string ZoneName { get; }
        bool IsZoneValid { get; }

        Vector3 ZoneCenter { get; }
        Bounds ZoneBounds { get; }

        /// <summary>
        /// Direct membership signal (e.g., from an existing room trigger). Checked before spatial bounds fallback.
        /// </summary>
        bool ContainsPlayer { get; }

        /// <summary>
        /// Spatial membership check used when an observer position is available and bounds fallback is enabled.
        /// </summary>
        bool CheckContainsPosition(Vector3 worldPosition);

        /// <summary>
        /// Zero-allocation adjacency access: count of connected zones.
        /// </summary>
        int ConnectedZoneCount { get; }

        /// <summary>
        /// Returns the connected neighbor zone at <paramref name="index"/> without allocating collections.
        /// </summary>
        IRaptorZone GetConnectedZone(int index);

        /// <summary>
        /// Normalized importance modifier in [0, 1] used to weight relevance within a state.
        /// </summary>
        float ImportanceWeight { get; }

        /// <summary>
        /// Safety override forcing this zone (and non-overridden workloads inside it) to Full fidelity.
        /// </summary>
        bool ForceFullZone { get; }

        /// <summary>
        /// Advisory callback when zone relevance state or recommended simulation tier changes.
        /// </summary>
        void OnZoneStateChanged(
            RaptorZoneRelevanceState previousState,
            RaptorZoneRelevanceState newState,
            RaptorSimulationTier recommendedTier,
            float relevanceScore);
    }

    /// <summary>
    /// Explicit noncritical workload scoped to a registered <see cref="IRaptorZone"/>.
    /// Room relevance only influences explicitly registered workloads and never disables arbitrary objects.
    /// </summary>
    public interface IRaptorZoneWorkload
    {
        string WorkloadName { get; }
        bool IsWorkloadValid { get; }

        IRaptorZone TargetZone { get; }

        /// <summary>
        /// Explicit safety override forcing Full cadence/state regardless of zone relevance.
        /// </summary>
        bool ForceFullExecution { get; }

        RaptorWorkloadPriority BasePriority { get; }

        /// <summary>
        /// Optional periodic scheduler workload whose interval and priority scale with zone tier.
        /// </summary>
        IRaptorWorkload ScheduledWorkload { get; }

        /// <summary>
        /// Applies the zone's active tier/relevance to this noncritical workload.
        /// </summary>
        void ApplyZoneSimulationState(
            RaptorZoneRelevanceState zoneState,
            RaptorSimulationTier assignedTier,
            float relevanceScore);

        /// <summary>
        /// Restores the workload's pre-RAPTOR state immediately on unregistration or RAPTOR disable.
        /// </summary>
        void RestoreOriginalState();
    }

    /// <summary>
    /// Optional extension interface for <see cref="IRaptorAdaptiveEntity"/> implementations that belong
    /// to a zone so perceptual scoring can incorporate room/zone relevance cleanly.
    /// </summary>
    public interface IRaptorZoneMember
    {
        IRaptorZone AssignedZone { get; }
    }

    /// <summary>
    /// Non-allocating summary snapshot emitted by <see cref="RaptorZoneManager"/>.
    /// </summary>
    public struct RaptorZoneStats
    {
        public int RegisteredZones;
        public int CurrentZones;
        public int ConnectedZones;
        public int NearbyZones;
        public int DistantZones;
        public int ActiveRelevantZones;
        public int ForcedFullZones;
        public int RegisteredWorkloads;
        public int ForcedFullWorkloads;
        public int TransitionsLastStep;
        public long TotalZoneTransitions;
        public string CurrentPrimaryZoneName;
        public double LastEvaluationMs;
    }

    /// <summary>
    /// Per-zone diagnostic snapshot queryable without heap allocations.
    /// </summary>
    public struct RaptorZoneDiagnostics
    {
        public RaptorZoneHandle Handle;
        public string ZoneName;
        public RaptorZoneRelevanceState State;
        public RaptorSimulationTier RecommendedTier;
        public float RelevanceScore;
        public float DistanceToObserver;
        public bool ContainsPlayer;
        public bool ForcedFull;
    }

    /// <summary>
    /// Per-zone-workload diagnostic snapshot queryable without heap allocations.
    /// </summary>
    public struct RaptorZoneWorkloadDiagnostics
    {
        public RaptorZoneWorkloadHandle Handle;
        public string WorkloadName;
        public string ZoneName;
        public RaptorZoneRelevanceState ZoneState;
        public RaptorSimulationTier AssignedTier;
        public bool ForcedFull;
        public bool HasScheduledWorkload;
        public RaptorWorkloadPriority Priority;
        public float IntervalSeconds;
        public long ExecutionCount;
        public float MeasuredHz;
    }
}
