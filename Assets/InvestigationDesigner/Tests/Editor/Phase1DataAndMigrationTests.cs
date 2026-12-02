using System.Collections.Generic;
using System.IO;
using InvestigationDesigner.Editor;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Tests.Editor
{
    public class Phase1DataAndMigrationTests
    {
        private const string TempDataRoot = "Assets/InvestigationDesigner/Tests/_TempMigrationData";

        [TearDown]
        public void TearDown()
        {
            if (AssetDatabase.IsValidFolder(TempDataRoot))
            {
                AssetDatabase.DeleteAsset(TempDataRoot);
                AssetDatabase.Refresh();
            }
        }

        [Test]
        public void ParseLegacyClueDatabase_Finds4SuspectsAnd45Clues()
        {
            var entries = LegacyInvestigationMigrator.ParseLegacyClueDatabase(
                "Assets/Scripts/DetectiveBoard/DetectiveGameManager.cs");

            int suspects = 0;
            int clues = 0;
            var ids = new HashSet<string>();

            foreach (var e in entries)
            {
                Assert.IsTrue(ids.Add(e.id), $"Duplicate legacy ID found: {e.id}");
                if (e.isSuspect) suspects++;
                else clues++;
            }

            Assert.AreEqual(4, suspects, "Expected 4 legacy suspect entries.");
            Assert.AreEqual(45, clues, "Expected 45 legacy clue entries.");
        }

        [Test]
        public void CluePrefabRegistry_InfersOwnershipAndCategoryFromId()
        {
            var so = ScriptableObject.CreateInstance<ClueDefinitionSO>();
            so.clueId = "MM_MC-3";
            CluePrefabRegistryUtility.InferOwnershipAndCategoryFromId(so);

            Assert.AreEqual("ManagerPhoto", so.assignedSuspectId);
            Assert.AreEqual(2, so.assignedBoardIndex);
            Assert.AreEqual(ClueCategory.MainClue, so.category);
            Assert.IsTrue(so.isMainClue);
            Assert.IsFalse(so.isUseless);

            Object.DestroyImmediate(so);
        }

        [Test]
        public void RunMigration_Imports45Clues4SuspectsAnd7YoungestDrafts()
        {
            LegacyMigrationReport report = LegacyInvestigationMigrator.RunMigration(TempDataRoot);

            Assert.AreEqual(4, report.importedSuspects.Count);
            Assert.AreEqual(45, report.importedClues.Count);
            Assert.AreEqual(15, report.importedDeductions.Count);
            Assert.AreEqual(7, report.incompleteClues.Count);
            Assert.AreEqual(0, report.duplicateIds.Count);
            Assert.AreEqual(0, report.missingPrefabRefs.Count);
            Assert.IsTrue(File.Exists(report.reportFilePath));

            var caseSo = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>($"{TempDataRoot}/Case_RajappanMurder.asset");
            Assert.IsNotNull(caseSo);
            Assert.AreEqual(4, caseSo.suspects.Count);
            Assert.AreEqual(52, caseSo.clues.Count); // 45 complete + 7 Y_MC drafts

            var yDraft = AssetDatabase.LoadAssetAtPath<ClueDefinitionSO>($"{TempDataRoot}/Clues/Clue_Y_MC-1.asset");
            Assert.IsNotNull(yDraft);
            Assert.AreEqual(AuthoringStatus.NeedsAuthoring, yDraft.authoringStatus);
            Assert.AreEqual("YoungestSonPhoto", yDraft.assignedSuspectId);
            Assert.AreEqual(3, yDraft.assignedBoardIndex);
            Assert.IsNotNull(yDraft.worldPrefab);
        }
    }
}
