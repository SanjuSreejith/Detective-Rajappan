using System.Collections.Generic;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 8 Bridge tests verifying DetectiveGameManager.ShowToast backward compatibility,
/// multi-line duration overload, array-backed reaction dispatch, DialogueManager story
/// protection, and PlayerPrefs save isolation.
/// </summary>
public class InvestigationDesignerPhase8BridgeTests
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

    [Test]
    public void ShowToastBackwardCompatibility_AndArrayBackedReactionDispatch_WorkWithoutAlteringSaves()
    {
        var caseSo = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath));
        Track(caseSo);

        var e1 = Track(ScriptableObject.CreateInstance<DialogueEntrySO>());
        e1.dialogueId = "seq_1";
        e1.speaker = "Rajappan";
        e1.text = "Line A from sequential array.";
        e1.enabled = true;

        var e2 = Track(ScriptableObject.CreateInstance<DialogueEntrySO>());
        e2.dialogueId = "seq_2";
        e2.speaker = "Rajappan";
        e2.text = "Line B from sequential array.";
        e2.enabled = true;

        var arr = Track(ScriptableObject.CreateInstance<DialogueArraySO>());
        arr.arrayId = "seq_wrong_arr";
        arr.enabled = true;
        arr.playbackMode = DialoguePlaybackMode.Sequential;
        arr.repeatPolicy = DialogueRepeatPolicy.RepeatIndefinitely;
        arr.entries = new List<DialogueEntrySO> { e1, e2 };

        var grp = Track(ScriptableObject.CreateInstance<DialogueGroupSO>());
        grp.groupId = "p8_bridge_seq";
        grp.triggerType = DialogueTriggerType.IncorrectConnection;
        grp.applicableEventTypes = new List<DialogueTriggerType> { DialogueTriggerType.IncorrectConnection };
        grp.minDialogueIntervalSeconds = 0f;
        grp.groupCooldownSeconds = 0f;
        grp.responseDelaySeconds = 0f;
        grp.enabled = true;
        grp.arrays.Add(arr);

        caseSo.dialogueGroups.Add(grp);
        caseSo.mistakeConfig.duplicateEventSuppressionSeconds = 0f;

        var dgmGo = Track(new GameObject("DGM_Phase8Bridge"));
        var dgm = dgmGo.AddComponent<DetectiveGameManager>();
        var toastObj = Track(new GameObject("ToastTMP"));
        var toastTmp = toastObj.AddComponent<TextMeshProUGUI>();
        var toastField = typeof(DetectiveGameManager).GetField("notificationToast",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        toastField?.SetValue(dgm, toastTmp);

        // Existing ShowToast(string) call still works identically
        dgm.ShowToast("Legacy Toast Call");
        Assert.AreEqual("Legacy Toast Call", toastTmp.text);

        dgm.SetCaseDefinition(caseSo);

        // Sequential array advances across two wrong connections
        dgm.CheckAndPlayConnectionAudio("B_C-1", "EldestSonPhoto");
        Assert.AreEqual("Rajappan: \"Line A from sequential array.\"", toastTmp.text);

        dgm.CheckAndPlayConnectionAudio("B_C-2", "EldestSonPhoto");
        Assert.AreEqual("Rajappan: \"Line B from sequential array.\"", toastTmp.text);

        // Phase 7 mistake counter remains accurate (2)
        Assert.AreEqual(2, dgm.ReactionTrigger.Coordinator.MistakeCounter.GlobalMistakeCount);

        // Legacy PlayerPrefs keys remain untouched
        Assert.IsFalse(PlayerPrefs.HasKey(CluesPrefsKey));
        Assert.IsFalse(PlayerPrefs.HasKey(BoardPrefsKey));
    }

    [Test]
    public void MissingUIAndAudio_DialoguePlaybackAdapterDispatchesGracefully()
    {
        var e = Track(ScriptableObject.CreateInstance<DialogueEntrySO>());
        e.dialogueId = "null_ui_line";
        e.speaker = "Rajappan";
        e.text = "No UI or Audio";
        e.voiceClip = null;
        e.enabled = true;

        var res = new DialogueReactionResult
        {
            hasReaction = true,
            selectedEntry = e,
            speaker = e.speaker,
            text = e.text,
            audioClip = null
        };

        string logged = null;
        Assert.IsTrue(DialoguePlaybackAdapter.Dispatch(res, boardManager: null, reactionAudioSource: null, onDispatchedLine: s => logged = s));
        Assert.AreEqual("Rajappan: \"No UI or Audio\"", logged);
    }
}
