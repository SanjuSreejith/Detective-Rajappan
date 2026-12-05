using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Controls the physical diary UI panel, its fade transitions, cover/page-turn animations,
/// player input/cursor locking, and live synchronization with <see cref="DiaryManager"/>.
/// </summary>
public class DiaryUIController : MonoBehaviour
{
    [Header("Panel & Fade")]
    [SerializeField] private GameObject diaryPanel;
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField, Min(0.05f)] private float panelFadeDuration = 0.25f;

    [Header("Diary Animation")]
    [SerializeField] private Animator diaryAnimator;
    [SerializeField] private string idleDiaryStateName = "IdleDiary";
    [SerializeField] private string openDiaryStateName = "OpenDiary";
    [SerializeField] private string closeDiaryStateName = "CloseDiary";

    [Header("Page Animation")]
    [SerializeField] private Animator pageAnimator;
    [SerializeField] private GameObject pageObject;
    [SerializeField] private string pageForwardStateName = "PageForward";
    [SerializeField] private string pageBackwardStateName = "PageBackward";
    [SerializeField] private bool overridePageTurnSpeed = false;
    [SerializeField, Min(0.1f)] private float pageForwardSpeed = 1f;
    [SerializeField, Min(0.1f)] private float pageBackwardSpeed = 1f;

    [Header("UI Controls & Content")]
    [SerializeField] private GameObject diaryContentRoot;
    [SerializeField] private Button openDiaryButton;
    [SerializeField] private Button closeDiaryButton;
    [SerializeField] private Button nextPageButton;
    [SerializeField] private Button previousPageButton;
    [SerializeField] private TextMeshProUGUI leftPageText;
    [SerializeField] private TextMeshProUGUI rightPageText;
    [SerializeField] private TextMeshProUGUI pageNumberText;

    [Header("Keyboard Navigation")]
    [SerializeField] private bool enableKeyboardControls = true;
    [SerializeField] private bool showOnScreenButtons = false;
    [SerializeField, Min(0.05f)] private float pageTextFadeDuration = 0.15f;

    [Header("Animation Safety")]
    [SerializeField, Min(1f)] private float animationWaitTimeout = 30f;

    private const string OPEN_TRIGGER = "Open";
    private const string CLOSE_TRIGGER = "Close";
    private const string NEXT_TRIGGER = "NextPage";
    private const string PREVIOUS_TRIGGER = "PreviousPage";
    private const string PAGE_FORWARD_SPEED = "PageForward_Speed";
    private const string PAGE_BACKWARD_SPEED = "PageBackward_Speed";

    private bool isInitialized;
    private bool isPanelVisible;
    private bool isOpen;
    private bool isAnimating;
    private int currentPage;
    private bool isSubscribedToDiaryManager;

    // Saved player & cursor state restored when the diary closes
    private bool hasSavedInputState;
    private CursorLockMode previousCursorLockState;
    private bool previousCursorVisible;
    private DetectiveMovement cachedDetectiveMovement;
    private bool previousDetectiveMovementEnabled;
    private FirstPersonController cachedFirstPersonController;
    private bool previousFirstPersonCanMove;
    private PlayerMovement cachedPlayerMovement;
    private bool previousPlayerMovementEnabled;
    private CameraController cachedCameraController;
    private bool previousCameraControllerEnabled;

    private int TotalPages
    {
        get
        {
            if (DiaryManager.Instance == null) return 1;
            int count = DiaryManager.Instance.GetInvestigationEntries().Count;
            return Mathf.Max(1, Mathf.CeilToInt(count / 2f));
        }
    }

    private void Awake()
    {
        EnsureInitialized();

        // Ensure DiaryPanel starts hidden on gameplay entry unless ShowDiaryPanel already activated it
        if (!isPanelVisible && !isAnimating)
        {
            ResetToHiddenImmediate();
        }
    }

    private void EnsureInitialized()
    {
        if (isInitialized) return;
        isInitialized = true;

        if (diaryPanel == null)
            diaryPanel = gameObject;

        if (panelCanvasGroup == null && diaryPanel != null)
            panelCanvasGroup = diaryPanel.GetComponent<CanvasGroup>();

        if (panelCanvasGroup == null && diaryPanel != null)
            panelCanvasGroup = diaryPanel.AddComponent<CanvasGroup>();

        DiaryManager.EnsureInstance();
        ValidateReferences();
        BindButtons();
    }

    private void OnEnable()
    {
        SubscribeToDiaryManager();
    }

    private void OnDisable()
    {
        UnsubscribeFromDiaryManager();
    }

    private void OnDestroy()
    {
        UnsubscribeFromDiaryManager();
        RestorePlayerInputAndCursor();
    }

    private void Update()
    {
        if (!enableKeyboardControls || !isPanelVisible || isAnimating)
            return;

        if (!isOpen)
        {
            if (WasKeyPressed(Key.Enter, KeyCode.Return) ||
                WasKeyPressed(Key.NumpadEnter, KeyCode.KeypadEnter) ||
                WasKeyPressed(Key.Space, KeyCode.Space))
            {
                OpenDiary();
            }
            else if (WasKeyPressed(Key.Escape, KeyCode.Escape))
            {
                CloseDiary();
            }
            return;
        }

        if (WasKeyPressed(Key.RightArrow, KeyCode.RightArrow) ||
            WasKeyPressed(Key.D, KeyCode.D))
        {
            NextPage();
        }
        else if (WasKeyPressed(Key.LeftArrow, KeyCode.LeftArrow) ||
                 WasKeyPressed(Key.A, KeyCode.A))
        {
            PreviousPage();
        }
        else if (WasKeyPressed(Key.Escape, KeyCode.Escape))
        {
            CloseDiary();
        }
    }

    private static bool WasKeyPressed(Key newInputKey, KeyCode legacyKey)
    {
        if (Keyboard.current != null && Keyboard.current[newInputKey].wasPressedThisFrame)
            return true;

        return Input.GetKeyDown(legacyKey);
    }

    private void SubscribeToDiaryManager()
    {
        if (isSubscribedToDiaryManager) return;
        DiaryManager.EnsureInstance();
        if (DiaryManager.Instance != null)
        {
            DiaryManager.Instance.OnDiaryUpdated += HandleDiaryUpdated;
            isSubscribedToDiaryManager = true;
        }
    }

    private void UnsubscribeFromDiaryManager()
    {
        if (!isSubscribedToDiaryManager) return;
        if (DiaryManager.Instance != null)
            DiaryManager.Instance.OnDiaryUpdated -= HandleDiaryUpdated;
        isSubscribedToDiaryManager = false;
    }

    private void HandleDiaryUpdated()
    {
        if (isOpen)
            RefreshDiaryContent();
    }

    private void ValidateReferences()
    {
        if (diaryPanel == null)
            Debug.LogError("[DiaryUIController] diaryPanel reference is missing!");

        if (panelCanvasGroup == null)
            Debug.LogError("[DiaryUIController] CanvasGroup on DiaryPanel is missing!");

        if (diaryAnimator == null)
            Debug.LogError("[DiaryUIController] diaryAnimator reference is missing!");
        else if (diaryAnimator.runtimeAnimatorController == null)
            Debug.LogError("[DiaryUIController] diaryAnimator has no RuntimeAnimatorController assigned!");

        if (pageAnimator == null)
            Debug.LogError("[DiaryUIController] pageAnimator reference is missing!");
        else if (pageAnimator.runtimeAnimatorController == null)
            Debug.LogError("[DiaryUIController] pageAnimator has no RuntimeAnimatorController assigned!");

        if (pageObject == null)
            Debug.LogError("[DiaryUIController] pageObject reference is missing!");

        if (DiaryManager.Instance == null)
            Debug.LogError("[DiaryUIController] DiaryManager.Instance is missing!");
    }

    private void BindButtons()
    {
        if (openDiaryButton != null)
        {
            openDiaryButton.onClick.RemoveListener(OpenDiary);
            openDiaryButton.onClick.AddListener(OpenDiary);
        }

        if (closeDiaryButton != null)
        {
            closeDiaryButton.onClick.RemoveListener(CloseDiary);
            closeDiaryButton.onClick.AddListener(CloseDiary);
        }

        if (nextPageButton != null)
        {
            nextPageButton.onClick.RemoveListener(NextPage);
            nextPageButton.onClick.AddListener(NextPage);
        }

        if (previousPageButton != null)
        {
            previousPageButton.onClick.RemoveListener(PreviousPage);
            previousPageButton.onClick.AddListener(PreviousPage);
        }
    }

    private void ResetToHiddenImmediate()
    {
        isPanelVisible = false;
        isOpen = false;
        isAnimating = false;

        if (pageObject != null)
            pageObject.SetActive(false);

        if (diaryContentRoot != null)
            diaryContentRoot.SetActive(false);

        if (openDiaryButton != null)
            openDiaryButton.gameObject.SetActive(showOnScreenButtons);

        if (closeDiaryButton != null)
            closeDiaryButton.gameObject.SetActive(showOnScreenButtons);

        if (nextPageButton != null)
            nextPageButton.gameObject.SetActive(showOnScreenButtons);

        if (previousPageButton != null)
            previousPageButton.gameObject.SetActive(showOnScreenButtons);

        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.alpha = 0f;
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;
        }

        if (diaryPanel != null && diaryPanel != gameObject)
            diaryPanel.SetActive(false);
        else if (diaryPanel != null)
            diaryPanel.SetActive(false);
    }

    /// <summary>
    /// Activates DiaryPanel, fades it in, and displays the closed physical diary
    /// waiting for the player to click the Open button.
    /// </summary>
    public void ShowDiaryPanel()
    {
        if (isPanelVisible || isAnimating) return;

        if (diaryPanel == null)
            diaryPanel = gameObject;

        // Activate before StartCoroutine so coroutines can run even when DiaryPanel started inactive
        isAnimating = true;
        if (!diaryPanel.activeSelf)
            diaryPanel.SetActive(true);

        EnsureInitialized();

        if (diaryPanel == null || panelCanvasGroup == null)
        {
            isAnimating = false;
            Debug.LogError("[DiaryUIController] Cannot show DiaryPanel: missing panel or CanvasGroup.");
            return;
        }

        SubscribeToDiaryManager();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
        StartCoroutine(ShowPanelRoutine());
    }

    /// <summary>
    /// Fades out and hides DiaryPanel (used if closing directly from the closed cover).
    /// </summary>
    public void HideDiaryPanel()
    {
        if (!isPanelVisible || isAnimating) return;
        StartCoroutine(HidePanelRoutine());
    }

    /// <summary>
    /// Plays the physical diary opening animation and reveals diary entries.
    /// </summary>
    public void OpenDiary()
    {
        if (!isPanelVisible || isOpen || isAnimating) return;

        if (diaryAnimator == null || diaryAnimator.runtimeAnimatorController == null)
        {
            Debug.LogError("[DiaryUIController] Cannot open diary: diaryAnimator or its controller is missing!");
            return;
        }

        StartCoroutine(OpenRoutine());
    }

    /// <summary>
    /// Plays the physical diary closing animation, then fades out and disables DiaryPanel.
    /// </summary>
    public void CloseDiary()
    {
        if (!isPanelVisible || isAnimating) return;

        if (!isOpen)
        {
            StartCoroutine(HidePanelRoutine());
            return;
        }

        if (diaryAnimator == null || diaryAnimator.runtimeAnimatorController == null)
        {
            Debug.LogError("[DiaryUIController] Cannot play CloseDiary animation: diaryAnimator or its controller is missing!");
            StartCoroutine(HidePanelRoutine());
            return;
        }

        StartCoroutine(CloseRoutine());
    }

    /// <summary>
    /// Turns to the next spread of diary entries if available.
    /// </summary>
    public void NextPage()
    {
        if (!isPanelVisible || !isOpen || isAnimating) return;
        if (currentPage >= TotalPages - 1) return;

        if (pageAnimator == null || pageAnimator.runtimeAnimatorController == null || pageObject == null)
        {
            Debug.LogError("[DiaryUIController] Cannot turn page forward: pageAnimator, controller, or pageObject is missing!");
            return;
        }

        StartCoroutine(PageRoutine(true));
    }

    /// <summary>
    /// Turns to the previous spread of diary entries if available.
    /// </summary>
    public void PreviousPage()
    {
        if (!isPanelVisible || !isOpen || isAnimating || currentPage <= 0) return;

        if (pageAnimator == null || pageAnimator.runtimeAnimatorController == null || pageObject == null)
        {
            Debug.LogError("[DiaryUIController] Cannot turn page backward: pageAnimator, controller, or pageObject is missing!");
            return;
        }

        StartCoroutine(PageRoutine(false));
    }

    /// <summary>
    /// Refreshes the displayed diary pages from <see cref="DiaryManager"/> in chronological order.
    /// </summary>
    public void RefreshDiaryContent()
    {
        if (DiaryManager.Instance == null)
        {
            Debug.LogError("[DiaryUIController] Cannot refresh diary content: DiaryManager.Instance is null!");
            return;
        }

        List<DiaryEntry> entries = DiaryManager.Instance.GetInvestigationEntries();
        int totalEntries = entries.Count;
        int maxPages = Mathf.Max(1, Mathf.CeilToInt(totalEntries / 2f));
        currentPage = Mathf.Clamp(currentPage, 0, maxPages - 1);

        int leftIndex = currentPage * 2;
        int rightIndex = leftIndex + 1;

        if (leftPageText != null)
        {
            if (totalEntries == 0)
            {
                leftPageText.text =
                    "<i>Nothing written yet. I need to examine the evidence and connect what I find on the board.</i>";
            }
            else if (leftIndex < totalEntries)
            {
                leftPageText.text = FormatEntry(entries[leftIndex]);
            }
            else
            {
                leftPageText.text = string.Empty;
            }
        }

        if (rightPageText != null)
        {
            if (rightIndex < totalEntries)
            {
                rightPageText.text = FormatEntry(entries[rightIndex]);
            }
            else
            {
                rightPageText.text = string.Empty;
            }
        }

        if (pageNumberText != null)
        {
            pageNumberText.text = $"Page {currentPage + 1} / {maxPages}";
        }

        UpdateNavigationInteractable();
    }

    private string FormatEntry(DiaryEntry entry)
    {
        if (entry == null) return string.Empty;

        if (string.IsNullOrWhiteSpace(entry.title))
            return entry.bodyText ?? string.Empty;

        return $"<b>{entry.title}</b>\n\n{entry.bodyText}";
    }

    private IEnumerator ShowPanelRoutine()
    {
        isAnimating = true;
        isOpen = false;

        LockPlayerInputAndUnlockCursor();

        if (pageObject != null)
            pageObject.SetActive(false);

        if (diaryContentRoot != null)
            diaryContentRoot.SetActive(false);

        if (openDiaryButton != null)
        {
            openDiaryButton.gameObject.SetActive(showOnScreenButtons);
            openDiaryButton.interactable = false;
        }

        diaryPanel.transform.SetAsLastSibling();
        diaryPanel.SetActive(true);

        if (diaryAnimator != null && diaryAnimator.runtimeAnimatorController != null)
        {
            diaryAnimator.ResetTrigger(OPEN_TRIGGER);
            diaryAnimator.ResetTrigger(CLOSE_TRIGGER);
            diaryAnimator.Play(idleDiaryStateName, 0, 0f);
            diaryAnimator.Update(0f);
        }

        panelCanvasGroup.alpha = 0f;
        panelCanvasGroup.interactable = false;
        panelCanvasGroup.blocksRaycasts = true;

        yield return FadeCanvasGroup(0f, 1f, panelFadeDuration);

        panelCanvasGroup.interactable = true;
        if (openDiaryButton != null)
            openDiaryButton.interactable = true;

        isPanelVisible = true;
        isAnimating = false;
    }

    private IEnumerator HidePanelRoutine()
    {
        isAnimating = true;
        SetControlsInteractable(false);
        panelCanvasGroup.interactable = false;

        yield return FadeCanvasGroup(panelCanvasGroup.alpha, 0f, panelFadeDuration);

        panelCanvasGroup.blocksRaycasts = false;
        isOpen = false;
        isPanelVisible = false;
        isAnimating = false;

        if (pageObject != null)
            pageObject.SetActive(false);

        if (diaryContentRoot != null)
            diaryContentRoot.SetActive(false);

        diaryPanel.SetActive(false);
        RestorePlayerInputAndCursor();
    }

    private IEnumerator OpenRoutine()
    {
        isAnimating = true;
        SetControlsInteractable(false);

        if (openDiaryButton != null)
            openDiaryButton.gameObject.SetActive(false);

        diaryAnimator.ResetTrigger(CLOSE_TRIGGER);
        diaryAnimator.SetTrigger(OPEN_TRIGGER);

        yield return WaitForAnimatorState(diaryAnimator, openDiaryStateName);

        isOpen = true;
        isAnimating = false;

        if (diaryContentRoot != null)
            diaryContentRoot.SetActive(true);

        RefreshDiaryContent();
        SetControlsInteractable(true);
    }

    private IEnumerator CloseRoutine()
    {
        isAnimating = true;
        SetControlsInteractable(false);

        if (pageObject != null)
            pageObject.SetActive(false);

        if (diaryContentRoot != null)
            diaryContentRoot.SetActive(false);

        diaryAnimator.ResetTrigger(OPEN_TRIGGER);
        diaryAnimator.SetTrigger(CLOSE_TRIGGER);

        yield return WaitForAnimatorState(diaryAnimator, closeDiaryStateName);

        isOpen = false;
        panelCanvasGroup.interactable = false;

        yield return FadeCanvasGroup(panelCanvasGroup.alpha, 0f, panelFadeDuration);

        panelCanvasGroup.blocksRaycasts = false;
        isPanelVisible = false;
        isAnimating = false;

        diaryPanel.SetActive(false);
        RestorePlayerInputAndCursor();
    }

    private IEnumerator PageRoutine(bool forward)
    {
        isAnimating = true;
        SetControlsInteractable(false);

        yield return FadePageTexts(1f, 0f, pageTextFadeDuration * 0.5f);

        pageObject.SetActive(true);

        string trigger = forward ? NEXT_TRIGGER : PREVIOUS_TRIGGER;
        string otherTrigger = forward ? PREVIOUS_TRIGGER : NEXT_TRIGGER;
        string targetState = forward ? pageForwardStateName : pageBackwardStateName;

        pageAnimator.ResetTrigger(otherTrigger);
        pageAnimator.Update(0f);
        if (overridePageTurnSpeed)
        {
            pageAnimator.SetFloat(PAGE_FORWARD_SPEED, pageForwardSpeed);
            pageAnimator.SetFloat(PAGE_BACKWARD_SPEED, pageBackwardSpeed);
        }
        pageAnimator.SetTrigger(trigger);

        bool contentUpdatedMidFlip = false;
        yield return WaitForAnimatorState(pageAnimator, targetState, normalizedTime =>
        {
            if (!contentUpdatedMidFlip && normalizedTime >= 0.5f)
            {
                contentUpdatedMidFlip = true;
                currentPage = forward ? currentPage + 1 : currentPage - 1;
                RefreshDiaryContent();
            }
        });

        if (!contentUpdatedMidFlip)
        {
            currentPage = forward ? currentPage + 1 : currentPage - 1;
            RefreshDiaryContent();
        }

        pageObject.SetActive(false);

        yield return FadePageTexts(0f, 1f, pageTextFadeDuration);

        isAnimating = false;
        SetControlsInteractable(true);
    }

    private IEnumerator FadePageTexts(float fromAlpha, float toAlpha, float duration)
    {
        if (duration <= 0f)
        {
            SetPageTextsAlpha(toAlpha);
            yield break;
        }

        float elapsed = 0f;
        SetPageTextsAlpha(fromAlpha);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            SetPageTextsAlpha(Mathf.Lerp(fromAlpha, toAlpha, t));
            yield return null;
        }

        SetPageTextsAlpha(toAlpha);
    }

    private void SetPageTextsAlpha(float alpha)
    {
        if (leftPageText != null) leftPageText.alpha = alpha;
        if (rightPageText != null) rightPageText.alpha = alpha;
        if (pageNumberText != null) pageNumberText.alpha = alpha;
    }

    private IEnumerator WaitForAnimatorState(
        Animator animator,
        string targetStateName,
        System.Action<float> onStateProgress = null)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            yield break;

        float elapsed = 0f;
        bool enteredTargetState = false;
        bool forcedPlayFallback = false;

        while (elapsed < animationWaitTimeout)
        {
            elapsed += Time.unscaledDeltaTime;

            AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
            bool inTransition = animator.IsInTransition(0);

            if (!enteredTargetState)
            {
                if (stateInfo.IsName(targetStateName) && !inTransition)
                {
                    enteredTargetState = true;
                }
                else if (inTransition && animator.GetNextAnimatorStateInfo(0).IsName(targetStateName))
                {
                    yield return null;
                    continue;
                }
                else if (!forcedPlayFallback && elapsed > 0.2f)
                {
                    forcedPlayFallback = true;
                    animator.Play(targetStateName, 0, 0f);
                    animator.Update(0f);
                }
            }

            if (enteredTargetState)
            {
                if (stateInfo.IsName(targetStateName))
                {
                    onStateProgress?.Invoke(stateInfo.normalizedTime);
                }

                if (!stateInfo.IsName(targetStateName) || (!inTransition && stateInfo.normalizedTime >= 0.98f))
                {
                    yield break;
                }
            }

            yield return null;
        }

        Debug.LogError($"[DiaryUIController] Timed out waiting for Animator state '{targetStateName}' on '{animator.gameObject.name}'.");
    }

    private IEnumerator FadeCanvasGroup(float startAlpha, float targetAlpha, float duration)
    {
        if (panelCanvasGroup == null) yield break;

        float elapsed = 0f;
        panelCanvasGroup.alpha = startAlpha;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            panelCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        panelCanvasGroup.alpha = targetAlpha;
    }

    private void SetControlsInteractable(bool interactable)
    {
        if (panelCanvasGroup != null && isPanelVisible)
            panelCanvasGroup.interactable = interactable;

        if (closeDiaryButton != null)
            closeDiaryButton.interactable = interactable;

        if (openDiaryButton != null)
            openDiaryButton.interactable = interactable && !isOpen;

        if (interactable && isOpen)
        {
            UpdateNavigationInteractable();
        }
        else
        {
            if (nextPageButton != null) nextPageButton.interactable = false;
            if (previousPageButton != null) previousPageButton.interactable = false;
        }
    }

    private void UpdateNavigationInteractable()
    {
        if (previousPageButton != null)
            previousPageButton.interactable = isOpen && !isAnimating && currentPage > 0;

        if (nextPageButton != null)
            nextPageButton.interactable = isOpen && !isAnimating && currentPage < TotalPages - 1;
    }

    private void LockPlayerInputAndUnlockCursor()
    {
        if (!hasSavedInputState)
        {
            previousCursorLockState = Cursor.lockState;
            previousCursorVisible = Cursor.visible;

            cachedDetectiveMovement = FindFirstObjectByType<DetectiveMovement>();
            if (cachedDetectiveMovement != null)
            {
                previousDetectiveMovementEnabled = cachedDetectiveMovement.enabled;
                cachedDetectiveMovement.enabled = false;
            }

            cachedFirstPersonController = FindFirstObjectByType<FirstPersonController>();
            if (cachedFirstPersonController != null)
            {
                previousFirstPersonCanMove = cachedFirstPersonController.canMove;
                cachedFirstPersonController.canMove = false;
            }

            cachedPlayerMovement = FindFirstObjectByType<PlayerMovement>();
            if (cachedPlayerMovement != null)
            {
                previousPlayerMovementEnabled = cachedPlayerMovement.enabled;
                cachedPlayerMovement.enabled = false;
            }

            cachedCameraController = FindFirstObjectByType<CameraController>();
            if (cachedCameraController != null)
            {
                previousCameraControllerEnabled = cachedCameraController.enabled;
                cachedCameraController.enabled = false;
            }

            hasSavedInputState = true;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void RestorePlayerInputAndCursor()
    {
        if (!hasSavedInputState) return;

        if (cachedDetectiveMovement != null)
            cachedDetectiveMovement.enabled = previousDetectiveMovementEnabled;

        if (cachedFirstPersonController != null)
            cachedFirstPersonController.canMove = previousFirstPersonCanMove;

        if (cachedPlayerMovement != null)
            cachedPlayerMovement.enabled = previousPlayerMovementEnabled;

        if (cachedCameraController != null)
            cachedCameraController.enabled = previousCameraControllerEnabled;

        Cursor.lockState = previousCursorLockState;
        Cursor.visible = previousCursorVisible;

        hasSavedInputState = false;
    }

    public void ConfigureReferences(
        GameObject panel,
        CanvasGroup canvasGroup,
        Animator diaryAnim,
        Animator pageAnim,
        GameObject pageObj,
        GameObject contentRoot,
        Button openBtn,
        Button closeBtn,
        Button nextBtn,
        Button prevBtn,
        TextMeshProUGUI leftTxt,
        TextMeshProUGUI rightTxt,
        TextMeshProUGUI pageNumTxt)
    {
        diaryPanel = panel;
        panelCanvasGroup = canvasGroup;
        diaryAnimator = diaryAnim;
        pageAnimator = pageAnim;
        pageObject = pageObj;
        diaryContentRoot = contentRoot;
        openDiaryButton = openBtn;
        closeDiaryButton = closeBtn;
        nextPageButton = nextBtn;
        previousPageButton = prevBtn;
        leftPageText = leftTxt;
        rightPageText = rightTxt;
        pageNumberText = pageNumTxt;

        isInitialized = false;
        EnsureInitialized();
        ResetToHiddenImmediate();
    }

    public bool IsPanelVisible() => isPanelVisible;
    public bool IsOpen() => isOpen;
    public bool IsAnimating() => isAnimating;
    public int GetCurrentPage() => currentPage;
}
