# RAPTOR Adapter Development Guide

Optional adapters bridge game-specific Unity components (`HouseholdRoomZone`, `MirrorCamera`, `FlickeringLight`, etc.) to `RAPTOR.Runtime` without polluting the core assembly.

---

## 1. Design Principles & Core Separation

- **Zero Core Coupling:** Never add game-specific references (`Assembly-CSharp`) into `Assets/RAPTOR/Runtime/`. All adapters live in `Assets/RAPTOR/Integrations/` (or a game's own integration folder).
- **Non-Invasive Wrapping:** Adapters observe or modulate target components externally. Do **not** rewrite core AI, puzzle, or interaction scripts just to support an adapter.
- **Opt-In Lifecycle:** Removing an adapter component from a GameObject must leave the underlying gameplay object functioning normally.

---

## 2. Workload Lifecycle & Idempotent Registration

Every adapter should implement `TryBindAndRegister(RaptorRuntime runtime)` and `UnregisterFromRuntime()`:

1. **Null & Target Guards:** Check `runtime != null` and verify required target components exist (`IsWorkloadValid` / `IsCameraWorkloadValid`). Return `false` cleanly if missing.
2. **Idempotency:** If already registered with the same `runtime` and handle is valid (`runtime.Zones.IsWorkloadHandleValid(handle)` or `handle.IsValid`), return `true` without creating duplicate registrations.
3. **Clean Teardown:** Call `UnregisterFromRuntime()` in `OnDisable()` and `OnDestroy()`, and restore original state before clearing `boundRuntime` and handles.

---

## 3. State Capture & Restoration

**Golden Rule:** Capture baseline state **once** before any RAPTOR modification, and never overwrite that baseline with throttled values.

- Use a `bool baselineCaptured` guard inside the adapter, and/or register components with `runtime.StateRegistry` (`CaptureBehaviour`, `CaptureParticleSystem`, `CaptureLight`, `CaptureAudioSource`).
- `RaptorStateRegistry` records only the first capture per Unity instance ID, protecting against repeated `SetEnabled(true)` / `SetEnabled(false)` cycles overwriting original values.
- Implement `RestoreOriginalState()` (for zone workloads) or `RestoreCameraState()` (for camera workloads) so `RaptorRuntime.SetEnabled(false)` restores exact pre-RAPTOR values (e.g., `AudioSource.volume`, `AudioSource.mute`, `Animator.speed`, `Animator.cullingMode`, `Camera.targetTexture`, `Camera.enabled`).

---

## 4. Scheduling, Zone Relevance & ForceFull Safety

- **Zone Relevance (`IRaptorZoneWorkload`):**
  - Expose `TargetZone => explicitZoneOverride ?? zoneAdapter;` so adapters can be explicitly bound via `SetZone(IRaptorZone)` or auto-resolved from a parent `RaptorHouseholdRoomZoneAdapter`.
  - Handle all four `RaptorSimulationTier` values (`Full`, `Reduced`, `Lightweight`, `Dormant`) in `ApplyZoneSimulationState(...)`, calling `RestoreOriginalState()` on `Full`.
- **Scheduled Execution (`IRaptorWorkload`):**
  - If the adapter steps animation/motion when `Behaviour.enabled` is disabled in `Reduced`/`Lightweight` (such as `RaptorFloatingThoughtAdapter` or `RaptorFlickeringLightAdapter`), always integrate using `elapsedSinceLastRun` passed to `ExecuteWorkload(float elapsedSinceLastRun)`.
- **ForceFull Safety:**
  - Never override gameplay-critical state. Check `ForceFullExecution` (and any paired safety adapter such as `RaptorResidentSafetyAdapter.ForceFullSimulation`) before throttling.
  - For camera adapters, **never** manage `Camera.main` or any camera tagged `"MainCamera"`.

---

## 5. Testing an Adapter

Every new adapter should have EditMode tests in `Assets/RAPTOR/Integrations/Editor/` verifying:
1. Missing target components fail safely (`TryBindAndRegister` returns `false` or safely no-ops without exceptions).
2. Calling `TryBindAndRegister(runtime)` twice does not create duplicate registrations.
3. Stepping `runtime.StepManual(simTime, dt)` transitions the adapter out of `Full` when distant.
4. Repeated `SetEnabled(false)` / `SetEnabled(true)` cycles always restore the exact original values without re-capturing throttled state.
5. Destroying the target GameObject mid-run does not throw exceptions during subsequent `StepManual(...)` ticks.
