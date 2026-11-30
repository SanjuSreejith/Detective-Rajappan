# RAPTOR Architecture

This document describes the **actual implemented architecture** of RAPTOR (Phases 1–5) as present in `Assets/RAPTOR/Runtime/` and `Assets/RAPTOR/Integrations/`.

---

## 1. High-Level System Overview

`RAPTOR.Runtime` is compiled as an independent assembly (`Assets/RAPTOR/Runtime/RAPTOR.Runtime.asmdef` with `"references": []`). Game-specific adapters live outside the core assembly in `Assets/RAPTOR/Integrations/`.

```mermaid
flowchart TD
    Runtime["RaptorRuntime (MonoBehaviour Singleton)"]
    Profile["RaptorProfile / RaptorProfileData"]
    Registry["RaptorStateRegistry"]
    Monitor["RaptorMonitor (Ring Buffer & Snapshots)"]

    Scheduler["RaptorBudgetManager (Priority + Soft Budget)"]
    Zones["RaptorZoneManager (Room Relevance)"]
    Adaptive["RaptorAdaptiveManager (Entity Tiering)"]
    Scorer["RaptorPerceptualScorer (Distance / FOV / LOS)"]
    Cameras["RaptorCameraManager (Secondary & Mirror Cameras)"]

    Adapters["Optional Integrations (Assets/RAPTOR/Integrations)"]

    Profile --> Runtime
    Runtime --> Scheduler
    Runtime --> Registry
    Runtime --> Monitor
    Runtime --> Zones
    Runtime --> Adaptive
    Runtime --> Cameras

    Adaptive --> Scorer
    Zones -->|Zone Relevance Boosts| Adaptive
    Zones -->|Zone Relevance| Cameras

    Zones -->|Scheduled via| Scheduler
    Adaptive -->|Scheduled via| Scheduler
    Cameras -->|Scheduled via| Scheduler

    Adapters -->|Registers & Restores| Runtime
    Adapters -->|Captures Original State| Registry
```

---

## 2. Core Runtime (`RaptorRuntime`)

File: `Assets/RAPTOR/Runtime/Core/RaptorRuntime.cs`

- **Lifecycle:** Singleton-guarded `MonoBehaviour` (`RaptorRuntime.Instance`) with optional `DontDestroyOnLoad`. Initializes managers lazily via `EnsureInitialized()`.
- **Update Loop:** Each `Update()` (when `raptorEnabled` is true) resolves the active observer (`Camera`, `Transform`, or manual `RaptorPerceptualObserver`), synchronizes observer state to `Adaptive`, `Zones`, and `Cameras`, steps `Scheduler.Tick(...)`, and records frame diagnostics in `Monitor`.
- **Manual Stepping (Testing):** `StepManual(float unscaledTime, float deltaTime)` advances the scheduler and diagnostics deterministically in EditMode tests without requiring Play Mode.
- **Observer Sync:** `SetManualObserver(RaptorPerceptualObserver)` immediately forwards observer state to `Adaptive?.SetObserver(...)`, `Zones?.SetObserverPosition(...)`, and `Cameras?.SetObserver(...)`.

---

## 3. Scheduler & Budget (`RaptorBudgetManager`)

File: `Assets/RAPTOR/Runtime/Scheduler/RaptorBudgetManager.cs`

`RaptorBudgetManager` executes registered `IRaptorWorkload` instances using generational handles (`RaptorWorkloadHandle`) and five priority buckets (`RaptorWorkloadPriority`: `Critical`, `High`, `Normal`, `Low`, `Background`).

Each `Tick(unscaledTime, deltaTime, in profile)` executes in three passes:

```mermaid
flowchart LR
    P1["Pass 1: Critical Bucket"] --> P2["Pass 2: Deadline Escalation (Non-Critical Overdue)"]
    P2 --> P3["Pass 3: Non-Critical Round-Robin (Priority Order)"]
    P3 --> Flush["FlushPendingMutations (Safe Add/Remove)"]
```

