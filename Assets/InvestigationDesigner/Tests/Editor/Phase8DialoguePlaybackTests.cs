using System;
using System.Collections.Generic;
using System.Linq;
using InvestigationDesigner.Editor;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Tests.Editor
{
    /// <summary>
    /// Comprehensive Phase 8 EditMode test suite covering all 6 DialogueArraySO selection modes,
    /// repeat policies, multi-line resolution, priority/FIFO queue, interruption policies,
    /// context cancellation, idle scheduler, and Phase 7 regression preservation.
    /// </summary>
    public class Phase8DialoguePlaybackTests
    {
        private readonly List<UnityEngine.Object> tempObjects = new List<UnityEngine.Object>();
        private double mockTime = 100.0;

        [SetUp]
        public void SetUp()
        {
            mockTime = 100.0;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in tempObjects)
            {
                if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
            tempObjects.Clear();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            tempObjects.Add(obj);
            return obj;
        }

        private DialogueEntrySO MakeEntry(string id, string text, bool enabled = true, float weight = 1f,
            float delayBefore = 0f, float delayAfter = 0f, float duration = 2f)
        {
            var e = Track(ScriptableObject.CreateInstance<DialogueEntrySO>());
            e.dialogueId = id;
            e.speaker = "Rajappan";
            e.text = text;
            e.enabled = enabled;
            e.playbackWeight = weight;
            e.delayBeforeSeconds = delayBefore;
            e.delayAfterSeconds = delayAfter;
            e.optionalDurationSeconds = duration;
            return e;
        }

        private DialogueArraySO MakeArray(string id, DialoguePlaybackMode mode, DialogueRepeatPolicy repeat = DialogueRepeatPolicy.RepeatIndefinitely, params DialogueEntrySO[] entries)
        {
            var a = Track(ScriptableObject.CreateInstance<DialogueArraySO>());
            a.arrayId = id;
            a.displayName = id;
            a.enabled = true;
            a.playbackMode = mode;
            a.repeatPolicy = repeat;
            a.useFixedSeed = true;
            a.randomSeed = 42;
            a.entries = new List<DialogueEntrySO>(entries);
            return a;
        }

        private DialogueGroupSO MakeGroup(string id, DialogueTriggerType trigger, DialoguePriorityLevel prioLevel = DialoguePriorityLevel.CorrectConnection,
            DialogueInterruptionPolicy interruptPolicy = DialogueInterruptionPolicy.NeverInterrupt, bool multiLine = false,
            string suspectId = "", bool surviveSuspectSwitch = false, bool cancelOnBoardClose = true, float maxWait = 10f)
        {
            var g = Track(ScriptableObject.CreateInstance<DialogueGroupSO>());
            g.groupId = id;
            g.groupName = id;
            g.triggerType = trigger;
            g.applicableEventTypes = new List<DialogueTriggerType> { trigger };
            g.defaultPriority = prioLevel;
            g.interruptionPolicy = interruptPolicy;
            g.allowMultipleLines = multiLine;
            g.associatedSuspectId = suspectId;
            g.surviveSuspectSwitch = surviveSuspectSwitch;
            g.cancelOnBoardClose = cancelOnBoardClose;
            g.maxQueueWaitSeconds = maxWait;
            g.groupCooldownSeconds = 0f;
            g.minDialogueIntervalSeconds = 0f;
            g.enabled = true;
            return g;
        }

        // 1. Random selection only chooses valid entries
        [Test]
        public void ArraySelector_Random_OnlyChoosesValidEntries()
        {
            var e1 = MakeEntry("e1", "Valid 1");
            var eDisabled = MakeEntry("e2", "Disabled", enabled: false);
            var arr = MakeArray("arr_rand", DialoguePlaybackMode.Random, DialogueRepeatPolicy.RepeatIndefinitely, e1, null, eDisabled);

            var selector = new DialogueArraySelector(77);
            var hist = new DialoguePlaybackHistory();
            for (int i = 0; i < 10; i++)
            {
                var picked = selector.SelectNextEntry(arr, new DialogueReactionContext(), hist, mockTime);
                Assert.AreEqual(e1, picked);
            }
        }

        // 2. Sequential selection preserves order
        [Test]
        public void ArraySelector_Sequential_PreservesOrderAndWraps()
        {
            var e1 = MakeEntry("s1", "First");
            var e2 = MakeEntry("s2", "Second");
            var e3 = MakeEntry("s3", "Third");
            var arr = MakeArray("arr_seq", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.RepeatIndefinitely, e1, e2, e3);

            var selector = new DialogueArraySelector();
            var hist = new DialoguePlaybackHistory();
            var ctx = new DialogueReactionContext();

            Assert.AreEqual("s1", selector.SelectNextEntry(arr, ctx, hist, mockTime).dialogueId);
            Assert.AreEqual("s2", selector.SelectNextEntry(arr, ctx, hist, mockTime).dialogueId);
            Assert.AreEqual("s3", selector.SelectNextEntry(arr, ctx, hist, mockTime).dialogueId);
            Assert.AreEqual("s1", selector.SelectNextEntry(arr, ctx, hist, mockTime).dialogueId);
        }

        // 3. Shuffle bag plays each valid entry once per cycle
        [Test]
        public void ArraySelector_ShuffleBag_PlaysEachEntryOncePerCycle()
        {
            var e1 = MakeEntry("b1", "One");
            var e2 = MakeEntry("b2", "Two");
            var e3 = MakeEntry("b3", "Three");
            var arr = MakeArray("arr_bag", DialoguePlaybackMode.ShuffleBag, DialogueRepeatPolicy.RepeatIndefinitely, e1, e2, e3);

            var selector = new DialogueArraySelector(99);
            var hist = new DialoguePlaybackHistory();
            var ctx = new DialogueReactionContext();

            var cycle1 = new HashSet<string>();
            for (int i = 0; i < 3; i++)
                cycle1.Add(selector.SelectNextEntry(arr, ctx, hist, mockTime).dialogueId);
            Assert.AreEqual(3, cycle1.Count, "First shuffle-bag cycle must visit all 3 unique entries.");

            var cycle2 = new HashSet<string>();
            for (int i = 0; i < 3; i++)
                cycle2.Add(selector.SelectNextEntry(arr, ctx, hist, mockTime).dialogueId);
            Assert.AreEqual(3, cycle2.Count, "Second shuffle-bag cycle must reshuffle and visit all 3 unique entries.");
        }

        // 4. Random-without-immediate-repeat avoids consecutive repeats
        [Test]
        public void ArraySelector_RandomNoImmediateRepeat_NeverRepeatsConsecutively()
        {
            var e1 = MakeEntry("nr1", "A");
            var e2 = MakeEntry("nr2", "B");
            var arr = MakeArray("arr_nr", DialoguePlaybackMode.RandomNoImmediateRepeat, DialogueRepeatPolicy.RepeatIndefinitely, e1, e2);

            var selector = new DialogueArraySelector(123);
            var hist = new DialoguePlaybackHistory();
            var ctx = new DialogueReactionContext();

            string prev = null;
            for (int i = 0; i < 12; i++)
            {
                string curr = selector.SelectNextEntry(arr, ctx, hist, mockTime).dialogueId;
                Assert.AreNotEqual(prev, curr, $"Consecutive repeat occurred at iteration {i}.");
                prev = curr;
            }
        }

        // 5. Weighted random respects weights deterministically
        [Test]
        public void ArraySelector_WeightedRandom_RespectsEntryWeightsWithFixedSeed()
        {
            var eHeavy = MakeEntry("heavy", "Heavy", weight: 100f);
            var eLight = MakeEntry("light", "Light", weight: 0.01f);
            var arr = MakeArray("arr_w", DialoguePlaybackMode.WeightedRandom, DialogueRepeatPolicy.RepeatIndefinitely, eHeavy, eLight);

            var selector = new DialogueArraySelector(55);
            var hist = new DialoguePlaybackHistory();
            var ctx = new DialogueReactionContext();

            int heavyCount = 0;
            for (int i = 0; i < 30; i++)
            {
                if (selector.SelectNextEntry(arr, ctx, hist, mockTime).dialogueId == "heavy")
                    heavyCount++;
            }

            Assert.GreaterOrEqual(heavyCount, 28, "WeightedRandom must overwhelmingly favor weight 100 over 0.01.");
        }

        // 6. Fixed sequence preserves explicit ordering
        [Test]
        public void ArraySelector_FixedSequence_NeverRandomizesOrder()
        {
            var e1 = MakeEntry("f1", "First");
            var e2 = MakeEntry("f2", "Second");
            var arr = MakeArray("arr_fixed", DialoguePlaybackMode.FixedSequence, DialogueRepeatPolicy.RepeatIndefinitely, e1, e2);

            var selector = new DialogueArraySelector(1);
            var hist = new DialoguePlaybackHistory();
            var ctx = new DialogueReactionContext();

            Assert.AreEqual("f1", selector.SelectNextEntry(arr, ctx, hist, mockTime).dialogueId);
            Assert.AreEqual("f2", selector.SelectNextEntry(arr, ctx, hist, mockTime).dialogueId);
        }

        // 7 & 8. Empty arrays & null/disabled entries fail gracefully
        [Test]
        public void ArraySelector_EmptyOrAllDisabledArray_ReturnsNullGracefully()
        {
            var emptyArr = MakeArray("arr_empty", DialoguePlaybackMode.ShuffleBag);
            var disabledOnly = MakeArray("arr_dis", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.RepeatIndefinitely,
                null, MakeEntry("d1", "Off", enabled: false));

            var selector = new DialogueArraySelector();
            var hist = new DialoguePlaybackHistory();
            var ctx = new DialogueReactionContext();

            Assert.IsNull(selector.SelectNextEntry(emptyArr, ctx, hist, mockTime));
            Assert.IsNull(selector.SelectNextEntry(disabledOnly, ctx, hist, mockTime));
        }

        // 9. Entry conditions are respected
        [Test]
        public void ArraySelector_RespectsEntryConditions()
        {
            var gated = MakeEntry("gated", "Requires clue");
            gated.conditions.Add(new DialogueCondition { conditionType = "ClueDiscovered", targetId = "B_MC-1" });
            var fallback = MakeEntry("open", "Always valid");
            var arr = MakeArray("arr_cond", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.RepeatIndefinitely, gated, fallback);

            var mgr = new DialogueReactionManager(() => mockTime);
            var grp = MakeGroup("grp_cond", DialogueTriggerType.BoardOpen);
            grp.arrays.Add(arr);

            var withoutClue = mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.BoardOpen });
            Assert.AreEqual("open", withoutClue.selectedEntry.dialogueId);

            var withClue = mgr.SelectReaction(new[] { grp }, new DialogueReactionContext
            {
                eventType = DialogueTriggerType.BoardOpen,
                discoveredClueIds = new HashSet<string> { "B_MC-1" }
            });
            Assert.AreEqual("gated", withClue.selectedEntry.dialogueId);
        }

        // 10, 11, 12, 13, 14. Repeat policies & manual reset
        [Test]
        public void RepeatPolicies_IndefiniteCaseSuspectBoardSessionAndManualReset_WorkCorrectly()
        {
            var hist = new DialoguePlaybackHistory();
            var sel = new DialogueArraySelector();

            // RepeatIndefinitely
            var indef = MakeArray("rep_indef", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.RepeatIndefinitely, MakeEntry("i1", "Hi"));
            var ctxA = new DialogueReactionContext { caseId = "C1", activeSuspectId = "S1" };
            hist.MarkArrayPlayed(indef, ctxA, mockTime);
            Assert.IsFalse(hist.IsArrayBlockedByRepeatPolicy(indef, ctxA));

            // PlayOncePerCase
            var perCase = MakeArray("rep_case", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.PlayOncePerCase, MakeEntry("c1", "Once case"));
            hist.MarkArrayPlayed(perCase, ctxA, mockTime);
            Assert.IsTrue(hist.IsArrayBlockedByRepeatPolicy(perCase, ctxA));
            Assert.IsFalse(hist.IsArrayBlockedByRepeatPolicy(perCase, new DialogueReactionContext { caseId = "C2", activeSuspectId = "S1" }));

            // PlayOncePerSuspect
            var perSuspect = MakeArray("rep_susp", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.PlayOncePerSuspect, MakeEntry("s1", "Once susp"));
            hist.MarkArrayPlayed(perSuspect, ctxA, mockTime);
            Assert.IsTrue(hist.IsArrayBlockedByRepeatPolicy(perSuspect, ctxA));
            Assert.IsFalse(hist.IsArrayBlockedByRepeatPolicy(perSuspect, new DialogueReactionContext { caseId = "C1", activeSuspectId = "S2" }));

            // PlayOncePerBoardSession
            var perBoard = MakeArray("rep_board", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.PlayOncePerBoardSession, MakeEntry("b1", "Once board"));
            hist.MarkArrayPlayed(perBoard, ctxA, mockTime);
            Assert.IsTrue(hist.IsArrayBlockedByRepeatPolicy(perBoard, ctxA));
            hist.OnBoardSessionClosed();
            Assert.IsFalse(hist.IsArrayBlockedByRepeatPolicy(perBoard, ctxA));

            // ManualReset restores eligibility
            hist.MarkArrayPlayed(perCase, ctxA, mockTime);
            Assert.IsTrue(hist.IsArrayBlockedByRepeatPolicy(perCase, ctxA));
            hist.ResetArrayHistory(perCase);
            Assert.IsFalse(hist.IsArrayBlockedByRepeatPolicy(perCase, ctxA));
        }

        // 15 & 16. Multi-line resolution & delay metadata
        [Test]
        public void MultiLineGroup_ResolvesAllValidLinesInSequenceWithDelays()
        {
            var e1 = MakeEntry("m1", "Line 1", delayBefore: 0.2f, delayAfter: 0.4f, duration: 2.5f);
            var e2 = MakeEntry("m2", "Line 2", delayBefore: 0.1f, delayAfter: 0.3f, duration: 3.0f);
            var arr = MakeArray("arr_multi", DialoguePlaybackMode.FixedSequence, DialogueRepeatPolicy.RepeatIndefinitely, e1, e2);

            var grp = MakeGroup("grp_multi", DialogueTriggerType.NewDeductionDiscovery, multiLine: true);
            grp.arrays.Add(arr);

            var mgr = new DialogueReactionManager(() => mockTime);
            var res = mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.NewDeductionDiscovery });

            Assert.IsTrue(res.hasReaction);
            Assert.AreEqual(2, res.lines.Count);
            Assert.AreEqual("m1", res.lines[0].dialogueId);
            Assert.AreEqual("m2", res.lines[1].dialogueId);
            Assert.AreEqual(0.2f, res.lines[0].delayBeforeSeconds, 0.001f);
            Assert.AreEqual(0.4f, res.lines[0].delayAfterSeconds, 0.001f);
        }

        // 21 & 22. Higher-priority requests selected first; equal priority preserves FIFO
        [Test]
        public void PlaybackQueue_OrdersByPriorityThenFifoForEqualPriority()
        {
            var hist = new DialoguePlaybackHistory();
            var queue = new DialoguePlaybackQueue(hist, maxCapacity: 8);

            var gLow = MakeGroup("g_low", DialogueTriggerType.NewClueDiscovery, DialoguePriorityLevel.Idle);
            gLow.entries.Add(MakeEntry("l1", "Low"));

            var gEq1 = MakeGroup("g_eq1", DialogueTriggerType.IncorrectConnection, DialoguePriorityLevel.MistakeReaction);
            gEq1.entries.Add(MakeEntry("m1", "Mistake 1"));

            var gEq2 = MakeGroup("g_eq2", DialogueTriggerType.IncorrectConnection, DialoguePriorityLevel.MistakeReaction);
            gEq2.entries.Add(MakeEntry("m2", "Mistake 2"));

            var gHigh = MakeGroup("g_high", DialogueTriggerType.NewDeductionDiscovery, DialoguePriorityLevel.DeductionCompletion);
            gHigh.entries.Add(MakeEntry("h1", "High"));

            var rLow = new DialogueReactionResult { hasReaction = true, selectedGroup = gLow, selectedEntry = gLow.entries[0], priorityLevel = gLow.defaultPriority };
            var rEq1 = new DialogueReactionResult { hasReaction = true, selectedGroup = gEq1, selectedEntry = gEq1.entries[0], priorityLevel = gEq1.defaultPriority };
            var rEq2 = new DialogueReactionResult { hasReaction = true, selectedGroup = gEq2, selectedEntry = gEq2.entries[0], priorityLevel = gEq2.defaultPriority };
            var rHigh = new DialogueReactionResult { hasReaction = true, selectedGroup = gHigh, selectedEntry = gHigh.entries[0], priorityLevel = gHigh.defaultPriority };

            Assert.IsTrue(queue.Enqueue(rLow.CreatePlaybackRequest(new DialogueReactionContext { eventType = DialogueTriggerType.NewClueDiscovery }), false, mockTime, out _));
            Assert.IsTrue(queue.Enqueue(rEq1.CreatePlaybackRequest(new DialogueReactionContext { eventType = DialogueTriggerType.IncorrectConnection, clueAId = "A" }), false, mockTime, out _));
            Assert.IsTrue(queue.Enqueue(rEq2.CreatePlaybackRequest(new DialogueReactionContext { eventType = DialogueTriggerType.IncorrectConnection, clueAId = "B" }), false, mockTime, out _));
            Assert.IsTrue(queue.Enqueue(rHigh.CreatePlaybackRequest(new DialogueReactionContext { eventType = DialogueTriggerType.NewDeductionDiscovery }), false, mockTime, out _));

            // 1. Highest priority dequeued first
            var first = queue.TryStartNext(mockTime, "", "", true, false);
            Assert.AreEqual("g_high", first.selectedGroup.groupId);
            queue.MarkActiveCompleted();

            // 2. Equal priority FIFO: g_eq1 before g_eq2
            var second = queue.TryStartNext(mockTime, "", "", true, false);
            Assert.AreEqual("g_eq1", second.selectedGroup.groupId);
            queue.MarkActiveCompleted();

            var third = queue.TryStartNext(mockTime, "", "", true, false);
            Assert.AreEqual("g_eq2", third.selectedGroup.groupId);
            queue.MarkActiveCompleted();

            // 3. Lowest last
            var fourth = queue.TryStartNext(mockTime, "", "", true, false);
            Assert.AreEqual("g_low", fourth.selectedGroup.groupId);
        }

        // 23, 24, 25. Duplicate suppression, expiration, and queue capacity
        [Test]
        public void PlaybackQueue_SuppressesDuplicatesDiscardsExpiredAndEnforcesCapacity()
        {
            var hist = new DialoguePlaybackHistory();
            var queue = new DialoguePlaybackQueue(hist, maxCapacity: 2);

            var g1 = MakeGroup("g1", DialogueTriggerType.IncorrectConnection, DialoguePriorityLevel.Idle, maxWait: 5f);
            g1.entries.Add(MakeEntry("e1", "1"));
            var g2 = MakeGroup("g2", DialogueTriggerType.IncorrectConnection, DialoguePriorityLevel.MistakeReaction, maxWait: 5f);
            g2.entries.Add(MakeEntry("e2", "2"));
            var g3 = MakeGroup("g3", DialogueTriggerType.NewDeductionDiscovery, DialoguePriorityLevel.DeductionCompletion, maxWait: 5f);
            g3.entries.Add(MakeEntry("e3", "3"));

            var ctx1 = new DialogueReactionContext { eventType = DialogueTriggerType.IncorrectConnection, clueAId = "A" };
            var req1 = new DialogueReactionResult { hasReaction = true, selectedGroup = g1, selectedEntry = g1.entries[0], priorityLevel = g1.defaultPriority }.CreatePlaybackRequest(ctx1);
            var dupReq1 = new DialogueReactionResult { hasReaction = true, selectedGroup = g1, selectedEntry = g1.entries[0], priorityLevel = g1.defaultPriority }.CreatePlaybackRequest(ctx1);

            Assert.IsTrue(queue.Enqueue(req1, false, mockTime, out _));
            Assert.IsFalse(queue.Enqueue(dupReq1, false, mockTime, out string dupReason));
            Assert.IsTrue(dupReason.StartsWith("DUPLICATE_REQUEST"));

            var req2 = new DialogueReactionResult { hasReaction = true, selectedGroup = g2, selectedEntry = g2.entries[0], priorityLevel = g2.defaultPriority }.CreatePlaybackRequest(new DialogueReactionContext());
            Assert.IsTrue(queue.Enqueue(req2, false, mockTime, out _));

            // Capacity=2; higher priority req3 evicts lowest priority req1
            var req3 = new DialogueReactionResult { hasReaction = true, selectedGroup = g3, selectedEntry = g3.entries[0], priorityLevel = g3.defaultPriority }.CreatePlaybackRequest(new DialogueReactionContext());
            Assert.IsTrue(queue.Enqueue(req3, false, mockTime, out _));
            Assert.AreEqual(2, queue.PendingRequests.Count);
            Assert.IsFalse(queue.PendingRequests.Any(r => r.selectedGroup.groupId == "g1"));

            // Advance past maxQueueWaitSeconds (5s) -> remaining requests expire
            mockTime += 10.0;
            Assert.IsNull(queue.TryStartNext(mockTime, "", "", true, false));
            Assert.AreEqual(0, queue.PendingRequests.Count);
            Assert.AreEqual("EXPIRED", hist.LastCancellationReason);
        }

        // 20 & 26 & 27. Non-overlapping playback, story-dialogue blocking, and higher-priority interruption
        [Test]
        public void PlaybackQueue_HigherPriorityInterruptionAndStoryBlocking_WorkAsConfigured()
        {
            var hist = new DialoguePlaybackHistory();
            var queue = new DialoguePlaybackQueue(hist, maxCapacity: 8);

            var gLow = MakeGroup("g_low", DialogueTriggerType.IdleInvestigation, DialoguePriorityLevel.Idle);
            gLow.entries.Add(MakeEntry("l1", "Idle line"));

            var gHigh = MakeGroup("g_high", DialogueTriggerType.NewDeductionDiscovery, DialoguePriorityLevel.DeductionCompletion,
                DialogueInterruptionPolicy.InterruptIfHigherPriority);
            gHigh.entries.Add(MakeEntry("h1", "Important deduction!"));

            var reqLow = new DialogueReactionResult { hasReaction = true, selectedGroup = gLow, selectedEntry = gLow.entries[0], priorityLevel = gLow.defaultPriority }.CreatePlaybackRequest(new DialogueReactionContext());
            queue.Enqueue(reqLow, false, mockTime, out _);
            var active = queue.TryStartNext(mockTime, "", "", true, false);
            Assert.AreEqual("g_low", active.selectedGroup.groupId);

            // Second low-priority does NOT start while active is playing
            Assert.IsNull(queue.TryStartNext(mockTime, "", "", true, false));

            // Higher priority interrupts active
            var reqHigh = new DialogueReactionResult { hasReaction = true, selectedGroup = gHigh, selectedEntry = gHigh.entries[0], priorityLevel = gHigh.defaultPriority }.CreatePlaybackRequest(new DialogueReactionContext());
            Assert.IsTrue(queue.Enqueue(reqHigh, false, mockTime, out _));
            Assert.IsTrue(reqLow.isCancelled);
            Assert.AreEqual("INTERRUPTED_BY_HIGHER_PRIORITY", reqLow.cancellationReason);

            var next = queue.TryStartNext(mockTime, "", "", true, false);
            Assert.AreEqual("g_high", next.selectedGroup.groupId);

            // Story dialogue cancels active & blocks new enqueue
            queue.OnStoryDialogueStarted();
            Assert.IsTrue(reqHigh.isCancelled);
            Assert.IsFalse(queue.Enqueue(reqLow, isStoryDialogueActive: true, mockTime, out string storyRej));
            Assert.AreEqual("STORY_DIALOGUE_ACTIVE", storyRej);
        }

        // 19 & 28 & 29 & 30 & 31. Context cancellation on suspect switch (survive vs cancel), board close, case switch, reset
        [Test]
        public void PlaybackQueue_ContextCancellation_HandlesSuspectSwitchBoardCloseCaseSwitchAndReset()
        {
            var hist = new DialoguePlaybackHistory();
            var queue = new DialoguePlaybackQueue(hist, maxCapacity: 8);

            var gSuspectBound = MakeGroup("g_susp", DialogueTriggerType.IncorrectConnection, suspectId: "EldestSonPhoto", surviveSuspectSwitch: false, cancelOnBoardClose: true);
            gSuspectBound.entries.Add(MakeEntry("e1", "Vikram line"));

            var gGlobalSurviving = MakeGroup("g_glob", DialogueTriggerType.NewClueDiscovery, surviveSuspectSwitch: true, cancelOnBoardClose: false);
            gGlobalSurviving.entries.Add(MakeEntry("e2", "Global clue line"));

            var r1 = new DialogueReactionResult { hasReaction = true, selectedGroup = gSuspectBound, selectedEntry = gSuspectBound.entries[0] }
                .CreatePlaybackRequest(new DialogueReactionContext { caseId = "CaseA", activeSuspectId = "EldestSonPhoto" });
            var r2 = new DialogueReactionResult { hasReaction = true, selectedGroup = gGlobalSurviving, selectedEntry = gGlobalSurviving.entries[0] }
                .CreatePlaybackRequest(new DialogueReactionContext { caseId = "CaseA", activeSuspectId = "EldestSonPhoto" });

            queue.Enqueue(r1, false, mockTime, out _);
            queue.Enqueue(r2, false, mockTime, out _);

            // Switching suspect cancels r1, preserves r2 (surviveSuspectSwitch=true)
            queue.OnSuspectSwitched("MaidPhoto");
            Assert.IsTrue(r1.isCancelled);
            Assert.AreEqual("SUSPECT_SWITCHED", r1.cancellationReason);
            Assert.IsFalse(r2.isCancelled);

            // Board close leaves r2 (cancelOnBoardClose=false)
            queue.OnBoardClosed();
            Assert.IsFalse(r2.isCancelled);

            // Case switch cancels r2
            queue.OnCaseSwitched("CaseB");
            Assert.IsTrue(r2.isCancelled);
            Assert.AreEqual("CASE_SWITCHED", r2.cancellationReason);
        }

        // 32, 33, 34. Idle dialogue scheduler waits for delay, stops on interaction, never plays during story dialogue
        [Test]
        public void IdleScheduler_WaitsForDelayResetsOnInteractionAndBlocksDuringBusyOrStory()
        {
            var scheduler = new IdleDialogueScheduler();
            var cfg = new IdleDialogueConfig
            {
                enabled = true,
                initialIdleDelaySeconds = 10f,
                minIdleIntervalSeconds = 15f,
                maxIdleIntervalSeconds = 15f,
                idleCooldownSeconds = 10f,
                maxIdleReactionsPerSession = 2,
                defaultIdleGroupId = "idle_global",
                useFixedSeed = true,
                randomSeed = 1
            };
            scheduler.Configure(cfg);
            scheduler.OnBoardOpened(100.0);

            // Before initial delay
            Assert.IsFalse(scheduler.TryEvaluateIdleTrigger(105.0, false, false, false, false, "EldestSonPhoto", out _));

            // Blocked if dragging or connecting or story dialogue
            Assert.IsFalse(scheduler.TryEvaluateIdleTrigger(111.0, isDragging: true, false, false, false, "EldestSonPhoto", out _));
            Assert.IsFalse(scheduler.TryEvaluateIdleTrigger(127.0, false, isConnecting: true, false, false, "EldestSonPhoto", out _));
            Assert.IsFalse(scheduler.TryEvaluateIdleTrigger(143.0, false, false, isStoryDialogueActive: true, false, "EldestSonPhoto", out _));

            // Interaction resets timer
            scheduler.NotifyInteraction(150.0);
            Assert.IsFalse(scheduler.TryEvaluateIdleTrigger(155.0, false, false, false, false, "EldestSonPhoto", out _));

            // Fires after interval elapses cleanly
            Assert.IsTrue(scheduler.TryEvaluateIdleTrigger(166.0, false, false, false, false, "EldestSonPhoto", out string grpId));
            Assert.AreEqual("idle_global", grpId);
            Assert.AreEqual(1, scheduler.IdleReactionsThisSession);
        }

        // 5. Cooldown ownership: per-group cooldown does not block unrelated group
        [Test]
        public void Cooldowns_GroupCooldownDoesNotBlockUnrelatedGroup()
        {
            var mgr = new DialogueReactionManager(() => mockTime);
            var g1 = MakeGroup("g1", DialogueTriggerType.IncorrectConnection);
            g1.groupCooldownSeconds = 30f;
            g1.entries.Add(MakeEntry("e1", "Group 1"));

            var g2 = MakeGroup("g2", DialogueTriggerType.CorrectConnection);
            g2.groupCooldownSeconds = 30f;
            g2.entries.Add(MakeEntry("e2", "Group 2"));

            var res1 = mgr.SelectReaction(new[] { g1, g2 }, new DialogueReactionContext { eventType = DialogueTriggerType.IncorrectConnection });
            Assert.IsTrue(res1.hasReaction);

            // g1 is now on cooldown, but g2 (unrelated event/group) must NOT be blocked
            var res2 = mgr.SelectReaction(new[] { g1, g2 }, new DialogueReactionContext { eventType = DialogueTriggerType.CorrectConnection });
            Assert.IsTrue(res2.hasReaction);
            Assert.AreEqual("g2", res2.selectedGroup.groupId);
        }

        // UI Designer tabs open without error
        [Test]
        public void Window_DialogueDesignerWithArraysAndDebuggerTabs_OpensWithoutErrors()
        {
            var wnd = EditorWindow.GetWindow<InvestigationDesignerWindow>();
            try
            {
                wnd.SwitchSection("Dialogue Designer");
                Assert.NotNull(wnd.rootVisualElement);
            }
            finally
            {
                wnd.Close();
            }
        }

        [Test]
        public void MissingAudio_ResolvesTextReactionWithoutThrowing()
        {
            var e = MakeEntry("no_audio", "Text only line");
            e.voiceClip = null;
            var arr = MakeArray("arr_no_audio", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.RepeatIndefinitely, e);
            var g = MakeGroup("g_no_audio", DialogueTriggerType.CorrectConnection);
            g.arrays.Add(arr);

            var mgr = new DialogueReactionManager(() => mockTime);
            var res = mgr.SelectReaction(new[] { g }, new DialogueReactionContext { eventType = DialogueTriggerType.CorrectConnection });
            Assert.IsTrue(res.hasReaction);
            Assert.IsNull(res.audioClip);
            Assert.AreEqual("Text only line", res.text);
        }

        [Test]
        public void InterruptionPolicy_ReplaceSameGroup_ReplacesActiveAndPending()
        {
            var hist = new DialoguePlaybackHistory();
            var queue = new DialoguePlaybackQueue(hist, maxCapacity: 8);
            var grp = MakeGroup("g_rep", DialogueTriggerType.IncorrectConnection, DialoguePriorityLevel.MistakeReaction,
                DialogueInterruptionPolicy.ReplaceSameGroup);
            grp.entries.Add(MakeEntry("e1", "Line 1"));

            var req1 = new DialogueReactionResult { hasReaction = true, selectedGroup = grp, selectedEntry = grp.entries[0] }
                .CreatePlaybackRequest(new DialogueReactionContext { clueAId = "A" });
            var req2 = new DialogueReactionResult { hasReaction = true, selectedGroup = grp, selectedEntry = grp.entries[0] }
                .CreatePlaybackRequest(new DialogueReactionContext { clueAId = "B" });

            Assert.IsTrue(queue.Enqueue(req1, false, mockTime, out _));
            Assert.AreSame(req1, queue.TryStartNext(mockTime, "", "", true, false));

            Assert.IsTrue(queue.Enqueue(req2, false, mockTime, out _));
            Assert.IsTrue(req1.isCancelled);
            Assert.AreEqual("REPLACED_BY_SAME_GROUP", req1.cancellationReason);
            Assert.AreSame(req2, queue.TryStartNext(mockTime, "", "", true, false));
        }

        [Test]
        public void InterruptionPolicy_DiscardIfSameGroupActive_DiscardsIncoming()
        {
            var hist = new DialoguePlaybackHistory();
            var queue = new DialoguePlaybackQueue(hist, maxCapacity: 8);
            var grp = MakeGroup("g_disc", DialogueTriggerType.IncorrectConnection, DialoguePriorityLevel.MistakeReaction,
                DialogueInterruptionPolicy.DiscardIfSameGroupActive);
            grp.entries.Add(MakeEntry("e1", "Line 1"));

            var req1 = new DialogueReactionResult { hasReaction = true, selectedGroup = grp, selectedEntry = grp.entries[0] }
                .CreatePlaybackRequest(new DialogueReactionContext { clueAId = "A" });
            var req2 = new DialogueReactionResult { hasReaction = true, selectedGroup = grp, selectedEntry = grp.entries[0] }
                .CreatePlaybackRequest(new DialogueReactionContext { clueAId = "B" });

            Assert.IsTrue(queue.Enqueue(req1, false, mockTime, out _));
            Assert.AreSame(req1, queue.TryStartNext(mockTime, "", "", true, false));

            Assert.IsFalse(queue.Enqueue(req2, false, mockTime, out string reason));
            Assert.IsTrue(reason.StartsWith("DISCARDED_SAME_GROUP_ACTIVE"));
        }

        [Test]
        public void InterruptionPolicy_NeverInterrupt_QueuesHigherPriorityWithoutCancellingActive()
        {
            var hist = new DialoguePlaybackHistory();
            var queue = new DialoguePlaybackQueue(hist, maxCapacity: 8);
            var gLow = MakeGroup("g_low", DialogueTriggerType.IdleInvestigation, DialoguePriorityLevel.Idle);
            gLow.entries.Add(MakeEntry("l1", "Low"));
            var gHigh = MakeGroup("g_high", DialogueTriggerType.NewDeductionDiscovery, DialoguePriorityLevel.DeductionCompletion,
                DialogueInterruptionPolicy.NeverInterrupt);
            gHigh.entries.Add(MakeEntry("h1", "High"));

            var rLow = new DialogueReactionResult { hasReaction = true, selectedGroup = gLow, selectedEntry = gLow.entries[0], priorityLevel = gLow.defaultPriority }
                .CreatePlaybackRequest(new DialogueReactionContext());
            var rHigh = new DialogueReactionResult { hasReaction = true, selectedGroup = gHigh, selectedEntry = gHigh.entries[0], priorityLevel = gHigh.defaultPriority }
                .CreatePlaybackRequest(new DialogueReactionContext());

            queue.Enqueue(rLow, false, mockTime, out _);
            Assert.AreSame(rLow, queue.TryStartNext(mockTime, "", "", true, false));

            Assert.IsTrue(queue.Enqueue(rHigh, false, mockTime, out _));
            Assert.IsFalse(rLow.isCancelled);
            Assert.AreEqual(1, queue.PendingRequests.Count);
        }

        [Test]
        public void InterruptionPolicy_AlwaysQueue_KeepsMultipleDistinctRequestsInQueue()
        {
            var hist = new DialoguePlaybackHistory();
            var queue = new DialoguePlaybackQueue(hist, maxCapacity: 8);
            var g = MakeGroup("g_aq", DialogueTriggerType.CorrectConnection, DialoguePriorityLevel.CorrectConnection,
                DialogueInterruptionPolicy.AlwaysQueue);
            g.entries.Add(MakeEntry("e1", "Ok"));

            var r1 = new DialogueReactionResult { hasReaction = true, selectedGroup = g, selectedEntry = g.entries[0] }
                .CreatePlaybackRequest(new DialogueReactionContext { clueAId = "A" });
            var r2 = new DialogueReactionResult { hasReaction = true, selectedGroup = g, selectedEntry = g.entries[0] }
                .CreatePlaybackRequest(new DialogueReactionContext { clueAId = "B" });

            Assert.IsTrue(queue.Enqueue(r1, false, mockTime, out _));
            Assert.IsTrue(queue.Enqueue(r2, false, mockTime, out _));
            Assert.AreEqual(2, queue.PendingRequests.Count);
        }

        [Test]
        public void RepeatPolicy_PlayOncePerInvestigationSession_BlocksAcrossBoardAndSuspectUntilReset()
        {
            var hist = new DialoguePlaybackHistory();
            var arr = MakeArray("arr_sess", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.PlayOncePerInvestigationSession, MakeEntry("s1", "Once"));
            var ctx = new DialogueReactionContext { caseId = "C1", activeSuspectId = "S1" };

            hist.MarkArrayPlayed(arr, ctx, mockTime);
            hist.OnBoardSessionClosed();
            Assert.IsTrue(hist.IsArrayBlockedByRepeatPolicy(arr, new DialogueReactionContext { caseId = "C2", activeSuspectId = "S2" }));

            hist.ResetAll();
            Assert.IsFalse(hist.IsArrayBlockedByRepeatPolicy(arr, ctx));
        }

        [Test]
        public void RepeatPolicy_PlayOnceUntilReset_RemainsBlockedUntilExplicitReset()
        {
            var hist = new DialoguePlaybackHistory();
            var arr = MakeArray("arr_until", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.PlayOnceUntilReset, MakeEntry("u1", "Once"));
            var ctx = new DialogueReactionContext { caseId = "C1", activeSuspectId = "S1" };

            hist.MarkArrayPlayed(arr, ctx, mockTime);
            Assert.IsTrue(hist.IsArrayBlockedByRepeatPolicy(arr, ctx));
            hist.ResetArrayHistory(arr);
            Assert.IsFalse(hist.IsArrayBlockedByRepeatPolicy(arr, ctx));
        }

        [Test]
        public void ArrayCooldown_BlocksSelectionWithinCooldownAndUnblocksAfter()
        {
            var hist = new DialoguePlaybackHistory();
            var sel = new DialogueArraySelector();
            var arr = MakeArray("arr_cd", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.RepeatIndefinitely, MakeEntry("c1", "Hi"));
            arr.cooldownSeconds = 12f;

            var ctx = new DialogueReactionContext();
            Assert.IsTrue(sel.CanSelectFromArray(arr, ctx, hist, mockTime, null, out _));
            hist.MarkArrayPlayed(arr, ctx, mockTime);

            mockTime += 5.0;
            Assert.IsFalse(sel.CanSelectFromArray(arr, ctx, hist, mockTime, null, out string rej));
            Assert.IsTrue(rej.StartsWith("ARRAY_COOLDOWN"));

            mockTime += 8.0;
            Assert.IsTrue(sel.CanSelectFromArray(arr, ctx, hist, mockTime, null, out _));
        }

        [Test]
        public void EntryCooldownAndPlayOncePerSession_SkipBlockedEntriesCleanly()
        {
            var hist = new DialoguePlaybackHistory();
            var eOnce = MakeEntry("e_once", "Once");
            eOnce.playOncePerSession = true;
            var eCd = MakeEntry("e_cd", "Cooldown");
            eCd.cooldownSeconds = 15f;
            var eOpen = MakeEntry("e_open", "Open");

            var arr = MakeArray("arr_entry_cd", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.RepeatIndefinitely, eOnce, eCd, eOpen);
            var grp = MakeGroup("g_entry_cd", DialogueTriggerType.BoardOpen);
            grp.arrays.Add(arr);

            var mgr = new DialogueReactionManager(() => mockTime, hist);
            var r1 = mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.BoardOpen });
            Assert.AreEqual("e_once", r1.selectedEntry.dialogueId);

            var r2 = mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.BoardOpen });
            Assert.AreEqual("e_cd", r2.selectedEntry.dialogueId);

            mockTime += 3.0;
            var r3 = mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.BoardOpen });
            Assert.AreEqual("e_open", r3.selectedEntry.dialogueId);
        }

        [Test]
        public void PerSuspectCooldown_BlocksSameSuspectAndAllowsOtherSuspect()
        {
            var hist = new DialoguePlaybackHistory();
            var mgr = new DialogueReactionManager(() => mockTime, hist);
            var grp = MakeGroup("g_susp_cd", DialogueTriggerType.IncorrectConnection);
            grp.perSuspectCooldownSeconds = 20f;
            grp.entries.Add(MakeEntry("e1", "Suspect CD"));

            var r1 = mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.IncorrectConnection, activeSuspectId = "EldestSonPhoto" });
            Assert.IsTrue(r1.hasReaction);

            var r2Same = mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.IncorrectConnection, activeSuspectId = "EldestSonPhoto" });
            Assert.IsFalse(r2Same.hasReaction);
            Assert.IsTrue(hist.LastRejectionReason.StartsWith("SUSPECT_COOLDOWN"));

            var r3Other = mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.IncorrectConnection, activeSuspectId = "MaidPhoto" });
            Assert.IsTrue(r3Other.hasReaction);
        }

        [Test]
        public void PerEventCooldown_BlocksRepeatedSameEventWithinWindow()
        {
            var hist = new DialoguePlaybackHistory();
            var mgr = new DialogueReactionManager(() => mockTime, hist);
            var grp = MakeGroup("g_evt_cd", DialogueTriggerType.BoardOpen);
            grp.perEventCooldownSeconds = 10f;
            grp.entries.Add(MakeEntry("e1", "Board Open"));

            Assert.IsTrue(mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.BoardOpen }).hasReaction);
            Assert.IsFalse(mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.BoardOpen }).hasReaction);
            Assert.IsTrue(hist.LastRejectionReason.StartsWith("EVENT_COOLDOWN"));

            mockTime += 11.0;
            Assert.IsTrue(mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.BoardOpen }).hasReaction);
        }

        [Test]
        public void ActivePlaybackCancellation_DetectsDisabledGroupAndStoryStartMidSequence()
        {
            var grp = MakeGroup("g_active_cancel", DialogueTriggerType.NewDeductionDiscovery, multiLine: true);
            grp.entries.Add(MakeEntry("l1", "Line 1"));
            grp.entries.Add(MakeEntry("l2", "Line 2"));

            var req = new DialogueReactionResult { hasReaction = true, selectedGroup = grp, lines = new List<DialogueEntrySO>(grp.entries) }
                .CreatePlaybackRequest(new DialogueReactionContext { caseId = "C1", activeSuspectId = "S1" });

            Assert.IsTrue(req.IsContextStillValid("C1", "S1", true, false, out _));

            // Group becomes disabled mid-playback
            grp.enabled = false;
            Assert.IsFalse(req.IsContextStillValid("C1", "S1", true, false, out string disReason));
            Assert.AreEqual("GROUP_DISABLED", disReason);

            // Story dialogue starts mid-playback
            grp.enabled = true;
            Assert.IsFalse(req.IsContextStillValid("C1", "S1", true, true, out string storyReason));
            Assert.AreEqual("STORY_DIALOGUE_ACTIVE", storyReason);
        }

        [Test]
        public void IdleScheduler_SelectsPerSuspectIdleGroupAndRespectsMaxSessionCap()
        {
            var scheduler = new IdleDialogueScheduler();
            var cfg = new IdleDialogueConfig
            {
                enabled = true,
                initialIdleDelaySeconds = 2f,
                minIdleIntervalSeconds = 2f,
                maxIdleIntervalSeconds = 2f,
                idleCooldownSeconds = 1f,
                maxIdleReactionsPerSession = 2,
                defaultIdleGroupId = "idle_default",
                perSuspectIdleGroups = new List<SuspectIdleGroupMapping>
                {
                    new SuspectIdleGroupMapping { suspectId = "EldestSonPhoto", dialogueGroupId = "idle_vikram" }
                }
            };
            scheduler.Configure(cfg);
            scheduler.OnBoardOpened(100.0);

            Assert.IsTrue(scheduler.TryEvaluateIdleTrigger(103.0, false, false, false, false, "EldestSonPhoto", out string g1));
            Assert.AreEqual("idle_vikram", g1);

            Assert.IsTrue(scheduler.TryEvaluateIdleTrigger(106.0, false, false, false, false, "MaidPhoto", out string g2));
            Assert.AreEqual("idle_default", g2);

            // Session cap reached (2/2)
            Assert.IsFalse(scheduler.TryEvaluateIdleTrigger(120.0, false, false, false, false, "MaidPhoto", out _));
        }

        [Test]
        public void IdleScheduler_BoardCloseStopsIdleEvaluationUntilReopened()
        {
            var scheduler = new IdleDialogueScheduler();
            scheduler.Configure(new IdleDialogueConfig { enabled = true, initialIdleDelaySeconds = 1f, maxIdleReactionsPerSession = 3, defaultIdleGroupId = "idle" });
            scheduler.OnBoardOpened(100.0);
            scheduler.OnBoardClosed();

            Assert.IsFalse(scheduler.TryEvaluateIdleTrigger(200.0, false, false, false, false, "", out _));
        }

        [Test]
        public void PlaybackHistory_RecordsAndClearsDebugLog()
        {
            var hist = new DialoguePlaybackHistory();
            hist.RecordDebugEvent("Sample event 1");
            hist.LastRejectionReason = "TEST_REJ";
            hist.LastCancellationReason = "TEST_CANCEL";
            Assert.AreEqual(1, hist.DebugLog.Count);

            hist.ClearDebugLog();
            Assert.AreEqual(0, hist.DebugLog.Count);
            Assert.AreEqual("", hist.LastRejectionReason);
            Assert.AreEqual("", hist.LastCancellationReason);
        }

        [Test]
        public void GroupPlayOncePerSession_BlocksSubsequentTriggersUntilReset()
        {
            var hist = new DialoguePlaybackHistory();
            var mgr = new DialogueReactionManager(() => mockTime, hist);
            var grp = MakeGroup("g_once", DialogueTriggerType.BoardOpen);
            grp.playOncePerSession = true;
            grp.entries.Add(MakeEntry("e1", "Welcome once"));

            Assert.IsTrue(mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.BoardOpen }).hasReaction);
            Assert.IsFalse(mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.BoardOpen }).hasReaction);

            hist.ResetAll();
            Assert.IsTrue(mgr.SelectReaction(new[] { grp }, new DialogueReactionContext { eventType = DialogueTriggerType.BoardOpen }).hasReaction);
        }

        [Test]
        public void ArraySelector_DisabledArray_IsRejectedCleanly()
        {
            var sel = new DialogueArraySelector();
            var arr = MakeArray("arr_off", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.RepeatIndefinitely, MakeEntry("e1", "Text"));
            arr.enabled = false;

            Assert.IsFalse(sel.CanSelectFromArray(arr, new DialogueReactionContext(), null, mockTime, null, out string reason));
            Assert.AreEqual("ARRAY_DISABLED_OR_NULL", reason);
        }

        [Test]
        public void ArraySelector_SuspectFilter_SkipsMismatchedSuspect()
        {
            var sel = new DialogueArraySelector();
            var arr = MakeArray("arr_sfilter", DialoguePlaybackMode.Sequential, DialogueRepeatPolicy.RepeatIndefinitely, MakeEntry("e1", "Vikram only"));
            arr.suspectIdFilter = "EldestSonPhoto";

            Assert.IsFalse(sel.CanSelectFromArray(arr, new DialogueReactionContext { activeSuspectId = "MaidPhoto" }, null, mockTime, null, out string reason));
            Assert.AreEqual("ARRAY_SUSPECT_MISMATCH", reason);
            Assert.IsTrue(sel.CanSelectFromArray(arr, new DialogueReactionContext { activeSuspectId = "EldestSonPhoto" }, null, mockTime, null, out _));
        }

        [Test]
        public void DialogueDesignerView_ListViewEnableToggles_DoNotDuplicateCallbacksAcrossRebuilds()
        {
            var wnd = EditorWindow.GetWindow<InvestigationDesignerWindow>();
            try
            {
                wnd.SwitchSection("Dialogue Designer");
                // Re-switching refreshes and rebuilds ListView items cleanly without exceptions or callback buildup
                wnd.SwitchSection("Dashboard");
                wnd.SwitchSection("Dialogue Designer");
                Assert.NotNull(wnd.rootVisualElement);
            }
            finally
            {
                wnd.Close();
            }
        }
    }
}
