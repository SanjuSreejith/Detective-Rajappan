using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Persistent authoring definition for a suspect and their investigation board.
    /// Preserves existing suspect IDs (e.g. EldestSonPhoto) and board indices (0..3).
    /// </summary>
    [CreateAssetMenu(fileName = "Suspect_", menuName = "Investigation Designer/Suspect Definition")]
    public class SuspectDefinitionSO : ScriptableObject
    {
        [Header("Identification")]
        public string suspectId = "";
        public string displayName = "";
        public string shortLabel = "";
        public int boardIndex = 0;

        [Header("Presentation")]
        public Sprite portrait;
        public string portraitResourceName = "";
        public string boardTitle = "";

        [Header("Profile")]
        [TextArea(3, 5)]
        public string shortDescription = "";
        [TextArea(5, 10)]
        public string detailedBio = "";
        public string discoveryLocation = "";
        [TextArea(3, 5)]
        public string detectiveNotes = "";

        [Header("Unlock & Progression")]
        public bool startsUnlocked = true;
        public bool manualUnlockAllowed = true;
        [Range(0f, 100f)]
        public float unlockThresholdPercent = 60f;
        public List<int> prerequisiteBoardIndices = new List<int>();
        public ConditionLogicMode unlockLogicMode = ConditionLogicMode.All;
        public List<DialogueCondition> unlockConditions = new List<DialogueCondition>();
        public List<string> unlockDependencies = new List<string>();
        public List<string> associatedStageIds = new List<string>();
        [TextArea(2, 4)]
        public string unlockDiaryNarrative = "";

        [Header("Dialogue & Status")]
        public List<string> dialogueGroupIds = new List<string>();
        public AuthoringStatus authoringStatus = AuthoringStatus.Complete;
    }
}
