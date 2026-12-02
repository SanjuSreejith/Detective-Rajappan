using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    public class SuspectUnlockContext
    {
        public ISet<string> discoveredClueIds;
        public ISet<string> solvedDeductionIds;
        public ISet<string> unlockedSuspectIds;
        public ISet<string> occurredEventIds;
        public ISet<string> manuallyUnlockedSuspectIds;
        public string currentStageId = "";
        public Func<int, float> getBoardCorrectnessPercent;
    }

    /// <summary>
    /// Evaluates suspect &amp; board unlock conditions with All/Any logic,
    /// keeping unlock evaluation cleanly separated from ClueVisibilityService.
    /// </summary>
    public static class SuspectUnlockService
    {
        public static bool IsSuspectUnlocked(SuspectDefinitionSO suspect, SuspectUnlockContext ctx)
        {
            if (suspect == null) return false;
            if (suspect.startsUnlocked) return true;
            if (ctx == null) return false;

            if (ctx.unlockedSuspectIds != null && ctx.unlockedSuspectIds.Contains(suspect.suspectId))
                return true;

            if (suspect.manualUnlockAllowed &&
                ctx.manuallyUnlockedSuspectIds != null &&
                ctx.manuallyUnlockedSuspectIds.Contains(suspect.suspectId))
            {
                return true;
            }

            // Check explicit dependency suspects first
            if (suspect.unlockDependencies != null)
            {
                for (int i = 0; i < suspect.unlockDependencies.Count; i++)
                {
                    string dep = suspect.unlockDependencies[i];
                    if (string.IsNullOrWhiteSpace(dep)) continue;
                    if (ctx.unlockedSuspectIds == null || !ctx.unlockedSuspectIds.Contains(dep))
                        return false;
                }
            }

            bool hasStructuredConditions = suspect.unlockConditions != null && suspect.unlockConditions.Count > 0;
            if (hasStructuredConditions)
            {
                return EvaluateConditions(suspect.unlockConditions, suspect.unlockLogicMode, ctx);
            }

            // Backward-compatible 4th-board / prerequisiteBoardIndices threshold check
            if (suspect.prerequisiteBoardIndices != null && suspect.prerequisiteBoardIndices.Count > 0)
            {
                if (ctx.getBoardCorrectnessPercent == null) return false;
                for (int i = 0; i < suspect.prerequisiteBoardIndices.Count; i++)
                {
                    if (ctx.getBoardCorrectnessPercent(suspect.prerequisiteBoardIndices[i]) < suspect.unlockThresholdPercent)
                        return false;
                }
                return true;
            }

            return false;
        }

        public static bool EvaluateConditions(
            IReadOnlyList<DialogueCondition> conditions,
            ConditionLogicMode mode,
            SuspectUnlockContext ctx)
        {
            if (conditions == null || conditions.Count == 0) return true;

            int validCount = 0;
            int passedCount = 0;

            for (int i = 0; i < conditions.Count; i++)
            {
                DialogueCondition c = conditions[i];
                if (c == null || string.IsNullOrWhiteSpace(c.conditionType)) continue;
                validCount++;

                bool passed = EvaluateSingleCondition(c, ctx);
                if (passed) passedCount++;

                if (mode == ConditionLogicMode.Any && passed)
                    return true;
                if (mode == ConditionLogicMode.All && !passed)
                    return false;
            }

            if (validCount == 0) return true;
            return mode == ConditionLogicMode.All ? passedCount == validCount : passedCount > 0;
        }

        private static bool EvaluateSingleCondition(DialogueCondition c, SuspectUnlockContext ctx)
        {
            if (ctx == null) return false;
            switch (c.conditionType)
            {
                case "ClueDiscovered":
                    return ctx.discoveredClueIds != null && ctx.discoveredClueIds.Contains(c.targetId);
                case "DeductionCompleted":
                    return ctx.solvedDeductionIds != null && ctx.solvedDeductionIds.Contains(c.targetId);
                case "SuspectUnlocked":
                    return ctx.unlockedSuspectIds != null && ctx.unlockedSuspectIds.Contains(c.targetId);
                case "InvestigationStageReached":
                    return string.Equals(ctx.currentStageId, c.targetId, StringComparison.Ordinal);
                case "EventOccurred":
                    return ctx.occurredEventIds != null && ctx.occurredEventIds.Contains(c.targetId);
                case "ManualUnlock":
                    return ctx.manuallyUnlockedSuspectIds != null && ctx.manuallyUnlockedSuspectIds.Contains(c.targetId);
                default:
                    return false;
            }
        }
    }
}
