using System;
using System.Text;
using UnityEngine;

namespace RAPTOR
{
    /// <summary>
    /// Summary of one sampled measurement phase (either RAPTOR ON or RAPTOR OFF).
    /// Reports only directly observed timings and counts.
    /// </summary>
    public struct RaptorBenchmarkPhaseResult
    {
        public bool RaptorEnabled;
        public bool IsEditor;
        public bool IsDevelopmentBuild;
        public int FrameCount;
        public double DurationSeconds;
        public double AvgFrameTimeMs;
        public double P95FrameTimeMs;
        public double MaxFrameTimeMs;
        public double EstimatedFps;
        public double AvgRaptorOverheadMs;
        public double AvgAdaptiveEvaluationMs;
        public double AvgZoneEvaluationMs;
        public double AvgCameraEvaluationMs;
        public long TotalWorkloadExecutions;
        public double WorkloadExecutionsPerSecond;
        public long TotalDeferredExecutions;
        public long CameraScheduledExecutions;
        public long CameraSkippedExecutions;
        public long TotalSkippedExecutions;
        public long TierTransitionsObserved;
        public long ZoneTransitionsObserved;
        public long CameraTransitionsObserved;
    }

    /// <summary>
    /// Side-by-side comparison of RAPTOR ON versus RAPTOR OFF measured under the same scene state.
    /// </summary>
    public struct RaptorComparisonReport
    {
        public RaptorBenchmarkPhaseResult OnPhase;
        public RaptorBenchmarkPhaseResult OffPhase;
        public double FrameTimeReductionMs;
        public double WorkloadRateDeltaHz;
        public bool IsComplete;
    }

    /// <summary>
    /// Lightweight, reusable ON/OFF A/B validation session controller that uses preallocated
    /// sample buffers and drives <see cref="RaptorRuntime.SetEnabled"/> cleanly while guaranteeing
    /// restoration to the runtime's original enabled state when finished or cancelled.
    /// </summary>
    public sealed class RaptorBenchmarkSession
    {
        public enum SessionPhase
        {
            Idle = 0,
            WarmupFirst = 1,
            SamplingFirst = 2,
            SettlingSwitch = 3,
            SamplingSecond = 4,
            Completed = 5
        }

        private const int MaxFrameSamples = 1024;

        private readonly float[] frameTimesMs = new float[MaxFrameSamples];
        private readonly float[] sortScratch = new float[MaxFrameSamples];

        private RaptorRuntime runtime;
        private SessionPhase phase = SessionPhase.Idle;
        private int framesPerPhase = 120;
        private int settleFrames = 8;
        private int phaseFrameCount;
        private bool originalRuntimeEnabled = true;

        private double accumDurationSec;
        private double accumOverheadMs;
        private double accumAdaptiveMs;
        private double accumZoneMs;
        private double accumCameraMs;
        private long phaseStartExecutions;
        private long phaseStartDeferred;
        private long phaseStartCameraScheduled;
        private long phaseStartCameraSkipped;
        private long phaseStartTierTransitions;
        private long phaseStartZoneTransitions;
        private long phaseStartCameraTransitions;

        private RaptorBenchmarkPhaseResult onResult;
        private RaptorBenchmarkPhaseResult offResult;
        private RaptorComparisonReport lastReport;

        public SessionPhase CurrentPhase => phase;
        public bool IsRunning => phase != SessionPhase.Idle && phase != SessionPhase.Completed;
        public RaptorComparisonReport LastReport => lastReport;

        public void BeginComparison(RaptorRuntime targetRuntime, int sampleFramesPerPhase = 120, int warmupOrSettleFrames = 8)
        {
            if (targetRuntime == null)
                throw new ArgumentNullException(nameof(targetRuntime));

            runtime = targetRuntime;
            framesPerPhase = Mathf.Clamp(sampleFramesPerPhase, 10, MaxFrameSamples);
            settleFrames = Mathf.Clamp(warmupOrSettleFrames, 1, 60);

            originalRuntimeEnabled = runtime.IsEnabled;
            onResult = default;
            offResult = default;
            lastReport = default;

            // Always start by measuring RAPTOR ON cleanly, then switch to RAPTOR OFF.
            runtime.SetEnabled(true);
            phase = SessionPhase.WarmupFirst;
            phaseFrameCount = 0;
        }

        public void CancelAndRestore()
        {
            if (runtime != null)
                runtime.SetEnabled(originalRuntimeEnabled);

            phase = SessionPhase.Idle;
            phaseFrameCount = 0;
        }

