# Investigation Designer Architecture

## Assembly Boundaries

To prevent circular dependencies and keep runtime builds clean:

1. **`InvestigationDesigner.Runtime`** (`Assets/InvestigationDesigner/Runtime/`):
   - Zero dependencies on `Assembly-CSharp` or `UnityEditor`.
   - Houses `ScriptableObject` definitions (`CaseDefinitionSO`, `SuspectDefinitionSO`, `ClueDefinitionSO`, `DeductionRuleSO`, `InvestigationProgressionSO`, `BoardLayoutConfigSO`, `InvestigationGraphSO`, `DialogueGroupSO`, `DialogueArraySO`, `DialogueEntrySO`), validators (`CaseDefinitionValidator`, `DeductionValidator`, `InvestigationGraphValidator`), and pure C# services (`InvestigationRuntimeAdapter`, `ClueVisibilityService`, `VictoryEvaluationService`, `SuspectUnlockService`, `InvestigationProgressionService`, `InvestigationEventManager`, `MistakeCounterService`, `DialogueReactionManager`, `DialogueArraySelector`, `DialoguePlaybackQueue`, `DialoguePlaybackHistory`, `IdleDialogueScheduler`, `DialogueReactionCoordinator`).
2. **`Assembly-CSharp`** (`Assets/Scripts/DetectiveBoard/`):
   - Houses `DetectiveGameManager`, `DetectiveCaseBridge`, `DialogueReactionTrigger` + `DialoguePlaybackAdapter`, `ConnectionManager`, `ClueManager`, `SceneToggleQ`, and `DialougeManager` (`DialogueManager`).
3. **`InvestigationDesigner.Editor`** (`Assets/InvestigationDesigner/Editor/`):
   - Houses UI Toolkit views, `InvestigationDesignerWindow`, `InvestigationDesignerDataContext`, and GraphView editor tools.

```mermaid
flowchart LR
    Editor["InvestigationDesigner.Editor\n(UI Toolkit + GraphView)"] --> Runtime["InvestigationDesigner.Runtime\n(SOs + Pure C# Services)"]
    Bridge["Assembly-CSharp\n(DetectiveCaseBridge + DialogueReactionTrigger)"] --> Runtime
    DGM["DetectiveGameManager"] --> Bridge
    DGM --> Legacy["Legacy Fallback\n(Unassigned activeCaseDefinition)"]
```

## Runtime & Event Flows

### Connection, Deduction & Reaction Flow
1. `ConnectionManager.OnPinClicked` creates a user-initiated pin connection (`playAudio: true`). Save/board-switch reloads pass `playAudio: false` and never trigger mistake or connection reactions.
2. `DetectiveGameManager.OnConnectionsChanged()` runs `EvaluateAllBoardDeductions()`, recording any newly solved deduction ID.
3. `DetectiveGameManager.CheckAndPlayConnectionAudio(cardA, cardB)` plays legacy audio and forwards the attempt once to `DialogueReactionTrigger.NotifyConnectionAttempt(...)`.
4. `DialogueReactionCoordinator` updates `MistakeCounterService` (on wrong links only), publishes via `InvestigationEventManager` (with duplicate-window suppression), selects a reaction via `DialogueReactionManager` + `DialogueArraySelector`, and enqueues it in `DialoguePlaybackQueue`.
5. `DialoguePlaybackAdapter` checks `DialogueManager.Instance.IsInDialogueOrMindSpace` so story conversations are **never** interrupted, then dispatches lines sequentially via `DetectiveGameManager.ShowToast(...)` and `AudioSource.PlayOneShot(...)`.

### Victory Evaluation & Legacy Fallback
- When `activeCaseDefinition == null` or `progression == null` (the current default on production scenes), `DetectiveCaseBridge.EvaluateVictory` executes the exact legacy condition: `solvedDeductions.Count == 10 && accusedSuspectId == "YoungestSonPhoto"`.
- When a valid `CaseDefinitionSO` + `InvestigationProgressionSO` is assigned, `VictoryEvaluationService.Evaluate` checks `MinimumDeductionCount`, `AllRequiredDeductions`, or `SpecificRequiredDeductionIds`, validates accusation if `requireTargetSuspectAccused` is true, and prevents duplicate triggers.
