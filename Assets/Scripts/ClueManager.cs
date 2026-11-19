using System.Collections.Generic;
using UnityEngine;

public class ClueManager : MonoBehaviour
{
    public static ClueManager Instance { get; private set; }

    // Static set persists discovered clues across scene transitions (e.g. DEMO_EDIT -> D Board)
    private static readonly HashSet<string> discoveredClues = new HashSet<string>();

    public static event System.Action<string> OnClueDiscovered;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public static void RecordClueDiscovered(string clueId)
    {
        if (string.IsNullOrEmpty(clueId)) return;

        if (!discoveredClues.Contains(clueId))
        {
            discoveredClues.Add(clueId);
            Debug.Log($"[ClueManager] New Clue Recorded: {clueId}");
            OnClueDiscovered?.Invoke(clueId);

            if (DetectiveGameManager.Instance != null)
            {
                DetectiveGameManager.Instance.SyncDiscoveredClues();
            }
        }
    }

    public static bool IsClueDiscovered(string clueId)
    {
        if (string.IsNullOrEmpty(clueId)) return false;
        return discoveredClues.Contains(clueId);
    }

    public static HashSet<string> GetDiscoveredClues()
    {
        return new HashSet<string>(discoveredClues);
    }

    public static void ClearDiscoveredClues()
    {
        discoveredClues.Clear();
    }

    // Instance methods for compatibility
    public void AddClue(string clueID)
    {
        RecordClueDiscovered(clueID);
    }

    public bool HasClue(string clueID)
    {
        return IsClueDiscovered(clueID);
    }
}

// Backward compatibility alias
public class ClueManger : ClueManager
{
}
