using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance;

    [Header("UI")]
    public GameObject dialoguePanel;
    public TMP_Text subtitleText;

    [Header("Choices")]
    public GameObject choicePanel;          // Parent object containing all choice buttons
    public TMP_Text[] choiceTexts;          // Individual choice text components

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

    private DialogueNode currentNode;
    private DialogueChoice[] currentChoices;
    private bool isTransitioning = false;
    private bool isDialogueActive = false;   // Prevents double start
    [Header("NPC Focus")]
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

        dialoguePanel.SetActive(false);
        if (choicePanel != null) choicePanel.SetActive(false);
    }

    private void Update()
    {
        if (isTransitioning || !isDialogueActive)
            return;

        if (currentNode == null || currentChoices == null)
            return;

        CheckChoice(0, Keyboard.current?.digit1Key.wasPressedThisFrame ?? false);
        CheckChoice(1, Keyboard.current?.digit2Key.wasPressedThisFrame ?? false);
        CheckChoice(2, Keyboard.current?.digit3Key.wasPressedThisFrame ?? false);
        CheckChoice(3, Keyboard.current?.digit4Key.wasPressedThisFrame ?? false);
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

        // Null‑safe ClueManager check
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
        // Prevent starting dialogue twice
        if (isDialogueActive || isTransitioning)
            return;

        StartCoroutine(EnterMindSpace(startNode));
    }

    private IEnumerator EnterMindSpace(DialogueNode startNode)
    {
        isTransitioning = true;
        isDialogueActive = true;

        blackFade.gameObject.SetActive(true);

        // Fade to black
        float timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            blackFade.alpha = Mathf.Lerp(0f, 1f, timer / fadeDuration);
            yield return null;
        }
        blackFade.alpha = 1f;

        // Switch cameras
        if (mainCamera != null) mainCamera.enabled = false;
        if (mindCamera != null) mindCamera.enabled = true;
        EnableNPCOutline();

        dialoguePanel.SetActive(true);
        ShowNode(startNode);

        // Fade back in
        timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            blackFade.alpha = Mathf.Lerp(1f, 0f, timer / fadeDuration);
            yield return null;
        }
        blackFade.alpha = 0f;

        isTransitioning = false;
    }

    private void ShowNode(DialogueNode node)
    {
        currentNode = node;
        currentChoices = node.choices;

        subtitleText.text = $"<b>{node.speakerName}</b>\n{node.npcDialogue}";

        // Show choice panel only if there are choices
        bool hasChoices = (node.choices != null && node.choices.Length > 0);
        if (choicePanel != null) choicePanel.SetActive(hasChoices);

        // Update individual choice texts
        for (int i = 0; i < choiceTexts.Length; i++)
            choiceTexts[i].gameObject.SetActive(false);

        for (int i = 0; i < node.choices.Length && i < choiceTexts.Length; i++)
        {
            DialogueChoice choice = node.choices[i];
            bool unlocked = !choice.requiresClue ||
                            (ClueManager.Instance != null &&
                             ClueManager.Instance.HasClue(choice.requiredClueID));

            choiceTexts[i].gameObject.SetActive(true);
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
        }
    }

    private void SelectChoice(DialogueChoice choice)
    {
        StartCoroutine(HandleChoice(choice));
    }

    private IEnumerator HandleChoice(DialogueChoice choice)
    {
        isTransitioning = true;

        // Immediately hide choice panel when a choice is made
        if (choicePanel != null) choicePanel.SetActive(false);

        // Apply suspicion
        if (SuspicionManager.Instance != null)
            SuspicionManager.Instance.AddSuspicion(choice.suspicionChange);

        if (choice.gameOver)
        {
            GameOver();
            yield break;
        }

        // 1. Leave Mind Space → Reality
        yield return StartCoroutine(LeaveMindSpaceOnly());

        // 2. Show player's spoken line
        string playerLine = string.IsNullOrEmpty(choice.playerResponse)
                            ? choice.choiceText
                            : choice.playerResponse;
        subtitleText.text = $"<b>{playerName}</b>\n{playerLine}";
        yield return new WaitForSecondsRealtime(playerResponseDuration);

        // 3. Show NPC's reply in reality (if there is a next node)
        DialogueNode next = choice.nextNode;
        if (next != null)
        {
            subtitleText.text = $"<b>{next.speakerName}</b>\n{next.npcDialogue}";
            yield return new WaitForSecondsRealtime(npcReplyDelay);
        }

        // 4. Return to Mind Space for next choices
        if (next != null)
        {
            yield return StartCoroutine(EnterMindSpaceOnly());

            // Show choices (if any) after re-entering mind space
            ShowChoicesOnly(next);
        }
        else
        {
            EndDialogue();
        }

        isTransitioning = false;
    }

    // Leaves mind space but keeps dialogue panel active
    private IEnumerator LeaveMindSpaceOnly()
    {
        float timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            blackFade.alpha = Mathf.Lerp(0f, 1f, timer / fadeDuration);
            yield return null;
        }
        blackFade.alpha = 1f;

        // Hide choice panel before switching to reality camera
        if (choicePanel != null) choicePanel.SetActive(false);

        if (mainCamera != null) mainCamera.enabled = true;
        if (mindCamera != null) mindCamera.enabled = false;
        DisableNPCOutline();

        timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            blackFade.alpha = Mathf.Lerp(1f, 0f, timer / fadeDuration);
            yield return null;
        }
        blackFade.alpha = 0f;
    }

    // Enters mind space without showing NPC dialogue (just choices)
    private IEnumerator EnterMindSpaceOnly()
    {
        float timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            blackFade.alpha = Mathf.Lerp(0f, 1f, timer / fadeDuration);
            yield return null;
        }
        blackFade.alpha = 1f;

        if (mainCamera != null) mainCamera.enabled = false;
        if (mindCamera != null) mindCamera.enabled = true;
        EnableNPCOutline();

        timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            blackFade.alpha = Mathf.Lerp(1f, 0f, timer / fadeDuration);
            yield return null;
        }
        blackFade.alpha = 0f;
    }

    // Updates choices and shows panel only if choices exist
    private void ShowChoicesOnly(DialogueNode node)
    {
        currentNode = node;
        currentChoices = node.choices;

        // Optional mind space prompt
        subtitleText.text = "<b>✦ Mind Space ✦</b>\nWhat will you say?";

        bool hasChoices = (node.choices != null && node.choices.Length > 0);
        if (choicePanel != null) choicePanel.SetActive(hasChoices);

        for (int i = 0; i < choiceTexts.Length; i++)
            choiceTexts[i].gameObject.SetActive(false);

        for (int i = 0; i < node.choices.Length && i < choiceTexts.Length; i++)
        {
            DialogueChoice choice = node.choices[i];
            bool unlocked = !choice.requiresClue ||
                            (ClueManager.Instance != null &&
                             ClueManager.Instance.HasClue(choice.requiredClueID));

            choiceTexts[i].gameObject.SetActive(true);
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

        float timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            blackFade.alpha = Mathf.Lerp(0f, 1f, timer / fadeDuration);
            yield return null;
        }
        blackFade.alpha = 1f;

        if (mainCamera != null) mainCamera.enabled = true;
        if (mindCamera != null) mindCamera.enabled = false;
        DisableNPCOutline();

        currentNode = null;
        currentChoices = null;
        isDialogueActive = false;

        // Hide UI elements
        if (choicePanel != null) choicePanel.SetActive(false);
        dialoguePanel.SetActive(false);

        timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            blackFade.alpha = Mathf.Lerp(1f, 0f, timer / fadeDuration);
            yield return null;
        }
        blackFade.alpha = 0f;
        blackFade.gameObject.SetActive(false);

        isTransitioning = false;
    }

    private void GameOver()
    {
        Debug.Log("Caught!");
        // StopAllCoroutines removed – would break the flow.
        // Instead, just clear state and exit gracefully.
        currentNode = null;
        currentChoices = null;
        isDialogueActive = false;

        StartCoroutine(ExitMindSpace());

        // TODO: Arrest cutscene, reload checkpoint, etc.
    }
}