using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Queued or active multi-line reaction playback request with immutable context snapshot
    /// for expiration and context-aware cancellation checks.
    /// </summary>
    public class DialoguePlaybackRequest
    {
        public string requestId = Guid.NewGuid().ToString("N");
        public long sequenceNumber;
        public int priorityScore;

        public DialogueReactionContext context;
        public DialogueGroupSO selectedGroup;
        public DialogueArraySO selectedArray;
        public List<DialogueEntrySO> lines = new List<DialogueEntrySO>();
        public int currentLineIndex = 0;

        public DialogueInterruptionPolicy interruptionPolicy = DialogueInterruptionPolicy.NeverInterrupt;
        public float lineIntervalSeconds = 0.5f;
        public float initialDelaySeconds = 0f;

        public string caseId = "";
        public string suspectId = "";
        public int boardIndex = 0;
        public bool surviveSuspectSwitch = false;
        public bool cancelOnBoardClose = true;

        public double createdTimestamp;
        public double expiresAtTimestamp;

        public bool isCancelled;
        public bool isCompleted;
        public string cancellationReason = "";

        public bool IsExpired(double now) => expiresAtTimestamp > 0 && now >= expiresAtTimestamp;

        public bool IsContextStillValid(
            string activeCaseId,
            string activeSuspectId,
            bool isBoardOpen,
            bool isStoryDialogueActive,
            out string invalidReason)
        {
            if (isCancelled)
            {
                invalidReason = string.IsNullOrEmpty(cancellationReason) ? "ALREADY_CANCELLED" : cancellationReason;
                return false;
            }

            if (isStoryDialogueActive)
            {
                invalidReason = "STORY_DIALOGUE_ACTIVE";
                return false;
            }

            if (selectedGroup != null && !selectedGroup.enabled)
            {
                invalidReason = "GROUP_DISABLED";
                return false;
            }

            if (!string.IsNullOrEmpty(caseId) && !string.IsNullOrEmpty(activeCaseId) &&
                !string.Equals(caseId, activeCaseId, StringComparison.Ordinal))
            {
                invalidReason = "CASE_SWITCHED";
                return false;
            }

            if (cancelOnBoardClose && !isBoardOpen)
            {
                invalidReason = "BOARD_CLOSED";
                return false;
            }

            if (!surviveSuspectSwitch &&
                !string.IsNullOrEmpty(suspectId) &&
                !string.IsNullOrEmpty(activeSuspectId) &&
                !string.Equals(suspectId, activeSuspectId, StringComparison.Ordinal))
            {
                invalidReason = "SUSPECT_SWITCHED";
                return false;
            }

            invalidReason = "";
            return true;
        }

        public static int ComputePriorityScore(DialoguePriorityLevel level, int groupPriorityOffset)
        {
            // Lower DialoguePriorityLevel enum integer = higher importance (CriticalStory = 0, Idle = 4)
            int tierBase = (10 - (int)level) * 1000;
            return tierBase + groupPriorityOffset;
        }
    }
}
