using System;
using Unity.Profiling;
using UnityEngine;

namespace RAPTOR
{
    /// <summary>
    /// Diagnostic telemetry snapshot summarizing recent frame timing, scheduler demand,
    /// adaptive simulation tier distribution, and RAPTOR's own measured CPU overhead.
    /// </summary>
    public struct RaptorDiagnosticsSnapshot
    {
        public bool IsEnabled;
        public RaptorProfilePreset ActivePreset;
        public int SampleCount;

        public int RegisteredWorkloads;
        public int ActiveWorkloads;
        public int ManagedResources;

        public double AverageFrameTimeMs;
        public double PeakFrameTimeMs;
        public double AverageSchedulerTotalMs;
        public double AverageWorkloadExecutionMs;
        public double AverageRaptorOverheadMs;

        public double LastSchedulerTotalMs;
        public double LastWorkloadExecutionMs;
        public double LastRaptorOverheadMs;

        public int LastExecutedCount;
        public int LastDeferredCount;
        public int LastDeadlineEscalations;
        public long TotalExecutedCount;
        public long TotalDeferredCount;
        public long TotalDeadlineEscalations;

        public float EstimatedWorkloadPressure;
        public bool HasIsolatedWorkloadTiming;
        public bool IsHighResolutionTimer;

        public bool HasUnityFrameTiming;
        public double LastUnityCpuMainThreadMs;
        public double LastUnityGpuMs;

        // Phase 2 Adaptive Simulation diagnostics
        public bool HasAdaptiveSimulation;
        public int AdaptiveRegisteredEntities;
        public int FullTierEntities;
        public int ReducedTierEntities;
        public int LightweightTierEntities;
        public int DormantTierEntities;
        public int ForcedFullEntities;
        public int LastTierTransitions;
        public long TotalTierTransitions;
        public int LastVisibilityChecks;
        public float AverageRelevanceScore;
        public double LastAdaptiveOverheadMs;
        public double AverageAdaptiveOverheadMs;

        // Phase 3 Room/Zone Simulation diagnostics
        public bool HasZoneSimulation;
        public int RegisteredZones;
        public int CurrentZones;
        public int ConnectedZones;
        public int NearbyZones;
        public int ActiveRelevantZones;
        public int DistantZones;
        public string CurrentPlayerZoneName;
        public int LastZoneTransitions;
        public long TotalZoneTransitions;
        public int RegisteredZoneWorkloads;
        public int ForcedFullZoneWorkloads;
        public double LastZoneEvaluationMs;
        public double AverageZoneEvaluationMs;

        // Phase 4 Camera & Mirror Optimization diagnostics
        public bool HasCameraOptimization;
        public int RegisteredCameras;
        public int FullTierCameras;
        public int ReducedTierCameras;
        public int LightweightTierCameras;
        public int DormantTierCameras;
        public int ForcedFullCameras;
        public int LastCameraTransitions;
        public long TotalCameraTransitions;
        public long CameraScheduledUpdates;
        public long CameraSkippedUpdates;
        public double LastCameraEvaluationMs;
        public double AverageCameraEvaluationMs;
    }

    /// <summary>
    /// Built-in ring-buffer profiler & overhead monitor for RAPTOR.
    /// Tracks frame deltas, RAPTOR scheduler overhead, adaptive evaluation overhead, zone overhead,
    /// camera evaluation overhead, and hardware FrameTimingManager stats when supported,
    /// with zero per-frame managed heap allocations.
    /// </summary>
    public sealed class RaptorMonitor
    {
        public const int MaxHistoryCapacity = 512;

        private static readonly ProfilerMarker MonitorUpdateMarker = new ProfilerMarker("RAPTOR.Monitor.RecordFrame");

        private struct FrameSample
        {
            public float frameDeltaMs;
            public double schedulerTotalMs;
            public double workloadExecutionMs;
            public double raptorOverheadMs;
            public double adaptiveEvaluationMs;
            public double zoneEvaluationMs;
            public double cameraEvaluationMs;
            public int executedCount;
            public int deferredCount;
            public int deadlineEscalatedCount;
        }

        private readonly IRaptorTimeProvider timeProvider;
        private readonly FrameSample[] ringBuffer = new FrameSample[MaxHistoryCapacity];
        private readonly FrameTiming[] frameTimingBuffer = new FrameTiming[1];

        private int writeIndex;
        private int storedSamples;
        private long totalExecuted;
        private long totalDeferred;
        private long totalDeadlineEscalations;

        private bool lastHasUnityFrameTiming;
        private double lastUnityCpuMainThreadMs;
        private double lastUnityGpuMs;
        private double lastMonitorSelfMs;