- **Pass 1 (Critical):** Runs due `Critical` workloads. When `bypassBudgetForCriticalWorkloads` is enabled, Critical workloads ignore `softExecutionBudgetMs` and `maxWorkloadsPerFrame`.
- **Pass 2 (Deadline Escalation):** When `enforceMaxDeferralDeadlines` is enabled, any non-critical workload whose `deadlineTime` (`nextDueTime + maxDeferralSeconds`) has elapsed is executed to prevent starvation.
- **Pass 3 (Budgeted Round-Robin):** Dispatches remaining due non-critical workloads in priority order using per-bucket round-robin cursors until `maxWorkloadsPerFrame` or `softExecutionBudgetMs` is reached.
- **Deferred Mutation & Auto-Pruning:** Registrations/unregistrations triggered inside `ExecuteWorkload` callbacks are queued and flushed safely after `Tick`. Destroyed `UnityEngine.Object` workloads (`IsWorkloadAlive`) are automatically marked `pendingRemoval` and pruned during `Tick`.

---

## 4. Perceptual Scoring & Simulation Tiers

Files:
- `Assets/RAPTOR/Runtime/Simulation/RaptorPerceptualScorer.cs`
- `Assets/RAPTOR/Runtime/Simulation/RaptorAdaptiveManager.cs`
- `Assets/RAPTOR/Runtime/Simulation/RaptorSimulationTypes.cs`

### Perceptual Scoring (`RaptorPerceptualScorer`)

Computes a normalized relevance score in `[0, 1]` from:
- **Distance** (`nearFullDistance` to `maxRelevantDistance`, weighted by `distanceWeight`)
- **Field of View** (observer forward alignment + `peripheralFovMarginDegrees`, weighted by `fovWeight`)
- **Visibility / Line-of-Sight** (cached staggered physics raycasts when `enableVisibilityChecks` is enabled, bounded by `maxVisibilityChecksPerEvaluation`, weighted by `visibilityWeight`)
- **Gameplay Relevance** (`IRaptorAdaptiveEntity.GameplayRelevance`, weighted by `gameplayRelevanceWeight`)
- **Additive Boosts:** `activeInteractionBoost` and `activeEncounterBoost`

### Simulation Tiers (`RaptorSimulationTier`)

`RaptorAdaptiveManager` maps perceptual scores (plus optional zone relevance boosts via `IRaptorZoneMember`) to four tiers:

| Tier | Intent |
| --- | --- |
| `Full` | Unthrottled / baseline behavior |
| `Reduced` | Moderate cadence reduction / lower fidelity |
| `Lightweight` | Coarse cadence / minimal ambient activity |
| `Dormant` | Suspended or ultra-low-frequency background state |

**Stability Guards:**
- **Hysteresis:** Prevents rapid tier flipping around threshold boundaries.
- **Upgrade / Downgrade Cooldowns:** `upgradeCooldownSeconds` and `downgradeCooldownSeconds` prevent per-frame oscillation when an observer crosses boundaries repeatedly.

---

## 5. Zone Manager & Relevance (`RaptorZoneManager`)

Files:
- `Assets/RAPTOR/Runtime/Zones/RaptorZoneManager.cs`
- `Assets/RAPTOR/Runtime/Zones/RaptorZoneTypes.cs`

Zones (`IRaptorZone`) represent bounded spatial areas (e.g., rooms) with optional adjacency (`GetConnectedZone`) and importance weights.

`RaptorZoneManager` classifies each valid zone into `RaptorZoneRelevanceState`:
- `Current` — Observer is inside the zone (`CheckContainsPosition` or `ContainsPlayer`)
- `Connected` — Directly adjacent to a `Current` zone
- `Nearby` — Within `nearbyZoneDistance`
- `Relevant` — Within `maxRelevantZoneDistance`
- `Distant` — Beyond `maxRelevantZoneDistance`

Zone relevance states drive:
1. Registered `IRaptorZoneWorkload` callbacks (`ApplyZoneSimulationState(zoneState, assignedTier, relevanceScore)`).
2. Zone relevance boosts for `IRaptorZoneMember` adaptive entities in `RaptorAdaptiveManager`.
3. Optional zone association for `IRaptorCameraWorkload` cameras in `RaptorCameraManager`.

---

## 6. ForceFull System

`ForceFull` guarantees that safety-critical or actively engaged systems always run at `RaptorSimulationTier.Full` regardless of distance or zone state:
- **Adaptive Entities:** `IRaptorAdaptiveEntity.ForceFullSimulation`, `IsInActiveInteraction`, `IsInActiveEncounter`, or an assigned `IRaptorZone` with `ForceFullZone == true`.
- **Zone Workloads:** `IRaptorZoneWorkload.ForceFullExecution` or target `IRaptorZone.ForceFullZone`.
- **Camera Workloads:** `IRaptorCameraWorkload.ForceFullExecution`, `IsSafetyProtected(workload)` (e.g., `Camera.main` or `MainCamera`-tagged cameras), or target `IRaptorZone.ForceFullZone`.

