
using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

public enum HidingSpotType
{
    Bed,
    Wardrobe,
    Curtain,
    UnderTable,
    Other
}

public class HidingSpot : MonoBehaviour
{
    [Header("Hiding Spot")]
    public HidingSpotType spotType = HidingSpotType.Bed;

    [Tooltip("Final first-person camera used while hiding.")]
    public CinemachineCamera hidingCamera;

    [Header("Entry Camera Sequence")]
    [Tooltip("Cameras play in array order when the player enters.")]
    public CinemachineCamera[] entrySequenceCameras;

    [Tooltip("How long each entry shot lasts.")]
    [Min(0.1f)]
    public float shotDuration = 1f;

    [Tooltip("Priority given to the currently active sequence camera.")]
    public int activePriority = 20;

    [Tooltip("Priority given to inactive cameras.")]
    public int inactivePriority = 0;

    private readonly Dictionary<CinemachineCamera, int>
        originalPriorities = new Dictionary<CinemachineCamera, int>();

    private Coroutine sequenceRoutine;

    public int OriginalCameraPriority =>
        hidingCamera != null &&
        originalPriorities.TryGetValue(hidingCamera, out int priority)
            ? priority
            : inactivePriority;

    private void Awake()
    {
        SaveAndDeactivateCamera(hidingCamera);

        if (entrySequenceCameras == null)
            return;

        foreach (CinemachineCamera cam in entrySequenceCameras)
        {
            if (cam != null && cam != hidingCamera)
                SaveAndDeactivateCamera(cam);
        }
    }

    private void SaveAndDeactivateCamera(CinemachineCamera cam)
    {
        if (cam == null)
            return;

        if (!originalPriorities.ContainsKey(cam))
            originalPriorities[cam] = cam.Priority;

        cam.Priority = inactivePriority;
    }

    private void OnTriggerEnter(Collider other)
    {
        HidePlayer hidingPlayer =
            other.GetComponentInParent<HidePlayer>();

        if (hidingPlayer != null)
            hidingPlayer.SetNearbySpot(this);
    }

    private void OnTriggerExit(Collider other)
    {
        HidePlayer hidingPlayer =
            other.GetComponentInParent<HidePlayer>();

        if (hidingPlayer != null)
            hidingPlayer.ClearNearbySpot(this);
    }

    public void PlayEnterSequence()
    {
        StopEnterSequence();

        sequenceRoutine = StartCoroutine(PlaySequenceRoutine());
    }

    private IEnumerator PlaySequenceRoutine()
    {
        // Ensure all cameras in this sequence start inactive.
        SetSequenceCamerasInactive();

        if (entrySequenceCameras != null)
        {
            foreach (CinemachineCamera cam in entrySequenceCameras)
            {
                if (cam == null)
                    continue;

                cam.Priority = activePriority;

                yield return new WaitForSecondsRealtime(
                    Mathf.Max(0.1f, shotDuration));

                cam.Priority = inactivePriority;
            }
        }

        // Finish in the actual hiding viewpoint.
        if (hidingCamera != null)
            hidingCamera.Priority = activePriority;

        sequenceRoutine = null;
    }

    private void SetSequenceCamerasInactive()
    {
        if (entrySequenceCameras == null)
            return;

        foreach (CinemachineCamera cam in entrySequenceCameras)
        {
            if (cam != null)
                cam.Priority = inactivePriority;
        }

        if (hidingCamera != null)
            hidingCamera.Priority = inactivePriority;
    }

    public void StopEnterSequence()
    {
        if (sequenceRoutine != null)
        {
            StopCoroutine(sequenceRoutine);
            sequenceRoutine = null;
        }

        SetSequenceCamerasInactive();
    }

    public bool ContainsHiddenPlayer()
    {
        return HidePlayer.Instance != null &&
               HidePlayer.Instance.IsHiding &&
               HidePlayer.Instance.CurrentSpot == this;
    }

    public void RestoreCameraPriority()
    {
        StopEnterSequence();

        foreach (KeyValuePair<CinemachineCamera, int> entry
                 in originalPriorities)
        {
            if (entry.Key != null)
                entry.Key.Priority = entry.Value;
        }
    }
    public void PlayExitSequence()
    {
        StopEnterSequence();
        sequenceRoutine = StartCoroutine(PlayExitSequenceRoutine());
    }

    private IEnumerator PlayExitSequenceRoutine()
    {
        // Turn off the final hiding camera first.
        if (hidingCamera != null)
            hidingCamera.Priority = inactivePriority;

        // Play entry cameras in reverse order.
        if (entrySequenceCameras != null)
        {
            for (int i = entrySequenceCameras.Length - 1; i >= 0; i--)
            {
                CinemachineCamera cam = entrySequenceCameras[i];

                if (cam == null)
                    continue;

                cam.Priority = activePriority;

                yield return new WaitForSecondsRealtime(
                    Mathf.Max(0.1f, shotDuration));

                cam.Priority = inactivePriority;
            }
        }

        sequenceRoutine = null;
    }
}
