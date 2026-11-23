
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance;

    [Header("UI")]
    public GameObject dialoguePanel;
    public TMP_Text subtitleText;

    [Header("Choices")]
    public GameObject choicePanel;
    public TMP_Text[] choiceTexts;
    public GameObject[] choiceSubPanels;

    [Header("Mind Space Cameras")]
    [Tooltip("Normal gameplay output camera.")]
    public Camera mainCamera;

    [Tooltip("Independent Unity camera used during Mind Space.")]
    public Camera mindCamera;

    public CanvasGroup blackFade;
    public float fadeDuration = 0.5f;

    [Header("Player")]
    public string playerName = "Rajappan";
    public float playerResponseDuration = 2f;

    [Header("Dialogue Timing")]
    public float npcReplyDelay = 1.5f;
    public float textClearDelay = 2f;
    [Tooltip("How long a dialogue-only line remains visible before closing automatically.")]
    public float dialogueOnlyDisplayDuration = 3.5f;

    [Header("NPC Focus")]
    public Outline currentNPC;

    [Tooltip("Optional target transform. If empty, the current NPC outline is used.")]
    public Transform dialogueFocusTarget;

    [SerializeField, Min(0.01f)]
    private float mindLookSensitivity = 0.2f;

    [SerializeField, Min(0f)]
    private float focusHeight = 1.2f;

    [Header("Player Body Rotation")]
    [Tooltip("Assign the player root transform.")]
    [SerializeField]
    private Transform playerBodyTransform;

    [SerializeField, Min(0.05f)]
    private float playerTurnDuration = 0.8f;

    [Header("Movement Synchronisation")]
    [Tooltip("Assign the player's DetectiveMovement component.")]
    [SerializeField]
    private DetectiveMovement detectiveMovement;

    [Header("Mind Space HUD")]
    [Tooltip("Assign the minimap UI root.")]
    [SerializeField]
    private GameObject mapUI;

    private bool mapWasActive;
    private bool mapStateCaptured;

    [Header("Player Control During Mind Space")]
    [Tooltip("Assign DetectiveMovement and any other scripts that should be disabled during Mind Space.")]
    [SerializeField]
    private MonoBehaviour[] playerMovementScripts;

    [Tooltip("Optional Rigidbody to stop horizontal momentum.")]
    [SerializeField]
    private Rigidbody playerRigidbody;

    private bool[] movementScriptsWereEnabled;
    private RigidbodyConstraints savedPlayerConstraints;
    private bool controlsLocked;

    private DialogueNode currentNode;
    private DialogueChoice[] currentChoices;

    private HouseholdResidentAI activeResident;
    private bool successfulEscapeSelected;
    private bool autoCloseDialogueOnly;

    private bool isTransitioning;
    private bool isDialogueActive;

    private bool mindSpaceActive;
    private bool mindLookInitialized;

    public bool IsDialogueActive => isDialogueActive;
    public bool IsMindSpaceActive => mindSpaceActive;
    public bool IsTransitioning => isTransitioning;
    public bool IsInDialogueOrMindSpace => isDialogueActive || mindSpaceActive || isTransitioning;

    private float mindCameraRoll;

    private Coroutine mindFocusCoroutine;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }

    private void Start()
    {
        if (mainCamera == null)
            Debug.LogWarning("DialogueManager: Main Camera not assigned!", this);

        if (mindCamera == null)
            Debug.LogWarning("DialogueManager: Mind Camera not assigned!", this);

        if (playerBodyTransform == null)
            Debug.LogWarning("DialogueManager: Player Body Transform not assigned!", this);

        if (detectiveMovement == null && playerBodyTransform != null)
            detectiveMovement = playerBodyTransform.GetComponent<DetectiveMovement>();

        if (mindCamera != null)
            mindCamera.enabled = false;

        if (blackFade != null)
        {
            blackFade.alpha = 0f;
            blackFade.gameObject.SetActive(false);
        }

        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);

        ResolveChoicePanel();

        if (choicePanel != null && choicePanel != dialoguePanel)
            choicePanel.SetActive(false);

        HideAllChoiceButtons();

        DisableNPCOutline();
        if (currentNPC != null)
            currentNPC.enabled = false;
    }

    private void Update()
    {
        UpdateWorldSpaceCanvasOrientation();

        if (!isTransitioning &&
            isDialogueActive &&
            mindSpaceActive &&
            mindCamera != null &&
            mindCamera.enabled)
        {
            UpdateMindSpaceLook();
        }

        if (isTransitioning || !isDialogueActive)
            return;

        if (currentNode == null || currentChoices == null)
            return;

        CheckChoice(0, Keyboard.current?.digit1Key.wasPressedThisFrame ?? false);
        CheckChoice(1, Keyboard.current?.digit2Key.wasPressedThisFrame ?? false);
        CheckChoice(2, Keyboard.current?.digit3Key.wasPressedThisFrame ?? false);
        CheckChoice(3, Keyboard.current?.digit4Key.wasPressedThisFrame ?? false);
    }

    // Keep the independent Mind Camera at the Main Camera's
    // world position and rotation during normal gameplay.
    private void LateUpdate()
    {
        if (mindSpaceActive ||
            mainCamera == null ||
            mindCamera == null)
            return;

        mindCamera.transform.SetPositionAndRotation(
            mainCamera.transform.position,
            mainCamera.transform.rotation);
    }

    // ---------------------------------------------------------
    // CHOICE UI
    // ---------------------------------------------------------

    private void HideAllChoiceButtons()
    {
        if (choiceTexts == null)
            return;

        for (int i = 0; i < choiceTexts.Length; i++)
        {
            if (choiceTexts[i] != null)
            {
                choiceTexts[i].gameObject.SetActive(false);

                Button button =
                    choiceTexts[i].GetComponentInParent<Button>();

                if (button != null)
                    button.gameObject.SetActive(false);
            }

            if (choiceSubPanels != null &&
                i < choiceSubPanels.Length &&
                choiceSubPanels[i] != null)
            {
                choiceSubPanels[i].SetActive(false);
            }
        }
    }

    private GameObject FindChoicePanelInScene()
    {
        Canvas[] allCanvases =
            Resources.FindObjectsOfTypeAll<Canvas>();

        foreach (Canvas canvas in allCanvases)
        {
            if (canvas == null || canvas.gameObject == null)
                continue;

            if (!canvas.gameObject.scene.isLoaded)
                continue;

            if (canvas.gameObject.name == "Canvas" &&
                canvas.transform.parent != null &&
                canvas.transform.parent.name.Contains("Enemy"))
            {
                Transform panelTransform =
                    canvas.transform.Find("Panel");

                if (panelTransform != null)
                    return panelTransform.gameObject;
            }
        }

        GameObject enemyObject = GameObject.Find("Enemy");

        if (enemyObject != null)
        {
            Transform panelTransform =
                enemyObject.transform.Find("Canvas/Panel");

            if (panelTransform != null)
                return panelTransform.gameObject;
        }

        foreach (Canvas canvas in allCanvases)
        {
            if (canvas == null || canvas.gameObject == null)
                continue;

            if (!canvas.gameObject.scene.isLoaded)
                continue;

            Transform panelTransform =
                canvas.transform.Find("Panel");

            if (panelTransform != null &&
                panelTransform.gameObject != dialoguePanel)
            {
                TMP_Text[] texts =
                    panelTransform.GetComponentsInChildren<TMP_Text>(true);

                if (texts != null && texts.Length > 0)
                    return panelTransform.gameObject;
            }
        }

        return null;
    }

    private void ResolveChoicePanel()
    {
        bool invalid =
            choicePanel == null ||
            choicePanel == dialoguePanel ||
            (dialoguePanel != null &&
             choicePanel.transform.IsChildOf(dialoguePanel.transform));

        if (invalid)
        {
            GameObject foundPanel = FindChoicePanelInScene();

            if (foundPanel != null)
                choicePanel = foundPanel;
        }

        if (choicePanel == null)
            return;

        Canvas parentCanvas =
            choicePanel.GetComponentInParent<Canvas>();

        if (parentCanvas != null &&
            !parentCanvas.gameObject.activeSelf)
        {
            parentCanvas.gameObject.SetActive(true);
            parentCanvas.enabled = true;
        }

        if (choiceTexts == null ||
            choiceTexts.Length == 0 ||
            choiceTexts[0] == null ||
            (dialoguePanel != null &&
             choiceTexts[0].transform.IsChildOf(dialoguePanel.transform)))
        {
            choiceTexts =
                choicePanel.GetComponentsInChildren<TMP_Text>(true);
        }

        if (choiceSubPanels == null || choiceSubPanels.Length == 0)
            AutoPopulateSubPanels();
    }

    private void AutoPopulateSubPanels()
    {
        if (choiceTexts == null || choiceTexts.Length == 0)
            return;

        choiceSubPanels = new GameObject[choiceTexts.Length];

        for (int i = 0; i < choiceTexts.Length; i++)
        {
            if (choiceTexts[i] == null)
                continue;

            Button button =
                choiceTexts[i].GetComponentInParent<Button>();

            if (button != null)
            {
                choiceSubPanels[i] = button.gameObject;
            }
            else
            {
                Transform parent = choiceTexts[i].transform.parent;

                while (parent != null &&
                       parent != choicePanel.transform)
                {
                    if (parent.name.Contains("Choice") ||
                        parent.name.Contains("Option") ||
                        parent.name.Contains("Button"))
                    {
                        choiceSubPanels[i] = parent.gameObject;
                        break;
                    }

                    parent = parent.parent;
                }

                if (choiceSubPanels[i] == null &&
                    choiceTexts[i].transform.parent != null)
                {
                    choiceSubPanels[i] =
                        choiceTexts[i].transform.parent.gameObject;
                }
            }
        }
    }

    private void UpdateWorldSpaceCanvasOrientation()
    {
        ResolveChoicePanel();

        if (choicePanel == null || !choicePanel.activeSelf)
            return;

        Canvas parentCanvas =
            choicePanel.GetComponentInParent<Canvas>();

        if (parentCanvas == null)
            return;

        if (!parentCanvas.gameObject.activeSelf)
            parentCanvas.gameObject.SetActive(true);

        if (!parentCanvas.enabled)
            parentCanvas.enabled = true;

        Camera activeCamera =
            mindSpaceActive ? mindCamera : mainCamera;

        if (activeCamera == null || !activeCamera.enabled)
            activeCamera = Camera.main;

        if (activeCamera == null)
            return;

        if (parentCanvas.renderMode == RenderMode.WorldSpace)
        {
            parentCanvas.worldCamera = activeCamera;

            Vector3 lookDirection =
                parentCanvas.transform.position -
                activeCamera.transform.position;

            if (lookDirection.sqrMagnitude > 0.001f)
            {
                parentCanvas.transform.rotation =
                    Quaternion.LookRotation(
                        lookDirection,
                        Vector3.up);
            }
        }
    }

    private void EnsureChoicePanelVisible(bool hasChoices)
    {
        ResolveChoicePanel();

        if (choicePanel == null)
            return;

        Canvas parentCanvas =
            choicePanel.GetComponentInParent<Canvas>();

        if (parentCanvas != null)
        {
            parentCanvas.gameObject.SetActive(hasChoices);
            parentCanvas.enabled = hasChoices;
        }

        choicePanel.SetActive(hasChoices);

        if (hasChoices)
        {
            choicePanel.transform.localScale = Vector3.one;
            UpdateWorldSpaceCanvasOrientation();
        }
    }

    // ---------------------------------------------------------
    // NPC OUTLINE
    // ---------------------------------------------------------

    private void EnableNPCOutline()
    {
        if (currentNPC != null)
            currentNPC.enabled = true;
        else if (activeResident != null)
        {
            Outline ol = activeResident.GetComponentInChildren<Outline>();
            if (ol != null) ol.enabled = true;
        }
    }

    private void DisableNPCOutline()
    {
        if (currentNPC != null)
            currentNPC.enabled = false;
        else if (activeResident != null)
        {
            Outline ol = activeResident.GetComponentInChildren<Outline>();
            if (ol != null) ol.enabled = false;
        }
    }

    // ---------------------------------------------------------
    // DIALOGUE START
    // ---------------------------------------------------------

    public void StartDialogue(DialogueNode startNode)
    {
        StartDialogue(startNode, null);
    }

    public void StartDialogue(DialogueNode startNode, HouseholdResidentAI resident)
    {
        StartDialogueInternal(startNode, resident, false);
    }

    /// <summary>Starts an NPC speech line with no player choices, then closes it automatically.</summary>
    public void StartDialogueOnly(DialogueNode startNode, HouseholdResidentAI resident)
    {
        StartDialogueInternal(startNode, resident, true);
    }

    private void StartDialogueInternal(DialogueNode startNode, HouseholdResidentAI resident, bool dialogueOnly)
    {
        if (isDialogueActive || isTransitioning || startNode == null)
            return;

        activeResident = resident;
        if (resident != null)
        {
            dialogueFocusTarget = resident.transform;
            Outline resOutline = resident.GetComponentInChildren<Outline>();
            if (resOutline != null)
            {
                currentNPC = resOutline;
                currentNPC.enabled = false;
            }
        }

        successfulEscapeSelected = false;
        autoCloseDialogueOnly = dialogueOnly;

        if (mapUI != null)
        {
            mapWasActive = mapUI.activeSelf;
            mapStateCaptured = true;
        }

        StartCoroutine(EnterMindSpace(startNode));
    }

    private IEnumerator EnterMindSpace(DialogueNode startNode)
    {
        isTransitioning = true;
        isDialogueActive = true;

        yield return StartCoroutine(Fade(0f, 1f));

        SetPlayerControlsLocked(true);
        SetMapHidden(true);

        SwitchToMindCamera();

        EnableNPCOutline();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (dialoguePanel != null)
            dialoguePanel.SetActive(true);

        ShowNode(startNode);

        yield return StartCoroutine(Fade(1f, 0f));

        isTransitioning = false;

        if (autoCloseDialogueOnly)
            StartCoroutine(AutoCloseDialogueOnly());
    }

    private IEnumerator AutoCloseDialogueOnly()
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, dialogueOnlyDisplayDuration));
        if (autoCloseDialogueOnly && isDialogueActive && !isTransitioning)
        {
            autoCloseDialogueOnly = false;
            EndDialogue();
        }
    }

    private void SwitchToMindCamera()
    {
        if (mainCamera == null || mindCamera == null)
            return;

        // Copy the complete current gameplay camera pose.
        mindCamera.transform.SetPositionAndRotation(
            mainCamera.transform.position,
            mainCamera.transform.rotation);

        mindCameraRoll = mindCamera.transform.eulerAngles.z;

        mainCamera.enabled = false;
        mindCamera.enabled = true;

        mindSpaceActive = true;
        mindLookInitialized = true;

        if (mindFocusCoroutine != null)
            StopCoroutine(mindFocusCoroutine);

        mindFocusCoroutine = StartCoroutine(RotatePlayerToNPC());
    }

    // ---------------------------------------------------------
    // FADE
    // ---------------------------------------------------------

    private IEnumerator Fade(float from, float to)
    {
        if (blackFade == null)
            yield break;

        blackFade.gameObject.SetActive(true);

        float duration = Mathf.Max(0.01f, fadeDuration);
        float timer = 0f;

        blackFade.alpha = from;

        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;

            blackFade.alpha =
                Mathf.Lerp(from, to, timer / duration);

            yield return null;
        }

        blackFade.alpha = to;

        if (Mathf.Approximately(to, 0f))
            blackFade.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------
    // DIALOGUE NODES
    // ---------------------------------------------------------

    private void ShowNode(DialogueNode node)
    {
        if (node == null)
        {
            Debug.LogWarning("DialogueManager: Attempted to show a null node.");
            return;
        }

        currentNode = node;
        currentChoices = autoCloseDialogueOnly ? null : node.choices;

        if (subtitleText != null)
        {
            subtitleText.text =
                $"<b>{node.speakerName}</b>\n{node.npcDialogue}";
        }

        bool hasChoices =
            !autoCloseDialogueOnly &&
            node.choices != null &&
            node.choices.Length > 0;

        if (hasChoices)
            ShowChoiceButtons(node);
        else
        {
            EnsureChoicePanelVisible(false);
            HideAllChoiceButtons();
        }
    }

    private void ShowChoicesOnly(DialogueNode node)
    {
        if (node == null)
            return;

        currentNode = node;
        currentChoices = node.choices;

        if (subtitleText != null)
        {
            subtitleText.text =
                "<b>✦ Mind Space ✦</b>\nWhat will you say?";
        }

        bool hasChoices =
            node.choices != null &&
            node.choices.Length > 0;

        if (hasChoices)
            ShowChoiceButtons(node);
        else
        {
            EnsureChoicePanelVisible(false);
            HideAllChoiceButtons();
        }
    }

    private void ShowChoiceButtons(DialogueNode node)
    {
        HideAllChoiceButtons();

        if (node == null || node.choices == null ||
            choiceTexts == null || choiceTexts.Length == 0)
        {
            EnsureChoicePanelVisible(false);
            return;
        }

        int choiceCount = Mathf.Min(node.choices.Length, choiceTexts.Length);
        int visibleChoiceCount = 0;

        for (int i = 0; i < choiceCount; i++)
        {
            TMP_Text choiceText = choiceTexts[i];
            DialogueChoice choice = node.choices[i];

            if (choiceText == null || choice == null)
                continue;

            // Hide choices that have already been used or whose clue requirement
            // has not been satisfied. Repeatable optional choices remain visible.
            if (!IsChoiceAvailable(node, i, choice))
                continue;

            GameObject subPanel =
                choiceSubPanels != null && i < choiceSubPanels.Length
                    ? choiceSubPanels[i]
                    : null;

            Button button = choiceText.GetComponentInParent<Button>();

            if (subPanel != null)
                subPanel.SetActive(true);

            choiceText.gameObject.SetActive(true);
            choiceText.text = $"[{i + 1}] {choice.choiceText}";
            choiceText.color = Color.white;

            if (button != null)
            {
                button.gameObject.SetActive(true);
                button.interactable = true;
                button.onClick.RemoveAllListeners();

                DialogueChoice capturedChoice = choice;
                button.onClick.AddListener(() => SelectChoice(capturedChoice));
            }

            visibleChoiceCount++;
        }

        EnsureChoicePanelVisible(visibleChoiceCount > 0);
    }

    private bool IsChoiceAvailable(DialogueNode node, int index, DialogueChoice choice)
    {
        if (choice == null)
            return false;

        bool alreadyUsed =
            !choice.canBeUsedMultipleTimes &&
            activeResident != null &&
            activeResident.IsDialogueChoiceUsed(node, index);

        if (alreadyUsed)
            return false;

        if (choice.requiresClue &&
            (ClueManager.Instance == null ||
             !ClueManager.Instance.HasClue(choice.requiredClueID)))
            return false;

        return true;
    }

    // ---------------------------------------------------------
    // CHOICE INPUT
    // ---------------------------------------------------------

    private void CheckChoice(int index, bool pressed)
    {
        if (!pressed || currentNode == null || currentChoices == null ||
            index < 0 || index >= currentChoices.Length)
            return;

        DialogueChoice choice = currentChoices[index];
        if (IsChoiceAvailable(currentNode, index, choice))
        {
            Debug.Log("Selected: " + choice.choiceText);
            SelectChoice(choice);
        }
    }

    private void SelectChoice(DialogueChoice choice)
    {
        if (isTransitioning || !isDialogueActive || choice == null ||
            currentNode == null || currentChoices == null)
            return;

        int selectedIndex = -1;
        for (int i = 0; i < currentChoices.Length; i++)
        {
            if (currentChoices[i] == choice)
            {
                selectedIndex = i;
                break;
            }
        }

        if (selectedIndex < 0 ||
            !IsChoiceAvailable(currentNode, selectedIndex, choice))
            return;

        // Only one-time choices are marked as used for this resident.
        if (!choice.canBeUsedMultipleTimes && activeResident != null)
            activeResident.MarkDialogueChoiceUsed(currentNode, selectedIndex);

        StartCoroutine(HandleChoice(choice));
    }

    private IEnumerator HandleChoice(DialogueChoice choice)
    {
        isTransitioning = true;

        if (choicePanel != null)
            choicePanel.SetActive(false);

        HideAllChoiceButtons();

        if (SuspicionManager.Instance != null)
            SuspicionManager.Instance.AddSuspicion(
                choice.suspicionChange);

        if (choice.gameOver)
        {
            GameOver();
            yield break;
        }

        if (choice.successfulEscape)
            successfulEscapeSelected = true;

        yield return StartCoroutine(LeaveMindSpaceOnly());

        string playerLine =
            string.IsNullOrEmpty(choice.playerResponse)
                ? choice.choiceText
                : choice.playerResponse;

        if (subtitleText != null)
        {
            subtitleText.text =
                $"<b>{playerName}</b>\n{playerLine}";
        }

        yield return new WaitForSecondsRealtime(
            playerResponseDuration);

        DialogueNode next = choice.nextNode;

        if (next != null)
        {
            if (subtitleText != null)
            {
                subtitleText.text =
                    $"<b>{next.speakerName}</b>\n{next.npcDialogue}";
            }

            yield return new WaitForSecondsRealtime(
                npcReplyDelay);
        }

        if (next != null)
        {
            yield return StartCoroutine(EnterMindSpaceOnly());

            ShowChoicesOnly(next);
        }
        else
        {
            yield return new WaitForSecondsRealtime(
                textClearDelay);

            if (subtitleText != null)
                subtitleText.text = "";

            isTransitioning = false;

            EndDialogue();
            yield break;
        }

        isTransitioning = false;
    }

    // ---------------------------------------------------------
    // MIND SPACE CAMERA TRANSITIONS
    // ---------------------------------------------------------

    private IEnumerator LeaveMindSpaceOnly()
    {
        yield return StartCoroutine(Fade(0f, 1f));

        if (choicePanel != null)
            choicePanel.SetActive(false);

        HideAllChoiceButtons();

        SwitchToMainCamera();

        SetPlayerControlsLocked(false);
        SetMapHidden(false);
        DisableNPCOutline();

        yield return StartCoroutine(Fade(1f, 0f));
    }

    private IEnumerator EnterMindSpaceOnly()
    {
        yield return StartCoroutine(Fade(0f, 1f));

        SetPlayerControlsLocked(true);
        SetMapHidden(true);

        SwitchToMindCamera();

        EnableNPCOutline();

        yield return StartCoroutine(Fade(1f, 0f));
    }

    private void SwitchToMainCamera()
    {
        if (mainCamera == null || mindCamera == null)
            return;

        // Transfer the final Mind Camera pose before switching.
        mainCamera.transform.SetPositionAndRotation(
            mindCamera.transform.position,
            mindCamera.transform.rotation);

        // Synchronise the player's yaw and pitch controller.
        if (detectiveMovement != null)
            detectiveMovement.SynchronizeFromCamera(mindCamera);

        mindCamera.enabled = false;
        mainCamera.enabled = true;

        mindSpaceActive = false;
        mindLookInitialized = false;

        DisableNPCOutline();
    }

    // ---------------------------------------------------------
    // PLAYER ROTATION TOWARDS NPC
    // ---------------------------------------------------------

    private IEnumerator RotatePlayerToNPC()
    {
        Transform focus = dialogueFocusTarget != null
            ? dialogueFocusTarget
            : (activeResident != null
                ? activeResident.transform
                : (currentNPC != null ? currentNPC.transform : null));

        if (playerBodyTransform == null)
        {
            Debug.LogWarning(
                "DialogueManager: Assign Player Body Transform.",
                this);

            mindFocusCoroutine = null;
            yield break;
        }

        if (focus == null)
        {
            Debug.LogWarning(
                "DialogueManager: No NPC focus target assigned.",
                this);

            mindFocusCoroutine = null;
            yield break;
        }

        Vector3 targetPosition =
            focus.position + Vector3.up * focusHeight;

        Vector3 direction =
            targetPosition - playerBodyTransform.position;

        // Horizontal direction only.
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
        {
            mindFocusCoroutine = null;
            yield break;
        }

        Quaternion startBodyRotation =
            playerBodyTransform.rotation;

        Quaternion targetBodyRotation =
            Quaternion.Euler(
                startBodyRotation.eulerAngles.x,
                Quaternion.LookRotation(direction).eulerAngles.y,
                startBodyRotation.eulerAngles.z);

        Quaternion startCameraRotation =
            mindCamera != null
                ? mindCamera.transform.rotation
                : Quaternion.identity;

        float startCameraYaw =
            startBodyRotation.eulerAngles.y;

        float targetCameraYaw =
            targetBodyRotation.eulerAngles.y;

        float yawDifference =
            Mathf.DeltaAngle(startCameraYaw, targetCameraYaw);

        float duration =
            Mathf.Max(0.05f, playerTurnDuration);

        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (playerBodyTransform == null)
                yield break;

            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / duration);

            // SmoothStep easing.
            float eased = t * t * (3f - 2f * t);

            playerBodyTransform.rotation =
                Quaternion.Slerp(
                    startBodyRotation,
                    targetBodyRotation,
                    eased);

            // Rotate the independent Mind Camera by the same
            // horizontal amount as the player root.
            // Its position remains unchanged.
            if (mindCamera != null)
            {
                float currentYawOffset =
                    yawDifference * eased;

                Quaternion yawRotation =
                    Quaternion.Euler(
                        0f,
                        currentYawOffset,
                        0f);

                mindCamera.transform.rotation =
                    yawRotation * startCameraRotation;

                mindCameraRoll =
                    mindCamera.transform.eulerAngles.z;
            }

            yield return null;
        }

        playerBodyTransform.rotation = targetBodyRotation;

        if (mindCamera != null)
        {
            Quaternion finalYawRotation =
                Quaternion.Euler(0f, yawDifference, 0f);

            mindCamera.transform.rotation =
                finalYawRotation * startCameraRotation;

            mindCameraRoll =
                mindCamera.transform.eulerAngles.z;
        }

        if (detectiveMovement != null && mindCamera != null)
        {
            detectiveMovement.SynchronizeFromCamera(mindCamera);
        }

        mindFocusCoroutine = null;
    }

    // ---------------------------------------------------------
    // MIND SPACE FREE LOOK
    // ---------------------------------------------------------

    private void UpdateMindSpaceLook()
    {
        if (!mindLookInitialized ||
            mindCamera == null ||
            Mouse.current == null)
            return;

        // Don't rotate the camera while clicking UI.
        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
            return;

        Vector2 delta = Mouse.current.delta.ReadValue();

        Vector3 euler =
            mindCamera.transform.eulerAngles;

        float pitch = euler.x > 180f
            ? euler.x - 360f
            : euler.x;

        float yaw = euler.y;

        yaw += delta.x * mindLookSensitivity;
        pitch -= delta.y * mindLookSensitivity;

        pitch = Mathf.Clamp(pitch, -80f, 80f);

        // X = pitch, Y = yaw, Z = preserved roll.
        mindCamera.transform.rotation =
            Quaternion.Euler(
                pitch,
                yaw,
                mindCameraRoll);
    }

    // ---------------------------------------------------------
    // PLAYER CONTROLS
    // ---------------------------------------------------------

    private void SetPlayerControlsLocked(bool locked)
    {
        if (controlsLocked == locked)
            return;

        if (playerMovementScripts == null ||
            playerMovementScripts.Length == 0)
        {
            Debug.LogWarning(
                "DialogueManager: Assign player movement scripts to lock movement during Mind Space.",
                this);
        }

        if (locked)
        {
            if (playerMovementScripts != null)
            {
                movementScriptsWereEnabled =
                    new bool[playerMovementScripts.Length];

                for (int i = 0; i < playerMovementScripts.Length; i++)
                {
                    MonoBehaviour movement =
                        playerMovementScripts[i];

                    if (movement == null)
                        continue;

                    movementScriptsWereEnabled[i] =
                        movement.enabled;

                    movement.enabled = false;
                }
            }

            if (playerRigidbody != null)
            {
                savedPlayerConstraints =
                    playerRigidbody.constraints;

                playerRigidbody.linearVelocity = Vector3.zero;
                playerRigidbody.angularVelocity = Vector3.zero;

                playerRigidbody.constraints |=
                    RigidbodyConstraints.FreezePositionX |
                    RigidbodyConstraints.FreezePositionZ;
            }
        }
        else
        {
            if (playerMovementScripts != null &&
                movementScriptsWereEnabled != null)
            {
                int count = Mathf.Min(
                    playerMovementScripts.Length,
                    movementScriptsWereEnabled.Length);

                for (int i = 0; i < count; i++)
                {
                    if (playerMovementScripts[i] != null)
                    {
                        playerMovementScripts[i].enabled =
                            movementScriptsWereEnabled[i];
                    }
                }
            }

            if (playerRigidbody != null)
                playerRigidbody.constraints = savedPlayerConstraints;
        }

        controlsLocked = locked;
    }

    // ---------------------------------------------------------
    // MAP
    // ---------------------------------------------------------

    private void SetMapHidden(bool hidden)
    {
        if (mapUI == null)
            return;

        if (hidden)
        {
            if (!mapStateCaptured)
            {
                mapWasActive = mapUI.activeSelf;
                mapStateCaptured = true;
            }

            mapUI.SetActive(false);
        }
        else if (mapStateCaptured)
        {
            mapUI.SetActive(mapWasActive);
            mapStateCaptured = false;
        }
    }

    // ---------------------------------------------------------
    // DIALOGUE END
    // ---------------------------------------------------------

    public void EndDialogue()
    {
        if (isTransitioning || !isDialogueActive)
            return;

        StartCoroutine(ExitMindSpace());
    }

    private IEnumerator ExitMindSpace()
    {
        if (isTransitioning)
            yield break;

        isTransitioning = true;

        SetPlayerControlsLocked(true);

        if (choicePanel != null)
            choicePanel.SetActive(false);

        HideAllChoiceButtons();

        if (mindFocusCoroutine != null)
        {
            StopCoroutine(mindFocusCoroutine);
            mindFocusCoroutine = null;
        }

        // Do not reset the Mind Camera to identity.
        // Transfer its final view directly to Main Camera.
        SwitchToMainCamera();

        SetMapHidden(false);
        DisableNPCOutline();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        currentNode = null;
        currentChoices = null;
        isDialogueActive = false;

        if (choicePanel != null &&
            choicePanel != dialoguePanel)
        {
            choicePanel.SetActive(false);
        }

        HideAllChoiceButtons();

        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);

        if (subtitleText != null)
            subtitleText.text = "";

        SetPlayerControlsLocked(false);

        HouseholdResidentAI completedResident = activeResident;
        bool completedSuccessfulEscape = successfulEscapeSelected;
        activeResident = null;
        successfulEscapeSelected = false;
        autoCloseDialogueOnly = false;

        if (completedResident != null)
        {
            completedResident.OnDialogueFinished(completedSuccessfulEscape);
            if (completedSuccessfulEscape)
                completedResident.OnSuccessfulEscapeDialogue();
        }

        isTransitioning = false;
    }

    // ---------------------------------------------------------
    // GAME OVER
    // ---------------------------------------------------------

    private void GameOver()
    {
        Debug.Log("Caught!");

        currentNode = null;
        currentChoices = null;

        if (subtitleText != null)
            subtitleText.text = "";

        // HandleChoice has already set isTransitioning to true.
        // Release it so ExitMindSpace can run.
        isTransitioning = false;

        StartCoroutine(ExitMindSpace());
    }
}