        public RaptorMonitor(IRaptorTimeProvider customTimeProvider = null)
        {
            timeProvider = customTimeProvider ?? new RaptorStopwatchTimeProvider();
        }

        public void Reset()
        {
            writeIndex = 0;
            storedSamples = 0;
            totalExecuted = 0;
            totalDeferred = 0;
            totalDeadlineEscalations = 0;
            lastHasUnityFrameTiming = false;
            lastUnityCpuMainThreadMs = 0.0;
            lastUnityGpuMs = 0.0;
            lastMonitorSelfMs = 0.0;
        }

        public void RecordFrame(float frameDeltaMs, in RaptorSchedulerStats schedulerStats, in RaptorProfileData profile)
        {
            RaptorAdaptiveStats emptyAdaptive = default;
            RecordFrame(frameDeltaMs, in schedulerStats, in emptyAdaptive, in profile);
        }

        public void RecordFrame(
            float frameDeltaMs,
            in RaptorSchedulerStats schedulerStats,
            in RaptorAdaptiveStats adaptiveStats,
            in RaptorProfileData profile)
        {
            RaptorZoneStats emptyZones = default;
            RecordFrame(frameDeltaMs, in schedulerStats, in adaptiveStats, in emptyZones, in profile);
        }

        public void RecordFrame(
            float frameDeltaMs,
            in RaptorSchedulerStats schedulerStats,
            in RaptorAdaptiveStats adaptiveStats,
            in RaptorZoneStats zoneStats,
            in RaptorProfileData profile)
        {
            RaptorCameraStats emptyCameras = default;
            RecordFrame(frameDeltaMs, in schedulerStats, in adaptiveStats, in zoneStats, in emptyCameras, in profile);
        }

        public void RecordFrame(
            float frameDeltaMs,
            in RaptorSchedulerStats schedulerStats,
            in RaptorAdaptiveStats adaptiveStats,
            in RaptorZoneStats zoneStats,
            in RaptorCameraStats cameraStats,
            in RaptorProfileData profile)
        {
            long startTicks = timeProvider.GetTimestamp();
            using (MonitorUpdateMarker.Auto())
            {
                if (profile.captureUnityFrameTiming && FrameTimingManager.IsFeatureEnabled())
                {
                    FrameTimingManager.CaptureFrameTimings();
                    uint count = FrameTimingManager.GetLatestTimings(1u, frameTimingBuffer);
                    if (count > 0u)
                    {
                        lastHasUnityFrameTiming = true;
                        lastUnityCpuMainThreadMs = frameTimingBuffer[0].cpuMainThreadFrameTime;
                        lastUnityGpuMs = frameTimingBuffer[0].gpuFrameTime;
                    }
                    else
                    {
                        lastHasUnityFrameTiming = false;
                    }
                }
                else
                {
                    lastHasUnityFrameTiming = false;
                }

                float safeFrameDelta = frameDeltaMs > 0f && !float.IsNaN(frameDeltaMs) ? frameDeltaMs : 0f;

                double monitorOverheadNow = timeProvider.TicksToMilliseconds(timeProvider.GetTimestamp() - startTicks);
                lastMonitorSelfMs = monitorOverheadNow;

                ringBuffer[writeIndex] = new FrameSample
                {
                    frameDeltaMs = safeFrameDelta,
                    schedulerTotalMs = schedulerStats.TotalTickMs,
                    workloadExecutionMs = schedulerStats.WorkloadsMs,
                    raptorOverheadMs = schedulerStats.SchedulerOverheadMs + monitorOverheadNow,
                    adaptiveEvaluationMs = adaptiveStats.LastEvaluationMs,
                    zoneEvaluationMs = zoneStats.LastEvaluationMs,
                    cameraEvaluationMs = cameraStats.LastEvaluationMs,
                    executedCount = schedulerStats.ExecutedCount,
                    deferredCount = schedulerStats.DeferredCount,
                    deadlineEscalatedCount = schedulerStats.DeadlineEscalatedCount
                };

                writeIndex = (writeIndex + 1) % MaxHistoryCapacity;
                if (storedSamples < MaxHistoryCapacity)
                    storedSamples++;

                totalExecuted += schedulerStats.ExecutedCount;
                totalDeferred += schedulerStats.DeferredCount;
                totalDeadlineEscalations += schedulerStats.DeadlineEscalatedCount;
            }
        }

