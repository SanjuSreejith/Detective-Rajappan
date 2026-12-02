using System;
using System.Collections;
using System.Collections.Generic;
using InvestigationDesigner.Runtime;
using UnityEngine;

/// <summary>
/// Small non-invasive adapter that forwards selected Phase 7 & Phase 8 dialogue reactions
/// to the existing DetectiveGameManager toast UI and AudioSource without replacing
/// DialogueManager or interrupting story-critical conversations.
/// </summary>
public static class DialoguePlaybackAdapter
{
    public static bool IsStoryCriticalDialogueActive()
    {
        return DialogueManager.Instance != null && DialogueManager.Instance.IsInDialogueOrMindSpace;
    }

    public static bool Dispatch(
        DialogueReactionResult result,
        DetectiveGameManager boardManager,
        AudioSource reactionAudioSource,
        MonoBehaviour coroutineHost = null,
        Action<string> onDispatchedLine = null)
    {
        if (result == null || !result.hasReaction || result.suppressedByStoryDialogue)
            return false;

        if (IsStoryCriticalDialogueActive())
            return false;

        if (result.delaySeconds > 0f && coroutineHost != null && coroutineHost.isActiveAndEnabled)
        {
            coroutineHost.StartCoroutine(DelayedDispatch(result, boardManager, reactionAudioSource, onDispatchedLine));
            return true;
        }

        return ExecuteImmediate(result, boardManager, reactionAudioSource, onDispatchedLine);
    }

    public static bool DispatchSingleEntry(
        DialogueEntrySO entry,
        DetectiveGameManager boardManager,
        AudioSource reactionAudioSource,
        Action<string> onDispatchedLine = null,
        bool isIdleDialogue = false)
    {
        if (entry == null || IsStoryCriticalDialogueActive())
            return false;

        string speaker = string.IsNullOrEmpty(entry.speaker) ? "Detective Rajappan" : entry.speaker;
        string formatted = string.IsNullOrEmpty(speaker)
            ? entry.text
            : $"{speaker}: \"{entry.text}\"";

        float displayDuration = entry.optionalDurationSeconds > 0f ? entry.optionalDurationSeconds : 4f;
        if (!string.IsNullOrWhiteSpace(entry.text) && boardManager != null)
        {
            boardManager.ShowToast(formatted, displayDuration);
        }

        var resolvedAudio = InvestigationAudioSettingsService.ResolveDialogueAudio(
            InvestigationAudioSettingsService.ActiveSettings,
            entry.voiceClip,
            isIdleDialogue);
        if (resolvedAudio.shouldPlay && resolvedAudio.clip != null && reactionAudioSource != null)
        {
            reactionAudioSource.PlayOneShot(resolvedAudio.clip, resolvedAudio.volume);
        }

        onDispatchedLine?.Invoke(formatted);
        return true;
    }

    private static IEnumerator DelayedDispatch(
        DialogueReactionResult result,
        DetectiveGameManager boardManager,
        AudioSource reactionAudioSource,
        Action<string> onDispatchedLine)
    {
        yield return new WaitForSecondsRealtime(result.delaySeconds);
        ExecuteImmediate(result, boardManager, reactionAudioSource, onDispatchedLine);
    }

    private static bool ExecuteImmediate(
        DialogueReactionResult result,
        DetectiveGameManager boardManager,
        AudioSource reactionAudioSource,
        Action<string> onDispatchedLine)
    {
        if (result == null || IsStoryCriticalDialogueActive())
            return false;

        string formatted = string.IsNullOrEmpty(result.speaker)
            ? result.text
            : $"{result.speaker}: \"{result.text}\"";

        if (!string.IsNullOrWhiteSpace(result.text) && boardManager != null)
        {
            float duration = result.selectedEntry != null && result.selectedEntry.optionalDurationSeconds > 0f
                ? result.selectedEntry.optionalDurationSeconds
                : 6f;
            boardManager.ShowToast(formatted, duration);
        }

        bool isIdle = result.priorityLevel == DialoguePriorityLevel.Idle;
        var resolvedAudio = InvestigationAudioSettingsService.ResolveDialogueAudio(
            InvestigationAudioSettingsService.ActiveSettings,
            result.audioClip,
            isIdle);
        if (resolvedAudio.shouldPlay && resolvedAudio.clip != null && reactionAudioSource != null)
        {
            reactionAudioSource.PlayOneShot(resolvedAudio.clip, resolvedAudio.volume);
        }

        onDispatchedLine?.Invoke(formatted);
        return true;
    }
}

