using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    public struct VictoryEvaluationResult
    {
        public bool isVictoryAchieved;
        public bool usedLegacyFallback;
        public string failureReason;
        public string victoryHeader;
        public string victoryStory;
        public string victoryDialogueGroupId;
        public string caseCompletionEventId;
    }

    /// <summary>
    /// Backward-compatible victory evaluation service.
    /// When a valid CaseDefinitionSO with InvestigationProgressionSO is active, evaluates
    /// MinimumDeductionCount, AllRequiredDeductions, or SpecificRequiredDeductionIds.
    /// When no valid case/progression is active, preserves the exact legacy check:
    /// solvedDeductions.Count == 10 &amp;&amp; accusedSuspectId == "YoungestSonPhoto".
    /// </summary>
    public static class VictoryEvaluationService
    {
        public static VictoryEvaluationResult Evaluate(
            CaseDefinitionSO caseDef,
            ISet<string> solvedDeductions,
            string accusedSuspectId,
            string currentStageId = "",
            bool alreadyTriggered = false)
        {
            if (alreadyTriggered)
            {
                return new VictoryEvaluationResult
                {
                    isVictoryAchieved = false,
                    failureReason = "DUPLICATE_VICTORY_BLOCKED"
                };
            }

            if (caseDef == null || caseDef.progression == null)
            {
                return EvaluateLegacyFallback(solvedDeductions, accusedSuspectId);
            }

            InvestigationProgressionSO prog = caseDef.progression;
            int solvedCount = solvedDeductions != null ? solvedDeductions.Count : 0;

            if (prog.requireTargetSuspectAccused)
            {
                if (string.IsNullOrEmpty(accusedSuspectId))
                {
                    return new VictoryEvaluationResult
                    {
                        isVictoryAchieved = false,
                        failureReason = "NO_SUSPECT_ACCUSED"
                    };
                }

                if (!string.Equals(accusedSuspectId, prog.culpritSuspectId, StringComparison.Ordinal))
                {
                    return new VictoryEvaluationResult
                    {
                        isVictoryAchieved = false,
                        failureReason = "WRONG_ACCUSED_SUSPECT"
                    };
                }
            }

            switch (prog.victoryMode)
            {
                case VictoryRuleMode.MinimumDeductionCount:
                {
                    int req = Math.Max(1, prog.requiredDeductionsForVictory);
                    bool ok = prog.useMinimumDeductionCount ? solvedCount >= req : solvedCount == req;
                    if (!ok)
                    {
                        return new VictoryEvaluationResult
                        {
                            isVictoryAchieved = false,
                            failureReason = $"INSUFFICIENT_DEDUCTIONS ({solvedCount}/{req})"
                        };
                    }
                    break;
                }

                case VictoryRuleMode.AllRequiredDeductions:
                {
                    int requiredCount = 0;
                    if (caseDef.deductions != null)
                    {
                        for (int i = 0; i < caseDef.deductions.Count; i++)
                        {
                            DeductionRuleSO rule = caseDef.deductions[i];
                            if (rule == null || !rule.requiredForVictory) continue;
                            requiredCount++;
                            if (solvedDeductions == null || !solvedDeductions.Contains(rule.deductionId))
                            {
                                return new VictoryEvaluationResult
                                {
                                    isVictoryAchieved = false,
                                    failureReason = $"MISSING_REQUIRED_DEDUCTION:{rule.deductionId}"
                                };
                            }
                        }
                    }

                    if (requiredCount == 0)
                    {
                        return new VictoryEvaluationResult
                        {
                            isVictoryAchieved = false,
                            failureReason = "NO_REQUIRED_DEDUCTIONS_DEFINED"
                        };
                    }
                    break;
                }

                case VictoryRuleMode.SpecificRequiredDeductionIds:
                {
                    if (prog.requiredDeductionIds == null || prog.requiredDeductionIds.Count == 0)
                    {
                        return new VictoryEvaluationResult
                        {
                            isVictoryAchieved = false,
                            failureReason = "EMPTY_REQUIRED_DEDUCTION_IDS"
                        };
                    }

                    for (int i = 0; i < prog.requiredDeductionIds.Count; i++)
                    {
                        string reqId = prog.requiredDeductionIds[i];
                        if (string.IsNullOrWhiteSpace(reqId)) continue;
                        if (solvedDeductions == null || !solvedDeductions.Contains(reqId))
                        {
                            return new VictoryEvaluationResult
                            {
                                isVictoryAchieved = false,
                                failureReason = $"MISSING_REQUIRED_DEDUCTION:{reqId}"
                            };
                        }
                    }
                    break;
                }
            }

            if (!string.IsNullOrEmpty(prog.finalStageId) &&
                !string.IsNullOrEmpty(currentStageId) &&
                !string.Equals(currentStageId, prog.finalStageId, StringComparison.Ordinal))
            {
                return new VictoryEvaluationResult
                {
                    isVictoryAchieved = false,
                    failureReason = $"FINAL_STAGE_NOT_REACHED:{prog.finalStageId}"
                };
            }

            return new VictoryEvaluationResult
            {
                isVictoryAchieved = true,
                usedLegacyFallback = false,
                failureReason = "",
                victoryHeader = prog.victoryHeader,
                victoryStory = prog.victoryStory,
                victoryDialogueGroupId = prog.victoryDialogueGroupId,
                caseCompletionEventId = prog.caseCompletionEventId
            };
        }

        public static VictoryEvaluationResult EvaluateLegacyFallback(ISet<string> solvedDeductions, string accusedSuspectId)
        {
            int count = solvedDeductions != null ? solvedDeductions.Count : 0;
            bool ok = count == 10 && accusedSuspectId == "YoungestSonPhoto";
            return new VictoryEvaluationResult
            {
                isVictoryAchieved = ok,
                usedLegacyFallback = true,
                failureReason = ok ? "" : (accusedSuspectId != "YoungestSonPhoto" ? "LEGACY_ACCUSATION_MISMATCH" : "LEGACY_COUNT_MISMATCH")
            };
        }
    }
}
