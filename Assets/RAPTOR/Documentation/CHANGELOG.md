# RAPTOR Changelog

All entries below reflect implemented code and verified repository state across Phases 1–5.

---

## Phase 5 — Stress Testing & Stabilization
- **Budget Manager Lifecycle Pruning:** Updated `RaptorBudgetManager` (`IsWorkloadAlive`, Pass 1/2/3, `ExecuteSlot`) to automatically detect and prune destroyed `UnityEngine.Object` workloads during `Tick(...)`.
- **Runtime Manual Observer Sync:** Updated `RaptorRuntime.SetManualObserver` to synchronize observer state immediately across `Adaptive`, `Zones`, and `Cameras`.
- **Validation Benchmark Enhancements:** Extended `RaptorBenchmarkPhaseResult` and `RaptorBenchmarkSession.FormatReport` with `IsEditor`, `IsDevelopmentBuild`, `AvgCameraEvaluationMs`, `TotalDeferredExecutions`, `CameraScheduledExecutions`, `CameraSkippedExecutions`, `TotalSkippedExecutions`, and `CameraTransitionsObserved`.
- **Stress & Lifecycle Test Suites:** Added `RaptorPhase5Tests.cs` (6 tests) and `RaptorPhase5AdapterTests.cs` (4 tests); full suite verified at **55/55 EditMode tests passing**.
- **Documentation & Freeze:** Added comprehensive documentation under `Assets/RAPTOR/Documentation/` and marked RAPTOR temporarily frozen for feature development.

## Phase 4 — Camera & Secondary Rendering Optimization
- Implemented `RaptorCameraManager` (`Assets/RAPTOR/Runtime/Cameras/RaptorCameraManager.cs`) and `RaptorCameraTypes.cs` for generational camera workload scheduling, visibility/distance/zone scoring, movement-only updates, and `MainCamera` safety protection (`IsSafetyProtected`).
- Implemented `RaptorSecondaryCameraAdapter` and `RaptorMirrorAdapter` in `Assets/RAPTOR/Integrations/` with optional RenderTexture resolution scaling and full baseline restoration on `Full` or kill switch.
- Added `RaptorPhase4Tests.cs` (4 tests) and `RaptorPhase4AdapterTests.cs` (3 tests).

## Phase 3.5–3.7 — Detective Rajappan Representative Integrations & Validation
- Added optional adapters: `RaptorHouseholdRoomZoneAdapter`, `RaptorResidentSafetyAdapter`, `RaptorAmbientParticleAdapter`, `RaptorFlickeringLightAdapter`, `RaptorAmbientAudioAdapter`, `RaptorAmbientAnimatorAdapter`, `RaptorFloatingThoughtAdapter`.
- Added validation tooling: `RaptorValidationBenchmark.cs`, `RaptorValidationHud.cs` (`F8`/`F9`/`F10`), `RaptorDiagnosticsWindow.cs`, and `RaptorDemoIntegrationTool.cs`.
- Added `RaptorPhase3AdapterTests.cs` (5 tests).

## Phase 3 — Zone & Room Relevance System
- Implemented `RaptorZoneManager` (`Assets/RAPTOR/Runtime/Zones/RaptorZoneManager.cs`) and `RaptorZoneTypes.cs` (`Current`, `Connected`, `Nearby`, `Relevant`, `Distant` states, adjacency propagation, `ForceFullZone`, and zone-relevance boosts integrated with `RaptorAdaptiveManager`).
- Added `RaptorPhase3Tests.cs` (9 tests).

## Phase 2 — Perceptual Scoring & Adaptive Simulation
- Implemented `RaptorPerceptualScorer` (distance, FOV, staggered cached line-of-sight, gameplay relevance, interaction/encounter boosts) and `RaptorAdaptiveManager` (4 tiers: `Full`, `Reduced`, `Lightweight`, `Dormant` with hysteresis and upgrade/downgrade cooldowns).
- Added `RaptorPhase2Tests.cs` (11 tests).

## Phase 1 — Core Runtime, Budgeted Scheduler & Diagnostics
- Implemented `RAPTOR.Runtime.asmdef` (assembly-independent), `RaptorRuntime`, `RaptorProfile` / `RaptorProfileData`, `RaptorBudgetManager` (5-priority cooperative scheduler with deadline escalation and round-robin cursors), `RaptorStateRegistry`, and `RaptorMonitor`.
- Added `RaptorPhase1Tests.cs` (13 tests).
