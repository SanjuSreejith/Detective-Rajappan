# Validation Guide

The centralized **Validator** (`CaseDefinitionValidator`) checks `CaseDefinitionSO` assets non-destructively without auto-repairing or deleting invalid data.

## Severity Levels

- **Error**: Broken reference, duplicate ID, circular stage transition, or invalid victory/deduction rule that prevents reliable runtime behavior.
- **Warning**: Incomplete authoring data, missing optional assets (`boardLayout`, `progression`), empty enabled dialogue groups, or unreachable stages.
- **Info**: Expected behaviors (e.g., `NeedsAuthoring` draft clues excluded from runtime, shared clues originating on locked boards, or authoring-only fields).

## Common Diagnostics & Fixes

| Code | Category | Meaning & Suggested Fix |
|---|---|---|
| `MISSING_CASE_ID` / `DUPLICATE_CASE_ID` | Case | Assign a unique `caseId` on every `CaseDefinitionSO`. |
| `DUPLICATE_BOARD_INDEX` / `SUSPECT_BOARD_INDEX_MISMATCH` | Board | Ensure each suspect has a unique `boardIndex` (`0–3+`) matching its `BoardDefinitionData`. |
| `CLUE_NOT_IN_CASE` / `MISSING_REQUIRED_CLUE` | Deduction | Ensure `clueAId` and `clueBId` exist in `CaseDefinitionSO.clues` or `suspects`. |
| `UNSATISFIABLE_RULE` | Deduction | Remove `DeductionCompleted` self-deadlocks or mark referenced `NeedsAuthoring` clues as `Complete`. |
| `CIRCULAR_STAGE_TRANSITION` / `UNREACHABLE_STAGE` | Progression | Ensure `nextStageIds` form a directed acyclic graph reachable from the lowest `orderIndex` stage. |
| `INVALID_DIALOGUE_SUSPECT` / `EMPTY_ENABLED_DIALOGUE_GROUP` | Dialogue | Clear `associatedSuspectId` for global use or add valid `DialogueEntrySO` lines. |
| `AUTHORING_ONLY_BOARD_BG` | RuntimeCompatibility | `BoardLayoutConfigSO.backgroundSprite` is authoring-only; runtime board textures come from `HUDCanvas`. |

## Ownership vs. Visibility

- `ClueDefinitionSO.assignedSuspectId` / `assignedBoardIndex` define **strict ownership** (never changed by visibility settings).
- `ClueDefinitionSO.visibilityOverride` (`ShowOnAllSuspectBoards`) only controls which unlocked boards display a discovered clue card (`ClueVisibilityService`).
