using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Pure runtime orchestrator wiring InvestigationEventManager, MistakeCounterService,
    /// and DialogueReactionManager together without depending on Assembly-CSharp UI/MonoBehaviours.
    /// </summary>
    public class DialogueReactionCoordinator
    {
        private readonly Func<double> timeProvider;

        public InvestigationEventManager EventManager { get; }
        public MistakeCounterService MistakeCounter { get; }
        public DialoguePlaybackHistory PlaybackHistory { get; }
        public DialogueArraySelector ArraySelector { get; }
        public DialogueReactionManager ReactionManager { get; }
        public DialoguePlaybackQueue PlaybackQueue { get; }
        public IdleDialogueScheduler IdleScheduler { get; }

        public CaseDefinitionSO ActiveCase { get; private set; }
        public DialogueReactionContext LastContext { get; private set; }
        public event Action<DialogueReactionContext, DialogueReactionResult> OnReactionSelected;

        private readonly Func<bool> isStoryDialogueActiveProvider;

        public DialogueReactionCoordinator(
            CaseDefinitionSO initialCase = null,
            Func<double> timeProvider = null,
            Func<bool> isStoryDialogueActiveProvider = null,
            int? rngSeed = null)
        {
            this.timeProvider = timeProvider ?? (() => (double)UnityEngine.Time.unscaledTime);
            EventManager = new InvestigationEventManager(this.timeProvider);
            MistakeCounter = new MistakeCounterService(initialCase?.mistakeConfig, initialCase?.caseId, this.timeProvider);
            PlaybackHistory = new DialoguePlaybackHistory();
            ArraySelector = new DialogueArraySelector(rngSeed);
            ReactionManager = new DialogueReactionManager(this.timeProvider, PlaybackHistory, ArraySelector);
            PlaybackQueue = new DialoguePlaybackQueue(PlaybackHistory, initialCase != null ? initialCase.maxReactionQueueCapacity : 8);
            IdleScheduler = new IdleDialogueScheduler();
            this.isStoryDialogueActiveProvider = isStoryDialogueActiveProvider ?? (() => false);

            BindCase(initialCase);
        }

        public void BindCase(CaseDefinitionSO caseDef)
        {
            bool caseChanged = ActiveCase != caseDef;
            ActiveCase = caseDef;
            string caseId = caseDef != null ? caseDef.caseId : "legacy_default";
            MistakeTrackingConfig cfg = caseDef != null && caseDef.mistakeConfig != null
                ? caseDef.mistakeConfig
                : new MistakeTrackingConfig();

            EventManager.SetDuplicateSuppressionWindow(cfg.duplicateEventSuppressionSeconds);
            PlaybackQueue.MaxCapacity = caseDef != null ? Math.Max(1, caseDef.maxReactionQueueCapacity) : 8;
            IdleScheduler.Configure(caseDef != null ? caseDef.idleDialogueConfig : new IdleDialogueConfig());

            if (caseChanged)
            {
                MistakeCounter.OnCaseSwitched(caseId, cfg);
                PlaybackQueue.OnCaseSwitched(caseId);
            }
            else
            {
                MistakeCounter.Configure(caseId, cfg);
            }
        }

        public DialogueReactionResult HandleConnectionAttempt(
            bool isCorrect,
            bool isRemoval,
            string suspectId,
            int boardIndex,
            string cardAId,
            string cardBId,
            DeductionRuleSO completedDeduction = null,
            bool isNewlyCompletedDeduction = false,
            HashSet<string> discoveredClues = null,
            HashSet<string> solvedDeductions = null)
        {
            IdleScheduler.NotifyInteraction(timeProvider());

            if (isRemoval)
            {
                // Removing a connection NEVER increments mistakes.
                return DialogueReactionResult.None("ConnectionRemoved_NoMistake");
            }

            if (isCorrect)
            {
                DialogueTriggerType eventType = isNewlyCompletedDeduction && completedDeduction != null
                    ? DialogueTriggerType.NewDeductionDiscovery
                    : DialogueTriggerType.CorrectConnection;

                var ctx = CreateBaseContext(eventType, suspectId, boardIndex, discoveredClues, solvedDeductions);
                ctx.clueAId = cardAId ?? "";
                ctx.clueBId = cardBId ?? "";
                ctx.deductionId = completedDeduction != null ? completedDeduction.deductionId : "";
                ctx.preferredDialogueGroupId = (completedDeduction != null && completedDeduction.enableCorrectDialogue)
                    ? completedDeduction.optionalDialogueGroupId
                    : "";

                if (ActiveCase != null && !ActiveCase.enableCorrectDialogueGlobally)
                    return DialogueReactionResult.None("CorrectDialogueDisabledGlobally");

                if (completedDeduction != null && !completedDeduction.enableCorrectDialogue)
                    return DialogueReactionResult.None("CorrectDialogueDisabledOnRule");

                return PublishAndSelect(ctx);
            }

            // Incorrect connection attempt -> record through MistakeCounterService
            MistakeRecordOutcome outcome = MistakeCounter.RecordConnectionAttempt(
                isCorrect: false,
                isRemoval: false,
                suspectId: suspectId,
                boardIndex: boardIndex,
                cardAId: cardAId,
                cardBId: cardBId);

            DialogueTriggerType mistakeEventType = DialogueTriggerType.IncorrectConnection;
            if (outcome.thresholdTriggered && outcome.reachedThreshold != null)
            {
                mistakeEventType = outcome.reachedThreshold.thresholdEventType;
            }
            else if (outcome.isSamePairRepeat)
            {
                mistakeEventType = DialogueTriggerType.RepeatedSamePair;
            }

            var mistakeCtx = CreateBaseContext(mistakeEventType, suspectId, boardIndex, discoveredClues, solvedDeductions);
            mistakeCtx.clueAId = cardAId ?? "";
            mistakeCtx.clueBId = cardBId ?? "";
            mistakeCtx.isRepeatedAttempt = outcome.isSamePairRepeat || outcome.activeScopeCount > 1;
            mistakeCtx.isSamePairRepeat = outcome.isSamePairRepeat;
            mistakeCtx.mistakeCount = outcome.activeScopeCount;
            mistakeCtx.globalMistakeCount = outcome.globalCount;
            mistakeCtx.suspectMistakeCount = outcome.suspectCount;
            mistakeCtx.boardMistakeCount = outcome.boardCount;
            mistakeCtx.reachedThreshold = outcome.thresholdTriggered ? outcome.reachedThreshold : null;

            return PublishAndSelect(mistakeCtx);
        }

        public DialogueReactionResult HandleInvestigationEvent(
            DialogueTriggerType eventType,
            string suspectId,
            int boardIndex,
            string clueId = "",
            string deductionId = "",
            string stageId = "",
            HashSet<string> discoveredClues = null,
            HashSet<string> solvedDeductions = null)
        {
            if (eventType == DialogueTriggerType.SuspectSwitch)
            {
                MistakeCounter.OnSuspectSwitched(suspectId, boardIndex);
                PlaybackQueue.OnSuspectSwitched(suspectId);
                PlaybackHistory.OnSuspectSwitched(suspectId);
                IdleScheduler.NotifyInteraction(timeProvider());
            }
            else if (eventType == DialogueTriggerType.BoardOpen)
            {
                MistakeCounter.OnBoardReopened();
                IdleScheduler.OnBoardOpened(timeProvider());
            }
            else if (eventType == DialogueTriggerType.BoardClose)
            {
                PlaybackQueue.OnBoardClosed();
                PlaybackHistory.OnBoardSessionClosed();
                IdleScheduler.OnBoardClosed();
            }
            else
            {
                IdleScheduler.NotifyInteraction(timeProvider());
            }

            var ctx = CreateBaseContext(eventType, suspectId, boardIndex, discoveredClues, solvedDeductions);
            ctx.clueAId = clueId ?? "";
            ctx.deductionId = deductionId ?? "";
            ctx.currentStageId = stageId ?? "";
            ctx.mistakeCount = MistakeCounter.GetEffectiveMistakeCount(suspectId, boardIndex);
            ctx.globalMistakeCount = MistakeCounter.GlobalMistakeCount;
            ctx.suspectMistakeCount = MistakeCounter.GetSuspectMistakeCount(suspectId);
            ctx.boardMistakeCount = MistakeCounter.GetBoardMistakeCount(boardIndex);

            return PublishAndSelect(ctx);
        }

        public void ResetSession(bool clearPersisted = false)
        {
            MistakeCounter.ResetSession(clearPersisted);
            EventManager.Reset();
            PlaybackQueue.CancelAll("SESSION_RESET");
            PlaybackHistory.ResetAll();
            IdleScheduler.ResetSession(timeProvider());
        }

        public bool EnqueueReaction(DialogueReactionContext ctx, DialogueReactionResult result, out string statusReason)
        {
            if (result == null || !result.hasReaction)
            {
                statusReason = "NO_REACTION";
                return false;
            }
            var req = result.CreatePlaybackRequest(ctx);
            return PlaybackQueue.Enqueue(req, isStoryDialogueActiveProvider(), timeProvider(), out statusReason);
        }

        public DialogueReactionResult TickIdle(bool isDragging, bool isConnecting, string activeSuspectId, int boardIndex)
        {
            double now = timeProvider();
            bool storyActive = isStoryDialogueActiveProvider();
            bool queueBusy = PlaybackQueue.State == DialoguePlaybackState.Playing || PlaybackQueue.PendingRequests.Count > 0;

            if (!IdleScheduler.TryEvaluateIdleTrigger(now, isDragging, isConnecting, storyActive, queueBusy, activeSuspectId, out string targetGroupId))
                return DialogueReactionResult.None("IdleNotReady");

            var ctx = CreateBaseContext(DialogueTriggerType.IdleInvestigation, activeSuspectId, boardIndex, null, null);
            ctx.preferredDialogueGroupId = targetGroupId;
            return PublishAndSelect(ctx);
        }

        private DialogueReactionContext CreateBaseContext(
            DialogueTriggerType eventType,
            string suspectId,
            int boardIndex,
            HashSet<string> discoveredClues,
            HashSet<string> solvedDeductions)
        {
            return new DialogueReactionContext
            {
                eventType = eventType,
                caseId = ActiveCase != null ? ActiveCase.caseId : "legacy_default",
                activeSuspectId = suspectId ?? "",
                boardIndex = boardIndex,
                isStoryCriticalDialogueActive = isStoryDialogueActiveProvider(),
                discoveredClueIds = discoveredClues,
                solvedDeductionIds = solvedDeductions,
                mistakeCount = MistakeCounter.GetEffectiveMistakeCount(suspectId, boardIndex),
                globalMistakeCount = MistakeCounter.GlobalMistakeCount,
                suspectMistakeCount = MistakeCounter.GetSuspectMistakeCount(suspectId),
                boardMistakeCount = MistakeCounter.GetBoardMistakeCount(boardIndex)
            };
        }

        private DialogueReactionResult PublishAndSelect(DialogueReactionContext ctx)
        {
            LastContext = ctx;
            if (!EventManager.Publish(ctx))
                return DialogueReactionResult.None("DuplicateEventSuppressed");

            IReadOnlyList<DialogueGroupSO> groups = ActiveCase != null ? ActiveCase.dialogueGroups : null;
            DialogueReactionResult result = ReactionManager.SelectReaction(groups, ctx, commitCooldown: true);
            OnReactionSelected?.Invoke(ctx, result);
            return result;
        }
    }
}
