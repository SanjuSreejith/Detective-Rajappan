using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UIOutline = UnityEngine.UI.Outline;
public class DraggableItem : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private Vector2 offset;
    private bool wasDragged = false;
    private bool isHovered = false;
    
    [Header("Hover Animation Settings")]
    public float hoverScaleMultiplier = 1.05f;
    public float transitionSpeed = 10f;
    private Vector3 targetScale;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    private UIOutline itemOutline;

    private void Update()
    {
        // Smoothly transition scale for hover effect based on parent container
        bool inBag = transform.parent != null && transform.parent.name == "BagContent";
        Vector3 baseScale = inBag ? new Vector3(0.4f, 0.4f, 0.4f) : Vector3.one;
        targetScale = isHovered ? baseScale * hoverScaleMultiplier : baseScale;
        rectTransform.localScale = Vector3.Lerp(rectTransform.localScale, targetScale, Time.deltaTime * transitionSpeed);

        // Lazily fetch the Outline component
        if (itemOutline == null)
        {
            itemOutline = GetComponent<UIOutline>();
        }

        //// Dynamic outline highlight on hover to distinguish from background clues
        //if (itemOutline != null)
        //{
        //    if (isHovered)
        //    {
        //        itemOutline.effectColor = new Color(1f, 0.85f, 0.2f, 0.9f); // Glowing gold highlight
        //        itemOutline.effectDistance = new Vector2(3f, -3f);
        //    }
        //    else
        //    {
        //        // Soft realistic dark shadow
        //        itemOutline.effectColor = new Color(0.08f, 0.05f, 0.02f, 0.5f);
        //        itemOutline.effectDistance = new Vector2(2f, -3f);
        //    }
        //}
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            if (!wasDragged)
            {
                Pin cardPin = GetComponentInChildren<Pin>();
                if (ConnectionManager.Instance != null && ConnectionManager.Instance.IsConnecting() && cardPin != null)
                {
                    ConnectionManager.Instance.OnPinClicked(cardPin);
                }
                else if (DetectiveGameManager.Instance != null)
                {
                    DetectiveGameManager.Instance.InspectClue(gameObject.name);
                }
            }
            wasDragged = false;
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        wasDragged = true;
        isHovered = true;
        canvasGroup.alpha = 0.85f;
        canvasGroup.blocksRaycasts = false;
        
        if (DetectiveGameManager.Instance != null)
        {
            DetectiveGameManager.Instance.OnCardDragStarted(gameObject.name);
        }

        // Parent to the World Space Canvas (boardCanvas) so we can drag it in world space and keep connection lines attached
        GameObject boardCanvasObj = GameObject.Find("Canvas");
        if (boardCanvasObj != null)
        {
            transform.SetParent(boardCanvasObj.transform, false);
            transform.SetAsLastSibling();
            
            // Force anchors and pivot to center so positioned coordinates behave correctly
            rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);

            // Restore scale and size if it was in the bag
            if (gameObject.name.EndsWith("Photo"))
            {
                rectTransform.sizeDelta = new Vector2(162f, 198f);
            }
            else
            {
                rectTransform.sizeDelta = new Vector2(99f, 119f);
            }
            
            // Position under mouse in UI/World Space
            RectTransform boardRect = boardCanvasObj.GetComponent<RectTransform>();
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                boardRect, 
                eventData.position, 
                eventData.pressEventCamera, 
                out Vector2 localPoint
            ))
            {
                rectTransform.anchoredPosition = localPoint;
            }
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        GameObject boardCanvasObj = GameObject.Find("Canvas");
        if (boardCanvasObj != null)
        {
            RectTransform boardRect = boardCanvasObj.GetComponent<RectTransform>();
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                boardRect, 
                eventData.position, 
                eventData.pressEventCamera, 
                out Vector2 localPoint
            ))
            {
                rectTransform.anchoredPosition = localPoint;
            }
        }

        // Dynamically update connection lines to follow the card in real-time
        if (ConnectionManager.Instance != null)
        {
            ConnectionManager.Instance.UpdateConnections();
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        canvasGroup.alpha = 1.0f;
        canvasGroup.blocksRaycasts = true;
        isHovered = false;
        
        if (DetectiveGameManager.Instance != null)
        {
            if (DetectiveGameManager.Instance.IsPointInBag(eventData.position))
            {
                // Clear connections when returned to the clue bag
                Pin pin = GetComponentInChildren<Pin>();
                if (pin != null)
                {
                    pin.ClearAllConnections();
                }
                DetectiveGameManager.Instance.PutCardInBag(gameObject);
            }
            else
            {
                // Pass eventData.position (screen space coordinates of the drop)
                DetectiveGameManager.Instance.PlaceCardOnBoard(gameObject, eventData.position);
            }
        }
    }
}
