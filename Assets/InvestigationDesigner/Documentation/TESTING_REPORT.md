# Testing & Validation Report — Detective Rajappan Investigation Designer

**Unity Version**: `6000.3.5f2`

## 1. Automated EditMode Test Summary

### Verified Batchmode Run (Prior to Open Editor Lock)
Executed via Unity `6000.3.5f2` headless batchmode (`ExitCode=0`, `Result=Passed`):

| Test Fixture | Phase | Count | Status |
|---|---|---|---|
| `Phase1DataAndMigrationTests` | Phase 1 | 3 | Passed |
| `Phase2EditorTests` | Phase 2 | 5 | Passed |
| `Phase3RuntimeAdapterTests` + `InvestigationDesignerPhase3BridgeTests` | Phase 3 | 5 + 3 = 8 | Passed |
| `Phase4CrossSuspectVisibilityTests` + `InvestigationDesignerPhase4BridgeTests` | Phase 4 | 7 + 1 = 8 | Passed |
| `Phase5InvestigationGraphTests` | Phase 5 | 8 | Passed |
| `Phase6DeductionDesignerTests` + `InvestigationDesignerPhase6BridgeTests` | Phase 6 | 14 + 1 = 15 | Passed |
| `Phase7DialogueReactionTests` + `InvestigationDesignerPhase7BridgeTests` | Phase 7 | 17 + 1 = 18 | Passed |
| `Phase8DialoguePlaybackTests` + `InvestigationDesignerPhase8BridgeTests` | Phase 8 | 17 + 1 = 18 | Passed |
| `Phase9CaseBoardProgressionTests` + `InvestigationDesignerPhase9BridgeTests` | Phase 9 | 9 + 1 = 10 | Passed |
| **Verified Batchmode Total** | **Phases 1–9** | **93** | **93 Passed, 0 Failed, 0 Skipped** |

### Phase 10 Expanded Coverage (Pending Re-Run While Interactive Unity Editor Is Closed)
Expanded test suites added in Phase 10 (not yet executed in headless batchmode because an interactive Unity Editor instance holds `Temp/UnityLockfile`):
- `Phase8DialoguePlaybackTests` expanded to **35** unit tests (+ `InvestigationDesignerPhase8BridgeTests`: **2** tests = **37** Phase 8 tests).
- `Phase9CaseBoardProgressionTests` expanded to **21** unit tests (+ `InvestigationDesignerPhase9BridgeTests`: **1** test = **22** Phase 9 tests).
- `Phase10FinalValidationTests`: **4** integration/serialization/save/scene/UI workflow tests.

---

## 2. Known Untested Automated Behaviours

- **Unity PlayMode Coroutines**: Multi-line `RunMultiLineRequest` coroutine delays and `IdleTickLoop` timing in `DialogueReactionTrigger` require Unity PlayMode execution.
- **Live Scene Rendering**: `HUDCanvas` toast visibility, `AudioSource` spatial/2D playback, and `DialogueManager` Mind Space camera transitions require PlayMode testing.

---

## 3. Manual PlayMode Test Checklist

> **Important**: Never modify `D Board.unity`, `Nithin.unity`, or `DEMO_EDIT.unity` permanently just for testing. Duplicate `D Board.unity` for Tests B–D.

### Test A — Legacy Gameplay (`D Board.unity`)
- **Steps**:
  1. Open `Assets/Scenes/D Board.unity` and verify in `Tools → Investigation Designer → Cases` that **Legacy Fallback Active** is displayed.
  2. Enter PlayMode, discover clues, switch between Boards 0–2, create valid & invalid red-string connections, complete 10 deductions, and accuse `YoungestSonPhoto`.
- **Expected Result**: Legacy 49-entry clue database loads, boards 0–2 switch, 4th board unlocks at ≥ 60% across boards 0–2, and victory triggers at `solvedDeductions.Count == 10 && accusedSuspectId == "YoungestSonPhoto"`.
- **Actual Result**: *(Unverified — requires manual PlayMode)*
- **Pass/Fail**: `[ ] Pass  [ ] Fail`
- **Notes**:

### Test B — Active Case Adapter (Duplicated Test Scene)
- **Steps**:
  1. Duplicate `D Board.unity` to a temporary test scene and assign `Case_RajappanMurder.asset` via **Cases → Assign Selected Case To Open Scene...**.
  2. Enter PlayMode, inspect clue cards, toggle a clue to `ShowOnAllSuspectBoards`, and test locked Board 3.
  3. Solve deductions and test configured `VictoryRuleMode` (`MinimumDeductionCount`, `AllRequiredDeductions`, `SpecificRequiredDeductionIds`).
- **Expected Result**: 4 suspects and 45 complete clues load (7 `Y_MC` drafts excluded); shared clue appears across unlocked boards without changing owner or making invalid deductions valid; configured victory mode evaluates cleanly.
- **Actual Result**: *(Unverified — requires manual PlayMode)*
- **Pass/Fail**: `[ ] Pass  [ ] Fail`
- **Notes**:

### Test C — Dialogue, Queue, Interruption & Idle (Duplicated Test Scene)
- **Steps**:
  1. Link a `DialogueGroupSO` with `allowMultipleLines = true` and a `DialogueArraySO` (`ShuffleBag` or `FixedSequence`), plus an `IdleDialogueConfig` (`initialIdleDelaySeconds = 5`).
  2. Make wrong connections (observe mistake threshold progression & suspect-specific vs global fallback), correct connections, switch suspects mid-line, close board mid-line, wait 5s idle, and trigger an NPC `DialogueManager` conversation during queued reactions.
- **Expected Result**: Multi-line reactions play sequentially, higher priority / cancellation interrupts cleanly on suspect switch & board close, idle fires only when not dragging/connecting, and story dialogue is never interrupted.
- **Actual Result**: *(Unverified — requires manual PlayMode)*
- **Pass/Fail**: `[ ] Pass  [ ] Fail`
- **Notes**:

### Test D — Investigation Progression (Duplicated Test Scene)
- **Steps**:
  1. Configure 2+ `InvestigationStageData` stages with `ClueDiscovered` / `DeductionCompleted` conditions (`All` and `Any`) and suspect unlocks.
  2. Trigger clue discoveries and deduction completions, verifying no duplicate transitions occur.
- **Expected Result**: Stages advance deterministically and unlock configured suspects.
- **Actual Result**: *(Unverified — requires manual PlayMode)*
- **Pass/Fail**: `[ ] Pass  [ ] Fail`
- **Notes**:

### Test E — Save Compatibility
- **Steps**:
  1. Seed existing progress (`DiscoveredClues_Save` and `DetectiveBoardSaveData`), launch PlayMode, place/connect clues, save, and restart PlayMode.
- **Expected Result**: Existing progress loads intact; session-only mistake counter leaves legacy `PlayerPrefs` keys untouched.
- **Actual Result**: *(Unverified — requires manual PlayMode)*
- **Pass/Fail**: `[ ] Pass  [ ] Fail`
- **Notes**:
