using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Output produced by DialogueReactionManager containing the selected line(s),
    /// array/group metadata, audio, timing, precedence tier reason, or suppression diagnostics.
    /// </summary>
    public class DialogueReactionResult
    {
        public bool hasReaction;
        public bool suppressedByStoryDialogue;
        public string suppressedReason = "";
        public string selectionReason = "None";
        public int precedenceScore;

        public DialogueGroupSO selectedGroup;
        public DialogueArraySO selectedArray;
        public DialogueEntrySO selectedEntry;
        public List<DialogueEntrySO> lines = new List<DialogueEntrySO>();

        public string speaker = "Detective Rajappan";
        public string text = "";
        public AudioClip audioClip;
        public float delaySeconds;
        public DialoguePriorityLevel priorityLevel = DialoguePriorityLevel.CorrectConnection;

        public DialoguePlaybackRequest CreatePlaybackRequest(DialogueReactionContext ctx)
        {
            var reqLines = new List<DialogueEntrySO>();
            if (lines != null && lines.Count > 0)
                reqLines.AddRange(lines);
            else if (selectedEntry != null)
                reqLines.Add(selectedEntry);

            int groupOffset = selectedGroup != null ? selectedGroup.priority : 0;
            return new DialoguePlaybackRequest
            {
                priorityScore = DialoguePlaybackRequest.ComputePriorityScore(priorityLevel, groupOffset),
                context = ctx,
                selectedGroup = selectedGroup,
                selectedArray = selectedArray,
                lines = reqLines,
                interruptionPolicy = selectedGroup != null ? selectedGroup.interruptionPolicy : DialogueInterruptionPolicy.NeverInterrupt,
                lineIntervalSeconds = selectedGroup != null ? selectedGroup.lineIntervalSeconds : 0.5f,
                initialDelaySeconds = delaySeconds,
                caseId = ctx != null ? ctx.caseId : "",
                suspectId = ctx != null ? ctx.activeSuspectId : "",
                boardIndex = ctx != null ? ctx.boardIndex : 0,
                surviveSuspectSwitch = selectedGroup != null && selectedGroup.surviveSuspectSwitch,
                cancelOnBoardClose = selectedGroup == null || selectedGroup.cancelOnBoardClose
            };
        }

        public static DialogueReactionResult None(string reason = "None", bool storyBlocked = false)
        {
            return new DialogueReactionResult
            {
                hasReaction = false,
                suppressedByStoryDialogue = storyBlocked,
                suppressedReason = storyBlocked ? reason : "",
                selectionReason = reason
            };
        }
    }
}
