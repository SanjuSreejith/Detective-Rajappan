using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class ConnectionLine : MonoBehaviour
{
    public Pin startPin;
    public Pin endPin;

    private LineRenderer lineRenderer;
    
    [Header("Visual Settings")]
    public int segmentCount = 15;
    public float sagAmountMultiplier = 0.08f;
    public float zOffset = -0.06f; // Position slightly in front of UI to prevent clipping

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
    }

    public void Setup(Pin start, Pin end, Material lineMaterial, float width)
    {
        startPin = start;
        endPin = end;

        lineRenderer.material = lineMaterial;
        lineRenderer.startWidth = width;
        lineRenderer.endWidth = width;
        lineRenderer.startColor = Color.red;
        lineRenderer.endColor = Color.red;
        lineRenderer.positionCount = segmentCount;

        // Register connections with pins
        startPin.AddConnection(this);
        endPin.AddConnection(this);

        UpdateLinePositions();
    }

    public void UpdateLinePositions()
    {
        if (startPin == null || endPin == null) return;

        Vector3 p0 = startPin.GetPinTipWorldPosition();
        Vector3 p2 = endPin.GetPinTipWorldPosition();

        // Apply a small Z offset to prevent depth fighting/clipping through canvas
        p0.z += zOffset;
        p2.z += zOffset;

        // Calculate a midpoint with a downward sag (gravity effect)
        float distance = Vector3.Distance(p0, p2);
        float sagHeight = distance * sagAmountMultiplier;
        
        // Midpoint coordinates
        Vector3 p1 = Vector3.Lerp(p0, p2, 0.5f) + Vector3.down * sagHeight;

        // Generate points along the quadratic Bezier curve
        for (int i = 0; i < segmentCount; i++)
        {
            float t = i / (float)(segmentCount - 1);
            Vector3 point = CalculateQuadraticBezierPoint(t, p0, p1, p2);
            lineRenderer.SetPosition(i, point);
        }
    }

    private Vector3 CalculateQuadraticBezierPoint(float t, Vector3 p0, Vector3 p1, Vector3 p2)
    {
        // Formula: B(t) = (1-t)^2 * p0 + 2*(1-t)*t * p1 + t^2 * p2
        float u = 1 - t;
        float tt = t * t;
        float uu = u * u;
        
        Vector3 p = uu * p0;
        p += 2 * u * t * p1;
        p += tt * p2;
        
        return p;
    }

    private void OnDestroy()
    {
        // Clean up registrations
        if (startPin != null) startPin.RemoveConnection(this);
        if (endPin != null) endPin.RemoveConnection(this);
    }
}
