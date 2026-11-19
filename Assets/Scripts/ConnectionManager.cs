using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ConnectionManager : MonoBehaviour
{
    public static ConnectionManager Instance { get; private set; }

    [Header("Line Render Settings")]
    public Material redStringMaterial;
    public float stringWidth = 0.02f;

    private List<ConnectionLine> activeConnections = new List<ConnectionLine>();
    public List<ConnectionLine> GetActiveConnections() { return activeConnections; }
    private Pin selectedPin;
    public bool IsConnecting() => selectedPin != null;

    private LineRenderer tempLineRenderer;
    private List<RectTransform> tempUISegments = new List<RectTransform>();
    private Transform tempUIContainer;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (redStringMaterial == null)
        {
            redStringMaterial = Resources.Load<Material>("RedMaterial");
        }

        if (redStringMaterial != null)
        {
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
            if (unlitShader != null)
            {
                redStringMaterial.shader = unlitShader;
            }
            redStringMaterial.color = Color.red;
            if (redStringMaterial.HasProperty("_BaseColor"))
            {
                redStringMaterial.SetColor("_BaseColor", Color.red);
            }
        }

        // Set up a temporary LineRenderer for drawing state
        GameObject tempObj = new GameObject("TempConnectionLine");
        tempObj.transform.parent = transform;
        tempLineRenderer = tempObj.AddComponent<LineRenderer>();
        tempLineRenderer.useWorldSpace = true;
        tempLineRenderer.startWidth = stringWidth;
        tempLineRenderer.endWidth = stringWidth;
        tempLineRenderer.startColor = Color.red;
        tempLineRenderer.endColor = Color.red;
        tempLineRenderer.positionCount = 2;
        tempLineRenderer.material = redStringMaterial;
        tempLineRenderer.enabled = false;
    }

    private void CreateTempUISegments()
    {
        if (tempUIContainer != null) return;

        GameObject targetParent = GameObject.Find("Canvas");
        if (targetParent == null) targetParent = GameObject.Find("HUDCanvas");

        Transform parentTrans = targetParent != null ? targetParent.transform : transform;

        GameObject containerObj = new GameObject("TempRedStringUI");
        containerObj.transform.SetParent(parentTrans, false);
        containerObj.transform.localPosition = new Vector3(0f, 0f, -0.5f);
        tempUIContainer = containerObj.transform;

        int segCount = 8;
        for (int i = 0; i < segCount; i++)
        {
            GameObject segObj = new GameObject($"TempSeg_{i}");
            segObj.transform.SetParent(tempUIContainer, false);

            RectTransform rt = segObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            segObj.AddComponent<CanvasRenderer>();
            Image img = segObj.AddComponent<Image>();
            img.color = new Color(0.95f, 0.15f, 0.15f, 0.95f);
            img.raycastTarget = false;

            tempUISegments.Add(rt);
        }
        tempUIContainer.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (selectedPin != null)
        {
            UpdateTempLine();
            
            // Cancel connection with Escape or Right Click
            bool cancelPressed = false;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                cancelPressed = true;
            if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
                cancelPressed = true;

            if (cancelPressed)
            {
                CancelConnection();
            }
        }
    }

    public void OnPinClicked(Pin clickedPin)
    {
        if (selectedPin == null)
        {
            // Start a new connection
            selectedPin = clickedPin;
            if (tempLineRenderer != null) tempLineRenderer.enabled = false;
        }
        else if (selectedPin == clickedPin)
        {
            // Clicked the same pin, cancel
            CancelConnection();
        }
        else
        {
            // Check if connection already exists (any direction)
            ConnectionLine existing = FindConnection(selectedPin, clickedPin);
            if (existing != null)
            {
                // Toggle behavior: disconnect them
                RemoveConnection(existing);
            }
            else
            {
                // Create a new connection
                CreateConnection(selectedPin, clickedPin);
            }
            
            CancelConnection();
        }
    }

    public void CreateConnection(Pin start, Pin end)
    {
        CreateConnection(start, end, true);
    }

    public void CreateConnection(Pin start, Pin end, bool playAudio)
    {
        GameObject lineObj = new GameObject($"Connection_{start.cardName}_To_{end.cardName}");
        lineObj.transform.parent = transform;
        ConnectionLine connection = lineObj.AddComponent<ConnectionLine>();
        
        // Use materials from manager
        connection.Setup(start, end, redStringMaterial, stringWidth);
        activeConnections.Add(connection);

        // Notify game manager of connection change
        if (DetectiveGameManager.Instance != null)
        {
            DetectiveGameManager.Instance.OnConnectionsChanged();
            if (playAudio)
            {
                DetectiveGameManager.Instance.CheckAndPlayConnectionAudio(start.cardName, end.cardName);
            }
        }
    }

    public void RemoveConnection(ConnectionLine connection)
    {
        if (activeConnections.Contains(connection))
        {
            activeConnections.Remove(connection);
        }
        Destroy(connection.gameObject);

        // Notify game manager of connection change
        if (DetectiveGameManager.Instance != null)
        {
            DetectiveGameManager.Instance.OnConnectionsChanged();
        }
    }

    private void UpdateTempLine()
    {
        if (selectedPin == null) return;
        if (Mouse.current == null) return;

        if (tempUIContainer == null) CreateTempUISegments();
        if (tempUIContainer != null && !tempUIContainer.gameObject.activeSelf)
            tempUIContainer.gameObject.SetActive(true);

        RectTransform canvasRect = tempUIContainer?.parent as RectTransform;
        if (canvasRect != null)
        {
            Canvas canvas = canvasRect.GetComponentInParent<Canvas>();
            Camera uiCamera = DetectiveGameManager.GetBoardCamera();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                if (canvas.worldCamera == null || !canvas.worldCamera.isActiveAndEnabled)
                {
                    canvas.worldCamera = uiCamera;
                }
                else
                {
                    uiCamera = canvas.worldCamera;
                }
            }

            Vector3 pinWorldPos = selectedPin.GetPinTipWorldPosition();
            Vector2 mouseScreen = Mouse.current.position.ReadValue();

            Vector2 startPos, mousePos;
            if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                Camera cam = Camera.main;
                Vector2 pinScreen = cam != null ? (Vector2)cam.WorldToScreenPoint(pinWorldPos) : (Vector2)pinWorldPos;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, pinScreen, null, out startPos);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, mouseScreen, null, out mousePos);
            }
            else
            {
                startPos = canvasRect.InverseTransformPoint(pinWorldPos);
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, mouseScreen, uiCamera, out mousePos))
                {
                    mousePos = startPos;
                }
            }

            int count = tempUISegments.Count;
            for (int i = 0; i < count; i++)
            {
                float t1 = i / (float)count;
                float t2 = (i + 1) / (float)count;

                Vector2 p1 = Vector2.Lerp(startPos, mousePos, t1);
                Vector2 p2 = Vector2.Lerp(startPos, mousePos, t2);

                Vector2 center = (p1 + p2) * 0.5f;
                Vector2 dir = p2 - p1;
                float len = dir.magnitude;
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

                RectTransform rt = tempUISegments[i];
                rt.anchoredPosition = center;
                rt.sizeDelta = new Vector2(len + 0.6f, 5f);
                rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        if (tempLineRenderer != null)
        {
            tempLineRenderer.enabled = false;
        }
    }

    public void CancelConnection()
    {
        selectedPin = null;
        if (tempLineRenderer != null) tempLineRenderer.enabled = false;
        if (tempUIContainer != null) tempUIContainer.gameObject.SetActive(false);
    }

    public void UpdateConnections()
    {
        foreach (ConnectionLine connection in activeConnections)
        {
            if (connection != null)
            {
                connection.UpdateLinePositions();
            }
        }
    }

    public ConnectionLine FindConnection(Pin p1, Pin p2)
    {
        return activeConnections.Find(c => 
            (c.startPin == p1 && c.endPin == p2) || 
            (c.startPin == p2 && c.endPin == p1)
        );
    }

    public bool AreConnected(string cardA, string cardB)
    {
        return activeConnections.Exists(c => 
            (c.startPin != null && c.endPin != null) &&
            ((c.startPin.cardName == cardA && c.endPin.cardName == cardB) || 
             (c.startPin.cardName == cardB && c.endPin.cardName == cardA))
        );
    }
}
