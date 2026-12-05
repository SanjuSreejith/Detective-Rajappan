using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class ConnectionLine : MonoBehaviour
{
    public Pin startPin;
    public Pin endPin;

    private LineRenderer lineRenderer;
    private List<RectTransform> uiSegments = new List<RectTransform>();
    private List<Image> uiSegmentImages = new List<Image>();
    private Transform uiContainer;
    private Vector2[] cachedUiPoints;
    private Vector3 lastStartPos = new Vector3(float.NaN, float.NaN, float.NaN);
    private Vector3 lastEndPos = new Vector3(float.NaN, float.NaN, float.NaN);

    [Header("Visual Settings")]
    [Range(2, 20)]
    public int segmentCount = 6;
    public float sagAmountMultiplier = 0.08f;
    public float maxSagPixels = 25f;
    public float stringWidthPixels = 6f; // Thickness of the red string in UI pixels
    public Color stringColor = new Color(0.92f, 0.12f, 0.12f, 1f); // Vibrant detective red
    public Color hoverColor = new Color(1f, 0.85f, 0.15f, 1f);

    [Header("String Texture")]
    public Sprite stringSprite;
    public Image.Type stringImageType = Image.Type.Tiled;
    public float pixelsPerUnitMultiplier = 1f;
    public Material stringMaterial;

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        if (lineRenderer != null)
        {
            lineRenderer.enabled = false;
        }
    }

    public void Setup(Pin start, Pin end, Material lineMaterial, float width)
    {
        startPin = start;
        endPin = end;

        if (lineRenderer != null)
        {
            lineRenderer.enabled = false; // Ensure 3D LineRenderer is disabled to prevent stray world lines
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

        // Parent lines directly to the Board panel inside HUDCanvas so they share coordinates with cards
        GameObject targetParent = DetectiveGameManager.GetBoardObject();
        if (targetParent == null) targetParent = GameObject.Find("HUDCanvas");

        Transform parentTrans = targetParent != null ? targetParent.transform : transform;

        GameObject containerObj = new GameObject($"RedStringUI_{startPin?.cardName}_To_{endPin?.cardName}");
        containerObj.transform.SetParent(parentTrans, false);
        containerObj.transform.localPosition = Vector3.zero;
        containerObj.transform.SetSiblingIndex(1); // Place above board background, beneath cards
        uiContainer = containerObj.transform;

        // Create segment UI Images with interactive click-to-cut receivers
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
            img.sprite = stringSprite;
            img.type = stringSprite != null ? stringImageType : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            img.material = stringMaterial;
            img.color = stringColor;
            img.raycastTarget = true; // Interactive: can be clicked to snip/remove connection!
            img.maskable = false;

            ConnectionLineSegment segHandler = segObj.AddComponent<ConnectionLineSegment>();
            segHandler.parentLine = this;

            uiSegments.Add(rt);
            uiSegmentImages.Add(img);
        }
    }

    public void ApplyVisualSettings()
    {
        for (int i = 0; i < uiSegmentImages.Count; i++)
        {
            Image img = uiSegmentImages[i];
            if (img == null) continue;
            img.sprite = stringSprite;
            img.type = stringSprite != null ? stringImageType : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            img.material = stringMaterial;
            img.color = stringColor;
        }
        lastStartPos = new Vector3(float.NaN, float.NaN, float.NaN);
        UpdateLinePositions();
    }

    public void SetHovered(bool hovered)
    {
        Color c = hovered ? hoverColor : stringColor;
        for (int i = 0; i < uiSegmentImages.Count; i++)
        {
            if (uiSegmentImages[i] != null)
                uiSegmentImages[i].color = c;
        }
    }

    public void CutConnection()
    {
        string startName = startPin != null ? startPin.cardName : "Pin";
        string endName = endPin != null ? endPin.cardName : "Pin";

        if (ConnectionManager.Instance != null)
        {
            ConnectionManager.Instance.RemoveConnection(this);
        }

        if (DetectiveGameManager.Instance != null)
        {
            DetectiveGameManager.Instance.ShowToast($"<color=#FFD700><b>Cut String:</b></color> Disconnected {startName} and {endName}.");
            DetectiveGameManager.Instance.SaveDetectiveBoard();
        }
    }

    public void UpdateLinePositions()
    {
        if (startPin == null || endPin == null) return;

        if (uiContainer == null) CreateUISegments();

        if (lineRenderer != null)
        {
            lineRenderer.enabled = false;
        }

        RectTransform canvasRect = uiContainer?.parent as RectTransform;
        if (canvasRect == null) return;

        Canvas canvas = canvasRect.GetComponentInParent<Canvas>();
        Camera uiCamera = GetCanvasCamera(canvas);

        Vector3 w0 = startPin.GetPinTipWorldPosition();
        Vector3 w2 = endPin.GetPinTipWorldPosition();

        // Skip Bezier + Canvas layout rebuild if neither pin moved
        if ((w0 - lastStartPos).sqrMagnitude < 0.0001f && (w2 - lastEndPos).sqrMagnitude < 0.0001f)
            return;

        lastStartPos = w0;
        lastEndPos = w2;

        Vector2 p0 = WorldToCanvasPoint(canvasRect, canvas, uiCamera, w0);
        Vector2 p2 = WorldToCanvasPoint(canvasRect, canvas, uiCamera, w2);

        float distance = Vector2.Distance(p0, p2);
        float sagHeight = Mathf.Min(distance * sagAmountMultiplier, maxSagPixels);
        Vector2 p1 = Vector2.Lerp(p0, p2, 0.5f) + Vector2.down * sagHeight;

        if (cachedUiPoints == null || cachedUiPoints.Length != segmentCount)
            cachedUiPoints = new Vector2[segmentCount];

        for (int i = 0; i < segmentCount; i++)
        {
            float t = i / (float)(segmentCount - 1);
            cachedUiPoints[i] = CalculateQuadraticBezierPoint2D(t, p0, p1, p2);
        }

        // Position UI Segments along the 2D curve
        for (int i = 0; i < uiSegments.Count; i++)
        {
            if (i >= cachedUiPoints.Length - 1) break;
            Vector2 segStart = cachedUiPoints[i];
            Vector2 segEnd = cachedUiPoints[i + 1];

            Vector2 center = (segStart + segEnd) * 0.5f;
            Vector2 dir = segEnd - segStart;
            float len = dir.magnitude;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            RectTransform rt = uiSegments[i];
            rt.anchoredPosition = center;
            rt.sizeDelta = new Vector2(len + 0.8f, stringWidthPixels);
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    private Camera GetCanvasCamera(Canvas canvas)
    {
        if (canvas == null) return DetectiveGameManager.GetBoardCamera();
        if (canvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
        Camera bCam = DetectiveGameManager.GetBoardCamera();
        if (canvas.worldCamera == null || !canvas.worldCamera.isActiveAndEnabled)
        {
            canvas.worldCamera = bCam;
        }
        return canvas.worldCamera != null ? canvas.worldCamera : bCam;
    }

    private Vector2 WorldToCanvasPoint(RectTransform canvasRect, Canvas canvas, Camera uiCamera, Vector3 worldPos)
    {
        if (canvasRect == null) return Vector2.zero;
        return canvasRect.InverseTransformPoint(worldPos);
    }

    private Vector2 CalculateQuadraticBezierPoint2D(float t, Vector2 p0, Vector2 p1, Vector2 p2)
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

public class ConnectionLineSegment : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public ConnectionLine parentLine;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (parentLine != null)
        {
            parentLine.CutConnection();
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (parentLine != null)
        {
            parentLine.SetHovered(true);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (parentLine != null)
        {
            parentLine.SetHovered(false);
        }
    }
}
