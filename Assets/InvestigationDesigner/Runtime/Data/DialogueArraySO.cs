using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Ordered or weighted collection of DialogueEntrySO items with playback and reset policies.
    /// </summary>
    [CreateAssetMenu(fileName = "DialogueArray_", menuName = "Investigation Designer/Dialogue Array")]
    public class DialogueArraySO : ScriptableObject
    {
        public string arrayId = "";
        public string displayName = "";
        public bool enabled = true;
        public DialoguePlaybackMode playbackMode = DialoguePlaybackMode.ShuffleBag;
        public DialogueRepeatPolicy repeatPolicy = DialogueRepeatPolicy.RepeatIndefinitely;
        public DialogueResetPolicy resetPolicy = DialogueResetPolicy.WhenAllLinesPlayed;
        [Min(0f)] public float cooldownSeconds = 0f;
        [Min(0f)] public float minIntervalBetweenEntriesSeconds = 0f;
        public bool useFixedSeed = false;
        public int randomSeed = 12345;
        public bool allowEmptyFallback = true;
        public int mistakeThresholdTag = 0;
        public string suspectIdFilter = "";
        public int investigationStageFilter = -1;
        public List<DialogueCondition> conditions = new List<DialogueCondition>();
        public List<DialogueEntrySO> entries = new List<DialogueEntrySO>();
    }
}
