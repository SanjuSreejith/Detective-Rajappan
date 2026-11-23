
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

    [Header("Camera Priority")]
    [SerializeField] private int activePriority = 20;
    [SerializeField] private int inactivePriority = 0;

    [Header("Interaction Lock")]
    [SerializeField] private bool startLocked;

    private bool inRange;
    private bool puzzleOpen;
    private bool exitingSafe;
    private bool interactionLocked;
    private bool puzzleCompleted;

    private bool[] originalMovementStates;

    public bool IsPuzzleOpen => puzzleOpen;
    public bool IsInteractionLocked => interactionLocked;
    public bool IsCompleted => puzzleCompleted;

    private void Awake()
    {
        interactionLocked = startLocked;

        if (player == null)
            Debug.LogWarning("SafeTrigger: Assign the Player.", this);

        if (detectiveMovement == null && player != null)
            detectiveMovement = player.GetComponent<DetectiveMovement>();

        if (lockedSafeCamera != null)
            lockedSafeCamera.Priority = inactivePriority;

        if (unlockedSafeCamera != null)
            unlockedSafeCamera.Priority = inactivePriority;
    }

    private void Update()
    {
        if (interactionLocked || puzzleCompleted || Keyboard.current == null)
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
               other != null &&
               (other.transform == player.transform ||
                other.transform.IsChildOf(player.transform));
    }

    // ---------------------------------------------------------
    // INTERACTION LOCK
    // ---------------------------------------------------------

    public void SetInteractionLocked(bool locked)
    {
        interactionLocked = locked;

        if (locked && puzzleOpen)
            ForceExitSafe();
    }

    // ---------------------------------------------------------
    // ENTER SAFE
    // ---------------------------------------------------------

    private IEnumerator EnterSafe()
    {
        if (interactionLocked || puzzleCompleted || puzzleOpen || exitingSafe)
            yield break;

        if (playerCamera == null || lockedSafeCamera == null)
        {
            Debug.LogError(
                "SafeTrigger: Assign Player Camera and Locked Safe Camera.",
                this);

            yield break;
        }

        puzzleOpen = true;

        if (otherMovementScripts != null)
        {
            originalMovementStates =
                new bool[otherMovementScripts.Length];

            for (int i = 0; i < otherMovementScripts.Length; i++)
            {
                MonoBehaviour movement = otherMovementScripts[i];

                if (movement == null)
                    continue;

                originalMovementStates[i] = movement.enabled;
                movement.enabled = false;
            }
        }

        playerCamera.Priority = inactivePriority;
        lockedSafeCamera.Priority = activePriority;

        if (unlockedSafeCamera != null)
            unlockedSafeCamera.Priority = inactivePriority;

        if (detectiveMovement != null)
            detectiveMovement.SetCinematicCamera(lockedSafeCamera);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        yield return null;
    }

    // ---------------------------------------------------------
    // UNLOCKED CAMERA
    // ---------------------------------------------------------

    public void SwitchToUnlockedCamera()
    {
        if (!puzzleOpen || interactionLocked || puzzleCompleted ||
            unlockedSafeCamera == null)
            return;

        lockedSafeCamera.Priority = inactivePriority;
        unlockedSafeCamera.Priority = activePriority;

        if (detectiveMovement != null)
            detectiveMovement.SetCinematicCamera(unlockedSafeCamera);
    }

    // ---------------------------------------------------------
    // PUZZLE COMPLETION
    // ---------------------------------------------------------

    public void CompleteSafePuzzle()
    {
        if (puzzleCompleted)
            return;

        puzzleCompleted = true;

        if (puzzleOpen)
            ExitSafe();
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
    // FORCED EXIT
    // ---------------------------------------------------------

    public void ForceExitSafe()
    {
        if (!puzzleOpen || exitingSafe)
            return;

        exitingSafe = true;

        RestoreGameplayCamera();

        puzzleOpen = false;
        exitingSafe = false;
    }

    // ---------------------------------------------------------
    // RESTORE GAMEPLAY
    // ---------------------------------------------------------

    private void RestoreGameplayCamera()
    {
        if (playerCamera != null)
            playerCamera.Priority = activePriority;

        if (lockedSafeCamera != null)
            lockedSafeCamera.Priority = inactivePriority;

        if (unlockedSafeCamera != null)
            unlockedSafeCamera.Priority = inactivePriority;

        if (detectiveMovement != null)
            detectiveMovement.SetCinematicCamera(null);

        if (otherMovementScripts != null &&
            originalMovementStates != null)
        {
            int count = Mathf.Min(
                otherMovementScripts.Length,
                originalMovementStates.Length);

            for (int i = 0; i < count; i++)
            {
                if (otherMovementScripts[i] != null)
                    otherMovementScripts[i].enabled =
                        originalMovementStates[i];
            }
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