/// <summary>
/// Connects existing Detective Rajappan gameplay events (connection attempts, clue discovery,
/// suspect switching, board open/close, deduction completion, idle timer) to DialogueReactionCoordinator
/// and drives multi-line queued playback via DialoguePlaybackAdapter.
/// </summary>
public class DialogueReactionTrigger : MonoBehaviour
{
    public static DialogueReactionTrigger ActiveInstance { get; private set; }

    [Header("Optional Reaction Audio")]
    [SerializeField] private AudioSource reactionAudioSource;

    private DetectiveGameManager boardManager;
    private DialogueReactionCoordinator coordinator;
    private readonly List<string> dispatchLog = new List<string>();

    private bool isBoardOpen = true;
    private Coroutine activePlaybackCoroutine;
    private Coroutine idleSchedulerCoroutine;

    public DialogueReactionCoordinator Coordinator => EnsureCoordinator();
    public IReadOnlyList<string> DispatchLog => dispatchLog;

    private void Awake()
    {
        ActiveInstance = this;
        EnsureCoordinator();
    }

    private void OnEnable()
    {
        ActiveInstance = this;
        ClueManager.OnClueDiscovered += HandleGlobalClueDiscovered;
        Coordinator.PlaybackQueue.OnRequestCancelled += HandleRequestCancelled;
    }

    private void OnDisable()
    {
        ClueManager.OnClueDiscovered -= HandleGlobalClueDiscovered;
        if (coordinator != null)
            coordinator.PlaybackQueue.OnRequestCancelled -= HandleRequestCancelled;

        StopPlaybackCoroutine();
        StopIdleCoroutine();

        if (ActiveInstance == this)
            ActiveInstance = null;
    }

    public void Initialize(DetectiveGameManager manager, CaseDefinitionSO caseDef, AudioSource audioSrc = null)
    {
        boardManager = manager;
        if (audioSrc != null) reactionAudioSource = audioSrc;
        EnsureCoordinator().BindCase(caseDef);
    }

    private DialogueReactionCoordinator EnsureCoordinator()
    {
        if (coordinator == null)
        {
            coordinator = new DialogueReactionCoordinator(
                null,
                null,
                DialoguePlaybackAdapter.IsStoryCriticalDialogueActive);
        }
        return coordinator;
    }

    public DialogueReactionResult NotifyConnectionAttempt(
        bool isCorrect,
        string cardA,
        string cardB,
        int boardIndex,
        string suspectId,
        DeductionRuleSO completedDeduction = null,
        bool isNewlyCompletedDeduction = false,
        HashSet<string> solvedDeductions = null)
    {
        DialogueReactionResult res = EnsureCoordinator().HandleConnectionAttempt(
            isCorrect,
            isRemoval: false,
            suspectId: suspectId,
            boardIndex: boardIndex,
            cardAId: cardA,
            cardBId: cardB,
            completedDeduction: completedDeduction,
            isNewlyCompletedDeduction: isNewlyCompletedDeduction,
            discoveredClues: ClueManager.GetDiscoveredClues(),
            solvedDeductions: solvedDeductions);

        EnqueueOrDispatch(res);
        return res;
    }

    public DialogueReactionResult NotifyConnectionRemoved(int boardIndex, string suspectId, string cardA, string cardB)
    {
        EnsureCoordinator().IdleScheduler.NotifyInteraction(Time.unscaledTime);
        return EnsureCoordinator().HandleConnectionAttempt(
            isCorrect: false,
            isRemoval: true,
            suspectId: suspectId,
            boardIndex: boardIndex,
            cardAId: cardA,
            cardBId: cardB);
    }

    public DialogueReactionResult NotifyDeductionCompleted(
        string deductionId,
        int boardIndex,
        string suspectId,
        HashSet<string> solvedDeductions = null)
    {
        DialogueReactionResult res = EnsureCoordinator().HandleInvestigationEvent(
            DialogueTriggerType.NewDeductionDiscovery,
            suspectId,
            boardIndex,
            deductionId: deductionId,
            discoveredClues: ClueManager.GetDiscoveredClues(),
            solvedDeductions: solvedDeductions);

        EnqueueOrDispatch(res);
        return res;
    }

