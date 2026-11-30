using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace RAPTOR
{
    /// <summary>
    /// Adaptive scheduler and coordinator for explicitly registered non-primary camera workloads
    /// (mirrors, secondary RenderTexture cameras, auxiliary reflection cameras).
    /// Protects primary gameplay/player cameras with hard ForceFull guards and restores exact
    /// original camera/RenderTexture states on unregistration or RAPTOR disable.
    /// </summary>
    public sealed class RaptorCameraManager : IRaptorWorkload, IRaptorManagedSystem, IRaptorRestorable
    {
        private const int DefaultCapacity = 16;
        private const int TierCount = 4;

        private static readonly ProfilerMarker CameraEvaluateMarker = new ProfilerMarker("RAPTOR.Cameras.Evaluate");
        private static readonly ProfilerMarker CameraRestoreMarker = new ProfilerMarker("RAPTOR.Cameras.RestoreAll");

        private sealed class CameraRenderWorkloadProxy : IRaptorWorkload
        {
            private readonly RaptorCameraManager owner;
            internal int slotIndex;
            internal int slotVersion;

            public CameraRenderWorkloadProxy(RaptorCameraManager manager)
            {
                owner = manager;
            }

            public string WorkloadName => owner.GetProxyWorkloadName(slotIndex, slotVersion);

            public void ExecuteWorkload(float elapsedSinceLastRun)
            {
                owner.ExecuteCameraRenderSlot(slotIndex, slotVersion, elapsedSinceLastRun);
            }
        }

        private struct CameraSlot
        {
            public IRaptorCameraWorkload workload;
            public CameraRenderWorkloadProxy proxy;
            public RaptorWorkloadHandle schedulerHandle;
            public RaptorSimulationTier currentTier;
            public RaptorCameraRenderAction currentAction;
            public float lastScore;
            public float lastDistance;
            public float currentIntervalSeconds;
            public float currentResolutionScale;
            public float lastTierChangeTime;
            public long scheduledUpdates;
            public long skippedUpdates;
            public long transitions;
            public long hzWindowStartUpdates;
            public float hzWindowStartTime;
            public float effectiveHz;
            public int version;
            public int activePosition;
            public bool inUse;
            public bool pendingRemoval;
            public bool hasEvaluatedOnce;
            public bool forcedFull;
            public bool lastVisible;
        }

        private readonly RaptorBudgetManager scheduler;
        private readonly IRaptorTimeProvider timeProvider;
        private readonly Dictionary<IRaptorCameraWorkload, RaptorCameraHandle> handleByWorkload =
            new Dictionary<IRaptorCameraWorkload, RaptorCameraHandle>(DefaultCapacity);

        private CameraSlot[] slots;
        private int[] freeSlots;
        private int freeCount;
        private int slotCount;
        private int[] activeIndices;
        private int activeCount;
        private int[] pendingRemovals;
        private int pendingRemovalCount;

        private readonly int[] tierCounts = new int[TierCount];

        private RaptorZoneManager zoneManager;
        private RaptorPerceptualObserver currentObserver;
        private Camera protectedPrimaryCamera;
        private RaptorProfileData currentProfile;
        private RaptorWorkloadHandle selfWorkloadHandle = RaptorWorkloadHandle.Invalid;
        private bool raptorSystemEnabled = true;
        private bool isEvaluating;

        private int transitionsLastStep;
        private long totalTransitions;
        private long totalScheduledUpdates;
        private long totalSkippedUpdates;
        private double lastEvaluationMs;
        private RaptorCameraStats lastStats;

        public string WorkloadName => "RAPTOR.CameraManager";
        public string SystemName => "RAPTOR.CameraOptimization";

        public int RegisteredCameraCount => activeCount;
        public RaptorCameraStats LastStats => lastStats;

        public RaptorCameraManager(
            RaptorBudgetManager budgetManager,
            IRaptorTimeProvider customTimeProvider = null,
            int initialCapacity = DefaultCapacity)
        {
            scheduler = budgetManager ?? throw new ArgumentNullException(nameof(budgetManager));
            timeProvider = customTimeProvider ?? budgetManager.TimeProvider ?? new RaptorStopwatchTimeProvider();

            int cap = initialCapacity > 4 ? initialCapacity : DefaultCapacity;
            slots = new CameraSlot[cap];
            freeSlots = new int[cap];
            activeIndices = new int[cap];
            pendingRemovals = new int[8];

            currentProfile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
        }

        public void BindZoneManager(RaptorZoneManager manager)
        {
            zoneManager = manager;
        }

        public void SetProtectedPrimaryCamera(Camera primaryCamera)
        {
            protectedPrimaryCamera = primaryCamera;
        }

        public void SetObserver(RaptorPerceptualObserver observer)
        {
            currentObserver = observer;
        }

        public RaptorWorkloadHandle BindToScheduler(in RaptorProfileData profile)
        {
            currentProfile = profile;
            currentProfile.Validate();

            if (scheduler.IsHandleValid(selfWorkloadHandle))
            {
                scheduler.SetInterval(
                    selfWorkloadHandle,
                    currentProfile.cameraOptimization.evaluationIntervalSeconds,
                    currentProfile.cameraOptimization.maxDeferralSeconds);
                return selfWorkloadHandle;
            }

            selfWorkloadHandle = scheduler.Register(
                this,
                RaptorWorkloadPriority.Normal,
                currentProfile.cameraOptimization.evaluationIntervalSeconds,
                currentProfile.cameraOptimization.maxDeferralSeconds,
                startEnabled: raptorSystemEnabled,
                runOnFirstDueTick: true);

            return selfWorkloadHandle;
        }

        public void UpdateProfile(in RaptorProfileData profile)
        {
            currentProfile = profile;
            currentProfile.Validate();

            if (scheduler.IsHandleValid(selfWorkloadHandle))
            {
                scheduler.SetInterval(
                    selfWorkloadHandle,
                    currentProfile.cameraOptimization.evaluationIntervalSeconds,
                    currentProfile.cameraOptimization.maxDeferralSeconds);
            }

            for (int i = 0; i < activeCount; i++)
            {
                int idx = activeIndices[i];
                ref CameraSlot slot = ref slots[idx];
                if (!slot.inUse || slot.pendingRemoval || !slot.hasEvaluatedOnce)
                    continue;

                if (!IsWorkloadAlive(slot.workload))
                    continue;

                ApplyTierConfiguration(ref slot, slot.currentTier, slot.lastScore, in currentProfile.cameraOptimization);
            }
        }

        public RaptorCameraHandle RegisterCamera(IRaptorCameraWorkload workload)
        {
            if (workload == null)
                throw new ArgumentNullException(nameof(workload));

            if (!IsWorkloadAlive(workload))
                return RaptorCameraHandle.Invalid;

            if (handleByWorkload.TryGetValue(workload, out RaptorCameraHandle existing) && IsHandleValid(existing))
                return existing;

            int slotIndex = AcquireSlotIndex();
            ref CameraSlot slot = ref slots[slotIndex];

            int nextVersion = slot.version + 1;
            if (nextVersion <= 0)
                nextVersion = 1;

            if (slot.proxy == null)
                slot.proxy = new CameraRenderWorkloadProxy(this);
            slot.proxy.slotIndex = slotIndex;
            slot.proxy.slotVersion = nextVersion;

            float now = scheduler.LastTickTime;
            slot.workload = workload;
            slot.currentTier = RaptorSimulationTier.Full;
            slot.currentAction = RaptorCameraRenderAction.FullContinuous;
            slot.lastScore = 1f;
            slot.lastDistance = 0f;
            slot.currentIntervalSeconds = currentProfile.cameraOptimization.fullIntervalSeconds;
            slot.currentResolutionScale = 1f;
            slot.lastTierChangeTime = -1000f;
            slot.scheduledUpdates = 0L;
            slot.skippedUpdates = 0L;
            slot.transitions = 0L;
            slot.hzWindowStartUpdates = 0L;
            slot.hzWindowStartTime = now;
            slot.effectiveHz = 0f;
            slot.version = nextVersion;
            slot.inUse = true;
            slot.pendingRemoval = false;
            slot.hasEvaluatedOnce = false;
            slot.forcedFull = IsSafetyProtected(workload);
            slot.lastVisible = workload.IsVisibleToObserver;

            slot.schedulerHandle = scheduler.Register(
                slot.proxy,
                workload.BasePriority,
                currentProfile.cameraOptimization.fullIntervalSeconds,
                currentProfile.cameraOptimization.maxDeferralSeconds,
                startEnabled: false,
                runOnFirstDueTick: false,
                currentUnscaledTime: now);

            if (activeCount >= activeIndices.Length)
                Array.Resize(ref activeIndices, activeIndices.Length * 2);

            slot.activePosition = activeCount;
            activeIndices[activeCount++] = slotIndex;
            tierCounts[(int)RaptorSimulationTier.Full]++;

            RaptorCameraHandle handle = new RaptorCameraHandle(slotIndex, nextVersion);
            handleByWorkload[workload] = handle;
            RefreshStatsSummary();
            return handle;
        }

        public bool UnregisterCamera(RaptorCameraHandle handle)
        {
            if (!IsHandleValid(handle))
                return false;

            int idx = handle.Index;
            ref CameraSlot slot = ref slots[idx];

            if (IsWorkloadAlive(slot.workload))
                slot.workload.RestoreCameraState();

            if (slot.workload != null)
                handleByWorkload.Remove(slot.workload);

            if (scheduler.IsHandleValid(slot.schedulerHandle))
                scheduler.Unregister(slot.schedulerHandle);
            slot.schedulerHandle = RaptorWorkloadHandle.Invalid;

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

        public bool UnregisterCamera(IRaptorCameraWorkload workload)
        {
            if (workload == null)
                return false;

            if (handleByWorkload.TryGetValue(workload, out RaptorCameraHandle handle))
                return UnregisterCamera(handle);

            return false;
        }

        public bool IsHandleValid(RaptorCameraHandle handle)
        {
            return handle.Index >= 0 &&
                   handle.Index < slotCount &&
                   slots[handle.Index].inUse &&
                   !slots[handle.Index].pendingRemoval &&
                   slots[handle.Index].version == handle.Version;
        }

        /// <summary>
        /// Immediately forces an immediate render tick (if in throttled manual mode) for events
        /// such as scene lighting changes or nearby mirror interaction without waiting for interval expiry.
        /// </summary>
        public bool RequestImmediateRefresh(RaptorCameraHandle handle)
        {
            if (!IsHandleValid(handle))
                return false;

            ref CameraSlot slot = ref slots[handle.Index];
            if (slot.currentTier == RaptorSimulationTier.Full)
                return false;

            if (!scheduler.IsHandleValid(slot.schedulerHandle))
                return false;

            scheduler.SetEnabled(slot.schedulerHandle, true);
            return scheduler.RequestImmediateExecution(slot.schedulerHandle);
        }

        public bool TryGetCameraDiagnostics(RaptorCameraHandle handle, out RaptorCameraDiagnostics diagnostics)
        {
            if (!IsHandleValid(handle))
            {
                diagnostics = default;
                return false;
            }

            ref CameraSlot slot = ref slots[handle.Index];
            diagnostics = BuildDiagnosticSnapshot(handle, ref slot);
            return true;
        }

        public bool TryGetCameraDiagnostics(IRaptorCameraWorkload workload, out RaptorCameraDiagnostics diagnostics)
        {
            if (workload != null && handleByWorkload.TryGetValue(workload, out RaptorCameraHandle handle))
                return TryGetCameraDiagnostics(handle, out diagnostics);

            diagnostics = default;
            return false;
        }

        public int GetCameraDiagnosticsBatch(RaptorCameraDiagnostics[] buffer)
        {
            if (buffer == null || buffer.Length == 0)
                return 0;

            int written = 0;
            for (int i = 0; i < activeCount && written < buffer.Length; i++)
            {
                int slotIdx = activeIndices[i];
                ref CameraSlot slot = ref slots[slotIdx];
                if (!slot.inUse || slot.pendingRemoval)
                    continue;

                RaptorCameraHandle handle = new RaptorCameraHandle(slotIdx, slot.version);
                buffer[written++] = BuildDiagnosticSnapshot(handle, ref slot);
            }
            return written;
        }

        public void ExecuteWorkload(float elapsedSinceLastRun)
        {
            EvaluateStep(scheduler.LastTickTime, in currentObserver, in currentProfile);
        }

        /// <summary>
        /// Evaluates relevance, zone boosts, visibility, safety overrides, and tier transitions
        /// across all registered secondary camera workloads. Safe for direct EditMode calls.
        /// </summary>
        public RaptorCameraStats EvaluateStep(
            float unscaledTime,
            in RaptorPerceptualObserver observer,
            in RaptorProfileData profile)
        {
            long startTicks = timeProvider.GetTimestamp();
            using (CameraEvaluateMarker.Auto())
            {
                currentObserver = observer;
                RaptorCameraOptimizationSettings camCfg = profile.cameraOptimization;
                RaptorPerceptualScoringSettings scoreCfg = profile.perceptualScoring;
                RaptorZoneSettings zoneCfg = profile.zoneSimulation;
                transitionsLastStep = 0;

                if (!raptorSystemEnabled)
                {
                    lastEvaluationMs = timeProvider.TicksToMilliseconds(timeProvider.GetTimestamp() - startTicks);
                    RefreshStatsSummary();
                    return lastStats;
                }

                isEvaluating = true;
                try
                {
                    for (int i = 0; i < activeCount; i++)
                    {
                        int slotIdx = activeIndices[i];
                        ref CameraSlot slot = ref slots[slotIdx];
                        if (!slot.inUse || slot.pendingRemoval)
                            continue;

                        if (!IsWorkloadAlive(slot.workload))
                        {
                            if (slot.workload != null)
                                handleByWorkload.Remove(slot.workload);
                            slot.pendingRemoval = true;
                            QueuePendingRemoval(slotIdx);
                            continue;
                        }

                        bool safetyProtected = IsSafetyProtected(slot.workload);
                        float distance;
                        bool visible;
                        float score = EvaluateCameraRelevance(
                            slot.workload,
                            safetyProtected,
                            in observer,
                            in scoreCfg,
                            in zoneCfg,
                            out distance,
                            out visible);

                        slot.lastDistance = distance;
                        slot.lastVisible = visible;
                        slot.forcedFull = safetyProtected;
                        slot.lastScore = score;

                        bool wasEvaluatedOnce = slot.hasEvaluatedOnce;
                        float timeSinceChange = unscaledTime - slot.lastTierChangeTime;
                        RaptorSimulationTier targetTier = !wasEvaluatedOnce
                            ? DetermineInitialTier(score, safetyProtected, in camCfg)
                            : DetermineNextTier(slot.currentTier, score, safetyProtected, timeSinceChange, in camCfg);

                        // Account for skipped render opportunities in Dormant suspension or demand-driven Lightweight mode.
                        if (targetTier == RaptorSimulationTier.Dormant && wasEvaluatedOnce)
                        {
                            slot.skippedUpdates++;
                            totalSkippedUpdates++;
                        }

                        bool tierChanged = !wasEvaluatedOnce || targetTier != slot.currentTier;
                        slot.hasEvaluatedOnce = true;
                        if (!wasEvaluatedOnce)
                            slot.lastTierChangeTime = unscaledTime;

                        if (tierChanged)
                        {
                            RaptorSimulationTier oldTier = slot.currentTier;
                            if (oldTier != targetTier)
                            {
                                tierCounts[(int)oldTier]--;
                                slot.currentTier = targetTier;
                                tierCounts[(int)targetTier]++;
                                slot.lastTierChangeTime = unscaledTime;
                                slot.transitions++;
                                transitionsLastStep++;
                                totalTransitions++;
                            }

                            ApplyTierConfiguration(ref slot, targetTier, score, in camCfg);
                        }
                        else if (slot.currentTier != RaptorSimulationTier.Full)
                        {
                            // Keep resolution/score synced smoothly when score moves within same tier or RT settings update.
                            ApplyTierConfiguration(ref slot, slot.currentTier, score, in camCfg);
                        }

                        UpdateEffectiveHz(ref slot, unscaledTime);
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

        public static RaptorSimulationTier DetermineInitialTier(
            float score,
            bool forcedFull,
            in RaptorCameraOptimizationSettings settings)
        {
            if (forcedFull)
                return RaptorSimulationTier.Full;

            if (score >= settings.fullThreshold)
                return RaptorSimulationTier.Full;
            if (score >= settings.reducedThreshold)
                return RaptorSimulationTier.Reduced;
            if (score >= settings.lightweightThreshold)
                return RaptorSimulationTier.Lightweight;

            return settings.allowDormantSuspension
                ? RaptorSimulationTier.Dormant
                : RaptorSimulationTier.Lightweight;
        }

        public static RaptorSimulationTier DetermineNextTier(
            RaptorSimulationTier currentTier,
            float score,
            bool forcedFull,
            float timeSinceLastChange,
            in RaptorCameraOptimizationSettings settings)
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
                rawTier = settings.allowDormantSuspension ? RaptorSimulationTier.Dormant : RaptorSimulationTier.Lightweight;

            if (rawTier == currentTier)
                return currentTier;

            if (rawTier < currentTier)
                return timeSinceLastChange >= settings.upgradeCooldownSeconds ? rawTier : currentTier;

            if (timeSinceLastChange < settings.downgradeCooldownSeconds)
                return currentTier;

            float margin = settings.scoreHysteresisMargin;
            if (currentTier == RaptorSimulationTier.Full && score >= settings.fullThreshold - margin)
                return RaptorSimulationTier.Full;

            if (currentTier <= RaptorSimulationTier.Reduced && score >= settings.reducedThreshold - margin)
                return RaptorSimulationTier.Reduced;

            if (currentTier <= RaptorSimulationTier.Lightweight && score >= settings.lightweightThreshold - margin)
                return RaptorSimulationTier.Lightweight;

            return settings.allowDormantSuspension ? RaptorSimulationTier.Dormant : RaptorSimulationTier.Lightweight;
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
        /// Immediately restores every registered camera workload back to its original pre-RAPTOR
        /// enabled state, RenderTexture configuration, and scheduler baseline.
        /// </summary>
        public void RestoreManagedState()
        {
            using (CameraRestoreMarker.Auto())
            {
                isEvaluating = true;
                try
                {
                    for (int i = 0; i < activeCount; i++)
                    {
                        int slotIdx = activeIndices[i];
                        ref CameraSlot slot = ref slots[slotIdx];
                        if (!slot.inUse || slot.pendingRemoval)
                            continue;

                        if (!IsWorkloadAlive(slot.workload))
                        {
                            if (slot.workload != null)
                                handleByWorkload.Remove(slot.workload);
                            slot.pendingRemoval = true;
                            QueuePendingRemoval(slotIdx);
                            continue;
                        }

                        if (scheduler.IsHandleValid(slot.schedulerHandle))
                        {
                            scheduler.SetEnabled(slot.schedulerHandle, false);
                            scheduler.SetPriority(slot.schedulerHandle, slot.workload.BasePriority);
                            scheduler.SetInterval(slot.schedulerHandle, currentProfile.cameraOptimization.fullIntervalSeconds);
                        }

                        if (slot.currentTier != RaptorSimulationTier.Full)
                        {
                            tierCounts[(int)slot.currentTier]--;
                            slot.currentTier = RaptorSimulationTier.Full;
                            tierCounts[(int)RaptorSimulationTier.Full]++;
                            slot.transitions++;
                            totalTransitions++;
                        }

                        slot.currentAction = RaptorCameraRenderAction.FullContinuous;
                        slot.currentIntervalSeconds = currentProfile.cameraOptimization.fullIntervalSeconds;
                        slot.currentResolutionScale = 1f;
                        slot.hasEvaluatedOnce = false;
                        slot.workload.RestoreCameraState();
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

        private bool IsSafetyProtected(IRaptorCameraWorkload workload)
        {
            if (workload.ForceFullExecution)
                return true;

            Camera targetCam = workload.TargetCamera;
            if (targetCam != null)
            {
                if (protectedPrimaryCamera != null && targetCam == protectedPrimaryCamera)
                    return true;

                if (Camera.main != null && targetCam == Camera.main)
                    return true;

                if (targetCam.CompareTag("MainCamera"))
                    return true;
            }

            IRaptorZone zone = workload.AssignedZone;
            if (zone != null)
            {
                if (zone.ForceFullZone || zone.ContainsPlayer)
                    return true;

                if (zoneManager != null && zoneManager.TryGetZoneState(zone, out RaptorZoneRelevanceState zState, out _, out _))
                {
                    if (zState == RaptorZoneRelevanceState.Current)
                        return true;
                }
            }

            return false;
        }

        private float EvaluateCameraRelevance(
            IRaptorCameraWorkload workload,
            bool safetyProtected,
            in RaptorPerceptualObserver observer,
            in RaptorPerceptualScoringSettings scoreCfg,
            in RaptorZoneSettings zoneCfg,
            out float distance,
            out bool visible)
        {
            visible = workload.IsVisibleToObserver;

            if (safetyProtected)
            {
                distance = observer.hasObserver ? Vector3.Distance(observer.position, workload.WorldPosition) : 0f;
                return 1f;
            }

            float distFactor = 1f;
            float fovFactor = 1f;
            distance = 0f;

            if (observer.hasObserver)
            {
                Vector3 toCam = workload.WorldPosition - observer.position;
                distance = toCam.magnitude;

                distFactor = RaptorPerceptualScorer.ComputeDistanceFactor(
                    distance,
                    scoreCfg.nearFullDistance,
                    scoreCfg.maxRelevantDistance);

                float fovDegrees = scoreCfg.useObserverCameraFov && observer.fieldOfViewDegrees > 1f
                    ? observer.fieldOfViewDegrees
                    : scoreCfg.fallbackFovDegrees;

                float rawFovFactor = RaptorPerceptualScorer.ComputeFovFactor(
                    observer.forward,
                    toCam,
                    distance,
                    fovDegrees,
                    scoreCfg.peripheralFovMarginDegrees,
                    scoreCfg.nearFullDistance);

                // Out-of-range secondary cameras cannot remain relevant solely from forward alignment.
                fovFactor = rawFovFactor * distFactor;
            }

            float visFactor = visible ? 1f : 0f;
            float gameFactor = Mathf.Clamp01(workload.GameplayRelevance);

            float weightSum = scoreCfg.distanceWeight + scoreCfg.fovWeight + scoreCfg.visibilityWeight + scoreCfg.gameplayRelevanceWeight;
            float baseScore = weightSum > 0.0001f
                ? (distFactor * scoreCfg.distanceWeight +
                   fovFactor * scoreCfg.fovWeight +
                   visFactor * scoreCfg.visibilityWeight +
                   gameFactor * scoreCfg.gameplayRelevanceWeight) / weightSum
                : distFactor;

            float boost = 0f;
            IRaptorZone zone = workload.AssignedZone;
            if (zone != null && zoneCfg.allowZoneAdaptiveBoosts && zoneManager != null &&
                zoneManager.TryGetZoneState(zone, out RaptorZoneRelevanceState zState, out _, out _))
            {
                switch (zState)
                {
                    case RaptorZoneRelevanceState.Current:
                        boost += zoneCfg.currentZoneScoreBoost;
                        break;
                    case RaptorZoneRelevanceState.Connected:
                        boost += zoneCfg.connectedZoneScoreBoost;
                        break;
                    case RaptorZoneRelevanceState.Nearby:
                        boost += zoneCfg.nearbyZoneScoreBoost;
                        break;
                }
            }

            return Mathf.Clamp01(baseScore + boost);
        }

        private void ApplyTierConfiguration(
            ref CameraSlot slot,
            RaptorSimulationTier tier,
            float score,
            in RaptorCameraOptimizationSettings cfg)
        {
            RaptorCameraRenderAction action;
            float interval;
            float resScale;
            RaptorWorkloadPriority priority = slot.workload.BasePriority;
            bool schedulerEnabled;

            switch (tier)
            {
                case RaptorSimulationTier.Full:
                    action = RaptorCameraRenderAction.FullContinuous;
                    interval = cfg.fullIntervalSeconds;
                    resScale = 1f;
                    schedulerEnabled = false; // Native continuous rendering in Full tier.
                    break;

                case RaptorSimulationTier.Reduced:
                    action = RaptorCameraRenderAction.ThrottledManualRender;
                    interval = cfg.reducedIntervalSeconds;
                    resScale = cfg.allowRenderTextureScaling ? cfg.reducedResolutionScale : 1f;
                    schedulerEnabled = true;
                    break;

                case RaptorSimulationTier.Lightweight:
                    action = RaptorCameraRenderAction.LightweightManualRender;
                    interval = cfg.lightweightIntervalSeconds;
                    resScale = cfg.allowRenderTextureScaling ? cfg.lightweightResolutionScale : 1f;
                    priority = DemotePriority(slot.workload.BasePriority, 1);
                    schedulerEnabled = true;
                    break;

                case RaptorSimulationTier.Dormant:
                default:
                    action = cfg.allowDormantSuspension
                        ? RaptorCameraRenderAction.Suspended
                        : RaptorCameraRenderAction.LightweightManualRender;
                    interval = cfg.allowDormantSuspension ? cfg.dormantIntervalSeconds : cfg.lightweightIntervalSeconds;
                    resScale = cfg.allowDormantSuspension ? cfg.lightweightResolutionScale : cfg.lightweightResolutionScale;
                    priority = DemotePriority(slot.workload.BasePriority, 2);
                    schedulerEnabled = false;
                    break;
            }

            slot.currentAction = action;
            slot.currentIntervalSeconds = interval;
            slot.currentResolutionScale = resScale;

            if (scheduler.IsHandleValid(slot.schedulerHandle))
            {
                scheduler.SetEnabled(slot.schedulerHandle, schedulerEnabled);
                scheduler.SetPriority(slot.schedulerHandle, priority);
                scheduler.SetInterval(slot.schedulerHandle, interval, cfg.maxDeferralSeconds);
            }

            slot.workload.ApplyCameraSchedule(tier, action, interval, resScale, score);
        }

        private void ExecuteCameraRenderSlot(int slotIndex, int expectedVersion, float elapsedSinceLastRun)
        {
            if (!raptorSystemEnabled || slotIndex < 0 || slotIndex >= slotCount)
                return;

            ref CameraSlot slot = ref slots[slotIndex];
            if (!slot.inUse || slot.pendingRemoval || slot.version != expectedVersion)
                return;

            if (!IsWorkloadAlive(slot.workload))
                return;

            if (slot.currentTier == RaptorSimulationTier.Full)
                return;

            if (slot.currentTier == RaptorSimulationTier.Dormant ||
                slot.currentAction == RaptorCameraRenderAction.Suspended)
            {
                slot.skippedUpdates++;
                totalSkippedUpdates++;
                return;
            }

            if (slot.currentTier == RaptorSimulationTier.Lightweight &&
                currentProfile.cameraOptimization.updateOnMovementOnlyInLightweight &&
                !slot.workload.HasDynamicActivity)
            {
                slot.skippedUpdates++;
                totalSkippedUpdates++;
                return;
            }

            bool didRender = slot.workload.ExecuteScheduledRender(elapsedSinceLastRun);
            if (didRender)
            {
                slot.scheduledUpdates++;
                totalScheduledUpdates++;
            }
            else
            {
                slot.skippedUpdates++;
                totalSkippedUpdates++;
            }

            UpdateEffectiveHz(ref slot, scheduler.LastTickTime);
        }

        private string GetProxyWorkloadName(int slotIndex, int expectedVersion)
        {
            if (slotIndex < 0 || slotIndex >= slotCount)
                return "RAPTOR.Camera<Invalid>";

            ref CameraSlot slot = ref slots[slotIndex];
            if (!slot.inUse || slot.version != expectedVersion || !IsWorkloadAlive(slot.workload))
                return "RAPTOR.Camera<Released>";

            return slot.workload.CameraWorkloadName;
        }

        private RaptorCameraDiagnostics BuildDiagnosticSnapshot(RaptorCameraHandle handle, ref CameraSlot slot)
        {
            bool alive = IsWorkloadAlive(slot.workload);
            IRaptorZone zone = alive ? slot.workload.AssignedZone : null;
            return new RaptorCameraDiagnostics
            {
                Handle = handle,
                CameraWorkloadName = alive ? slot.workload.CameraWorkloadName : "<Destroyed>",
                ZoneName = zone != null ? zone.ZoneName : "Global",
                WorkloadKind = alive ? slot.workload.WorkloadKind : RaptorCameraWorkloadKind.Custom,
                CurrentTier = slot.currentTier,
                RenderAction = slot.currentAction,
                RelevanceScore = slot.lastScore,
                DistanceToObserver = slot.lastDistance,
                UpdateIntervalSeconds = slot.currentIntervalSeconds,
                EffectiveHz = slot.effectiveHz,
                ResolutionScale = slot.currentResolutionScale,
                ScheduledUpdates = slot.scheduledUpdates,
                SkippedUpdates = slot.skippedUpdates,
                Transitions = slot.transitions,
                ForcedFull = slot.forcedFull,
                IsVisible = slot.lastVisible
            };
        }

        private static void UpdateEffectiveHz(ref CameraSlot slot, float now)
        {
            float dt = now - slot.hzWindowStartTime;
            if (dt >= 0.5f)
            {
                long delta = slot.scheduledUpdates - slot.hzWindowStartUpdates;
                slot.effectiveHz = delta > 0L ? (float)(delta / dt) : 0f;
                slot.hzWindowStartUpdates = slot.scheduledUpdates;
                slot.hzWindowStartTime = now;
            }
        }

        private static RaptorWorkloadPriority DemotePriority(RaptorWorkloadPriority basePriority, int steps)
        {
            int val = Mathf.Clamp((int)basePriority + steps, (int)RaptorWorkloadPriority.Critical, (int)RaptorWorkloadPriority.Background);
            return (RaptorWorkloadPriority)val;
        }

        private int AcquireSlotIndex()
        {
            if (freeCount > 0)
                return freeSlots[--freeCount];

            if (slotCount >= slots.Length)
                Array.Resize(ref slots, slots.Length * 2);

            return slotCount++;
        }

        private void QueuePendingRemoval(int slotIndex)
        {
            if (pendingRemovalCount >= pendingRemovals.Length)
                Array.Resize(ref pendingRemovals, pendingRemovals.Length * 2);

            pendingRemovals[pendingRemovalCount++] = slotIndex;
        }

        private void FlushPendingRemovals()
        {
            for (int i = 0; i < pendingRemovalCount; i++)
                FinalizeRemoval(pendingRemovals[i]);

            pendingRemovalCount = 0;
        }

        private void FinalizeRemoval(int idx)
        {
            if (idx < 0 || idx >= slotCount || !slots[idx].inUse)
                return;

            ref CameraSlot slot = ref slots[idx];
            tierCounts[(int)slot.currentTier]--;

            int activePos = slot.activePosition;
            int lastPos = activeCount - 1;
            if (activePos >= 0 && activePos <= lastPos)
            {
                int movedSlotIdx = activeIndices[lastPos];
                activeIndices[activePos] = movedSlotIdx;
                slots[movedSlotIdx].activePosition = activePos;
                activeCount--;
            }

            slot.workload = null;
            slot.schedulerHandle = RaptorWorkloadHandle.Invalid;
            slot.inUse = false;
            slot.pendingRemoval = false;
            slot.activePosition = -1;

            if (freeCount >= freeSlots.Length)
                Array.Resize(ref freeSlots, freeSlots.Length * 2);
            freeSlots[freeCount++] = idx;
        }

        private void RefreshStatsSummary()
        {
            int forced = 0;
            for (int i = 0; i < activeCount; i++)
            {
                if (slots[activeIndices[i]].forcedFull)
                    forced++;
            }

            lastStats = new RaptorCameraStats
            {
                RegisteredCameras = activeCount,
                FullCount = tierCounts[(int)RaptorSimulationTier.Full],
                ReducedCount = tierCounts[(int)RaptorSimulationTier.Reduced],
                LightweightCount = tierCounts[(int)RaptorSimulationTier.Lightweight],
                DormantCount = tierCounts[(int)RaptorSimulationTier.Dormant],
                ForcedFullCount = forced,
                TransitionsLastStep = transitionsLastStep,
                TotalCameraTransitions = totalTransitions,
                ScheduledUpdatesTotal = totalScheduledUpdates,
                SkippedUpdatesTotal = totalSkippedUpdates,
                LastEvaluationMs = lastEvaluationMs
            };
        }

        private static bool IsWorkloadAlive(IRaptorCameraWorkload workload)
        {
            if (workload == null)
                return false;

            if (workload is UnityEngine.Object uo && uo == null)
                return false;

            return workload.IsCameraWorkloadValid;
        }
    }
}