Precedence is additive: if *any* active `ForceFull` source is true, the target stays in `Full`. Releasing one source while another remains true preserves `Full`.

---

## 7. State Restoration & Kill Switch

File: `Assets/RAPTOR/Runtime/Core/RaptorStateRegistry.cs`

- **Baseline Capture:** `RaptorStateRegistry` records original component values once (particle emission rates/enabled flags, `Behaviour.enabled`, `Light` intensity/enabled, `AudioSource` volume/mute, etc.) before RAPTOR modifies them. Repeated enable/disable cycles do **not** overwrite the captured baseline with throttled values.
- **Kill Switch (`RaptorRuntime.SetEnabled(false)`):**
  1. Halts scheduler dispatches (`systemsActiveState = false`).
  2. Calls `RestoreOriginalState()` on all adaptive entities, zone workloads, and `RaptorStateRegistry` entries.
  3. Calls `RestoreManagedState()` / `RestoreCameraState()` on all registered `RaptorCameraManager` camera workloads.

---

## 8. Camera & Mirror Integration (`RaptorCameraManager`)

Files:
- `Assets/RAPTOR/Runtime/Cameras/RaptorCameraManager.cs`
- `Assets/RAPTOR/Runtime/Cameras/RaptorCameraTypes.cs`
- `Assets/RAPTOR/Integrations/RaptorSecondaryCameraAdapter.cs`
- `Assets/RAPTOR/Integrations/RaptorMirrorAdapter.cs`

```mermaid
flowchart TD
    Reg["RegisterCameraWorkload(workload)"] --> SafeCheck{"IsSafetyProtected? (MainCamera / Camera.main)"}
    SafeCheck -->|Yes| Forced["slot.forcedFull = true (Never Throttled)"]
    SafeCheck -->|No| Eval["Evaluate Tier (Distance, Visibility, Zone, Activity)"]
    Eval --> Action{"Render Action"}
    Action -->|Full| Cont["FullContinuous (Native Camera.enabled = true, 1.0x RT)"]
    Action -->|Reduced / Lightweight| Throttled["ThrottledInterval / UpdateOnMovementOnly (Camera.Render() via Scheduler + Optional RT Scale)"]
    Action -->|Dormant| Susp["Suspended (Camera.enabled = false, Restored on Upgrade or Kill Switch)"]
```

- **Primary Camera Protection:** Both `RaptorSecondaryCameraAdapter` (rejects `MainCamera` at adapter level) and `RaptorCameraManager` (`IsSafetyProtected` forces `slot.forcedFull = true`) protect primary gameplay cameras.
- **RenderTexture Scaling:** When `allowRenderTextureScaling` is enabled in `RaptorCameraOptimizationSettings`, adapters can temporarily bind scaled temporary RenderTextures in `Reduced`/`Lightweight` tiers and restore the original `Camera.targetTexture` (and material texture bindings for mirrors) on `Full` or kill switch.

---

## 9. Diagnostics & Validation

Files:
- `Assets/RAPTOR/Runtime/Diagnostics/RaptorMonitor.cs`
- `Assets/RAPTOR/Runtime/Diagnostics/RaptorValidationBenchmark.cs`
- `Assets/RAPTOR/Integrations/RaptorValidationHud.cs`
- `Assets/RAPTOR/Integrations/Editor/RaptorDiagnosticsWindow.cs`

- **`RaptorMonitor`:** Fixed-capacity ring buffer producing zero-allocation `RaptorDiagnosticsSnapshot` structs (frame times, scheduler overhead, adaptive/zone/camera evaluation times, tier counts, deferred counts, and transition totals).
- **`RaptorBenchmarkSession`:** Runs a deterministic `WarmupFirst → SamplingFirst (ON) → SettlingSwitch → SamplingSecond (OFF) → Completed` comparison and restores the runtime's exact initial `IsEnabled` state when finished or cancelled.
- **HUD & Editor Window:** `RaptorValidationHud` (`F8` benchmark, `F9` HUD, `F10` kill switch) and `Tools > RAPTOR > Diagnostics & Validation Window`.
