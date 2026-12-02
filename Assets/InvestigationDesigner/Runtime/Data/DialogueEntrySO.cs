using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    [Serializable]
    public class DialogueCondition
    {
        public string conditionType = "";
        public string targetId = "";
        public string expectedValue = "";
    }

    /// <summary>
    /// Individual contextual dialogue line/entry authored in Dialogue Designer.
    /// </summary>
    [CreateAssetMenu(fileName = "DialogueEntry_", menuName = "Investigation Designer/Dialogue Entry")]
    public class DialogueEntrySO : ScriptableObject
    {
        public string dialogueId = "";
        public string speaker = "Detective Rajappan";
        [TextArea(3, 6)]
        public string text = "";
        public AudioClip voiceClip;
        public DialoguePriorityLevel priority = DialoguePriorityLevel.CorrectConnection;
        [Min(0.01f)]
        public float playbackWeight = 1f;
        [Min(0f)]
        public float optionalDurationSeconds = 0f;
        [Min(0f)]
        public float delayBeforeSeconds = 0f;
        [Min(0f)]
        public float delayAfterSeconds = 0f;
        [Min(0f)]
        public float cooldownSeconds = 0f;
        public bool playOncePerSession = false;
        public bool enabled = true;
        public List<DialogueCondition> conditions = new List<DialogueCondition>();
    }
}
