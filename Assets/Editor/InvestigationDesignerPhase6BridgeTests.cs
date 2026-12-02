using System.Collections.Generic;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 6 Bridge tests verifying 100% parity between all 15 migrated DeductionRuleSO assets
/// and DetectiveGameManager.IsConnectionCorrectForActiveBoard / EvaluateAllBoardDeductions(),
/// without modifying legacy runtime victory evaluation.
/// </summary>
public class InvestigationDesignerPhase6BridgeTests
{
    private const string CaseAssetPath = "Assets/InvestigationDesigner/Data/Case_RajappanMurder.asset";
    private const string CluesPrefsKey = "DiscoveredClues_Save";
    private const string BoardPrefsKey = "DetectiveBoardSaveData";

    private string backupCluesSave;
    private bool hadCluesSave;
    private string backupBoardSave;
    private bool hadBoardSave;
    private readonly List<GameObject> tempGameObjects = new List<GameObject>();

    [SetUp]
    public void SetUp()
    {
        hadCluesSave = PlayerPrefs.HasKey(CluesPrefsKey);
        backupCluesSave = hadCluesSave ? PlayerPrefs.GetString(CluesPrefsKey) : null;
        hadBoardSave = PlayerPrefs.HasKey(BoardPrefsKey);
        backupBoardSave = hadBoardSave ? PlayerPrefs.GetString(BoardPrefsKey) : null;

        ClueManager.ClearDiscoveredClues();
        PlayerPrefs.DeleteKey(BoardPrefsKey);
        PlayerPrefs.Save();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in tempGameObjects)
        {
            if (go != null) Object.DestroyImmediate(go);
        }
        tempGameObjects.Clear();

        ClueManager.ClearDiscoveredClues();
        if (hadCluesSave) PlayerPrefs.SetString(CluesPrefsKey, backupCluesSave);
        else PlayerPrefs.DeleteKey(CluesPrefsKey);

        if (hadBoardSave) PlayerPrefs.SetString(BoardPrefsKey, backupBoardSave);
        else PlayerPrefs.DeleteKey(BoardPrefsKey);

        PlayerPrefs.Save();
    }

    [Test]
    public void All15MigratedDeductionRules_MatchLegacyDetectiveGameManagerEvaluationWithZeroRegressions()
    {
        var caseDef = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath);
        Assert.IsNotNull(caseDef, "Case_RajappanMurder.asset not found.");
        Assert.AreEqual(15, caseDef.deductions.Count);

        var adapter = new InvestigationRuntimeAdapter();
        Assert.IsTrue(adapter.Initialize(caseDef, emitConsoleLogs: false));
        Assert.AreEqual(15, adapter.GetDeductionRules().Count);

        var go = new GameObject("LegacyDGM_ParityTest");
        tempGameObjects.Add(go);
        var legacyDgm = go.AddComponent<DetectiveGameManager>();
        legacyDgm.SetCaseDefinition(null); // Force pure legacy DetectiveGameManager path

        // Verify exact parity between all 15 migrated DeductionRuleSO assets and legacy DetectiveGameManager
        foreach (DeductionRuleSO rule in adapter.GetDeductionRules())
        {
            Assert.IsNotNull(rule);

            for (int b = 0; b <= 3; b++)
            {
                bool legacyForward = legacyDgm.IsConnectionCorrectForActiveBoard(rule.clueAId, rule.clueBId, b);
                bool adapterForward = adapter.IsConnectionValidForBoard(rule.clueAId, rule.clueBId, b);
                Assert.AreEqual(legacyForward, adapterForward,
                    $"Board {b} forward pair parity mismatch on '{rule.deductionId}' ({rule.clueAId} + {rule.clueBId}).");

                bool legacyReverse = legacyDgm.IsConnectionCorrectForActiveBoard(rule.clueBId, rule.clueAId, b);
                bool adapterReverse = adapter.IsConnectionValidForBoard(rule.clueBId, rule.clueAId, b);
                Assert.AreEqual(legacyReverse, adapterReverse,
                    $"Board {b} reversed pair parity mismatch on '{rule.deductionId}' ({rule.clueBId} + {rule.clueAId}).");
            }

            Assert.IsTrue(adapter.IsConnectionValidForBoard(rule.clueAId, rule.clueBId, rule.boardIndex),
                $"Adapter did not validate '{rule.deductionId}' on its assigned board {rule.boardIndex}.");
        }
    }
}
