using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UIOutline = UnityEngine.UI.Outline;

public class DraggableItem : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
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
        Vector3 baseScale = Vector3.one;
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
        else if (eventData.button == PointerEventData.InputButton.Right)
        {
            // Right-click removes placed clue card from the board and returns it to the clue bag
            if (!gameObject.name.EndsWith("Photo") && !gameObject.name.StartsWith("StickyNote"))
            {
                Pin pin = GetComponentInChildren<Pin>();
                if (pin != null)
                {
                    pin.ClearAllConnections();
                }
                if (DetectiveGameManager.Instance != null)
                {
                    DetectiveGameManager.Instance.PutCardInBag(gameObject);
                    DetectiveGameManager.Instance.ShowToast($"Returned {gameObject.name} to clue bag.");
                }
            }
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

        // Parent to the Board panel inside HUDCanvas so clues move in board space
        GameObject boardCanvasObj = DetectiveGameManager.GetBoardObject();
        if (boardCanvasObj != null)
        {
            transform.SetParent(boardCanvasObj.transform, false);
            transform.SetAsLastSibling();
            
            // Force anchors and pivot to center so positioned coordinates behave correctly
            rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.localScale = Vector3.one;

            // Restore scale and size if it was in the bag
            if (gameObject.name.EndsWith("Photo"))
            {
                rectTransform.sizeDelta = new Vector2(140f, 175f);
            }
            else
            {
                rectTransform.sizeDelta = new Vector2(95f, 115f);
            }
            
            // Show Pin while dragging on board
            Transform pin = transform.Find("Pin");
            if (pin != null)
            {
                pin.gameObject.SetActive(true);
                pin.SetAsLastSibling();
            }

            // Hide CardTitle while on board for clean visuals
            Transform cardTitle = transform.Find("CardTitle");
            if (cardTitle != null) cardTitle.gameObject.SetActive(false);

            // Synchronize layer with board canvas
            gameObject.layer = boardCanvasObj.layer;
            foreach (Transform child in transform)
            {
                child.gameObject.layer = boardCanvasObj.layer;
            }

            // Position under mouse in Board space
            RectTransform boardRect = boardCanvasObj.GetComponent<RectTransform>();
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                boardRect, 
                eventData.position, 
                null, 
                out Vector2 localPoint
            ))
            {
                Vector2 halfBoard = boardRect.rect.size * 0.5f;
                Vector2 halfCard = rectTransform.sizeDelta * 0.5f;
                localPoint.x = Mathf.Clamp(localPoint.x, -halfBoard.x + halfCard.x, halfBoard.x - halfCard.x);
                localPoint.y = Mathf.Clamp(localPoint.y, -halfBoard.y + halfCard.y, halfBoard.y - halfCard.y);
                rectTransform.anchoredPosition = localPoint;
                rectTransform.localPosition = new Vector3(rectTransform.localPosition.x, rectTransform.localPosition.y, 0f);
            }
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        GameObject boardCanvasObj = DetectiveGameManager.GetBoardObject();
        if (boardCanvasObj != null)
        {
            RectTransform boardRect = boardCanvasObj.GetComponent<RectTransform>();
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                boardRect, 
                eventData.position, 
                null, 
                out Vector2 localPoint
            ))
            {
                Vector2 halfBoard = boardRect.rect.size * 0.5f;
                Vector2 halfCard = rectTransform.sizeDelta * 0.5f;
                localPoint.x = Mathf.Clamp(localPoint.x, -halfBoard.x + halfCard.x, halfBoard.x - halfCard.x);
                localPoint.y = Mathf.Clamp(localPoint.y, -halfBoard.y + halfCard.y, halfBoard.y - halfCard.y);
                rectTransform.anchoredPosition = localPoint;
                rectTransform.localPosition = new Vector3(rectTransform.localPosition.x, rectTransform.localPosition.y, 0f);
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
            if (DetectiveGameManager.Instance.IsPointInAccuseSlot(eventData.position) && gameObject.name.EndsWith("Photo"))
            {
                DetectiveGameManager.Instance.SnapCardToFinalSuspect(gameObject);
            }
            else if (DetectiveGameManager.Instance.IsPointInBag(eventData.position))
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
