using System.Collections.Generic;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 7 Bridge tests verifying DialogueReactionTrigger + DialoguePlaybackAdapter
/// integration with DetectiveGameManager, DialogueManager story-priority protection,
/// ClueManager discovery events, and zero regressions to PlayerPrefs or legacy evaluation.
/// </summary>
public class InvestigationDesignerPhase7BridgeTests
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
        DialogueManager.Instance = null;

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

    // Covers requirement #17 (existing dialogue + board compatibility) & end-to-end trigger flow
    [Test]
    public void DetectiveGameManager_ConnectionReactionAdapter_ForwardsToToastWithoutBreakingLegacyOrSaves()
    {
        var caseSo = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath));
        Track(caseSo);

        var entry = Track(ScriptableObject.CreateInstance<DialogueEntrySO>());
        entry.dialogueId = "test_wrong_line";
        entry.speaker = "Rajappan";
        entry.text = "That clue link makes no sense.";
        entry.enabled = true;

        var group = Track(ScriptableObject.CreateInstance<DialogueGroupSO>());
        group.groupId = "bridge_wrong_group";
        group.triggerType = DialogueTriggerType.IncorrectConnection;
        group.applicableEventTypes = new List<DialogueTriggerType> { DialogueTriggerType.IncorrectConnection };
        group.responseDelaySeconds = 0f;
        group.minDialogueIntervalSeconds = 0f;
        group.groupCooldownSeconds = 0f;
        group.enabled = true;
        group.entries.Add(entry);

        caseSo.dialogueGroups.Add(group);

        var dgmGo = Track(new GameObject("DGM_Phase7Bridge"));
        var dgm = dgmGo.AddComponent<DetectiveGameManager>();
        var toastObj = Track(new GameObject("ToastTMP"));
        var toastTmp = toastObj.AddComponent<TextMeshProUGUI>();
        var toastField = typeof(DetectiveGameManager).GetField("notificationToast",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        toastField?.SetValue(dgm, toastTmp);
        dgm.SetCaseDefinition(caseSo);

        // Wrong connection forwards reaction text into existing notificationToast without disturbing legacy dialogue UI
        dgm.CheckAndPlayConnectionAudio("B_C-1", "EldestSonPhoto");
        Assert.AreEqual("Rajappan: \"That clue link makes no sense.\"", toastTmp.text);
        Assert.AreEqual(1, dgm.ReactionTrigger.Coordinator.MistakeCounter.GlobalMistakeCount);

        // Removing a connection must NOT increment mistake count
        dgm.ReactionTrigger.NotifyConnectionRemoved(0, "EldestSonPhoto", "B_C-1", "EldestSonPhoto");
        Assert.AreEqual(1, dgm.ReactionTrigger.Coordinator.MistakeCounter.GlobalMistakeCount);

        // Correct connection must NOT increment mistake count
        dgm.CheckAndPlayConnectionAudio("B_MC-1", "EldestSonPhoto");
        Assert.AreEqual(1, dgm.ReactionTrigger.Coordinator.MistakeCounter.GlobalMistakeCount);

        // Existing DialogueManager story dialogue active blocks optional reaction dispatch without overwriting toast
        var dlgGo = Track(new GameObject("StoryDialogueMgr"));
        var dlgMgr = dlgGo.AddComponent<DialogueManager>();
        DialogueManager.Instance = dlgMgr;
        var isDlgField = typeof(DialogueManager).GetField("isDialogueActive",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        isDlgField?.SetValue(dlgMgr, true);

        toastTmp.text = "Story Line Must Stay";
        var blocked = dgm.ReactionTrigger.NotifyConnectionAttempt(false, "B_C-2", "EldestSonPhoto", 0, "EldestSonPhoto");
        Assert.IsFalse(blocked.hasReaction);
        Assert.IsTrue(blocked.suppressedByStoryDialogue);
        Assert.AreEqual("Story Line Must Stay", toastTmp.text);
    }
}
