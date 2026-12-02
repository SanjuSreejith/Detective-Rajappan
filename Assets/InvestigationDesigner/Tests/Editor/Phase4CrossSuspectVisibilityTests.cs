using System.Collections.Generic;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace InvestigationDesigner.Tests.Editor
{
    public class Phase4CrossSuspectVisibilityTests
    {
        private readonly List<Object> tempObjects = new List<Object>();
        private CaseDefinitionSO testCase;
        private ClueDefinitionSO sharedClue;
        private ClueDefinitionSO restrictedClue;
        private ClueDefinitionSO defaultClue;

        [SetUp]
        public void SetUp()
        {
            testCase = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            testCase.caseId = "phase4_test_case";
            testCase.defaultVisibilityPolicy = CaseVisibilityPolicy.AssignedSuspectOnly;

            var s0 = CreateSuspect("EldestSonPhoto", 0, true);
            var s1 = CreateSuspect("MaidPhoto", 1, true);
            var s2 = CreateSuspect("ManagerPhoto", 2, true);
            var s3 = CreateSuspect("YoungestSonPhoto", 3, false);

            testCase.suspects.AddRange(new[] { s0, s1, s2, s3 });

            defaultClue = CreateClue("B_MC-1", "EldestSonPhoto", 0, ClueVisibilityOverride.UseCaseDefault);
            sharedClue = CreateClue("B_C-1", "EldestSonPhoto", 0, ClueVisibilityOverride.ShowOnAllSuspectBoards);
            restrictedClue = CreateClue("M_MC-1", "MaidPhoto", 1, ClueVisibilityOverride.AssignedSuspectOnly);

            testCase.clues.AddRange(new[] { defaultClue, sharedClue, restrictedClue });

            var r0 = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            r0.deductionId = "b_mc_1";
            r0.clueAId = "B_MC-1";
            r0.clueBId = "EldestSonPhoto";
            r0.targetSuspectId = "EldestSonPhoto";
            r0.boardIndex = 0;

            var r1 = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            r1.deductionId = "m_mc_1";
            r1.clueAId = "M_MC-1";
            r1.clueBId = "MaidPhoto";
            r1.targetSuspectId = "MaidPhoto";
            r1.boardIndex = 1;

            testCase.deductions.AddRange(new[] { r0, r1 });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in tempObjects)
            {
                if (obj != null) Object.DestroyImmediate(obj);
            }
            tempObjects.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            tempObjects.Add(obj);
            return obj;
        }

        private SuspectDefinitionSO CreateSuspect(string id, int boardIndex, bool startsUnlocked)
        {
            var s = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            s.suspectId = id;
            s.displayName = id;
            s.boardIndex = boardIndex;
            s.startsUnlocked = startsUnlocked;
            return s;
        }

        private ClueDefinitionSO CreateClue(string id, string ownerSuspectId, int boardIndex, ClueVisibilityOverride vis)
        {
            var c = Track(ScriptableObject.CreateInstance<ClueDefinitionSO>());
            c.clueId = id;
            c.displayName = id;
            c.assignedSuspectId = ownerSuspectId;
            c.assignedBoardIndex = boardIndex;
            c.visibilityOverride = vis;
            c.authoringStatus = AuthoringStatus.Complete;
            return c;
        }

        [Test]
        public void DefaultCasePolicy_ShowsCluesOnlyOnOriginalOwnerBoard()
        {
            var adapter = new InvestigationRuntimeAdapter();
            Assert.IsTrue(adapter.Initialize(testCase, emitConsoleLogs: false));

            Assert.IsTrue(adapter.IsClueVisibleOnBoard("B_MC-1", 0, false, isDiscovered: true, testModeUnlockAll: false));
            Assert.IsFalse(adapter.IsClueVisibleOnBoard("B_MC-1", 1, false, isDiscovered: true, testModeUnlockAll: false));
            Assert.IsFalse(adapter.IsClueVisibleOnBoard("B_MC-1", 2, false, isDiscovered: true, testModeUnlockAll: false));
        }

        [Test]
        public void ShowAllByDefault_ShowsUseCaseDefaultCluesAcrossUnlockedBoards_WhileAssignedSuspectOnlyOverrides()
        {
            testCase.defaultVisibilityPolicy = CaseVisibilityPolicy.ShowAllByDefault;
            var adapter = new InvestigationRuntimeAdapter();
            Assert.IsTrue(adapter.Initialize(testCase, emitConsoleLogs: false));

            // UseCaseDefault follows ShowAllByDefault
            Assert.IsTrue(adapter.IsClueVisibleOnBoard("B_MC-1", 0, false, isDiscovered: true, testModeUnlockAll: false));
            Assert.IsTrue(adapter.IsClueVisibleOnBoard("B_MC-1", 1, false, isDiscovered: true, testModeUnlockAll: false));
            Assert.IsTrue(adapter.IsClueVisibleOnBoard("B_MC-1", 2, false, isDiscovered: true, testModeUnlockAll: false));

            // Per-clue AssignedSuspectOnly overrides ShowAllByDefault
            Assert.IsTrue(adapter.IsClueVisibleOnBoard("M_MC-1", 1, false, isDiscovered: true, testModeUnlockAll: false));
            Assert.IsFalse(adapter.IsClueVisibleOnBoard("M_MC-1", 0, false, isDiscovered: true, testModeUnlockAll: false));
            Assert.IsFalse(adapter.IsClueVisibleOnBoard("M_MC-1", 2, false, isDiscovered: true, testModeUnlockAll: false));
        }

        [Test]
        public void ShowOnAllSuspectBoards_OverridesAssignedSuspectOnly_AndRetainsOwnerAndId()
        {
            var adapter = new InvestigationRuntimeAdapter();
            Assert.IsTrue(adapter.Initialize(testCase, emitConsoleLogs: false));

            // B_C-1 has ShowOnAllSuspectBoards while case is AssignedSuspectOnly
            Assert.IsTrue(adapter.IsClueVisibleOnBoard("B_C-1", 0, false, isDiscovered: true, testModeUnlockAll: false));
            Assert.IsTrue(adapter.IsClueVisibleOnBoard("B_C-1", 1, false, isDiscovered: true, testModeUnlockAll: false));
            Assert.IsTrue(adapter.IsClueVisibleOnBoard("B_C-1", 2, false, isDiscovered: true, testModeUnlockAll: false));

            // Original owner ID and clue ID remain unchanged
            Assert.IsTrue(adapter.TryGetClue("B_C-1", out ClueDefinitionSO fetched));
            Assert.AreEqual("B_C-1", fetched.clueId);
            Assert.AreEqual("EldestSonPhoto", fetched.assignedSuspectId);
            Assert.AreEqual(0, fetched.assignedBoardIndex);
            Assert.IsTrue(adapter.IsClueOwnedByBoard("B_C-1", 0));
            Assert.IsFalse(adapter.IsClueOwnedByBoard("B_C-1", 1));
        }

        [Test]
        public void UndiscoveredSharedClues_AreHiddenInNormalMode_AndVisibleInTestMode()
        {
            var adapter = new InvestigationRuntimeAdapter();
            Assert.IsTrue(adapter.Initialize(testCase, emitConsoleLogs: false));

            Assert.IsFalse(adapter.IsClueVisibleOnBoard("B_C-1", 0, false, isDiscovered: false, testModeUnlockAll: false));
            Assert.IsFalse(adapter.IsClueVisibleOnBoard("B_C-1", 1, false, isDiscovered: false, testModeUnlockAll: false));

            Assert.IsTrue(adapter.IsClueVisibleOnBoard("B_C-1", 0, false, isDiscovered: false, testModeUnlockAll: true));
            Assert.IsTrue(adapter.IsClueVisibleOnBoard("B_C-1", 1, false, isDiscovered: false, testModeUnlockAll: true));
        }

        [Test]
        public void LockedSuspectBoard_RemainsInaccessibleUntilUnlocked()
        {
            var adapter = new InvestigationRuntimeAdapter();
            Assert.IsTrue(adapter.Initialize(testCase, emitConsoleLogs: false));

            // Board 3 (YoungestSonPhoto) starts locked
            Assert.IsFalse(adapter.IsBoardUnlocked(3, isFourthBoardUnlocked: false));
            Assert.IsFalse(adapter.IsClueVisibleOnBoard("B_C-1", 3, isFourthBoardUnlocked: false, isDiscovered: true, testModeUnlockAll: false));
            Assert.IsFalse(adapter.IsClueVisibleOnBoard("B_C-1", 3, isFourthBoardUnlocked: false, isDiscovered: true, testModeUnlockAll: true));

            // Once unlocked, shared clue becomes visible
            Assert.IsTrue(adapter.IsBoardUnlocked(3, isFourthBoardUnlocked: true));
            Assert.IsTrue(adapter.IsClueVisibleOnBoard("B_C-1", 3, isFourthBoardUnlocked: true, isDiscovered: true, testModeUnlockAll: false));
        }

        [Test]
        public void SharedVisibility_DoesNotMakeInvalidDeductionValid_WhileValidDeductionsWork()
        {
            testCase.defaultVisibilityPolicy = CaseVisibilityPolicy.ShowAllByDefault;
            var adapter = new InvestigationRuntimeAdapter();
            Assert.IsTrue(adapter.Initialize(testCase, emitConsoleLogs: false));

            // B_MC-1 is visible on Maid's board (1), but connecting B_MC-1 to MaidPhoto is INVALID
            Assert.IsTrue(adapter.IsClueVisibleOnBoard("B_MC-1", 1, false, isDiscovered: true, testModeUnlockAll: false));
            Assert.IsFalse(adapter.IsConnectionValidForBoard("B_MC-1", "MaidPhoto", 1));

            var solved = new HashSet<string>();
            var wrongAttempt = adapter.EvaluateBoardConnections(1, new[] { new[] { "B_MC-1", "MaidPhoto" } }, solved);
            Assert.AreEqual(0, wrongAttempt.Count);

            // Original valid deduction on Board 0 (EldestSonPhoto) still works
            Assert.IsTrue(adapter.IsConnectionValidForBoard("B_MC-1", "EldestSonPhoto", 0));
            var validAttempt = adapter.EvaluateBoardConnections(0, new[] { new[] { "B_MC-1", "EldestSonPhoto" } }, solved);
            Assert.AreEqual(1, validAttempt.Count);
            Assert.AreEqual("b_mc_1", validAttempt[0].deductionId);
        }

        [Test]
        public void InvalidVisibilityAndMissingOwner_EmitDiagnosticsWithoutOverwritingData()
        {
            var brokenClue = CreateClue("BROKEN_1", "", -1, (ClueVisibilityOverride)99);
            testCase.clues.Add(brokenClue);

            var adapter = new InvestigationRuntimeAdapter();
            Assert.IsTrue(adapter.Initialize(testCase, emitConsoleLogs: false));

            // Must fall back safely to AssignedSuspectOnly without modifying asset fields
            Assert.AreEqual((ClueVisibilityOverride)99, brokenClue.visibilityOverride);
            Assert.AreEqual("", brokenClue.assignedSuspectId);
            Assert.AreEqual(EffectiveClueVisibility.AssignedSuspectOnly,
                ClueVisibilityService.ResolveEffectiveVisibility(brokenClue, testCase, adapter.Diagnostics));

            bool sawMissingOwner = false;
            bool sawInvalidOverride = false;
            foreach (var d in adapter.Diagnostics.Entries)
            {
                if (d.code == "MISSING_OWNER_REF" && d.assetOrId == "BROKEN_1") sawMissingOwner = true;
                if (d.code == "INVALID_VISIBILITY_OVERRIDE" && d.assetOrId == "BROKEN_1") sawInvalidOverride = true;
            }
            Assert.IsTrue(sawMissingOwner);
            Assert.IsTrue(sawInvalidOverride);
        }
    }
}
