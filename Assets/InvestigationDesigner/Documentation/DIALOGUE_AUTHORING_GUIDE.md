# Dialogue Authoring Guide

## Core Concepts

- **`DialogueEntrySO`**: A single line with `speaker`, `text`, optional `voiceClip`, `playbackWeight`, `optionalDurationSeconds`, `delayBeforeSeconds`, `delayAfterSeconds`, `cooldownSeconds`, `playOncePerSession`, `enabled`, and `conditions`.
- **`DialogueArraySO`**: A collection of `DialogueEntrySO` assets with a `playbackMode` and `repeatPolicy`.
- **`DialogueGroupSO`**: Maps investigation events (`DialogueTriggerType`) and optional `associatedSuspectId` to `entries` or `arrays`, with priority, cooldowns, queue wait, interruption policy, and context cancellation flags.

## Array Selection Modes (`DialoguePlaybackMode`)

1. **Random**: Picks any valid enabled entry passing conditions & cooldowns.
2. **Sequential**: Plays valid entries in order, wrapping from last to first.
3. **ShuffleBag**: Shuffles valid entries, plays every entry once per cycle, then reshuffles.
4. **RandomNoImmediateRepeat**: Avoids playing the same entry twice in a row when alternatives exist.
5. **WeightedRandom**: Samples entries proportionally by `playbackWeight`.
6. **FixedSequence**: Plays entries in explicit authored order without randomization.

## Repeat Policies (`DialogueRepeatPolicy`)

- `RepeatIndefinitely`, `PlayOncePerCase`, `PlayOncePerSuspect`, `PlayOncePerBoardSession`, `PlayOncePerInvestigationSession`, `PlayOnceUntilReset`, `ManualResetOnly`.
- Use **Reset History** in the Dialogue Arrays tab to clear editor test history at any time.

## Mistake Thresholds, Precedence & Queue

- **Selection Precedence**:
  1. Story-critical dialogue (`DialogueManager.IsInDialogueOrMindSpace`) is **never** displaced.
  2. Explicit suspect-specific reaction (`associatedSuspectId == activeSuspectId`).
  3. Explicit event-specific reaction.
  4. Applicable mistake threshold (`FirstMistake`, `RepeatedMistakes`, `Frustration`, `StrongFrustration`, or custom).
  5. Global fallback (`IncorrectConnection`).
- **Interruption Policies**: `NeverInterrupt`, `InterruptIfHigherPriority`, `AlwaysQueue`, `ReplaceSameGroup`, `DiscardIfSameGroupActive`.
- **Idle Dialogue**: Configure `IdleDialogueConfig` on `CaseDefinitionSO` (`initialIdleDelaySeconds`, `minIdleIntervalSeconds`, `maxIdleIntervalSeconds`, `maxIdleReactionsPerSession`, `perSuspectIdleGroups`). Idle timers automatically reset on board interactions and pause when dragging, connecting, or in story dialogue.
- **Debugging**: Use **Dialogue Designer → Playback Debugger** to inspect last played group/entry, selection reason, rejections, cancellations, and event logs.
