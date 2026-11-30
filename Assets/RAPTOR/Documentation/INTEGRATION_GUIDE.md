# RAPTOR Integration Guide

This guide explains how RAPTOR is integrated into a Unity scene (specifically the *Detective Rajappan* project) using the existing Phase 1–5 APIs.

---

## 1. Initial Setup

1. **Automated Representative Scene Setup (Editor Menu):**
   - Run **Tools → RAPTOR → Verify or Setup Representative Scene Integration** (`RaptorDemoIntegrationTool.cs`) to create or verify a `RaptorRuntime` object and bind representative room zones, decorative particles, flickering lights, resident safety adapters, and mirrors.
   - Run **Tools → RAPTOR → Attach Validation HUD to Runtime** to attach `RaptorValidationHud` for Play Mode diagnostics and ON/OFF benchmarking.
2. **Manual Runtime Setup:**
   - Create a GameObject (e.g., `RAPTOR_Runtime`) and add `RaptorRuntime`.
   - Set the observer camera via `runtime.SetObserver(Camera)` or `runtime.SetObserver(Transform, fov)` (if omitted, `RaptorRuntime` falls back to `Camera.main` when available).

---

## 2. Profile Setup

1. Create a `RaptorProfile` asset (`Create > RAPTOR > Profile`) or configure `RaptorProfileData` in code:
   - **Presets:** `RaptorProfilePreset.LowEnd`, `RaptorProfilePreset.Balanced`, `RaptorProfilePreset.HighEnd`, or `Custom`.
2. Assign the `RaptorProfile` asset to `RaptorRuntime` in the Inspector, or call `runtime.SetCustomProfileData(profileData)` at runtime.
3. Key settings inside `RaptorProfileData`:
   - **Scheduler:** `softExecutionBudgetMs`, `maxWorkloadsPerFrame`, `bypassBudgetForCriticalWorkloads`, `enforceMaxDeferralDeadlines`
   - **Perceptual Scoring (`perceptualScoring`):** `nearFullDistance`, `maxRelevantDistance`, `enableVisibilityChecks`, `visibilityCacheDurationSeconds`
   - **Adaptive Simulation (`adaptiveSimulation`):** `evaluationIntervalSeconds`, `upgradeCooldownSeconds`, `downgradeCooldownSeconds`
   - **Zones (`zoneSimulation`):** `nearbyZoneDistance`, `maxRelevantZoneDistance`, `zoneDowngradeCooldownSeconds`
   - **Cameras (`cameraOptimization`):** `reducedIntervalSeconds`, `lightweightIntervalSeconds`, `dormantIntervalSeconds`, `allowRenderTextureScaling`

---

## 3. Manager Access & Registration

`RaptorRuntime` exposes all core managers after initialization:
- `runtime.Scheduler` (`RaptorBudgetManager`)
- `runtime.Zones` (`RaptorZoneManager`)
- `runtime.Adaptive` (`RaptorAdaptiveManager`)
- `runtime.Cameras` (`RaptorCameraManager`)
- `runtime.StateRegistry` (`RaptorStateRegistry`)
- `runtime.Monitor` (`RaptorMonitor`)

Registration helpers on `RaptorRuntime`:
- `runtime.RegisterWorkload(IRaptorWorkload, RaptorWorkloadPriority, intervalSeconds, maxDeferralSeconds)`
- `runtime.RegisterAdaptiveEntity(IRaptorAdaptiveEntity)`
- `runtime.RegisterZone(IRaptorZone)`
- `runtime.RegisterZoneWorkload(IRaptorZoneWorkload, IRaptorZone optionalZone = null)`
- `runtime.RegisterCameraWorkload(IRaptorCameraWorkload)`

---

## 4. Zone Integration

