using System.Collections.Generic;
using System.Reflection;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class InvestigationDesignerPhase4BridgeTests
{
    private const string CaseAssetPath = "Assets/InvestigationDesigner/Data/Case_RajappanMurder.asset";
    private const string CluesPrefsKey = "DiscoveredClues_Save";
    private const string BoardPrefsKey = "DetectiveBoardSaveData";

    private string backupCluesSave;
    private bool hadCluesSave;
    private string backupBoardSave;
    private bool hadBoardSave;

    private readonly List<Object> tempUnityObjects = new List<Object>();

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
        foreach (Object obj in tempUnityObjects)
        {
            if (obj != null) Object.DestroyImmediate(obj);
        }
        tempUnityObjects.Clear();

        ClueManager.ClearDiscoveredClues();
        if (hadCluesSave) PlayerPrefs.SetString(CluesPrefsKey, backupCluesSave);
        else PlayerPrefs.DeleteKey(CluesPrefsKey);

        if (hadBoardSave) PlayerPrefs.SetString(BoardPrefsKey, backupBoardSave);
        else PlayerPrefs.DeleteKey(BoardPrefsKey);

        PlayerPrefs.Save();
    }

    private CaseDefinitionSO CloneCaseWithSharedClue(string sharedClueId)
    {
        var source = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath);
        Assert.IsNotNull(source);

        var clonedCase = Object.Instantiate(source);
        tempUnityObjects.Add(clonedCase);
        clonedCase.clues = new List<ClueDefinitionSO>();

        foreach (var c in source.clues)
        {
            if (c == null) continue;
            var cCopy = Object.Instantiate(c);
            tempUnityObjects.Add(cCopy);
            if (cCopy.clueId == sharedClueId)
            {
                cCopy.visibilityOverride = ClueVisibilityOverride.ShowOnAllSuspectBoards;
            }
            clonedCase.clues.Add(cCopy);
        }
        return clonedCase;
    }

    [Test]
    public void SharedDiscoveredClue_AppearsAcrossBoards_WithoutDuplicateCardsOrDiscoveryRecords()
    {
        CaseDefinitionSO testCase = CloneCaseWithSharedClue("B_MC-1");

        // Build minimal HUDCanvas + Board + BagContent hierarchy
        var hud = new GameObject("HUDCanvas");
        tempUnityObjects.Add(hud);
        hud.AddComponent<Canvas>();

        var board = new GameObject("Board");
        tempUnityObjects.Add(board);
        board.transform.SetParent(hud.transform, false);
        board.AddComponent<RectTransform>();

        var bagTray = new GameObject("BagTray");
        tempUnityObjects.Add(bagTray);
        bagTray.transform.SetParent(hud.transform, false);
        bagTray.AddComponent<RectTransform>();

        var viewport = new GameObject("Viewport");
        tempUnityObjects.Add(viewport);
        viewport.transform.SetParent(bagTray.transform, false);
        viewport.AddComponent<RectTransform>();

        var bagContent = new GameObject("BagContent");
        tempUnityObjects.Add(bagContent);
        bagContent.transform.SetParent(viewport.transform, false);
        bagContent.AddComponent<RectTransform>();

        var dgmGo = new GameObject("DetectiveGameManager_P4Test");
        tempUnityObjects.Add(dgmGo);
        var dgm = dgmGo.AddComponent<DetectiveGameManager>();

        // Set instance and case
        typeof(DetectiveGameManager).GetProperty("Instance")?.SetValue(null, dgm);
        dgm.SetCaseDefinition(testCase);

        // Wire bagContentPanel & bagTray & boardStates via reflection for isolated EditMode verification
        typeof(DetectiveGameManager).GetField("hudCanvas", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(dgm, hud);
        typeof(DetectiveGameManager).GetField("bagTray", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(dgm, bagTray);
        typeof(DetectiveGameManager).GetField("bagContentPanel", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(dgm, bagContent);

        var boardStatesField = typeof(DetectiveGameManager).GetField("boardStates", BindingFlags.NonPublic | BindingFlags.Instance);
        var boardStates = boardStatesField?.GetValue(dgm) as List<DetectiveGameManager.BoardState>;
        Assert.IsNotNull(boardStates);
        boardStates.Clear();
        boardStates.Add(new DetectiveGameManager.BoardState { suspectId = "EldestSonPhoto" });
        boardStates.Add(new DetectiveGameManager.BoardState { suspectId = "MaidPhoto" });
        boardStates.Add(new DetectiveGameManager.BoardState { suspectId = "ManagerPhoto" });
        boardStates.Add(new DetectiveGameManager.BoardState { suspectId = "YoungestSonPhoto" });

        // Discover B_MC-1 once
        ClueManager.RecordClueDiscovered("B_MC-1");
        Assert.AreEqual(1, ClueManager.GetDiscoveredClues().Count);

        dgm.SyncDiscoveredClues();
        Assert.AreEqual(1, CountCardsNamed(hud.transform, "B_MC-1"), "Must create exactly 1 UI card.");

        // Switch to Maid's board (1) and back to Eldest Son's board (0)
        dgm.SwitchBoard(1);
        Assert.IsTrue(DetectiveGameManager.DoesClueBelongToBoard("B_MC-1", 1), "Shared clue should be visible on Maid's board.");
        Assert.IsFalse(dgm.IsCardCorrectForBoard("B_MC-1", 1), "Shared clue ownership must remain EldestSonPhoto (board 0), NOT Maid.");
        Assert.IsFalse(dgm.IsConnectionCorrectForActiveBoard("B_MC-1", "MaidPhoto", 1), "Cross-suspect connection must remain invalid.");
        Assert.AreEqual(1, CountCardsNamed(hud.transform, "B_MC-1"), "Board switch must not duplicate UI cards.");
        Assert.AreEqual(1, ClueManager.GetDiscoveredClues().Count, "Board switch must not duplicate discovery records.");

        dgm.SwitchBoard(0);
        Assert.IsTrue(dgm.IsCardCorrectForBoard("B_MC-1", 0));
        Assert.IsTrue(dgm.IsConnectionCorrectForActiveBoard("B_MC-1", "EldestSonPhoto", 0));
        Assert.AreEqual(1, CountCardsNamed(hud.transform, "B_MC-1"));
    }

    private static int CountCardsNamed(Transform root, string cardName)
    {
        int count = 0;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == cardName) count++;
        }
        return count;
    }
}
