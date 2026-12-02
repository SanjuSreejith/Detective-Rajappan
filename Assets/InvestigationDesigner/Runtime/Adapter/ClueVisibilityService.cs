using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    public enum EffectiveClueVisibility
    {
        AssignedSuspectOnly = 0,
        ShowOnAllSuspectBoards = 1
    }

    /// <summary>
    /// Resolves effective cross-suspect visibility independently from clue ownership
    /// and deduction correctness.
    /// Precedence:
    /// 1. Clue AssignedSuspectOnly -> owner board only
    /// 2. Clue ShowOnAllSuspectBoards -> all unlocked eligible suspect boards
    /// 3. Clue UseCaseDefault -> follows CaseDefinitionSO.defaultVisibilityPolicy
    /// </summary>
    public static class ClueVisibilityService
    {
        public static EffectiveClueVisibility ResolveEffectiveVisibility(
            ClueDefinitionSO clue,
            CaseDefinitionSO caseDef,
            InvestigationDiagnosticLog diagnostics = null)
        {
            if (clue == null)
                return EffectiveClueVisibility.AssignedSuspectOnly;

            if (!Enum.IsDefined(typeof(ClueVisibilityOverride), clue.visibilityOverride))
            {
                diagnostics?.Log(
                    DiagnosticSeverity.Warning,
                    "INVALID_VISIBILITY_OVERRIDE",
                    clue.clueId,
                    $"Clue '{clue.clueId}' has invalid visibilityOverride '{(int)clue.visibilityOverride}'. Defaulting to AssignedSuspectOnly.",
                    emitToUnityConsole: false);
                return EffectiveClueVisibility.AssignedSuspectOnly;
            }

            switch (clue.visibilityOverride)
            {
                case ClueVisibilityOverride.AssignedSuspectOnly:
                    return EffectiveClueVisibility.AssignedSuspectOnly;

                case ClueVisibilityOverride.ShowOnAllSuspectBoards:
                    return EffectiveClueVisibility.ShowOnAllSuspectBoards;

                case ClueVisibilityOverride.UseCaseDefault:
                default:
                    if (caseDef == null)
                        return EffectiveClueVisibility.AssignedSuspectOnly;

                    if (!Enum.IsDefined(typeof(CaseVisibilityPolicy), caseDef.defaultVisibilityPolicy))
                    {
                        diagnostics?.Log(
                            DiagnosticSeverity.Warning,
                            "INVALID_CASE_VISIBILITY_POLICY",
                            caseDef.caseId,
                            $"Case '{caseDef.caseId}' has invalid defaultVisibilityPolicy '{(int)caseDef.defaultVisibilityPolicy}'. Defaulting to AssignedSuspectOnly.",
                            emitToUnityConsole: false);
                        return EffectiveClueVisibility.AssignedSuspectOnly;
                    }

                    return caseDef.defaultVisibilityPolicy == CaseVisibilityPolicy.ShowAllByDefault
                        ? EffectiveClueVisibility.ShowOnAllSuspectBoards
                        : EffectiveClueVisibility.AssignedSuspectOnly;
            }
        }

        public static int ResolveOwnerBoardIndex(
            ClueDefinitionSO clue,
            IReadOnlyDictionary<string, SuspectDefinitionSO> suspectById)
        {
            if (clue == null) return -1;
            if (clue.assignedBoardIndex >= 0) return clue.assignedBoardIndex;
            if (!string.IsNullOrEmpty(clue.assignedSuspectId) &&
                suspectById != null &&
                suspectById.TryGetValue(clue.assignedSuspectId, out SuspectDefinitionSO owner))
            {
                return owner.boardIndex;
            }
            return -1;
        }

        public static bool IsBoardUnlocked(
            int boardIndex,
            IReadOnlyDictionary<int, SuspectDefinitionSO> suspectByBoardIndex,
            bool isFourthBoardUnlocked)
        {
            if (suspectByBoardIndex == null || !suspectByBoardIndex.TryGetValue(boardIndex, out SuspectDefinitionSO target))
                return false;

            if (target.startsUnlocked)
                return true;

            // Preserves existing 4th-board unlock gating (board index 3 / YoungestSonPhoto)
            return boardIndex == 3 && isFourthBoardUnlocked;
        }

        public static List<SuspectDefinitionSO> GetEligibleBoardsForClue(
            ClueDefinitionSO clue,
            CaseDefinitionSO caseDef,
            IReadOnlyList<SuspectDefinitionSO> allSuspects,
            IReadOnlyDictionary<string, SuspectDefinitionSO> suspectById)
        {
            var result = new List<SuspectDefinitionSO>();
            if (clue == null || allSuspects == null) return result;

            EffectiveClueVisibility eff = ResolveEffectiveVisibility(clue, caseDef);
            int ownerBoard = ResolveOwnerBoardIndex(clue, suspectById);

            foreach (var suspect in allSuspects)
            {
                if (suspect == null) continue;
                if (eff == EffectiveClueVisibility.ShowOnAllSuspectBoards || suspect.boardIndex == ownerBoard)
                {
                    result.Add(suspect);
                }
            }
            return result;
        }
    }
}
