using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Priority + FIFO queue managing reaction playback requests, interruption policies,
    /// capacity bounds, duplicate suppression, expiration, and context-aware cancellation.
    /// </summary>
    public class DialoguePlaybackQueue
    {
        private readonly List<DialoguePlaybackRequest> pendingRequests = new List<DialoguePlaybackRequest>();
        private readonly DialoguePlaybackHistory history;
        private long nextSequenceNumber = 1;

        public int MaxCapacity { get; set; } = 8;
        public DialoguePlaybackRequest ActiveRequest { get; private set; }
        public DialoguePlaybackState State { get; private set; } = DialoguePlaybackState.Idle;
        public IReadOnlyList<DialoguePlaybackRequest> PendingRequests => pendingRequests;

        public event Action<DialoguePlaybackRequest, string> OnRequestCancelled;

        public DialoguePlaybackQueue(DialoguePlaybackHistory history = null, int maxCapacity = 8)
        {
            this.history = history ?? new DialoguePlaybackHistory();
            MaxCapacity = Math.Max(1, maxCapacity);
        }

        public bool Enqueue(DialoguePlaybackRequest request, bool isStoryDialogueActive, double now, out string statusReason)
        {
            if (request == null || request.lines == null || request.lines.Count == 0)
            {
                statusReason = "EMPTY_REQUEST";
                history.LastRejectionReason = statusReason;
                return false;
            }

            if (isStoryDialogueActive)
            {
                statusReason = "STORY_DIALOGUE_ACTIVE";
                history.LastRejectionReason = statusReason;
                history.RecordDebugEvent($"Rejected '{request.selectedGroup?.groupId}': {statusReason}");
                return false;
            }

            string reqGroupKey = DialoguePlaybackHistory.GetGroupKey(request.selectedGroup);

            // Check duplicate queued request
            if (IsDuplicatePendingOrActive(request, reqGroupKey))
            {
                statusReason = $"DUPLICATE_REQUEST:{reqGroupKey}";
                history.LastRejectionReason = statusReason;
                history.RecordDebugEvent($"Rejected duplicate request '{reqGroupKey}'.");
                return false;
            }

            // Evaluate interruption policy against active playback
            if (ActiveRequest != null && !ActiveRequest.isCancelled && !ActiveRequest.isCompleted)
            {
                string activeGroupKey = DialoguePlaybackHistory.GetGroupKey(ActiveRequest.selectedGroup);

                switch (request.interruptionPolicy)
                {
                    case DialogueInterruptionPolicy.DiscardIfSameGroupActive:
                        if (!string.IsNullOrEmpty(reqGroupKey) && reqGroupKey == activeGroupKey)
                        {
                            statusReason = $"DISCARDED_SAME_GROUP_ACTIVE:{reqGroupKey}";
                            history.LastRejectionReason = statusReason;
                            return false;
                        }
                        break;

                    case DialogueInterruptionPolicy.ReplaceSameGroup:
                        if (!string.IsNullOrEmpty(reqGroupKey) && reqGroupKey == activeGroupKey)
                        {
                            CancelActive("REPLACED_BY_SAME_GROUP");
                        }
                        for (int i = pendingRequests.Count - 1; i >= 0; i--)
                        {
                            if (DialoguePlaybackHistory.GetGroupKey(pendingRequests[i].selectedGroup) == reqGroupKey)
                            {
                                CancelPendingAt(i, "REPLACED_BY_SAME_GROUP");
                            }
                        }
                        break;

                    case DialogueInterruptionPolicy.InterruptIfHigherPriority:
                        bool canInterrupt = ActiveRequest.selectedGroup == null || ActiveRequest.selectedGroup.canBeInterrupted;
                        if (canInterrupt && request.priorityScore > ActiveRequest.priorityScore)
                        {
                            CancelActive("INTERRUPTED_BY_HIGHER_PRIORITY");
                        }
                        break;
                }
            }

            // Enforce capacity
            if (pendingRequests.Count >= MaxCapacity)
            {
                int lowestIdx = FindLowestPriorityIndex();
                if (lowestIdx >= 0 && request.priorityScore > pendingRequests[lowestIdx].priorityScore)
                {
                    CancelPendingAt(lowestIdx, "EVICTED_FOR_HIGHER_PRIORITY");
                }
                else
                {
                    statusReason = "QUEUE_CAPACITY_FULL";
                    history.LastRejectionReason = statusReason;
                    history.RecordDebugEvent($"Rejected '{reqGroupKey}': {statusReason}");
                    return false;
                }
            }

            request.sequenceNumber = nextSequenceNumber++;
            request.createdTimestamp = now;
            if (request.selectedGroup != null && request.selectedGroup.maxQueueWaitSeconds > 0f)
                request.expiresAtTimestamp = now + request.selectedGroup.maxQueueWaitSeconds;

            pendingRequests.Add(request);
            statusReason = "QUEUED";
            history.RecordDebugEvent($"Queued '{reqGroupKey}' (prio={request.priorityScore}, lines={request.lines.Count}).");
            return true;
        }

        public DialoguePlaybackRequest TryStartNext(
            double now,
            string activeCaseId,
            string activeSuspectId,
            bool isBoardOpen,
            bool isStoryDialogueActive)
        {
            if (isStoryDialogueActive)
            {
                if (ActiveRequest != null && !ActiveRequest.isCancelled && !ActiveRequest.isCompleted)
                {
                    CancelActive("STORY_DIALOGUE_ACTIVE");
                }
                State = DialoguePlaybackState.PausedByStory;
                return null;
            }

            PruneInvalidOrExpired(now, activeCaseId, activeSuspectId, isBoardOpen, false);

            if (ActiveRequest != null && !ActiveRequest.isCancelled && !ActiveRequest.isCompleted)
            {
                State = DialoguePlaybackState.Playing;
                return null;
            }

            if (pendingRequests.Count == 0)
            {
                ActiveRequest = null;
                State = DialoguePlaybackState.Idle;
                return null;
            }

            // Pick highest priorityScore, tie-break by lowest sequenceNumber (FIFO)
            int bestIdx = 0;
            for (int i = 1; i < pendingRequests.Count; i++)
            {
                var cand = pendingRequests[i];
                var best = pendingRequests[bestIdx];
                if (cand.priorityScore > best.priorityScore ||
                    (cand.priorityScore == best.priorityScore && cand.sequenceNumber < best.sequenceNumber))
                {
                    bestIdx = i;
                }
            }

            var next = pendingRequests[bestIdx];
            pendingRequests.RemoveAt(bestIdx);
            ActiveRequest = next;
            State = DialoguePlaybackState.Playing;
            return next;
        }

        public void MarkActiveCompleted()
        {
            if (ActiveRequest != null)
            {
                ActiveRequest.isCompleted = true;
                ActiveRequest = null;
            }
            State = DialoguePlaybackState.Idle;
        }

        public void OnSuspectSwitched(string newSuspectId)
        {
            if (ActiveRequest != null && !ActiveRequest.surviveSuspectSwitch &&
                !string.IsNullOrEmpty(ActiveRequest.suspectId) &&
                !string.Equals(ActiveRequest.suspectId, newSuspectId, StringComparison.Ordinal))
            {
                CancelActive("SUSPECT_SWITCHED");
            }

            for (int i = pendingRequests.Count - 1; i >= 0; i--)
            {
                var p = pendingRequests[i];
                if (!p.surviveSuspectSwitch &&
                    !string.IsNullOrEmpty(p.suspectId) &&
                    !string.Equals(p.suspectId, newSuspectId, StringComparison.Ordinal))
                {
                    CancelPendingAt(i, "SUSPECT_SWITCHED");
                }
            }
        }

        public void OnBoardClosed()
        {
            if (ActiveRequest != null && ActiveRequest.cancelOnBoardClose)
                CancelActive("BOARD_CLOSED");

            for (int i = pendingRequests.Count - 1; i >= 0; i--)
            {
                if (pendingRequests[i].cancelOnBoardClose)
                    CancelPendingAt(i, "BOARD_CLOSED");
            }
        }

        public void OnCaseSwitched(string newCaseId)
        {
            if (ActiveRequest != null &&
                !string.IsNullOrEmpty(ActiveRequest.caseId) &&
                !string.Equals(ActiveRequest.caseId, newCaseId, StringComparison.Ordinal))
            {
                CancelActive("CASE_SWITCHED");
            }

            for (int i = pendingRequests.Count - 1; i >= 0; i--)
            {
                var p = pendingRequests[i];
                if (!string.IsNullOrEmpty(p.caseId) &&
                    !string.Equals(p.caseId, newCaseId, StringComparison.Ordinal))
                {
                    CancelPendingAt(i, "CASE_SWITCHED");
                }
            }
        }

        public void OnStoryDialogueStarted()
        {
            if (ActiveRequest != null && !ActiveRequest.isCancelled && !ActiveRequest.isCompleted)
                CancelActive("STORY_DIALOGUE_STARTED");
            State = DialoguePlaybackState.PausedByStory;
        }

        public void CancelAll(string reason = "RESET")
        {
            CancelActive(reason);
            for (int i = pendingRequests.Count - 1; i >= 0; i--)
            {
                CancelPendingAt(i, reason);
            }
            State = DialoguePlaybackState.Idle;
        }

        private void PruneInvalidOrExpired(
            double now,
            string activeCaseId,
            string activeSuspectId,
            bool isBoardOpen,
            bool isStoryDialogueActive)
        {
            if (ActiveRequest != null && !ActiveRequest.isCancelled && !ActiveRequest.isCompleted)
            {
                if (!ActiveRequest.IsContextStillValid(activeCaseId, activeSuspectId, isBoardOpen, isStoryDialogueActive, out string inv))
                {
                    CancelActive(inv);
                }
            }

            for (int i = pendingRequests.Count - 1; i >= 0; i--)
            {
                var req = pendingRequests[i];
                if (req.IsExpired(now))
                {
                    CancelPendingAt(i, "EXPIRED");
                    continue;
                }
                if (!req.IsContextStillValid(activeCaseId, activeSuspectId, isBoardOpen, isStoryDialogueActive, out string inv))
                {
                    CancelPendingAt(i, inv);
                }
            }
        }

        private void CancelActive(string reason)
        {
            if (ActiveRequest == null) return;
            ActiveRequest.isCancelled = true;
            ActiveRequest.cancellationReason = reason;
            history.LastCancellationReason = reason;
            history.RecordDebugEvent($"Cancelled active '{ActiveRequest.selectedGroup?.groupId}': {reason}");
            OnRequestCancelled?.Invoke(ActiveRequest, reason);
            ActiveRequest = null;
            State = DialoguePlaybackState.Cancelled;
        }

        private void CancelPendingAt(int index, string reason)
        {
            var req = pendingRequests[index];
            pendingRequests.RemoveAt(index);
            req.isCancelled = true;
            req.cancellationReason = reason;
            history.LastCancellationReason = reason;
            history.RecordDebugEvent($"Cancelled queued '{req.selectedGroup?.groupId}': {reason}");
            OnRequestCancelled?.Invoke(req, reason);
        }

        private int FindLowestPriorityIndex()
        {
            if (pendingRequests.Count == 0) return -1;
            int idx = 0;
            for (int i = 1; i < pendingRequests.Count; i++)
            {
                if (pendingRequests[i].priorityScore < pendingRequests[idx].priorityScore ||
                    (pendingRequests[i].priorityScore == pendingRequests[idx].priorityScore &&
                     pendingRequests[i].sequenceNumber < pendingRequests[idx].sequenceNumber))
                {
                    idx = i;
                }
            }
            return idx;
        }

        private bool IsDuplicatePendingOrActive(DialoguePlaybackRequest incoming, string groupKey)
        {
            bool SameSig(DialoguePlaybackRequest other)
            {
                if (other == null || other.isCancelled || other.isCompleted) return false;
                if (DialoguePlaybackHistory.GetGroupKey(other.selectedGroup) != groupKey) return false;
                if (other.context == null || incoming.context == null) return false;
                return other.context.eventType == incoming.context.eventType &&
                       other.context.activeSuspectId == incoming.context.activeSuspectId &&
                       other.context.clueAId == incoming.context.clueAId &&
                       other.context.clueBId == incoming.context.clueBId &&
                       other.context.deductionId == incoming.context.deductionId;
            }

            if (SameSig(ActiveRequest)) return true;
            for (int i = 0; i < pendingRequests.Count; i++)
            {
                if (SameSig(pendingRequests[i])) return true;
            }
            return false;
        }
    }
}
