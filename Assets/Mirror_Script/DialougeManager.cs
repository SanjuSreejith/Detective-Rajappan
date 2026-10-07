using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance;

    [Header("UI")]
    public GameObject dialoguePanel;
    public TMP_Text subtitleText;

    [Header("Choices")]
    public GameObject choicePanel;          // Parent object containing all choice buttons
    public TMP_Text[] choiceTexts;          // Individual choice text components
    public GameObject[] choiceSubPanels;    // Subpanels for each choice button

    [Header("Mind Space")]
    public Camera mainCamera;
    public Camera mindCamera;
    public CanvasGroup blackFade;
    public float fadeDuration = 0.5f;

    [Header("Player")]
    public string playerName = "Rajappan";
    public float playerResponseDuration = 2f;

    [Header("Better Flow")]
    public float npcReplyDelay = 1.5f;      // How long NPC reply stays on screen in reality
    public float textClearDelay = 2f;       // How long text stays before clearing at dialogue end

    private DialogueNode currentNode;
    private DialogueChoice[] currentChoices;
    private bool isTransitioning = false;
    private bool isDialogueActive = false;   // Prevents double start

    [Header("NPC Focus")]
    public Outline currentNPC;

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
            Debug.LogWarning("DialogueManager: Main Camera not assigned!");
        if (mindCamera == null)
            Debug.LogWarning("DialogueManager: Mind Camera not assigned!");

        if (mindCamera != null)
            mindCamera.enabled = false;

        if (blackFade != null)
        {
            blackFade.alpha = 0;
            blackFade.gameObject.SetActive(false);
        }

        if (dialoguePanel != null) dialoguePanel.SetActive(false);

        // Resolve choice panel early
        ResolveChoicePanel();
        if (choicePanel != null && choicePanel != dialoguePanel)
        {
            choicePanel.SetActive(false);
        }

        // Hide all choice buttons initially
        HideAllChoiceButtons();
    }

    private void Update()
    {
        // Continuously orient choice canvas to face the active camera if it is World Space
        UpdateWorldSpaceCanvasOrientation();

        if (isTransitioning || !isDialogueActive)
            return;

        if (currentNode == null || currentChoices == null)
            return;

        CheckChoice(0, Keyboard.current?.digit1Key.wasPressedThisFrame ?? false);
        CheckChoice(1, Keyboard.current?.digit2Key.wasPressedThisFrame ?? false);
        CheckChoice(2, Keyboard.current?.digit3Key.wasPressedThisFrame ?? false);
        CheckChoice(3, Keyboard.current?.digit4Key.wasPressedThisFrame ?? false);
    }

    private void HideAllChoiceButtons()
    {
        if (choiceTexts == null) return;

        for (int i = 0; i < choiceTexts.Length; i++)
        {
            if (choiceTexts[i] != null)
            {
                choiceTexts[i].gameObject.SetActive(false);
                Button b = choiceTexts[i].GetComponentInParent<Button>();
                if (b != null) b.gameObject.SetActive(false);
            }

            // Hide subpanel if it exists
            if (choiceSubPanels != null && i < choiceSubPanels.Length && choiceSubPanels[i] != null)
            {
                choiceSubPanels[i].SetActive(false);
            }
        }
    }

    private GameObject FindChoicePanelInScene()
    {
        // Search all Canvases in scene (including inactive ones)
        Canvas[] allCanvases = Resources.FindObjectsOfTypeAll<Canvas>();
        foreach (Canvas c in allCanvases)
        {
            if (c == null || c.gameObject == null) continue;
            if (!c.gameObject.scene.isLoaded) continue;

            if (c.gameObject.name == "Canvas" && c.transform.parent != null && c.transform.parent.name.Contains("Enemy"))
            {
                Transform panelTrans = c.transform.Find("Panel");
                if (panelTrans != null) return panelTrans.gameObject;
            }
        }

        // Fallback: Find any child named "Panel" under an Enemy object
        GameObject enemyObj = GameObject.Find("Enemy");
        if (enemyObj != null)
        {
            Transform panelTrans = enemyObj.transform.Find("Canvas/Panel");
            if (panelTrans != null) return panelTrans.gameObject;
        }

        // Fallback: search for any Panel with TMP_Text children that is not dialoguePanel
        foreach (Canvas c in allCanvases)
        {
            if (c == null || c.gameObject == null) continue;
            if (!c.gameObject.scene.isLoaded) continue;

            Transform panelTrans = c.transform.Find("Panel");
            if (panelTrans != null && panelTrans.gameObject != dialoguePanel)
            {
                TMP_Text[] texts = panelTrans.GetComponentsInChildren<TMP_Text>(true);
                if (texts != null && texts.Length > 0) return panelTrans.gameObject;
            }
        }

        return null;
    }

    private void ResolveChoicePanel()
    {
        bool isInvalid = (choicePanel == null ||
                          choicePanel == dialoguePanel ||
                          (dialoguePanel != null && choicePanel.transform.IsChildOf(dialoguePanel.transform)));

        if (isInvalid)
        {
            GameObject foundPanel = FindChoicePanelInScene();
            if (foundPanel != null)
            {
                choicePanel = foundPanel;
            }
        }

        if (choicePanel != null)
        {
            // Activate parent canvas if disabled
            Canvas parentCanvas = choicePanel.GetComponentInParent<Canvas>();
            if (parentCanvas != null && !parentCanvas.gameObject.activeSelf)
            {
                parentCanvas.gameObject.SetActive(true);
                parentCanvas.enabled = true;
            }

            if (choiceTexts == null || choiceTexts.Length == 0 || choiceTexts[0] == null || (dialoguePanel != null && choiceTexts[0].transform.IsChildOf(dialoguePanel.transform)))
            {
                choiceTexts = choicePanel.GetComponentsInChildren<TMP_Text>(true);
            }

            // Auto-populate subpanels if not manually assigned
            if (choiceSubPanels == null || choiceSubPanels.Length == 0)
            {
                AutoPopulateSubPanels();
            }
        }
    }

    private void AutoPopulateSubPanels()
    {
        if (choiceTexts == null || choiceTexts.Length == 0) return;

        choiceSubPanels = new GameObject[choiceTexts.Length];

        for (int i = 0; i < choiceTexts.Length; i++)
        {
            if (choiceTexts[i] == null) continue;

            // Try to find the parent Button or Panel for each choice text
            Button btn = choiceTexts[i].GetComponentInParent<Button>();
            if (btn != null)
            {
                choiceSubPanels[i] = btn.gameObject;
            }
            else
            {
                // If no button, try to find a parent panel
                Transform parent = choiceTexts[i].transform.parent;
                while (parent != null && parent != choicePanel.transform)
                {
                    if (parent.name.Contains("Choice") || parent.name.Contains("Option") || parent.name.Contains("Button"))
                    {
                        choiceSubPanels[i] = parent.gameObject;
                        break;
                    }
                    parent = parent.parent;
                }

                // Fallback to the text's immediate parent
                if (choiceSubPanels[i] == null && choiceTexts[i].transform.parent != null)
                {
                    choiceSubPanels[i] = choiceTexts[i].transform.parent.gameObject;
                }
            }
        }
    }

    private void UpdateWorldSpaceCanvasOrientation()
    {
        ResolveChoicePanel();

        if (choicePanel == null || !choicePanel.activeSelf)
            return;

        Canvas parentCanvas = choicePanel.GetComponentInParent<Canvas>();
        if (parentCanvas != null)
        {
            if (!parentCanvas.gameObject.activeSelf) parentCanvas.gameObject.SetActive(true);
            if (!parentCanvas.enabled) parentCanvas.enabled = true;

            Camera activeCam = (mindCamera != null && mindCamera.enabled) ? mindCamera : mainCamera;
            if (activeCam == null || !activeCam.enabled) activeCam = Camera.main;
            if (activeCam == null) activeCam = FindObjectOfType<Camera>();

            if (parentCanvas.renderMode == RenderMode.WorldSpace && activeCam != null)
            {
                parentCanvas.worldCamera = activeCam;

                // Point front (-Z face) of UI canvas directly towards active camera by directing +Z vector away from camera
                Vector3 lookDir = parentCanvas.transform.position - activeCam.transform.position;
                if (lookDir.sqrMagnitude > 0.001f)
                {
                    parentCanvas.transform.rotation = Quaternion.LookRotation(lookDir, Vector3.up);
                }
            }
        }
    }

    private void EnableNPCOutline()
    {
        if (currentNPC == null)
            return;

        currentNPC.enabled = true;
    }

    private void DisableNPCOutline()
    {
        if (currentNPC == null)
            return;

        currentNPC.enabled = false;
    }

    private void CheckChoice(int index, bool pressed)
    {
        if (!pressed)
            return;

        if (index >= currentChoices.Length)
            return;

        DialogueChoice choice = currentChoices[index];

        bool unlocked = !choice.requiresClue ||
                        (ClueManager.Instance != null &&
                         ClueManager.Instance.HasClue(choice.requiredClueID));

        if (unlocked)
        {
            Debug.Log("Selected: " + choice.choiceText);
            SelectChoice(choice);
        }
    }

    public void StartDialogue(DialogueNode startNode)
    {
        if (isDialogueActive || isTransitioning)
            return;

        StartCoroutine(EnterMindSpace(startNode));
    }

    private IEnumerator EnterMindSpace(DialogueNode startNode)
    {
        isTransitioning = true;
        isDialogueActive = true;

        if (blackFade != null)
        {
            blackFade.gameObject.SetActive(true);

            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                blackFade.alpha = Mathf.Lerp(0f, 1f, timer / fadeDuration);
                yield return null;
            }
            blackFade.alpha = 1f;
        }

        // Switch cameras
        if (mainCamera != null) mainCamera.enabled = false;
        if (mindCamera != null) mindCamera.enabled = true;
        EnableNPCOutline();

        // Enable cursor for UI interaction
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (dialoguePanel != null) dialoguePanel.SetActive(true);
        ShowNode(startNode);

        if (blackFade != null)
        {
            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                blackFade.alpha = Mathf.Lerp(1f, 0f, timer / fadeDuration);
                yield return null;
            }
            blackFade.alpha = 0f;
        }

        isTransitioning = false;
    }

    private void EnsureChoicePanelVisible(bool hasChoices)
    {
        ResolveChoicePanel();

        if (choicePanel == null)
            return;

        // Ensure parent Canvas is active only if we have choices
        Canvas parentCanvas = choicePanel.GetComponentInParent<Canvas>();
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

    private void ShowNode(DialogueNode node)
    {
        currentNode = node;
        currentChoices = node.choices;

        if (subtitleText != null)
            subtitleText.text = $"<b>{node.speakerName}</b>\n{node.npcDialogue}";

        bool hasChoices = (node.choices != null && node.choices.Length > 0);
        EnsureChoicePanelVisible(hasChoices);

        if (hasChoices)
        {
            ShowChoiceButtons(node);
        }
        else
        {
            // If no choices, just show the dialogue
            HideAllChoiceButtons();
        }
    }

    private void ShowChoiceButtons(DialogueNode node)
    {
        if (choiceTexts == null) return;

        // First hide all buttons
        HideAllChoiceButtons();

        // Show only the number of choices available
        int choiceCount = Mathf.Min(node.choices.Length, choiceTexts.Length);

        for (int i = 0; i < choiceCount; i++)
        {
            if (choiceTexts[i] == null) continue;

            DialogueChoice choice = node.choices[i];
            bool unlocked = !choice.requiresClue ||
                            (ClueManager.Instance != null &&
                             ClueManager.Instance.HasClue(choice.requiredClueID));

            // Activate the subpanel first if it exists
            if (choiceSubPanels != null && i < choiceSubPanels.Length && choiceSubPanels[i] != null)
            {
                choiceSubPanels[i].SetActive(true);
            }

            // Activate both the text and its parent button
            choiceTexts[i].gameObject.SetActive(true);
            Button btn = choiceTexts[i].GetComponentInParent<Button>();
            if (btn != null) btn.gameObject.SetActive(true);

            string keyName = $"[{i + 1}] ";

            if (unlocked)
            {
                if (choiceTexts[i] != null)
                {
                    choiceTexts[i].gameObject.SetActive(false);
                    Button b = choiceTexts[i].GetComponentInParent<Button>();
                    if (b != null) b.gameObject.SetActive(false);
                }
            }

            for (int i = 0; i < node.choices.Length && i < choiceTexts.Length; i++)
            {
                if (choiceTexts[i] == null) continue;

                DialogueChoice choice = node.choices[i];
                bool unlocked = !choice.requiresClue ||
                                (ClueManager.Instance != null &&
                                 ClueManager.Instance.HasClue(choice.requiredClueID));

                choiceTexts[i].gameObject.SetActive(true);
                Button btn = choiceTexts[i].GetComponentInParent<Button>();
                if (btn != null) btn.gameObject.SetActive(true);

                string keyName = $"[{i + 1}] ";

                if (unlocked)
                {
                    choiceTexts[i].text = keyName + choice.choiceText;
                    choiceTexts[i].color = Color.white;
                }
                else
                {
                    choiceTexts[i].text = keyName + "???";
                    choiceTexts[i].color = Color.gray;
                }

                // Bind UI Button click listener if present
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    if (unlocked)
                    {
                        DialogueChoice capturedChoice = choice;
                        btn.onClick.AddListener(() => SelectChoice(capturedChoice));
                    }
                }
            }

            // Bind UI Button click listener if present
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                if (unlocked)
                {
                    DialogueChoice capturedChoice = choice;
                    btn.onClick.AddListener(() => SelectChoice(capturedChoice));
                }
            }
        }
    }

    private void SelectChoice(DialogueChoice choice)
    {
        StartCoroutine(HandleChoice(choice));
    }

    private IEnumerator HandleChoice(DialogueChoice choice)
    {
        isTransitioning = true;

        // Hide choices immediately after selection
        if (choicePanel != null) choicePanel.SetActive(false);
        HideAllChoiceButtons();

        if (SuspicionManager.Instance != null)
            SuspicionManager.Instance.AddSuspicion(choice.suspicionChange);

        if (choice.gameOver)
        {
            GameOver();
            yield break;
        }

        yield return StartCoroutine(LeaveMindSpaceOnly());

        string playerLine = string.IsNullOrEmpty(choice.playerResponse)
                            ? choice.choiceText
                            : choice.playerResponse;
        if (subtitleText != null)
            subtitleText.text = $"<b>{playerName}</b>\n{playerLine}";

        yield return new WaitForSecondsRealtime(playerResponseDuration);

        DialogueNode next = choice.nextNode;
        if (next != null)
        {
            if (subtitleText != null)
                subtitleText.text = $"<b>{next.speakerName}</b>\n{next.npcDialogue}";

            yield return new WaitForSecondsRealtime(npcReplyDelay);
        }

        if (next != null)
        {
            yield return StartCoroutine(EnterMindSpaceOnly());
            ShowChoicesOnly(next);
        }
        else
        {
            // Clear the text after a delay before ending dialogue
            yield return new WaitForSecondsRealtime(textClearDelay);
            if (subtitleText != null)
                subtitleText.text = "";
            EndDialogue();
        }

        isTransitioning = false;
    }

    private IEnumerator LeaveMindSpaceOnly()
    {
        if (blackFade != null)
        {
            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                blackFade.alpha = Mathf.Lerp(0f, 1f, timer / fadeDuration);
                yield return null;
            }
            blackFade.alpha = 1f;
        }

        if (choicePanel != null) choicePanel.SetActive(false);
        HideAllChoiceButtons();

        if (mainCamera != null) mainCamera.enabled = true;
        if (mindCamera != null) mindCamera.enabled = false;
        DisableNPCOutline();

        if (blackFade != null)
        {
            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                blackFade.alpha = Mathf.Lerp(1f, 0f, timer / fadeDuration);
                yield return null;
            }
            blackFade.alpha = 0f;
        }
    }

    private IEnumerator EnterMindSpaceOnly()
    {
        if (blackFade != null)
        {
            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                blackFade.alpha = Mathf.Lerp(0f, 1f, timer / fadeDuration);
                yield return null;
            }
            blackFade.alpha = 1f;
        }

        if (mainCamera != null) mainCamera.enabled = false;
        if (mindCamera != null) mindCamera.enabled = true;
        EnableNPCOutline();

        if (blackFade != null)
        {
            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                blackFade.alpha = Mathf.Lerp(1f, 0f, timer / fadeDuration);
                yield return null;
            }
            blackFade.alpha = 0f;
        }
    }

    private void ShowChoicesOnly(DialogueNode node)
    {
        currentNode = node;
        currentChoices = node.choices;

        if (subtitleText != null)
            subtitleText.text = "<b>✦ Mind Space ✦</b>\nWhat will you say?";

        bool hasChoices = (node.choices != null && node.choices.Length > 0);
        EnsureChoicePanelVisible(hasChoices);

        if (hasChoices)
        {
            ShowChoiceButtons(node);
        }
        else
        {
            HideAllChoiceButtons();
        }
    }

    public void EndDialogue()
    {
        if (isTransitioning) return;
        StartCoroutine(ExitMindSpace());
    }

    private IEnumerator ExitMindSpace()
    {
        if (isTransitioning) yield break;
        isTransitioning = true;

        if (blackFade != null)
        {
            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                blackFade.alpha = Mathf.Lerp(0f, 1f, timer / fadeDuration);
                yield return null;
            }
            blackFade.alpha = 1f;
        }

        if (mainCamera != null) mainCamera.enabled = true;
        if (mindCamera != null) mindCamera.enabled = false;
        DisableNPCOutline();

        // Lock cursor back for gameplay
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        currentNode = null;
        currentChoices = null;
        isDialogueActive = false;

        if (choicePanel != null && choicePanel != dialoguePanel) choicePanel.SetActive(false);
        HideAllChoiceButtons();

        if (dialoguePanel != null) dialoguePanel.SetActive(false);

        // Clear subtitle text
        if (subtitleText != null)
            subtitleText.text = "";

        if (blackFade != null)
        {
            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                blackFade.alpha = Mathf.Lerp(1f, 0f, timer / fadeDuration);
                yield return null;
            }
            blackFade.alpha = 0f;
            blackFade.gameObject.SetActive(false);
        }

        isTransitioning = false;
    }

    private void GameOver()
    {
        Debug.Log("Caught!");
        currentNode = null;
        currentChoices = null;
        isDialogueActive = false;

        if (subtitleText != null)
            subtitleText.text = "";

        StartCoroutine(ExitMindSpace());
    }
}