        /// <summary>
        /// Advances the benchmark by one frame (using unscaled delta time in seconds).
        /// Returns true on the exact frame the comparison finishes.
        /// </summary>
        public bool RecordFrame(float unscaledDeltaSeconds)
        {
            if (runtime == null || !IsRunning)
                return false;

            float dtSec = unscaledDeltaSeconds > 0f && !float.IsNaN(unscaledDeltaSeconds) ? unscaledDeltaSeconds : 0.016f;
            float dtMs = dtSec * 1000f;

            switch (phase)
            {
                case SessionPhase.WarmupFirst:
                    phaseFrameCount++;
                    if (phaseFrameCount >= settleFrames)
                    {
                        StartSamplingCounters(raptorOn: true);
                        phase = SessionPhase.SamplingFirst;
                    }
                    return false;

                case SessionPhase.SamplingFirst:
                    AccumulateSample(dtSec, dtMs);
                    if (phaseFrameCount >= framesPerPhase)
                    {
                        onResult = FinalizePhaseResult(raptorOn: true);
                        runtime.SetEnabled(false);
                        phaseFrameCount = 0;
                        phase = SessionPhase.SettlingSwitch;
                    }
                    return false;

                case SessionPhase.SettlingSwitch:
                    phaseFrameCount++;
                    if (phaseFrameCount >= settleFrames)
                    {
                        StartSamplingCounters(raptorOn: false);
                        phase = SessionPhase.SamplingSecond;
                    }
                    return false;

                case SessionPhase.SamplingSecond:
                    AccumulateSample(dtSec, dtMs);
                    if (phaseFrameCount >= framesPerPhase)
                    {
                        offResult = FinalizePhaseResult(raptorOn: false);
                        runtime.SetEnabled(originalRuntimeEnabled);

                        lastReport = new RaptorComparisonReport
                        {
                            OnPhase = onResult,
                            OffPhase = offResult,
                            FrameTimeReductionMs = offResult.AvgFrameTimeMs - onResult.AvgFrameTimeMs,
                            WorkloadRateDeltaHz = onResult.WorkloadExecutionsPerSecond - offResult.WorkloadExecutionsPerSecond,
                            IsComplete = true
                        };

                        phase = SessionPhase.Completed;
                        return true;
                    }
                    return false;

                default:
                    return false;
            }
        }

        public static string FormatReport(in RaptorComparisonReport report, StringBuilder sb = null)
        {
            if (!report.IsComplete)
                return "[RAPTOR Validation] Benchmark incomplete.";

            string envLabel = report.OnPhase.IsEditor
                ? "Unity Editor"
                : (report.OnPhase.IsDevelopmentBuild ? "Development Build" : "Release Build");

            StringBuilder builder = sb ?? new StringBuilder(768);
            builder.Length = 0;
            builder.AppendFormat("=== RAPTOR ON vs OFF Validation Report [{0}] ===\n", envLabel);
            builder.AppendFormat("RAPTOR ON : {0} frames ({1:F2}s) | Avg {2:F3} ms | P95 {3:F3} ms | Max {4:F3} ms | {5:F1} FPS\n",
                report.OnPhase.FrameCount,
                report.OnPhase.DurationSeconds,
                report.OnPhase.AvgFrameTimeMs,
                report.OnPhase.P95FrameTimeMs,
                report.OnPhase.MaxFrameTimeMs,
                report.OnPhase.EstimatedFps);
            builder.AppendFormat("  Overheads (ON): Scheduler+Monitor={0:F4} ms | Adaptive={1:F4} ms | Zones={2:F4} ms | Cameras={3:F4} ms\n",
                report.OnPhase.AvgRaptorOverheadMs,
                report.OnPhase.AvgAdaptiveEvaluationMs,
                report.OnPhase.AvgZoneEvaluationMs,
                report.OnPhase.AvgCameraEvaluationMs);
            builder.AppendFormat("  Activity  (ON): Workloads={0:F1} Hz ({1} exec, {2} deferred) | Cameras={3} scheduled, {4} skipped | Transitions(T/Z/C)={5}/{6}/{7}\n",
                report.OnPhase.WorkloadExecutionsPerSecond,
                report.OnPhase.TotalWorkloadExecutions,
                report.OnPhase.TotalDeferredExecutions,
                report.OnPhase.CameraScheduledExecutions,
                report.OnPhase.CameraSkippedExecutions,
                report.OnPhase.TierTransitionsObserved,
                report.OnPhase.ZoneTransitionsObserved,
                report.OnPhase.CameraTransitionsObserved);
            builder.AppendFormat("RAPTOR OFF: {0} frames ({1:F2}s) | Avg {2:F3} ms | P95 {3:F3} ms | Max {4:F3} ms | {5:F1} FPS\n",
                report.OffPhase.FrameCount,
                report.OffPhase.DurationSeconds,
                report.OffPhase.AvgFrameTimeMs,
                report.OffPhase.P95FrameTimeMs,
                report.OffPhase.MaxFrameTimeMs,
                report.OffPhase.EstimatedFps);
            builder.AppendFormat("Delta (OFF - ON): {0:+0.000;-0.000;0.000} ms avg frame time (positive = ON was faster)\n",
                report.FrameTimeReductionMs);
            return builder.ToString();
        }

