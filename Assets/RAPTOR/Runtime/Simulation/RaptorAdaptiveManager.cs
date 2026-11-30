using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace RAPTOR
{
    /// <summary>
    /// Manages registration, staggered perceptual scoring, hysteresis-guarded tier
    /// transitions (Full / Reduced / Lightweight / Dormant), and safe cleanup/restoration
    /// for <see cref="IRaptorAdaptiveEntity"/> instances.
    /// </summary>
    public sealed class RaptorAdaptiveManager : IRaptorWorkload, IRaptorManagedSystem, IRaptorRestorable
    {
        private const int DefaultCapacity = 32;
        private const int TierCount = 4;

        private static readonly ProfilerMarker AdaptiveTickMarker = new ProfilerMarker("RAPTOR.Adaptive.Evaluate");
        private static readonly ProfilerMarker AdaptiveRestoreMarker = new ProfilerMarker("RAPTOR.Adaptive.RestoreAll");

        private struct EntitySlot
        {
            public IRaptorAdaptiveEntity entity;
            public RaptorWorkloadHandle boundWorkloadHandle;
            public RaptorSimulationTier currentTier;
            public float lastScore;
            public float lastDistance;
            public float lastTierChangeTime;
            public float lastVisibilityCheckTime;
            public bool cachedVisible;
            public bool hasVisibilitySample;
            public bool hasBoundWorkload;
            public int version;
            public int activePosition;
            public bool inUse;
            public bool pendingRemoval;
        }

        private readonly RaptorBudgetManager scheduler;
        private readonly RaptorPerceptualScorer scorer;
        private readonly IRaptorTimeProvider timeProvider;
        private readonly Dictionary<IRaptorAdaptiveEntity, RaptorAdaptiveHandle> handleByEntity =
            new Dictionary<IRaptorAdaptiveEntity, RaptorAdaptiveHandle>(DefaultCapacity);

        private EntitySlot[] slots;
        private int[] freeSlots;
        private int freeCount;
        private int slotCount;

        private int[] activeIndices;
        private int activeCount;
        private int evaluationCursor;

        private int[] pendingRemovalSlots;
        private int pendingRemovalCount;
        private bool isEvaluating;

        private readonly int[] tierCounts = new int[TierCount];
        private long totalTierTransitions;
        private int transitionsLastStep;
        private int visibilityChecksLastStep;
        private double lastEvaluationMs;

        private RaptorWorkloadHandle selfWorkloadHandle = RaptorWorkloadHandle.Invalid;
        private RaptorZoneManager boundZoneManager;
        private RaptorProfileData currentProfile;
        private RaptorPerceptualObserver currentObserver;
        private RaptorAdaptiveStats lastStats;
        private float lastEvaluateTime;
        private bool hasProfile;
        private bool raptorSystemEnabled = true;

        public string WorkloadName => "RAPTOR.AdaptiveManager";
        public string SystemName => "RAPTOR.AdaptiveSimulation";

        public int RegisteredEntityCount => activeCount;
        public RaptorAdaptiveStats LastStats => lastStats;
        public RaptorPerceptualScorer Scorer => scorer;

        public RaptorAdaptiveManager(
            RaptorBudgetManager budgetManager,
            IRaptorVisibilityQuery customVisibilityQuery = null,
            IRaptorTimeProvider customTimeProvider = null,
            int initialCapacity = DefaultCapacity)
        {
            scheduler = budgetManager ?? throw new ArgumentNullException(nameof(budgetManager));
            scorer = new RaptorPerceptualScorer(customVisibilityQuery);
            timeProvider = customTimeProvider ?? budgetManager.TimeProvider ?? new RaptorStopwatchTimeProvider();

            int cap = initialCapacity > 8 ? initialCapacity : DefaultCapacity;
            slots = new EntitySlot[cap];
            freeSlots = new int[cap];
            activeIndices = new int[cap];
            pendingRemovalSlots = new int[16];

            currentProfile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            hasProfile = true;
        }

        /// <summary>
        /// Registers <see cref="RaptorAdaptiveManager"/> itself as a budgeted periodic workload
        /// inside <see cref="RaptorBudgetManager"/>. Safe to call once; idempotent if already bound.
        /// </summary>
        public RaptorWorkloadHandle BindToScheduler(in RaptorProfileData profile)
        {
            currentProfile = profile;
            currentProfile.Validate();
            hasProfile = true;

            if (scheduler.IsHandleValid(selfWorkloadHandle))
            {
                scheduler.SetInterval(
                    selfWorkloadHandle,
                    currentProfile.adaptiveSimulation.evaluationIntervalSeconds,
                    currentProfile.adaptiveSimulation.adaptiveMaxDeferralSeconds);
                return selfWorkloadHandle;
            }

            selfWorkloadHandle = scheduler.Register(
                this,
                RaptorWorkloadPriority.High,
                currentProfile.adaptiveSimulation.evaluationIntervalSeconds,
                currentProfile.adaptiveSimulation.adaptiveMaxDeferralSeconds,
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
                    currentProfile.adaptiveSimulation.evaluationIntervalSeconds,
                    currentProfile.adaptiveSimulation.adaptiveMaxDeferralSeconds);
            }

            // Refresh existing entities' workload cadence to reflect new profile intervals cleanly.
            for (int i = 0; i < activeCount; i++)
            {
                int idx = activeIndices[i];
                ref EntitySlot slot = ref slots[idx];
                if (!slot.inUse || slot.pendingRemoval || !slot.hasBoundWorkload || !IsEntityAlive(slot.entity))
                    continue;

                ApplyTierToBoundWorkload(ref slot, slot.currentTier, currentProfile.adaptiveSimulation);
            }
        }

        public void SetObserver(RaptorPerceptualObserver observer)
        {
            currentObserver = observer;
        }

        /// <summary>
        /// Optionally attaches a <see cref="RaptorZoneManager"/> so adaptive entities implementing
        /// <see cref="IRaptorZoneMember"/> receive configurable zone relevance boosts cleanly.
        /// </summary>
        public void BindZoneManager(RaptorZoneManager zoneManager)
        {
            boundZoneManager = zoneManager;
        }

        public RaptorAdaptiveHandle RegisterEntity(IRaptorAdaptiveEntity entity, bool registerAdaptiveWorkload = true)
        {
            if (entity == null)
                throw new ArgumentNullException(nameof(entity));

            if (!IsEntityAlive(entity))
                return RaptorAdaptiveHandle.Invalid;

            if (handleByEntity.TryGetValue(entity, out RaptorAdaptiveHandle existing) && IsHandleValid(existing))
                return existing;

            int slotIndex = AcquireSlotIndex();
            ref EntitySlot slot = ref slots[slotIndex];

            int nextVersion = slot.version + 1;
            if (nextVersion <= 0)
                nextVersion = 1;

            RaptorWorkloadHandle workloadHandle = RaptorWorkloadHandle.Invalid;
            bool hasWorkload = false;
            IRaptorWorkload workload = registerAdaptiveWorkload ? entity.AdaptiveWorkload : null;
            if (workload != null)
            {
                float fullInterval = hasProfile ? currentProfile.adaptiveSimulation.fullIntervalSeconds : 0f;
                workloadHandle = scheduler.Register(
                    workload,
                    entity.BasePriority,
                    fullInterval,
                    0f,
                    startEnabled: true,
                    runOnFirstDueTick: true);
                hasWorkload = workloadHandle.IsValid;
            }

            slot.entity = entity;
            slot.boundWorkloadHandle = workloadHandle;
            slot.hasBoundWorkload = hasWorkload;
            slot.currentTier = RaptorSimulationTier.Full;
            slot.lastScore = 1f;
            slot.lastDistance = 0f;
            slot.lastTierChangeTime = -1000f; // Allow initial transition without artificial cooldown block
            slot.lastVisibilityCheckTime = -1000f;
            slot.cachedVisible = true;
            slot.hasVisibilitySample = false;
            slot.version = nextVersion;
            slot.inUse = true;
            slot.pendingRemoval = false;

            if (activeCount >= activeIndices.Length)
                Array.Resize(ref activeIndices, activeIndices.Length * 2);

            slot.activePosition = activeCount;
            activeIndices[activeCount++] = slotIndex;
            tierCounts[(int)RaptorSimulationTier.Full]++;

            RaptorAdaptiveHandle handle = new RaptorAdaptiveHandle(slotIndex, nextVersion);
            handleByEntity[entity] = handle;
            RefreshStatsSummary();
            return handle;
        }

        public bool UnregisterEntity(RaptorAdaptiveHandle handle)
        {
            if (!IsHandleValid(handle))
                return false;

            int idx = handle.Index;
            ref EntitySlot slot = ref slots[idx];

            if (slot.entity != null)
                handleByEntity.Remove(slot.entity);

            slot.version++;
            if (slot.version <= 0)
                slot.version = 1;

            if (isEvaluating)
            {
                if (!slot.pendingRemoval)
                {
                    slot.pendingRemoval = true;
                    QueuePendingRemoval(idx);
                }
                return true;
            }

            FinalizeRemoval(idx);
            RefreshStatsSummary();
            return true;
        }

        public bool UnregisterEntity(IRaptorAdaptiveEntity entity)
        {
            if (entity == null)
                return false;

            if (handleByEntity.TryGetValue(entity, out RaptorAdaptiveHandle handle))
                return UnregisterEntity(handle);

            return false;
        }

        public bool IsHandleValid(RaptorAdaptiveHandle handle)
        {
            return handle.Index >= 0 &&
                   handle.Index < slotCount &&
                   slots[handle.Index].inUse &&
                   !slots[handle.Index].pendingRemoval &&
                   slots[handle.Index].version == handle.Version;
        }

        /// <summary>
        /// Immediately wakes an adaptive entity's bound workload (e.g. upon an external event
        /// while in Dormant/Lightweight tier) without forcing permanent tier changes unless
        /// <see cref="IRaptorAdaptiveEntity.ForceFullSimulation"/> is set.
        /// </summary>
        public bool RequestEntityWakeup(RaptorAdaptiveHandle handle)
        {
            if (!IsHandleValid(handle))
                return false;

            ref EntitySlot slot = ref slots[handle.Index];
            if (!slot.hasBoundWorkload || !scheduler.IsHandleValid(slot.boundWorkloadHandle))
                return false;

            scheduler.SetEnabled(slot.boundWorkloadHandle, true);
            return scheduler.RequestImmediateExecution(slot.boundWorkloadHandle);
        }

        public bool TryGetEntityDiagnostics(RaptorAdaptiveHandle handle, out RaptorEntityDiagnostics diagnostics)
        {
            if (!IsHandleValid(handle))
            {
                diagnostics = default;
                return false;
            }

            ref EntitySlot slot = ref slots[handle.Index];
            bool valid = IsEntityAlive(slot.entity);
            diagnostics = new RaptorEntityDiagnostics
            {
                Handle = handle,
                EntityName = valid ? slot.entity.EntityName : "<Destroyed>",
                CurrentTier = slot.currentTier,
                LastScore = slot.lastScore,
                LastDistance = slot.lastDistance,
                LastVisible = slot.cachedVisible,
                ForcedFull = valid && slot.entity.ForceFullSimulation,
                LastTierChangeTime = slot.lastTierChangeTime,
                HasBoundWorkload = slot.hasBoundWorkload
            };
            return true;
        }

        public bool TryGetEntityDiagnostics(IRaptorAdaptiveEntity entity, out RaptorEntityDiagnostics diagnostics)
        {
            if (entity != null && handleByEntity.TryGetValue(entity, out RaptorAdaptiveHandle handle))
                return TryGetEntityDiagnostics(handle, out diagnostics);

            diagnostics = default;
            return false;
        }

        public int GetEntityDiagnosticsBatch(RaptorEntityDiagnostics[] buffer)
        {
            if (buffer == null || buffer.Length == 0)
                return 0;

            int written = 0;
            for (int i = 0; i < activeCount && written < buffer.Length; i++)
            {
                int slotIdx = activeIndices[i];
                ref EntitySlot slot = ref slots[slotIdx];
                if (!slot.inUse || slot.pendingRemoval)
                    continue;

                bool valid = IsEntityAlive(slot.entity);
                buffer[written++] = new RaptorEntityDiagnostics
                {
                    Handle = new RaptorAdaptiveHandle(slotIdx, slot.version),
                    EntityName = valid ? slot.entity.EntityName : "<Destroyed>",
                    CurrentTier = slot.currentTier,
                    LastScore = slot.lastScore,
                    LastDistance = slot.lastDistance,
                    LastVisible = slot.cachedVisible,
                    ForcedFull = valid && slot.entity.ForceFullSimulation,
                    LastTierChangeTime = slot.lastTierChangeTime,
                    HasBoundWorkload = slot.hasBoundWorkload
                };
            }
            return written;
        }

        /// <summary>
        /// Scheduler callback invoked periodically by <see cref="RaptorBudgetManager"/>.
        /// </summary>
        public void ExecuteWorkload(float elapsedSinceLastRun)
        {
            float evalTime = scheduler.LastTickTime;
            EvaluateStep(evalTime, in currentObserver, in currentProfile);
        }

        /// <summary>
        /// Evaluates a staggered batch (or all active entities when cap is 0) at explicit time
        /// and observer state. Safe for both runtime and deterministic EditMode tests.
        /// </summary>
        public RaptorAdaptiveStats EvaluateStep(
            float unscaledTime,
            in RaptorPerceptualObserver observer,
            in RaptorProfileData profile)
        {
            using (AdaptiveTickMarker.Auto())
            {
                long startTicks = timeProvider.GetTimestamp();

                currentObserver = observer;
                currentProfile = profile;
                currentProfile.Validate();
                hasProfile = true;
                lastEvaluateTime = unscaledTime;

                transitionsLastStep = 0;
                visibilityChecksLastStep = 0;

                if (activeCount == 0)
                {
                    lastEvaluationMs = timeProvider.TicksToMilliseconds(timeProvider.GetTimestamp() - startTicks);
                    RefreshStatsSummary();
                    return lastStats;
                }

                RaptorAdaptiveSimulationSettings sim = currentProfile.adaptiveSimulation;
                RaptorPerceptualScoringSettings scoreCfg = currentProfile.perceptualScoring;

                int maxPerStep = sim.maxEntitiesEvaluatedPerStep;
                int batchSize = (maxPerStep > 0 && maxPerStep < activeCount) ? maxPerStep : activeCount;
                int startCursor = evaluationCursor % activeCount;
                int visibilityBudget = scoreCfg.maxVisibilityChecksPerEvaluation;
                int lastVisitedPos = startCursor;
                int lastVisibilityPos = startCursor;
                bool anyVisibilityChecked = false;

                isEvaluating = true;
                try
                {
                    for (int i = 0; i < batchSize; i++)
                    {
                        int pos = (startCursor + i) % activeCount;
                        lastVisitedPos = pos;
                        int slotIndex = activeIndices[pos];
                        ref EntitySlot slot = ref slots[slotIndex];

                        if (!slot.inUse || slot.pendingRemoval)
                            continue;

                        if (!IsEntityAlive(slot.entity))
                        {
                            if (slot.entity != null)
                                handleByEntity.Remove(slot.entity);

                            slot.pendingRemoval = true;
                            QueuePendingRemoval(slotIndex);
                            continue;
                        }

                        int prevVisBudget = visibilityBudget;
                        RaptorPerceptualScoreResult result = scorer.Evaluate(
                            slot.entity,
                            in observer,
                            in scoreCfg,
                            unscaledTime,
                            ref slot.cachedVisible,
                            ref slot.lastVisibilityCheckTime,
                            ref slot.hasVisibilitySample,
                            ref visibilityBudget);

                        if (visibilityBudget != prevVisBudget)
                        {
                            visibilityChecksLastStep += (prevVisBudget - visibilityBudget);
                            lastVisibilityPos = pos;
                            anyVisibilityChecked = true;
                        }

                        float effectiveScore = result.finalScore;
                        if (boundZoneManager != null &&
                            !result.forcedFull &&
                            slot.entity is IRaptorZoneMember zoneMember)
                        {
                            float zoneBoost = boundZoneManager.GetAdaptiveScoreBoost(
                                zoneMember.AssignedZone,
                                in currentProfile.zoneSimulation);
                            if (zoneBoost > 0f)
                                effectiveScore = Mathf.Clamp01(effectiveScore + zoneBoost);
                        }

                        slot.lastScore = effectiveScore;
                        slot.lastDistance = result.distance;

                        RaptorSimulationTier nextTier = DetermineNextTier(
                            slot.currentTier,
                            effectiveScore,
                            result.forcedFull,
                            unscaledTime - slot.lastTierChangeTime,
                            in sim);

                        if (nextTier != slot.currentTier)
                        {
                            TransitionSlotTier(ref slot, nextTier, effectiveScore, unscaledTime, in sim);
                        }
                    }
                }
                finally
                {
                    isEvaluating = false;
                    FlushPendingRemovals();
                }

                if (activeCount > 0)
                {
                    if (batchSize < activeCount)
                        evaluationCursor = (lastVisitedPos + 1) % activeCount;
                    else if (anyVisibilityChecked)
                        evaluationCursor = (lastVisibilityPos + 1) % activeCount;
                    else
                        evaluationCursor = (startCursor + 1) % activeCount;
                }
                else
                {
                    evaluationCursor = 0;
                }

                lastEvaluationMs = timeProvider.TicksToMilliseconds(timeProvider.GetTimestamp() - startTicks);
                RefreshStatsSummary();
                return lastStats;
            }
        }

        public static RaptorSimulationTier DetermineNextTier(
            RaptorSimulationTier currentTier,
            float score,
            bool forcedFull,
            float timeSinceLastChange,
            in RaptorAdaptiveSimulationSettings settings)
        {
            if (forcedFull)
                return RaptorSimulationTier.Full;

            RaptorSimulationTier rawTier;
            if (score >= settings.fullThreshold)
                rawTier = RaptorSimulationTier.Full;
            else if (score >= settings.reducedThreshold)
                rawTier = RaptorSimulationTier.Reduced;
            else if (score >= settings.lightweightThreshold)
                rawTier = RaptorSimulationTier.Lightweight;
            else
                rawTier = RaptorSimulationTier.Dormant;

            if (rawTier == currentTier)
                return currentTier;

            // Upgrade path (lower enum numeric = higher simulation fidelity)
            if (rawTier < currentTier)
            {
                return timeSinceLastChange >= settings.upgradeCooldownSeconds ? rawTier : currentTier;
            }

            // Downgrade path: respect downgrade cooldown and asymmetric hysteresis margin per tier boundary
            if (timeSinceLastChange < settings.downgradeCooldownSeconds)
                return currentTier;

            float margin = settings.scoreHysteresisMargin;
            if (currentTier == RaptorSimulationTier.Full && score >= settings.fullThreshold - margin)
                return RaptorSimulationTier.Full;

            if (currentTier <= RaptorSimulationTier.Reduced && score >= settings.reducedThreshold - margin)
                return RaptorSimulationTier.Reduced;

            if (currentTier <= RaptorSimulationTier.Lightweight && score >= settings.lightweightThreshold - margin)
                return RaptorSimulationTier.Lightweight;

            return RaptorSimulationTier.Dormant;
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
        /// Restores every live registered entity and its bound scheduler workload back to
        /// <see cref="RaptorSimulationTier.Full"/> so disabling RAPTOR never leaves adaptive
        /// entities throttled or dormant.
        /// </summary>
        public void RestoreManagedState()
        {
            using (AdaptiveRestoreMarker.Auto())
            {
                RaptorAdaptiveSimulationSettings sim = currentProfile.adaptiveSimulation;
                isEvaluating = true;
                try
                {
                    for (int i = 0; i < activeCount; i++)
                    {
                        int idx = activeIndices[i];
                        ref EntitySlot slot = ref slots[idx];
                        if (!slot.inUse || slot.pendingRemoval)
                            continue;

                        if (!IsEntityAlive(slot.entity))
                        {
                            if (slot.entity != null)
                                handleByEntity.Remove(slot.entity);
                            slot.pendingRemoval = true;
                            QueuePendingRemoval(idx);
                            continue;
                        }

                        if (slot.hasBoundWorkload && scheduler.IsHandleValid(slot.boundWorkloadHandle))
                        {
                            scheduler.SetEnabled(slot.boundWorkloadHandle, true);
                            scheduler.SetPriority(slot.boundWorkloadHandle, slot.entity.BasePriority);
                            scheduler.SetInterval(slot.boundWorkloadHandle, sim.fullIntervalSeconds);
                        }

                        if (slot.currentTier != RaptorSimulationTier.Full)
                        {
                            RaptorSimulationTier oldTier = slot.currentTier;
                            tierCounts[(int)oldTier]--;
                            slot.currentTier = RaptorSimulationTier.Full;
                            tierCounts[(int)RaptorSimulationTier.Full]++;
                            slot.entity.OnSimulationTierChanged(oldTier, RaptorSimulationTier.Full, slot.lastScore);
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

        private void TransitionSlotTier(
            ref EntitySlot slot,
            RaptorSimulationTier newTier,
            float score,
            float unscaledTime,
            in RaptorAdaptiveSimulationSettings sim)
        {
            RaptorSimulationTier oldTier = slot.currentTier;
            tierCounts[(int)oldTier]--;
            slot.currentTier = newTier;
            tierCounts[(int)newTier]++;
            slot.lastTierChangeTime = unscaledTime;

            transitionsLastStep++;
            totalTierTransitions++;

            if (slot.hasBoundWorkload)
            {
                ApplyTierToBoundWorkload(ref slot, newTier, in sim);
                if (oldTier == RaptorSimulationTier.Dormant && newTier < oldTier &&
                    scheduler.IsHandleValid(slot.boundWorkloadHandle))
                {
                    scheduler.RequestImmediateExecution(slot.boundWorkloadHandle);
                }
            }

            slot.entity.OnSimulationTierChanged(oldTier, newTier, score);
        }

        private void ApplyTierToBoundWorkload(
            ref EntitySlot slot,
            RaptorSimulationTier tier,
            in RaptorAdaptiveSimulationSettings sim)
        {
            if (!scheduler.IsHandleValid(slot.boundWorkloadHandle))
                return;

            RaptorWorkloadPriority basePrio = slot.entity.BasePriority;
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

            scheduler.SetEnabled(slot.boundWorkloadHandle, shouldEnable);
            scheduler.SetPriority(slot.boundWorkloadHandle, mappedPriority);
            scheduler.SetInterval(slot.boundWorkloadHandle, interval);
        }

        private void RefreshStatsSummary()
        {
            int forcedCount = 0;
            float sumScore = 0f;
            float minScore = activeCount > 0 ? float.MaxValue : 0f;
            float maxScore = 0f;
            int liveCount = 0;

            for (int i = 0; i < activeCount; i++)
            {
                int idx = activeIndices[i];
                ref EntitySlot slot = ref slots[idx];
                if (!slot.inUse || slot.pendingRemoval)
                    continue;

                liveCount++;
                if (IsEntityAlive(slot.entity) && slot.entity.ForceFullSimulation)
                    forcedCount++;

                sumScore += slot.lastScore;
                if (slot.lastScore < minScore) minScore = slot.lastScore;
                if (slot.lastScore > maxScore) maxScore = slot.lastScore;
            }

            lastStats = new RaptorAdaptiveStats
            {
                RegisteredEntities = liveCount,
                FullCount = tierCounts[(int)RaptorSimulationTier.Full],
                ReducedCount = tierCounts[(int)RaptorSimulationTier.Reduced],
                LightweightCount = tierCounts[(int)RaptorSimulationTier.Lightweight],
                DormantCount = tierCounts[(int)RaptorSimulationTier.Dormant],
                ForcedFullCount = forcedCount,
                TransitionsLastStep = transitionsLastStep,
                TotalTierTransitions = totalTierTransitions,
                VisibilityChecksLastStep = visibilityChecksLastStep,
                AverageRelevanceScore = liveCount > 0 ? sumScore / liveCount : 0f,
                MinRelevanceScore = liveCount > 0 ? minScore : 0f,
                MaxRelevanceScore = liveCount > 0 ? maxScore : 0f,
                LastEvaluationMs = lastEvaluationMs
            };
        }

        private static bool IsEntityAlive(IRaptorAdaptiveEntity entity)
        {
            if (entity == null)
                return false;

            if (entity is UnityEngine.Object unityObj && unityObj == null)
                return false;

            return entity.IsEntityValid;
        }

        private int AcquireSlotIndex()
        {
            if (freeCount > 0)
                return freeSlots[--freeCount];

            if (slotCount >= slots.Length)
            {
                int newCap = slots.Length * 2;
                Array.Resize(ref slots, newCap);
                Array.Resize(ref freeSlots, newCap);
            }

            return slotCount++;
        }

        private void QueuePendingRemoval(int slotIndex)
        {
            if (pendingRemovalCount >= pendingRemovalSlots.Length)
                Array.Resize(ref pendingRemovalSlots, pendingRemovalSlots.Length * 2);

            pendingRemovalSlots[pendingRemovalCount++] = slotIndex;
        }

        private void FlushPendingRemovals()
        {
            if (pendingRemovalCount == 0)
                return;

            for (int i = 0; i < pendingRemovalCount; i++)
            {
                FinalizeRemoval(pendingRemovalSlots[i]);
            }
            pendingRemovalCount = 0;
        }

        private void FinalizeRemoval(int slotIndex)
        {
            ref EntitySlot slot = ref slots[slotIndex];
            if (!slot.inUse)
                return;

            int tierIdx = (int)slot.currentTier;
            if (tierIdx >= 0 && tierIdx < TierCount && tierCounts[tierIdx] > 0)
                tierCounts[tierIdx]--;

            if (slot.hasBoundWorkload && scheduler.IsHandleValid(slot.boundWorkloadHandle))
                scheduler.Unregister(slot.boundWorkloadHandle);

            int pos = slot.activePosition;
            int lastPos = activeCount - 1;
            if (pos >= 0 && pos <= lastPos && activeIndices[pos] == slotIndex)
            {
                if (pos != lastPos)
                {
                    int movedIdx = activeIndices[lastPos];
                    activeIndices[pos] = movedIdx;
                    slots[movedIdx].activePosition = pos;
                }
                activeCount--;
                if (activeCount == 0)
                    evaluationCursor = 0;
                else if (evaluationCursor >= activeCount)
                    evaluationCursor = 0;
            }

            slot.entity = null;
            slot.boundWorkloadHandle = RaptorWorkloadHandle.Invalid;
            slot.hasBoundWorkload = false;
            slot.activePosition = -1;
            slot.inUse = false;
            slot.pendingRemoval = false;

            freeSlots[freeCount++] = slotIndex;
        }
    }
}
