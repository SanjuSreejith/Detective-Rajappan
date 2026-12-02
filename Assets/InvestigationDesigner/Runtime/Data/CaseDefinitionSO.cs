using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    [Serializable]
    public class BoardDefinitionData
    {
        public int boardIndex = 0;
        public string boardId = "";
        public string displayName = "";
        public string assignedSuspectId = "";
        public bool startsUnlocked = true;
        public ConditionLogicMode unlockLogicMode = ConditionLogicMode.All;
        public List<DialogueCondition> unlockConditions = new List<DialogueCondition>();
        public BoardLayoutConfigSO layoutOverride;
        public List<string> boardDialogueGroupIds = new List<string>();
        public string progressionStageId = "";
        public string clueFilterNote = "";
    }

    /// <summary>
    /// Top-level authoring container for an investigation case.
    /// </summary>
    [CreateAssetMenu(fileName = "Case_", menuName = "Investigation Designer/Case Definition")]
    public class CaseDefinitionSO : ScriptableObject
    {
        [Header("Case Identity")]
        public string caseId = "rajappan_murder";
        public string caseTitle = "CASE FILE: ARJUNAN'S MURDER";
        [TextArea(2, 4)]
        public string description = "";
        public string caseVersion = "1.0.0";
        public bool enabled = true;

        [Header("Visibility Policy & Startup")]
        public CaseVisibilityPolicy defaultVisibilityPolicy = CaseVisibilityPolicy.AssignedSuspectOnly;
        public bool enableCorrectDialogueGlobally = true;
        public bool autoInitializeOnStart = true;

        [Header("Modular References")]
        public List<SuspectDefinitionSO> suspects = new List<SuspectDefinitionSO>();
        public List<ClueDefinitionSO> clues = new List<ClueDefinitionSO>();
        public List<DeductionRuleSO> deductions = new List<DeductionRuleSO>();
        public List<DialogueGroupSO> dialogueGroups = new List<DialogueGroupSO>();
        public List<BoardDefinitionData> boardDefinitions = new List<BoardDefinitionData>();
        public BoardLayoutConfigSO boardLayout;
        public InvestigationProgressionSO progression;
        public InvestigationGraphSO graph;

        [Header("Phase 7 Mistake Tracking & Reactions")]
        public MistakeTrackingConfig mistakeConfig = new MistakeTrackingConfig();

        [Header("Phase 8 Playback Queue & Idle Dialogue")]
        [Min(1)]
        public int maxReactionQueueCapacity = 8;
        public IdleDialogueConfig idleDialogueConfig = new IdleDialogueConfig();
    }
}
