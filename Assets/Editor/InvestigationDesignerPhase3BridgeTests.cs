using System.Collections.Generic;
using System.Reflection;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class InvestigationDesignerPhase3BridgeTests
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
            if (go != null)
                Object.DestroyImmediate(go);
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
    public void ClueDataConversion_MatchesLegacyHardcodedDatabaseWith100PercentParity()
    {
        // 1. Legacy database (no CaseDefinitionSO assigned)
        var legacyGo = new GameObject("LegacyDGM_Test");
        tempGameObjects.Add(legacyGo);
        var legacyDgm = legacyGo.AddComponent<DetectiveGameManager>();
        InvokePrivate(legacyDgm, "InitializeClueDatabase");

        // 2. Adapter database (Case_RajappanMurder assigned)
        var caseSo = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath);
        Assert.IsNotNull(caseSo);

        var adapter = new InvestigationRuntimeAdapter();
        Assert.IsTrue(adapter.Initialize(caseSo, emitConsoleLogs: false));

        var adaptedList = new List<ClueData>();
        var adaptedLookup = new Dictionary<string, ClueData>();
        DetectiveCaseBridge.PopulateClueDatabase(adapter, adaptedList, adaptedLookup, null);

        Assert.AreEqual(legacyDgm.clueDatabase.Count, adaptedList.Count, "ClueData count must match 4 suspects + 45 clues.");

        foreach (ClueData legacy in legacyDgm.clueDatabase)
        {
            Assert.IsTrue(adaptedLookup.TryGetValue(legacy.id, out ClueData adapted), $"Missing ClueData for '{legacy.id}'");
            Assert.AreEqual(legacy.displayName, adapted.displayName, $"displayName mismatch on {legacy.id}");
            Assert.AreEqual(legacy.shortDescription, adapted.shortDescription, $"shortDescription mismatch on {legacy.id}");
            Assert.AreEqual(legacy.detailedTranscript, adapted.detailedTranscript, $"detailedTranscript mismatch on {legacy.id}");
            Assert.AreEqual(legacy.discoveryLocation, adapted.discoveryLocation, $"discoveryLocation mismatch on {legacy.id}");
            Assert.AreEqual(legacy.detectiveNotes, adapted.detectiveNotes, $"detectiveNotes mismatch on {legacy.id}");
            Assert.AreEqual(legacy.clueTag, adapted.clueTag, $"clueTag mismatch on {legacy.id}");
            Assert.AreEqual(legacy.isUseless, adapted.isUseless, $"isUseless mismatch on {legacy.id}");
            Assert.AreEqual(legacy.isMainClue, adapted.isMainClue, $"isMainClue mismatch on {legacy.id}");
            Assert.AreEqual(legacy.isSuspect, adapted.isSuspect, $"isSuspect mismatch on {legacy.id}");

            for (int b = 0; b < 4; b++)
            {
                bool legacyBelongs = DetectiveGameManager.DoesClueBelongToBoard(legacy.id, b);
                bool adapterBelongs = adapter.DoesClueBelongToBoard(legacy.id, b);
                Assert.AreEqual(legacyBelongs, adapterBelongs, $"Board {b} ownership mismatch for {legacy.id}");
            }
        }
    }

    [Test]
    public void LegacyFallback_WorksWhenNoCaseDefinitionAssigned()
    {
        var go = new GameObject("FallbackDGM_Test");
        tempGameObjects.Add(go);
        var dgm = go.AddComponent<DetectiveGameManager>();
        InvokePrivate(dgm, "InitializeClueDatabase");

        Assert.IsNull(dgm.RuntimeAdapter);
        Assert.AreEqual(49, dgm.clueDatabase.Count);
        Assert.IsTrue(dgm.IsConnectionCorrectForActiveBoard("B_MC-1", "EldestSonPhoto", 0));
        Assert.IsFalse(dgm.IsConnectionCorrectForActiveBoard("B_C-1", "EldestSonPhoto", 0));
    }

    [Test]
    public void SaveCompatibility_LoadsExistingPlayerPrefsWithoutOverwriting()
    {
        // Seed existing legacy save format in PlayerPrefs
        const string originalClues = "B_MC-1;M_MC-2";
        PlayerPrefs.SetString(CluesPrefsKey, originalClues);

        var seedSave = new DetectiveGameManager.DetectiveBoardSaveData
        {
            activeBoardIndex = 1,
            isFourthBoardUnlocked = false,
            globalAccusedSuspectId = "",
            discoveredClues = new List<string> { "B_MC-1", "M_MC-2" },
            diaryEntries = new List<string> { "Existing diary entry" },
            loggedConnections = new List<string> { "b_mc_1" },
            solvedDeductions = new List<string> { "b_mc_1" },
            boards = new List<DetectiveGameManager.SavedBoardState>
            {
                new DetectiveGameManager.SavedBoardState
                {
                    suspectId = "EldestSonPhoto",
                    placedCards = new List<DetectiveGameManager.SavedCardPosition>
                    {
                        new DetectiveGameManager.SavedCardPosition { cardId = "B_MC-1", x = 125f, y = -40f }
                    },
                    connections = new List<DetectiveGameManager.SavedConnection>
                    {
                        new DetectiveGameManager.SavedConnection { cardA = "B_MC-1", cardB = "EldestSonPhoto" }
                    }
                },
                new DetectiveGameManager.SavedBoardState { suspectId = "MaidPhoto" },
                new DetectiveGameManager.SavedBoardState { suspectId = "ManagerPhoto" },
                new DetectiveGameManager.SavedBoardState { suspectId = "YoungestSonPhoto" }
            }
        };
        string originalJson = JsonUtility.ToJson(seedSave, true);
        PlayerPrefs.SetString(BoardPrefsKey, originalJson);
        PlayerPrefs.Save();

        // Initialize DetectiveGameManager with Case_RajappanMurder assigned
        var go = new GameObject("SaveCompatDGM_Test");
        tempGameObjects.Add(go);
        var dgm = go.AddComponent<DetectiveGameManager>();
        var caseSo = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(CaseAssetPath);
        dgm.SetCaseDefinition(caseSo);

        ClueManager.LoadDiscoveredClues();
        Assert.IsTrue(ClueManager.IsClueDiscovered("B_MC-1"));
        Assert.IsTrue(ClueManager.IsClueDiscovered("M_MC-2"));

        bool loaded = dgm.LoadDetectiveBoard();
        Assert.IsTrue(loaded);

        // Verify PlayerPrefs were NOT overwritten or reset during initialization/load
        Assert.AreEqual(originalJson, PlayerPrefs.GetString(BoardPrefsKey));

        // Verify loaded board state and deduction evaluation via adapter
        InvokePrivate(dgm, "EvaluateAllBoardDeductions");
        var solvedField = typeof(DetectiveGameManager).GetField("solvedDeductions", BindingFlags.NonPublic | BindingFlags.Instance);
        var solvedSet = solvedField?.GetValue(dgm) as HashSet<string>;
        Assert.IsNotNull(solvedSet);
        Assert.IsTrue(solvedSet.Contains("b_mc_1"));
    }

    private static void InvokePrivate(object target, string methodName)
    {
        var method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(method, $"Method '{methodName}' not found on {target.GetType().Name}");
        method.Invoke(target, null);
    }
}
