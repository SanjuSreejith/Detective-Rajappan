using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float walkingSpeed = 5.5f;
    public float runSpeed = 8.5f;
    public float jumpSpeed = 5.0f;
    public float gravity = 15.0f;

    [Header("Look Settings")]
    public float lookSpeed = 1.8f;
    public float lookXLimit = 85f;

    [Header("State")]
    public bool canMove = true;

    private CharacterController characterController;
    private Camera playerCamera;
    private Camera overviewCamera;
    private Vector3 moveDirection = Vector3.zero;
    private float rotationX = 0f;

    void Start()
    {
        characterController = GetComponent<CharacterController>();
        playerCamera = GetComponentInChildren<Camera>(true);

        // Apply High Visual Clarity & Sharpness Quality Settings
        QualitySettings.globalTextureMipmapLimit = 0; // Full 100% uncompressed texture resolution
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; // Sharp floor/wall textures at angles
        QualitySettings.shadowDistance = 60f;

        if (playerCamera != null)
        {
            playerCamera.allowHDR = true;
            playerCamera.allowMSAA = true;
            playerCamera.fieldOfView = 70f;

            var camData = playerCamera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (camData == null)
            {
                camData = playerCamera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            }
            if (camData != null)
            {
                camData.renderShadows = true;
                camData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = UnityEngine.Rendering.Universal.AntialiasingQuality.High;
            }
        }

        // Find optional overview camera in scene for view toggling
        var ovObj = GameObject.Find("OverviewCamera");
        if (ovObj != null) overviewCamera = ovObj.GetComponent<Camera>();

        // Lock cursor to screen for first-person gameplay
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);

        // Toggle Cursor lock state on ESC
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = Cursor.lockState == CursorLockMode.Locked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = (Cursor.lockState == CursorLockMode.None);
        }

        // Lock cursor back when clicking in game view
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.None)
        {
            Cursor.lockState = Cursor.lockState == CursorLockMode.Locked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Toggle between First-Person View and Top-Down Overview with 'C' or 'Tab'
        if (Keyboard.current != null && (Keyboard.current.cKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame))
        {
            ToggleCameraView();
        }

        // Calculate Movement Inputs
        Vector3 forward = transform.TransformDirection(Vector3.forward);
        Vector3 right = transform.TransformDirection(Vector3.right);

        bool isRunning = (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed);
        float curSpeed = isRunning ? runSpeed : walkingSpeed;

        float forwardInput = 0f;
        float strafeInput = 0f;

        // New Input System
        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) forwardInput += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) forwardInput -= 1f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) strafeInput -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) strafeInput += 1f;
        }
        else
        {
            // Legacy Input Fallback
            forwardInput = Input.GetAxisRaw("Vertical");
            strafeInput = Input.GetAxisRaw("Horizontal");
        }

        float curSpeedForward = canMove ? curSpeed * forwardInput : 0f;
        float curSpeedStrafe = canMove ? curSpeed * strafeInput : 0f;

        float movementDirectionY = moveDirection.y;
        moveDirection = (forward * curSpeedForward) + (right * curSpeedStrafe);

        // Jump
        if (canMove && characterController.isGrounded)
        {
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                movementDirectionY = jumpSpeed;
            }
            else
            {
                movementDirectionY = -2f; // Downward grounded stick force
            }
        }
        else
        {
            movementDirectionY -= gravity * Time.deltaTime;
        }

        moveDirection.y = movementDirectionY;
        characterController.Move(moveDirection * Time.deltaTime);

        // Mouse Look Rotation
        if (canMove && playerCamera != null && playerCamera.gameObject.activeSelf && Cursor.lockState == CursorLockMode.Locked)
        {
            float mouseX = 0f;
            float mouseY = 0f;

            if (Mouse.current != null)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                mouseX = delta.x * 0.1f * lookSpeed;
                mouseY = delta.y * 0.1f * lookSpeed;
            }
            else
            {
                mouseX = Input.GetAxis("Mouse X") * lookSpeed;
                mouseY = Input.GetAxis("Mouse Y") * lookSpeed;
            }

            rotationX += -mouseY;
            rotationX = Mathf.Clamp(rotationX, -lookXLimit, lookXLimit);
            playerCamera.transform.localRotation = Quaternion.Euler(rotationX, 0, 0);
            transform.rotation *= Quaternion.Euler(0, mouseX, 0);
        }
    }

    private void ToggleCameraView()
    {
        if (playerCamera == null || overviewCamera == null) return;

        bool isFpActive = playerCamera.gameObject.activeSelf;
        playerCamera.gameObject.SetActive(!isFpActive);
        overviewCamera.gameObject.SetActive(isFpActive);

        if (!isFpActive)
        {
            playerCamera.gameObject.tag = "MainCamera";
            if (overviewCamera.gameObject.CompareTag("MainCamera"))
                overviewCamera.gameObject.tag = "Untagged";
        }
        else
        {
            overviewCamera.gameObject.tag = "MainCamera";
            if (playerCamera.gameObject.CompareTag("MainCamera"))
                playerCamera.gameObject.tag = "Untagged";
        }
    }
}
