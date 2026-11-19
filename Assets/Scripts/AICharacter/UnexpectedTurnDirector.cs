using UnityEngine;

/// <summary>
/// Optional scene-level director for authored surprise events.
/// Events are intentionally grounded in household behaviour, not random teleporting or omniscient detection.
/// </summary>
public class UnexpectedTurnDirector : MonoBehaviour
{
    [System.Serializable]
    public class TurnEvent
    {
        public string eventName = "Resident checks the veranda";
        public HouseholdResidentAI resident;
        [Tooltip("Optional destination the resident should investigate.")]
        public Transform destination;
        [Tooltip("If enabled, the resident reacts as though they noticed a sound or object out of place.")]
        public bool reportAsSuspiciousAction;
        [Min(0f)] public float suspicionAmount = 10f;
        [Min(0f)] public float minimumSecondsBetweenUses = 45f;

        [HideInInspector] public float lastUsedAt = -9999f;
    }

    [Header("Unexpected but believable events")]
    public TurnEvent[] events;
    [Min(1f)] public float checkInterval = 12f;
    [Range(0f, 1f)] public float chancePerCheck = 0.2f;
    [Tooltip("Don't trigger events while dialogue is open or gameplay is paused.")]
    public bool requireTimeScaleAboveZero = true;

    private float timer;

    private void Update()
    {
        if (requireTimeScaleAboveZero && Time.timeScale <= 0f) return;
        timer += Time.deltaTime;
        if (timer < checkInterval) return;
        timer = 0f;

        if (events == null || events.Length == 0 || Random.value > chancePerCheck) return;

        int start = Random.Range(0, events.Length);
        for (int offset = 0; offset < events.Length; offset++)
        {
            TurnEvent e = events[(start + offset) % events.Length];
            if (e == null || e.resident == null) continue;
            if (Time.time - e.lastUsedAt < e.minimumSecondsBetweenUses) continue;

            e.lastUsedAt = Time.time;
            if (e.reportAsSuspiciousAction)
                e.resident.ReportSuspiciousAction(e.suspicionAmount, "Something seems out of place.");

            if (e.destination != null)
                e.resident.HearSound(e.destination.position, e.suspicionAmount);

            Debug.Log("[UnexpectedTurnDirector] " + e.eventName);
            break;
        }
    }
}
