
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

    private int currentNumber;
    private int currentStep;

    private bool safeOpened;

    private Quaternion initialDialRotation;
    private Quaternion closedDoorRotation;
    private Quaternion openDoorRotation;

    private Coroutine doorCoroutine;

    private void Awake()
    {
        // Cache initial dial rotation.
        if (dial != null)
            initialDialRotation = dial.localRotation;

        // Cache door rotations.
        if (door != null)
        {
            closedDoorRotation = door.localRotation;

            openDoorRotation =
                closedDoorRotation *
                Quaternion.Euler(0f, 0f, openAngle);
        }

        // Validate password.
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
        if (safeOpened)
            return;

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        // Rotate dial.
        if (keyboard.rightArrowKey.wasPressedThisFrame)
        {
            RotateDial(1);
        }
        else if (keyboard.leftArrowKey.wasPressedThisFrame)
        {
            RotateDial(-1);
        }

        // Lock current number.
        if (keyboard.eKey.wasPressedThisFrame)
        {
            LockCurrentNumber();
        }
    }

    // ---------------------------------------------------------
    // DIAL ROTATION
    // ---------------------------------------------------------

    private void RotateDial(int direction)
    {
        if (dial == null)
            return;

        currentNumber = (currentNumber + direction + 10) % 10;

        float targetRotation = currentNumber * -36f;

        dial.localRotation =
            initialDialRotation *
            Quaternion.Euler(0f, 0f, targetRotation);

        bool correctNumber =
            currentNumber == password[currentStep];

        PlaySound(correctNumber ? clickSound : tickSound);

        Debug.Log("Current Number: " + currentNumber);
    }

    // ---------------------------------------------------------
    // PASSWORD VALIDATION
    // ---------------------------------------------------------

    private void LockCurrentNumber()
    {
        if (currentStep >= password.Length)
            return;

        if (currentNumber == password[currentStep])
        {
            currentStep++;

            Debug.Log(
                "Correct Number Locked: " + currentNumber
            );

            if (currentStep >= password.Length)
            {
                OpenSafe();
            }
        }
        else
        {
            Debug.Log("Wrong Number! Try Again.");

            currentStep = 0;
        }
    }

    // ---------------------------------------------------------
    // OPEN SAFE
    // ---------------------------------------------------------

    private void OpenSafe()
    {
        if (safeOpened)
            return;

        safeOpened = true;

        Debug.Log("SAFE OPENED!");

        // Switch to unlocked safe camera.
        if (safeTrigger != null)
        {
            safeTrigger.SwitchToUnlockedCamera();
        }
        else
        {
            Debug.LogWarning(
                "SafeDial: SafeTrigger reference is missing!",
                this
            );
        }

        PlaySound(openSound);

        // Animate door.
        if (door != null)
        {
            doorCoroutine = StartCoroutine(AnimateDoor());
        }
    }

    // ---------------------------------------------------------
    // SMOOTH DOOR ANIMATION
    // ---------------------------------------------------------

    private IEnumerator AnimateDoor()
    {
        if (openDuration <= 0f)
        {
            door.localRotation = openDoorRotation;
            doorCoroutine = null;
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
                easedT
            );

            yield return null;
        }

        door.localRotation = openDoorRotation;

        doorCoroutine = null;
    }

    // ---------------------------------------------------------
    // AUDIO
    // ---------------------------------------------------------

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }
}
