# RAPTOR Safety Guide

RAPTOR is designed around **zero-regression gameplay safety**. Throttling the wrong system can break detective investigations, soft-lock doors/puzzles, or cause camera sickness.

---

## 1. Systems That Must Never Be Blindly Optimized

Do **not** attach throttling adapters or defer updates on:

| System | Why It Must Stay Unthrottled |
| --- | --- |
| **Player Controls & Input** | First-person movement, look, crouch, hide-under-bed, and interaction raycasts require frame-accurate responsiveness. |
| **Primary Gameplay Cameras** | `Camera.main` / `MainCamera`-tagged cameras must never be frame-skipped or resolution-scaled. (`RaptorCameraManager` enforces `IsSafetyProtected` and `RaptorSecondaryCameraAdapter` rejects `MainCamera`.) |
| **Dialogue & Subtitles** | Choice timing, lip-sync/audio lines, and NPC conversation state machines must never stall. |
| **Puzzles & Interactive Props** | Doors, drawers, wardrobes, locks, light switches, and trigger colliders must respond immediately on player interaction. |
| **Clues & Evidence Systems** | Clue discovery, inspection UI, journal updates, and evidence state flags must always execute at full fidelity. |
| **Resident Detection & Confrontation AI** | Line-of-sight detection, suspicion meters, investigation, chase, and confrontation logic must remain unthrottled. (`RaptorResidentSafetyAdapter` observes `HouseholdResidentAI` alert/investigation/confrontation states and forces `Full` without altering core AI.) |
| **Cutscenes & Scripted Events** | Any active scripted sequence must assert `ForceFullExecution` / `ForceFullZone`. |

---

## 2. State Restoration Guarantees

- **Original State Preservation:** `RaptorStateRegistry` and all Phase 3/4 adapters capture original values once before applying any tier reduction.
- **No Side-Effect Leakage:** Example: `RaptorFlickeringLightAdapter` only toggles `FlickeringLight.enabled` (and scales intensity during flicker), **never** disabling `Light.enabled` so interactive `LightSwitch` gameplay states remain intact.
- **RenderTexture Cleanup:** `RaptorSecondaryCameraAdapter` and `RaptorMirrorAdapter` restore original `Camera.targetTexture` (and mirror material textures) before releasing temporary scaled RenderTextures.

---

## 3. Global Kill Switch

Calling `RaptorRuntime.Instance.SetEnabled(false)` (or pressing `F10` in `RaptorValidationHud`):
- Immediately stops scheduler dispatches (`systemsActiveState = false`).
- Restores all adaptive entities, zone workloads, `RaptorStateRegistry` records, and camera/mirror workloads back to their original pre-RAPTOR states.

Use the kill switch whenever an unexpected visual/gameplay artifact is suspected during QA to immediately isolate whether RAPTOR contributed to it.

---

## 4. Common Unsafe Optimization Patterns to Avoid

1. **Throttling `FixedUpdate` / Physics-Dependent Gameplay:** Never wrap physics-driven movement or collision triggers in a low-frequency `IRaptorWorkload`.
2. **Disabling `GameObject.SetActive(false)` on Gameplay Objects:** Turning off entire GameObjects breaks triggers, colliders, quest references, and `Find` queries. Always modulate specific non-critical components (`ParticleSystem.emission`, `AudioSource.volume`, decorative `FlickeringLight`) instead.
3. **Using `Time.deltaTime` Inside Scheduled Callbacks:** When a workload runs every 0.10s–0.30s instead of every frame, `Time.deltaTime` only reflects the last single frame. Always use `elapsedSinceLastRun` passed to `ExecuteWorkload(float elapsedSinceLastRun)`.
4. **Skipping Baseline Capture:** Modifying component fields before `RaptorStateRegistry` or `baselineCaptured` records them will permanently lose the author's scene values.
