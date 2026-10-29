using UnityEngine;

public class StealthDifficultyManager : MonoBehaviour
{
    public enum Difficulty { Simple, Normal, Hard }

    [System.Serializable]
    public class Settings
    {
        [Min(1f)] public float visionRange = 12f;
        [Range(30f, 180f)] public float visionAngle = 100f;
        [Min(0.1f)] public float clearViewSecondsToIdentify = 1.8f;
        [Min(0f)] public float reactionDelay = 0.8f;
        [Min(0f)] public float memorySeconds = 5f;
        [Min(0f)] public float suspicionDecayPerSecond = 8f;
        [Min(0f)] public float searchSeconds = 8f;
        [Min(0f)] public float confrontationDistance = 2f;
        [Range(0f, 1f)] public float unexpectedTurnChancePerMinute = 0.2f;
    }

    public static StealthDifficultyManager Instance { get; private set; }

    [Header("Difficulty (Simple is the default)")]
    public Difficulty startingDifficulty = Difficulty.Simple;
    public Difficulty CurrentDifficulty { get; private set; } = Difficulty.Simple;

    [Header("Settings")]
    public Settings simple = new Settings();
    public Settings normal = new Settings {
        visionRange = 16f, visionAngle = 115f, clearViewSecondsToIdentify = 1.2f,
        reactionDelay = 0.5f, memorySeconds = 8f, suspicionDecayPerSecond = 5f,
        searchSeconds = 12f, confrontationDistance = 2.2f,
        unexpectedTurnChancePerMinute = 0.35f
    };
    public Settings hard = new Settings {
        visionRange = 21f, visionAngle = 130f, clearViewSecondsToIdentify = 0.7f,
        reactionDelay = 0.25f, memorySeconds = 12f, suspicionDecayPerSecond = 3f,
        searchSeconds = 18f, confrontationDistance = 2.5f,
        unexpectedTurnChancePerMinute = 0.5f
    };

    public Settings Current
    {
        get
        {
            switch (CurrentDifficulty)
            {
                case Difficulty.Normal: return normal;
                case Difficulty.Hard: return hard;
                default: return simple;
            }
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        CurrentDifficulty = startingDifficulty; // Inspector default is Simple.
    }

    public void SetDifficulty(int index)
    {
        CurrentDifficulty = (Difficulty)Mathf.Clamp(index, 0, 2);
        PlayerPrefs.SetInt("StealthDifficulty", (int)CurrentDifficulty);
        PlayerPrefs.Save();
    }

    public void LoadSavedDifficulty()
    {
        CurrentDifficulty = (Difficulty)Mathf.Clamp(
            PlayerPrefs.GetInt("StealthDifficulty", (int)startingDifficulty), 0, 2);
    }
}
