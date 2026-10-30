
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;

public class SafeTrigger : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private GameObject player;
    [SerializeField] private DetectiveMovement detectiveMovement;
    [SerializeField] private MonoBehaviour[] otherMovementScripts;

    [Header("Cinemachine Cameras")]
    [SerializeField] private CinemachineCamera playerCamera;
    [SerializeField] private CinemachineCamera lockedSafeCamera;
    [SerializeField] private CinemachineCamera unlockedSafeCamera;

    [Header("Safe Puzzle UI")]
    //[SerializeField] private GameObject safePuzzle;

    [Header("Camera Priority")]
    [SerializeField] private int activePriority = 20;
    [SerializeField] private int inactivePriority = 0;

    private bool inRange;
    private bool puzzleOpen;
    private bool exitingSafe;

    private bool[] originalMovementStates;

    public bool IsPuzzleOpen => puzzleOpen;

    private void Awake()
    {
        if (player == null)
            Debug.LogWarning("SafeTrigger: Assign the Player.", this);

        if (detectiveMovement == null && player != null)
            detectiveMovement = player.GetComponent<DetectiveMovement>();

        // Ensure safe cameras start inactive.
        if (lockedSafeCamera != null)
            lockedSafeCamera.Priority = inactivePriority;

        if (unlockedSafeCamera != null)
            unlockedSafeCamera.Priority = inactivePriority;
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

    // ---------------------------------------------------------
    // ENTER SAFE
    // ---------------------------------------------------------

    private IEnumerator EnterSafe()
    {
        if (puzzleOpen || exitingSafe)
            yield break;

        if (playerCamera == null || lockedSafeCamera == null)
        {
            Debug.LogError(
                "SafeTrigger: Assign Player Camera and Locked Safe Camera.",
                this);

            yield break;
        }

        puzzleOpen = true;

        // Save movement states.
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

        // Activate the locked camera.
        playerCamera.Priority = inactivePriority;
        lockedSafeCamera.Priority = activePriority;

        if (unlockedSafeCamera != null)
            unlockedSafeCamera.Priority = inactivePriority;

        // Update player camera look reference.
        if (detectiveMovement != null)
            detectiveMovement.SetCinematicCamera(lockedSafeCamera);

        //if (safePuzzle != null)
        //    safePuzzle.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        yield return null;
    }

    // ---------------------------------------------------------
    // SWITCH TO UNLOCKED CAMERA
    // Called by SafeDial when the password is correct.
    // ---------------------------------------------------------

    public void SwitchToUnlockedCamera()
    {
        if (!puzzleOpen || unlockedSafeCamera == null)
            return;

        lockedSafeCamera.Priority = inactivePriority;
        unlockedSafeCamera.Priority = activePriority;

        if (detectiveMovement != null)
            detectiveMovement.SetCinematicCamera(unlockedSafeCamera);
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

        //if (safePuzzle != null)
        //    safePuzzle.SetActive(false);

        puzzleOpen = false;
        exitingSafe = false;
    }

    // ---------------------------------------------------------
    // FORCED EXIT WHEN AI CATCHES PLAYER
    // ---------------------------------------------------------

    public void ForceExitSafe()
    {
        if (!puzzleOpen || exitingSafe)
            return;

        Debug.Log("[SafeTrigger] Player caught. Forcing exit from safe.");

        exitingSafe = true;

        //if (safePuzzle != null)
        //    safePuzzle.SetActive(false);

        RestoreGameplayCamera();

        puzzleOpen = false;
        exitingSafe = false;
    }

    // ---------------------------------------------------------
    // RESTORE GAMEPLAY
    // ---------------------------------------------------------

    private void RestoreGameplayCamera()
    {
        // Restore camera priorities.
        if (playerCamera != null)
            playerCamera.Priority = activePriority;

        if (lockedSafeCamera != null)
            lockedSafeCamera.Priority = inactivePriority;

        if (unlockedSafeCamera != null)
            unlockedSafeCamera.Priority = inactivePriority;

        // Restore player camera look.
        if (detectiveMovement != null)
            detectiveMovement.SetCinematicCamera(null);

        // Restore movement scripts.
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
