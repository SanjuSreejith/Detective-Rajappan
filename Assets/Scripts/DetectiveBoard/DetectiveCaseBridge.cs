using System;
using System.Collections.Generic;
using InvestigationDesigner.Runtime;
using UnityEngine;

/// <summary>
/// Translation bridge in Assembly-CSharp connecting InvestigationRuntimeAdapter
/// (InvestigationDesigner.Runtime) to DetectiveGameManager's legacy ClueData and
/// deduction/board methods without introducing circular assembly dependencies.
/// </summary>
public static class DetectiveCaseBridge
{
    public static ClueData ConvertSuspectToClueData(
        SuspectDefinitionSO suspect,
        Func<string, Sprite> fallbackSpriteLoader)
    {
        if (suspect == null) return null;

        Sprite art = suspect.portrait;
        if (art == null && fallbackSpriteLoader != null && !string.IsNullOrEmpty(suspect.portraitResourceName))
        {
            art = fallbackSpriteLoader(suspect.portraitResourceName);
        }

        return new ClueData
        {
            id = suspect.suspectId,
            displayName = suspect.displayName,
            shortDescription = suspect.shortDescription,
            detailedTranscript = suspect.detailedBio,
            discoveryLocation = suspect.discoveryLocation,
            detectiveNotes = suspect.detectiveNotes,
            clueTag = "Suspect",
            isUseless = false,
            isMainClue = false,
            artwork = art,
            isSuspect = true
        };
    }

    public static ClueData ConvertClueToClueData(
        ClueDefinitionSO clue,
        Func<string, Sprite> fallbackSpriteLoader)
    {
        if (clue == null) return null;

        Sprite art = clue.artwork;
        if (art == null && fallbackSpriteLoader != null && !string.IsNullOrEmpty(clue.artworkResourceName))
        {
            art = fallbackSpriteLoader(clue.artworkResourceName);
        }

        bool isMain = clue.isMainClue || clue.category == ClueCategory.MainClue;
        bool isUseless = clue.isUseless || clue.category == ClueCategory.Useless;

        return new ClueData
        {
            id = clue.clueId,
            displayName = clue.displayName,
            shortDescription = clue.shortDescription,
            detailedTranscript = clue.detailedTranscript,
            discoveryLocation = clue.discoveryLocation,
            detectiveNotes = clue.detectiveNotes,
            clueTag = clue.clueTag,
            isUseless = isUseless,
            isMainClue = isMain,
            artwork = art,
            isSuspect = clue.isSuspect
        };
    }

    public static void PopulateClueDatabase(
        InvestigationRuntimeAdapter adapter,
        List<ClueData> clueDatabase,
        Dictionary<string, ClueData> clueLookup,
        Func<string, Sprite> fallbackSpriteLoader)
    {
        if (adapter == null || !adapter.IsInitialized) return;
        if (clueDatabase == null || clueLookup == null) return;

        clueDatabase.Clear();
        clueLookup.Clear();

        foreach (SuspectDefinitionSO suspect in adapter.GetSuspects())
        {
            ClueData data = ConvertSuspectToClueData(suspect, fallbackSpriteLoader);
            if (data == null || string.IsNullOrEmpty(data.id)) continue;

            if (clueLookup.ContainsKey(data.id))
            {
                adapter.Diagnostics.Log(
                    DiagnosticSeverity.Error,
                    "CONVERSION_DUPLICATE_ID",
                    data.id,
                    $"Skipped duplicate ClueData entry during suspect conversion: '{data.id}'.");
                continue;
            }

            clueDatabase.Add(data);
            clueLookup[data.id] = data;
        }

        foreach (ClueDefinitionSO clue in adapter.GetCompleteClues())
        {
            ClueData data = ConvertClueToClueData(clue, fallbackSpriteLoader);
            if (data == null || string.IsNullOrEmpty(data.id)) continue;

            if (clueLookup.ContainsKey(data.id))
            {
                adapter.Diagnostics.Log(
                    DiagnosticSeverity.Error,
                    "CONVERSION_DUPLICATE_ID",
                    data.id,
                    $"Skipped duplicate ClueData entry during clue conversion: '{data.id}'.");
                continue;
            }

            clueDatabase.Add(data);
            clueLookup[data.id] = data;
        }
    }

