using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class DetectiveMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraHolder;
    [SerializeField] private Animator animator;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 2f;
    [SerializeField] private float speedWalkSpeed = 4f;
    [SerializeField] private float crouchSpeed = 1.2f;
    [SerializeField] private float acceleration = 8f;

    [Header("Jump")]
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;

    [Header("Look")]
    [SerializeField] private float mouseSensitivity = 0.25f;
    [SerializeField] private float maxLookAngle = 80f;
    [SerializeField] private float turnSmoothness = 12f;

    [Header("Head Bob")]
    [SerializeField] private float walkBobSpeed = 6f;
    [SerializeField] private float walkBobAmount = 0.025f;

    [SerializeField] private float speedWalkBobSpeed = 9f;
    [SerializeField] private float speedWalkBobAmount = 0.04f;

    [Header("Crouch")]
    [SerializeField] private float standingHeight = 2f;
    [SerializeField] private float crouchingHeight = 1f;

    private CharacterController controller;

    private Vector2 moveInput;
    private Vector2 lookInput;

    private float verticalVelocity;
    private float cameraPitch;
    private float targetYaw;

    private float currentSpeed;
    private float defaultCameraY;
    private float bobTimer;

    private bool speedWalking;
    private bool crouching;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (cameraHolder == null)
        {
            Camera cam = GetComponentInChildren<Camera>();

            if (cam != null)
                cameraHolder = cam.transform;
        }

        targetYaw = transform.eulerAngles.y;

        if (cameraHolder != null)
            defaultCameraY = cameraHolder.localPosition.y;
    }

    private void Update()
    {
        HandleLook();
        HandleMovement();
        HandleHeadBob();
        UpdateAnimations();
    }

    private void HandleMovement()
    {
        float targetSpeed = walkSpeed;

        if (speedWalking)
            targetSpeed = speedWalkSpeed;

        if (crouching)
            targetSpeed = crouchSpeed;

        currentSpeed = Mathf.Lerp(
            currentSpeed,
            targetSpeed,
            acceleration * Time.deltaTime);

        Vector3 moveDirection =
            transform.right * moveInput.x +
            transform.forward * moveInput.y;

        if (controller.isGrounded && verticalVelocity < 0)
            verticalVelocity = -2f;

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 finalMove =
            moveDirection.normalized * currentSpeed;

        finalMove.y = verticalVelocity;

        controller.Move(finalMove * Time.deltaTime);
    }

    private void HandleLook()
    {
        float mouseX = lookInput.x * mouseSensitivity;
        float mouseY = lookInput.y * mouseSensitivity;

        targetYaw += mouseX;

        float smoothYaw = Mathf.LerpAngle(
            transform.eulerAngles.y,
            targetYaw,
            turnSmoothness * Time.deltaTime);

        transform.rotation =
            Quaternion.Euler(0f, smoothYaw, 0f);

        cameraPitch -= mouseY;
        cameraPitch = Mathf.Clamp(
            cameraPitch,
            -maxLookAngle,
            maxLookAngle);

        if (cameraHolder != null)
        {
            cameraHolder.localRotation =
                Quaternion.Euler(cameraPitch, 0f, 0f);
        }
    }

    private void HandleHeadBob()
    {
        if (cameraHolder == null)
            return;

        bool isMoving =
            controller.isGrounded &&
            moveInput.sqrMagnitude > 0.01f;

        if (!isMoving)
        {
            bobTimer = 0f;

            Vector3 pos = cameraHolder.localPosition;
            pos.y = Mathf.Lerp(
                pos.y,
                defaultCameraY,
                8f * Time.deltaTime);

            cameraHolder.localPosition = pos;
            return;
        }

        float bobSpeed =
            speedWalking
            ? speedWalkBobSpeed
            : walkBobSpeed;

        float bobAmount =
            speedWalking
            ? speedWalkBobAmount
            : walkBobAmount;

        bobTimer += Time.deltaTime * bobSpeed;

        Vector3 camPos = cameraHolder.localPosition;

        camPos.y = defaultCameraY +
                   Mathf.Sin(bobTimer) * bobAmount;

        cameraHolder.localPosition = camPos;
    }

    private void UpdateAnimations()
    {
        if (animator == null)
            return;

        bool isWalking =
            moveInput.sqrMagnitude > 0.01f;

        animator.SetBool("isWalking", isWalking);
    }

    // INPUT SYSTEM

    public void OnMove(InputValue value)
    {
        moveInput = value.Get<Vector2>();
    }

    public void OnLook(InputValue value)
    {
        lookInput = value.Get<Vector2>();
    }

    public void OnSpeedWalk(InputValue value)
    {
        speedWalking = value.isPressed;
    }

    public void OnJump(InputValue value)
    {
        if (!value.isPressed)
            return;

        if (controller.isGrounded)
        {
            verticalVelocity =
                Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
    }

    public void OnCrouch(InputValue value)
    {
        if (!value.isPressed)
            return;

        crouching = !crouching;

        controller.height =
            crouching
            ? crouchingHeight
            : standingHeight;

        controller.center =
            new Vector3(
                0f,
                controller.height / 2f,
                0f);

        if (cameraHolder != null)
        {
            defaultCameraY =
                crouching ? 0.7f : 1.6f;
        }
    }
}