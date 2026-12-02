# Migration & Compatibility Guide

## Legacy Migration Inventory (`Case_RajappanMurder.asset`)

- **4 Suspects**: `EldestSonPhoto` (Board 0), `MaidPhoto` (Board 1), `ManagerPhoto` (Board 2), `YoungestSonPhoto` (Board 3).
- **52 Clue Assets**: 45 complete migrated clues (`Complete`) + 7 `Y_MC-1`..`Y_MC-7` draft clues (`NeedsAuthoring`, excluded from runtime until authored).
- **15 Migrated Deduction Rules**: `b_mc_1..5` (Board 0), `m_mc_1..5` (Board 1), `mm_mc_1..5` (Board 2) — verified for 100% parity against `DetectiveGameManager`.

## Save Compatibility (`PlayerPrefs`)

- **`DiscoveredClues_Save`**: Untouched semicolon-delimited clue ID list used by `ClueManager`.
- **`DetectiveBoardSaveData`**: Untouched JSON save format used by `DetectiveGameManager`.
- **`ID_MistakeState_v1_<caseId>`** (Optional): Mistake tracking defaults to **session-only** (`persistAcrossSessions = false`). Only when explicitly enabled does `MistakeCounterService` write to this separate namespaced key, never overwriting legacy keys.

## Legacy Fallback & Rollback

- **Current Production Scenes**: `D Board.unity`, `Nithin.unity`, and `DEMO_EDIT.unity` currently have `activeCaseDefinition == null` (**Legacy Fallback Active**).
- In legacy fallback mode:
  - `DetectiveGameManager` uses its hardcoded 49-entry `clueDatabase` and `IsConnectionCorrectForActiveBoard`.
  - Victory uses the exact legacy check: `solvedDeductions.Count == 10 && accusedSuspectId == "YoungestSonPhoto"`.
- **Rollback**: To revert a scene from `CaseDefinitionSO` back to legacy fallback, clear `DetectiveGameManager.activeCaseDefinition` to `None` in the Inspector and save the scene.

## Known Limitations

1. **Authoring-Only Layout Fields**: `BoardLayoutConfigSO.backgroundSprite` and `pinLayoutNote` are authoring-only; runtime board visuals remain controlled by the scene's `HUDCanvas`.
2. **Two-Pin Connection Evaluation**: `InvestigationRuntimeAdapter.IsConnectionValidForBoard` evaluates 2-card pin pairs (`clueAId`, `clueBId`) to match `ConnectionManager`'s 2-pin red string model.
3. **PlayMode Execution**: Multi-line playback coroutines and idle scheduler loops require Unity PlayMode for live visual timing verification.
