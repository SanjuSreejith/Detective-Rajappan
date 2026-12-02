using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    [Serializable]
    public class MistakeThresholdRule
    {
        public string label = "Threshold";
        [Min(1)]
        public int mistakeCount = 1;
        public string targetDialogueGroupId = "";
    }

    /// <summary>
    /// Named dialogue reaction group (e.g. CorrectConnection, FirstMistake, RepeatedMistakes, Frustration).
    /// Supports both global reactions and suspect-specific reactions with thresholds, conditions, and cooldowns.
    /// </summary>
    [CreateAssetMenu(fileName = "DialogueGroup_", menuName = "Investigation Designer/Dialogue Group")]
    public class DialogueGroupSO : ScriptableObject
    {
        [Header("Identification")]
        public string groupId = "";
        public string groupName = "";
        public string associatedSuspectId = "";
        public DialogueTriggerType triggerType = DialogueTriggerType.CorrectConnection;
        public List<DialogueTriggerType> applicableEventTypes = new List<DialogueTriggerType>();
        public bool enabled = true;

        [Header("Priority & Interruption")]
        public DialoguePriorityLevel defaultPriority = DialoguePriorityLevel.CorrectConnection;
        public int priority = 0;
        public int mistakeThreshold = 0;
        public DialogueInterruptionPolicy interruptionPolicy = DialogueInterruptionPolicy.NeverInterrupt;
        public bool canInterruptLowerPriority = true;
        public bool canBeInterrupted = true;

        [Header("Queue, Multi-Line & Context Cancellation")]
        public bool allowMultipleLines = false;
        [Min(0f)] public float lineIntervalSeconds = 0.5f;
        [Min(0f)] public float maxQueueWaitSeconds = 12f;
        public bool surviveSuspectSwitch = false;
        public bool cancelOnBoardClose = true;
        public bool idleEligible = false;
        public bool playOncePerSession = false;

        [Header("Timing & Cooldowns (Seconds)")]
        [Min(0f)] public float minDialogueIntervalSeconds = 2f;
        [Min(0f)] public float maxIdleIntervalSeconds = 25f;
        [Min(0f)] public float responseDelaySeconds = 0.25f;
        [Min(0f)] public float groupCooldownSeconds = 5f;
        [Min(0f)] public float perSuspectCooldownSeconds = 0f;
        [Min(0f)] public float perEventCooldownSeconds = 0f;

        [Header("Conditions & Direct Entries")]
        public List<DialogueCondition> conditions = new List<DialogueCondition>();
        public List<DialogueEntrySO> entries = new List<DialogueEntrySO>();

        [Header("Array Selection (Phase 8 Ready)")]
        public DialogueArraySelectionPolicy arraySelectionPolicy = DialogueArraySelectionPolicy.MoveToNext;
        public List<DialogueArraySO> arrays = new List<DialogueArraySO>();

        [Header("Mistake Counter Integration")]
        public MistakeScope mistakeScope = MistakeScope.PerSuspectBoard;
        public bool countSamePairRepeatedly = false;
        public bool resetOnSuspectSwitch = true;
        public bool resetOnCaseSwitch = true;
        public bool persistAcrossSaveLoad = false;
        public List<MistakeThresholdRule> mistakeThresholds = new List<MistakeThresholdRule>();

        public bool MatchesEventType(DialogueTriggerType eventType)
        {
            if (applicableEventTypes != null && applicableEventTypes.Count > 0)
                return applicableEventTypes.Contains(eventType);

            return triggerType == eventType;
        }

        public int GetEffectiveEntryCount()
        {
            int count = entries != null ? entries.Count : 0;
            if (arrays != null)
            {
                for (int i = 0; i < arrays.Count; i++)
                {
                    if (arrays[i] != null && arrays[i].entries != null)
                        count += arrays[i].entries.Count;
                }
            }
            return count;
        }
    }
}
