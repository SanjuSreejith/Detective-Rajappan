using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    public enum CaseValidationSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    public struct CaseValidationIssue
    {
        public CaseValidationSeverity severity;
        public string category;
        public string code;
        public UnityEngine.Object asset;
        public string fieldOrDependency;
        public string problem;
        public string suggestedFix;
    }

    /// <summary>
    /// Centralized non-destructive validator for CaseDefinitionSO, boards, suspects, clues,
    /// deductions (reusing DeductionValidator), progression stages, dialogue associations,
    /// and runtime compatibility. Never modifies or repairs assets.
    /// </summary>
    public static class CaseDefinitionValidator
    {
        public static List<CaseValidationIssue> ValidateCase(
            CaseDefinitionSO caseDef,
            IReadOnlyList<CaseDefinitionSO> allCases = null)
        {
            var issues = new List<CaseValidationIssue>();
            if (caseDef == null)
            {
                Add(issues, CaseValidationSeverity.Error, "Case", "NULL_CASE", null, "CaseDefinitionSO",
                    "CaseDefinitionSO reference is null.", "Select or create a valid CaseDefinitionSO asset.");
                return issues;
            }

            // 1. Case Data
            if (string.IsNullOrWhiteSpace(caseDef.caseId))
            {
                Add(issues, CaseValidationSeverity.Error, "Case", "MISSING_CASE_ID", caseDef, "caseId",
                    "Case ID is empty.", "Assign a unique caseId (e.g. 'rajappan_murder').");
            }
            else if (allCases != null && allCases.Count(c => c != null && c.caseId == caseDef.caseId) > 1)
            {
                Add(issues, CaseValidationSeverity.Error, "Case", "DUPLICATE_CASE_ID", caseDef, "caseId",
                    $"Duplicate caseId '{caseDef.caseId}' shared by multiple CaseDefinitionSO assets.",
                    "Give each CaseDefinitionSO a unique caseId.");
            }

            if (caseDef.progression == null)
            {
                Add(issues, CaseValidationSeverity.Warning, "Case", "MISSING_PROGRESSION", caseDef, "progression",
                    "No InvestigationProgressionSO assigned.", "Assign an InvestigationProgressionSO asset to enable configurable stages & victory rules.");
            }

            if (caseDef.boardLayout == null)
            {
                Add(issues, CaseValidationSeverity.Warning, "Case", "MISSING_BOARD_LAYOUT", caseDef, "boardLayout",
                    "No default BoardLayoutConfigSO assigned.", "Assign BoardLayout_Default or create a layout asset.");
            }

            // Lookup maps
            var suspectsById = new Dictionary<string, SuspectDefinitionSO>(StringComparer.Ordinal);
            var suspectBoardCounts = new Dictionary<int, int>();
            if (caseDef.suspects != null)
            {
                foreach (var s in caseDef.suspects)
                {
                    if (s == null)
                    {
                        Add(issues, CaseValidationSeverity.Warning, "Case", "NULL_SUSPECT_REF", caseDef, "suspects",
                            "Case suspects list contains a null entry.", "Remove the null entry or assign a SuspectDefinitionSO.");
                        continue;
                    }
                    if (string.IsNullOrWhiteSpace(s.suspectId))
                    {
                        Add(issues, CaseValidationSeverity.Error, "Case", "MISSING_SUSPECT_ID", s, "suspectId",
                            $"Suspect asset '{s.name}' has an empty suspectId.", "Set a stable suspectId.");
                    }
                    else if (suspectsById.ContainsKey(s.suspectId))
                    {
                        Add(issues, CaseValidationSeverity.Error, "Case", "DUPLICATE_SUSPECT_ID", s, "suspectId",
                            $"Duplicate suspectId '{s.suspectId}' in case.", "Ensure every suspectId is unique.");
                    }
                    else
                    {
                        suspectsById[s.suspectId] = s;
                    }

                    if (s.boardIndex < 0)
                    {
                        Add(issues, CaseValidationSeverity.Error, "Board", "INVALID_BOARD_INDEX", s, "boardIndex",
                            $"Suspect '{s.suspectId}' has negative boardIndex {s.boardIndex}.", "Use non-negative boardIndex (0..3+).");
                    }
                    suspectBoardCounts.TryGetValue(s.boardIndex, out int bc);
                    suspectBoardCounts[s.boardIndex] = bc + 1;
                }
            }

            foreach (var kv in suspectBoardCounts)
            {
                if (kv.Value > 1)
                {
                    Add(issues, CaseValidationSeverity.Error, "Board", "DUPLICATE_BOARD_INDEX", caseDef, $"suspects[boardIndex={kv.Key}]",
                        $"Multiple suspects ({kv.Value}) share boardIndex {kv.Key}.", "Assign each suspect a unique boardIndex.");
                }
            }

            // 2. Board Definitions
            var seenBoardDefIndices = new HashSet<int>();
            if (caseDef.boardDefinitions != null)
            {
                foreach (var bd in caseDef.boardDefinitions)
                {
                    if (bd == null) continue;
                    if (!seenBoardDefIndices.Add(bd.boardIndex))
                    {
                        Add(issues, CaseValidationSeverity.Error, "Board", "DUPLICATE_BOARD_DEF_INDEX", caseDef, $"boardDefinitions[{bd.boardIndex}]",
                            $"Duplicate BoardDefinitionData for boardIndex {bd.boardIndex}.", "Keep one board definition per boardIndex.");
                    }

                    if (string.IsNullOrWhiteSpace(bd.assignedSuspectId))
                    {
                        Add(issues, CaseValidationSeverity.Warning, "Board", "MISSING_BOARD_SUSPECT", caseDef, $"boardDefinitions[{bd.boardIndex}].assignedSuspectId",
                            $"Board {bd.boardIndex} ('{bd.displayName}') has no assignedSuspectId.", "Assign a SuspectDefinitionSO ID to this board.");
                    }
                    else if (!suspectsById.TryGetValue(bd.assignedSuspectId, out var linkedSuspect))
                    {
                        Add(issues, CaseValidationSeverity.Error, "Board", "UNKNOWN_BOARD_SUSPECT", caseDef, $"boardDefinitions[{bd.boardIndex}].assignedSuspectId",
                            $"Board {bd.boardIndex} references unknown suspect '{bd.assignedSuspectId}'.", "Add the suspect to the case or correct assignedSuspectId.");
                    }
                    else if (linkedSuspect.boardIndex != bd.boardIndex)
                    {
                        Add(issues, CaseValidationSeverity.Error, "Board", "SUSPECT_BOARD_INDEX_MISMATCH", linkedSuspect, "boardIndex",
                            $"Board {bd.boardIndex} is assigned to '{bd.assignedSuspectId}', whose SuspectDefinitionSO.boardIndex is {linkedSuspect.boardIndex}.",
                            "Align BoardDefinitionData.boardIndex with SuspectDefinitionSO.boardIndex.");
                    }

                    if (bd.layoutOverride == null && caseDef.boardLayout == null)
                    {
                        Add(issues, CaseValidationSeverity.Warning, "Board", "MISSING_BOARD_LAYOUT_REF", caseDef, $"boardDefinitions[{bd.boardIndex}].layoutOverride",
                            $"Board {bd.boardIndex} has no layoutOverride and case has no default boardLayout.", "Assign a BoardLayoutConfigSO.");
                    }
                }
            }

            // 3. Clue Data
            var lockedBoards = new HashSet<int>();
            foreach (var s in suspectsById.Values)
            {
                if (!s.startsUnlocked) lockedBoards.Add(s.boardIndex);
            }

            if (caseDef.clues != null)
            {
                foreach (var c in caseDef.clues)
                {
                    if (c == null) continue;
                    if (!c.isSuspect && c.worldPrefab == null)
                    {
                        Add(issues, CaseValidationSeverity.Info, "Clue", "MISSING_CLUE_PREFAB", c, "worldPrefab",
                            $"Clue '{c.clueId}' has no worldPrefab assigned.", "Assign a world prefab or drop the prefab into Clue Designer.");
                    }
                    if (c.artwork == null && string.IsNullOrEmpty(c.artworkResourceName))
                    {
                        Add(issues, CaseValidationSeverity.Warning, "Clue", "MISSING_CLUE_SPRITE", c, "artwork",
                            $"Clue '{c.clueId}' has neither artwork Sprite nor artworkResourceName.", "Assign a clue card sprite.");
                    }
                    if (!c.isSuspect && string.IsNullOrWhiteSpace(c.assignedSuspectId))
                    {
                        Add(issues, CaseValidationSeverity.Warning, "Clue", "MISSING_CLUE_OWNER", c, "assignedSuspectId",
                            $"Clue '{c.clueId}' has no assignedSuspectId owner.", "Set assignedSuspectId so ownership stays unambiguous.");
                    }
                    if (c.assignedBoardIndex < 0)
                    {
                        Add(issues, CaseValidationSeverity.Error, "Clue", "INVALID_CLUE_BOARD", c, "assignedBoardIndex",
                            $"Clue '{c.clueId}' has invalid assignedBoardIndex {c.assignedBoardIndex}.", "Set assignedBoardIndex >= 0.");
                    }
                    if (!Enum.IsDefined(typeof(ClueVisibilityOverride), c.visibilityOverride))
                    {
                        Add(issues, CaseValidationSeverity.Error, "Clue", "INVALID_VISIBILITY_OVERRIDE", c, "visibilityOverride",
                            $"Clue '{c.clueId}' has invalid visibilityOverride value.", "Choose UseCaseDefault, AssignedSuspectOnly, or ShowOnAllSuspectBoards.");
                    }
                    if (c.authoringStatus == AuthoringStatus.NeedsAuthoring)
                    {
                        Add(issues, CaseValidationSeverity.Info, "Clue", "DRAFT_CLUE_EXCLUDED", c, "authoringStatus",
                            $"Draft clue '{c.clueId}' (NeedsAuthoring) is excluded from runtime gameplay.", "Mark Complete once authored.");
                    }
                    else if (ClueVisibilityService.ResolveEffectiveVisibility(c, caseDef) == EffectiveClueVisibility.ShowOnAllSuspectBoards &&
                             lockedBoards.Contains(c.assignedBoardIndex))
                    {
                        Add(issues, CaseValidationSeverity.Info, "Clue", "SHARED_CLUE_FROM_LOCKED_BOARD", c, "visibilityOverride",
                            $"Shared clue '{c.clueId}' belongs to locked board {c.assignedBoardIndex} and will appear on unlocked boards once discovered.",
                            "Intended if cross-suspect sharing is desired; otherwise set AssignedSuspectOnly.");
                    }
                }
            }

            // 4. Deduction Data (reusing DeductionValidator)
            var deductionIds = new HashSet<string>(StringComparer.Ordinal);
            if (caseDef.deductions != null)
            {
                foreach (var d in caseDef.deductions)
                {
                    if (d == null) continue;
                    if (!string.IsNullOrEmpty(d.deductionId)) deductionIds.Add(d.deductionId);

                    var dedIssues = DeductionValidator.ValidateRule(d, caseDef.deductions, caseDef);
                    foreach (var di in dedIssues)
                    {
                        var sev = di.severity == DeductionValidationSeverity.Error
                            ? CaseValidationSeverity.Error
                            : (di.severity == DeductionValidationSeverity.Warning ? CaseValidationSeverity.Warning : CaseValidationSeverity.Info);
                        Add(issues, sev, "Deduction", di.code, d, di.deductionId, di.message, "Inspect rule in Deduction Designer.");
                    }
                }
            }

            foreach (var vi in DeductionValidator.ValidateCaseVictoryConfig(caseDef, caseDef.deductions))
            {
                var sev = vi.severity == DeductionValidationSeverity.Error ? CaseValidationSeverity.Error : CaseValidationSeverity.Warning;
                Add(issues, sev, "Deduction", vi.code, caseDef.progression, "victoryMode", vi.message, "Update Victory settings in Progression / Deduction Designer.");
            }

            // 5. Progression & Stages
            ValidateProgression(caseDef, deductionIds, issues);

            // 6. Dialogue
            ValidateDialogue(caseDef, suspectsById, issues);

            // 7. Runtime Compatibility notes for authoring-only fields
            if (caseDef.boardLayout != null && caseDef.boardLayout.backgroundSprite != null)
            {
                Add(issues, CaseValidationSeverity.Info, "RuntimeCompatibility", "AUTHORING_ONLY_BOARD_BG",
                    caseDef.boardLayout, "backgroundSprite",
                    "BoardLayoutConfigSO.backgroundSprite is currently authoring-only and does not override scene board texture at runtime.",
                    "Use scene HUDCanvas Board image if runtime background swap is needed.");
            }

            return issues;
        }

        private static void ValidateProgression(
            CaseDefinitionSO caseDef,
            HashSet<string> deductionIds,
            List<CaseValidationIssue> issues)
        {
            var prog = caseDef.progression;
            if (prog == null) return;

            if (prog.victoryMode == VictoryRuleMode.SpecificRequiredDeductionIds && prog.requiredDeductionIds != null)
            {
                foreach (string reqId in prog.requiredDeductionIds)
                {
                    if (!string.IsNullOrWhiteSpace(reqId) && !deductionIds.Contains(reqId))
                    {
                        Add(issues, CaseValidationSeverity.Error, "Progression", "UNKNOWN_VICTORY_DEDUCTION", prog, "requiredDeductionIds",
                            $"Victory requires deduction ID '{reqId}', which does not exist in this case.",
                            "Add the deduction rule or remove the invalid ID.");
                    }
                }
            }

            if (prog.stages == null || prog.stages.Count == 0) return;

            var stageMap = new Dictionary<string, InvestigationStageData>(StringComparer.Ordinal);
            foreach (var st in prog.stages)
            {
                if (st == null) continue;
                if (string.IsNullOrWhiteSpace(st.stageId))
                {
                    Add(issues, CaseValidationSeverity.Error, "Progression", "MISSING_STAGE_ID", prog, "stages",
                        $"Stage '{st.stageTitle}' has an empty stageId.", "Assign a unique stageId.");
                    continue;
                }
                if (stageMap.ContainsKey(st.stageId))
                {
                    Add(issues, CaseValidationSeverity.Error, "Progression", "DUPLICATE_STAGE_ID", prog, "stages",
                        $"Duplicate stageId '{st.stageId}'.", "Give every stage a unique stageId.");
                    continue;
                }
                stageMap[st.stageId] = st;

                if (st.requiredDeductionIds != null)
                {
                    foreach (string dId in st.requiredDeductionIds)
                    {
                        if (!string.IsNullOrWhiteSpace(dId) && !deductionIds.Contains(dId))
                        {
                            Add(issues, CaseValidationSeverity.Warning, "Progression", "UNKNOWN_STAGE_DEDUCTION", prog, $"stages[{st.stageId}]",
                                $"Stage '{st.stageId}' requires unknown deduction '{dId}'.", "Verify requiredDeductionIds.");
                        }
                    }
                }
            }

            if (!string.IsNullOrEmpty(prog.finalStageId) && !stageMap.ContainsKey(prog.finalStageId))
            {
                Add(issues, CaseValidationSeverity.Error, "Progression", "INVALID_FINAL_STAGE", prog, "finalStageId",
                    $"finalStageId '{prog.finalStageId}' does not match any stage.", "Select an existing stageId.");
            }

            // Validate transitions, cycles & reachability
            var ordered = prog.stages.Where(s => s != null && s.enabled && !string.IsNullOrEmpty(s.stageId))
                .OrderBy(s => s.orderIndex).ToList();
            if (ordered.Count == 0) return;

            var adj = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var st in ordered)
            {
                var targets = new List<string>();
                if (st.nextStageIds != null && st.nextStageIds.Count > 0)
                {
                    foreach (string nextId in st.nextStageIds)
                    {
                        if (string.IsNullOrWhiteSpace(nextId)) continue;
                        if (!stageMap.ContainsKey(nextId))
                        {
                            Add(issues, CaseValidationSeverity.Error, "Progression", "INVALID_STAGE_REF", prog, $"stages[{st.stageId}].nextStageIds",
                                $"Stage '{st.stageId}' references non-existent nextStageId '{nextId}'.", "Fix or remove the invalid transition target.");
                        }
                        else
                        {
                            targets.Add(nextId);
                        }
                    }
                }
                else
                {
                    int idx = ordered.IndexOf(st);
                    if (idx >= 0 && idx + 1 < ordered.Count)
                        targets.Add(ordered[idx + 1].stageId);
                }
                adj[st.stageId] = targets;
            }

            // Reachability BFS from first stage
            var reachable = new HashSet<string>(StringComparer.Ordinal);
            var q = new Queue<string>();
            q.Enqueue(ordered[0].stageId);
            reachable.Add(ordered[0].stageId);
            while (q.Count > 0)
            {
                string cur = q.Dequeue();
                if (!adj.TryGetValue(cur, out var nexts)) continue;
                foreach (string n in nexts)
                {
                    if (reachable.Add(n)) q.Enqueue(n);
                }
            }

            foreach (var st in ordered)
            {
                if (!reachable.Contains(st.stageId))
                {
                    Add(issues, CaseValidationSeverity.Warning, "Progression", "UNREACHABLE_STAGE", prog, $"stages[{st.stageId}]",
                        $"Stage '{st.stageId}' is unreachable from the initial stage '{ordered[0].stageId}'.",
                        "Add a transition to this stage or adjust stage order.");
                }
            }

            // Cycle detection DFS
            var state = new Dictionary<string, int>(StringComparer.Ordinal); // 0=unvisited, 1=visiting, 2=done
            foreach (var st in ordered)
            {
                if (HasCycle(st.stageId, adj, state))
                {
                    Add(issues, CaseValidationSeverity.Error, "Progression", "CIRCULAR_STAGE_TRANSITION", prog, $"stages[{st.stageId}]",
                        $"Circular stage transition detected involving stage '{st.stageId}'.",
                        "Remove cyclic nextStageIds so progression remains a DAG.");
                    break;
                }
            }
        }

        private static bool HasCycle(string node, Dictionary<string, List<string>> adj, Dictionary<string, int> state)
        {
            if (state.TryGetValue(node, out int s))
            {
                if (s == 1) return true;
                if (s == 2) return false;
            }
            state[node] = 1;
            if (adj.TryGetValue(node, out var nexts))
            {
                foreach (string n in nexts)
                {
                    if (HasCycle(n, adj, state)) return true;
                }
            }
            state[node] = 2;
            return false;
        }

        private static void ValidateDialogue(
            CaseDefinitionSO caseDef,
            Dictionary<string, SuspectDefinitionSO> suspectsById,
            List<CaseValidationIssue> issues)
        {
            var groupIds = new HashSet<string>(StringComparer.Ordinal);
            if (caseDef.dialogueGroups != null)
            {
                foreach (var g in caseDef.dialogueGroups)
                {
                    if (g == null)
                    {
                        Add(issues, CaseValidationSeverity.Warning, "Dialogue", "NULL_DIALOGUE_GROUP", caseDef, "dialogueGroups",
                            "Case dialogueGroups contains a null reference.", "Remove null entry or assign DialogueGroupSO.");
                        continue;
                    }

                    if (!string.IsNullOrEmpty(g.groupId)) groupIds.Add(g.groupId);

                    if (!string.IsNullOrEmpty(g.associatedSuspectId) && !suspectsById.ContainsKey(g.associatedSuspectId))
                    {
                        Add(issues, CaseValidationSeverity.Warning, "Dialogue", "INVALID_DIALOGUE_SUSPECT", g, "associatedSuspectId",
                            $"DialogueGroup '{g.groupId}' targets unknown suspect '{g.associatedSuspectId}'.",
                            "Clear associatedSuspectId for global use or pick a case suspect.");
                    }

                    if (g.enabled && g.GetEffectiveEntryCount() == 0)
                    {
                        Add(issues, CaseValidationSeverity.Warning, "Dialogue", "EMPTY_ENABLED_DIALOGUE_GROUP", g, "entries",
                            $"Enabled DialogueGroup '{g.groupId}' has no entries or array lines.",
                            "Add DialogueEntrySO lines or disable the group.");
                    }
                }
            }

            if (caseDef.idleDialogueConfig != null && caseDef.idleDialogueConfig.enabled &&
                !string.IsNullOrEmpty(caseDef.idleDialogueConfig.defaultIdleGroupId) &&
                !groupIds.Contains(caseDef.idleDialogueConfig.defaultIdleGroupId))
            {
                Add(issues, CaseValidationSeverity.Warning, "Dialogue", "INVALID_IDLE_GROUP_REF", caseDef, "idleDialogueConfig.defaultIdleGroupId",
                    $"Idle dialogue references unknown group '{caseDef.idleDialogueConfig.defaultIdleGroupId}'.",
                    "Assign an existing DialogueGroupSO ID or add the group to the case.");
            }
        }

        private static void Add(
            List<CaseValidationIssue> issues,
            CaseValidationSeverity sev,
            string category,
            string code,
            UnityEngine.Object asset,
            string field,
            string problem,
            string fix)
        {
            issues.Add(new CaseValidationIssue
            {
                severity = sev,
                category = category,
                code = code,
                asset = asset,
                fieldOrDependency = field,
                problem = problem,
                suggestedFix = fix
            });
        }
    }
}
