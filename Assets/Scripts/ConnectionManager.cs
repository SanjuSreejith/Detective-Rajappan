using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class ConnectionManager : MonoBehaviour
{
    public static ConnectionManager Instance { get; private set; }

    [Header("Line Render Settings")]
    public Material redStringMaterial;
    public float stringWidth = 0.02f;

    private List<ConnectionLine> activeConnections = new List<ConnectionLine>();
    public List<ConnectionLine> GetActiveConnections() { return activeConnections; }
    private Pin selectedPin;
    private LineRenderer tempLineRenderer;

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
        // Dynamically load the material if it was not assigned in the inspector
        if (redStringMaterial == null)
        {
            redStringMaterial = Resources.Load<Material>("RedMaterial");
        }

        if (redStringMaterial != null)
        {
            // Use an Unlit shader so the connection lines are vibrant red and not affected by lighting shadows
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
            tempLineRenderer.enabled = true;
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
            
            selectedPin = null;
            tempLineRenderer.enabled = false;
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

        Vector3 startPos = selectedPin.GetPinTipWorldPosition();
        startPos.z += -0.06f; // slight Z offset
        
        // Find world position of mouse on the same Z plane as startPin
        if (Mouse.current == null) return;
        Vector2 mousePos = Mouse.current.position.ReadValue();
        Vector3 mouseScreenPos = new Vector3(mousePos.x, mousePos.y, Mathf.Abs(Camera.main.transform.position.z - startPos.z));
        Vector3 mouseWorldPos = Camera.main.ScreenToWorldPoint(mouseScreenPos);
        
        tempLineRenderer.SetPosition(0, startPos);
        tempLineRenderer.SetPosition(1, mouseWorldPos);
    }

    public void CancelConnection()
    {
        selectedPin = null;
        tempLineRenderer.enabled = false;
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
            (c.startPin.cardName == cardA && c.endPin.cardName == cardB) || 
            (c.startPin.cardName == cardB && c.endPin.cardName == cardA)
        );
    }
}
