
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class SafeDial : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform dial;
    [SerializeField] private Transform door;
    [SerializeField] private SafeTrigger safeTrigger;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip tickSound;
    [SerializeField] private AudioClip clickSound;
    [SerializeField] private AudioClip openSound;

    [Header("Password")]
    [SerializeField] private int[] password = { 9, 8, 7 };

    [Header("Door Animation")]
    [SerializeField] private float openAngle = 80f;
    [SerializeField] private float openDuration = 1.5f;

    [SerializeField]
    private AnimationCurve openCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Interaction")]
    [SerializeField] private bool startLocked;

    private int currentNumber;
    private int currentStep;

    private bool safeOpened;
    private bool interactionLocked;

    private Quaternion initialDialRotation;
    private Quaternion closedDoorRotation;
    private Quaternion openDoorRotation;

    private Coroutine doorCoroutine;

    public bool IsLocked => interactionLocked;
    public bool IsOpened => safeOpened;

    private void Awake()
    {
        interactionLocked = startLocked;

        if (dial != null)
            initialDialRotation = dial.localRotation;

        if (door != null)
        {
            closedDoorRotation = door.localRotation;

            openDoorRotation =
                closedDoorRotation *
                Quaternion.Euler(0f, 0f, openAngle);
        }

        if (password == null || password.Length == 0)
        {
            Debug.LogError("SafeDial: Password is empty!", this);
            enabled = false;
            return;
        }

        foreach (int number in password)
        {
            if (number < 0 || number > 9)
            {
                Debug.LogError(
                    "SafeDial: Password numbers must be between 0 and 9.",
                    this);

                enabled = false;
                return;
            }
        }
    }

    private void Update()
    {
        if (interactionLocked || safeOpened)
            return;

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        if (keyboard.rightArrowKey.wasPressedThisFrame)
            RotateDial(1);
        else if (keyboard.leftArrowKey.wasPressedThisFrame)
            RotateDial(-1);

        if (keyboard.eKey.wasPressedThisFrame)
            LockCurrentNumber();
    }

    public void SetInteractionLocked(bool locked)
    {
        interactionLocked = locked;

        if (locked)
            currentStep = 0;
    }

    private void RotateDial(int direction)
    {
        if (interactionLocked || safeOpened || dial == null)
            return;

        currentNumber = (currentNumber + direction + 10) % 10;

        float targetRotation = currentNumber * -36f;

        dial.localRotation =
            initialDialRotation *
            Quaternion.Euler(0f, 0f, targetRotation);

        bool correctNumber =
            currentNumber == password[currentStep];

        PlaySound(correctNumber ? clickSound : tickSound);
    }

    private void LockCurrentNumber()
    {
        if (interactionLocked ||
            safeOpened ||
            currentStep >= password.Length)
            return;

        if (currentNumber == password[currentStep])
        {
            currentStep++;

            if (currentStep >= password.Length)
                OpenSafe();
        }
        else
        {
            currentStep = 0;
        }
    }

    private void OpenSafe()
    {
        if (safeOpened || interactionLocked)
            return;

        safeOpened = true;

        if (safeTrigger != null)
            safeTrigger.SwitchToUnlockedCamera();
        else
            Debug.LogWarning(
                "SafeDial: SafeTrigger reference is missing!",
                this);

        PlaySound(openSound);

        if (door != null)
            doorCoroutine = StartCoroutine(AnimateDoor());
        else
            StartCoroutine(FinishPuzzle());
    }

    private IEnumerator AnimateDoor()
    {
        if (openDuration <= 0f)
        {
            door.localRotation = openDoorRotation;
            doorCoroutine = null;

            yield return FinishPuzzle();
            yield break;
        }

        Quaternion startRotation = door.localRotation;
        float elapsed = 0f;

        while (elapsed < openDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / openDuration);
            float easedT = openCurve.Evaluate(t);

            door.localRotation = Quaternion.Slerp(
                startRotation,
                openDoorRotation,
                easedT);

            yield return null;
        }

        door.localRotation = openDoorRotation;
        doorCoroutine = null;

        yield return FinishPuzzle();
    }

    private IEnumerator FinishPuzzle()
    {
        // Allow the opening animation to finish before exiting.
        yield return new WaitForSeconds(0.3f);

        if (safeTrigger != null)
            safeTrigger.CompleteSafePuzzle();
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }
}
