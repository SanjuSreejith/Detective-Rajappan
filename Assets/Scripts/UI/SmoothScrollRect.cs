using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class SmoothScrollRect : MonoBehaviour, IScrollHandler
{
    private ScrollRect scrollRect;
    private float targetPosition;
    private bool isLerping = false;
    
    [Header("Smooth Settings")]
    public float smoothSpeed = 12f;
    public float scrollSensitivity = 0.15f; // Portion of the scroll view to move per scroll wheel tick

    private void Awake()
    {
        scrollRect = GetComponent<ScrollRect>();
        if (scrollRect != null)
        {
            scrollRect.scrollSensitivity = 0f; // Disable built-in jumpy scrolling
            targetPosition = scrollRect.horizontalNormalizedPosition;
        }
    }

    private void OnEnable()
    {
        if (scrollRect != null)
        {
            targetPosition = scrollRect.horizontalNormalizedPosition;
            isLerping = false;
        }
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (scrollRect == null) return;

        // Invert vertical scroll wheel so:
        // Scroll down (negative y delta) -> moves view right (increases normalized position)
        // Scroll up (positive y delta) -> moves view left (decreases normalized position)
        float scrollDelta = -eventData.scrollDelta.y;

        // Also add horizontal scroll wheel input (e.g. from trackpads or tilt wheels)
        // Positive x delta means scrolling right, which should increase normalized position
        scrollDelta += eventData.scrollDelta.x;

        targetPosition += scrollDelta * scrollSensitivity;
        targetPosition = Mathf.Clamp01(targetPosition);
        isLerping = true;
    }

    private void Update()
    {
        if (scrollRect == null) return;

        // If the user is dragging or the scroll rect has non-trivial drag velocity, sync target position
        if (scrollRect.velocity.magnitude > 0.05f || (Mouse.current != null && Mouse.current.leftButton.isPressed))
        {
            targetPosition = scrollRect.horizontalNormalizedPosition;
            isLerping = false;
            return;
        }

        if (isLerping)
        {
            scrollRect.horizontalNormalizedPosition = Mathf.Lerp(scrollRect.horizontalNormalizedPosition, targetPosition, Time.deltaTime * smoothSpeed);
            if (Mathf.Abs(scrollRect.horizontalNormalizedPosition - targetPosition) < 0.0005f)
            {
                scrollRect.horizontalNormalizedPosition = targetPosition;
                isLerping = false;
            }
        }
    }
}
