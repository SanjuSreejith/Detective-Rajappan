using UnityEngine;
using UnityEngine.InputSystem;

public class SafeDial : MonoBehaviour
{
    [Header("References")]
    public Transform dial;
    public Transform door;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip tickSound;
    public AudioClip clickSound;
    public AudioClip openSound;

    [Header("Password")]
    public int[] password = { 9, 8, 7 };

    private int currentNumber = 0;
    private int currentStep = 0;

    private bool safeOpened = false;

    private float fixedX;
    private float fixedY;

    void Start()
    {
        fixedX = dial.localEulerAngles.x;
        fixedY = dial.localEulerAngles.y;
    }

    void Update()
    {
        if (safeOpened)
            return;

        HandleRotation();
        HandleLockInput();
    }

    void HandleRotation()
    {
        if (Keyboard.current.rightArrowKey.wasPressedThisFrame)
        {
            RotateDial(1);
        }

        if (Keyboard.current.leftArrowKey.wasPressedThisFrame)
        {
            RotateDial(-1);
        }
    }

    void RotateDial(int direction)
    {
        currentNumber += direction;

        if (currentNumber > 9)
            currentNumber = 0;

        if (currentNumber < 0)
            currentNumber = 9;

        float targetRotation = currentNumber * -36f;

        // X and Y stay fixed, only Z rotates
        dial.localRotation = Quaternion.Euler(
            fixedX,
            fixedY,
            targetRotation
        );

        if (currentStep < password.Length &&
            currentNumber == password[currentStep])
        {
            audioSource.PlayOneShot(clickSound);
            Debug.Log("Correct Number Found: " + currentNumber);
        }
        else
        {
            audioSource.PlayOneShot(tickSound);
        }

        Debug.Log("Current Number: " + currentNumber);
    }

    void HandleLockInput()
    {
        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            LockCurrentNumber();
        }
    }

    void LockCurrentNumber()
    {
        if (currentNumber == password[currentStep])
        {
            currentStep++;

            Debug.Log("Locked Correct Number");

            if (currentStep >= password.Length)
            {
                OpenSafe();
            }
        }
        else
        {
            Debug.Log("Wrong Number!");
            currentStep = 0;
        }
    }

    void OpenSafe()
    {
        safeOpened = true;

        Debug.Log("SAFE OPENED!");

        if (openSound != null)
        {
            audioSource.PlayOneShot(openSound);
        }

        if (door != null)
        {
            door.localRotation = Quaternion.Euler(0f, 120f, 0f);
        }
    }
}