using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class Pin : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI Reference")]
    public Image pinImage;
    public Color hoverColor = new Color(1f, 0.5f, 0.5f, 1f);
    private Color originalColor;

    [Header("Pin Settings")]
    public string cardName;
    public bool isSuspect = false;
    
    // List of lines connected to this pin
    private List<ConnectionLine> connections = new List<ConnectionLine>();

    private void Awake()
    {
        if (pinImage == null)
            pinImage = GetComponent<Image>();
            
        if (pinImage != null)
        {
            originalColor = pinImage.color;
            if (originalColor.a == 0f)
            {
                originalColor = Color.white;
                pinImage.color = Color.white;
            }
        }
            
        // Infer card name from parent
        if (string.IsNullOrEmpty(cardName))
        {
            // Traverse up to find the main card container name
            Transform parentCard = transform.parent;
            if (parentCard != null)
            {
                cardName = parentCard.name;
                isSuspect = cardName.ToLower().Contains("photo") || cardName.ToLower().Contains("son") || cardName.ToLower().Contains("manager");
            }
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            if (ConnectionManager.Instance != null)
            {
                ConnectionManager.Instance.OnPinClicked(this);
            }
        }
        else if (eventData.button == PointerEventData.InputButton.Right)
        {
            // Right click clears all connections for this pin
            ClearAllConnections();
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (pinImage != null)
            pinImage.color = hoverColor;
            
        transform.localScale = Vector3.one * 1.15f;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (pinImage != null)
            pinImage.color = originalColor;
            
        transform.localScale = Vector3.one;
    }

    public void AddConnection(ConnectionLine connection)
    {
        if (!connections.Contains(connection))
        {
            connections.Add(connection);
        }
    }

    public void RemoveConnection(ConnectionLine connection)
    {
        if (connections.Contains(connection))
        {
            connections.Remove(connection);
        }
    }

    public List<ConnectionLine> GetConnections()
    {
        return connections;
    }

    public void ClearAllConnections()
    {
        // Copy to array to avoid modification during loop
        ConnectionLine[] lines = connections.ToArray();
        foreach (ConnectionLine line in lines)
        {
            if (ConnectionManager.Instance != null)
            {
                ConnectionManager.Instance.RemoveConnection(line);
            }
        }
        connections.Clear();
    }

    // Returns the world position of the pin tip for string attachment
    public Vector3 GetPinTipWorldPosition()
    {
        // The center of the pin image
        return transform.position;
    }
}
