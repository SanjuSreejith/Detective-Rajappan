using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ConnectionLine : MonoBehaviour
{
    public Pin startPin;
    public Pin endPin;

    private LineRenderer lineRenderer;
    private List<RectTransform> uiSegments = new List<RectTransform>();
    private Transform uiContainer;

    [Header("Visual Settings")]
    public int segmentCount = 15;
    public float sagAmountMultiplier = 0.08f;
    public float stringWidthPixels = 5f; // Thickness of the red string in UI pixels
    public Color stringColor = new Color(0.92f, 0.12f, 0.12f, 1f); // Vibrant detective red

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
    }

    public void Setup(Pin start, Pin end, Material lineMaterial, float width)
    {
        startPin = start;
        endPin = end;

        if (lineRenderer != null)
        {
            lineRenderer.useWorldSpace = true;
            if (lineMaterial != null) lineRenderer.material = lineMaterial;
            lineRenderer.startWidth = width;
            lineRenderer.endWidth = width;
            lineRenderer.startColor = Color.red;
            lineRenderer.endColor = Color.red;
            lineRenderer.positionCount = segmentCount;
        }

        // Register connections with pins
        if (startPin != null) startPin.AddConnection(this);
        if (endPin != null) endPin.AddConnection(this);

        CreateUISegments();
        UpdateLinePositions();
    }

    private void CreateUISegments()
    {
        if (uiContainer != null) return;

        // Container parented to SuspectBoardUIPanel or HUDCanvas or root Canvas
        GameObject targetParent = GameObject.Find("SuspectBoardUIPanel");
        if (targetParent == null) targetParent = GameObject.Find("HUDCanvas");
        if (targetParent == null) targetParent = GameObject.Find("Canvas");

        Transform parentTrans = targetParent != null ? targetParent.transform : transform;

        GameObject containerObj = new GameObject($"RedStringUI_{startPin?.cardName}_To_{endPin?.cardName}");
        containerObj.transform.SetParent(parentTrans, false);
        containerObj.transform.SetSiblingIndex(1); // Place above board background, beneath cards
        uiContainer = containerObj.transform;

        // Create segment UI Images
        for (int i = 0; i < segmentCount - 1; i++)
        {
            GameObject segObj = new GameObject($"Seg_{i}");
            segObj.transform.SetParent(uiContainer, false);

            RectTransform rt = segObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            segObj.AddComponent<CanvasRenderer>();
            Image img = segObj.AddComponent<Image>();
            img.color = stringColor;
            img.raycastTarget = false;

            uiSegments.Add(rt);
        }
    }

    public void UpdateLinePositions()
    {
        if (startPin == null || endPin == null) return;

        if (uiContainer == null) CreateUISegments();

        RectTransform canvasRect = uiContainer?.parent as RectTransform;
        if (canvasRect == null) return;

        Vector2 p0, p2;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, startPin.GetPinTipWorldPosition(), null, out p0);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, endPin.GetPinTipWorldPosition(), null, out p2);

        float distance = Vector2.Distance(p0, p2);
        float sagHeight = distance * sagAmountMultiplier;
        Vector2 p1 = Vector2.Lerp(p0, p2, 0.5f) + Vector2.down * sagHeight;

        Vector2[] points = new Vector2[segmentCount];
        for (int i = 0; i < segmentCount; i++)
        {
            float t = i / (float)(segmentCount - 1);
            points[i] = CalculateQuadraticBezierPoint(t, p0, p1, p2);

            if (lineRenderer != null && lineRenderer.enabled)
            {
                lineRenderer.SetPosition(i, new Vector3(points[i].x, points[i].y, -0.06f));
            }
        }

        // Position UI Segments along the curve
        for (int i = 0; i < uiSegments.Count; i++)
        {
            if (i >= points.Length - 1) break;
            Vector2 segStart = points[i];
            Vector2 segEnd = points[i + 1];

            Vector2 center = (segStart + segEnd) * 0.5f;
            Vector2 dir = segEnd - segStart;
            float len = dir.magnitude;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            RectTransform rt = uiSegments[i];
            rt.anchoredPosition = center;
            rt.sizeDelta = new Vector2(len + 0.6f, stringWidthPixels);
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    private Vector2 CalculateQuadraticBezierPoint(float t, Vector2 p0, Vector2 p1, Vector2 p2)
    {
        float u = 1f - t;
        float tt = t * t;
        float uu = u * u;
        return (uu * p0) + (2f * u * t * p1) + (tt * p2);
    }

    private void OnDestroy()
    {
        if (startPin != null) startPin.RemoveConnection(this);
        if (endPin != null) endPin.RemoveConnection(this);

        if (uiContainer != null)
        {
            Destroy(uiContainer.gameObject);
        }
    }
}
