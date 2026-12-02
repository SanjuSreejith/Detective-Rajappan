using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Backward-compatible runtime data adapter for CaseDefinitionSO.
    /// Handles explicit case initialization, duplicate-init protection,
    /// clue/suspect/deduction validation, draft clue exclusion, and Phase 3
    /// strict-ownership board filtering.
    /// </summary>
    public class InvestigationRuntimeAdapter
    {
        public bool IsInitialized { get; private set; }
        public CaseDefinitionSO ActiveCase { get; private set; }
        public InvestigationDiagnosticLog Diagnostics { get; } = new InvestigationDiagnosticLog();

        private readonly List<SuspectDefinitionSO> suspects = new List<SuspectDefinitionSO>();
        private readonly Dictionary<string, SuspectDefinitionSO> suspectById = new Dictionary<string, SuspectDefinitionSO>(StringComparer.Ordinal);
        private readonly Dictionary<int, SuspectDefinitionSO> suspectByBoardIndex = new Dictionary<int, SuspectDefinitionSO>();

        private readonly List<ClueDefinitionSO> completeClues = new List<ClueDefinitionSO>();
        private readonly Dictionary<string, ClueDefinitionSO> completeClueById = new Dictionary<string, ClueDefinitionSO>(StringComparer.Ordinal);
        private readonly HashSet<string> excludedDraftClueIds = new HashSet<string>(StringComparer.Ordinal);

        private readonly List<DeductionRuleSO> validDeductions = new List<DeductionRuleSO>();

        public bool Initialize(CaseDefinitionSO caseDefinition, bool emitConsoleLogs = true)
        {
            if (caseDefinition == null)
            {
                Diagnostics.Log(
                    DiagnosticSeverity.Error,
                    "MISSING_CASE",
                    "null",
                    "CaseDefinitionSO is null. Falling back to legacy hardcoded database.",
                    emitConsoleLogs);
                return false;
            }

            if (IsInitialized)
            {
                string activeName = ActiveCase != null ? ActiveCase.caseId : "unknown";
                Diagnostics.Log(
                    DiagnosticSeverity.Warning,
                    "DUPLICATE_INIT",
                    caseDefinition.caseId,
                    $"Initialize called more than once (already initialized with '{activeName}'). Ignoring duplicate call.",
                    emitConsoleLogs);
                return false;
            }

            ResetInternal(clearDiagnostics: false);
            ActiveCase = caseDefinition;

            LoadSuspects(caseDefinition, emitConsoleLogs);
            LoadClues(caseDefinition, emitConsoleLogs);
            LoadDeductions(caseDefinition, emitConsoleLogs);

            IsInitialized = true;
            return true;
        }

        public void Reset()
        {
            ResetInternal(clearDiagnostics: true);
        }

        private void ResetInternal(bool clearDiagnostics)
        {
            IsInitialized = false;
            ActiveCase = null;
            suspects.Clear();
            suspectById.Clear();
            suspectByBoardIndex.Clear();
            completeClues.Clear();
            completeClueById.Clear();
            excludedDraftClueIds.Clear();
            validDeductions.Clear();
            if (clearDiagnostics)
                Diagnostics.Clear();
        }

        private void LoadSuspects(CaseDefinitionSO caseDef, bool emitLogs)
        {
            if (caseDef.suspects == null) return;

            foreach (SuspectDefinitionSO s in caseDef.suspects)
            {
                if (s == null)
                {
                    Diagnostics.Log(DiagnosticSeverity.Warning, "NULL_SUSPECT", caseDef.caseId, "Null SuspectDefinitionSO entry in case.", emitLogs);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(s.suspectId))
                {
                    Diagnostics.Log(DiagnosticSeverity.Error, "INVALID_SUSPECT_ID", s.name, "SuspectDefinitionSO has an empty suspectId.", emitLogs);
                    continue;
                }

                if (suspectById.ContainsKey(s.suspectId))
                {
                    Diagnostics.Log(DiagnosticSeverity.Error, "DUPLICATE_SUSPECT_ID", s.suspectId, $"Duplicate suspectId '{s.suspectId}' ignored.", emitLogs);
                    continue;
                }

                suspects.Add(s);
                suspectById[s.suspectId] = s;
                if (!suspectByBoardIndex.ContainsKey(s.boardIndex))
                {
                    suspectByBoardIndex[s.boardIndex] = s;
                }
            }
        }

        private void LoadClues(CaseDefinitionSO caseDef, bool emitLogs)
        {
            if (caseDef.clues == null) return;

            if (!Enum.IsDefined(typeof(CaseVisibilityPolicy), caseDef.defaultVisibilityPolicy))
            {
                Diagnostics.Log(
                    DiagnosticSeverity.Warning,
                    "INVALID_CASE_VISIBILITY_POLICY",
                    caseDef.caseId,
                    $"Case '{caseDef.caseId}' has invalid defaultVisibilityPolicy '{(int)caseDef.defaultVisibilityPolicy}'.",
                    emitLogs);
            }

            foreach (ClueDefinitionSO c in caseDef.clues)
            {
                if (c == null)
                {
                    Diagnostics.Log(DiagnosticSeverity.Warning, "NULL_CLUE", caseDef.caseId, "Null ClueDefinitionSO entry in case.", emitLogs);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(c.clueId))
                {
                    Diagnostics.Log(DiagnosticSeverity.Error, "INVALID_CLUE_ID", c.name, "ClueDefinitionSO has an empty clueId.", emitLogs);
                    continue;
                }

                if (completeClueById.ContainsKey(c.clueId) || excludedDraftClueIds.Contains(c.clueId))
                {
                    Diagnostics.Log(DiagnosticSeverity.Error, "DUPLICATE_CLUE_ID", c.clueId, $"Duplicate clueId '{c.clueId}' ignored.", emitLogs);
                    continue;
                }

                if (c.authoringStatus == AuthoringStatus.NeedsAuthoring)
                {
                    excludedDraftClueIds.Add(c.clueId);
                    Diagnostics.Log(
                        DiagnosticSeverity.Info,
                        "DRAFT_CLUE_EXCLUDED",
                        c.clueId,
                        $"Draft clue '{c.clueId}' is marked NeedsAuthoring and excluded from normal runtime gameplay.",
                        emitLogs);
                    continue;
                }

                ValidateClueOwnershipAndVisibility(c, caseDef, emitLogs);

                if (!c.isSuspect && c.worldPrefab == null)
                {
                    Diagnostics.Log(
                        DiagnosticSeverity.Warning,
                        "MISSING_PREFAB",
                        c.clueId,
                        $"Clue '{c.clueId}' has no worldPrefab assigned.",
                        emitLogs);
                }

                completeClues.Add(c);
                completeClueById[c.clueId] = c;
            }
        }

        private void ValidateClueOwnershipAndVisibility(ClueDefinitionSO c, CaseDefinitionSO caseDef, bool emitLogs)
        {
            if (!Enum.IsDefined(typeof(ClueVisibilityOverride), c.visibilityOverride))
            {
                Diagnostics.Log(
                    DiagnosticSeverity.Warning,
                    "INVALID_VISIBILITY_OVERRIDE",
                    c.clueId,
                    $"Clue '{c.clueId}' has invalid visibilityOverride value '{(int)c.visibilityOverride}'.",
                    emitLogs);
            }

            if (!c.isSuspect)
            {
                if (string.IsNullOrWhiteSpace(c.assignedSuspectId) && c.assignedBoardIndex < 0)
                {
                    Diagnostics.Log(
                        DiagnosticSeverity.Warning,
                        "MISSING_OWNER_REF",
                        c.clueId,
                        $"Clue '{c.clueId}' has no assignedSuspectId or assignedBoardIndex.",
                        emitLogs);
                }
                else if (!string.IsNullOrWhiteSpace(c.assignedSuspectId) && !suspectById.ContainsKey(c.assignedSuspectId))
                {
                    Diagnostics.Log(
                        DiagnosticSeverity.Warning,
                        "MISSING_SUSPECT_REF",
                        c.clueId,
                        $"Clue '{c.clueId}' references unknown assignedSuspectId '{c.assignedSuspectId}'.",
                        emitLogs);
                }

                if (c.assignedBoardIndex >= 0 && !suspectByBoardIndex.ContainsKey(c.assignedBoardIndex))
                {
                    Diagnostics.Log(
                        DiagnosticSeverity.Warning,
                        "INVALID_BOARD_REF",
                        c.clueId,
                        $"Clue '{c.clueId}' references assignedBoardIndex {c.assignedBoardIndex} with no matching SuspectDefinitionSO.",
                        emitLogs);
                }

                if (caseDef.defaultVisibilityPolicy == CaseVisibilityPolicy.ShowAllByDefault &&
                    c.visibilityOverride == ClueVisibilityOverride.AssignedSuspectOnly)
                {
                    Diagnostics.Log(
                        DiagnosticSeverity.Info,
                        "VISIBILITY_POLICY_OVERRIDE",
                        c.clueId,
                        $"Clue '{c.clueId}' restricts visibility to AssignedSuspectOnly, overriding case ShowAllByDefault policy.",
                        emitLogs);
                }
            }
        }

        private void LoadDeductions(CaseDefinitionSO caseDef, bool emitLogs)
        {
            if (caseDef.deductions == null) return;

            var seenDeductionIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (DeductionRuleSO rule in caseDef.deductions)
            {
                if (rule == null)
                {
                    Diagnostics.Log(DiagnosticSeverity.Warning, "NULL_DEDUCTION", caseDef.caseId, "Null DeductionRuleSO entry in case.", emitLogs);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(rule.deductionId) ||
                    string.IsNullOrWhiteSpace(rule.clueAId) ||
                    string.IsNullOrWhiteSpace(rule.clueBId))
                {
                    Diagnostics.Log(
                        DiagnosticSeverity.Error,
                        "INVALID_DEDUCTION_RULE",
                        rule.name,
                        "DeductionRuleSO is missing deductionId, clueAId, or clueBId.",
                        emitLogs);
                    continue;
                }

                if (!seenDeductionIds.Add(rule.deductionId))
                {
                    Diagnostics.Log(
                        DiagnosticSeverity.Error,
                        "DUPLICATE_DEDUCTION_ID",
                        rule.deductionId,
                        $"Duplicate deductionId '{rule.deductionId}' ignored.",
                        emitLogs);
                    continue;
                }

                bool hasA = HasCardReference(rule.clueAId);
                bool hasB = HasCardReference(rule.clueBId);
                if (!hasA || !hasB)
                {
                    string missing = !hasA && !hasB
                        ? $"{rule.clueAId}, {rule.clueBId}"
                        : (!hasA ? rule.clueAId : rule.clueBId);
                    Diagnostics.Log(
                        DiagnosticSeverity.Warning,
                        "MISSING_CLUE_REF",
                        rule.deductionId,
                        $"Deduction rule '{rule.deductionId}' references missing or draft card(s): {missing}. Rule disabled.",
                        emitLogs);
                    continue;
                }

                validDeductions.Add(rule);
            }
        }

        public bool HasCardReference(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return false;
            return completeClueById.ContainsKey(cardId) || suspectById.ContainsKey(cardId);
        }

        public IReadOnlyList<SuspectDefinitionSO> GetSuspects() => suspects;
        public IReadOnlyList<ClueDefinitionSO> GetCompleteClues() => completeClues;
        public IReadOnlyList<DeductionRuleSO> GetDeductionRules() => validDeductions;
        public bool IsExcludedDraftClue(string clueId) => !string.IsNullOrEmpty(clueId) && excludedDraftClueIds.Contains(clueId);

        public bool TryGetSuspect(string suspectId, out SuspectDefinitionSO suspect)
        {
            if (string.IsNullOrEmpty(suspectId))
            {
                suspect = null;
                return false;
            }
            return suspectById.TryGetValue(suspectId, out suspect);
        }

        public bool TryGetSuspectByBoardIndex(int boardIndex, out SuspectDefinitionSO suspect)
        {
            return suspectByBoardIndex.TryGetValue(boardIndex, out suspect);
        }

        public bool TryGetClue(string clueId, out ClueDefinitionSO clue)
        {
            if (string.IsNullOrEmpty(clueId))
            {
                clue = null;
                return false;
            }
            return completeClueById.TryGetValue(clueId, out clue);
        }

        public bool IsBoardUnlocked(int boardIndex, bool isFourthBoardUnlocked)
        {
            if (!IsInitialized) return false;
            return ClueVisibilityService.IsBoardUnlocked(boardIndex, suspectByBoardIndex, isFourthBoardUnlocked);
        }

        /// <summary>
        /// Strict original ownership check (independent of cross-suspect visibility).
        /// </summary>
        public bool IsClueOwnedByBoard(string cardId, int boardIndex)
        {
            if (!IsInitialized || string.IsNullOrEmpty(cardId))
                return false;

            if (excludedDraftClueIds.Contains(cardId))
                return false;

            if (suspectById.TryGetValue(cardId, out SuspectDefinitionSO suspect))
                return suspect.boardIndex == boardIndex;

            if (completeClueById.TryGetValue(cardId, out ClueDefinitionSO clue))
                return ClueVisibilityService.ResolveOwnerBoardIndex(clue, suspectById) == boardIndex;

            return false;
        }

        /// <summary>
        /// Checks whether a card is structurally eligible to appear on the given board
        /// (considering ownership, effective visibility policy, and target board unlock state).
        /// Discovery gating is checked via IsClueVisibleOnBoard or the caller.
        /// </summary>
        public bool IsClueEligibleForBoard(string cardId, int boardIndex, bool isFourthBoardUnlocked)
        {
            if (!IsInitialized || string.IsNullOrEmpty(cardId))
                return false;

            if (excludedDraftClueIds.Contains(cardId))
                return false;

            if (suspectById.TryGetValue(cardId, out SuspectDefinitionSO suspect))
                return suspect.boardIndex == boardIndex;

            if (!IsBoardUnlocked(boardIndex, isFourthBoardUnlocked))
                return false;

            if (completeClueById.TryGetValue(cardId, out ClueDefinitionSO clue))
            {
                EffectiveClueVisibility eff = ClueVisibilityService.ResolveEffectiveVisibility(clue, ActiveCase, Diagnostics);
                if (eff == EffectiveClueVisibility.ShowOnAllSuspectBoards)
                    return true;

                return ClueVisibilityService.ResolveOwnerBoardIndex(clue, suspectById) == boardIndex;
            }

            return false;
        }

        /// <summary>
        /// Full runtime visibility check considering:
        /// A) Original ownership, B) Effective visibility policy,
        /// C) Discovery state, D) Target board unlock state, E) Normal vs Test mode.
        /// </summary>
        public bool IsClueVisibleOnBoard(
            string cardId,
            int boardIndex,
            bool isFourthBoardUnlocked,
            bool isDiscovered,
            bool testModeUnlockAll)
        {
            if (!IsClueEligibleForBoard(cardId, boardIndex, isFourthBoardUnlocked))
                return false;

            if (suspectById.ContainsKey(cardId))
                return true;

            return testModeUnlockAll || isDiscovered;
        }

        /// <summary>
        /// Backward-compatible overload defaulting fourth-board unlock state to false
        /// unless the board starts unlocked.
        /// </summary>
        public bool DoesClueBelongToBoard(string cardId, int boardIndex, bool isFourthBoardUnlocked = false)
        {
            return IsClueEligibleForBoard(cardId, boardIndex, isFourthBoardUnlocked);
        }

        /// <summary>
        /// Evaluates whether a pair of cards constitutes a valid deduction on the given board.
        /// </summary>
        public bool IsConnectionValidForBoard(string cardA, string cardB, int boardIndex)
        {
            if (!IsInitialized || string.IsNullOrEmpty(cardA) || string.IsNullOrEmpty(cardB))
                return false;

            for (int i = 0; i < validDeductions.Count; i++)
            {
                DeductionRuleSO rule = validDeductions[i];
                if (rule.boardIndex != boardIndex) continue;

                if (IsPairMatch(cardA, cardB, rule.clueAId, rule.clueBId))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Evaluates a board's active connections against DeductionRuleSOs, returning
        /// matched rules without duplicating entries already present in alreadySolved.
        /// </summary>
        public List<DeductionRuleSO> EvaluateBoardConnections(
            int boardIndex,
            IEnumerable<string[]> connections,
            ISet<string> alreadySolved)
        {
            var matched = new List<DeductionRuleSO>();
            if (!IsInitialized || connections == null)
                return matched;

            foreach (string[] conn in connections)
            {
                if (conn == null || conn.Length < 2) continue;
                string c1 = conn[0];
                string c2 = conn[1];
                if (string.IsNullOrEmpty(c1) || string.IsNullOrEmpty(c2)) continue;

                for (int i = 0; i < validDeductions.Count; i++)
                {
                    DeductionRuleSO rule = validDeductions[i];
                    if (rule.boardIndex != boardIndex) continue;
                    if (!IsPairMatch(c1, c2, rule.clueAId, rule.clueBId)) continue;
                    if (alreadySolved != null && alreadySolved.Contains(rule.deductionId)) continue;

                    matched.Add(rule);
                }
            }

            return matched;
        }

        private static bool IsPairMatch(string a, string b, string ruleA, string ruleB)
        {
            return (string.Equals(a, ruleA, StringComparison.Ordinal) && string.Equals(b, ruleB, StringComparison.Ordinal))
                || (string.Equals(a, ruleB, StringComparison.Ordinal) && string.Equals(b, ruleA, StringComparison.Ordinal));
        }
    }
}
