# Case Authoring Guide

Follow this 14-step workflow to author and verify a complete investigation case:

1. **Create a Case**: Open `Tools → Investigation Designer → Cases` and click **+ New Case** (or **Duplicate Safely** to clone an existing case's progression, graph, and layout while keeping shared clues/suspects).
2. **Add Suspects**: Open **Suspects** to configure `suspectId`, `displayName`, `boardIndex` (`0..3+`), `portrait`, `startsUnlocked`, and unlock conditions (`All`/`Any`).
3. **Register Clue Prefabs**: Open **Clues** and drag existing clue prefabs from `Assets/Clues/` into the drop zone (preserves prefab assets without modifying them).
4. **Configure Clue Definitions**: Set `clueId`, `displayName`, `category` (`MainClue`, `Clue`, `Useless`), transcripts, notes, artwork, and mark `authoringStatus = Complete` when ready for runtime (`NeedsAuthoring` drafts are excluded).
5. **Assign Ownership & Visibility**: Set `assignedSuspectId` / `assignedBoardIndex` for strict ownership, and `visibilityOverride` (`UseCaseDefault`, `AssignedSuspectOnly`, `ShowOnAllSuspectBoards`) for cross-suspect board sharing.
6. **Create Deductions**: Open **Deductions** and configure `deductionId`, `clueAId`, `clueBId`, `targetSuspectId`, `boardIndex`, `diaryEntry`, `requiredForVictory`, and `validityConditions`.
7. **Configure Boards**: Open **Board Designer** to review board indices (`0–3` preserved), assign `BoardLayoutConfigSO`, and inspect the **Cross-Board Clue Overview**.
8. **Configure Progression**: Open **Progression** to add `InvestigationStageData` stages, entry/completion conditions, transitions (`Automatic` / `Manual`), and stage unlocks.
9. **Configure Dialogue Reactions**: Open **Dialogue Designer → Reaction Groups & Config** to author `DialogueGroupSO` reactions and `MistakeTrackingConfig` scopes/thresholds.
10. **Configure Dialogue Arrays**: Open **Dialogue Designer → Dialogue Arrays & Entries** to author multi-line or varied `DialogueArraySO` collections and test selection modes.
11. **Configure Victory**: In **Progression** (or **Deductions**), set `victoryMode` (`MinimumDeductionCount`, `AllRequiredDeductions`, or `SpecificRequiredDeductionIds`), `culpritSuspectId`, `requireTargetSuspectAccused`, and `victoryStory`.
12. **Run Validation**: Open **Validator** and click **Re-Run Validation**. Resolve all `Error` diagnostics and review `Warning` items.
13. **Test in a Duplicate Scene**: Duplicate `D Board.unity` for testing, open the duplicate scene, and use **Cases → Assign Selected Case To Open Scene...** (explicit confirmation dialog) to test in PlayMode.
14. **Explicitly Activate When Ready**: Only assign the `CaseDefinitionSO` to a production scene after full PlayMode verification.