    public DialogueReactionResult NotifySuspectSwitched(string newSuspectId, int boardIndex)
    {
        DialogueReactionResult res = EnsureCoordinator().HandleInvestigationEvent(
            DialogueTriggerType.SuspectSwitch,
            newSuspectId,
            boardIndex,
            discoveredClues: ClueManager.GetDiscoveredClues());

        EnqueueOrDispatch(res);
        return res;
    }

    public DialogueReactionResult NotifySuspectUnlocked(string unlockedSuspectId, int boardIndex)
    {
        DialogueReactionResult res = EnsureCoordinator().HandleInvestigationEvent(
            DialogueTriggerType.SuspectUnlocked,
            unlockedSuspectId,
            boardIndex,
            discoveredClues: ClueManager.GetDiscoveredClues());

        EnqueueOrDispatch(res);
        return res;
    }

    public DialogueReactionResult NotifyBoardOpened(string activeSuspectId = "", int boardIndex = 0)
    {
        isBoardOpen = true;
        DialogueReactionResult res = EnsureCoordinator().HandleInvestigationEvent(
            DialogueTriggerType.BoardOpen,
            activeSuspectId,
            boardIndex,
            discoveredClues: ClueManager.GetDiscoveredClues());

        EnqueueOrDispatch(res);
        StartIdleCoroutineIfNeeded();
        return res;
    }

    public DialogueReactionResult NotifyBoardClosed(string activeSuspectId = "", int boardIndex = 0)
    {
        isBoardOpen = false;
        StopIdleCoroutine();

        DialogueReactionResult res = EnsureCoordinator().HandleInvestigationEvent(
            DialogueTriggerType.BoardClose,
            activeSuspectId,
            boardIndex,
            discoveredClues: ClueManager.GetDiscoveredClues());

        EnqueueOrDispatch(res);
        return res;
    }

    public void NotifyBoardInteraction()
    {
        EnsureCoordinator().IdleScheduler.NotifyInteraction(Time.unscaledTime);
    }

    public void NotifyCaseSwitched(CaseDefinitionSO caseDef)
    {
        EnsureCoordinator().BindCase(caseDef);
    }

    public void NotifyInvestigationRestarted()
    {
        EnsureCoordinator().ResetSession(clearPersisted: true);
    }

    private void HandleGlobalClueDiscovered(string clueId)
    {
        int boardIdx = boardManager != null ? boardManager.ActiveBoardIndex : 0;
        string suspId = boardManager != null ? boardManager.GetActiveSuspectId() : "";
        DialogueReactionResult res = EnsureCoordinator().HandleInvestigationEvent(
            DialogueTriggerType.NewClueDiscovery,
            suspId,
            boardIdx,
            clueId: clueId,
            discoveredClues: ClueManager.GetDiscoveredClues());

        EnqueueOrDispatch(res);
    }

    private void EnqueueOrDispatch(DialogueReactionResult res)
    {
        if (res == null || !res.hasReaction || res.suppressedByStoryDialogue)
            return;

        // In EditMode tests or inactive objects, dispatch synchronously for immediate verification.
        if (!Application.isPlaying || !gameObject.activeInHierarchy)
        {
            DialoguePlaybackAdapter.Dispatch(
                res,
                boardManager,
                reactionAudioSource,
                null,
                line => dispatchLog.Add(line));
            return;
        }

        var coord = EnsureCoordinator();
        if (coord.EnqueueReaction(coord.LastContext, res, out _))
        {
            PumpQueue();
        }
    }

    private void PumpQueue()
    {
        if (!Application.isPlaying || !gameObject.activeInHierarchy)
            return;

        var coord = EnsureCoordinator();
        string caseId = coord.ActiveCase != null ? coord.ActiveCase.caseId : "";
        string suspId = boardManager != null ? boardManager.GetActiveSuspectId() : "";
        bool storyActive = DialoguePlaybackAdapter.IsStoryCriticalDialogueActive();

        var next = coord.PlaybackQueue.TryStartNext(Time.unscaledTime, caseId, suspId, isBoardOpen, storyActive);
        if (next != null)
        {
            StopPlaybackCoroutine();
            activePlaybackCoroutine = StartCoroutine(RunMultiLineRequest(next));
        }
    }