        public RaptorDiagnosticsSnapshot CreateSnapshot(
            bool raptorEnabled,
            in RaptorProfileData profile,
            in RaptorSchedulerStats lastStats,
            int managedResourceCount)
        {
            RaptorAdaptiveStats emptyAdaptive = default;
            RaptorZoneStats emptyZones = default;
            RaptorCameraStats emptyCameras = default;
            return CreateSnapshot(raptorEnabled, in profile, in lastStats, in emptyAdaptive, false, in emptyZones, false, in emptyCameras, false, managedResourceCount);
        }

        public RaptorDiagnosticsSnapshot CreateSnapshot(
            bool raptorEnabled,
            in RaptorProfileData profile,
            in RaptorSchedulerStats lastStats,
            in RaptorAdaptiveStats adaptiveStats,
            bool hasAdaptiveSimulation,
            int managedResourceCount)
        {
            RaptorZoneStats emptyZones = default;
            RaptorCameraStats emptyCameras = default;
            return CreateSnapshot(raptorEnabled, in profile, in lastStats, in adaptiveStats, hasAdaptiveSimulation, in emptyZones, false, in emptyCameras, false, managedResourceCount);
        }

        public RaptorDiagnosticsSnapshot CreateSnapshot(
            bool raptorEnabled,
            in RaptorProfileData profile,
            in RaptorSchedulerStats lastStats,
            in RaptorAdaptiveStats adaptiveStats,
            bool hasAdaptiveSimulation,
            in RaptorZoneStats zoneStats,
            bool hasZoneSimulation,
            int managedResourceCount)
        {
            RaptorCameraStats emptyCameras = default;
            return CreateSnapshot(raptorEnabled, in profile, in lastStats, in adaptiveStats, hasAdaptiveSimulation, in zoneStats, hasZoneSimulation, in emptyCameras, false, managedResourceCount);
        }

