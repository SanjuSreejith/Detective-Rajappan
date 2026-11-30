# RAPTOR Testing Guide

---

## 1. Automated Test Structure

RAPTOR's automated tests are organized into two EditMode test locations:

1. **Core Framework Tests (`RAPTOR.Tests.Editor`):** `Assets/RAPTOR/Tests/Editor/RAPTOR.Tests.Editor.asmdef` (references `RAPTOR.Runtime`)
   - `RaptorPhase1Tests.cs` (13 tests) — Scheduler priorities, budget enforcement, deadline escalation, handles, `RaptorStateRegistry`, `RaptorMonitor`, `RaptorRuntime` manual stepping
   - `RaptorPhase2Tests.cs` (11 tests) — `RaptorPerceptualScorer` distance/FOV/LOS scoring, `RaptorAdaptiveManager` tiering, hysteresis, cooldowns, `ForceFull`
   - `RaptorPhase3Tests.cs` (9 tests) — `RaptorZoneManager` spatial containment, connected zone propagation, relevance boosts, destroyed zones, `ForceFullZone`
   - `RaptorPhase4Tests.cs` (4 tests) — `RaptorCameraManager` tiering, movement-only updates, `MainCamera` safety protection, kill-switch restoration
   - `RaptorPhase5Tests.cs` (6 tests) — 320-workload / 2,200-tick scheduler stress, destroyed `UnityEngine.Object` auto-pruning, kill-switch mid-run, 36-zone boundary oscillation stress, 20-camera stress, `RaptorBenchmarkSession` disabled-state preservation & metrics
2. **Integration Adapter Tests (`Assembly-CSharp-Editor`):** `Assets/RAPTOR/Integrations/Editor/`
   - `RaptorPhase3AdapterTests.cs` (5 tests) — `HouseholdRoomZone`, `AmbientParticle`, `FlickeringLight`, and `ResidentSafetyAdapter` (`ForceFull` during alert states)
   - `RaptorPhase4AdapterTests.cs` (3 tests) — `RaptorSecondaryCameraAdapter` and `RaptorMirrorAdapter` RT scaling and restoration
   - `RaptorPhase5AdapterTests.cs` (4 tests) — Missing-target safety, idempotent duplicate registration across all 9 adapters, repeated ON/OFF cycles without baseline overwrite, swapped/destroyed cameras, destroyed zone pruning

**Total Automated Coverage:** **55 EditMode tests** (43 core + 12 integration), all passing in Unity EditMode Test Runner.

---

## 2. How to Run EditMode Tests

1. In Unity Editor, open **Window → General → Test Runner**.
2. Select the **EditMode** tab.
3. Click **Run All** (or type `RAPTOR` in the search bar and click **Run Selected**).

For CLI execution when the project is **not** open in Unity Editor (`Temp\UnityLockfile` absent):
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\sanju\Detective-Rajappan" -runTests -testPlatform EditMode -testFilter RAPTOR -logFile -
```

---

## 3. Manual Validation Checklist (Play Mode / Scene)

Run this checklist in the `House` scene after any integration change:
- [ ] Primary player movement, crouch, hide-under-bed, and `MainCamera` look feel completely responsive.
- [ ] Doors, drawers, wardrobes, clues, and light switches operate identically with RAPTOR ON and OFF.
- [ ] Resident AI detection, suspicion, investigation, and confrontation trigger `ForceFull` via `RaptorResidentSafetyAdapter`.
- [ ] Distant mirrors (`MirrorCamera`) and decorative particles/flickering lights throttle cleanly and restore immediately when approached or when `F10` (kill switch) is pressed.
- [ ] `RaptorDiagnosticsWindow` and `RaptorValidationHud` (`F8` / `F9`) report live tier/zone/camera transitions without console errors.

---

## 4. What Automated EditMode Tests Cannot Verify

- Actual GPU frame-time savings in standalone builds (EditMode tests use `StepManual` and stub/headless components).
- Visual quality of scaled mirror RenderTextures, shader reflections, and particle pop-in during real first-person walkthroughs.
- Editor vs standalone player overhead differences and VSync/driver frame pacing.
