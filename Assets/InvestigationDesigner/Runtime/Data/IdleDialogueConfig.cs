using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    [Serializable]
    public class SuspectIdleGroupMapping
    {
        public string suspectId = "";
        public string dialogueGroupId = "";
    }

    /// <summary>
    /// Configurable idle dialogue scheduling settings authored on CaseDefinitionSO.
    /// </summary>
    [Serializable]
    public class IdleDialogueConfig
    {
        public bool enabled = false;
        [Min(1f)] public float initialIdleDelaySeconds = 12f;
        [Min(1f)] public float minIdleIntervalSeconds = 18f;
        [Min(1f)] public float maxIdleIntervalSeconds = 30f;
        [Min(0f)] public float idleCooldownSeconds = 15f;
        [Min(0)] public int maxIdleReactionsPerSession = 5;
        public string defaultIdleGroupId = "";
        public List<SuspectIdleGroupMapping> perSuspectIdleGroups = new List<SuspectIdleGroupMapping>();
        public bool useFixedSeed = false;
        public int randomSeed = 4242;
    }
}
