using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    public enum DeductionRequirementMode
    {
        AllRequiredClues = 0,
        AnyAlternativeClue = 1
    }

    [Serializable]
    public class DeductionCondition
    {
        public string conditionType = "ClueDiscovered";
        public string targetId = "";
        public string requiredValue = "";
    }

    /// <summary>
    /// Persistent rule defining a valid connection between cards on a suspect board
    /// and the resulting deduction, diary entry, audio, and progression triggers.
    /// Preserves all Phase 1-5 fields without altering existing 15 deduction meanings.
    /// </summary>
    [CreateAssetMenu(fileName = "Deduction_", menuName = "Investigation Designer/Deduction Rule")]
    public class DeductionRuleSO : ScriptableObject
    {
        [Header("Identification")]
        public string deductionId = "";
        public string title = "";
        [TextArea(2, 4)]
        public string description = "";

        [Header("Connection Pair & Target")]
        public string clueAId = "";
        public string clueBId = "";
        public List<string> additionalClueIds = new List<string>();
        public DeductionRequirementMode requirementMode = DeductionRequirementMode.AllRequiredClues;
        public string targetSuspectId = "";
        public int boardIndex = 0;

        [Header("Narrative & Diary")]
        [TextArea(3, 6)]
        public string deductionNarrative = "";
        [TextArea(3, 6)]
        public string diaryEntry = "";

        [Header("Feedback & Audio")]
        public AudioClip successAudio;
        [TextArea(2, 4)]
        public string successFeedback = "";
        [TextArea(2, 4)]
        public string failureFeedback = "";

        [Header("Progression & Triggers")]
        public bool requiredForVictory = true;
        public InvestigationProgressionSO progressionAsset;
        public List<string> unlockEventIds = new List<string>();
        public string optionalDialogueGroupId = "";
        public bool enableCorrectDialogue = true;

        [Header("Additional Conditions")]
        public List<DeductionCondition> validityConditions = new List<DeductionCondition>();
    }
}