        public RaptorDiagnosticsSnapshot CreateSnapshot(
            bool raptorEnabled,
            in RaptorProfileData profile,
            in RaptorSchedulerStats lastStats,
            in RaptorAdaptiveStats adaptiveStats,
            bool hasAdaptiveSimulation,
            in RaptorZoneStats zoneStats,
            bool hasZoneSimulation,
            in RaptorCameraStats cameraStats,
            bool hasCameraOptimization,
            int managedResourceCount)
        {
            int window = Mathf.Clamp(profile.diagnosticsWindowSize, 1, MaxHistoryCapacity);
            int sampleCount = Mathf.Min(storedSamples, window);

            double sumFrameMs = 0.0;
            double peakFrameMs = 0.0;
            double sumSchedTotalMs = 0.0;
            double sumWorkloadsMs = 0.0;
            double sumOverheadMs = 0.0;
            double sumAdaptiveMs = 0.0;
            double sumZoneMs = 0.0;
            double sumCameraMs = 0.0;
            long windowDue = 0;
            long windowDeferred = 0;

            for (int i = 0; i < sampleCount; i++)
            {
                int idx = (writeIndex - 1 - i + MaxHistoryCapacity) % MaxHistoryCapacity;
                FrameSample s = ringBuffer[idx];

                sumFrameMs += s.frameDeltaMs;
                if (s.frameDeltaMs > peakFrameMs)
                    peakFrameMs = s.frameDeltaMs;

                sumSchedTotalMs += s.schedulerTotalMs;
                sumWorkloadsMs += s.workloadExecutionMs;
                sumOverheadMs += s.raptorOverheadMs;
                sumAdaptiveMs += s.adaptiveEvaluationMs;
                sumZoneMs += s.zoneEvaluationMs;
                sumCameraMs += s.cameraEvaluationMs;
                windowDue += s.executedCount + s.deferredCount;
                windowDeferred += s.deferredCount;
            }

            double inv = sampleCount > 0 ? 1.0 / sampleCount : 0.0;
            double avgFrameMs = sumFrameMs * inv;
            double avgSchedTotalMs = sumSchedTotalMs * inv;
            double avgWorkloadsMs = sumWorkloadsMs * inv;
            double avgOverheadMs = sumOverheadMs * inv;
            double avgAdaptiveMs = sumAdaptiveMs * inv;
            double avgZoneMs = sumZoneMs * inv;
            double avgCameraMs = sumCameraMs * inv;

            // Pressure estimates soft-budget saturation and recent deferral rate cleanly in [0, 2+].
            float budgetUtilization = profile.softExecutionBudgetMs > 0f
                ? (float)(avgSchedTotalMs / profile.softExecutionBudgetMs)
                : (profile.targetFrameTimeMs > 0f ? (float)(avgFrameMs / profile.targetFrameTimeMs) : 0f);

            float deferralRatio = windowDue > 0L ? (float)windowDeferred / windowDue : 0f;
            float pressure = Mathf.Max(0f, Mathf.Max(budgetUtilization, deferralRatio));

            return new RaptorDiagnosticsSnapshot
            {
                IsEnabled = raptorEnabled,
                ActivePreset = profile.preset,
                SampleCount = sampleCount,
                RegisteredWorkloads = lastStats.RegisteredWorkloads,
                ActiveWorkloads = lastStats.ActiveWorkloads,
                ManagedResources = managedResourceCount,
                AverageFrameTimeMs = avgFrameMs,
                PeakFrameTimeMs = peakFrameMs,
                AverageSchedulerTotalMs = avgSchedTotalMs,
                AverageWorkloadExecutionMs = avgWorkloadsMs,
                AverageRaptorOverheadMs = avgOverheadMs,
                LastSchedulerTotalMs = lastStats.TotalTickMs,
                LastWorkloadExecutionMs = lastStats.WorkloadsMs,
                LastRaptorOverheadMs = lastStats.SchedulerOverheadMs + lastMonitorSelfMs,
                LastExecutedCount = lastStats.ExecutedCount,
                LastDeferredCount = lastStats.DeferredCount,
                LastDeadlineEscalations = lastStats.DeadlineEscalatedCount,
                TotalExecutedCount = totalExecuted,
                TotalDeferredCount = totalDeferred,
                TotalDeadlineEscalations = totalDeadlineEscalations,
                EstimatedWorkloadPressure = pressure,
                HasIsolatedWorkloadTiming = lastStats.HasIsolatedWorkloadTiming,
                IsHighResolutionTimer = timeProvider.IsHighResolution,
                HasUnityFrameTiming = lastHasUnityFrameTiming,
                LastUnityCpuMainThreadMs = lastUnityCpuMainThreadMs,
                LastUnityGpuMs = lastUnityGpuMs,
                HasAdaptiveSimulation = hasAdaptiveSimulation,
                AdaptiveRegisteredEntities = adaptiveStats.RegisteredEntities,
                FullTierEntities = adaptiveStats.FullCount,
                ReducedTierEntities = adaptiveStats.ReducedCount,
                LightweightTierEntities = adaptiveStats.LightweightCount,
                DormantTierEntities = adaptiveStats.DormantCount,
                ForcedFullEntities = adaptiveStats.ForcedFullCount,
                LastTierTransitions = adaptiveStats.TransitionsLastStep,
                TotalTierTransitions = adaptiveStats.TotalTierTransitions,
                LastVisibilityChecks = adaptiveStats.VisibilityChecksLastStep,
                AverageRelevanceScore = adaptiveStats.AverageRelevanceScore,
                LastAdaptiveOverheadMs = adaptiveStats.LastEvaluationMs,
                AverageAdaptiveOverheadMs = avgAdaptiveMs,
                HasZoneSimulation = hasZoneSimulation,
                RegisteredZones = zoneStats.RegisteredZones,
                CurrentZones = zoneStats.CurrentZones,
                ConnectedZones = zoneStats.ConnectedZones,
                NearbyZones = zoneStats.NearbyZones,
                ActiveRelevantZones = zoneStats.ActiveRelevantZones,
                DistantZones = zoneStats.DistantZones,
                CurrentPlayerZoneName = zoneStats.CurrentPrimaryZoneName ?? string.Empty,
                LastZoneTransitions = zoneStats.TransitionsLastStep,
                TotalZoneTransitions = zoneStats.TotalZoneTransitions,
                RegisteredZoneWorkloads = zoneStats.RegisteredWorkloads,
                ForcedFullZoneWorkloads = zoneStats.ForcedFullWorkloads,
                LastZoneEvaluationMs = zoneStats.LastEvaluationMs,
                AverageZoneEvaluationMs = avgZoneMs,
                HasCameraOptimization = hasCameraOptimization,
                RegisteredCameras = cameraStats.RegisteredCameras,
                FullTierCameras = cameraStats.FullCount,
                ReducedTierCameras = cameraStats.ReducedCount,
                LightweightTierCameras = cameraStats.LightweightCount,
                DormantTierCameras = cameraStats.DormantCount,
                ForcedFullCameras = cameraStats.ForcedFullCount,
                LastCameraTransitions = cameraStats.TransitionsLastStep,
                TotalCameraTransitions = cameraStats.TotalCameraTransitions,
                CameraScheduledUpdates = cameraStats.ScheduledUpdatesTotal,
                CameraSkippedUpdates = cameraStats.SkippedUpdatesTotal,
                LastCameraEvaluationMs = cameraStats.LastEvaluationMs,
                AverageCameraEvaluationMs = avgCameraMs
            };
        }
    }
}
