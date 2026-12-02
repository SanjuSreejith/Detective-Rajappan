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
        for (int i = 0; i < matched.Count; i++)
        {
            DeductionRuleSO rule = matched[i];
            if (rule == null || string.IsNullOrEmpty(rule.deductionId)) continue;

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