        private void StartSamplingCounters(bool raptorOn)
        {
            phaseFrameCount = 0;
            accumDurationSec = 0.0;
            accumOverheadMs = 0.0;
            accumAdaptiveMs = 0.0;
            accumZoneMs = 0.0;
            accumCameraMs = 0.0;

            RaptorDiagnosticsSnapshot snap = runtime.GetDiagnosticsSnapshot();
            phaseStartExecutions = raptorOn ? snap.TotalExecutedCount : 0L;
            phaseStartDeferred = raptorOn ? snap.TotalDeferredCount : 0L;
            phaseStartCameraScheduled = raptorOn ? snap.CameraScheduledUpdates : 0L;
            phaseStartCameraSkipped = raptorOn ? snap.CameraSkippedUpdates : 0L;
            phaseStartTierTransitions = raptorOn ? snap.TotalTierTransitions : 0L;
            phaseStartZoneTransitions = raptorOn ? snap.TotalZoneTransitions : 0L;
            phaseStartCameraTransitions = raptorOn ? snap.TotalCameraTransitions : 0L;
        }

        private void AccumulateSample(float dtSec, float dtMs)
        {
            if (phaseFrameCount < MaxFrameSamples)
                frameTimesMs[phaseFrameCount] = dtMs;

            phaseFrameCount++;
            accumDurationSec += dtSec;

            if (runtime.IsEnabled)
            {
                RaptorDiagnosticsSnapshot snap = runtime.GetDiagnosticsSnapshot();
                accumOverheadMs += snap.LastRaptorOverheadMs;
                accumAdaptiveMs += snap.LastAdaptiveOverheadMs;
                accumZoneMs += snap.LastZoneEvaluationMs;
                accumCameraMs += snap.LastCameraEvaluationMs;
            }
        }

        private RaptorBenchmarkPhaseResult FinalizePhaseResult(bool raptorOn)
        {
            int count = Mathf.Min(phaseFrameCount, MaxFrameSamples);
            double sumMs = 0.0;
            double maxMs = 0.0;
            for (int i = 0; i < count; i++)
            {
                float v = frameTimesMs[i];
                sortScratch[i] = v;
                sumMs += v;
                if (v > maxMs)
                    maxMs = v;
            }

            if (count > 1)
                Array.Sort(sortScratch, 0, count);

            int p95Idx = count > 0 ? Mathf.Clamp(Mathf.CeilToInt(count * 0.95f) - 1, 0, count - 1) : 0;
            double p95Ms = count > 0 ? sortScratch[p95Idx] : 0.0;
            double avgMs = count > 0 ? sumMs / count : 0.0;
            double fps = avgMs > 0.001 ? 1000.0 / avgMs : 0.0;

            long execs = 0L;
            long deferred = 0L;
            long camScheduled = 0L;
            long camSkipped = 0L;
            long tierTrans = 0L;
            long zoneTrans = 0L;
            long camTrans = 0L;
            if (raptorOn)
            {
                RaptorDiagnosticsSnapshot endSnap = runtime.GetDiagnosticsSnapshot();
                execs = Math.Max(0L, endSnap.TotalExecutedCount - phaseStartExecutions);
                deferred = Math.Max(0L, endSnap.TotalDeferredCount - phaseStartDeferred);
                camScheduled = Math.Max(0L, endSnap.CameraScheduledUpdates - phaseStartCameraScheduled);
                camSkipped = Math.Max(0L, endSnap.CameraSkippedUpdates - phaseStartCameraSkipped);
                tierTrans = Math.Max(0L, endSnap.TotalTierTransitions - phaseStartTierTransitions);
                zoneTrans = Math.Max(0L, endSnap.TotalZoneTransitions - phaseStartZoneTransitions);
                camTrans = Math.Max(0L, endSnap.TotalCameraTransitions - phaseStartCameraTransitions);
            }

            return new RaptorBenchmarkPhaseResult
            {
                RaptorEnabled = raptorOn,
                IsEditor = Application.isEditor,
                IsDevelopmentBuild = Debug.isDebugBuild,
                FrameCount = count,
                DurationSeconds = accumDurationSec,
                AvgFrameTimeMs = avgMs,
                P95FrameTimeMs = p95Ms,
                MaxFrameTimeMs = maxMs,
                EstimatedFps = fps,
                AvgRaptorOverheadMs = count > 0 ? accumOverheadMs / count : 0.0,
                AvgAdaptiveEvaluationMs = count > 0 ? accumAdaptiveMs / count : 0.0,
                AvgZoneEvaluationMs = count > 0 ? accumZoneMs / count : 0.0,
                AvgCameraEvaluationMs = count > 0 ? accumCameraMs / count : 0.0,
                TotalWorkloadExecutions = execs,
                WorkloadExecutionsPerSecond = accumDurationSec > 0.0001 ? execs / accumDurationSec : 0.0,
                TotalDeferredExecutions = deferred,
                CameraScheduledExecutions = camScheduled,
                CameraSkippedExecutions = camSkipped,
                TotalSkippedExecutions = deferred + camSkipped,
                TierTransitionsObserved = tierTrans,
                ZoneTransitionsObserved = zoneTrans,
                CameraTransitionsObserved = camTrans
            };
        }
    }
}
