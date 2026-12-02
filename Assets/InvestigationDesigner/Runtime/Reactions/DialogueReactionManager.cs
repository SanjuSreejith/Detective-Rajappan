using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Deterministic reaction selector implementing Phase 7 precedence:
    /// 1. Story-critical dialogue is never displaced.
    /// 2. Explicit suspect-specific reaction.
    /// 3. Explicit event-specific reaction.
    /// 4. Applicable mistake threshold reaction.
    /// 5. Global fallback reaction.
    /// 6. No reaction.
    /// Note: Phase 8 will extend entry playback with shuffle-bag, weighted bags, and queued playback.
    /// </summary>
    public class DialogueReactionManager
    {
        private readonly Func<double> timeProvider;
        private readonly DialoguePlaybackHistory history;
        private readonly DialogueArraySelector arraySelector;

        public DialoguePlaybackHistory History => history;
        public DialogueArraySelector ArraySelector => arraySelector;

        public DialogueReactionManager(
            Func<double> timeProvider = null,
            DialoguePlaybackHistory history = null,
            DialogueArraySelector arraySelector = null)
        {
            this.timeProvider = timeProvider ?? (() => (double)UnityEngine.Time.unscaledTime);
            this.history = history ?? new DialoguePlaybackHistory();
            this.arraySelector = arraySelector ?? new DialogueArraySelector();
        }

        public void ResetCooldowns()
        {
            history.ResetAll();
        }

        public DialogueReactionResult SelectReaction(
            IReadOnlyList<DialogueGroupSO> groups,
            DialogueReactionContext ctx,
            bool commitCooldown = true)
        {
            if (ctx == null)
                return DialogueReactionResult.None("NullContext");

            // 1. Story-critical protection
            if (ctx.isStoryCriticalDialogueActive)
            {
                history.LastRejectionReason = "StoryCriticalActive";
                return DialogueReactionResult.None("StoryCriticalActive", storyBlocked: true);
            }

            if (groups == null || groups.Count == 0)
                return DialogueReactionResult.None("NoGroupsConfigured");

            double now = timeProvider();

            DialogueGroupSO bestGroup = null;
            DialogueArraySO bestArray = null;
            List<DialogueEntrySO> bestLines = null;
            int bestScore = int.MinValue;
            string bestReason = "None";

            for (int i = 0; i < groups.Count; i++)
            {
                DialogueGroupSO grp = groups[i];
                if (grp == null || !grp.enabled) continue;

                // Cooldown & once-per-session checks
                if (history.IsGroupBlocked(grp, ctx, now, out string rejectionReason))
                {
                    history.LastRejectionReason = rejectionReason;
                    continue;
                }

                // Do not allow mistake reaction groups to fire on correct connections or connection removal
                bool isMistakeGroup = IsMistakeOnlyGroup(grp);
                if (isMistakeGroup && (ctx.eventType == DialogueTriggerType.CorrectConnection ||
                                       ctx.eventType == DialogueTriggerType.NewDeductionDiscovery ||
                                       ctx.eventType == DialogueTriggerType.ConnectionRemoved))
                {
                    continue;
                }

                // Evaluate suspect scoping
                bool isSuspectSpecific = !string.IsNullOrEmpty(grp.associatedSuspectId);
                if (isSuspectSpecific && !string.Equals(grp.associatedSuspectId, ctx.activeSuspectId, StringComparison.Ordinal))
                    continue;

                // Check group conditions
                if (!EvaluateConditions(grp.conditions, ctx))
                    continue;

                // Determine match score & eligibility
                if (!TryScoreGroup(grp, ctx, isSuspectSpecific, out int tierScore, out string reason))
                    continue;

                // Resolve lines from direct entries or DialogueArraySOs without committing history until winner is chosen
                var lines = ResolveLinesForGroup(grp, ctx, now, commitHistory: false, out DialogueArraySO pickedArray);
                if (lines == null || lines.Count == 0)
                    continue;

                int totalScore = tierScore + (grp.priority * 10) + Math.Max(0, grp.mistakeThreshold);
                if (bestGroup == null ||
                    totalScore > bestScore ||
                    (totalScore == bestScore && string.Compare(grp.groupId, bestGroup.groupId, StringComparison.Ordinal) < 0))
                {
                    bestGroup = grp;
                    bestArray = pickedArray;
                    bestLines = lines;
                    bestScore = totalScore;
                    bestReason = reason;
                }
            }

            if (bestGroup == null || bestLines == null || bestLines.Count == 0)
                return DialogueReactionResult.None("NoMatchingReaction");

            if (commitCooldown)
            {
                // Commit array cursor/shuffle-bag/repeat state for the winning group
                if (bestArray != null)
                {
                    bestLines = ResolveLinesForGroup(bestGroup, ctx, now, commitHistory: true, out _);
                }
                history.RecordPlaybackCommitted(bestGroup, bestArray, bestLines, ctx, now, bestReason);
            }

            DialogueEntrySO firstEntry = bestLines[0];
            return new DialogueReactionResult
            {
                hasReaction = true,
                suppressedByStoryDialogue = false,
                selectionReason = bestReason,
                precedenceScore = bestScore,
                selectedGroup = bestGroup,
                selectedArray = bestArray,
                selectedEntry = firstEntry,
                lines = bestLines,
                speaker = string.IsNullOrEmpty(firstEntry.speaker) ? "Detective Rajappan" : firstEntry.speaker,
                text = firstEntry.text ?? "",
                audioClip = firstEntry.voiceClip,
                delaySeconds = bestGroup.responseDelaySeconds,
                priorityLevel = bestGroup.defaultPriority
            };
        }

        private static bool TryScoreGroup(
            DialogueGroupSO grp,
            DialogueReactionContext ctx,
            bool isSuspectSpecific,
            out int score,
            out string reason)
        {
            score = 0;
            reason = "None";

            bool matchesPreferredId = !string.IsNullOrEmpty(ctx.preferredDialogueGroupId) &&
                                      string.Equals(grp.groupId, ctx.preferredDialogueGroupId, StringComparison.Ordinal);

            bool isThresholdEvent = IsThresholdTrigger(ctx.eventType) || ctx.reachedThreshold != null;

            bool matchesThresholdTarget = ctx.reachedThreshold != null &&
                                          !string.IsNullOrEmpty(ctx.reachedThreshold.targetDialogueGroupId) &&
                                          string.Equals(grp.groupId, ctx.reachedThreshold.targetDialogueGroupId, StringComparison.Ordinal);

            bool matchesThresholdEvent = ctx.reachedThreshold != null &&
                                         grp.MatchesEventType(ctx.reachedThreshold.thresholdEventType);

            bool matchesThresholdCount = grp.mistakeThreshold > 0 &&
                                         ctx.mistakeCount >= grp.mistakeThreshold &&
                                         ctx.reachedThreshold != null &&
                                         ctx.reachedThreshold.mistakeCount == grp.mistakeThreshold;

            bool matchesDirectEvent = grp.MatchesEventType(ctx.eventType);

            // Suspect-specific general IncorrectConnection group also catches mistake threshold events for that suspect
            // with lower intra-suspect precedence than an explicit suspect+threshold match.
            bool isSuspectMistakeFallback = isSuspectSpecific &&
                                            grp.mistakeThreshold <= 0 &&
                                            IsMistakeEvent(ctx.eventType) &&
                                            grp.MatchesEventType(DialogueTriggerType.IncorrectConnection);

            // Global fallback: a global IncorrectConnection group serves as Tier-1 fallback
            // for mistake events when no higher suspect/event/threshold reaction matches.
            bool isGlobalIncorrectFallback = !isSuspectSpecific &&
                                             grp.mistakeThreshold <= 0 &&
                                             IsMistakeEvent(ctx.eventType) &&
                                             grp.MatchesEventType(DialogueTriggerType.IncorrectConnection);

            if (!matchesPreferredId && !matchesThresholdTarget && !matchesThresholdEvent && !matchesThresholdCount && !matchesDirectEvent && !isSuspectMistakeFallback && !isGlobalIncorrectFallback)
                return false;

            // Threshold gating on groups with explicit mistakeThreshold > 0
            if (grp.mistakeThreshold > 0 && !matchesThresholdTarget)
            {
                if (ctx.mistakeCount < grp.mistakeThreshold)
                    return false;
            }

            if (isSuspectSpecific)
            {
                score = 4000;
                if (matchesDirectEvent) score += 200;
                if (matchesThresholdTarget || matchesThresholdEvent || matchesThresholdCount) score += 200;
                reason = "SuspectSpecific";
                return true;
            }

            // Note: Pure threshold events (FirstMistake/RepeatedMistakes/Frustration/StrongFrustration) score in MistakeThreshold tier
            // so explicit non-threshold EventSpecific reactions follow precedence: Suspect > Event > Threshold > GlobalFallback.
            if (matchesPreferredId || (matchesDirectEvent && !IsThresholdTrigger(ctx.eventType) && !isGlobalIncorrectFallback && grp.mistakeThreshold <= 0))
            {
                score = 3000;
                reason = "EventSpecific";
                return true;
            }

            if (matchesThresholdTarget || matchesThresholdEvent || matchesThresholdCount || (isThresholdEvent && matchesDirectEvent))
            {
                score = 2000;
                reason = "MistakeThreshold";
                return true;
            }

            score = 1000;
            reason = "GlobalFallback";
            return true;
        }

        private static bool IsThresholdTrigger(DialogueTriggerType eventType)
        {
            return eventType == DialogueTriggerType.FirstMistake ||
                   eventType == DialogueTriggerType.RepeatedMistakes ||
                   eventType == DialogueTriggerType.Frustration ||
                   eventType == DialogueTriggerType.StrongFrustration;
        }

        private List<DialogueEntrySO> ResolveLinesForGroup(
            DialogueGroupSO grp,
            DialogueReactionContext ctx,
            double now,
            bool commitHistory,
            out DialogueArraySO pickedArray)
        {
            pickedArray = null;
            var result = new List<DialogueEntrySO>();

            if (grp.entries != null && grp.entries.Count > 0)
            {
                for (int i = 0; i < grp.entries.Count; i++)
                {
                    DialogueEntrySO e = grp.entries[i];
                    if (IsEntryValid(e, ctx, now))
                    {
                        result.Add(e);
                        if (!grp.allowMultipleLines)
                            return result;
                    }
                }
                if (result.Count > 0)
                    return result;
            }

            if (grp.arrays != null && grp.arrays.Count > 0)
            {
                for (int i = 0; i < grp.arrays.Count; i++)
                {
                    DialogueArraySO arr = grp.arrays[i];
                    if (!arraySelector.CanSelectFromArray(arr, ctx, history, now, EvaluateConditions, out string rej))
                    {
                        if (!string.IsNullOrEmpty(rej))
                            history.LastRejectionReason = rej;
                        continue;
                    }

                    List<DialogueEntrySO> picked = grp.allowMultipleLines
                        ? arraySelector.SelectMultipleLines(arr, ctx, history, now, EvaluateConditions, commitHistory)
                        : WrapSingle(arraySelector.SelectNextEntry(arr, ctx, history, now, EvaluateConditions, commitHistory));

                    if (picked.Count > 0)
                    {
                        pickedArray = arr;
                        return picked;
                    }
                }
            }

            return result;
        }

        private static List<DialogueEntrySO> WrapSingle(DialogueEntrySO entry)
        {
            var list = new List<DialogueEntrySO>();
            if (entry != null) list.Add(entry);
            return list;
        }

        private bool IsEntryValid(DialogueEntrySO entry, DialogueReactionContext ctx, double now)
        {
            if (entry == null || !entry.enabled) return false;
            if (string.IsNullOrWhiteSpace(entry.text) && entry.voiceClip == null) return false;
            if (history != null && history.IsEntryBlockedByCooldownOrOnce(entry, now)) return false;
            return EvaluateConditions(entry.conditions, ctx);
        }

        private static bool EvaluateConditions(List<DialogueCondition> conditions, DialogueReactionContext ctx)
        {
            if (conditions == null || conditions.Count == 0) return true;

            for (int i = 0; i < conditions.Count; i++)
            {
                DialogueCondition c = conditions[i];
                if (c == null || string.IsNullOrWhiteSpace(c.conditionType)) continue;

                switch (c.conditionType)
                {
                    case "ClueDiscovered":
                        if (ctx.discoveredClueIds == null || !ctx.discoveredClueIds.Contains(c.targetId))
                            return false;
                        break;
                    case "DeductionCompleted":
                        if (ctx.solvedDeductionIds == null || !ctx.solvedDeductionIds.Contains(c.targetId))
                            return false;
                        break;
                    case "SuspectUnlocked":
                        if (ctx.unlockedSuspectIds == null || !ctx.unlockedSuspectIds.Contains(c.targetId))
                            return false;
                        break;
                    case "InvestigationStageReached":
                        if (!string.Equals(ctx.currentStageId, c.targetId, StringComparison.Ordinal))
                            return false;
                        break;
                    case "MinMistakes":
                        if (int.TryParse(c.expectedValue, out int minM) && ctx.mistakeCount < minM)
                            return false;
                        break;
                }
            }

            return true;
        }

        private static bool IsMistakeEvent(DialogueTriggerType eventType)
        {
            return eventType == DialogueTriggerType.IncorrectConnection ||
                   eventType == DialogueTriggerType.FirstMistake ||
                   eventType == DialogueTriggerType.RepeatedMistakes ||
                   eventType == DialogueTriggerType.Frustration ||
                   eventType == DialogueTriggerType.StrongFrustration ||
                   eventType == DialogueTriggerType.RepeatedSamePair;
        }

        private static bool IsMistakeOnlyGroup(DialogueGroupSO grp)
        {
            if (grp.mistakeThreshold > 0) return true;
            if (grp.applicableEventTypes != null && grp.applicableEventTypes.Count > 0)
            {
                for (int i = 0; i < grp.applicableEventTypes.Count; i++)
                {
                    if (!IsMistakeEvent(grp.applicableEventTypes[i]))
                        return false;
                }
                return true;
            }
            return IsMistakeEvent(grp.triggerType);
        }
    }
}