    public static void EvaluateBoardDeductions(
        InvestigationRuntimeAdapter adapter,
        int boardIndex,
        IEnumerable<string[]> connections,
        HashSet<string> solvedDeductions,
        Action<string, string> addDiaryEntry)
    {
        if (adapter == null || !adapter.IsInitialized || solvedDeductions == null)
            return;

        List<DeductionRuleSO> matched = adapter.EvaluateBoardConnections(boardIndex, connections, solvedDeductions);
        HashSet<string> completedPairs = new HashSet<string>();

        for (int i = 0; i < matched.Count; i++)
        {
            DeductionRuleSO rule = matched[i];
            if (rule == null || string.IsNullOrEmpty(rule.deductionId)) continue;

            completedPairs.Add(BuildCanonicalPairKey(boardIndex, rule.clueAId, rule.clueBId));

            if (solvedDeductions.Add(rule.deductionId) && addDiaryEntry != null)
            {
                string narrative = !string.IsNullOrEmpty(rule.diaryEntry)
                    ? rule.diaryEntry
                    : rule.deductionNarrative;
                if (!string.IsNullOrEmpty(narrative))
                {
                    addDiaryEntry(rule.deductionId, narrative);
                }
            }
        }

        // Evaluate meaningful partial connections (e.g. multi-clue rules) without creating entries for arbitrary/invalid pairs.
        if (connections != null && addDiaryEntry != null)
        {
            IReadOnlyList<DeductionRuleSO> allRules = adapter.GetDeductionRules();
            foreach (string[] conn in connections)
            {
                if (conn == null || conn.Length < 2) continue;
                string c1 = conn[0];
                string c2 = conn[1];
                if (string.IsNullOrEmpty(c1) || string.IsNullOrEmpty(c2)) continue;

                string pairKey = BuildCanonicalPairKey(boardIndex, c1, c2);
                if (completedPairs.Contains(pairKey) || solvedDeductions.Contains(pairKey))
                    continue;

                DeductionRuleSO partialRule = FindPartialRuleForPair(allRules, boardIndex, c1, c2);
                if (partialRule != null && solvedDeductions.Add(pairKey))
                {
                    string observation = !string.IsNullOrEmpty(partialRule.description)
                        ? partialRule.description
                        : BuildSafeObservation(adapter, c1, c2);
                    if (!string.IsNullOrEmpty(observation))
                    {
                        addDiaryEntry(pairKey, observation);
                    }
                }
            }
        }
    }

    public static string BuildCanonicalPairKey(int boardIndex, string cardA, string cardB)
    {
        string a = cardA ?? string.Empty;
        string b = cardB ?? string.Empty;
        if (string.CompareOrdinal(a, b) > 0)
        {
            string tmp = a;
            a = b;
            b = tmp;
        }
        return $"conn_{boardIndex}_{a}_{b}";
    }

    private static DeductionRuleSO FindPartialRuleForPair(
        IReadOnlyList<DeductionRuleSO> rules,
        int boardIndex,
        string cardA,
        string cardB)
    {
        if (rules == null) return null;
        for (int i = 0; i < rules.Count; i++)
        {
            DeductionRuleSO rule = rules[i];
            if (rule == null || rule.boardIndex != boardIndex) continue;
            if (RuleContainsClue(rule, cardA) && RuleContainsClue(rule, cardB))
                return rule;
        }
        return null;
    }

    private static bool RuleContainsClue(DeductionRuleSO rule, string clueId)
    {
        if (string.Equals(rule.clueAId, clueId, StringComparison.Ordinal) ||
            string.Equals(rule.clueBId, clueId, StringComparison.Ordinal))
            return true;

        if (rule.additionalClueIds != null)
        {
            for (int i = 0; i < rule.additionalClueIds.Count; i++)
            {
                if (string.Equals(rule.additionalClueIds[i], clueId, StringComparison.Ordinal))
                    return true;
            }
        }
        return false;
    }

    private static string BuildSafeObservation(InvestigationRuntimeAdapter adapter, string cardA, string cardB)
    {
        string nameA = ResolveDisplayName(adapter, cardA);
        string nameB = ResolveDisplayName(adapter, cardB);
        if (string.IsNullOrEmpty(nameA) || string.IsNullOrEmpty(nameB))
            return string.Empty;

        return DiaryPersonalityWriter.WriteUncertainObservation(
            $"There seems to be a connection between {nameA} and {nameB}, though I still need the full picture.");
    }

    private static string ResolveDisplayName(InvestigationRuntimeAdapter adapter, string id)
    {
        if (adapter == null || string.IsNullOrEmpty(id)) return string.Empty;
        if (adapter.TryGetClue(id, out ClueDefinitionSO clue) && !string.IsNullOrEmpty(clue.displayName))
            return clue.displayName;
        if (adapter.TryGetSuspect(id, out SuspectDefinitionSO suspect) && !string.IsNullOrEmpty(suspect.displayName))
            return suspect.displayName;
        return string.Empty;
    }

    public static VictoryEvaluationResult EvaluateVictory(
        InvestigationRuntimeAdapter adapter,
        ISet<string> solvedDeductions,
        string accusedSuspectId,
        string currentStageId = "",
        bool alreadyTriggered = false)
    {
        if (adapter != null && adapter.IsInitialized && adapter.ActiveCase != null && adapter.ActiveCase.progression != null)
        {
            return VictoryEvaluationService.Evaluate(
                adapter.ActiveCase,
                solvedDeductions,
                accusedSuspectId,
                currentStageId,
                alreadyTriggered);
        }

        return VictoryEvaluationService.EvaluateLegacyFallback(solvedDeductions, accusedSuspectId);
    }
}
