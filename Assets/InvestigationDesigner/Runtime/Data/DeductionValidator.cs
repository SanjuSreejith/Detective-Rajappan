using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    public enum DeductionValidationSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    public struct DeductionValidationIssue
    {
        public DeductionValidationSeverity severity;
        public string code;
        public string deductionId;
        public DeductionRuleSO rule;
        public string message;
    }

    /// <summary>
    /// Dedicated validator for DeductionRuleSO assets, condition references,
    /// victory configuration, and cross-rule pair conflicts.
    /// Does not repair or modify invalid assets.
    /// </summary>
    public static class DeductionValidator
    {
        public static readonly string[] SupportedConditionTypes =
        {
            "ClueDiscovered",
            "ClueConnected",
            "SuspectUnlocked",
            "InvestigationStageReached",
            "DeductionCompleted",
            "EventOccurred"
        };

        public static List<DeductionValidationIssue> ValidateRule(
            DeductionRuleSO rule,
            IReadOnlyList<DeductionRuleSO> allRules,
            CaseDefinitionSO activeCase = null)
        {
            var issues = new List<DeductionValidationIssue>();
            if (rule == null) return issues;

            // Build case lookup sets
            var cluesById = new Dictionary<string, ClueDefinitionSO>(StringComparer.Ordinal);
            var suspectsById = new Dictionary<string, SuspectDefinitionSO>(StringComparer.Ordinal);
            var dialogueGroupIds = new HashSet<string>(StringComparer.Ordinal);
            var stageIds = new HashSet<string>(StringComparer.Ordinal);

            if (activeCase != null)
            {
                if (activeCase.clues != null)
                {
                    foreach (var c in activeCase.clues)
                    {
                        if (c != null && !string.IsNullOrEmpty(c.clueId) && !cluesById.ContainsKey(c.clueId))
                            cluesById[c.clueId] = c;
                    }
                }

                if (activeCase.suspects != null)
                {
                    foreach (var s in activeCase.suspects)
                    {
                        if (s != null && !string.IsNullOrEmpty(s.suspectId) && !suspectsById.ContainsKey(s.suspectId))
                            suspectsById[s.suspectId] = s;
                    }
                }

                if (activeCase.dialogueGroups != null)
                {
                    foreach (var dg in activeCase.dialogueGroups)
                    {
                        if (dg != null && !string.IsNullOrEmpty(dg.groupId))
                            dialogueGroupIds.Add(dg.groupId);
                    }
                }

                if (activeCase.progression != null && activeCase.progression.stages != null)
                {
                    foreach (var st in activeCase.progression.stages)
                    {
                        if (st != null && !string.IsNullOrEmpty(st.stageId))
                            stageIds.Add(st.stageId);
                    }
                }
            }

            var allDeductionIds = new HashSet<string>(StringComparer.Ordinal);
            int idCount = 0;
            int pairConflictCount = 0;
            if (allRules != null)
            {
                foreach (var r in allRules)
                {
                    if (r == null) continue;
                    if (!string.IsNullOrEmpty(r.deductionId))
                    {
                        allDeductionIds.Add(r.deductionId);
                        if (r.deductionId == rule.deductionId) idCount++;
                    }

                    if (r != rule &&
                        r.boardIndex == rule.boardIndex &&
                        !string.IsNullOrEmpty(rule.clueAId) &&
                        !string.IsNullOrEmpty(rule.clueBId) &&
                        IsSamePair(rule.clueAId, rule.clueBId, r.clueAId, r.clueBId))
                    {
                        pairConflictCount++;
                    }
                }
            }

            // 1. Missing deduction ID
            if (string.IsNullOrWhiteSpace(rule.deductionId))
            {
                Add(issues, DeductionValidationSeverity.Error, "MISSING_DEDUCTION_ID", rule,
                    $"Deduction asset '{rule.name}' has an empty deductionId.");
            }
            // 2. Duplicate deduction ID
            else if (idCount > 1)
            {
                Add(issues, DeductionValidationSeverity.Error, "DUPLICATE_DEDUCTION_ID", rule,
                    $"Duplicate deductionId '{rule.deductionId}' appears {idCount} times.");
            }

            // 3. Missing title
            if (string.IsNullOrWhiteSpace(rule.title))
            {
                Add(issues, DeductionValidationSeverity.Warning, "MISSING_TITLE", rule,
                    $"Deduction '{rule.deductionId}' has no title.");
            }

            // 4 & 5. Target suspect
            if (string.IsNullOrWhiteSpace(rule.targetSuspectId))
            {
                Add(issues, DeductionValidationSeverity.Error, "MISSING_TARGET_SUSPECT", rule,
                    $"Deduction '{rule.deductionId}' has no targetSuspectId.");
            }
            else if (activeCase != null && !suspectsById.ContainsKey(rule.targetSuspectId))
            {
                Add(issues, DeductionValidationSeverity.Error, "SUSPECT_NOT_IN_CASE", rule,
                    $"Target suspect '{rule.targetSuspectId}' is not present in active case '{activeCase.caseId}'.");
            }

            // 6 & 7. Required clue A & B & additional clues
            if (string.IsNullOrWhiteSpace(rule.clueAId))
            {
                Add(issues, DeductionValidationSeverity.Error, "MISSING_REQUIRED_CLUE", rule,
                    $"Deduction '{rule.deductionId}' is missing Required Clue A.");
            }
            else
            {
                ValidateCardReference(rule, rule.clueAId, "Clue A", activeCase, cluesById, suspectsById, issues);
            }

            if (string.IsNullOrWhiteSpace(rule.clueBId))
            {
                Add(issues, DeductionValidationSeverity.Error, "MISSING_REQUIRED_CLUE", rule,
                    $"Deduction '{rule.deductionId}' is missing Required Clue B.");
            }
            else
            {
                ValidateCardReference(rule, rule.clueBId, "Clue B", activeCase, cluesById, suspectsById, issues);
            }

            // 8. Duplicate clue requirements
            var seenClues = new HashSet<string>(StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(rule.clueAId)) seenClues.Add(rule.clueAId);
            if (!string.IsNullOrEmpty(rule.clueBId) && !seenClues.Add(rule.clueBId))
            {
                Add(issues, DeductionValidationSeverity.Error, "DUPLICATE_CLUE_REQUIREMENT", rule,
                    $"Deduction '{rule.deductionId}' requires the same card '{rule.clueBId}' twice (Clue A == Clue B).");
            }
            if (rule.additionalClueIds != null)
            {
                foreach (var extraId in rule.additionalClueIds)
                {
                    if (string.IsNullOrWhiteSpace(extraId))
                    {
                        Add(issues, DeductionValidationSeverity.Warning, "MISSING_REQUIRED_CLUE", rule,
                            $"Deduction '{rule.deductionId}' contains a blank additional clue entry.");
                        continue;
                    }
                    if (!seenClues.Add(extraId))
                    {
                        Add(issues, DeductionValidationSeverity.Warning, "DUPLICATE_CLUE_REQUIREMENT", rule,
                            $"Deduction '{rule.deductionId}' duplicates clue requirement '{extraId}'.");
                    }
                    ValidateCardReference(rule, extraId, "Additional Clue", activeCase, cluesById, suspectsById, issues);
                }
            }

            // 9. Condition references & unsatisfiable self-dependency
            if (rule.validityConditions != null)
            {
                foreach (var cond in rule.validityConditions)
                {
                    if (cond == null) continue;
                    if (string.IsNullOrWhiteSpace(cond.conditionType) || string.IsNullOrWhiteSpace(cond.targetId))
                    {
                        Add(issues, DeductionValidationSeverity.Warning, "INVALID_CONDITION_REF", rule,
                            $"Deduction '{rule.deductionId}' has a condition with missing type or targetId.");
                        continue;
                    }

                    if (cond.conditionType == "DeductionCompleted")
                    {
                        if (cond.targetId == rule.deductionId)
                        {
                            Add(issues, DeductionValidationSeverity.Error, "UNSATISFIABLE_RULE", rule,
                                $"Deduction '{rule.deductionId}' requires itself to be completed first (self-deadlock).");
                        }
                        else if (allRules != null && !allDeductionIds.Contains(cond.targetId))
                        {
                            Add(issues, DeductionValidationSeverity.Warning, "INVALID_CONDITION_REF", rule,
                                $"Condition on '{rule.deductionId}' references unknown deduction '{cond.targetId}'.");
                        }
                    }
                    else if ((cond.conditionType == "ClueDiscovered" || cond.conditionType == "ClueConnected") &&
                             activeCase != null && !cluesById.ContainsKey(cond.targetId))
                    {
                        Add(issues, DeductionValidationSeverity.Warning, "INVALID_CONDITION_REF", rule,
                            $"Condition on '{rule.deductionId}' references unknown clue '{cond.targetId}'.");
                    }
                    else if (cond.conditionType == "SuspectUnlocked" &&
                             activeCase != null && !suspectsById.ContainsKey(cond.targetId))
                    {
                        Add(issues, DeductionValidationSeverity.Warning, "INVALID_CONDITION_REF", rule,
                            $"Condition on '{rule.deductionId}' references unknown suspect '{cond.targetId}'.");
                    }
                    else if (cond.conditionType == "InvestigationStageReached" &&
                             activeCase != null && stageIds.Count > 0 && !stageIds.Contains(cond.targetId))
                    {
                        Add(issues, DeductionValidationSeverity.Warning, "INVALID_CONDITION_REF", rule,
                            $"Condition on '{rule.deductionId}' references unknown stage '{cond.targetId}'.");
                    }
                }
            }

            // 10 & 11. Diary entry and feedback
            if (string.IsNullOrWhiteSpace(rule.diaryEntry))
            {
                Add(issues, DeductionValidationSeverity.Warning, "MISSING_DIARY_ENTRY", rule,
                    $"Deduction '{rule.deductionId}' has no diary entry configured.");
            }

            if (string.IsNullOrWhiteSpace(rule.successFeedback) && string.IsNullOrWhiteSpace(rule.deductionNarrative) && string.IsNullOrWhiteSpace(rule.diaryEntry))
            {
                Add(issues, DeductionValidationSeverity.Warning, "MISSING_SUCCESS_FEEDBACK", rule,
                    $"Deduction '{rule.deductionId}' has no success feedback, narrative, or diary text.");
            }

            // 12. Optional audio check
            if (rule.successAudio != null && rule.successAudio.length <= 0f)
            {
                Add(issues, DeductionValidationSeverity.Warning, "INVALID_AUDIO_REF", rule,
                    $"Deduction '{rule.deductionId}' references an invalid zero-length AudioClip.");
            }

            // 13. Progression references
            if (rule.unlockEventIds != null)
            {
                for (int i = 0; i < rule.unlockEventIds.Count; i++)
                {
                    if (string.IsNullOrWhiteSpace(rule.unlockEventIds[i]))
                    {
                        Add(issues, DeductionValidationSeverity.Warning, "MISSING_PROGRESSION_REF", rule,
                            $"Deduction '{rule.deductionId}' has an empty unlockEventId entry.");
                    }
                }
            }

            // 14. Optional dialogue group reference
            if (!string.IsNullOrWhiteSpace(rule.optionalDialogueGroupId) &&
                activeCase != null &&
                activeCase.dialogueGroups != null &&
                activeCase.dialogueGroups.Count > 0 &&
                !dialogueGroupIds.Contains(rule.optionalDialogueGroupId))
            {
                Add(issues, DeductionValidationSeverity.Warning, "MISSING_DIALOGUE_REF", rule,
                    $"Deduction '{rule.deductionId}' references dialogue group '{rule.optionalDialogueGroupId}', which is not in the active case.");
            }

            // 17. Conflicting pair on same board
            if (pairConflictCount > 0)
            {
                Add(issues, DeductionValidationSeverity.Warning, "CONFLICTING_DEDUCTION_PAIR", rule,
                    $"Deduction '{rule.deductionId}' shares the same pair ({rule.clueAId} <-> {rule.clueBId}) on Board {rule.boardIndex} with another rule.");
            }

            return issues;
        }

        public static List<DeductionValidationIssue> ValidateCaseVictoryConfig(
            CaseDefinitionSO activeCase,
            IReadOnlyList<DeductionRuleSO> rules)
        {
            var issues = new List<DeductionValidationIssue>();
            if (activeCase == null || activeCase.progression == null) return issues;

            InvestigationProgressionSO prog = activeCase.progression;
            int totalRules = rules != null ? rules.Count : 0;

            if (string.IsNullOrWhiteSpace(prog.culpritSuspectId))
            {
                issues.Add(new DeductionValidationIssue
                {
                    severity = DeductionValidationSeverity.Error,
                    code = "INVALID_VICTORY_CONFIG",
                    message = "Progression culpritSuspectId is empty."
                });
            }

            if (prog.victoryMode == VictoryRuleMode.MinimumDeductionCount &&
                prog.requiredDeductionsForVictory > totalRules)
            {
                issues.Add(new DeductionValidationIssue
                {
                    severity = DeductionValidationSeverity.Error,
                    code = "INVALID_VICTORY_CONFIG",
                    message = $"Victory requires {prog.requiredDeductionsForVictory} deductions, but only {totalRules} rules exist."
                });
            }

            if (prog.victoryMode == VictoryRuleMode.SpecificRequiredDeductionIds &&
                (prog.requiredDeductionIds == null || prog.requiredDeductionIds.Count == 0))
            {
                issues.Add(new DeductionValidationIssue
                {
                    severity = DeductionValidationSeverity.Warning,
                    code = "INVALID_VICTORY_CONFIG",
                    message = "Victory mode is SpecificRequiredDeductionIds, but requiredDeductionIds is empty."
                });
            }

            return issues;
        }

        private static void ValidateCardReference(
            DeductionRuleSO rule,
            string cardId,
            string slotLabel,
            CaseDefinitionSO activeCase,
            Dictionary<string, ClueDefinitionSO> cluesById,
            Dictionary<string, SuspectDefinitionSO> suspectsById,
            List<DeductionValidationIssue> issues)
        {
            if (activeCase == null) return;

            if (cluesById.TryGetValue(cardId, out ClueDefinitionSO clue))
            {
                if (clue.authoringStatus == AuthoringStatus.NeedsAuthoring)
                {
                    Add(issues, DeductionValidationSeverity.Error, "UNSATISFIABLE_RULE", rule,
                        $"Deduction '{rule.deductionId}' {slotLabel} '{cardId}' is a NeedsAuthoring draft excluded from runtime gameplay.");
                }
                return;
            }

            if (suspectsById.ContainsKey(cardId))
                return;

            Add(issues, DeductionValidationSeverity.Error, "CLUE_NOT_IN_CASE", rule,
                $"Deduction '{rule.deductionId}' {slotLabel} '{cardId}' is not present in active case '{activeCase.caseId}'.");
        }

        private static bool IsSamePair(string a1, string b1, string a2, string b2)
        {
            return (string.Equals(a1, a2, StringComparison.Ordinal) && string.Equals(b1, b2, StringComparison.Ordinal))
                || (string.Equals(a1, b2, StringComparison.Ordinal) && string.Equals(b1, a2, StringComparison.Ordinal));
        }

        private static void Add(
            List<DeductionValidationIssue> issues,
            DeductionValidationSeverity sev,
            string code,
            DeductionRuleSO rule,
            string msg)
        {
            issues.Add(new DeductionValidationIssue
            {
                severity = sev,
                code = code,
                deductionId = rule != null ? rule.deductionId : "",
                rule = rule,
                message = msg
            });
        }
    }
}
