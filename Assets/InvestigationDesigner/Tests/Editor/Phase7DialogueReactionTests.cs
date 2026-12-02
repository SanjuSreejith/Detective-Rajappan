using System.Collections.Generic;
using InvestigationDesigner.Editor;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Tests.Editor
{
    /// <summary>
    /// Comprehensive Phase 7 EditMode unit tests covering MistakeCounterService,
    /// InvestigationEventManager, DialogueReactionManager, DialogueReactionCoordinator,
    /// and DialogueReactionDesignerView integration.
    /// </summary>
    public class Phase7DialogueReactionTests
    {
        private readonly List<Object> tempObjects = new List<Object>();
        private double mockTime = 100.0;

        [SetUp]
        public void SetUp()
        {
            mockTime = 100.0;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in tempObjects)
            {
                if (o != null) Object.DestroyImmediate(o);
            }
            tempObjects.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            tempObjects.Add(obj);
            return obj;
        }

        private DialogueEntrySO MakeEntry(string id, string text, string speaker = "Detective Rajappan", bool enabled = true)
        {
            var e = Track(ScriptableObject.CreateInstance<DialogueEntrySO>());
            e.dialogueId = id;
            e.speaker = speaker;
            e.text = text;
            e.enabled = enabled;
            return e;
        }

        private DialogueGroupSO MakeGroup(
            string groupId,
            DialogueTriggerType trigger,
            string lineText,
            string suspectId = "",
            int threshold = 0,
            bool enabled = true,
            int priority = 0,
            float cooldown = 0f,
            float minInterval = 0f)
        {
            var g = Track(ScriptableObject.CreateInstance<DialogueGroupSO>());
            g.groupId = groupId;
            g.groupName = groupId;
            g.triggerType = trigger;
            g.applicableEventTypes = new List<DialogueTriggerType> { trigger };
            g.associatedSuspectId = suspectId;
            g.mistakeThreshold = threshold;
            g.enabled = enabled;
            g.priority = priority;
            g.groupCooldownSeconds = cooldown;
            g.minDialogueIntervalSeconds = minInterval;
            if (!string.IsNullOrEmpty(lineText))
                g.entries.Add(MakeEntry($"{groupId}_line", lineText));
            return g;
        }

        private CaseDefinitionSO MakeCase(string caseId, MistakeTrackingConfig cfg = null)
        {
            var c = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            c.caseId = caseId;
            c.mistakeConfig = cfg ?? new MistakeTrackingConfig();
            return c;
        }

        // 1. First incorrect connection increments the counter
        [Test]
        public void FirstIncorrectConnection_IncrementsMistakeCounter()
        {
            var service = new MistakeCounterService(new MistakeTrackingConfig(), "c1", () => mockTime);
            var outcome = service.RecordConnectionAttempt(false, false, "EldestSonPhoto", 0, "B_C-1", "EldestSonPhoto");

            Assert.IsTrue(outcome.countedAsMistake);
            Assert.AreEqual(1, outcome.activeScopeCount);
            Assert.AreEqual(1, outcome.globalCount);
        }

        // 2. Repeated incorrect connection increments according to configuration (all vs cooldown)
        [Test]
        public void RepeatedIncorrectConnection_RespectsConfiguredBehaviorAndCooldown()
        {
            var cfg = new MistakeTrackingConfig
            {
                countingBehavior = MistakeCountingBehavior.CountRepeatedAfterCooldown,
                repeatedPairCooldownSeconds = 10f
            };
            var service = new MistakeCounterService(cfg, "c1", () => mockTime);

            var r1 = service.RecordConnectionAttempt(false, false, "EldestSonPhoto", 0, "B_C-1", "EldestSonPhoto");
            Assert.IsTrue(r1.countedAsMistake);
            Assert.AreEqual(1, r1.activeScopeCount);

            // Attempt inside cooldown window -> suppressed count
            mockTime += 4.0;
            var r2 = service.RecordConnectionAttempt(false, false, "EldestSonPhoto", 0, "EldestSonPhoto", "B_C-1");
            Assert.IsFalse(r2.countedAsMistake);
            Assert.IsTrue(r2.isSamePairRepeat);
            Assert.AreEqual(1, r2.activeScopeCount);

            // Attempt after cooldown elapses -> counts again
            mockTime += 7.0;
            var r3 = service.RecordConnectionAttempt(false, false, "EldestSonPhoto", 0, "B_C-1", "EldestSonPhoto");
            Assert.IsTrue(r3.countedAsMistake);
            Assert.IsTrue(r3.isSamePairRepeat);
            Assert.AreEqual(2, r3.activeScopeCount);
        }

        // 3. Same clue-pair suppression works
        [Test]
        public void IgnoreRepeatedSamePair_SuppressesRepeatInEitherCardOrder()
        {
            var cfg = new MistakeTrackingConfig { countingBehavior = MistakeCountingBehavior.IgnoreRepeatedSamePair };
            var service = new MistakeCounterService(cfg, "c1", () => mockTime);

            var r1 = service.RecordConnectionAttempt(false, false, "MaidPhoto", 1, "M_C-1", "MaidPhoto");
            var r2 = service.RecordConnectionAttempt(false, false, "MaidPhoto", 1, "MaidPhoto", "M_C-1");
            var r3 = service.RecordConnectionAttempt(false, false, "MaidPhoto", 1, "M_C-2", "MaidPhoto");

            Assert.IsTrue(r1.countedAsMistake);
            Assert.IsFalse(r2.countedAsMistake);
            Assert.IsTrue(r2.isSamePairRepeat);
            Assert.IsTrue(r3.countedAsMistake);
            Assert.AreEqual(2, r3.activeScopeCount);
        }

        // 4. Correct connections never increment mistakes
        [Test]
        public void CorrectConnections_NeverIncrementMistakeCounterOrTriggerMistakes()
        {
            var cfg = new MistakeTrackingConfig();
            var c = MakeCase("c1", cfg);
            c.dialogueGroups.Add(MakeGroup("first_err", DialogueTriggerType.FirstMistake, "Wrong!", threshold: 1));
            c.dialogueGroups.Add(MakeGroup("correct_ok", DialogueTriggerType.CorrectConnection, "Good link."));

            var coord = new DialogueReactionCoordinator(c, () => mockTime);
            var res = coord.HandleConnectionAttempt(true, false, "EldestSonPhoto", 0, "B_MC-1", "EldestSonPhoto");

            Assert.AreEqual(0, coord.MistakeCounter.GlobalMistakeCount);
            Assert.IsTrue(res.hasReaction);
            Assert.AreEqual("correct_ok", res.selectedGroup.groupId);
        }

        // 5. Connection removal does not count as a mistake
        [Test]
        public void RemovingConnection_NeverCountsAsMistake()
        {
            var service = new MistakeCounterService(new MistakeTrackingConfig(), "c1", () => mockTime);
            var outcome = service.RecordConnectionAttempt(false, isRemoval: true, "EldestSonPhoto", 0, "B_C-1", "EldestSonPhoto");

            Assert.IsFalse(outcome.countedAsMistake);
            Assert.AreEqual(0, service.GlobalMistakeCount);
        }

        // 6. Global counting works
        [Test]
        public void GlobalScope_AccumulatesAcrossAllSuspectsAndBoards()
        {
            var cfg = new MistakeTrackingConfig { scope = MistakeScope.Global };
            var service = new MistakeCounterService(cfg, "c1", () => mockTime);

            service.RecordConnectionAttempt(false, false, "EldestSonPhoto", 0, "A", "B");
            service.RecordConnectionAttempt(false, false, "MaidPhoto", 1, "C", "D");

            Assert.AreEqual(2, service.GlobalMistakeCount);
            Assert.AreEqual(2, service.GetEffectiveMistakeCount("ManagerPhoto", 2));
        }

        // 7. Per-suspect counting works
        [Test]
        public void PerSuspectScope_TracksIndependentCountsPerSuspect()
        {
            var cfg = new MistakeTrackingConfig { scope = MistakeScope.PerSuspectId };
            var service = new MistakeCounterService(cfg, "c1", () => mockTime);

            service.RecordConnectionAttempt(false, false, "EldestSonPhoto", 0, "A", "B");
            service.RecordConnectionAttempt(false, false, "EldestSonPhoto", 0, "C", "D");
            service.RecordConnectionAttempt(false, false, "MaidPhoto", 1, "E", "F");

            Assert.AreEqual(2, service.GetEffectiveMistakeCount("EldestSonPhoto", 0));
            Assert.AreEqual(1, service.GetEffectiveMistakeCount("MaidPhoto", 1));
            Assert.AreEqual(3, service.GlobalMistakeCount);
        }

        // 8. Suspect-switch reset works
        [Test]
        public void SuspectSwitchReset_ClearsScopedMistakesWhenConfigured()
        {
            var cfg = new MistakeTrackingConfig { scope = MistakeScope.PerSuspectBoard, resetOnSuspectSwitch = true };
            var service = new MistakeCounterService(cfg, "c1", () => mockTime);

            service.RecordConnectionAttempt(false, false, "EldestSonPhoto", 0, "A", "B");
            Assert.AreEqual(1, service.GetBoardMistakeCount(0));

            service.OnSuspectSwitched("MaidPhoto", 1);
            Assert.AreEqual(0, service.GetBoardMistakeCount(0));
            Assert.AreEqual(0, service.GetSuspectMistakeCount("EldestSonPhoto"));
        }

        // 9. Case-switch reset works
        [Test]
        public void CaseSwitchReset_ClearsCountsWhenResetOnCaseSwitchEnabled()
        {
            var cfg1 = new MistakeTrackingConfig { resetOnCaseSwitch = true };
            var service = new MistakeCounterService(cfg1, "case_a", () => mockTime);
            service.RecordConnectionAttempt(false, false, "EldestSonPhoto", 0, "A", "B");
            Assert.AreEqual(1, service.GlobalMistakeCount);

            service.OnCaseSwitched("case_b", new MistakeTrackingConfig());
            Assert.AreEqual(0, service.GlobalMistakeCount);
        }

        // 10 & 11. Configurable threshold triggering works & threshold reactions do not repeat unexpectedly
        [Test]
        public void ThresholdTriggering_FiresAtConfiguredCountsWithoutRepeatingSameTier()
        {
            var cfg = new MistakeTrackingConfig
            {
                scope = MistakeScope.Global,
                countingBehavior = MistakeCountingBehavior.CountAllAttempts,
                thresholds = new List<MistakeThresholdDefinition>
                {
                    new MistakeThresholdDefinition { label = "First", mistakeCount = 1, thresholdEventType = DialogueTriggerType.FirstMistake, priority = 10 },
                    new MistakeThresholdDefinition { label = "Repeat", mistakeCount = 3, thresholdEventType = DialogueTriggerType.RepeatedMistakes, priority = 20 },
                    new MistakeThresholdDefinition { label = "Frust", mistakeCount = 5, thresholdEventType = DialogueTriggerType.Frustration, priority = 30 }
                }
            };

            var service = new MistakeCounterService(cfg, "c1", () => mockTime);

            var m1 = service.RecordConnectionAttempt(false, false, "S", 0, "A", "B");
            Assert.IsTrue(m1.thresholdTriggered);
            Assert.AreEqual(DialogueTriggerType.FirstMistake, m1.reachedThreshold.thresholdEventType);

            var m2 = service.RecordConnectionAttempt(false, false, "S", 0, "A", "B");
            Assert.IsFalse(m2.thresholdTriggered, "Mistake 2 must not re-fire FirstMistake threshold.");

            var m3 = service.RecordConnectionAttempt(false, false, "S", 0, "A", "B");
            Assert.IsTrue(m3.thresholdTriggered);
            Assert.AreEqual(DialogueTriggerType.RepeatedMistakes, m3.reachedThreshold.thresholdEventType);

            var m4 = service.RecordConnectionAttempt(false, false, "S", 0, "A", "B");
            Assert.IsFalse(m4.thresholdTriggered);

            var m5 = service.RecordConnectionAttempt(false, false, "S", 0, "A", "B");
            Assert.IsTrue(m5.thresholdTriggered);
            Assert.AreEqual(DialogueTriggerType.Frustration, m5.reachedThreshold.thresholdEventType);
        }

        // 12 & 13. Suspect-specific precedence & global fallback work deterministically
        [Test]
        public void SelectionPrecedence_SuspectSpecificBeatsThresholdAndGlobalFallback()
        {
            var mgr = new DialogueReactionManager(() => mockTime);
            var globalFallback = MakeGroup("global_err", DialogueTriggerType.IncorrectConnection, "Global fallback line.");
            var thresholdGroup = MakeGroup("frust_thresh", DialogueTriggerType.Frustration, "Global frustration!", threshold: 5);
            var suspectSpecific = MakeGroup("vikram_err", DialogueTriggerType.IncorrectConnection, "Vikram-specific line!", suspectId: "EldestSonPhoto");

            var groups = new List<DialogueGroupSO> { globalFallback, thresholdGroup, suspectSpecific };

            // On EldestSonPhoto: suspect-specific beats both threshold and global fallback
            var ctxSuspect = new DialogueReactionContext
            {
                eventType = DialogueTriggerType.Frustration,
                activeSuspectId = "EldestSonPhoto",
                mistakeCount = 5,
                reachedThreshold = new MistakeThresholdDefinition { mistakeCount = 5, thresholdEventType = DialogueTriggerType.Frustration }
            };
            var resSuspect = mgr.SelectReaction(groups, ctxSuspect, commitCooldown: false);
            Assert.IsTrue(resSuspect.hasReaction);
            Assert.AreEqual("vikram_err", resSuspect.selectedGroup.groupId);
            Assert.AreEqual("SuspectSpecific", resSuspect.selectionReason);

            // On MaidPhoto at frustration threshold (5): threshold beats global fallback
            var ctxThreshold = new DialogueReactionContext
            {
                eventType = DialogueTriggerType.Frustration,
                activeSuspectId = "MaidPhoto",
                mistakeCount = 5,
                reachedThreshold = new MistakeThresholdDefinition { mistakeCount = 5, thresholdEventType = DialogueTriggerType.Frustration }
            };
            var resThresh = mgr.SelectReaction(groups, ctxThreshold, commitCooldown: false);
            Assert.IsTrue(resThresh.hasReaction);
            Assert.AreEqual("frust_thresh", resThresh.selectedGroup.groupId);
            Assert.AreEqual("MistakeThreshold", resThresh.selectionReason);

            // On MaidPhoto mistake #2 (no threshold): global fallback handles it
            var ctxFallback = new DialogueReactionContext
            {
                eventType = DialogueTriggerType.IncorrectConnection,
                activeSuspectId = "MaidPhoto",
                mistakeCount = 2
            };
            var resFallback = mgr.SelectReaction(groups, ctxFallback, commitCooldown: false);
            Assert.IsTrue(resFallback.hasReaction);
            Assert.AreEqual("global_err", resFallback.selectedGroup.groupId);
            Assert.AreEqual("GlobalFallback", resFallback.selectionReason);
        }

        // 14. Story-critical dialogue is not displaced
        [Test]
        public void StoryCriticalDialogue_BlocksOptionalInvestigationReactions()
        {
            var mgr = new DialogueReactionManager(() => mockTime);
            var g = MakeGroup("global_err", DialogueTriggerType.IncorrectConnection, "Should not interrupt story.");

            var ctx = new DialogueReactionContext
            {
                eventType = DialogueTriggerType.IncorrectConnection,
                isStoryCriticalDialogueActive = true
            };

            var res = mgr.SelectReaction(new[] { g }, ctx);
            Assert.IsFalse(res.hasReaction);
            Assert.IsTrue(res.suppressedByStoryDialogue);
        }

        // 15. Duplicate event suppression works
        [Test]
        public void EventManager_SuppressesDuplicateEventCallbacksWithinWindow()
        {
            var bus = new InvestigationEventManager(() => mockTime);
            bus.SetDuplicateSuppressionWindow(0.2f);
            int publishedCount = 0;
            bus.OnInvestigationEventPublished += _ => publishedCount++;

            var ctx = new DialogueReactionContext
            {
                eventType = DialogueTriggerType.IncorrectConnection,
                activeSuspectId = "EldestSonPhoto",
                boardIndex = 0,
                clueAId = "B_C-1",
                clueBId = "EldestSonPhoto"
            };

            Assert.IsTrue(bus.Publish(ctx));
            mockTime += 0.05;
            Assert.IsFalse(bus.Publish(ctx), "Rapid duplicate callback should be suppressed.");
            mockTime += 0.25;
            Assert.IsTrue(bus.Publish(ctx), "Callback after suppression window should succeed.");

            Assert.AreEqual(2, publishedCount);
        }

        // 16. Missing dialogue references fail gracefully
        [Test]
        public void MissingOrEmptyDialogueReferences_FailGracefullyWithoutExceptions()
        {
            var mgr = new DialogueReactionManager(() => mockTime);
            var emptyGroup = MakeGroup("empty_grp", DialogueTriggerType.IncorrectConnection, "");
            emptyGroup.entries.Add(null);

            var resNull = mgr.SelectReaction(null, new DialogueReactionContext());
            Assert.IsFalse(resNull.hasReaction);

            var resEmpty = mgr.SelectReaction(new[] { emptyGroup }, new DialogueReactionContext
            {
                eventType = DialogueTriggerType.IncorrectConnection
            });
            Assert.IsFalse(resEmpty.hasReaction);
        }

        // 18. Session reset works
        [Test]
        public void SessionReset_ClearsMistakesThresholdsAndCooldowns()
        {
            var c = MakeCase("c1");
            c.dialogueGroups.Add(MakeGroup("first_err", DialogueTriggerType.FirstMistake, "First!", threshold: 1, cooldown: 30f));

            var coord = new DialogueReactionCoordinator(c, () => mockTime);
            var r1 = coord.HandleConnectionAttempt(false, false, "EldestSonPhoto", 0, "A", "B");
            Assert.IsTrue(r1.hasReaction);
            Assert.AreEqual(1, coord.MistakeCounter.GlobalMistakeCount);

            coord.ResetSession();
            Assert.AreEqual(0, coord.MistakeCounter.GlobalMistakeCount);

            // FirstMistake should be eligible to fire again after session reset
            var r2 = coord.HandleConnectionAttempt(false, false, "EldestSonPhoto", 0, "A", "B");
            Assert.IsTrue(r2.hasReaction);
            Assert.AreEqual("first_err", r2.selectedGroup.groupId);
        }

        // 19. Disabled reaction groups are ignored
        [Test]
        public void DisabledReactionGroups_AreIgnoredDuringSelection()
        {
            var mgr = new DialogueReactionManager(() => mockTime);
            var disabledGroup = MakeGroup("disabled_grp", DialogueTriggerType.IncorrectConnection, "Disabled!", enabled: false);
            var fallbackGroup = MakeGroup("enabled_grp", DialogueTriggerType.IncorrectConnection, "Enabled!");

            var res = mgr.SelectReaction(new[] { disabledGroup, fallbackGroup }, new DialogueReactionContext
            {
                eventType = DialogueTriggerType.IncorrectConnection
            });

            Assert.IsTrue(res.hasReaction);
            Assert.AreEqual("enabled_grp", res.selectedGroup.groupId);
        }

        // UI & Persistence safety check
        [Test]
        public void Window_SwitchesToDialogueDesignerSection_AndPlayerPrefsUntouched()
        {
            const string cluesKey = "DiscoveredClues_Save";
            const string boardKey = "DetectiveBoardSaveData";
            bool hadClues = PlayerPrefs.HasKey(cluesKey);
            string prevClues = hadClues ? PlayerPrefs.GetString(cluesKey) : null;
            bool hadBoard = PlayerPrefs.HasKey(boardKey);
            string prevBoard = hadBoard ? PlayerPrefs.GetString(boardKey) : null;

            try
            {
                PlayerPrefs.SetString(cluesKey, "SENTINEL_CLUE_7");
                PlayerPrefs.SetString(boardKey, "{\"sentinel7\":true}");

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

                Assert.AreEqual("SENTINEL_CLUE_7", PlayerPrefs.GetString(cluesKey));
                Assert.AreEqual("{\"sentinel7\":true}", PlayerPrefs.GetString(boardKey));
            }
            finally
            {
                if (hadClues) PlayerPrefs.SetString(cluesKey, prevClues);
                else PlayerPrefs.DeleteKey(cluesKey);
                if (hadBoard) PlayerPrefs.SetString(boardKey, prevBoard);
                else PlayerPrefs.DeleteKey(boardKey);
                PlayerPrefs.Save();
            }
        }
    }
}
