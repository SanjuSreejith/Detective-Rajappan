using UnityEngine;
using UnityEngine.Events;

public class SuspicionManager : MonoBehaviour
{
    public static SuspicionManager Instance;

    [Header("Suspicion")]
    [Range(0, 100)]
    public float currentSuspicion = 0f;

    public float maxSuspicion = 100f;

    [Header("Events")]
    public UnityEvent onLowSuspicion;
    public UnityEvent onMediumSuspicion;
    public UnityEvent onHighSuspicion;
    public UnityEvent onArrest;

    private bool lowTriggered;
    private bool mediumTriggered;
    private bool highTriggered;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }

    public void AddSuspicion(float amount)
    {
        currentSuspicion += amount;

        currentSuspicion = Mathf.Clamp(
            currentSuspicion,
            0,
            maxSuspicion
        );

        CheckSuspicionLevel();

        Debug.Log($"Suspicion: {currentSuspicion}");
    }

    public void ReduceSuspicion(float amount)
    {
        currentSuspicion -= amount;

        currentSuspicion = Mathf.Clamp(
            currentSuspicion,
            0,
            maxSuspicion
        );

        Debug.Log($"Suspicion: {currentSuspicion}");
    }

    private void CheckSuspicionLevel()
    {
        float percent = currentSuspicion / maxSuspicion;

        if (percent >= 1f)
        {
            ArrestPlayer();
            return;
        }

        if (percent >= 0.75f && !highTriggered)
        {
            highTriggered = true;
            onHighSuspicion?.Invoke();
        }
        else if (percent >= 0.5f && !mediumTriggered)
        {
            mediumTriggered = true;
            onMediumSuspicion?.Invoke();
        }
        else if (percent >= 0.25f && !lowTriggered)
        {
            lowTriggered = true;
            onLowSuspicion?.Invoke();
        }
    }

    private void ArrestPlayer()
    {
        Debug.Log("RAJAPPAN ARRESTED");

        onArrest?.Invoke();

        // Game Over
        // Checkpoint Reload
        // Cutscene
    }

    public float GetSuspicionPercent()
    {
        return currentSuspicion / maxSuspicion;
    }
}