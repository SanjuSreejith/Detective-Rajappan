using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    [Serializable]
    public class MistakeThresholdDefinition
    {
        public string label = "Threshold";
        [Min(1)]
        public int mistakeCount = 1;
        public DialogueTriggerType thresholdEventType = DialogueTriggerType.FirstMistake;
        public int priority = 0;
        public string targetDialogueGroupId = "";
    }

    [Serializable]
    public class SuspectMistakeThresholdOverride
    {
        public string suspectId = "";
        public List<MistakeThresholdDefinition> thresholds = new List<MistakeThresholdDefinition>();
    }

    /// <summary>
    /// Configurable mistake tracking, reset policy, persistence, and threshold rules
    /// authored on CaseDefinitionSO and consumed by MistakeCounterService.
    /// </summary>
    [Serializable]
    public class MistakeTrackingConfig
    {
        [Header("Counting Scope & Behaviour")]
        public MistakeScope scope = MistakeScope.PerSuspectBoard;
        public MistakeCountingBehavior countingBehavior = MistakeCountingBehavior.CountAllAttempts;
        [Min(0f)]
        public float repeatedPairCooldownSeconds = 10f;

        [Header("Reset Policies")]
        public bool resetOnSuspectSwitch = false;
        public bool resetOnCaseSwitch = true;
        public bool resetOnBoardReopen = false;
        public bool resetOnInvestigationRestart = true;

        [Header("Persistence (Default: Session-Only)")]
        public bool persistAcrossSessions = false;
        public string persistenceKeyPrefix = "ID_MistakeState_v1";

        [Header("Thresholds")]
        public List<MistakeThresholdDefinition> thresholds = new List<MistakeThresholdDefinition>
        {
            new MistakeThresholdDefinition { label = "First Mistake", mistakeCount = 1, thresholdEventType = DialogueTriggerType.FirstMistake, priority = 10 },
            new MistakeThresholdDefinition { label = "Repeated Mistakes", mistakeCount = 3, thresholdEventType = DialogueTriggerType.RepeatedMistakes, priority = 20 },
            new MistakeThresholdDefinition { label = "Frustration", mistakeCount = 5, thresholdEventType = DialogueTriggerType.Frustration, priority = 30 },
            new MistakeThresholdDefinition { label = "Strong Frustration", mistakeCount = 8, thresholdEventType = DialogueTriggerType.StrongFrustration, priority = 40 }
        };

        public List<SuspectMistakeThresholdOverride> perSuspectOverrides = new List<SuspectMistakeThresholdOverride>();

        [Header("Duplicate Suppression")]
        [Min(0f)]
        public float duplicateEventSuppressionSeconds = 0.15f;
    }
}
