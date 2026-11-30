using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace RAPTOR
{
    /// <summary>
    /// Manages registered rooms/zones, current player zone tracking, connected-room
    /// pre-warming, nearby/distant zone relevance, and explicitly registered noncritical
    /// zone workloads without allocating per-tick memory or altering unregistered objects.
    /// </summary>
    public sealed class RaptorZoneManager : IRaptorWorkload, IRaptorManagedSystem, IRaptorRestorable
    {
        private const int DefaultZoneCapacity = 16;
        private const int DefaultWorkloadCapacity = 32;
        private const int ZoneStateCount = 4;

        private static readonly ProfilerMarker ZoneEvaluateMarker = new ProfilerMarker("RAPTOR.Zones.Evaluate");
        private static readonly ProfilerMarker ZoneRestoreMarker = new ProfilerMarker("RAPTOR.Zones.RestoreAll");

        private struct ZoneSlot
        {
            public IRaptorZone zone;
            public RaptorZoneRelevanceState currentState;
            public RaptorSimulationTier recommendedTier;
            public float relevanceScore;
            public float distanceToObserver;
            public float lastStateChangeTime;
            public int version;
            public int activePosition;
            public bool inUse;
            public bool pendingRemoval;
            public bool isCurrent;
            public bool isConnected;
            public bool containsPlayer;
            public bool forcedFull;
        }

        private struct ZoneWorkloadSlot
        {
            public IRaptorZoneWorkload workload;
            public IRaptorZone explicitZone;
            public RaptorWorkloadHandle boundSchedulerHandle;
            public RaptorZoneRelevanceState lastAppliedState;
            public RaptorSimulationTier lastAppliedTier;
            public float lastAppliedScore;
            public bool hasBoundSchedulerWorkload;
            public bool hasAppliedOnce;
            public int version;
            public int activePosition;
            public bool inUse;
            public bool pendingRemoval;
        }

        private readonly RaptorBudgetManager scheduler;
        private readonly IRaptorTimeProvider timeProvider;

        private readonly Dictionary<IRaptorZone, RaptorZoneHandle> handleByZone =
            new Dictionary<IRaptorZone, RaptorZoneHandle>(DefaultZoneCapacity);

        private readonly Dictionary<IRaptorZoneWorkload, RaptorZoneWorkloadHandle> handleByWorkload =
            new Dictionary<IRaptorZoneWorkload, RaptorZoneWorkloadHandle>(DefaultWorkloadCapacity);

        private ZoneSlot[] zoneSlots;
        private int[] freeZoneSlots;
        private int freeZoneCount;
        private int zoneSlotCount;
        private int[] activeZoneIndices;
        private int activeZoneCount;
        private int[] pendingZoneRemovals;
        private int pendingZoneRemovalCount;

        private ZoneWorkloadSlot[] workloadSlots;
        private int[] freeWorkloadSlots;
        private int freeWorkloadCount;
        private int workloadSlotCount;
        private int[] activeWorkloadIndices;
        private int activeWorkloadCount;
        private int[] pendingWorkloadRemovals;
        private int pendingWorkloadRemovalCount;

        private readonly int[] stateCounts = new int[ZoneStateCount];

        private bool isEvaluating;
        private RaptorWorkloadHandle selfWorkloadHandle = RaptorWorkloadHandle.Invalid;
        private RaptorProfileData currentProfile;
        private bool hasProfile;
        private bool raptorSystemEnabled = true;

        private Vector3 currentObserverPosition;
        private bool hasObserverPosition;

        private RaptorZoneHandle primaryCurrentZoneHandle = RaptorZoneHandle.Invalid;
        private IRaptorZone lastPrimaryZoneRef;
        private string primaryCurrentZoneName = string.Empty;

        private int transitionsLastStep;
        private long totalZoneTransitions;
        private double lastEvaluationMs;
        private RaptorZoneStats lastStats;

        public event Action<IRaptorZone, IRaptorZone> OnPrimaryZoneChanged;

        public string WorkloadName => "RAPTOR.ZoneManager";
        public string SystemName => "RAPTOR.ZoneSimulation";

        public int RegisteredZoneCount => activeZoneCount;
        public int RegisteredWorkloadCount => activeWorkloadCount;
        public RaptorZoneHandle PrimaryCurrentZoneHandle => primaryCurrentZoneHandle;
        public string PrimaryCurrentZoneName => primaryCurrentZoneName;
        public RaptorZoneStats LastStats => lastStats;

        public RaptorZoneManager(
            RaptorBudgetManager budgetManager,
            IRaptorTimeProvider customTimeProvider = null,
            int initialZoneCapacity = DefaultZoneCapacity,
            int initialWorkloadCapacity = DefaultWorkloadCapacity)
        {
            scheduler = budgetManager ?? throw new ArgumentNullException(nameof(budgetManager));
            timeProvider = customTimeProvider ?? budgetManager.TimeProvider ?? new RaptorStopwatchTimeProvider();

            int zCap = initialZoneCapacity > 4 ? initialZoneCapacity : DefaultZoneCapacity;
            zoneSlots = new ZoneSlot[zCap];
            freeZoneSlots = new int[zCap];
            activeZoneIndices = new int[zCap];
            pendingZoneRemovals = new int[8];

            int wCap = initialWorkloadCapacity > 8 ? initialWorkloadCapacity : DefaultWorkloadCapacity;
            workloadSlots = new ZoneWorkloadSlot[wCap];
            freeWorkloadSlots = new int[wCap];
            activeWorkloadIndices = new int[wCap];
            pendingWorkloadRemovals = new int[8];

            currentProfile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            hasProfile = true;
        }

        public RaptorWorkloadHandle BindToScheduler(in RaptorProfileData profile)
        {
            currentProfile = profile;
            currentProfile.Validate();
            hasProfile = true;

            if (scheduler.IsHandleValid(selfWorkloadHandle))
            {
                scheduler.SetInterval(
                    selfWorkloadHandle,
                    currentProfile.zoneSimulation.evaluationIntervalSeconds,
                    currentProfile.zoneSimulation.maxDeferralSeconds);
                return selfWorkloadHandle;
            }

            selfWorkloadHandle = scheduler.Register(
                this,
                RaptorWorkloadPriority.High,
                currentProfile.zoneSimulation.evaluationIntervalSeconds,
                currentProfile.zoneSimulation.maxDeferralSeconds,
                startEnabled: raptorSystemEnabled,
                runOnFirstDueTick: true);

            return selfWorkloadHandle;
        }

        public void UpdateProfile(in RaptorProfileData profile)
        {
            currentProfile = profile;
            currentProfile.Validate();
            hasProfile = true;

            if (scheduler.IsHandleValid(selfWorkloadHandle))
            {
                scheduler.SetInterval(
                    selfWorkloadHandle,
                    currentProfile.zoneSimulation.evaluationIntervalSeconds,
                    currentProfile.zoneSimulation.maxDeferralSeconds);
            }

            // Refresh scheduled workload cadences immediately for any already-evaluated workloads.
            for (int i = 0; i < activeWorkloadCount; i++)
            {
                int idx = activeWorkloadIndices[i];
                ref ZoneWorkloadSlot wSlot = ref workloadSlots[idx];
                if (!wSlot.inUse || wSlot.pendingRemoval || !wSlot.hasBoundSchedulerWorkload || !wSlot.hasAppliedOnce)
                    continue;

                if (!IsWorkloadAlive(wSlot.workload))
                    continue;

                ApplyTierToBoundWorkload(ref wSlot, wSlot.lastAppliedTier, in currentProfile.adaptiveSimulation);
            }
        }

        public void SetObserverPosition(Vector3 worldPosition, bool hasObserver = true)
        {
            currentObserverPosition = worldPosition;
            hasObserverPosition = hasObserver;
        }

        public RaptorZoneHandle RegisterZone(IRaptorZone zone)
        {
            if (zone == null)
                throw new ArgumentNullException(nameof(zone));

            if (!IsZoneAlive(zone))
                return RaptorZoneHandle.Invalid;

            if (handleByZone.TryGetValue(zone, out RaptorZoneHandle existing) && IsZoneHandleValid(existing))
                return existing;

            int slotIndex = AcquireZoneSlotIndex();
            ref ZoneSlot slot = ref zoneSlots[slotIndex];

            int nextVersion = slot.version + 1;
            if (nextVersion <= 0)
                nextVersion = 1;

            slot.zone = zone;
            slot.currentState = RaptorZoneRelevanceState.Distant;
            slot.recommendedTier = RaptorSimulationTier.Full;
            slot.relevanceScore = 1f;
            slot.distanceToObserver = 0f;
            slot.lastStateChangeTime = -1000f;
            slot.version = nextVersion;
            slot.inUse = true;
            slot.pendingRemoval = false;
            slot.isCurrent = false;
            slot.isConnected = false;
            slot.containsPlayer = false;
            slot.forcedFull = zone.ForceFullZone;

            if (activeZoneCount >= activeZoneIndices.Length)
                Array.Resize(ref activeZoneIndices, activeZoneIndices.Length * 2);

            slot.activePosition = activeZoneCount;
            activeZoneIndices[activeZoneCount++] = slotIndex;
            stateCounts[(int)RaptorZoneRelevanceState.Distant]++;

            RaptorZoneHandle handle = new RaptorZoneHandle(slotIndex, nextVersion);
            handleByZone[zone] = handle;
            RefreshStatsSummary();
            return handle;
        }

        public bool UnregisterZone(RaptorZoneHandle handle)
        {
            if (!IsZoneHandleValid(handle))
                return false;

            int idx = handle.Index;
            ref ZoneSlot slot = ref zoneSlots[idx];

            if (slot.zone != null)
                handleByZone.Remove(slot.zone);

            slot.version++;
            if (slot.version <= 0)
                slot.version = 1;

            if (primaryCurrentZoneHandle == handle)
            {
                primaryCurrentZoneHandle = RaptorZoneHandle.Invalid;
                primaryCurrentZoneName = string.Empty;
                lastPrimaryZoneRef = null;
            }

            if (isEvaluating)
            {
                if (!slot.pendingRemoval)
                {
                    slot.pendingRemoval = true;
                    QueuePendingZoneRemoval(idx);
                }
                return true;
            }

            FinalizeZoneRemoval(idx);
            RefreshStatsSummary();
            return true;
        }

        public bool UnregisterZone(IRaptorZone zone)
        {
            if (zone == null)
                return false;

            if (handleByZone.TryGetValue(zone, out RaptorZoneHandle handle))
                return UnregisterZone(handle);

            return false;
        }

        public bool IsZoneHandleValid(RaptorZoneHandle handle)
        {
            return handle.Index >= 0 &&
                   handle.Index < zoneSlotCount &&
                   zoneSlots[handle.Index].inUse &&
                   !zoneSlots[handle.Index].pendingRemoval &&
                   zoneSlots[handle.Index].version == handle.Version;
        }

        public RaptorZoneWorkloadHandle RegisterZoneWorkload(IRaptorZoneWorkload workload, IRaptorZone explicitZone = null)
        {
            if (workload == null)
                throw new ArgumentNullException(nameof(workload));

            if (!IsWorkloadAlive(workload))
                return RaptorZoneWorkloadHandle.Invalid;

            if (handleByWorkload.TryGetValue(workload, out RaptorZoneWorkloadHandle existing) && IsWorkloadHandleValid(existing))
                return existing;

            int slotIndex = AcquireWorkloadSlotIndex();
            ref ZoneWorkloadSlot slot = ref workloadSlots[slotIndex];

            int nextVersion = slot.version + 1;
            if (nextVersion <= 0)
                nextVersion = 1;

            RaptorWorkloadHandle schedulerHandle = RaptorWorkloadHandle.Invalid;
            bool hasSchedulerWorkload = false;
            IRaptorWorkload scheduled = workload.ScheduledWorkload;
            if (scheduled != null)
            {
                float fullInterval = hasProfile ? currentProfile.adaptiveSimulation.fullIntervalSeconds : 0f;
                schedulerHandle = scheduler.Register(
                    scheduled,
                    workload.BasePriority,
                    fullInterval,
                    0f,
                    startEnabled: true,
                    runOnFirstDueTick: true);
                hasSchedulerWorkload = schedulerHandle.IsValid;
            }

            slot.workload = workload;
            slot.explicitZone = explicitZone;
            slot.boundSchedulerHandle = schedulerHandle;
            slot.hasBoundSchedulerWorkload = hasSchedulerWorkload;
            slot.lastAppliedState = RaptorZoneRelevanceState.Current;
            slot.lastAppliedTier = RaptorSimulationTier.Full;
            slot.lastAppliedScore = 1f;
            slot.hasAppliedOnce = false;
            slot.version = nextVersion;
            slot.inUse = true;
            slot.pendingRemoval = false;

            if (activeWorkloadCount >= activeWorkloadIndices.Length)
                Array.Resize(ref activeWorkloadIndices, activeWorkloadIndices.Length * 2);

            slot.activePosition = activeWorkloadCount;
            activeWorkloadIndices[activeWorkloadCount++] = slotIndex;

            RaptorZoneWorkloadHandle handle = new RaptorZoneWorkloadHandle(slotIndex, nextVersion);
            handleByWorkload[workload] = handle;
            RefreshStatsSummary();
            return handle;
        }

        public bool UnregisterZoneWorkload(RaptorZoneWorkloadHandle handle)
        {
            if (!IsWorkloadHandleValid(handle))
                return false;

            int idx = handle.Index;
            ref ZoneWorkloadSlot slot = ref workloadSlots[idx];

            if (IsWorkloadAlive(slot.workload))
                slot.workload.RestoreOriginalState();

            if (slot.workload != null)
                handleByWorkload.Remove(slot.workload);

            slot.version++;
            if (slot.version <= 0)
                slot.version = 1;

            if (isEvaluating)
            {
                if (!slot.pendingRemoval)
                {
                    slot.pendingRemoval = true;
                    QueuePendingWorkloadRemoval(idx);
                }
                return true;
            }

            FinalizeWorkloadRemoval(idx);
            RefreshStatsSummary();
            return true;
        }

        public bool UnregisterZoneWorkload(IRaptorZoneWorkload workload)
        {
            if (workload == null)
                return false;

            if (handleByWorkload.TryGetValue(workload, out RaptorZoneWorkloadHandle handle))
                return UnregisterZoneWorkload(handle);

            return false;
        }

        public bool IsWorkloadHandleValid(RaptorZoneWorkloadHandle handle)
        {
            return handle.Index >= 0 &&
                   handle.Index < workloadSlotCount &&
                   workloadSlots[handle.Index].inUse &&
                   !workloadSlots[handle.Index].pendingRemoval &&
                   workloadSlots[handle.Index].version == handle.Version;
        }

        public bool TryGetZoneDiagnostics(RaptorZoneHandle handle, out RaptorZoneDiagnostics diagnostics)
        {
            if (!IsZoneHandleValid(handle))
            {
                diagnostics = default;
                return false;
            }

            ref ZoneSlot slot = ref zoneSlots[handle.Index];
            bool alive = IsZoneAlive(slot.zone);
            diagnostics = new RaptorZoneDiagnostics
            {
                Handle = handle,
                ZoneName = alive ? slot.zone.ZoneName : "<Destroyed>",
                State = slot.currentState,
                RecommendedTier = slot.recommendedTier,
                RelevanceScore = slot.relevanceScore,
                DistanceToObserver = slot.distanceToObserver,
                ContainsPlayer = slot.containsPlayer,
                ForcedFull = slot.forcedFull
            };
            return true;
        }

        public bool TryGetZoneDiagnostics(IRaptorZone zone, out RaptorZoneDiagnostics diagnostics)
        {
            if (zone != null && handleByZone.TryGetValue(zone, out RaptorZoneHandle handle))
                return TryGetZoneDiagnostics(handle, out diagnostics);

            diagnostics = default;
            return false;
        }

        public int GetZoneDiagnosticsBatch(RaptorZoneDiagnostics[] buffer)
        {
            if (buffer == null || buffer.Length == 0)
                return 0;

            int written = 0;
            for (int i = 0; i < activeZoneCount && written < buffer.Length; i++)
            {
                int slotIdx = activeZoneIndices[i];
                ref ZoneSlot slot = ref zoneSlots[slotIdx];
                if (!slot.inUse || slot.pendingRemoval)
                    continue;

                bool alive = IsZoneAlive(slot.zone);
                buffer[written++] = new RaptorZoneDiagnostics
                {
                    Handle = new RaptorZoneHandle(slotIdx, slot.version),
                    ZoneName = alive ? slot.zone.ZoneName : "<Destroyed>",
                    State = slot.currentState,
                    RecommendedTier = slot.recommendedTier,
                    RelevanceScore = slot.relevanceScore,
                    DistanceToObserver = slot.distanceToObserver,
                    ContainsPlayer = slot.containsPlayer,
                    ForcedFull = slot.forcedFull
                };
            }
            return written;
        }

        public int GetZoneWorkloadDiagnosticsBatch(RaptorZoneWorkloadDiagnostics[] buffer)
        {
            if (buffer == null || buffer.Length == 0)
                return 0;

            int written = 0;
            for (int i = 0; i < activeWorkloadCount && written < buffer.Length; i++)
            {
                int wIdx = activeWorkloadIndices[i];
                ref ZoneWorkloadSlot wSlot = ref workloadSlots[wIdx];
                if (!wSlot.inUse || wSlot.pendingRemoval)
                    continue;

                bool alive = IsWorkloadAlive(wSlot.workload);
                IRaptorZone targetZone = alive ? (wSlot.explicitZone ?? wSlot.workload.TargetZone) : null;
                string zName = IsZoneAlive(targetZone) ? targetZone.ZoneName : "<Unbound>";

                RaptorWorkloadDiagnostics schedDiag = default;
                bool hasSched = wSlot.hasBoundSchedulerWorkload &&
                                scheduler.TryGetWorkloadDiagnostics(wSlot.boundSchedulerHandle, out schedDiag);

                buffer[written++] = new RaptorZoneWorkloadDiagnostics
                {
                    Handle = new RaptorZoneWorkloadHandle(wIdx, wSlot.version),
                    WorkloadName = alive ? wSlot.workload.WorkloadName : "<Destroyed>",
                    ZoneName = zName,
                    ZoneState = wSlot.lastAppliedState,
                    AssignedTier = wSlot.lastAppliedTier,
                    ForcedFull = alive && wSlot.workload.ForceFullExecution,
                    HasScheduledWorkload = hasSched,
                    Priority = hasSched ? schedDiag.Priority : (alive ? wSlot.workload.BasePriority : RaptorWorkloadPriority.Normal),
                    IntervalSeconds = hasSched ? schedDiag.IntervalSeconds : 0f,
                    ExecutionCount = hasSched ? schedDiag.ExecutionCount : 0L,
                    MeasuredHz = hasSched ? schedDiag.MeasuredHz : 0f
                };
            }
            return written;
        }

        /// <summary>
        /// Zero-allocation query used by <see cref="RaptorAdaptiveManager"/> to obtain a perceptual
        /// relevance score boost based on which room/zone an entity belongs to.
        /// </summary>
        public float GetAdaptiveScoreBoost(IRaptorZone zone, in RaptorZoneSettings settings)
        {
            if (!settings.allowZoneAdaptiveBoosts || !IsZoneAlive(zone))
                return 0f;

            if (!handleByZone.TryGetValue(zone, out RaptorZoneHandle handle) || !IsZoneHandleValid(handle))
                return 0f;

            RaptorZoneRelevanceState state = zoneSlots[handle.Index].currentState;
            switch (state)
            {
                case RaptorZoneRelevanceState.Current:
                    return settings.currentZoneScoreBoost;
                case RaptorZoneRelevanceState.Connected:
                    return settings.connectedZoneScoreBoost;
                case RaptorZoneRelevanceState.Nearby:
                    return settings.nearbyZoneScoreBoost;
                default:
                    return 0f;
            }
        }

        public bool TryGetZoneState(
            IRaptorZone zone,
            out RaptorZoneRelevanceState state,
            out RaptorSimulationTier recommendedTier,
            out float relevanceScore)
        {
            if (IsZoneAlive(zone) &&
                handleByZone.TryGetValue(zone, out RaptorZoneHandle handle) &&
                IsZoneHandleValid(handle))
            {
                ref ZoneSlot slot = ref zoneSlots[handle.Index];
                state = slot.currentState;
                recommendedTier = slot.recommendedTier;
                relevanceScore = slot.relevanceScore;
                return true;
            }

            state = RaptorZoneRelevanceState.Current;
            recommendedTier = RaptorSimulationTier.Full;
            relevanceScore = 1f;
            return false;
        }

        public void ExecuteWorkload(float elapsedSinceLastRun)
        {
            float evalTime = scheduler.LastTickTime;
            EvaluateStep(evalTime, currentObserverPosition, hasObserverPosition, in currentProfile);
        }

        /// <summary>
        /// Evaluates room membership, connected-zone propagation, nearby/distant falloff,
        /// and updates explicitly registered zone workloads without managed allocations.
        /// </summary>
        public RaptorZoneStats EvaluateStep(
            float unscaledTime,
            Vector3 observerPosition,
            bool hasObserver,
            in RaptorProfileData profile)
        {
            using (ZoneEvaluateMarker.Auto())
            {
                long startTicks = timeProvider.GetTimestamp();

                currentObserverPosition = observerPosition;
                hasObserverPosition = hasObserver;
                currentProfile = profile;
                currentProfile.Validate();
                hasProfile = true;

                transitionsLastStep = 0;

                if (activeZoneCount == 0 && activeWorkloadCount == 0)
                {
                    if (primaryCurrentZoneHandle.IsValid)
                    {
                        IRaptorZone oldPrimary = IsZoneAlive(lastPrimaryZoneRef) ? lastPrimaryZoneRef : null;
                        primaryCurrentZoneHandle = RaptorZoneHandle.Invalid;
                        primaryCurrentZoneName = string.Empty;
                        lastPrimaryZoneRef = null;
                        transitionsLastStep = 1;
                        totalZoneTransitions++;
                        OnPrimaryZoneChanged?.Invoke(oldPrimary, null);
                    }

                    lastEvaluationMs = timeProvider.TicksToMilliseconds(timeProvider.GetTimestamp() - startTicks);
                    RefreshStatsSummary();
                    return lastStats;
                }

                RaptorZoneSettings zoneCfg = currentProfile.zoneSimulation;
                RaptorAdaptiveSimulationSettings simCfg = currentProfile.adaptiveSimulation;

                int chosenPrimarySlot = -1;
                float bestPrimaryImportance = float.NegativeInfinity;
                float bestPrimaryCenterSqr = float.MaxValue;

                isEvaluating = true;
                try
                {
                    // Pass 1: Prune destroyed zones, reset flags, and detect Current player containment.
                    for (int i = 0; i < activeZoneCount; i++)
                    {
                        int slotIdx = activeZoneIndices[i];
                        ref ZoneSlot slot = ref zoneSlots[slotIdx];
                        if (!slot.inUse || slot.pendingRemoval)
                            continue;

                        if (!IsZoneAlive(slot.zone))
                        {
                            if (slot.zone != null)
                                handleByZone.Remove(slot.zone);
                            slot.pendingRemoval = true;
                            QueuePendingZoneRemoval(slotIdx);
                            continue;
                        }

                        slot.isConnected = false;
                        slot.forcedFull = slot.zone.ForceFullZone;

                        bool contained = slot.zone.ContainsPlayer;
                        if (!contained && hasObserver && zoneCfg.usePositionBoundsFallback)
                            contained = slot.zone.CheckContainsPosition(observerPosition);

                        slot.containsPlayer = contained;
                        slot.isCurrent = contained;

                        float dist = hasObserver
                            ? ComputeZoneDistance(slot.zone, observerPosition)
                            : 0f;
                        slot.distanceToObserver = dist;

                        if (contained)
                        {
                            float importance = Mathf.Clamp01(slot.zone.ImportanceWeight);
                            float centerSqr = hasObserver
                                ? (slot.zone.ZoneCenter - observerPosition).sqrMagnitude
                                : 0f;

                            if (chosenPrimarySlot < 0 ||
                                importance > bestPrimaryImportance + 0.001f ||
                                (Mathf.Abs(importance - bestPrimaryImportance) <= 0.001f && centerSqr < bestPrimaryCenterSqr))
                            {
                                chosenPrimarySlot = slotIdx;
                                bestPrimaryImportance = importance;
                                bestPrimaryCenterSqr = centerSqr;
                            }
                        }
                    }

                    // Pass 2: Propagate adjacency from all Current zones without allocating collections.
                    for (int i = 0; i < activeZoneCount; i++)
                    {
                        int slotIdx = activeZoneIndices[i];
                        ref ZoneSlot slot = ref zoneSlots[slotIdx];
                        if (!slot.inUse || slot.pendingRemoval || !slot.isCurrent)
                            continue;

                        int neighborCount = slot.zone.ConnectedZoneCount;
                        for (int n = 0; n < neighborCount; n++)
                        {
                            IRaptorZone neighbor = slot.zone.GetConnectedZone(n);
                            if (!IsZoneAlive(neighbor))
                                continue;

                            if (handleByZone.TryGetValue(neighbor, out RaptorZoneHandle nHandle) && IsZoneHandleValid(nHandle))
                            {
                                ref ZoneSlot nSlot = ref zoneSlots[nHandle.Index];
                                if (!nSlot.isCurrent && !nSlot.pendingRemoval)
                                    nSlot.isConnected = true;
                            }
                        }
                    }

                    // Pass 3: Resolve state transitions (with Nearby->Distant hysteresis), scores, and tiers.
                    for (int i = 0; i < activeZoneCount; i++)
                    {
                        int slotIdx = activeZoneIndices[i];
                        ref ZoneSlot slot = ref zoneSlots[slotIdx];
                        if (!slot.inUse || slot.pendingRemoval)
                            continue;

                        RaptorZoneRelevanceState nextState = DetermineNextZoneState(
                            in slot,
                            hasObserver,
                            unscaledTime,
                            in zoneCfg);

                        float importance = Mathf.Clamp01(slot.zone.ImportanceWeight);
                        float score = ComputeZoneRelevanceScore(
                            nextState,
                            slot.distanceToObserver,
                            hasObserver,
                            importance,
                            slot.forcedFull,
                            in zoneCfg);

                        RaptorSimulationTier nextTier = MapStateToTier(nextState, slot.forcedFull, in zoneCfg);

                        bool changed = nextState != slot.currentState || nextTier != slot.recommendedTier;
                        RaptorZoneRelevanceState prevState = slot.currentState;

                        if (nextState != slot.currentState)
                        {
                            int prevIdx = (int)slot.currentState;
                            if (prevIdx >= 0 && prevIdx < ZoneStateCount && stateCounts[prevIdx] > 0)
                                stateCounts[prevIdx]--;

                            slot.currentState = nextState;
                            stateCounts[(int)nextState]++;
                            slot.lastStateChangeTime = unscaledTime;
                        }

                        slot.recommendedTier = nextTier;
                        slot.relevanceScore = score;

                        if (changed)
                        {
                            slot.zone.OnZoneStateChanged(prevState, nextState, nextTier, score);
                        }
                    }

                    // Pass 4: Track primary zone transition.
                    RaptorZoneHandle nextPrimaryHandle = chosenPrimarySlot >= 0
                        ? new RaptorZoneHandle(chosenPrimarySlot, zoneSlots[chosenPrimarySlot].version)
                        : RaptorZoneHandle.Invalid;

                    if (nextPrimaryHandle != primaryCurrentZoneHandle)
                    {
                        IRaptorZone prevRef = IsZoneAlive(lastPrimaryZoneRef) ? lastPrimaryZoneRef : null;
                        IRaptorZone nextRef = chosenPrimarySlot >= 0 && IsZoneAlive(zoneSlots[chosenPrimarySlot].zone)
                            ? zoneSlots[chosenPrimarySlot].zone
                            : null;

                        primaryCurrentZoneHandle = nextPrimaryHandle;
                        lastPrimaryZoneRef = nextRef;
                        primaryCurrentZoneName = nextRef != null ? (nextRef.ZoneName ?? string.Empty) : string.Empty;
                        transitionsLastStep++;
                        totalZoneTransitions++;

                        OnPrimaryZoneChanged?.Invoke(prevRef, nextRef);
                    }

                    // Pass 5: Apply zone relevance to explicitly registered noncritical workloads.
                    for (int i = 0; i < activeWorkloadCount; i++)
                    {
                        int wIdx = activeWorkloadIndices[i];
                        ref ZoneWorkloadSlot wSlot = ref workloadSlots[wIdx];
                        if (!wSlot.inUse || wSlot.pendingRemoval)
                            continue;

                        if (!IsWorkloadAlive(wSlot.workload))
                        {
                            if (wSlot.workload != null)
                                handleByWorkload.Remove(wSlot.workload);
                            wSlot.pendingRemoval = true;
                            QueuePendingWorkloadRemoval(wIdx);
                            continue;
                        }

                        IRaptorZone targetZone = wSlot.explicitZone ?? wSlot.workload.TargetZone;
                        RaptorZoneRelevanceState zState = RaptorZoneRelevanceState.Current;
                        RaptorSimulationTier effectiveTier = RaptorSimulationTier.Full;
                        float effectiveScore = 1f;

                        if (TryGetZoneState(targetZone, out RaptorZoneRelevanceState resolvedState, out RaptorSimulationTier resolvedTier, out float resolvedScore))
                        {
                            zState = resolvedState;
                            effectiveTier = resolvedTier;
                            effectiveScore = resolvedScore;
                        }

                        if (wSlot.workload.ForceFullExecution)
                        {
                            effectiveTier = RaptorSimulationTier.Full;
                            effectiveScore = 1f;
                        }

                        bool stateOrTierChanged = !wSlot.hasAppliedOnce ||
                                                  wSlot.lastAppliedState != zState ||
                                                  wSlot.lastAppliedTier != effectiveTier;

                        wSlot.lastAppliedState = zState;
                        wSlot.lastAppliedTier = effectiveTier;
                        wSlot.lastAppliedScore = effectiveScore;
                        wSlot.hasAppliedOnce = true;

                        if (stateOrTierChanged)
                        {
                            if (wSlot.hasBoundSchedulerWorkload)
                                ApplyTierToBoundWorkload(ref wSlot, effectiveTier, in simCfg);

                            wSlot.workload.ApplyZoneSimulationState(zState, effectiveTier, effectiveScore);
                        }
                    }
                }
                finally
                {
                    isEvaluating = false;
                    FlushPendingRemovals();
                }

                lastEvaluationMs = timeProvider.TicksToMilliseconds(timeProvider.GetTimestamp() - startTicks);
                RefreshStatsSummary();
                return lastStats;
            }
        }

        public void OnRaptorEnabled()
        {
            raptorSystemEnabled = true;
            if (scheduler.IsHandleValid(selfWorkloadHandle))
                scheduler.SetEnabled(selfWorkloadHandle, true);
        }

        public void OnRaptorDisabled()
        {
            raptorSystemEnabled = false;
            if (scheduler.IsHandleValid(selfWorkloadHandle))
                scheduler.SetEnabled(selfWorkloadHandle, false);

            RestoreManagedState();
        }

        /// <summary>
        /// Restores every registered zone workload back to its original pre-RAPTOR state and
        /// resets bound scheduler cadences to Full so disabling RAPTOR never leaves scene
        /// ambient lights, particles, or optional workloads throttled or paused.
        /// </summary>
        public void RestoreManagedState()
        {
            using (ZoneRestoreMarker.Auto())
            {
                RaptorAdaptiveSimulationSettings simCfg = currentProfile.adaptiveSimulation;
                isEvaluating = true;
                try
                {
                    for (int i = 0; i < activeWorkloadCount; i++)
                    {
                        int wIdx = activeWorkloadIndices[i];
                        ref ZoneWorkloadSlot wSlot = ref workloadSlots[wIdx];
                        if (!wSlot.inUse || wSlot.pendingRemoval)
                            continue;

                        if (!IsWorkloadAlive(wSlot.workload))
                        {
                            if (wSlot.workload != null)
                                handleByWorkload.Remove(wSlot.workload);
                            wSlot.pendingRemoval = true;
                            QueuePendingWorkloadRemoval(wIdx);
                            continue;
                        }

                        if (wSlot.hasBoundSchedulerWorkload && scheduler.IsHandleValid(wSlot.boundSchedulerHandle))
                        {
                            scheduler.SetEnabled(wSlot.boundSchedulerHandle, true);
                            scheduler.SetPriority(wSlot.boundSchedulerHandle, wSlot.workload.BasePriority);
                            scheduler.SetInterval(wSlot.boundSchedulerHandle, simCfg.fullIntervalSeconds);
                        }

                        wSlot.workload.RestoreOriginalState();
                        wSlot.lastAppliedState = RaptorZoneRelevanceState.Current;
                        wSlot.lastAppliedTier = RaptorSimulationTier.Full;
                        wSlot.lastAppliedScore = 1f;
                        wSlot.hasAppliedOnce = false;
                    }

                    for (int i = 0; i < activeZoneCount; i++)
                    {
                        int zIdx = activeZoneIndices[i];
                        ref ZoneSlot zSlot = ref zoneSlots[zIdx];
                        if (!zSlot.inUse || zSlot.pendingRemoval)
                            continue;

                        if (!IsZoneAlive(zSlot.zone))
                        {
                            if (zSlot.zone != null)
                                handleByZone.Remove(zSlot.zone);
                            zSlot.pendingRemoval = true;
                            QueuePendingZoneRemoval(zIdx);
                            continue;
                        }

                        if (zSlot.recommendedTier != RaptorSimulationTier.Full)
                        {
                            RaptorZoneRelevanceState oldState = zSlot.currentState;
                            zSlot.recommendedTier = RaptorSimulationTier.Full;
                            zSlot.relevanceScore = 1f;
                            zSlot.zone.OnZoneStateChanged(oldState, oldState, RaptorSimulationTier.Full, 1f);
                        }
                    }
                }
                finally
                {
                    isEvaluating = false;
                    FlushPendingRemovals();
                }

                RefreshStatsSummary();
            }
        }

        public static RaptorZoneRelevanceState DetermineNextZoneState(
            bool isCurrent,
            bool isConnected,
            float distanceToObserver,
            bool hasObserver,
            RaptorZoneRelevanceState previousState,
            float timeSinceLastChange,
            in RaptorZoneSettings settings)
        {
            if (isCurrent)
                return RaptorZoneRelevanceState.Current;

            if (isConnected)
                return RaptorZoneRelevanceState.Connected;

            if (hasObserver && distanceToObserver <= settings.nearbyZoneDistance)
                return RaptorZoneRelevanceState.Nearby;

            // Prevent oscillation at the Nearby / Distant shell via spatial margin and cooldown.
            if (hasObserver && previousState == RaptorZoneRelevanceState.Nearby)
            {
                float exitRadius = settings.nearbyZoneDistance + settings.nearbyHysteresisMargin;
                if (distanceToObserver <= exitRadius || timeSinceLastChange < settings.zoneDowngradeCooldownSeconds)
                    return RaptorZoneRelevanceState.Nearby;
            }

            return RaptorZoneRelevanceState.Distant;
        }

        private static RaptorZoneRelevanceState DetermineNextZoneState(
            in ZoneSlot slot,
            bool hasObserver,
            float unscaledTime,
            in RaptorZoneSettings settings)
        {
            return DetermineNextZoneState(
                slot.isCurrent,
                slot.isConnected,
                slot.distanceToObserver,
                hasObserver,
                slot.currentState,
                unscaledTime - slot.lastStateChangeTime,
                in settings);
        }

        private static float ComputeZoneRelevanceScore(
            RaptorZoneRelevanceState state,
            float distance,
            bool hasObserver,
            float importance,
            bool forcedFull,
            in RaptorZoneSettings settings)
        {
            if (forcedFull)
                return 1f;

            switch (state)
            {
                case RaptorZoneRelevanceState.Current:
                    return Mathf.Lerp(0.85f, 1.0f, importance);

                case RaptorZoneRelevanceState.Connected:
                    return settings.prewarmConnectedZonesAtFull
                        ? Mathf.Lerp(0.80f, 0.95f, importance)
                        : Mathf.Lerp(0.60f, 0.78f, importance);

                case RaptorZoneRelevanceState.Nearby:
                {
                    float distFactor = 1f;
                    if (hasObserver && settings.maxRelevantZoneDistance > 0.01f)
                        distFactor = 1f - Mathf.Clamp01(distance / settings.maxRelevantZoneDistance);

                    return Mathf.Clamp01(0.25f + 0.20f * distFactor + 0.10f * importance);
                }

                case RaptorZoneRelevanceState.Distant:
                default:
                {
                    if (!hasObserver || settings.maxRelevantZoneDistance <= settings.nearbyZoneDistance)
                        return 0.05f * importance;

                    float t = Mathf.Clamp01(
                        (distance - settings.nearbyZoneDistance) /
                        (settings.maxRelevantZoneDistance - settings.nearbyZoneDistance));
                    return Mathf.Clamp01((1f - t) * 0.15f + importance * 0.05f);
                }
            }
        }

        private static RaptorSimulationTier MapStateToTier(
            RaptorZoneRelevanceState state,
            bool forcedFull,
            in RaptorZoneSettings settings)
        {
            if (forcedFull)
                return RaptorSimulationTier.Full;

            switch (state)
            {
                case RaptorZoneRelevanceState.Current:
                    return RaptorSimulationTier.Full;

                case RaptorZoneRelevanceState.Connected:
                    return settings.prewarmConnectedZonesAtFull
                        ? RaptorSimulationTier.Full
                        : RaptorSimulationTier.Reduced;

                case RaptorZoneRelevanceState.Nearby:
                    return settings.nearbyZoneTier;

                case RaptorZoneRelevanceState.Distant:
                default:
                    return settings.distantZoneTier;
            }
        }

        private static float ComputeZoneDistance(IRaptorZone zone, Vector3 observerPosition)
        {
            Bounds bounds = zone.ZoneBounds;
            if (bounds.size.sqrMagnitude > 0.0001f)
            {
                float sqr = bounds.SqrDistance(observerPosition);
                return sqr > 0f ? Mathf.Sqrt(sqr) : 0f;
            }

            return Vector3.Distance(zone.ZoneCenter, observerPosition);
        }

        private void ApplyTierToBoundWorkload(
            ref ZoneWorkloadSlot slot,
            RaptorSimulationTier tier,
            in RaptorAdaptiveSimulationSettings sim)
        {
            if (!scheduler.IsHandleValid(slot.boundSchedulerHandle))
                return;

            RaptorWorkloadPriority basePrio = slot.workload.BasePriority;
            float interval;
            RaptorWorkloadPriority mappedPriority;
            bool shouldEnable = true;

            switch (tier)
            {
                case RaptorSimulationTier.Full:
                    interval = sim.fullIntervalSeconds;
                    mappedPriority = basePrio;
                    break;

                case RaptorSimulationTier.Reduced:
                    interval = sim.reducedIntervalSeconds;
                    mappedPriority = basePrio > RaptorWorkloadPriority.Normal ? basePrio : RaptorWorkloadPriority.Normal;
                    break;

                case RaptorSimulationTier.Lightweight:
                    interval = sim.lightweightIntervalSeconds;
                    mappedPriority = basePrio > RaptorWorkloadPriority.Low ? basePrio : RaptorWorkloadPriority.Low;
                    break;

                case RaptorSimulationTier.Dormant:
                default:
                    interval = sim.dormantIntervalSeconds;
                    mappedPriority = RaptorWorkloadPriority.Background;
                    shouldEnable = !sim.dormantEventDrivenOnly;
                    break;
            }

            scheduler.SetEnabled(slot.boundSchedulerHandle, shouldEnable);
            scheduler.SetPriority(slot.boundSchedulerHandle, mappedPriority);
            scheduler.SetInterval(slot.boundSchedulerHandle, interval);
        }

        private void RefreshStatsSummary()
        {
            int forcedZones = 0;
            for (int i = 0; i < activeZoneCount; i++)
            {
                int idx = activeZoneIndices[i];
                if (zoneSlots[idx].inUse && !zoneSlots[idx].pendingRemoval && zoneSlots[idx].forcedFull)
                    forcedZones++;
            }

            int forcedWorkloads = 0;
            int liveWorkloads = 0;
            for (int i = 0; i < activeWorkloadCount; i++)
            {
                int idx = activeWorkloadIndices[i];
                ref ZoneWorkloadSlot w = ref workloadSlots[idx];
                if (!w.inUse || w.pendingRemoval)
                    continue;

                liveWorkloads++;
                if (IsWorkloadAlive(w.workload) && w.workload.ForceFullExecution)
                    forcedWorkloads++;
            }

            int current = stateCounts[(int)RaptorZoneRelevanceState.Current];
            int connected = stateCounts[(int)RaptorZoneRelevanceState.Connected];
            int nearby = stateCounts[(int)RaptorZoneRelevanceState.Nearby];
            int distant = stateCounts[(int)RaptorZoneRelevanceState.Distant];

            lastStats = new RaptorZoneStats
            {
                RegisteredZones = activeZoneCount,
                CurrentZones = current,
                ConnectedZones = connected,
                NearbyZones = nearby,
                DistantZones = distant,
                ActiveRelevantZones = current + connected + nearby,
                ForcedFullZones = forcedZones,
                RegisteredWorkloads = liveWorkloads,
                ForcedFullWorkloads = forcedWorkloads,
                TransitionsLastStep = transitionsLastStep,
                TotalZoneTransitions = totalZoneTransitions,
                CurrentPrimaryZoneName = primaryCurrentZoneName,
                LastEvaluationMs = lastEvaluationMs
            };
        }

        private static bool IsZoneAlive(IRaptorZone zone)
        {
            if (zone == null)
                return false;

            if (zone is UnityEngine.Object unityObj && unityObj == null)
                return false;

            return zone.IsZoneValid;
        }

        private static bool IsWorkloadAlive(IRaptorZoneWorkload workload)
        {
            if (workload == null)
                return false;

            if (workload is UnityEngine.Object unityObj && unityObj == null)
                return false;

            return workload.IsWorkloadValid;
        }

        private int AcquireZoneSlotIndex()
        {
            if (freeZoneCount > 0)
                return freeZoneSlots[--freeZoneCount];

            if (zoneSlotCount >= zoneSlots.Length)
            {
                int newCap = zoneSlots.Length * 2;
                Array.Resize(ref zoneSlots, newCap);
                Array.Resize(ref freeZoneSlots, newCap);
            }

            return zoneSlotCount++;
        }

        private int AcquireWorkloadSlotIndex()
        {
            if (freeWorkloadCount > 0)
                return freeWorkloadSlots[--freeWorkloadCount];

            if (workloadSlotCount >= workloadSlots.Length)
            {
                int newCap = workloadSlots.Length * 2;
                Array.Resize(ref workloadSlots, newCap);
                Array.Resize(ref freeWorkloadSlots, newCap);
            }

            return workloadSlotCount++;
        }

        private void QueuePendingZoneRemoval(int slotIndex)
        {
            if (pendingZoneRemovalCount >= pendingZoneRemovals.Length)
                Array.Resize(ref pendingZoneRemovals, pendingZoneRemovals.Length * 2);

            pendingZoneRemovals[pendingZoneRemovalCount++] = slotIndex;
        }

        private void QueuePendingWorkloadRemoval(int slotIndex)
        {
            if (pendingWorkloadRemovalCount >= pendingWorkloadRemovals.Length)
                Array.Resize(ref pendingWorkloadRemovals, pendingWorkloadRemovals.Length * 2);

            pendingWorkloadRemovals[pendingWorkloadRemovalCount++] = slotIndex;
        }

        private void FlushPendingRemovals()
        {
            if (pendingZoneRemovalCount > 0)
            {
                for (int i = 0; i < pendingZoneRemovalCount; i++)
                    FinalizeZoneRemoval(pendingZoneRemovals[i]);

                pendingZoneRemovalCount = 0;
            }

            if (pendingWorkloadRemovalCount > 0)
            {
                for (int i = 0; i < pendingWorkloadRemovalCount; i++)
                    FinalizeWorkloadRemoval(pendingWorkloadRemovals[i]);

                pendingWorkloadRemovalCount = 0;
            }
        }

        private void FinalizeZoneRemoval(int slotIndex)
        {
            ref ZoneSlot slot = ref zoneSlots[slotIndex];
            if (!slot.inUse)
                return;

            int stIdx = (int)slot.currentState;
            if (stIdx >= 0 && stIdx < ZoneStateCount && stateCounts[stIdx] > 0)
                stateCounts[stIdx]--;

            int pos = slot.activePosition;
            int lastPos = activeZoneCount - 1;
            if (pos >= 0 && pos <= lastPos && activeZoneIndices[pos] == slotIndex)
            {
                if (pos != lastPos)
                {
                    int movedIdx = activeZoneIndices[lastPos];
                    activeZoneIndices[pos] = movedIdx;
                    zoneSlots[movedIdx].activePosition = pos;
                }
                activeZoneCount--;
            }

            slot.zone = null;
            slot.activePosition = -1;
            slot.inUse = false;
            slot.pendingRemoval = false;
            slot.isCurrent = false;
            slot.isConnected = false;
            slot.containsPlayer = false;
            slot.forcedFull = false;

            freeZoneSlots[freeZoneCount++] = slotIndex;
        }

        private void FinalizeWorkloadRemoval(int slotIndex)
        {
            ref ZoneWorkloadSlot slot = ref workloadSlots[slotIndex];
            if (!slot.inUse)
                return;

            if (slot.hasBoundSchedulerWorkload && scheduler.IsHandleValid(slot.boundSchedulerHandle))
                scheduler.Unregister(slot.boundSchedulerHandle);

            int pos = slot.activePosition;
            int lastPos = activeWorkloadCount - 1;
            if (pos >= 0 && pos <= lastPos && activeWorkloadIndices[pos] == slotIndex)
            {
                if (pos != lastPos)
                {
                    int movedIdx = activeWorkloadIndices[lastPos];
                    activeWorkloadIndices[pos] = movedIdx;
                    workloadSlots[movedIdx].activePosition = pos;
                }
                activeWorkloadCount--;
            }

            slot.workload = null;
            slot.explicitZone = null;
            slot.boundSchedulerHandle = RaptorWorkloadHandle.Invalid;
            slot.hasBoundSchedulerWorkload = false;
            slot.hasAppliedOnce = false;
            slot.activePosition = -1;
            slot.inUse = false;
            slot.pendingRemoval = false;

            freeWorkloadSlots[freeWorkloadCount++] = slotIndex;
        }
    }
}
