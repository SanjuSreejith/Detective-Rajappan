
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;
using System.Collections;

public class HidePlayer : MonoBehaviour
{
    public static HidePlayer Instance { get; private set; }

    [Header("Player")]
    public GameObject player;
    public MonoBehaviour[] playerMovementScripts;
    public Renderer[] playerRenderers;

    [Header("Player Camera")]
    public CinemachineCamera playerCamera;

    [Tooltip("Priority used to deactivate the normal player camera while hiding.")]
    public int inactivePriority = 0;

    [Header("Input")]
    public Key hideKey = Key.E;

    public bool IsHiding { get; private set; }
    public HidingSpot CurrentSpot { get; private set; }

    private HidingSpot nearbySpot;
    private int originalPlayerPriority;

    private bool[] originalMovementStates;
    private bool[] originalRendererStates;

    private bool originalCursorVisible;
    private CursorLockMode originalCursorLockState;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning(
                "Multiple HidePlayer instances found. Only one should exist.",
                this);
        }

        Instance = this;

        if (player == null)
            player = gameObject;

        if (playerCamera != null)
            originalPlayerPriority = playerCamera.Priority;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current[hideKey].wasPressedThisFrame)
        {
            if (IsHiding)
                ExitHiding();
            else if (nearbySpot != null)
                EnterHiding(nearbySpot);
        }

        if (IsHiding && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            ExitHiding();
        }
    }

    public void SetNearbySpot(HidingSpot spot)
    {
        nearbySpot = spot;
    }

    public void ClearNearbySpot(HidingSpot spot)
    {
        if (nearbySpot == spot)
            nearbySpot = null;
    }

    private void EnterHiding(HidingSpot spot)
    {
        if (spot == null || IsHiding)
            return;

        IsHiding = true;
        CurrentSpot = spot;

        // Remember the current cursor state.
        originalCursorVisible = Cursor.visible;
        originalCursorLockState = Cursor.lockState;

        // Remember and disable player movement/look scripts.
        if (playerMovementScripts != null)
        {
            originalMovementStates =
                new bool[playerMovementScripts.Length];

            for (int i = 0; i < playerMovementScripts.Length; i++)
            {
                MonoBehaviour movement = playerMovementScripts[i];

                if (movement == null)
                    continue;

                originalMovementStates[i] = movement.enabled;
                movement.enabled = false;
            }
        }

        // Hide the visible player model.
        if (playerRenderers != null)
        {
            originalRendererStates =
                new bool[playerRenderers.Length];

            for (int i = 0; i < playerRenderers.Length; i++)
            {
                Renderer renderer = playerRenderers[i];

                if (renderer == null)
                    continue;

                originalRendererStates[i] = renderer.enabled;
                renderer.enabled = false;
            }
        }

        // Disable the normal player camera.
        if (playerCamera != null)
            playerCamera.Priority = inactivePriority;

        // Play entry shots in order, then activate the hiding camera.
        // HidingSpot manages the camera sequence.
        spot.PlayEnterSequence();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void RevealFromSearch()
    {
        if (IsHiding)
            ExitHiding();
    }

    public void ExitHiding()
    {
        if (!IsHiding)
            return;

        HidingSpot previousSpot = CurrentSpot;

        // Restore the player and camera state after the reverse sequence.
        StartCoroutine(ExitHidingSequence(previousSpot));
    }

    private IEnumerator ExitHidingSequence(HidingSpot previousSpot)
    {
        // Play the entry camera sequence backwards.
        if (previousSpot != null)
            previousSpot.PlayExitSequence();

        // Keep the player hidden and movement disabled while the
        // reverse camera sequence plays.
        if (previousSpot != null && previousSpot.entrySequenceCameras != null)
        {
            yield return new WaitForSecondsRealtime(
                previousSpot.shotDuration *
                previousSpot.entrySequenceCameras.Length);
        }

        if (playerCamera != null)
            playerCamera.Priority = originalPlayerPriority;

        if (previousSpot != null)
            previousSpot.RestoreCameraPriority();

        if (playerRenderers != null && originalRendererStates != null)
        {
            int count = Mathf.Min(
                playerRenderers.Length, originalRendererStates.Length);

            for (int i = 0; i < count; i++)
            {
                if (playerRenderers[i] != null)
                    playerRenderers[i].enabled = originalRendererStates[i];
            }
        }

        if (playerMovementScripts != null && originalMovementStates != null)
        {
            int count = Mathf.Min(
                playerMovementScripts.Length, originalMovementStates.Length);

            for (int i = 0; i < count; i++)
            {
                if (playerMovementScripts[i] != null)
                    playerMovementScripts[i].enabled = originalMovementStates[i];
            }
        }

        CurrentSpot = null;
        IsHiding = false;

        Cursor.lockState = originalCursorLockState;
        Cursor.visible = originalCursorVisible;
    }
}
