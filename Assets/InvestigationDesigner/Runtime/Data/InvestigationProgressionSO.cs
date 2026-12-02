using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    public enum VictoryRuleMode
    {
        MinimumDeductionCount = 0,
        AllRequiredDeductions = 1,
        SpecificRequiredDeductionIds = 2
    }

    [Serializable]
    public class InvestigationStageData
    {
        public string stageId = "";
        public string stageTitle = "";
        [TextArea(2, 4)]
        public string description = "";
        public int orderIndex = 0;
        public bool enabled = true;
        public StageTransitionMode transitionMode = StageTransitionMode.Automatic;
        public ConditionLogicMode conditionLogicMode = ConditionLogicMode.All;
        public int minimumSolvedDeductions = 0;
        public List<string> requiredClueIds = new List<string>();
        public List<string> requiredDeductionIds = new List<string>();
        public List<string> requiredSuspectIds = new List<string>();
        public List<DialogueCondition> entryConditions = new List<DialogueCondition>();
        public List<DialogueCondition> completionConditions = new List<DialogueCondition>();
        public List<string> unlockedSuspectIds = new List<string>();
        public List<string> nextStageIds = new List<string>();
        public string entryDialogueGroupId = "";
        public string completionDialogueGroupId = "";
        public string entryEventId = "";
        public string completionEventId = "";
    }

    /// <summary>
    /// Investigation progression stages, suspect unlock rules, and configurable victory criteria.
    /// </summary>
    [CreateAssetMenu(fileName = "Progression_", menuName = "Investigation Designer/Investigation Progression")]
    public class InvestigationProgressionSO : ScriptableObject
    {
        [Header("4th Board / Suspect Unlock")]
        [Range(0f, 100f)]
        public float fourthBoardUnlockThresholdPercent = 60f;
        public List<int> primaryBoardIndicesForUnlock = new List<int> { 0, 1, 2 };

        [Header("Victory Configuration")]
        public VictoryRuleMode victoryMode = VictoryRuleMode.MinimumDeductionCount;
        public string culpritSuspectId = "YoungestSonPhoto";
        public bool requireTargetSuspectAccused = true;
        [Min(1)]
        public int requiredDeductionsForVictory = 10;
        [Tooltip("When true, victory triggers at >= requiredDeductionsForVictory instead of fragile == equality.")]
        public bool useMinimumDeductionCount = true;
        public List<string> requiredDeductionIds = new List<string>();
        public string victoryHeader = "CASE SOLVED!";
        [TextArea(5, 12)]
        public string victoryStory = "";
        public string finalStageId = "";
        public string victoryDialogueGroupId = "";
        public string caseCompletionEventId = "";

        [Header("Stages")]
        public List<InvestigationStageData> stages = new List<InvestigationStageData>();
    }
}
