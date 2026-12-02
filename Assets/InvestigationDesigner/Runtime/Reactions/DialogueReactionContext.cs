using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Snapshot of gameplay and investigation state supplied to DialogueReactionManager
    /// when evaluating whether Rajappan should emit a reaction line.
    /// </summary>
    [Serializable]
    public class DialogueReactionContext
    {
        public DialogueTriggerType eventType = DialogueTriggerType.CorrectConnection;
        public string caseId = "";
        public string activeSuspectId = "";
        public int boardIndex = 0;

        public string clueAId = "";
        public string clueBId = "";
        public string deductionId = "";
        public string preferredDialogueGroupId = "";

        public int mistakeCount = 0;
        public int globalMistakeCount = 0;
        public int suspectMistakeCount = 0;
        public int boardMistakeCount = 0;

        public bool isRepeatedAttempt = false;
        public bool isSamePairRepeat = false;
        public bool isStoryCriticalDialogueActive = false;

        public string currentStageId = "";
        public MistakeThresholdDefinition reachedThreshold;

        // Optional lookup sets for condition evaluation
        public HashSet<string> discoveredClueIds;
        public HashSet<string> solvedDeductionIds;
        public HashSet<string> unlockedSuspectIds;
    }
}
