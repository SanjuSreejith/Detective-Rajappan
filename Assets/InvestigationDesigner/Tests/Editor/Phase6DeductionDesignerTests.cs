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
    /// Phase 6 EditMode tests for DeductionRuleSO authoring, DeductionValidator,
    /// victory condition configuration, Deduction Browser search/filter/sort,
    /// Graph synchronization, Undo/Redo, and persistence.
    /// </summary>
    public class Phase6DeductionDesignerTests
    {
        private const string TempFolder = "Assets/InvestigationDesigner/Tests/_TempPhase6Deductions";
        private const string CaseAssetPath = "Assets/InvestigationDesigner/Data/Case_RajappanMurder.asset";

        private readonly List<Object> tempMemoryObjects = new List<Object>();
        private CaseDefinitionSO productionCase;
        private int originalCaseDeductionCount;

        [SetUp]
        public void SetUp()
        {
            productionCase = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath);
            if (productionCase != null && productionCase.deductions != null)
                originalCaseDeductionCount = productionCase.deductions.Count;
        }

        [TearDown]
        public void TearDown()
        {
            if (productionCase != null && productionCase.deductions != null && productionCase.deductions.Count > originalCaseDeductionCount)
            {
                productionCase.deductions.RemoveRange(originalCaseDeductionCount, productionCase.deductions.Count - originalCaseDeductionCount);
                EditorUtility.SetDirty(productionCase);
                AssetDatabase.SaveAssets();
            }

            foreach (var obj in tempMemoryObjects)
            {
                if (obj != null) Object.DestroyImmediate(obj);
            }
            tempMemoryObjects.Clear();

            if (AssetDatabase.IsValidFolder(TempFolder))
            {
                AssetDatabase.DeleteAsset(TempFolder);
                AssetDatabase.Refresh();
            }
        }

        private T Track<T>(T obj) where T : Object
        {
            tempMemoryObjects.Add(obj);
            return obj;
        }

        private CaseDefinitionSO BuildIsolatedCase(out ClueDefinitionSO clue1, out ClueDefinitionSO clue2, out SuspectDefinitionSO suspect, out InvestigationProgressionSO prog)
        {
            clue1 = Track(ScriptableObject.CreateInstance<ClueDefinitionSO>());
            clue1.clueId = "C_Test_1";
            clue1.displayName = "Test Clue 1";
            clue1.authoringStatus = AuthoringStatus.Complete;

            clue2 = Track(ScriptableObject.CreateInstance<ClueDefinitionSO>());
            clue2.clueId = "C_Test_2";
            clue2.displayName = "Test Clue 2";
            clue2.authoringStatus = AuthoringStatus.Complete;

            suspect = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            suspect.suspectId = "TestSuspectPhoto";
            suspect.displayName = "Test Suspect";
            suspect.boardIndex = 0;

            prog = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            prog.culpritSuspectId = "TestSuspectPhoto";
            prog.requiredDeductionsForVictory = 1;
            prog.victoryMode = VictoryRuleMode.MinimumDeductionCount;

            var caseDef = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            caseDef.caseId = "TestCase";
            caseDef.clues = new List<ClueDefinitionSO> { clue1, clue2 };
            caseDef.suspects = new List<SuspectDefinitionSO> { suspect };
            caseDef.progression = prog;
            return caseDef;
        }

        // 1. Creating and editing deduction definitions
        [Test]
        public void CreateAndEditDeductionRule_SetsAndUpdatesAllAuthoringFields()
        {
            CluePrefabRegistryUtility.EnsureFolderExists(TempFolder);
            var rule = ScriptableObject.CreateInstance<DeductionRuleSO>();
            rule.deductionId = "test_ded_01";
            rule.title = "Poison Vial Connection";
            rule.description = "Links vial to kitchen key.";
            rule.clueAId = "C_Test_1";
            rule.clueBId = "C_Test_2";
            rule.additionalClueIds = new List<string> { "C_Extra_3" };
            rule.requirementMode = DeductionRequirementMode.AllRequiredClues;
            rule.targetSuspectId = "TestSuspectPhoto";
            rule.boardIndex = 1;
            rule.diaryEntry = "The kitchen key fits the cabinet.";
            rule.successFeedback = "Correct connection!";
            rule.failureFeedback = "Those don't match.";
            rule.requiredForVictory = false;
            rule.optionalDialogueGroupId = "DLG_TEST_01";
            rule.enableCorrectDialogue = true;

            string assetPath = $"{TempFolder}/Deduction_Test01.asset";
            AssetDatabase.CreateAsset(rule, assetPath);
            AssetDatabase.SaveAssets();

            var reloaded = AssetDatabase.LoadAssetAtPath<DeductionRuleSO>(assetPath);
            Assert.IsNotNull(reloaded);
            Assert.AreEqual("test_ded_01", reloaded.deductionId);
            Assert.AreEqual("Poison Vial Connection", reloaded.title);
            Assert.AreEqual(DeductionRequirementMode.AllRequiredClues, reloaded.requirementMode);
            Assert.AreEqual(1, reloaded.additionalClueIds.Count);
            Assert.AreEqual("C_Extra_3", reloaded.additionalClueIds[0]);
            Assert.IsFalse(reloaded.requiredForVictory);
            Assert.AreEqual("DLG_TEST_01", reloaded.optionalDialogueGroupId);
        }

        // 2. Preserving stable deduction IDs (all 15 migrated rules)
        [Test]
        public void ProductionCase_HasAll15LegacyDeductionRules_WithStableIds()
        {
            Assert.IsNotNull(productionCase, "Case_RajappanMurder.asset missing.");
            Assert.AreEqual(15, productionCase.deductions.Count);

            var expectedIds = new[]
            {
                "b_mc_1", "b_mc_2", "b_mc_3", "b_mc_4", "b_mc_5",
                "m_mc_1", "m_mc_2", "m_mc_3", "m_mc_4", "m_mc_5",
                "mm_mc_1", "mm_mc_2", "mm_mc_3", "mm_mc_4", "mm_mc_5"
            };

            var actualIds = productionCase.deductions.Where(d => d != null).Select(d => d.deductionId).ToList();
            foreach (string id in expectedIds)
                CollectionAssert.Contains(actualIds, id, $"Missing migrated rule '{id}'.");

            foreach (var rule in productionCase.deductions)
            {
                var issues = DeductionValidator.ValidateRule(rule, productionCase.deductions, productionCase);
                Assert.IsFalse(issues.Any(i => i.severity == DeductionValidationSeverity.Error),
                    $"Production deduction '{rule.deductionId}' should have zero validation errors, got: " +
                    string.Join("; ", issues.Select(x => $"{x.code}:{x.message}")));
            }
        }

        // 3. Valid and invalid clue references
        [Test]
        public void Validator_FlagsInvalidClueReferences_WithoutModifyingRule()
        {
            var caseDef = BuildIsolatedCase(out _, out _, out _, out _);

            var validRule = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            validRule.deductionId = "valid_1";
            validRule.title = "Valid";
            validRule.clueAId = "C_Test_1";
            validRule.clueBId = "C_Test_2";
            validRule.targetSuspectId = "TestSuspectPhoto";
            validRule.diaryEntry = "Diary text.";

            var invalidRule = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            invalidRule.deductionId = "bad_clue_ref";
            invalidRule.title = "Bad Ref";
            invalidRule.clueAId = "NON_EXISTENT_CLUE";
            invalidRule.clueBId = "C_Test_2";
            invalidRule.targetSuspectId = "TestSuspectPhoto";
            invalidRule.diaryEntry = "Diary text.";

            var rules = new List<DeductionRuleSO> { validRule, invalidRule };
            Assert.IsFalse(DeductionValidator.ValidateRule(validRule, rules, caseDef).Any(i => i.code == "CLUE_NOT_IN_CASE"));

            var badIssues = DeductionValidator.ValidateRule(invalidRule, rules, caseDef);
            Assert.IsTrue(badIssues.Any(i => i.code == "CLUE_NOT_IN_CASE" && i.severity == DeductionValidationSeverity.Error));
            Assert.AreEqual("NON_EXISTENT_CLUE", invalidRule.clueAId, "Validator must never repair invalid data.");
        }

        // 4. Valid and invalid target suspect references
        [Test]
        public void Validator_FlagsMissingAndUnknownTargetSuspect()
        {
            var caseDef = BuildIsolatedCase(out _, out _, out _, out _);

            var missingSusp = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            missingSusp.deductionId = "d_no_susp";
            missingSusp.title = "No Suspect";
            missingSusp.clueAId = "C_Test_1";
            missingSusp.clueBId = "C_Test_2";
            missingSusp.targetSuspectId = "";
            missingSusp.diaryEntry = "Ok";

            var unknownSusp = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            unknownSusp.deductionId = "d_bad_susp";
            unknownSusp.title = "Unknown Suspect";
            unknownSusp.clueAId = "C_Test_1";
            unknownSusp.clueBId = "C_Test_2";
            unknownSusp.targetSuspectId = "GhostSuspectPhoto";
            unknownSusp.diaryEntry = "Ok";

            var rules = new List<DeductionRuleSO> { missingSusp, unknownSusp };
            Assert.IsTrue(DeductionValidator.ValidateRule(missingSusp, rules, caseDef).Any(i => i.code == "MISSING_TARGET_SUSPECT"));
            Assert.IsTrue(DeductionValidator.ValidateRule(unknownSusp, rules, caseDef).Any(i => i.code == "SUSPECT_NOT_IN_CASE"));
        }

        // 5. Duplicate deduction ID detection
        [Test]
        public void Validator_DetectsDuplicateDeductionIds()
        {
            var caseDef = BuildIsolatedCase(out _, out _, out _, out _);

            var r1 = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            r1.deductionId = "dup_id";
            r1.title = "Rule A";
            r1.clueAId = "C_Test_1";
            r1.clueBId = "C_Test_2";
            r1.targetSuspectId = "TestSuspectPhoto";
            r1.diaryEntry = "Text";

            var r2 = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            r2.deductionId = "dup_id";
            r2.title = "Rule B";
            r2.clueAId = "C_Test_1";
            r2.clueBId = "TestSuspectPhoto";
            r2.targetSuspectId = "TestSuspectPhoto";
            r2.diaryEntry = "Text";

            var rules = new List<DeductionRuleSO> { r1, r2 };
            Assert.IsTrue(DeductionValidator.ValidateRule(r1, rules, caseDef).Any(i => i.code == "DUPLICATE_DEDUCTION_ID"));
            Assert.IsTrue(DeductionValidator.ValidateRule(r2, rules, caseDef).Any(i => i.code == "DUPLICATE_DEDUCTION_ID"));
        }

        // 6. Required clue & duplicate clue validation
        [Test]
        public void Validator_FlagsMissingRequiredCluesAndDuplicateClueSelfLinks()
        {
            var caseDef = BuildIsolatedCase(out _, out _, out _, out _);

            var missingClueB = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            missingClueB.deductionId = "d_missing_b";
            missingClueB.title = "Missing B";
            missingClueB.clueAId = "C_Test_1";
            missingClueB.clueBId = "";
            missingClueB.targetSuspectId = "TestSuspectPhoto";
            missingClueB.diaryEntry = "Ok";

            var dupSelf = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            dupSelf.deductionId = "d_dup_clue";
            dupSelf.title = "Dup Clue";
            dupSelf.clueAId = "C_Test_1";
            dupSelf.clueBId = "C_Test_1";
            dupSelf.targetSuspectId = "TestSuspectPhoto";
            dupSelf.diaryEntry = "Ok";

            var rules = new List<DeductionRuleSO> { missingClueB, dupSelf };
            Assert.IsTrue(DeductionValidator.ValidateRule(missingClueB, rules, caseDef).Any(i => i.code == "MISSING_REQUIRED_CLUE"));
            Assert.IsTrue(DeductionValidator.ValidateRule(dupSelf, rules, caseDef).Any(i => i.code == "DUPLICATE_CLUE_REQUIREMENT"));
        }

        // 7. Condition reference & unsatisfiable rule validation
        [Test]
        public void Validator_FlagsInvalidConditionRefsAndSelfDeadlock()
        {
            var caseDef = BuildIsolatedCase(out _, out _, out _, out _);

            var rule = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            rule.deductionId = "d_cond";
            rule.title = "Conditional Rule";
            rule.clueAId = "C_Test_1";
            rule.clueBId = "C_Test_2";
            rule.targetSuspectId = "TestSuspectPhoto";
            rule.diaryEntry = "Ok";
            rule.validityConditions = new List<DeductionCondition>
            {
                new DeductionCondition { conditionType = "DeductionCompleted", targetId = "d_cond" },
                new DeductionCondition { conditionType = "ClueDiscovered", targetId = "UNKNOWN_CLUE_XYZ" }
            };

            var issues = DeductionValidator.ValidateRule(rule, new[] { rule }, caseDef);
            Assert.IsTrue(issues.Any(i => i.code == "UNSATISFIABLE_RULE" && i.severity == DeductionValidationSeverity.Error));
            Assert.IsTrue(issues.Any(i => i.code == "INVALID_CONDITION_REF"));
        }

        // 8. Victory condition validation
        [Test]
        public void Validator_ChecksVictoryConfigurationBoundsAndCulprit()
        {
            var caseDef = BuildIsolatedCase(out _, out _, out _, out var prog);
            var singleRule = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            singleRule.deductionId = "d_one";

            // Count exceeds available rules
            prog.victoryMode = VictoryRuleMode.MinimumDeductionCount;
            prog.requiredDeductionsForVictory = 5;
            var issuesTooHigh = DeductionValidator.ValidateCaseVictoryConfig(caseDef, new[] { singleRule });
            Assert.IsTrue(issuesTooHigh.Any(i => i.code == "INVALID_VICTORY_CONFIG" && i.severity == DeductionValidationSeverity.Error));

            // Valid threshold
            prog.requiredDeductionsForVictory = 1;
            var issuesOk = DeductionValidator.ValidateCaseVictoryConfig(caseDef, new[] { singleRule });
            Assert.AreEqual(0, issuesOk.Count);

            // Empty culprit
            prog.culpritSuspectId = "";
            var issuesNoCulprit = DeductionValidator.ValidateCaseVictoryConfig(caseDef, new[] { singleRule });
            Assert.IsTrue(issuesNoCulprit.Any(i => i.code == "INVALID_VICTORY_CONFIG"));
        }

        // 9. Serialization and persistence across reload
        [Test]
        public void SerializationAndPersistence_PreservesConditionsAndVictorySettings()
        {
            CluePrefabRegistryUtility.EnsureFolderExists(TempFolder);
            string dedPath = $"{TempFolder}/Deduction_Persist.asset";
            string progPath = $"{TempFolder}/Progression_Persist.asset";

            var prog = ScriptableObject.CreateInstance<InvestigationProgressionSO>();
            prog.victoryMode = VictoryRuleMode.SpecificRequiredDeductionIds;
            prog.culpritSuspectId = "YoungestSonPhoto";
            prog.requiredDeductionsForVictory = 12;
            prog.requiredDeductionIds = new List<string> { "b_mc_1", "m_mc_2" };
            AssetDatabase.CreateAsset(prog, progPath);

            var rule = ScriptableObject.CreateInstance<DeductionRuleSO>();
            rule.deductionId = "persist_rule";
            rule.title = "Persistent Rule";
            rule.progressionAsset = prog;
            rule.validityConditions = new List<DeductionCondition>
            {
                new DeductionCondition { conditionType = "ClueDiscovered", targetId = "Y_MC-1", requiredValue = "true" }
            };
            rule.unlockEventIds = new List<string> { "EVT_1" };
            AssetDatabase.CreateAsset(rule, dedPath);
            AssetDatabase.SaveAssets();

            EditorUtility.UnloadUnusedAssetsImmediate();

            var loadedRule = AssetDatabase.LoadAssetAtPath<DeductionRuleSO>(dedPath);
            var loadedProg = AssetDatabase.LoadAssetAtPath<InvestigationProgressionSO>(progPath);
            Assert.IsNotNull(loadedRule);
            Assert.IsNotNull(loadedProg);
            Assert.AreEqual("persist_rule", loadedRule.deductionId);
            Assert.AreEqual(loadedProg, loadedRule.progressionAsset);
            Assert.AreEqual(1, loadedRule.validityConditions.Count);
            Assert.AreEqual("Y_MC-1", loadedRule.validityConditions[0].targetId);
            Assert.AreEqual(VictoryRuleMode.SpecificRequiredDeductionIds, loadedProg.victoryMode);
            CollectionAssert.AreEqual(new[] { "b_mc_1", "m_mc_2" }, loadedProg.requiredDeductionIds);
        }

        // 10. Deduction Browser search, filtering, and sorting
        [Test]
        public void DeductionBrowser_SearchFilterAndSort_WorksOnProductionCase()
        {
            var ctx = new InvestigationDesignerDataContext();
            ctx.Refresh();

            Assert.GreaterOrEqual(ctx.AllDeductions.Count, 15);

            // Filter by suspect EldestSonPhoto (should return b_mc_1..5)
            var eldestOnly = ctx.FilterDeductions("", "EldestSonPhoto", 0, 0, 0);
            Assert.AreEqual(5, eldestOnly.Count);
            Assert.IsTrue(eldestOnly.All(d => d.targetSuspectId == "EldestSonPhoto"));

            // Search by clue ID "M_MC-3"
            var searchM3 = ctx.FilterDeductions("M_MC-3", "ALL", 0, 0, 0);
            Assert.IsTrue(searchM3.Any(d => d.deductionId == "m_mc_3"));

            // Sort by Title ascending
            var sortedByTitle = ctx.FilterDeductions("", "MaidPhoto", 0, 0, 1);
            Assert.AreEqual(5, sortedByTitle.Count);
            for (int i = 1; i < sortedByTitle.Count; i++)
            {
                string prev = string.IsNullOrEmpty(sortedByTitle[i - 1].title) ? sortedByTitle[i - 1].deductionId : sortedByTitle[i - 1].title;
                string curr = string.IsNullOrEmpty(sortedByTitle[i].title) ? sortedByTitle[i].deductionId : sortedByTitle[i].title;
                Assert.LessOrEqual(string.Compare(prev, curr, System.StringComparison.OrdinalIgnoreCase), 0);
            }
        }

        [Test]
        public void Window_SwitchesToDeductionsSection_WithoutErrors()
        {
            var wnd = EditorWindow.GetWindow<InvestigationDesignerWindow>();
            try
            {
                wnd.SwitchSection("Deductions");
                Assert.NotNull(wnd.rootVisualElement);
            }
            finally
            {
                wnd.Close();
            }
        }

        // 11 & 12 & 13 & 14. Graph synchronization (create, update sync, remove node preserves SO, deleted SO warning)
        [Test]
        public void GraphSync_CreatesSyncsAndPreservesDeductionRuleSO_AndWarnsOnDeletedRef()
        {
            CluePrefabRegistryUtility.EnsureFolderExists(TempFolder);
            string dedPath = $"{TempFolder}/Deduction_GraphSync.asset";
            string graphPath = $"{TempFolder}/Graph_Sync.asset";

            var rule = ScriptableObject.CreateInstance<DeductionRuleSO>();
            rule.deductionId = "sync_ded_1";
            rule.title = "Original Deduction Title";
            rule.clueAId = "B_MC-1";
            rule.clueBId = "EldestSonPhoto";
            rule.targetSuspectId = "EldestSonPhoto";
            AssetDatabase.CreateAsset(rule, dedPath);

            var graph = ScriptableObject.CreateInstance<InvestigationGraphSO>();
            AssetDatabase.CreateAsset(graph, graphPath);
            AssetDatabase.SaveAssets();

            var controller = new InvestigationGraphController();
            controller.Bind(graph, null);

            // Create node from DeductionRuleSO
            var node = controller.EnsureDeductionNode(rule);
            Assert.IsNotNull(node);
            Assert.AreEqual(InvestigationNodeType.Deduction, node.nodeType);
            Assert.AreEqual(rule, node.deductionAsset);
            Assert.AreEqual("Original Deduction Title", node.title);

            // Sync updated DeductionRuleSO metadata back to Graph node
            rule.title = "Updated Deduction Title";
            controller.SyncNodesForDeduction(rule);
            Assert.AreEqual("Updated Deduction Title", node.title);

            // Removing node from Graph must NOT delete DeductionRuleSO asset
            controller.RemoveNodeAndConnectedEdges(node.nodeGuid);
            Assert.AreEqual(0, graph.nodes.Count);
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<DeductionRuleSO>(dedPath),
                "Deleting graph node must never delete DeductionRuleSO asset.");

            // Re-add node, then delete asset -> validator must flag missing/outdated reference
            var node2 = controller.EnsureDeductionNode(rule);
            Assert.IsNotNull(node2);
            AssetDatabase.DeleteAsset(dedPath);
            AssetDatabase.Refresh();

            var graphIssues = InvestigationGraphValidator.Validate(graph, null);
            Assert.IsTrue(graphIssues.Any(i => i.code == "OUTDATED_DEDUCTION_REF" && i.nodeGuid == node2.nodeGuid),
                "Expected OUTDATED_DEDUCTION_REF warning/error when referenced DeductionRuleSO asset is deleted.");
        }

        // 15. Undo/Redo for deduction edits
        [Test]
        public void UndoRedo_RevertsAndRestoresDeductionEdits()
        {
            var rule = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            rule.deductionId = "undo_ded";
            rule.title = "Before Undo";
            rule.requiredForVictory = true;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.RecordObject(rule, "Edit Deduction Rule");
            rule.title = "After Edit";
            rule.requiredForVictory = false;
            Undo.CollapseUndoOperations(group);

            Assert.AreEqual("After Edit", rule.title);
            Assert.IsFalse(rule.requiredForVictory);

            Undo.PerformUndo();
            Assert.AreEqual("Before Undo", rule.title);
            Assert.IsTrue(rule.requiredForVictory);

            Undo.PerformRedo();
            Assert.AreEqual("After Edit", rule.title);
            Assert.IsFalse(rule.requiredForVictory);
        }

        // 16. PlayerPrefs / existing save formats remain untouched
        [Test]
        public void DeductionAuthoringAndValidation_DoesNotTouchPlayerPrefs()
        {
            const string cluesKey = "DiscoveredClues_Save";
            const string boardKey = "DetectiveBoardSaveData";
            bool hadClues = PlayerPrefs.HasKey(cluesKey);
            string prevClues = hadClues ? PlayerPrefs.GetString(cluesKey) : null;
            bool hadBoard = PlayerPrefs.HasKey(boardKey);
            string prevBoard = hadBoard ? PlayerPrefs.GetString(boardKey) : null;

            try
            {
                PlayerPrefs.SetString(cluesKey, "SENTINEL_CLUE");
                PlayerPrefs.SetString(boardKey, "{\"sentinel\":true}");

                var ctx = new InvestigationDesignerDataContext();
                ctx.Refresh();
                foreach (var d in ctx.AllDeductions)
                    ctx.ValidateDeduction(d);
                ctx.ValidateVictoryConfig();

                Assert.AreEqual("SENTINEL_CLUE", PlayerPrefs.GetString(cluesKey));
                Assert.AreEqual("{\"sentinel\":true}", PlayerPrefs.GetString(boardKey));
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
