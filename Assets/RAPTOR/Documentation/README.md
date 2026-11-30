# RAPTOR — Runtime Adaptive Perceptual Throttling & Optimization Resource

**Status:** Temporarily Frozen (Phases 1–5 Complete)  
**Location:** `Assets/RAPTOR/` (inside the *Detective Rajappan* Unity project)  
**Core Runtime Assembly:** `RAPTOR.Runtime` (`Assets/RAPTOR/Runtime/RAPTOR.Runtime.asmdef`, zero external assembly references)  

---

## What RAPTOR Is

RAPTOR is a modular, safety-first runtime optimization framework for Unity. Rather than forcing every non-critical system to execute at full rate every frame regardless of player perception, RAPTOR coordinates **cooperative budgeted scheduling**, **perceptual relevance scoring**, **zone-based room simulation**, and **secondary camera/mirror throttling** behind explicit safety boundaries and a global kill switch.

## Goals

1. **Reduce unnecessary CPU and secondary rendering work** on decorative, ambient, or distant systems without altering core gameplay behavior.
2. **Preserve gameplay integrity** through `ForceFull` safety overrides, primary camera protection, and non-destructive baseline state restoration.
3. **Keep core runtime decoupled** (`RAPTOR.Runtime` has no dependencies on `Assembly-CSharp` or *Detective Rajappan* scripts; all game-specific bindings live in `Assets/RAPTOR/Integrations/`).
4. **Provide transparent diagnostics and A/B validation** (`RAPTOR ON` vs `RAPTOR OFF` benchmarking, HUD overlay, and Editor diagnostics window).

---

## Current Development Status

- **Implemented & Automated Tests Passing:** Phases 1–5 (55 EditMode tests across `RAPTOR.Tests.Editor` and `Assembly-CSharp-Editor`).
- **Scene Integration Validated (Editor Play Mode):** Phase 3.5–4 representative scene integration (including `RaptorValidationHud`, `RaptorDiagnosticsWindow`, `HouseholdRoomZone`, decorative particles, flickering lights, resident safety adapter, and `MirrorCamera` optimization).
- **Not Yet Validated:** Standalone player builds (Release/Development builds), extended multi-room soak profiling in standalone builds, and full-house scene rollout beyond representative objects.
- **Freeze State:** Feature development is **temporarily frozen** after Phase 5 stabilization. No Phase 6+ subsystems are being added at this time. See [FREEZE_STATUS.md](./FREEZE_STATUS.md).

---

## Systems Implemented

| Phase | System | Key Runtime Types |
| --- | --- | --- |
| Phase 1 | Core Runtime, Profiles, Budgeted Scheduler, Diagnostics | `RaptorRuntime`, `RaptorProfile`, `RaptorProfileData`, `RaptorBudgetManager`, `RaptorMonitor`, `RaptorStateRegistry` |
| Phase 2 | Perceptual Scoring & Adaptive Simulation Tiers | `RaptorPerceptualScorer`, `RaptorAdaptiveManager`, `RaptorSimulationTier` |
| Phase 3 | Room / Zone Relevance & Zone Workloads | `RaptorZoneManager`, `RaptorZoneRelevanceState`, `IRaptorZone`, `IRaptorZoneWorkload`, `IRaptorZoneMember` |
| Phase 3.5–3.7 | *Detective Rajappan* Optional Integrations & Validation Tools | `RaptorHouseholdRoomZoneAdapter`, `RaptorResidentSafetyAdapter`, `RaptorAmbientParticleAdapter`, `RaptorFlickeringLightAdapter`, `RaptorAmbientAudioAdapter`, `RaptorAmbientAnimatorAdapter`, `RaptorFloatingThoughtAdapter`, `RaptorValidationHud`, `RaptorValidationBenchmark`, `RaptorDiagnosticsWindow` |
| Phase 4 | Secondary Camera & Mirror Rendering Optimization | `RaptorCameraManager`, `IRaptorCameraWorkload`, `RaptorSecondaryCameraAdapter`, `RaptorMirrorAdapter` |
| Phase 5 | Stabilization, Destroyed-Object Pruning, Stress Tests & Benchmark Metrics | `RaptorBudgetManager` auto-pruning, `RaptorRuntime.SetManualObserver` sync, `RaptorBenchmarkSession` env/skip/transition metrics, `RaptorPhase5Tests`, `RaptorPhase5AdapterTests` |

