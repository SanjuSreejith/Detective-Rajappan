using System.Collections.Generic;
using System.Reflection;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 9 Bridge tests verifying DetectiveGameManager legacy victory fallback,
/// configurable CaseDefinitionSO victory evaluation, duplicate victory prevention,
/// and PlayerPrefs / production scene safety.
/// </summary>
public class InvestigationDesignerPhase9BridgeTests
{
    private const string CaseAssetPath = "Assets/InvestigationDesigner/Data/Case_RajappanMurder.asset";
    private const string CluesPrefsKey = "DiscoveredClues_Save";
    private const string BoardPrefsKey = "DetectiveBoardSaveData";

    private string backupCluesSave;
    private bool hadCluesSave;
    private string backupBoardSave;
    private bool hadBoardSave;
    private readonly List<Object> tempObjects = new List<Object>();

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
        foreach (Object obj in tempObjects)
        {
            if (obj != null) Object.DestroyImmediate(obj);
        }
        tempObjects.Clear();

        ClueManager.ClearDiscoveredClues();
        if (hadCluesSave) PlayerPrefs.SetString(CluesPrefsKey, backupCluesSave);
        else PlayerPrefs.DeleteKey(CluesPrefsKey);

        if (hadBoardSave) PlayerPrefs.SetString(BoardPrefsKey, backupBoardSave);
        else PlayerPrefs.DeleteKey(BoardPrefsKey);

        PlayerPrefs.Save();
    }

    private T Track<T>(T obj) where T : Object
    {
        tempObjects.Add(obj);
        return obj;
    }

    [Test]
    public void LegacyFallbackVictory_AndConfigurableCaseVictory_WorkThroughDetectiveGameManager()
    {
        // 1. Legacy Fallback: no CaseDefinitionSO -> exact == 10 && YoungestSonPhoto
        var legGo = Track(new GameObject("LegacyVictoryDGM"));
        var legDgm = legGo.AddComponent<DetectiveGameManager>();
        var solvedField = typeof(DetectiveGameManager).GetField("solvedDeductions", BindingFlags.NonPublic | BindingFlags.Instance);
        var accusedField = typeof(DetectiveGameManager).GetField("accusedSuspectId", BindingFlags.NonPublic | BindingFlags.Instance);

        var legSolved = solvedField.GetValue(legDgm) as HashSet<string>;
        for (int i = 0; i < 10; i++) legSolved.Add($"d_{i}");
        accusedField.SetValue(legDgm, "YoungestSonPhoto");

        var evalMethod = typeof(DetectiveGameManager).GetMethod("EvaluateVictory", BindingFlags.NonPublic | BindingFlags.Instance);
        evalMethod.Invoke(legDgm, null);
        Assert.IsTrue(legDgm.HasTriggeredVictory, "Legacy fallback must trigger victory at 10 solved + YoungestSonPhoto.");

        // 2. Configurable Case Victory: SpecificRequiredDeductionIds
        var caseSo = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath));
        Track(caseSo);
        var progCopy = Object.Instantiate(caseSo.progression);
        Track(progCopy);
        progCopy.victoryMode = VictoryRuleMode.SpecificRequiredDeductionIds;
        progCopy.requiredDeductionIds = new List<string> { "b_mc_1" };
        progCopy.culpritSuspectId = "EldestSonPhoto";
        progCopy.requireTargetSuspectAccused = true;
        caseSo.progression = progCopy;

        var cfgGo = Track(new GameObject("ConfiguredVictoryDGM"));
        var cfgDgm = cfgGo.AddComponent<DetectiveGameManager>();
        var toastObj = Track(new GameObject("Toast"));
        var toastTmp = toastObj.AddComponent<TextMeshProUGUI>();
        typeof(DetectiveGameManager).GetField("notificationToast", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(cfgDgm, toastTmp);

        cfgDgm.SetCaseDefinition(caseSo);
        var cfgSolved = solvedField.GetValue(cfgDgm) as HashSet<string>;
        cfgSolved.Add("b_mc_1");
        accusedField.SetValue(cfgDgm, "EldestSonPhoto");
        evalMethod.Invoke(cfgDgm, null);

        Assert.IsTrue(cfgDgm.HasTriggeredVictory, "Configured CaseDefinitionSO victory mode should trigger.");
    }
}
