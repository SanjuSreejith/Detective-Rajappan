
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class DiaryManager : MonoBehaviour
{
    public static DiaryManager Instance { get; private set; }

    public event Action OnDiaryUpdated;

    private const string SaveFileName = "DetectiveDiary.json";

    private DiarySaveData saveData = new DiarySaveData();
    private HashSet<string> registeredEvents = new HashSet<string>();

    private long entryOrder;

    public IReadOnlyList<DiaryEntry> Entries => saveData.entries;

    public static void EnsureInstance()
    {
        if (Instance != null) return;

        GameObject obj = new GameObject("DiaryManager");
        obj.AddComponent<DiaryManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        LoadDiary();
    }

    private void OnEnable()
    {
        // Investigation diary entries are recorded from confirmed deductions,
        // not from raw clue discovery events.
    }

    private void OnDisable()
    {
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void HandleClueDiscovered(string clueId)
    {
        RecordClueDiscovery(clueId);
    }

    private void SyncExistingClues()
    {
        foreach (string clueId in ClueManager.GetDiscoveredClues())
        {
            RecordClueDiscovery(clueId);
        }
    }

    public void RecordClueDiscovery(string clueId)
    {
        if (string.IsNullOrWhiteSpace(clueId))
            return;

        ClueData clue = null;

        if (DetectiveGameManager.Instance != null &&
            DetectiveGameManager.Instance.clueLookup != null)
        {
            DetectiveGameManager.Instance.clueLookup.TryGetValue(
                clueId, out clue);
        }

        string title = clue != null && !string.IsNullOrEmpty(clue.displayName)
            ? clue.displayName
            : "New Evidence: " + clueId;

        string location = clue != null ? clue.discoveryLocation : "";
        string description = clue != null
            ? (!string.IsNullOrEmpty(clue.detailedTranscript)
                ? clue.detailedTranscript
                : clue.shortDescription)
            : "";

        string body = DiaryPersonalityWriter.WriteClueDiscovery(
            title, location, description);

        RecordSystemEntry(
            "clue_discovery:" + clueId,
            DiaryEntryType.ClueDiscovery,
            title,
            body,
            new List<string> { clueId }
        );
    }

    public bool RecordSystemEntry(
        string eventKey,
        DiaryEntryType type,
        string title,
        string body,
        List<string> clueIds = null,
        string suspectId = "",
        bool important = false)
    {
        if (string.IsNullOrWhiteSpace(eventKey))
            return false;

        if (!registeredEvents.Add(eventKey))
            return false;

        DiaryEntry entry = new DiaryEntry
        {
            entryId = Guid.NewGuid().ToString(),
            eventKey = eventKey,
            entryType = type,
            title = title,
            bodyText = body,
            timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            order = ++entryOrder,
            linkedClueIds = clueIds != null
                ? new List<string>(clueIds)
                : new List<string>(),
            linkedSuspectId = suspectId,
            isImportant = important
        };

        saveData.entries.Add(entry);

        SaveDiary();
        OnDiaryUpdated?.Invoke();

        Debug.Log("[DiaryManager] New entry: " + title);

        return true;
    }

    public bool HasRecordedEvent(string eventKey)
    {
        return registeredEvents.Contains(eventKey);
    }

    public DiaryEntry GetEntry(string entryId)
    {
        return saveData.entries.Find(
            entry => entry.entryId == entryId);
    }

    /// <summary>
    /// Records a confirmed investigation deduction into the diary (deduplicated by deductionId).
    /// Does not attach real-world timestamps.
    /// </summary>
    public bool RecordDeductionEntry(string deductionId, string narrative, string title = "")
    {
        if (string.IsNullOrWhiteSpace(deductionId) || string.IsNullOrWhiteSpace(narrative))
            return false;

        string eventKey = "deduction:" + deductionId.Trim();
        if (!registeredEvents.Add(eventKey))
            return false;

        DiaryEntry entry = new DiaryEntry
        {
            entryId = Guid.NewGuid().ToString(),
            eventKey = eventKey,
            entryType = DiaryEntryType.SystemDeduction,
            title = title ?? string.Empty,
            bodyText = narrative.Trim(),
            timestamp = string.Empty,
            order = ++entryOrder,
            linkedClueIds = new List<string>(),
            linkedSuspectId = string.Empty,
            isImportant = true
        };

        saveData.entries.Add(entry);

        SaveDiary();
        OnDiaryUpdated?.Invoke();

        Debug.Log("[DiaryManager] Recorded deduction entry: " + deductionId);
        return true;
    }

    /// <summary>
    /// Records a meaningful investigation connection observation (deduplicated by canonical connectionId).
    /// Does not attach real-world timestamps.
    /// </summary>
    public bool RecordConnectionObservation(string canonicalConnectionId, string observationNarrative, string title = "")
    {
        if (string.IsNullOrWhiteSpace(canonicalConnectionId) || string.IsNullOrWhiteSpace(observationNarrative))
            return false;

        string eventKey = "connection:" + canonicalConnectionId.Trim();
        if (!registeredEvents.Add(eventKey))
            return false;

        DiaryEntry entry = new DiaryEntry
        {
            entryId = Guid.NewGuid().ToString(),
            eventKey = eventKey,
            entryType = DiaryEntryType.InvestigationReflection,
            title = title ?? string.Empty,
            bodyText = observationNarrative.Trim(),
            timestamp = string.Empty,
            order = ++entryOrder,
            linkedClueIds = new List<string>(),
            linkedSuspectId = string.Empty,
            isImportant = false
        };

        saveData.entries.Add(entry);

        SaveDiary();
        OnDiaryUpdated?.Invoke();

        Debug.Log("[DiaryManager] Recorded connection observation: " + canonicalConnectionId);
        return true;
    }

    /// <summary>
    /// Returns all investigation/deduction diary entries sorted chronologically,
    /// excluding raw clue-discovery logs.
    /// </summary>
    public List<DiaryEntry> GetInvestigationEntries()
    {
        List<DiaryEntry> sorted = new List<DiaryEntry>(saveData.entries.Count);
        foreach (DiaryEntry entry in saveData.entries)
        {
            if (entry == null) continue;
            if (entry.entryType == DiaryEntryType.ClueDiscovery) continue;
            sorted.Add(entry);
        }

        sorted.Sort((a, b) => a.order.CompareTo(b.order));
        return sorted;
    }

    /// <summary>
    /// Returns all recorded diary entries sorted in chronological order.
    /// </summary>
    public List<DiaryEntry> GetEntriesChronological()
    {
        List<DiaryEntry> sorted = new List<DiaryEntry>(saveData.entries.Count);
        foreach (DiaryEntry entry in saveData.entries)
        {
            if (entry != null)
                sorted.Add(entry);
        }

        sorted.Sort((a, b) => a.order.CompareTo(b.order));
        return sorted;
    }

    public void SaveDiary()
    {
        try
        {
            string path = Path.Combine(
                Application.persistentDataPath,
                SaveFileName);

            string json = JsonUtility.ToJson(saveData, true);
            File.WriteAllText(path, json);
        }
        catch (Exception exception)
        {
            Debug.LogError(
                "[DiaryManager] Save failed: " + exception.Message);
        }
    }

    private void LoadDiary()
    {
        string path = Path.Combine(
            Application.persistentDataPath,
            SaveFileName);

        if (!File.Exists(path))
            return;

        try
        {
            string json = File.ReadAllText(path);
            DiarySaveData loaded =
                JsonUtility.FromJson<DiarySaveData>(json);

            if (loaded == null)
                return;

            saveData = loaded;

            if (saveData.entries == null)
                saveData.entries = new List<DiaryEntry>();

            registeredEvents.Clear();
            entryOrder = 0;

            foreach (DiaryEntry entry in saveData.entries)
            {
                if (entry == null) continue;

                if (!string.IsNullOrEmpty(entry.eventKey))
                    registeredEvents.Add(entry.eventKey);

                entryOrder = Math.Max(entryOrder, entry.order);
            }

            Debug.Log(
                "[DiaryManager] Loaded " +
                saveData.entries.Count + " entries.");
        }
        catch (Exception exception)
        {
            Debug.LogError(
                "[DiaryManager] Load failed: " + exception.Message);
        }
    }
}
