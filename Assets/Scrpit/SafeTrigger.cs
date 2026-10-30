
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;

public class SafeTrigger : MonoBehaviour
{
    [Header("Player")]
    public GameObject player;
    public DetectiveMovement detectiveMovement;
    public MonoBehaviour[] otherMovementScripts;

    [Header("Cinemachine Cameras")]
    public CinemachineCamera playerCamera;
    public CinemachineCamera safeCamera;

    [Header("Safe Puzzle UI")]
    public GameObject safePuzzle;

    [Header("Camera Priority")]
    public int activePriority = 20;
    public int inactivePriority = 0;

    private bool inRange;
    private bool puzzleOpen;
    private bool exitingSafe;

    private int originalPlayerPriority;
    private int originalSafePriority;

    private bool[] originalMovementStates;

    public bool IsPuzzleOpen => puzzleOpen;

    private void Awake()
    {
        if (player == null)
            Debug.LogWarning("SafeTrigger: Assign the Player.", this);

        if (detectiveMovement == null && player != null)
        {
            detectiveMovement =
                player.GetComponent<DetectiveMovement>();
        }

        if (playerCamera != null)
            originalPlayerPriority = playerCamera.Priority;

        if (safeCamera != null)
        {
            originalSafePriority = safeCamera.Priority;
            safeCamera.Priority = inactivePriority;
        }
    }

    private void Update()
    {
        if (Keyboard.current == null)
            return;

        if (puzzleOpen)
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
                ExitSafe();

            return;
        }

        if (inRange &&
            Keyboard.current.eKey.wasPressedThisFrame)
        {
            StartCoroutine(EnterSafe());
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsPlayer(other))
            inRange = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsPlayer(other))
            inRange = false;
    }

    private bool IsPlayer(Collider other)
    {
        return player != null &&
               (other.transform == player.transform ||
                other.transform.IsChildOf(player.transform));
    }

    // ---------------------------------------------------------
    // ENTER SAFE
    // ---------------------------------------------------------

    private IEnumerator EnterSafe()
    {
        if (puzzleOpen || exitingSafe)
            yield break;

        if (playerCamera == null || safeCamera == null)
        {
            Debug.LogError(
                "SafeTrigger: Assign both Cinemachine cameras.",
                this);

            yield break;
        }

        puzzleOpen = true;

        // Capture current camera priorities.
        originalPlayerPriority = playerCamera.Priority;
        originalSafePriority = safeCamera.Priority;

        // Disable additional movement scripts.
        // DetectiveMovement remains enabled for Cinemachine look.
        if (otherMovementScripts != null)
        {
            originalMovementStates =
                new bool[otherMovementScripts.Length];

            for (int i = 0; i < otherMovementScripts.Length; i++)
            {
                if (otherMovementScripts[i] == null)
                    continue;

                originalMovementStates[i] =
                    otherMovementScripts[i].enabled;

                otherMovementScripts[i].enabled = false;
            }
        }

        // Enable safe camera look.
        if (detectiveMovement != null)
            detectiveMovement.SetCinematicCamera(safeCamera);

        // Switch to safe camera.
        playerCamera.Priority = inactivePriority;
        safeCamera.Priority = activePriority;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        yield return null;
    }

    // ---------------------------------------------------------
    // NORMAL EXIT
    // ---------------------------------------------------------

    public void ExitSafe()
    {
        if (!puzzleOpen || exitingSafe)
            return;

        exitingSafe = true;

        RestoreGameplayCamera();

        puzzleOpen = false;

        exitingSafe = false;
    }

    // ---------------------------------------------------------
    // FORCED EXIT WHEN AI CATCHES PLAYER
    // ---------------------------------------------------------

    public void ForceExitSafe()
    {
        if (exitingSafe)
            return;

        if (!puzzleOpen)
            return;

        Debug.Log("[SafeTrigger] Player caught. Forcing exit from safe.");

        exitingSafe = true;

        // Close the safe puzzle UI, whether solved or unsolved.
        //if (safePuzzle != null)
        //    safePuzzle.SetActive(false);

        // Restore normal gameplay camera and movement.
        RestoreGameplayCamera();

        puzzleOpen = false;
        exitingSafe = false;
    }
    // ---------------------------------------------------------
    // RESTORE GAMEPLAY
    // ---------------------------------------------------------

    private void RestoreGameplayCamera()
    {
        // Restore Cinemachine priorities.
        if (safeCamera != null)
            safeCamera.Priority = inactivePriority;

        if (playerCamera != null)
            playerCamera.Priority = activePriority;

        // Return mouse look to the normal player camera.
        if (detectiveMovement != null)
            detectiveMovement.SetCinematicCamera(null);

        // Restore additional movement scripts.
        if (otherMovementScripts != null &&
            originalMovementStates != null)
        {
            int count = Mathf.Min(
                otherMovementScripts.Length,
                originalMovementStates.Length);

            for (int i = 0; i < count; i++)
            {
                if (otherMovementScripts[i] != null)
                {
                    otherMovementScripts[i].enabled =
                        originalMovementStates[i];
                }
            }
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
