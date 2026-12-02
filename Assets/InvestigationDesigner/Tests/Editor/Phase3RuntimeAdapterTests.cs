using System.Collections.Generic;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Tests.Editor
{
    public class Phase3RuntimeAdapterTests
    {
        private const string CaseAssetPath = "Assets/InvestigationDesigner/Data/Case_RajappanMurder.asset";
        private readonly List<Object> tempObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object obj in tempObjects)
            {
                if (obj != null)
                    Object.DestroyImmediate(obj);
            }
            tempObjects.Clear();
        }

        private T TrackTemp<T>(T obj) where T : Object
        {
            tempObjects.Add(obj);
            return obj;
        }

        [Test]
        public void Initialize_LoadsValidCaseWith4SuspectsAnd45CompleteClues()
        {
            var caseSo = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath);
            Assert.IsNotNull(caseSo, $"Missing migrated case at {CaseAssetPath}");

            var adapter = new InvestigationRuntimeAdapter();
            bool ok = adapter.Initialize(caseSo, emitConsoleLogs: false);

            Assert.IsTrue(ok);
            Assert.IsTrue(adapter.IsInitialized);
            Assert.AreEqual(4, adapter.GetSuspects().Count);
            Assert.AreEqual(45, adapter.GetCompleteClues().Count);
            Assert.AreEqual(15, adapter.GetDeductionRules().Count);

            Assert.IsTrue(adapter.TryGetSuspect("EldestSonPhoto", out _));
            Assert.IsTrue(adapter.TryGetSuspect("MaidPhoto", out _));
            Assert.IsTrue(adapter.TryGetSuspect("ManagerPhoto", out _));
            Assert.IsTrue(adapter.TryGetSuspect("YoungestSonPhoto", out _));
        }

        [Test]
        public void Initialize_Excludes7IncompleteYoungestDraftClues()
        {
            var caseSo = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath);
            var adapter = new InvestigationRuntimeAdapter();
            adapter.Initialize(caseSo, emitConsoleLogs: false);

            for (int i = 1; i <= 7; i++)
            {
                string id = $"Y_MC-{i}";
                Assert.IsFalse(adapter.TryGetClue(id, out _), $"Draft clue {id} must be excluded from normal gameplay.");
                Assert.IsTrue(adapter.IsExcludedDraftClue(id), $"Draft clue {id} should be tracked as excluded.");
                Assert.IsFalse(adapter.DoesClueBelongToBoard(id, 3));
            }
        }

        [Test]
        public void DoesClueBelongToBoard_PreservesLegacyOwnership()
        {
            var caseSo = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath);
            var adapter = new InvestigationRuntimeAdapter();
            adapter.Initialize(caseSo, emitConsoleLogs: false);

            Assert.IsTrue(adapter.DoesClueBelongToBoard("B_MC-1", 0));
            Assert.IsFalse(adapter.DoesClueBelongToBoard("B_MC-1", 1));
            Assert.IsTrue(adapter.DoesClueBelongToBoard("M_MC-1", 1));
            Assert.IsFalse(adapter.DoesClueBelongToBoard("M_MC-1", 2));
            Assert.IsTrue(adapter.DoesClueBelongToBoard("MM_MC-1", 2));
            Assert.IsTrue(adapter.DoesClueBelongToBoard("EldestSonPhoto", 0));
            Assert.IsTrue(adapter.DoesClueBelongToBoard("YoungestSonPhoto", 3));
        }

        [Test]
        public void EvaluateDeductions_MatchesAll15RulesAndPreventsDuplicates()
        {
            var caseSo = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath);
            var adapter = new InvestigationRuntimeAdapter();
            adapter.Initialize(caseSo, emitConsoleLogs: false);

            var solved = new HashSet<string>();

            // Board 0: B_MC-1..5 <-> EldestSonPhoto
            var b0Conns = new List<string[]>();
            for (int i = 1; i <= 5; i++)
            {
                Assert.IsTrue(adapter.IsConnectionValidForBoard($"B_MC-{i}", "EldestSonPhoto", 0));
                Assert.IsTrue(adapter.IsConnectionValidForBoard("EldestSonPhoto", $"B_MC-{i}", 0));
                b0Conns.Add(new[] { $"B_MC-{i}", "EldestSonPhoto" });
            }
            // Non-main clue must fail
            Assert.IsFalse(adapter.IsConnectionValidForBoard("B_C-1", "EldestSonPhoto", 0));
            Assert.IsFalse(adapter.IsConnectionValidForBoard("B_UC-1", "EldestSonPhoto", 0));

            // Board 1: M_MC-1..5 <-> MaidPhoto
            var b1Conns = new List<string[]>();
            for (int i = 1; i <= 5; i++)
            {
                Assert.IsTrue(adapter.IsConnectionValidForBoard($"M_MC-{i}", "MaidPhoto", 1));
                b1Conns.Add(new[] { $"M_MC-{i}", "MaidPhoto" });
            }

            // Board 2: MM_MC-1..5 <-> ManagerPhoto
            var b2Conns = new List<string[]>();
            for (int i = 1; i <= 5; i++)
            {
                Assert.IsTrue(adapter.IsConnectionValidForBoard($"MM_MC-{i}", "ManagerPhoto", 2));
                b2Conns.Add(new[] { $"MM_MC-{i}", "ManagerPhoto" });
            }

            var m0 = adapter.EvaluateBoardConnections(0, b0Conns, solved);
            foreach (var r in m0) solved.Add(r.deductionId);
            var m1 = adapter.EvaluateBoardConnections(1, b1Conns, solved);
            foreach (var r in m1) solved.Add(r.deductionId);
            var m2 = adapter.EvaluateBoardConnections(2, b2Conns, solved);
            foreach (var r in m2) solved.Add(r.deductionId);

            Assert.AreEqual(15, solved.Count);

            // Re-evaluating with alreadySolved populated yields zero duplicate matches
            var duplicatePass = adapter.EvaluateBoardConnections(0, b0Conns, solved);
            Assert.AreEqual(0, duplicatePass.Count);
        }

        [Test]
        public void Initialize_HandlesNullMissingClueRefsDuplicatesAndDuplicateInit()
        {
            var adapter = new InvestigationRuntimeAdapter();
            Assert.IsFalse(adapter.Initialize(null, emitConsoleLogs: false));
            Assert.IsFalse(adapter.IsInitialized);

            // Build temporary case with duplicate IDs and broken deduction ref
            var tempCase = TrackTemp(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            tempCase.caseId = "temp_case";

            var s1 = TrackTemp(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            s1.suspectId = "S1";
            s1.boardIndex = 0;

            var sDup = TrackTemp(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            sDup.suspectId = "S1";
            sDup.boardIndex = 1;

            var c1 = TrackTemp(ScriptableObject.CreateInstance<ClueDefinitionSO>());
            c1.clueId = "C1";
            c1.assignedBoardIndex = 0;
            c1.authoringStatus = AuthoringStatus.Complete;

            var cDup = TrackTemp(ScriptableObject.CreateInstance<ClueDefinitionSO>());
            cDup.clueId = "C1";
            cDup.authoringStatus = AuthoringStatus.Complete;

            var badRule = TrackTemp(ScriptableObject.CreateInstance<DeductionRuleSO>());
            badRule.deductionId = "bad_rule";
            badRule.clueAId = "NON_EXISTENT";
            badRule.clueBId = "S1";
            badRule.boardIndex = 0;

            tempCase.suspects.Add(s1);
            tempCase.suspects.Add(sDup);
            tempCase.clues.Add(c1);
            tempCase.clues.Add(cDup);
            tempCase.deductions.Add(badRule);

            Assert.IsTrue(adapter.Initialize(tempCase, emitConsoleLogs: false));
            Assert.AreEqual(1, adapter.GetSuspects().Count);
            Assert.AreEqual(1, adapter.GetCompleteClues().Count);
            Assert.AreEqual(0, adapter.GetDeductionRules().Count);

            // Prevent duplicate initialization
            Assert.IsFalse(adapter.Initialize(tempCase, emitConsoleLogs: false));

            bool sawDupSuspect = false, sawDupClue = false, sawMissingRef = false, sawDupInit = false;
            foreach (var d in adapter.Diagnostics.Entries)
            {
                if (d.code == "DUPLICATE_SUSPECT_ID") sawDupSuspect = true;
                if (d.code == "DUPLICATE_CLUE_ID") sawDupClue = true;
                if (d.code == "MISSING_CLUE_REF") sawMissingRef = true;
                if (d.code == "DUPLICATE_INIT") sawDupInit = true;
            }
            Assert.IsTrue(sawDupSuspect);
            Assert.IsTrue(sawDupClue);
            Assert.IsTrue(sawMissingRef);
            Assert.IsTrue(sawDupInit);
        }
    }
}