    private IEnumerator RunMultiLineRequest(DialoguePlaybackRequest req)
    {
        var coord = EnsureCoordinator();
        if (req.initialDelaySeconds > 0f)
            yield return new WaitForSecondsRealtime(req.initialDelaySeconds);

        for (int i = 0; i < req.lines.Count; i++)
        {
            string caseId = coord.ActiveCase != null ? coord.ActiveCase.caseId : "";
            string suspId = boardManager != null ? boardManager.GetActiveSuspectId() : "";
            bool storyActive = DialoguePlaybackAdapter.IsStoryCriticalDialogueActive();

            if (!req.IsContextStillValid(caseId, suspId, isBoardOpen, storyActive, out string cancelReason))
            {
                coord.PlaybackHistory.LastCancellationReason = cancelReason;
                coord.PlaybackQueue.CancelAll(cancelReason);
                activePlaybackCoroutine = null;
                yield break;
            }

            DialogueEntrySO entry = req.lines[i];
            if (entry == null || !entry.enabled) continue;

            if (entry.delayBeforeSeconds > 0f)
                yield return new WaitForSecondsRealtime(entry.delayBeforeSeconds);

            if (!req.IsContextStillValid(caseId, boardManager != null ? boardManager.GetActiveSuspectId() : "", isBoardOpen, DialoguePlaybackAdapter.IsStoryCriticalDialogueActive(), out cancelReason))
            {
                coord.PlaybackHistory.LastCancellationReason = cancelReason;
                coord.PlaybackQueue.CancelAll(cancelReason);
                activePlaybackCoroutine = null;
                yield break;
            }

            req.currentLineIndex = i;
            bool isIdleReq = req.context != null && req.context.eventType == DialogueTriggerType.IdleInvestigation;
            DialoguePlaybackAdapter.DispatchSingleEntry(entry, boardManager, reactionAudioSource, line => dispatchLog.Add(line), isIdleReq);

            float duration = entry.optionalDurationSeconds > 0f ? entry.optionalDurationSeconds : 3f;
            float waitAfter = duration + entry.delayAfterSeconds + (i < req.lines.Count - 1 ? req.lineIntervalSeconds : 0f);
            if (waitAfter > 0f)
                yield return new WaitForSecondsRealtime(waitAfter);
        }

        coord.PlaybackQueue.MarkActiveCompleted();
        activePlaybackCoroutine = null;
        PumpQueue();
    }

    private void HandleRequestCancelled(DialoguePlaybackRequest req, string reason)
    {
        if (req != null && req == Coordinator.PlaybackQueue.ActiveRequest)
        {
            StopPlaybackCoroutine();
        }
    }

    private void StopPlaybackCoroutine()
    {
        if (activePlaybackCoroutine != null)
        {
            StopCoroutine(activePlaybackCoroutine);
            activePlaybackCoroutine = null;
        }
    }

    private void StartIdleCoroutineIfNeeded()
    {
        if (!Application.isPlaying || !gameObject.activeInHierarchy) return;
        if (idleSchedulerCoroutine == null && Coordinator.ActiveCase?.idleDialogueConfig?.enabled == true)
        {
            idleSchedulerCoroutine = StartCoroutine(IdleTickLoop());
        }
    }

    private void StopIdleCoroutine()
    {
        if (idleSchedulerCoroutine != null)
        {
            StopCoroutine(idleSchedulerCoroutine);
            idleSchedulerCoroutine = null;
        }
    }

    private IEnumerator IdleTickLoop()
    {
        var wait = new WaitForSecondsRealtime(1f);
        while (isBoardOpen)
        {
            yield return wait;
            bool isDragging = boardManager != null && boardManager.IsCardDragging;
            bool isConnecting = ConnectionManager.Instance != null && ConnectionManager.Instance.IsConnecting();
            string suspId = boardManager != null ? boardManager.GetActiveSuspectId() : "";
            int boardIdx = boardManager != null ? boardManager.ActiveBoardIndex : 0;

            var res = EnsureCoordinator().TickIdle(isDragging, isConnecting, suspId, boardIdx);
            if (res.hasReaction)
            {
                EnqueueOrDispatch(res);
            }
        }
        idleSchedulerCoroutine = null;
    }
}