- Attach `RaptorHouseholdRoomZoneAdapter` alongside `HouseholdRoomZone` (and its bounding `Collider`) to register rooms as `IRaptorZone` instances.
- Connect adjacent rooms in the Inspector or via `HouseholdRoomZone` references so `RaptorZoneManager` marks neighboring rooms as `Connected` when the player is in an adjacent `Current` room.
- Non-critical ambient scripts inside a room can implement `IRaptorZoneWorkload` or attach optional adapters (`RaptorAmbientParticleAdapter`, `RaptorFlickeringLightAdapter`, `RaptorAmbientAudioAdapter`, `RaptorAmbientAnimatorAdapter`, `RaptorFloatingThoughtAdapter`).

---

## 5. Optional Adapters

Available optional `MonoBehaviour` adapters in `Assets/RAPTOR/Integrations/`:

| Adapter | Target System | Optimization Behavior |
| --- | --- | --- |
| `RaptorHouseholdRoomZoneAdapter` | `HouseholdRoomZone` | Exposes room bounds, adjacency, and player containment to `RaptorZoneManager` |
| `RaptorResidentSafetyAdapter` | `HouseholdResidentAI` | Monitors alert/investigation/confrontation states; forces `Full` without modifying core AI |
| `RaptorAmbientParticleAdapter` | `ParticleSystem` | Scales emission rate in `Reduced`/`Lightweight`; disables emission in `Dormant` |
| `RaptorFlickeringLightAdapter` | `FlickeringLight` | Throttles flicker updates; disables flicker script in `Dormant` while preserving `Light.enabled` |
| `RaptorAmbientAudioAdapter` | `AudioSource` | Scales ambient volume; mutes in `Dormant` |
| `RaptorAmbientAnimatorAdapter` | `Animator` | Scales playback speed / culling mode; disables `Animator` in `Dormant` |
| `RaptorFloatingThoughtAdapter` | `FloatingThought` | Steps wobble at throttled intervals; disables in `Dormant` |
| `RaptorSecondaryCameraAdapter` | Secondary `Camera` + `RenderTexture` | Throttles `Camera.Render()` and optionally scales RT; rejects `MainCamera` |
| `RaptorMirrorAdapter` | `MirrorCamera` | Throttles mirror reflection `Camera.Render()` and scales RT; respects `ForceFullExecution` |

---

## 6. ForceFull Overrides, Diagnostics & Kill Switch

- **ForceFull:** Set `ForceFullExecution = true` on a workload/camera adapter or `ForceFullZone = true` on a zone during cutscenes, clue inspection, or alert states.
- **Diagnostics:** Open **Tools → RAPTOR → Diagnostics & Validation Window** (`RaptorDiagnosticsWindow`) or use `RaptorValidationHud` (`F9` overlay, `F8` ON/OFF benchmark).
- **Kill Switch:** Call `RaptorRuntime.Instance.SetEnabled(false)` (or press `F10` in `RaptorValidationHud`) to halt RAPTOR and restore all original component and camera states.

---

## 7. Practical Example: Integrating a New Generic Workload

```csharp
using RAPTOR;
using UnityEngine;

public sealed class CeilingFanAmbientWorkload : MonoBehaviour, IRaptorWorkload
{
    [SerializeField] private float degreesPerSecond = 90f;
    private RaptorRuntime boundRuntime;
    private RaptorWorkloadHandle handle = RaptorWorkloadHandle.Invalid;

    public string WorkloadName => gameObject.name + ".CeilingFan";

    private void OnEnable()
    {
        boundRuntime = RaptorRuntime.Instance;
        if (boundRuntime != null)
        {
            handle = boundRuntime.RegisterWorkload(
                this,
                RaptorWorkloadPriority.Low,
                intervalSeconds: 0.033f,
                maxDeferralSeconds: 0.25f);
        }
    }

    private void OnDisable()
    {
        if (boundRuntime != null && handle.IsValid)
            boundRuntime.UnregisterWorkload(handle);
        handle = RaptorWorkloadHandle.Invalid;
    }

    public void ExecuteWorkload(float elapsedSinceLastRun)
    {
        // Use elapsedSinceLastRun (not Time.deltaTime) so rotation stays speed-accurate when throttled.
        transform.Rotate(Vector3.up, degreesPerSecond * elapsedSinceLastRun, Space.Self);
    }
}
```
