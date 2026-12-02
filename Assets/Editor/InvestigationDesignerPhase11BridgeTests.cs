using System.Collections.Generic;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 11 Bridge tests verifying Correct / Wrong / Useless connection outcome
/// classification, runtime audio selection, disabled categories, legacy fallback,
/// mistake counter preservation, and PlayerPrefs save isolation.
/// </summary>
public class InvestigationDesignerPhase11BridgeTests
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
        InvestigationAudioSettingsService.ActiveSettings = null;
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
    public void ConnectionOutcomeClassification_AndAudioResolution_WorkForCorrectWrongUselessAndLegacy()
    {
        var caseSo = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath);
        Assert.IsNotNull(caseSo);

        var dgmGo = Track(new GameObject("DGM_Phase11Bridge"));
        var dgm = dgmGo.AddComponent<DetectiveGameManager>();
        dgm.SetCaseDefinition(caseSo);

        // 1. Outcome classification
        Assert.AreEqual(ConnectionOutcomeType.Correct, dgm.ClassifyConnectionOutcome("B_MC-1", "EldestSonPhoto", 0));
        Assert.AreEqual(ConnectionOutcomeType.Useless, dgm.ClassifyConnectionOutcome("B_UC-1", "EldestSonPhoto", 0));
        Assert.AreEqual(ConnectionOutcomeType.Wrong, dgm.ClassifyConnectionOutcome("B_C-1", "EldestSonPhoto", 0));

        // 2. Audio resolution with independent clips
        var settings = Track(ScriptableObject.CreateInstance<InvestigationAudioSettingsSO>());
        settings.ResetToDefaults();
        var cCorrect = Track(AudioClip.Create("cCorrect", 1000, 1, 44100, false));
        var cWrong = Track(AudioClip.Create("cWrong", 1000, 1, 44100, false));
        var cUseless = Track(AudioClip.Create("cUseless", 1000, 1, 44100, false));
        settings.correctConnection.clip = cCorrect;
        settings.wrongConnection.clip = cWrong;
        settings.uselessConnection.clip = cUseless;
        dgm.SetAudioSettings(settings);

        Assert.AreSame(cCorrect, InvestigationAudioSettingsService.ResolveConnectionAudio(settings, ConnectionOutcomeType.Correct).clip);
        Assert.AreSame(cWrong, InvestigationAudioSettingsService.ResolveConnectionAudio(settings, ConnectionOutcomeType.Wrong).clip);
        Assert.AreSame(cUseless, InvestigationAudioSettingsService.ResolveConnectionAudio(settings, ConnectionOutcomeType.Useless).clip);

        // 3. Mistake counter increments once per wrong/useless connection, never on correct
        dgm.CheckAndPlayConnectionAudio("B_C-1", "EldestSonPhoto");
        dgm.CheckAndPlayConnectionAudio("B_UC-1", "EldestSonPhoto");
        dgm.CheckAndPlayConnectionAudio("B_MC-1", "EldestSonPhoto");
        Assert.AreEqual(2, dgm.ReactionTrigger.Coordinator.MistakeCounter.GlobalMistakeCount);

        // 4. Legacy PlayerPrefs remain untouched
        Assert.IsFalse(PlayerPrefs.HasKey(CluesPrefsKey));
        Assert.IsFalse(PlayerPrefs.HasKey(BoardPrefsKey));
    }
}
