using UnityEngine;
using UnityEngine.InputSystem;

public class CameraController : MonoBehaviour
{
    private Camera cam;

    [Header("Zoom Settings")]
    public float zoomSpeed = 0.005f; 
    public float minZ = -1f;       // Furthest zoom (6 units from board at z=5)
    public float maxZ = 3.8f;      // Closest zoom (1.2 units from board at z=5)
    private float targetZ;

    [Header("Pan Settings")]
    public float panSpeed = 0.5f;
    public float minX = -1f;       // Panning bounds centered around board (x=0.948)
    public float maxX = 3f;
    public float minY = 0f;        // Panning bounds centered around board (y=1.052)
    public float maxY = 2f;

    private Vector2 lastMousePosition;
    private Vector3 targetPosition;
    public float lerpSpeed = 10f;

    [Header("Bag Offset Settings")]
    [Range(0f, 1f)]
    public float bagOffsetInterpolation = 0f; // 0 (closed) to 1 (open)

    private void Awake()
    {
        cam = GetComponent<Camera>();
        PositionCameraToBoard();
    }

    private void Start()
    {
        if (cam == null) cam = GetComponent<Camera>();
        PositionCameraToBoard();
    }

    private void OnEnable()
    {
        if (cam == null) cam = GetComponent<Camera>();
        PositionCameraToBoard();
    }

    public void PositionCameraToBoard()
    {
        GameObject suspectBoard = GameObject.Find("SuspectBoard");
        if (suspectBoard != null)
        {
            Vector3 bPos = suspectBoard.transform.position;
            float boardX = bPos.x;
            float boardY = bPos.y;
            float boardZ = bPos.z;

            minZ = boardZ - 3.5f;
            maxZ = boardZ - 1.2f;
            minX = boardX - 2.0f;
            maxX = boardX + 2.0f;
            minY = boardY - 1.5f;
            maxY = boardY + 1.5f;

            transform.position = new Vector3(boardX, boardY, boardZ - 2.2f);
            transform.rotation = Quaternion.identity;
        }
        else
        {
            transform.position = new Vector3(0.948f, 1.052f, 2.8f);
            transform.rotation = Quaternion.identity;
        }
        
        targetZ = transform.position.z;
        targetPosition = transform.position;
    }

    private void Update()
    {
        HandleZoom();
        HandlePan();
        
        // Interpolate position smoothly
        Vector3 currentPos = transform.position;
        currentPos.x = Mathf.Lerp(currentPos.x, targetPosition.x, Time.deltaTime * lerpSpeed);
        currentPos.y = Mathf.Lerp(currentPos.y, targetPosition.y, Time.deltaTime * lerpSpeed);
        currentPos.z = Mathf.Lerp(currentPos.z, targetZ, Time.deltaTime * lerpSpeed);
        transform.position = currentPos;
    }

    private void HandleZoom()
    {
        if (Mouse.current == null) return;

        // Prevent camera zoom if mouse is hovering over a UI element (like the Detective Log)
        if (UnityEngine.EventSystems.EventSystem.current != null && 
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }
        
        Vector2 scrollValue = Mouse.current.scroll.ReadValue();
        float scrollInput = scrollValue.y;
        
        if (Mathf.Abs(scrollInput) > 0.01f)
        {
            targetZ += scrollInput * zoomSpeed;
            targetZ = Mathf.Clamp(targetZ, minZ, maxZ);
        }
    }

    private void HandlePan()
    {
        if (Mouse.current == null) return;

        bool rightPressed = Mouse.current.rightButton.wasPressedThisFrame;
        bool middlePressed = Mouse.current.middleButton.wasPressedThisFrame;
        bool rightHeld = Mouse.current.rightButton.isPressed;
        bool middleHeld = Mouse.current.middleButton.isPressed;

        Vector2 currentMousePos = Mouse.current.position.ReadValue();

        if (rightPressed || middlePressed)
        {
            lastMousePosition = currentMousePos;
        }

        if (rightHeld || middleHeld)
        {
            Vector2 delta = currentMousePos - lastMousePosition;
            
            float moveX = -delta.x * panSpeed * 0.002f;
            float moveY = -delta.y * panSpeed * 0.002f;

            targetPosition.x += moveX;
            targetPosition.y += moveY;

            // Clamp pan boundaries centered on the board
            targetPosition.x = Mathf.Clamp(targetPosition.x, minX, maxX);
            targetPosition.y = Mathf.Clamp(targetPosition.y, minY, maxY);

            lastMousePosition = currentMousePos;
        }
    }
}
