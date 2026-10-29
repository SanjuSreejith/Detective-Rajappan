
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

    private int originalPlayerPriority;
    private int originalSafePriority;

    private bool[] originalMovementStates;

    private void Awake()
    {
        if (player == null)
            Debug.LogWarning("SafeTrigger: Assign the Player.", this);

        if (detectiveMovement == null && player != null)
            detectiveMovement =
                player.GetComponent<DetectiveMovement>();

        if (playerCamera != null)
            originalPlayerPriority = playerCamera.Priority;

        if (safeCamera != null)
        {
            originalSafePriority = safeCamera.Priority;
            safeCamera.Priority = inactivePriority;
        }

        // Keep the puzzle UI active, as requested.
        // This script does not enable or disable safePuzzle.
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

        if (inRange && Keyboard.current.eKey.wasPressedThisFrame)
            StartCoroutine(EnterSafe());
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

    private IEnumerator EnterSafe()
    {
        if (puzzleOpen)
            yield break;

        if (playerCamera == null || safeCamera == null)
        {
            Debug.LogError(
                "SafeTrigger: Assign both Cinemachine cameras.", this);
            yield break;
        }

        puzzleOpen = true;

        // Disable other movement scripts, but keep DetectiveMovement
        // enabled so its OnLook callback can control the safe camera.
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

        if (detectiveMovement != null)
            detectiveMovement.SetCinematicCamera(safeCamera);

        // Switch to the safe camera.
        playerCamera.Priority = inactivePriority;
        safeCamera.Priority = activePriority;

        // Allow the cursor to interact with puzzle UI.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        yield return null;
    }

    private void ExitSafe()
    {
        // Restore camera priorities.
        safeCamera.Priority = originalSafePriority;
        playerCamera.Priority = originalPlayerPriority;

        // Return mouse-look to the player camera.
        if (detectiveMovement != null)
            detectiveMovement.SetCinematicCamera(null);

        // Restore other movement scripts.
        if (otherMovementScripts != null &&
            originalMovementStates != null)
        {
            for (int i = 0; i < otherMovementScripts.Length; i++)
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

        puzzleOpen = false;
    }
}
