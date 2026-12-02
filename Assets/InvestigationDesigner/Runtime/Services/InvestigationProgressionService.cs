using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    public struct StageTransitionRecord
    {
        public string fromStageId;
        public string toStageId;
        public StageTransitionMode mode;
        public string note;
    }

    /// <summary>
    /// Evaluates investigation stages, entry/completion conditions, automatic and manual
    /// transitions, loop prevention, and transition history for debugging &amp; previews.
    /// </summary>
    public class InvestigationProgressionService
    {
        private readonly InvestigationProgressionSO progression;
        private readonly HashSet<string> completedStageIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> visitedStageIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<StageTransitionRecord> transitionHistory = new List<StageTransitionRecord>();

        public string CurrentStageId { get; private set; } = "";
        public IReadOnlyCollection<string> CompletedStageIds => completedStageIds;
        public IReadOnlyList<StageTransitionRecord> TransitionHistory => transitionHistory;

        public InvestigationProgressionService(InvestigationProgressionSO progression)
        {
            this.progression = progression;
            InitializeFirstStage();
        }

        public void InitializeFirstStage()
        {
            CurrentStageId = "";
            completedStageIds.Clear();
            visitedStageIds.Clear();
            transitionHistory.Clear();

            if (progression == null || progression.stages == null || progression.stages.Count == 0)
                return;

            InvestigationStageData first = null;
            for (int i = 0; i < progression.stages.Count; i++)
            {
                var st = progression.stages[i];
                if (st == null || !st.enabled || string.IsNullOrWhiteSpace(st.stageId)) continue;
                if (first == null || st.orderIndex < first.orderIndex)
                    first = st;
            }

            if (first != null)
            {
                CurrentStageId = first.stageId;
                visitedStageIds.Add(first.stageId);
            }
        }

        public InvestigationStageData GetStage(string stageId)
        {
            if (progression == null || progression.stages == null || string.IsNullOrEmpty(stageId))
                return null;

            for (int i = 0; i < progression.stages.Count; i++)
            {
                var st = progression.stages[i];
                if (st != null && string.Equals(st.stageId, stageId, StringComparison.Ordinal))
                    return st;
            }
            return null;
        }

        public bool AreEntryConditionsMet(InvestigationStageData stage, SuspectUnlockContext ctx)
        {
            if (stage == null || !stage.enabled) return false;
            return SuspectUnlockService.EvaluateConditions(stage.entryConditions, stage.conditionLogicMode, ctx);
        }

        public bool AreCompletionConditionsMet(InvestigationStageData stage, SuspectUnlockContext ctx)
        {
            if (stage == null || !stage.enabled) return false;

            int solvedCount = ctx?.solvedDeductionIds?.Count ?? 0;
            if (stage.minimumSolvedDeductions > 0 && solvedCount < stage.minimumSolvedDeductions)
                return false;

            var checks = new List<bool>();

            if (stage.requiredClueIds != null)
            {
                for (int i = 0; i < stage.requiredClueIds.Count; i++)
                {
                    string c = stage.requiredClueIds[i];
                    if (string.IsNullOrWhiteSpace(c)) continue;
                    checks.Add(ctx?.discoveredClueIds != null && ctx.discoveredClueIds.Contains(c));
                }
            }

            if (stage.requiredDeductionIds != null)
            {
                for (int i = 0; i < stage.requiredDeductionIds.Count; i++)
                {
                    string d = stage.requiredDeductionIds[i];
                    if (string.IsNullOrWhiteSpace(d)) continue;
                    checks.Add(ctx?.solvedDeductionIds != null && ctx.solvedDeductionIds.Contains(d));
                }
            }

            if (stage.requiredSuspectIds != null)
            {
                for (int i = 0; i < stage.requiredSuspectIds.Count; i++)
                {
                    string s = stage.requiredSuspectIds[i];
                    if (string.IsNullOrWhiteSpace(s)) continue;
                    checks.Add(ctx?.unlockedSuspectIds != null && ctx.unlockedSuspectIds.Contains(s));
                }
            }

            if (stage.completionConditions != null && stage.completionConditions.Count > 0)
            {
                checks.Add(SuspectUnlockService.EvaluateConditions(stage.completionConditions, stage.conditionLogicMode, ctx));
            }

            if (checks.Count == 0) return true;

            if (stage.conditionLogicMode == ConditionLogicMode.Any)
            {
                for (int i = 0; i < checks.Count; i++)
                    if (checks[i]) return true;
                return false;
            }

            for (int i = 0; i < checks.Count; i++)
                if (!checks[i]) return false;
            return true;
        }

        public bool TryEvaluateAutomaticTransition(SuspectUnlockContext ctx, out string transitionedToStageId)
        {
            transitionedToStageId = "";
            var current = GetStage(CurrentStageId);
            if (current == null || current.transitionMode != StageTransitionMode.Automatic)
                return false;

            if (!AreCompletionConditionsMet(current, ctx))
                return false;

            var nextCandidates = GetCandidateNextStages(current);
            for (int i = 0; i < nextCandidates.Count; i++)
            {
                var next = nextCandidates[i];
                if (next == null || !next.enabled) continue;
                if (visitedStageIds.Contains(next.stageId)) continue; // Prevent stage loops
                if (!AreEntryConditionsMet(next, ctx)) continue;

                CommitTransition(current, next, StageTransitionMode.Automatic, "ConditionsSatisfied", ctx);
                transitionedToStageId = next.stageId;
                return true;
            }

            return false;
        }

        public bool TryManualTransition(string targetStageId, SuspectUnlockContext ctx, out string failureReason)
        {
            failureReason = "";
            var target = GetStage(targetStageId);
            if (target == null || !target.enabled)
            {
                failureReason = "INVALID_OR_DISABLED_TARGET_STAGE";
                return false;
            }

            if (visitedStageIds.Contains(targetStageId))
            {
                failureReason = "STAGE_LOOP_PREVENTED";
                return false;
            }

            if (!AreEntryConditionsMet(target, ctx))
            {
                failureReason = "ENTRY_CONDITIONS_UNMET";
                return false;
            }

            var current = GetStage(CurrentStageId);
            CommitTransition(current, target, StageTransitionMode.Manual, "ManualTransition", ctx);
            return true;
        }

        private List<InvestigationStageData> GetCandidateNextStages(InvestigationStageData current)
        {
            var list = new List<InvestigationStageData>();
            if (current.nextStageIds != null && current.nextStageIds.Count > 0)
            {
                for (int i = 0; i < current.nextStageIds.Count; i++)
                {
                    var s = GetStage(current.nextStageIds[i]);
                    if (s != null) list.Add(s);
                }
                return list;
            }

            // Fallback: next enabled stage with higher orderIndex
            if (progression.stages != null)
            {
                InvestigationStageData bestNext = null;
                for (int i = 0; i < progression.stages.Count; i++)
                {
                    var s = progression.stages[i];
                    if (s == null || !s.enabled || string.IsNullOrEmpty(s.stageId)) continue;
                    if (s.orderIndex > current.orderIndex && (bestNext == null || s.orderIndex < bestNext.orderIndex))
                        bestNext = s;
                }
                if (bestNext != null) list.Add(bestNext);
            }
            return list;
        }

        private void CommitTransition(
            InvestigationStageData from,
            InvestigationStageData to,
            StageTransitionMode mode,
            string note,
            SuspectUnlockContext ctx)
        {
            if (from != null)
                completedStageIds.Add(from.stageId);

            string fromId = from != null ? from.stageId : "";
            CurrentStageId = to.stageId;
            visitedStageIds.Add(to.stageId);

            if (to.unlockedSuspectIds != null && ctx?.unlockedSuspectIds != null)
            {
                for (int i = 0; i < to.unlockedSuspectIds.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(to.unlockedSuspectIds[i]))
                        ctx.unlockedSuspectIds.Add(to.unlockedSuspectIds[i]);
                }
            }

            transitionHistory.Add(new StageTransitionRecord
            {
                fromStageId = fromId,
                toStageId = to.stageId,
                mode = mode,
                note = note
            });
        }
    }
}
