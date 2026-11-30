# RAPTOR Benchmark & Diagnostics Guide

This guide covers how to measure, interpret, and reproduce `RAPTOR ON` vs `RAPTOR OFF` validation results using the implemented diagnostics tools.

---

## 1. Validation Tools Implemented

1. **`RaptorValidationHud`** (`Assets/RAPTOR/Integrations/RaptorValidationHud.cs`)
   - Play Mode on-screen overlay (`showOverlay`, zero work/allocations when hidden).
   - **Hotkeys (Input System):**
     - `F8`: Start / cancel `RAPTOR ON vs OFF` comparison (`RaptorBenchmarkSession`).
     - `F9`: Toggle overlay visibility.
     - `F10`: Toggle RAPTOR global kill switch (`RaptorRuntime.SetEnabled`).
2. **`RaptorDiagnosticsWindow`** (`Assets/RAPTOR/Integrations/Editor/RaptorDiagnosticsWindow.cs`)
   - Open via **Tools → RAPTOR → Diagnostics & Validation Window**.
   - Shows live snapshot metrics (registered workloads, zones, adaptive entities, secondary cameras, tier distribution, transition counts, overhead timings, and ON/OFF comparison controls).
3. **`RaptorBenchmarkSession`** (`Assets/RAPTOR/Runtime/Diagnostics/RaptorValidationBenchmark.cs`)
   - Executes `WarmupFirst → SamplingFirst (RAPTOR ON) → SettlingSwitch → SamplingSecond (RAPTOR OFF) → Completed`.
   - Preallocates sample buffers (`MaxFrameSamples = 1024`) and guarantees restoration of the runtime's original `IsEnabled` state upon completion or `CancelAndRestore()`.

---

## 2. Metrics Reported

`RaptorBenchmarkPhaseResult` and `RaptorBenchmarkSession.FormatReport` report:

| Metric | Meaning |
| --- | --- |
| **Environment Label** | `[Unity Editor]`, `[Development Build]`, or `[Release Build]` (`IsEditor`, `IsDevelopmentBuild`) |
| **Avg / P95 / Max Frame Time (ms)** | Mean, 95th-percentile, and worst frame delta observed during the sampling window |
| **Estimated FPS** | `1000.0 / AvgFrameTimeMs` |
| **RAPTOR Overheads (ms)** | `Scheduler+Monitor`, `Adaptive`, `Zones`, and `Cameras` evaluation costs (`AvgRaptorOverheadMs`, `AvgAdaptiveEvaluationMs`, `AvgZoneEvaluationMs`, `AvgCameraEvaluationMs`) |
| **Workload Frequency (Hz)** | Executed scheduled callbacks per second (`WorkloadExecutionsPerSecond`), plus `TotalWorkloadExecutions` and `TotalDeferredExecutions` |
| **Camera Activity** | `CameraScheduledExecutions` vs `CameraSkippedExecutions` |
| **Transitions (`T/Z/C`)** | Observed Tier (`TierTransitionsObserved`), Zone (`ZoneTransitionsObserved`), and Camera (`CameraTransitionsObserved`) transitions |
| **Delta (`OFF - ON`)** | `FrameTimeReductionMs`: positive means `RAPTOR ON` had lower average frame time than `RAPTOR OFF` |

---

## 3. Editor vs Standalone Build Benchmarking

### Why Editor Benchmarks Are Preliminary Only
- Unity Editor runs Scene/Inspector UI, domain/asset checks, and Editor-loop synchronization that add variable frame-time noise.
- Early Editor Play Mode measurements (such as `RAPTOR ON: Avg 8.685 ms, P95 10.487 ms, Max 14.343 ms` vs `RAPTOR OFF: Avg 9.456 ms, P95 12.753 ms, Max 14.930 ms`, delta `0.801 ms` on the representative scene) are **preliminary Editor observations**, not final standalone build performance claims.

### Why Short Benchmark Samples Are Preliminary
- Default HUD settings (`benchmarkFramesPerPhase = 120`, ~2 seconds at 60 FPS) capture only a brief stationary or scripted window.
- Short windows can miss room-boundary transitions, distant camera wakeups, or GC/shader spikes unrelated to RAPTOR.

---

## 4. Reproducible Test Procedure (Standalone Build)

1. Create a **Development** or **Release** standalone build with `RaptorValidationHud` attached (or trigger `RaptorBenchmarkSession` via test harness).
2. Disable VSync or lock frame-rate behavior consistently across runs, and close background GPU/CPU-heavy applications.
3. Stand at a reproducible starting location (e.g., Main Hall) and run a **300–600 frame** comparison (`F8`), then repeat along a reproducible multi-room walkthrough (Main Hall → Bedrooms → Kitchen/Dining).
4. Record the formatted report (`[Development Build]` / `[Release Build]`), noting Avg, P95, Max, RAPTOR overhead breakdown, and `Skipped` / `Deferred` counts.
5. Verify via `F10` (kill switch) that all mirrors, lights, particles, and audio return cleanly to their original appearance.