---

## Current Limitations

- **Cooperative Scheduling Only:** `RaptorBudgetManager` does not preempt long-running single callbacks; it stops dispatching additional non-critical workloads once `softExecutionBudgetMs` or `maxWorkloadsPerFrame` is reached.
- **No GPU/Shader/Mesh LOD Subsystem:** RAPTOR manages C# workload cadences, component states, and secondary/RenderTexture camera schedules; it does not replace Unity's built-in LODGroup, occlusion culling, or SRP batcher.
- **Editor vs Standalone Benchmarks:** Preliminary ON/OFF frame-time deltas were observed in the Unity Editor, which includes Editor overhead and VSync/loop differences. Standalone Development/Release build benchmarks are required for authoritative performance claims.
- **Not Yet Extracted as a UPM Package:** RAPTOR remains embedded inside `Assets/RAPTOR/` in the *Detective Rajappan* project.

---

## Basic Usage Overview

1. Ensure a `RaptorRuntime` component exists in the scene (or use `Tools > RAPTOR > Verify or Setup Representative Scene Integration`).
2. Assign a `RaptorProfile` asset (or select a `RaptorProfilePreset`: `LowEnd`, `Balanced`, `HighEnd`).
3. Register custom workloads (`runtime.RegisterWorkload(...)`), adaptive entities (`runtime.RegisterAdaptiveEntity(...)`), zones (`runtime.RegisterZone(...)`), or secondary cameras (`runtime.RegisterCameraWorkload(...)`), or attach the optional `MonoBehaviour` adapters under `Assets/RAPTOR/Integrations/`.
4. Toggle RAPTOR safely at any time via `runtime.SetEnabled(bool)` (the global kill switch), which restores all captured baseline component/camera states.
5. Inspect runtime state using `Tools > RAPTOR > Diagnostics & Validation Window` or attach `RaptorValidationHud` (`F8` ON/OFF benchmark, `F9` HUD toggle, `F10` Kill Switch).

---

## Where RAPTOR Files Are Located

```text
Assets/RAPTOR/
├── Documentation/          # Architecture, guides, testing, changelog, freeze status
├── Runtime/                # Core assembly (RAPTOR.Runtime.asmdef, zero external refs)
│   ├── Cameras/            # Phase 4 secondary camera & mirror scheduling
│   ├── Core/               # RaptorRuntime, RaptorProfile, interfaces, state registry
│   ├── Diagnostics/        # RaptorMonitor, RaptorValidationBenchmark
│   ├── Scheduler/          # RaptorBudgetManager
│   ├── Simulation/         # RaptorPerceptualScorer, RaptorAdaptiveManager
│   └── Zones/              # RaptorZoneManager & zone types
├── Integrations/           # Optional game-specific adapters & HUD (Assembly-CSharp)
│   └── Editor/             # Diagnostics window, scene integration tool, adapter tests
└── Tests/
    └── Editor/             # Core EditMode unit & stress tests (RAPTOR.Tests.Editor.asmdef)
```

---

## Documentation Index

- [ARCHITECTURE.md](./ARCHITECTURE.md) — Internal systems, data flow, and Mermaid diagrams
- [INTEGRATION_GUIDE.md](./INTEGRATION_GUIDE.md) — Scene setup, profile config, and workload integration example
- [ADAPTER_GUIDE.md](./ADAPTER_GUIDE.md) — Writing safe, restorable optional adapters
- [SAFETY_GUIDE.md](./SAFETY_GUIDE.md) — Gameplay-critical protections, `ForceFull`, and kill switch rules
- [BENCHMARK_GUIDE.md](./BENCHMARK_GUIDE.md) — ON/OFF validation, HUD, Editor window, and build benchmarking
- [TESTING.md](./TESTING.md) — EditMode test suites, coverage, stress tests, and manual checklist
- [CHANGELOG.md](./CHANGELOG.md) — Implemented milestones across Phases 1–5
- [FREEZE_STATUS.md](./FREEZE_STATUS.md) — Current freeze status, verified state, and maintenance policy
