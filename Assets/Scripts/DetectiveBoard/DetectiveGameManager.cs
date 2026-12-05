using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using InvestigationDesigner.Runtime;
using UIOutline = UnityEngine.UI.Outline;
public class DetectiveGameManager : MonoBehaviour
{
    public static DetectiveGameManager Instance { get; private set; }

    [Header("Investigation Designer")]
    [Tooltip("Optional CaseDefinitionSO. When unassigned, uses the legacy hardcoded clue database.")]
    [SerializeField] private CaseDefinitionSO activeCaseDefinition;
    [SerializeField] private InvestigationAudioSettingsSO audioSettings;
    private InvestigationRuntimeAdapter runtimeAdapter;
    public InvestigationRuntimeAdapter RuntimeAdapter => runtimeAdapter;

    public void SetAudioSettings(InvestigationAudioSettingsSO settings)
    {
        audioSettings = settings;
        InvestigationAudioSettingsService.ActiveSettings = settings;
    }

    private DialogueReactionTrigger reactionTrigger;
    public DialogueReactionTrigger ReactionTrigger => EnsureReactionTrigger();
    public int ActiveBoardIndex => activeBoardIndex;

    public string GetActiveSuspectId()
    {
        if (activeBoardIndex >= 0 && activeBoardIndex < boardStates.Count)
            return boardStates[activeBoardIndex].suspectId ?? "";
        return "";
    }

    private DialogueReactionTrigger EnsureReactionTrigger()
    {
        if (reactionTrigger == null)
        {
            reactionTrigger = GetComponent<DialogueReactionTrigger>();
            if (reactionTrigger == null)
                reactionTrigger = gameObject.AddComponent<DialogueReactionTrigger>();
            reactionTrigger.Initialize(this, activeCaseDefinition, correctAudioSource);
        }
        return reactionTrigger;
    }

    private string lastEvaluatedNewDeductionId = "";
    private bool hasTriggeredVictory = false;
    public bool HasTriggeredVictory => hasTriggeredVictory;

    public void SetCaseDefinition(CaseDefinitionSO caseDef)
    {
        if (activeCaseDefinition == caseDef && runtimeAdapter != null && runtimeAdapter.IsInitialized)
            return;

        activeCaseDefinition = caseDef;
        hasTriggeredVictory = false;
        if (runtimeAdapter != null)
            runtimeAdapter.Reset();
        InitializeClueDatabase();
        EnsureReactionTrigger().NotifyCaseSwitched(activeCaseDefinition);
    }

    [Header("Game Data")]
    public List<ClueData> clueDatabase = new List<ClueData>();
    public Dictionary<string, ClueData> clueLookup = new Dictionary<string, ClueData>();

    [Header("Connections Solution")]
    private HashSet<string> solvedDeductions = new HashSet<string>();
    // accusedSuspectId moved to Switch Board System section below

    [Header("Testing & Debug")]
    public static bool TestModeUnlockAllClues = false;
    [SerializeField] private bool showAllCluesForTesting = false;
    private GameObject testModeBtnObj;
    private TextMeshProUGUI testModeBtnText;

    [System.Serializable]
    public class BoardState
    {
        public string suspectId;
        public Dictionary<string, Vector2> placedCardPositions = new Dictionary<string, Vector2>();
        public List<string[]> connections = new List<string[]>();
        public string accusedSuspectId = "";
    }

    // Serializable data structures for persistent board saves
    [System.Serializable]
    public class SavedCardPosition
    {
        public string cardId;
        public float x;
        public float y;
    }

    [System.Serializable]
    public class SavedConnection
    {
        public string cardA;
        public string cardB;
    }

    [System.Serializable]
    public class SavedBoardState
    {
        public string suspectId;
        public string accusedSuspectId;
        public List<SavedCardPosition> placedCards = new List<SavedCardPosition>();
        public List<SavedConnection> connections = new List<SavedConnection>();
    }

    [System.Serializable]
    public class DetectiveBoardSaveData
    {
        public int activeBoardIndex;
        public bool isFourthBoardUnlocked;
        public string globalAccusedSuspectId;
        public List<SavedBoardState> boards = new List<SavedBoardState>();
        public List<string> discoveredClues = new List<string>();
        public List<string> diaryEntries = new List<string>();
        public List<string> loggedConnections = new List<string>();
        public List<string> solvedDeductions = new List<string>();
    }

    [Header("Switch Board System")]
    [Tooltip("Assign the SuspectSwitchers panel directly here from the Inspector")]
    [SerializeField] private GameObject suspectSwitcherPanel;
    [Tooltip("Assign the Close button for SuspectSwitchers directly here from the Inspector")]
    [SerializeField] private Button switcherCloseBtn;
    [Tooltip("Assign the Open button for SuspectSwitchers directly here from the Inspector")]
    [SerializeField] private Button switcherOpenBtn;
    private int activeBoardIndex = 0;
    private List<BoardState> boardStates = new List<BoardState>();
    private List<UIOutline> switcherBorders = new List<UIOutline>();
    private List<TextMeshProUGUI> switcherCountLabels = new List<TextMeshProUGUI>();
    private GameObject switcherContainer;
    private GameObject openSwitcherBtnObj;
    private bool isSwitcherOpen = true;

    public static GameObject GetBoardObject()
    {
        if (Instance != null && Instance.hudCanvas != null)
        {
            Transform b = Instance.hudCanvas.transform.Find("Board");
            if (b != null) return b.gameObject;
        }

        if (Instance != null && !Instance.gameObject.activeInHierarchy)
            return null;

        GameObject hud = GameObject.Find("HUDCanvas");
        if (hud != null)
        {
            Transform b = hud.transform.Find("Board");
            if (b != null) return b.gameObject;
        }

        GameObject board = GameObject.Find("Board");
        if (board != null) return board;

        return GameObject.Find("Canvas");
    }

    public static RectTransform GetBoardRectTransform()
    {
        GameObject b = GetBoardObject();
        return b != null ? b.GetComponent<RectTransform>() : null;
    }

    // Fourth board progressive unlock
    private bool isFourthBoardUnlocked = false;
    private bool isRestoringBoardState = false;
    private GameObject fourthSwitchBtnObj;
    private UIOutline fourthSwitchBtnBorder;

    // Detective Diary
    private List<string> diaryEntries = new List<string>();
    private HashSet<string> loggedConnections = new HashSet<string>(); // Prevent duplicate entries

    // Accusation tracking
    private string accusedSuspectId = ""; // globally formally accused suspect
    private string snappedSuspectId = ""; // suspect currently snapped in final slot
    private GameObject finalAccuseBtnObj;
    private TextMeshProUGUI finalAccuseTxt;
    
    // Diary Pagination
    private int diaryCurrentPage = 0;
    private TextMeshProUGUI diaryLeftPageText;
    private TextMeshProUGUI diaryRightPageText;
    private Button diaryNextBtn;
    private Button diaryPrevBtn;
    
    private AudioSource correctAudioSource;
    private AudioSource wrongAudioSource;
    
    private GameObject bagTray;
    private GameObject bagContentPanel;
    private GameObject bagButtonObj;
    private TextMeshProUGUI bagCounterText;
    private bool isBagOpen = false;
    private bool temporarilyHiddenBag = false;
    private Coroutine bagToggleCoroutine;
    
    [Header("Clue Bag Sprites")]
    [Tooltip("Assign the closed bag sprite directly from Inspector")]
    [SerializeField] private Sprite bagClosedSprite;
    [Tooltip("Assign the open bag sprite directly from Inspector")]
    [SerializeField] private Sprite bagOpenSprite;

    public Sprite BagClosedSprite { get => bagClosedSprite; set => bagClosedSprite = value; }
    public Sprite BagOpenSprite { get => bagOpenSprite; set => bagOpenSprite = value; }

    private Coroutine bagButtonAnimCoroutine;

    [Header("HUD UI Elements")]
    private GameObject hudCanvas;
    private GameObject inspectorBg;
    private GameObject inspectorPanel;
    private Image inspectorArt;
    private TextMeshProUGUI inspectorTitle;
    private TextMeshProUGUI inspectorText;

    private GameObject notebookPanel;
    private CanvasGroup notebookCanvasGroup;
    private bool isNotebookOpen = false;
    private Coroutine notebookToggleCoroutine;
    private TextMeshProUGUI notebookLogText;
    private Button solveButton;

    private GameObject victoryPanel;
    private TextMeshProUGUI victoryText;

    private TextMeshProUGUI notificationToast;
    private float notificationTimer = 0f;

    [Header("Board Config")]
    private Vector2 finalSuspectSlotPos = new Vector2(300f, -120f); // Positioned at bottom-right corner of the board
    private float snapDistance = 75f;
    private RectTransform finalSuspectSlotRect;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        
        ClueManager.LoadDiscoveredClues();
        if (FindObjectOfType<ClueManager>() == null)
        {
            GameObject cmObj = new GameObject("ClueManager");
            cmObj.AddComponent<ClueManager>();
        }

        InitializeClueDatabase();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }

    private void Start()
    {
        InitializeGame();
    }

    private void InitializeGame()
    {
        ClueManager.LoadDiscoveredClues();
        if (FindObjectOfType<ClueManager>() == null)
        {
            GameObject cmObj = new GameObject("ClueManager");
            cmObj.AddComponent<ClueManager>();
        }

        // Fix EventSystem legacy input system exceptions under New Input System
        var eventSystem = FindObjectOfType<UnityEngine.EventSystems.EventSystem>();
        if (eventSystem != null)
        {
            var standaloneModule = eventSystem.GetComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            if (standaloneModule != null)
            {
                DestroyImmediate(standaloneModule);
                eventSystem.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }
        }

        // Force maximum graphics quality for textures and rendering
        QualitySettings.globalTextureMipmapLimit = 0; // Force Full Resolution textures
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
        QualitySettings.antiAliasing = 8; // Max anti-aliasing

        // Ensure Canvas world camera is assigned for accurate raycasts and coordinates
        GameObject boardCanvasObj = GetBoardObject();
        if (boardCanvasObj != null)
        {
            Canvas bCanvas = boardCanvasObj.GetComponent<Canvas>();
            if (bCanvas != null && bCanvas.worldCamera == null)
            {
                bCanvas.worldCamera = Camera.main;
            }
        }

        // Remove any legacy dummy placeholder clues from the scene hierarchy (both active & inactive)
        string[] legacyDummyClues = { "Diary", "LandRecord", "PoisonVial", "Letter", "WillDraft", "TeaCup", "PhotoEvidence", "RegistryLog", "BribeEnvelope", "StainedApron" };
        var allHierarchyObjs = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (var obj in allHierarchyObjs)
        {
            if (obj != null && obj.scene.isLoaded && System.Array.IndexOf(legacyDummyClues, obj.name) >= 0)
            {
                // Never destroy the Physical Diary UI object under DiaryPanel
                if (obj.name == "Diary" && obj.transform.parent != null && obj.transform.parent.name == "DiaryPanel")
                    continue;

                DestroyImmediate(obj);
            }
        }

        // Try to load saved detective board state; fallback to default boards if none exists
        bool saveLoaded = LoadDetectiveBoard();
        if (!saveLoaded)
        {
            if (boardStates.Count == 0)
            {
                boardStates.Add(new BoardState { suspectId = "EldestSonPhoto" });
                boardStates.Add(new BoardState { suspectId = "MaidPhoto" });
                boardStates.Add(new BoardState { suspectId = "ManagerPhoto" });
                boardStates.Add(new BoardState { suspectId = "YoungestSonPhoto" }); // locked
            }
        }


        DiaryManager.EnsureInstance();

        // Try to bind to existing HUD Canvas in the scene instead of creating it
        GameObject existingHUDCanvas = GameObject.Find("HUDCanvas");
        if (existingHUDCanvas != null)
        {
            hudCanvas = existingHUDCanvas;
            
            // Resolve all references to pre-existing UI elements
            notificationToast = hudCanvas.transform.Find("ToastToast")?.GetComponent<TextMeshProUGUI>();
            if (notificationToast != null)
            {
                RectTransform tRect = notificationToast.GetComponent<RectTransform>();
                if (tRect != null)
                {
                    tRect.anchorMin = new Vector2(0.5f, 1f);
                    tRect.anchorMax = new Vector2(0.5f, 1f);
                    tRect.pivot = new Vector2(0.5f, 1f);
                    tRect.anchoredPosition = new Vector2(0f, -8f);
                    tRect.sizeDelta = new Vector2(620f, 26f);
                }
                notificationToast.fontSize = 12;
                notificationToast.fontStyle = FontStyles.Bold;
                notificationToast.color = new Color(1f, 0.9f, 0.5f, 1f);
                notificationToast.alignment = TextAlignmentOptions.Center;
                if (notificationToast.fontSharedMaterial != null)
                {
                    notificationToast.outlineWidth = 0.2f;
                    notificationToast.outlineColor = new Color(0.08f, 0.06f, 0.04f, 1f);
                }
            }
            
            notebookPanel = hudCanvas.transform.Find("NotebookPanel")?.gameObject;
            if (notebookPanel != null)
            {
                notebookCanvasGroup = notebookPanel.GetComponent<CanvasGroup>();
                if (notebookCanvasGroup == null) notebookCanvasGroup = notebookPanel.AddComponent<CanvasGroup>();

                // Initialize Notebook closed state (right side popup)
                notebookPanel.SetActive(true); // Keep active for animations
                RectTransform nbRect = notebookPanel.GetComponent<RectTransform>();
                if (nbRect != null)
                {
                    nbRect.anchorMin = new Vector2(1f, 0.5f);
                    nbRect.anchorMax = new Vector2(1f, 0.5f);
                    nbRect.pivot = new Vector2(1f, 0.5f);
                    nbRect.anchoredPosition = new Vector2(-30f, 0f);
                    nbRect.sizeDelta = new Vector2(500f, 600f);
                    nbRect.localScale = Vector3.zero; // Starts minimized
                }
                notebookCanvasGroup.alpha = 0f;
                notebookCanvasGroup.blocksRaycasts = false;
                isNotebookOpen = false;

                // Force Theme Styling dynamically at runtime to match the bag tray
                Image notebookBg = notebookPanel.GetComponent<Image>();
                if (notebookBg != null)
                {
                    notebookBg.color = new Color(0.12f, 0.09f, 0.07f, 0.96f); // Dark charcoal
                }
                UIOutline notebookOutline = notebookPanel.GetComponent<UIOutline>();
                if (notebookOutline == null) notebookOutline = notebookPanel.AddComponent<UIOutline>();
                notebookOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.5f); // Gold outline
                notebookOutline.effectDistance = new Vector2(1.5f, 1.5f);

                Transform nbTitle = notebookPanel.transform.Find("NotebookTitle");
                if (nbTitle != null)
                {
                    TextMeshProUGUI nbTitleTxt = nbTitle.GetComponent<TextMeshProUGUI>();
                    if (nbTitleTxt != null)
                    {
                        nbTitleTxt.color = new Color(0.85f, 0.65f, 0.13f, 1f); // Gold title text
                    }
                }

                Button nbClose = notebookPanel.transform.Find("NotebookCloseBtn")?.GetComponent<Button>();
                if (nbClose != null)
                {
                    nbClose.onClick.RemoveAllListeners();
                    nbClose.onClick.AddListener(ToggleNotebook);
                    
                    Image closeImg = nbClose.GetComponent<Image>();
                    if (closeImg != null)
                    {
                        closeImg.color = new Color(0.6f, 0.15f, 0.15f, 1f);
                    }
                    UIOutline closeOutline = nbClose.GetComponent<UIOutline>();
                    if (closeOutline == null) closeOutline = nbClose.gameObject.AddComponent<UIOutline>();
                    closeOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.8f);
                }

                notebookLogText = notebookPanel.transform.Find("LogScrollView/Viewport/Content")?.GetComponent<TextMeshProUGUI>();
                if (notebookLogText == null)
                {
                    notebookLogText = notebookPanel.transform.Find("NotebookLog")?.GetComponent<TextMeshProUGUI>();
                }
                if (notebookLogText != null)
                {
                    notebookLogText.color = new Color(0.9f, 0.9f, 0.9f, 1f); // Off-white log text
                }
                
                Transform solveBtnTransform = notebookPanel.transform.Find("SolveButton");
                if (solveBtnTransform != null)
                {
                    solveButton = solveBtnTransform.GetComponent<Button>();
                    solveBtnTransform.gameObject.SetActive(false);
                }
            }
            
            Transform toggleBtnTransform = hudCanvas.transform.Find("ToggleNotebookButton");
            if (toggleBtnTransform != null)
            {
                TextMeshProUGUI toggleLabel = toggleBtnTransform.GetComponentInChildren<TextMeshProUGUI>(true);
                if (toggleLabel != null && toggleLabel.text == "CASE LOGS")
                {
                    toggleLabel.text = "DIARY";
                }

                Button toggleBtn = toggleBtnTransform.GetComponent<Button>();
                if (toggleBtn != null)
                {
                    DiaryUIController diaryUI = hudCanvas.GetComponentInChildren<DiaryUIController>(true);
                    if (diaryUI == null)
                        diaryUI = FindFirstObjectByType<DiaryUIController>(FindObjectsInactive.Include);
#if UNITY_EDITOR
                    if (diaryUI == null)
                    {
                        diaryUI = CreateEditorFallbackPhysicalDiary(hudCanvas.transform);
                    }
#endif
                    if (diaryUI != null && notebookPanel != null)
                    {
                        notebookPanel.SetActive(false);
                    }
                    toggleBtn.onClick.RemoveAllListeners();
                    toggleBtn.onClick.AddListener(() => {
                        if (diaryUI != null)
                        {
                            diaryUI.ShowDiaryPanel();
                        }
                        else if (notebookPanel != null)
                        {
                            notebookPanel.transform.SetAsLastSibling();
                            ToggleNotebook();
                        }
                    });
                }
            }
            
            inspectorBg = hudCanvas.transform.Find("InspectorBg")?.gameObject;
            if (inspectorBg != null)
            {
                Button bgBtn = inspectorBg.GetComponent<Button>();
                if (bgBtn != null)
                {
                    bgBtn.onClick.RemoveAllListeners();
                    bgBtn.onClick.AddListener(() => {
                        if (inspectorPanel != null) inspectorPanel.SetActive(false);
                        inspectorBg.SetActive(false);
                    });
                }
            }
            
            inspectorPanel = hudCanvas.transform.Find("InspectorPanel")?.gameObject;
            if (inspectorPanel != null)
            {
                inspectorArt = inspectorPanel.transform.Find("InspectorArt")?.GetComponent<Image>();
                inspectorTitle = inspectorPanel.transform.Find("InspectorTitle")?.GetComponent<TextMeshProUGUI>();
                inspectorText = inspectorPanel.transform.Find("InspectorText")?.GetComponent<TextMeshProUGUI>();
                
                // Position panel on leftmost side of the screen with a 30px gap
                RectTransform inspRect = inspectorPanel.GetComponent<RectTransform>();
                if (inspRect != null)
                {
                    inspRect.anchorMin = new Vector2(0f, 0.5f);
                    inspRect.anchorMax = new Vector2(0f, 0.5f);
                    inspRect.pivot = new Vector2(0f, 0.5f);
                    inspRect.anchoredPosition = new Vector2(30f, 0f);
                    inspRect.sizeDelta = new Vector2(340f, 600f);
                }

                // Force Theme Styling dynamically at runtime to match the bag tray/case logs
                Image inspBg = inspectorPanel.GetComponent<Image>();
                if (inspBg != null)
                {
                    inspBg.color = new Color(0.12f, 0.09f, 0.07f, 0.96f); // Dark charcoal
                }
                UIOutline inspOutline = inspectorPanel.GetComponent<UIOutline>();
                if (inspOutline == null) inspOutline = inspectorPanel.AddComponent<UIOutline>();
                inspOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.5f); // Gold outline
                inspOutline.effectDistance = new Vector2(1.5f, 1.5f);

                // Enable word wrapping and overflow settings on the description text
                if (inspectorText != null)
                {
                    inspectorText.enableWordWrapping = true;
                    inspectorText.overflowMode = TextOverflowModes.Overflow;
                    
                    RectTransform textRect = inspectorText.GetComponent<RectTransform>();
                    if (textRect != null)
                    {
                        textRect.anchorMin = new Vector2(0.5f, 0.5f);
                        textRect.anchorMax = new Vector2(0.5f, 0.5f);
                        textRect.anchoredPosition = new Vector2(0f, -140f);
                        textRect.sizeDelta = new Vector2(280f, 200f);
                    }
                }

                Button insClose = inspectorPanel.transform.Find("CloseBtn")?.GetComponent<Button>();
                if (insClose != null)
                {
                    insClose.onClick.RemoveAllListeners();
                    insClose.onClick.AddListener(() => {
                        inspectorPanel.SetActive(false);
                        if (inspectorBg != null) inspectorBg.SetActive(false);
                    });
                }
            }
            
            victoryPanel = hudCanvas.transform.Find("VictoryPanel")?.gameObject;
            if (victoryPanel != null)
            {
                victoryText = victoryPanel.transform.Find("VictoryText")?.GetComponent<TextMeshProUGUI>();
                if (victoryText != null)
                {
                    victoryText.enableWordWrapping = true;
                    victoryText.overflowMode = TextOverflowModes.Overflow;
                }
                Button restBtn = victoryPanel.transform.Find("RestartButton")?.GetComponent<Button>();
                if (restBtn != null)
                {
                    restBtn.onClick.RemoveAllListeners();
                    restBtn.onClick.AddListener(() => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name));
                }
            }
            
            bagButtonObj = hudCanvas.transform.Find("BagButton")?.gameObject;
            if (bagButtonObj != null)
            {
                RectTransform bRt = bagButtonObj.GetComponent<RectTransform>();
                if (bRt != null)
                {
                    bRt.anchorMin = new Vector2(0f, 0f);
                    bRt.anchorMax = new Vector2(0f, 0f);
                    bRt.pivot = new Vector2(0f, 0f);
                    bRt.anchoredPosition = new Vector2(30f, 25f);
                    bRt.sizeDelta = new Vector2(90f, 90f);
                }
                bagCounterText = bagButtonObj.transform.Find("BadgeBg/BadgeText")?.GetComponent<TextMeshProUGUI>();
                Image bImg = bagButtonObj.GetComponent<Image>();
                if (bImg != null)
                {
                    bImg.preserveAspect = true;
                    if (bagClosedSprite == null && bImg.sprite != null)
                    {
                        bagClosedSprite = bImg.sprite;
                    }
                    if (bagClosedSprite != null)
                    {
                        bImg.sprite = isBagOpen ? (bagOpenSprite ?? bagClosedSprite) : bagClosedSprite;
                        bImg.color = Color.white;
                    }
                }
                Button bagBtn = bagButtonObj.GetComponent<Button>();
                if (bagBtn != null)
                {
                    bagBtn.onClick.RemoveAllListeners();
                    bagBtn.onClick.AddListener(ToggleBag);
                }
            }
            
            bagTray = hudCanvas.transform.Find("BagTray")?.gameObject;
            if (bagTray != null)
            {
                bagContentPanel = bagTray.transform.Find("Viewport/BagContent")?.gameObject;
                if (bagContentPanel != null)
                {
                    HorizontalLayoutGroup hlg = bagContentPanel.GetComponent<HorizontalLayoutGroup>();
                    if (hlg == null) hlg = bagContentPanel.AddComponent<HorizontalLayoutGroup>();
                    hlg.spacing = 15f;
                    hlg.childAlignment = TextAnchor.MiddleCenter;
                    hlg.childControlWidth = false;
                    hlg.childControlHeight = false;
                    hlg.childForceExpandWidth = false;
                    hlg.childForceExpandHeight = false;
                    hlg.padding = new RectOffset(15, 15, 5, 5);

                    ContentSizeFitter csf = bagContentPanel.GetComponent<ContentSizeFitter>();
                    if (csf == null) csf = bagContentPanel.AddComponent<ContentSizeFitter>();
                    csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                    csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

                    RectTransform cRect = bagContentPanel.GetComponent<RectTransform>();
                    cRect.anchorMin = new Vector2(0f, 0f);
                    cRect.anchorMax = new Vector2(0f, 1f);
                    cRect.pivot = new Vector2(0f, 0.5f);
                    cRect.anchoredPosition = Vector2.zero;
                }

                Button trayClose = bagTray.transform.Find("BagCloseBtn")?.GetComponent<Button>();
                if (trayClose != null)
                {
                    trayClose.onClick.RemoveAllListeners();
                    trayClose.onClick.AddListener(ToggleBag);
                }
            }
            
            GameObject finalSuspectCard = hudCanvas.transform.Find("FinalSuspectCard")?.gameObject;
            if (finalSuspectCard != null)
            {
                finalSuspectSlotRect = finalSuspectCard.GetComponent<RectTransform>();
            }
            
            if (bagClosedSprite == null) bagClosedSprite = LoadTransparentSpriteFromDisk("clue_bag_closed");
            if (bagClosedSprite == null) bagClosedSprite = Resources.Load<Sprite>("clue_bag_closed");
            if (bagOpenSprite == null) bagOpenSprite = LoadTransparentSpriteFromDisk("clue_bag_open");
            if (bagOpenSprite == null) bagOpenSprite = Resources.Load<Sprite>("clue_bag_open");
            
            // Scan for audio feedback sources in hierarchy
            GameObject correctObj = GameObject.Find("CorrectAudio");
            if (correctObj != null)
            {
                correctAudioSource = correctObj.GetComponent<AudioSource>();
                if (correctAudioSource != null)
                {
                    correctAudioSource.playOnAwake = false;
                    correctAudioSource.Stop();
                }
            }
            GameObject wrongObj = GameObject.Find("WrongAudio");
            if (wrongObj != null)
            {
                wrongAudioSource = wrongObj.GetComponent<AudioSource>();
                if (wrongAudioSource != null)
                {
                    wrongAudioSource.playOnAwake = false;
                    wrongAudioSource.Stop();
                }
            }
            
            EvaluateAllBoardDeductions();
        }
        else
        {
            CreateHUD();
            
            GameObject correctObj = GameObject.Find("CorrectAudio");
            if (correctObj != null)
            {
                correctAudioSource = correctObj.GetComponent<AudioSource>();
                if (correctAudioSource != null)
                {
                    correctAudioSource.playOnAwake = false;
                    correctAudioSource.Stop();
                }
            }
            GameObject wrongObj = GameObject.Find("WrongAudio");
            if (wrongObj != null)
            {
                wrongAudioSource = wrongObj.GetComponent<AudioSource>();
                if (wrongAudioSource != null)
                {
                    wrongAudioSource.playOnAwake = false;
                    wrongAudioSource.Stop();
                }
            }
        }

        SetupBoardElements();
        CreateTestModeButton(hudCanvas != null ? hudCanvas.transform : null);
        SetupCamera();
        LoadBoardState(activeBoardIndex);
        EvaluateAllBoardDeductions();
        RefreshDiaryDisplay();
        UpdateSwitcherHighlights();
        UpdateAccuseButtonVisuals();
        ShowToast("Welcome, Detective. Connect clues to suspects using pins. Press [F1] for Test Mode.");
    }

    public void SyncDiscoveredClues()
    {
        ClueManager.LoadDiscoveredClues();
        var discovered = ClueManager.GetDiscoveredClues();

        HashSet<string> legacyIgnore = new HashSet<string> {
            "Diary", "LandRecord", "PoisonVial", "Letter", "WillDraft", "TeaCup", "PhotoEvidence", "RegistryLog", "BribeEnvelope", "StainedApron"
        };

        bool newDiaryEntry = false;
        if (discovered != null)
        {
            foreach (string clueId in discovered)
            {
                if (legacyIgnore.Contains(clueId)) continue;

                GameObject card = FindCardAnywhere(clueId);
                if (card == null)
                {
                    card = EnsureCardExists(clueId);
                }
                if (card != null)
                {
                    UIOutline outline = card.GetComponent<UIOutline>();
                    if (outline == null) outline = card.AddComponent<UIOutline>();
                    outline.effectColor = new Color(1f, 0.84f, 0.0f, 0.95f); // Rich gold highlight
                    outline.effectDistance = new Vector2(3.5f, -3.5f);
                }

                string diaryKey = "clue_discovery_" + clueId;
                if (!loggedConnections.Contains(diaryKey))
                {
                    AddClueDiscoveryToDiary(clueId);
                    newDiaryEntry = true;
                }
            }
        }

        UpdateCardVisibilityState();
        UpdateBagCounter();
        UpdateSwitcherHighlights();

        if (newDiaryEntry)
        {
            RefreshDiaryDisplay();
            SaveDetectiveBoard();
        }

        Debug.Log($"[DetectiveGameManager] Synced {discovered?.Count ?? 0} discovered clues into Detective Board & Book of Detective.");
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (scene.name == "D Board")
        {
            InitializeGame();
            SyncDiscoveredClues();
        }
    }

    private void Update()
    {
        EnsureTextCanvasActive();

        GameObject boardCanvasObj = GetBoardObject();
        if (boardCanvasObj != null)
        {
            Canvas bCanvas = boardCanvasObj.GetComponent<Canvas>();
            if (bCanvas != null && (bCanvas.worldCamera == null || !bCanvas.worldCamera.isActiveAndEnabled))
            {
                bCanvas.worldCamera = GetBoardCamera();
            }
        }

        // Testing hotkey F1 or T toggles Test Mode
        if ((UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f1Key.wasPressedThisFrame) ||
            Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.T))
        {
            ToggleTestMode();
        }

        // Book of Detective / Notebook hotkey: B or N
        if ((UnityEngine.InputSystem.Keyboard.current != null && (UnityEngine.InputSystem.Keyboard.current.bKey.wasPressedThisFrame || UnityEngine.InputSystem.Keyboard.current.nKey.wasPressedThisFrame)) ||
            Input.GetKeyDown(KeyCode.B) || Input.GetKeyDown(KeyCode.N))
        {
            ToggleNotebook();
        }

        // Handle notification fade out
        if (notificationTimer > 0f)
        {
            notificationTimer -= Time.deltaTime;
            if (notificationTimer <= 0f)
            {
                if (notificationToast != null)
                    notificationToast.gameObject.SetActive(false);
            }
        }
    }

    private void EnsureTextCanvasActive()
    {
        GameObject textCanvasObj = GameObject.Find("TextCanvas");
        if (textCanvasObj == null) textCanvasObj = GameObject.Find("Textcanvas");
        if (textCanvasObj == null) textCanvasObj = GameObject.Find("Text Canvas");

        if (textCanvasObj != null)
        {
            if (!textCanvasObj.activeSelf)
                textCanvasObj.SetActive(true);

            Canvas c = textCanvasObj.GetComponent<Canvas>();
            if (c != null && !c.enabled)
                c.enabled = true;

            CanvasGroup cg = textCanvasObj.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.blocksRaycasts = true;
            }
        }
    }

    private void InitializeClueDatabase()
    {
        clueDatabase.Clear();
        clueLookup.Clear();

        if (activeCaseDefinition != null)
        {
            if (runtimeAdapter == null)
                runtimeAdapter = new InvestigationRuntimeAdapter();

            if (!runtimeAdapter.IsInitialized)
                runtimeAdapter.Initialize(activeCaseDefinition);

            if (runtimeAdapter.IsInitialized)
            {
                DetectiveCaseBridge.PopulateClueDatabase(
                    runtimeAdapter,
                    clueDatabase,
                    clueLookup,
                    LoadSpriteSecure);
                EnsureReactionTrigger().Initialize(this, activeCaseDefinition, correctAudioSource);
                return;
            }
        }

        clueDatabase.Add(new ClueData
        {
            id = "EldestSonPhoto",
            displayName = "Eldest Son - Vikram Rajappan",
            shortDescription = "The firstborn son. He was deep in debt and stood to inherit the family mansion.",
            detailedTranscript = "Vikram admits to breaking into the safe to find the will. He wanted to make sure he wasn't being disinherited in favor of his younger brother, but he claims he did not poison his father.",
            discoveryLocation = "Mansion Living Room",
            detectiveNotes = "Greedy, panicked, and broke — but did he have the stomach for cold-blooded poisoning?",
            clueTag = "Suspect",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("eldest_son"),
            isSuspect = true
        });

        clueDatabase.Add(new ClueData
        {
            id = "YoungestSonPhoto",
            displayName = "Youngest Son - Akhil Rajappan",
            shortDescription = "The youngest child. Known for reckless behavior and heavy gambling.",
            detailedTranscript = "Akhil was desperate for money to clear gambling debts. He recently discovered the secret adoption letter, realizing he had no birthright to the estate. When his father threatened to cut him off, Akhil poisoned his father to get the inheritance immediately.",
            discoveryLocation = "Estate Porch / Grounds",
            detectiveNotes = "Reckless, cornered by debt sharks, and harboring bitter resentment. He had everything to lose.",
            clueTag = "Suspect",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("youngest_son"),
            isSuspect = true
        });

        clueDatabase.Add(new ClueData
        {
            id = "ManagerPhoto",
            displayName = "Estate Manager - Mr. Pillai",
            shortDescription = "The long-time business manager of Rajappan's rubber estate.",
            detailedTranscript = "Mr. Pillai was accused of transferring land registry rights. He claims it was a bookkeeping error and that he was framing no one, but he remains a key suspect for fraud.",
            discoveryLocation = "Estate Plantation Office",
            detectiveNotes = "Quiet, meticulous, and sitting on forged deed ledgers. Motive for silencing his boss is glaring.",
            clueTag = "Suspect",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("manager"),
            isSuspect = true
        });

        clueDatabase.Add(new ClueData
        {
            id = "MaidPhoto",
            displayName = "House Maid - Sreeja",
            shortDescription = "The personal maid who served the poisoned tea.",
            detailedTranscript = "Sreeja prepared the nightly tea as usual. She claims the kitchen was left unattended, leaving an opportunity for anyone to add the poison.",
            discoveryLocation = "Mansion Kitchen",
            detectiveNotes = "Terrified of speaking out. Someone bought her silence or manipulated her routine.",
            clueTag = "Suspect",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("maid"),
            isSuspect = true
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_C-1",
            displayName = "Newspaper Clippings About Shop",
            shortDescription = "Newspaper clippings about his shop.",
            detailedTranscript = "Local Malayalam daily clippings from three years ago featuring photographs of Vikram cutting the ribbon at his newly launched wholesale cloth shop in town.",
            discoveryLocation = "Vikram's Room - Desk",
            detectiveNotes = "He started with big ambitions and his father's blessing. But retail in town has been dying a slow death.",
            clueTag = "B_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_UC-1",
            displayName = "Workers' Salary Documents",
            shortDescription = "Useless - Salary documents of his workers.",
            detailedTranscript = "Standard wage logs and signed disbursement slips for sales clerks and assistants at Vikram's shop dating between January and March.",
            discoveryLocation = "Vikram's Room - File Box",
            detectiveNotes = "Routine wage documents. Nothing here connects to the homicide.",
            clueTag = "B_UC",
            isUseless = true,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_UC-2",
            displayName = "Workers' Phone Directory",
            shortDescription = "Useless - A paper containing the phone numbers of his workers.",
            detailedTranscript = "A single lined notepad sheet containing mobile and home telephone numbers of shop workers. Several numbers are crossed out.",
            discoveryLocation = "Vikram's Room - Nightstand",
            detectiveNotes = "Employee contact list. An investigative dead end.",
            clueTag = "B_UC",
            isUseless = true,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_UC-3",
            displayName = "Cinema Ticket Stub",
            shortDescription = "Useless - A movie ticket.",
            detailedTranscript = "A faded balcony cinema ticket stub for an evening film screening in Ernakulam from six months ago. Stained with tea.",
            discoveryLocation = "Vikram's Room - Jacket Pocket",
            detectiveNotes = "An old movie ticket. Completely irrelevant to the crime.",
            clueTag = "B_UC",
            isUseless = true,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_UC-4",
            displayName = "Childhood Siblings Photo",
            shortDescription = "Useless - A childhood photograph of the three siblings.",
            detailedTranscript = "A faded color photograph of young Vikram, his sister, and young Akhil standing smiling beside the estate mango tree.",
            discoveryLocation = "Vikram's Room - Bookshelf",
            detectiveNotes = "Before greed and jealousy tore the family apart. Sentimental, but not investigative evidence.",
            clueTag = "B_UC",
            isUseless = true,
            isMainClue = false,
            artwork = LoadSpriteSecure("photo_evidence"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_C-2",
            displayName = "College Money Request Letter",
            shortDescription = "A letter to his father from his college days asking for money.",
            detailedTranscript = "A desperate handwritten letter from Vikram's university days pleading with his father to wire money to settle accumulated hostel debts and cafeteria dues.",
            discoveryLocation = "Vikram's Room - Study Trunk",
            detectiveNotes = "Vikram has been dependent on bailouts from his father his entire life. The habit never died.",
            clueTag = "B_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_C-3",
            displayName = "Father's Financial Refusal Diary",
            shortDescription = "A diary entry describing how his father refused to give him any financial support.",
            detailedTranscript = "Entry dated four months before the murder: 'Father threw my balance sheets in my face. Told me he won't give a single paisa to bail out my failing business. He looked at me with pure disgust.'",
            discoveryLocation = "Vikram's Room - Locked Diary",
            detectiveNotes = "The humiliation was deeply personal. Vikram harbored deep bitterness against Rajappan.",
            clueTag = "B_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("diary"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_C-4",
            displayName = "Resentment Over ₹1 Lakh Diary",
            shortDescription = "A diary entry expressing his resentment after his father gave the younger son ₹1 lakh to start a business.",
            detailedTranscript = "Diary entry: 'He calls me a failure, but gave Akhil ₹1 Lakh in cash with no questions asked! The younger son gets worshipped while I am treated like an outsider.'",
            discoveryLocation = "Vikram's Room - Hidden Leather Journal",
            detectiveNotes = "Fierce sibling rivalry. Vikram watched his father lavish cash onto Akhil while denying him a lifeline.",
            clueTag = "B_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("diary"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_C-5",
            displayName = "Wife's Divorce Papers",
            shortDescription = "Divorce papers from his wife.",
            detailedTranscript = "Court petition for divorce served by Vikram's estranged wife, citing his extreme financial instability, unpaid debts, and volatile temper.",
            discoveryLocation = "Vikram's Room - Wardrobe Top",
            detectiveNotes = "His personal life was disintegrating alongside his business. He was cornered from all sides.",
            clueTag = "B_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("will_draft"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_C-6",
            displayName = "Family Portrait With Wife & Child",
            shortDescription = "A family photograph of him, his wife, and their child.",
            detailedTranscript = "A framed studio portrait of Vikram, his wife, and their toddler before the marriage fell apart. The glass has a crack across Vikram's face.",
            discoveryLocation = "Vikram's Room - Dresser Drawer",
            detectiveNotes = "A reminder of what he lost when his debts overwhelmed him.",
            clueTag = "B_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("photo_evidence"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_MC-1",
            displayName = "Younger Son's Adoption Papers",
            shortDescription = "Important - Adoption papers of the younger son, kept safely in his father's locker.",
            detailedTranscript = "Official adoption deed confirming that Akhil is not Rajappan's biological son, kept locked in Rajappan's private wall safe.",
            discoveryLocation = "Master Study - Wall Safe / Father's Locker",
            detectiveNotes = "CRITICAL PROOF: Akhil has no legal bloodline claim to the estate. If revealed, he gets nothing.",
            clueTag = "B_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_MC-2",
            displayName = "Diary of Hatred For Brother",
            shortDescription = "Important - A diary entry stating how he hated his younger brother.",
            detailedTranscript = "Handwritten diary page: 'I despise him. Akhil struts through this house as if it belongs to him. I will make sure he is left with nothing when father dies.'",
            discoveryLocation = "Vikram's Room - Floorboard Cache",
            detectiveNotes = "Vikram's hatred wasn't just jealousy — it was a plan to eliminate his brother from the inheritance.",
            clueTag = "B_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("diary"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_MC-3",
            displayName = "Biological Father Photograph",
            shortDescription = "Important - A photograph of his father and his close friend, revealing that the friend is the biological father of the younger son.",
            detailedTranscript = "An old photograph showing Rajappan and his close friend holding infant Akhil, with an inscription linking the friend as the true biological father.",
            discoveryLocation = "Master Study - Secret Desk Compartment",
            detectiveNotes = "The family secret exposed: Akhil's real father was Rajappan's close business associate.",
            clueTag = "B_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("photo_evidence"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_MC-4",
            displayName = "Shop Bankruptcy Notice",
            shortDescription = "Important - A notice showing that his shop had gone bankrupt.",
            detailedTranscript = "Official insolvency and bank attachment notice declaring Vikram's shop bankrupt, demanding immediate repayment of ₹45 Lakhs.",
            discoveryLocation = "Vikram's Room - Leather Bag",
            detectiveNotes = "Total bankruptcy! Vikram was desperate for inheritance money immediately to avoid prison.",
            clueTag = "B_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("land_record"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "B_MC-5",
            displayName = "Torn Lawyer's Inheritance Letter",
            shortDescription = "Important - A letter from the family lawyer regarding the inheritance, stating that the eldest son and his sister would receive 50% of the property, while the younger son would receive the remaining 50%. The section mentioning this distribution has been torn.",
            detailedTranscript = "Letter from the family advocate detailing a 50-50 division between the eldest son/sister and the younger son. The partition clause has been torn off intentionally.",
            discoveryLocation = "Master Study - Safe Wastepaper",
            detectiveNotes = "Someone deliberately tore the inheritance distribution terms to manipulate or conceal the division!",
            clueTag = "B_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("will_draft"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_UC-1",
            displayName = "Mill Financial Accounting Paper",
            shortDescription = "Useless - An accounting paper containing the mill's financial records.",
            detailedTranscript = "Standard operational ledger records of the rubber mill's daily production expenses, raw latex intake, and machinery upkeep.",
            discoveryLocation = "Mill Office - Desk Drawer",
            detectiveNotes = "Routine factory operation numbers. Not connected to the murder.",
            clueTag = "MM_UC",
            isUseless = true,
            isMainClue = false,
            artwork = LoadSpriteSecure("registry_log"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_UC-2",
            displayName = "Water Shortage Complaint Letter",
            shortDescription = "Useless - A letter addressed to the Village Officer regarding the water shortage affecting the mill.",
            detailedTranscript = "Official petition from Pillai to the Village Officer requesting canal irrigation water supply for the rubber mill processing units.",
            discoveryLocation = "Mill Office - Mail Tray",
            detectiveNotes = "Standard municipal water grievance. Harmless and ordinary.",
            clueTag = "MM_UC",
            isUseless = true,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_UC-3",
            displayName = "Wife's Grocery List",
            shortDescription = "Useless - A grocery list written by his wife.",
            detailedTranscript = "A domestic shopping memo: mustard seeds, parboiled rice, coconut oil, turmeric, and dried chilies scribbled in Malayalam.",
            discoveryLocation = "Manager's Quarters - Kitchen Table",
            detectiveNotes = "Household grocery shopping list. Completely irrelevant.",
            clueTag = "MM_UC",
            isUseless = true,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_UC-4",
            displayName = "Son's Failed School Report",
            shortDescription = "Useless - His son's report card showing that he failed in three subjects.",
            detailedTranscript = "Tenth grade term report card showing failed marks in Mathematics, Science, and Social Studies with the headmaster's stamp.",
            discoveryLocation = "Manager's Quarters - Bookshelf",
            detectiveNotes = "A child's poor examination marks. No bearing on the crime.",
            clueTag = "MM_UC",
            isUseless = true,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_C-1",
            displayName = "Father's Old Emotional Letter",
            shortDescription = "An old emotional letter written by his father.",
            detailedTranscript = "A tearful letter from Pillai's deceased father describing how their family land was lost to predatory village merchants and deceit.",
            discoveryLocation = "Manager's Quarters - Wooden Box",
            detectiveNotes = "Generational trauma. Pillai grew up watching his family ruined by wealthy landowners.",
            clueTag = "MM_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_C-2",
            displayName = "Mother's Cancer Medical Report",
            shortDescription = "A medical report stating that his mother has cancer.",
            detailedTranscript = "Hospital oncology diagnostic summary confirming that Pillai's mother has stage-3 carcinoma requiring immediate, expensive chemotherapy.",
            discoveryLocation = "Manager's Quarters - Bedside",
            detectiveNotes = "Pillai is under immense financial pressure to pay for his mother's cancer treatment.",
            clueTag = "MM_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_C-3",
            displayName = "Father's Land Exploitation Diary",
            shortDescription = "A diary entry from his father's room describing how he exploited the innocent villagers to seize their land and houses.",
            detailedTranscript = "Diary entry documenting how Rajappan and his partner coerced and exploited vulnerable villagers to seize their ancestral properties and homes.",
            discoveryLocation = "Mill Office - Secret Compartment",
            detectiveNotes = "Proof of Rajappan's ruthless land grabs that ruined the village.",
            clueTag = "MM_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("diary"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_C-4",
            displayName = "Ancestral Land Photograph",
            shortDescription = "An old photograph of the land where his house currently stands.",
            detailedTranscript = "An old photograph showing the fertile rubber plantation land before Rajappan took ownership, when Pillai's family owned it.",
            discoveryLocation = "Manager's Quarters - Framed on Wall",
            detectiveNotes = "Pillai lived on the very soil stolen from his family by the victim.",
            clueTag = "MM_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("photo_evidence"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_C-5",
            displayName = "Pillai Family Photograph",
            shortDescription = "A family photograph of him with his father and mother.",
            detailedTranscript = "A sepia family photograph of young Pillai with his parents outside their old homestead before their eviction.",
            discoveryLocation = "Manager's Quarters - Prayer Shelf",
            detectiveNotes = "A constant reminder of what his family had before Rajappan stripped them bare.",
            clueTag = "MM_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("photo_evidence"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_C-6",
            displayName = "Written Account of Vengeance",
            shortDescription = "A written account explaining how he came to the village seeking revenge for what happened to his family.",
            detailedTranscript = "Handwritten manifesto: 'I took this manager position with one purpose: to uncover the truth and take back what was stolen from my family by any means necessary.'",
            discoveryLocation = "Manager's Quarters - Floorboard",
            detectiveNotes = "Pillai came to the estate seeking retribution. Motive for revenge is undeniable.",
            clueTag = "MM_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_MC-1",
            displayName = "Hidden Knife & Poison Bottle",
            shortDescription = "Important - A knife and a bottle of poison hidden inside his bag.",
            detailedTranscript = "A sharp rubber tapping knife and an unmarked glass bottle of agricultural poison hidden inside Pillai's travel bag.",
            discoveryLocation = "Manager's Quarters - Travel Bag Under Bed",
            detectiveNotes = "Pillai was prepared to kill! But forensic reports confirm Rajappan was killed with Potassium Cyanide.",
            clueTag = "MM_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("poison_vial"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_MC-2",
            displayName = "Land Fraud News Clipping",
            shortDescription = "Important - A newspaper clipping about a major land fraud, hidden under his bed.",
            detailedTranscript = "An old news clipping exposing a multi-acre plantation registry forgery involving Rajappan and a corrupt registrar.",
            discoveryLocation = "Manager's Quarters - Under Bed",
            detectiveNotes = "Evidence of Rajappan's illegal land acquisitions, which Pillai was using as leverage.",
            clueTag = "MM_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("land_record"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_MC-3",
            displayName = "Father's Heartbreaking Suicide Note",
            shortDescription = "Important - A suicide note written by his father, stating how they lost everything after trusting the deceased man and his friend.",
            detailedTranscript = "The tragic suicide note from Pillai's father: 'Rajappan and his partner took everything from us through forged signatures. Live to seek justice.'",
            discoveryLocation = "Manager's Quarters - Metal Amulet",
            detectiveNotes = "The ultimate motive: Pillai's father died by suicide because of Rajappan's betrayal.",
            clueTag = "MM_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_MC-4",
            displayName = "Research Journal on Conspirators",
            shortDescription = "Important - A journal entry documenting his research on the two men who destroyed the village, mentioning that one of them had a son.",
            detailedTranscript = "Investigative notes tracking Rajappan and his partner, noting that the partner fathered a son who was secretly taken in by Rajappan.",
            discoveryLocation = "Mill Office - Iron Box",
            detectiveNotes = "Pillai figured out that Akhil was the son of Rajappan's co-conspirator!",
            clueTag = "MM_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("registry_log"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "MM_MC-5",
            displayName = "Red-Crossed Victim Note",
            shortDescription = "Important - A note in which the deceased man's name is crossed out in red ink.",
            detailedTranscript = "A hit list note where Mr. Rajappan's name has been violently struck through with thick red ink.",
            discoveryLocation = "Mill Office - Under Desk Mat",
            detectiveNotes = "He marked Rajappan for death! Clear murderous intent, making him a prime suspect.",
            clueTag = "MM_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_UC-1",
            displayName = "Grocery Shopping List",
            shortDescription = "Useless - A grocery shopping list containing the food items she recently bought.",
            detailedTranscript = "A kitchen shopping list of spices, vegetables, and milk bought from the village store for yesterday's meals.",
            discoveryLocation = "Kitchen - Counter",
            detectiveNotes = "Ordinary kitchen errand list. Completely useless.",
            clueTag = "M_UC",
            isUseless = true,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_UC-2",
            displayName = "Favorite Actor Poster",
            shortDescription = "Useless - A poster of her favourite actor displayed in her room.",
            detailedTranscript = "A magazine pin-up of a popular Malayalam movie actor pinned to her bedroom wall with a dried flower.",
            discoveryLocation = "Maid's Room - Wall",
            detectiveNotes = "Personal fan idolization. No relation to the murder.",
            clueTag = "M_UC",
            isUseless = true,
            isMainClue = false,
            artwork = LoadSpriteSecure("photo_evidence"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_C-1",
            displayName = "Her Jewellery Collection",
            shortDescription = "Her jewellery collection.",
            detailedTranscript = "A velvet pouch containing gold bangles and earrings worth far more than a domestic maid's monthly wage.",
            discoveryLocation = "Maid's Room - Bottom of Wardrobe",
            detectiveNotes = "Suspiciously expensive gold jewelry for an estate maid. Where did she get this wealth?",
            clueTag = "M_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("bribe_envelope"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_C-2",
            displayName = "Sleeping Pills Overdose Paper",
            shortDescription = "A crumpled paper in the bin containing information about sleeping pills/medicine overdose.",
            detailedTranscript = "A crumpled pharmacist leaflet detailing dosage and toxic effects of sedative sleeping pills with annotated margins.",
            discoveryLocation = "Kitchen - Dustbin",
            detectiveNotes = "Someone was researching drug dosages and sleeping pill knockouts.",
            clueTag = "M_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_UC-3",
            displayName = "Personal Medical Records",
            shortDescription = "Useless - Her personal medical records.",
            detailedTranscript = "Medical records from a clinic checkup for seasonal fatigue and minor joint pain.",
            discoveryLocation = "Maid's Room - Drawer",
            detectiveNotes = "Routine healthcare checkup. Harmless.",
            clueTag = "M_UC",
            isUseless = true,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_C-3",
            displayName = "Family Photo Without Sreeja",
            shortDescription = "A current family photograph showing her family without her.",
            detailedTranscript = "A recent family photo showing her mother and siblings gathered together, with Sreeja missing.",
            discoveryLocation = "Maid's Room - Prayer Book",
            detectiveNotes = "Family estrangement. Sreeja left home to work in this house for a hidden reason.",
            clueTag = "M_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("photo_evidence"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_C-4",
            displayName = "Father's 1970s Old Photograph",
            shortDescription = "An old photograph of her father from the 1970s.",
            detailedTranscript = "A vintage photograph of Sreeja's late father looking proud in the 1970s before his financial ruin.",
            discoveryLocation = "Maid's Room - Dressing Mirror",
            detectiveNotes = "Her father had status and wealth before someone stripped it away.",
            clueTag = "M_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("photo_evidence"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_C-5",
            displayName = "College Days Love Letter",
            shortDescription = "A love letter written to her during her college days, mentioning her occupation at that time.",
            detailedTranscript = "An old love letter mentioning that Sreeja worked as a pharmacy dispensary assistant in her youth.",
            discoveryLocation = "Maid's Room - Locked Box",
            detectiveNotes = "She had pharmaceutical training! She understands chemicals, drugs, and poisons.",
            clueTag = "M_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_C-6",
            displayName = "Anonymous Letter to Mother",
            shortDescription = "An anonymous letter addressed to her mother.",
            detailedTranscript = "A threatening anonymous letter warning her mother to stay silent about her father's missing share.",
            discoveryLocation = "Maid's Room - Mattress Lining",
            detectiveNotes = "Her mother was intimidated into silence. Sreeja came here to discover the blackmailer.",
            clueTag = "M_C",
            isUseless = false,
            isMainClue = false,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_UC-4",
            displayName = "Household Medicine Book",
            shortDescription = "Useless - A medicine book containing information about medicines.",
            detailedTranscript = "A common home remedies book covering basic fever, headache, and digestion treatments.",
            discoveryLocation = "Kitchen - Cooking Shelf",
            detectiveNotes = "Standard home remedies guidebook. Not evidence of foul play.",
            clueTag = "M_UC",
            isUseless = true,
            isMainClue = false,
            artwork = LoadSpriteSecure("diary"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_MC-1",
            displayName = "Mother's Signed Letter",
            shortDescription = "Important - A letter written by her mother with her mother's name on it.",
            detailedTranscript = "A letter from Sreeja's mother: 'The gold belongs to our family. Rajappan cheated your father after the robbery. Find the registry proof in his bedroom.'",
            discoveryLocation = "Maid's Room - Hidden Behind Calendar",
            detectiveNotes = "Sreeja's father was Rajappan's partner in crime, and Rajappan cheated him out of his share!",
            clueTag = "M_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_MC-2",
            displayName = "Mother's Letter on Father's Love",
            shortDescription = "Important - A letter from her mother describing the father's love.",
            detailedTranscript = "A poignant letter recounting how her father tried to protect them before being silenced by the men he trusted.",
            discoveryLocation = "Maid's Room - Pillow Lining",
            detectiveNotes = "Her father was betrayed and framed by Rajappan and his circle.",
            clueTag = "M_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_MC-3",
            displayName = "Newspaper Cut: 200g Gold Heist",
            shortDescription = "Important - A newspaper cutting about 200 grams of gold, mentioning her father and his close friend.",
            detailedTranscript = "An old news report from 1982 detailing 200 grams of stolen gold, naming Sreeja's father and a close associate as prime suspects.",
            discoveryLocation = "Maid's Room - Wooden Trunk",
            detectiveNotes = "The foundation of Rajappan's fortune was built on this stolen gold heist!",
            clueTag = "M_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("land_record"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_MC-4",
            displayName = "Family Photo Without Father",
            shortDescription = "Important - A family photograph showing the family without her father.",
            detailedTranscript = "A family portrait from which the father's figure was deliberately cut out after his arrest and scandal.",
            discoveryLocation = "Maid's Room - Album",
            detectiveNotes = "The family erased the father out of shame after Rajappan framed him.",
            clueTag = "M_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("photo_evidence"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "M_MC-5",
            displayName = "Mother's Diary on Close Friend",
            shortDescription = "Important - A diary entry about her mother stating that the father had a close friend during that period.",
            detailedTranscript = "Diary entry stating that Sreeja's father trusted Rajappan above everyone else, unaware that Rajappan was scheming to take everything.",
            discoveryLocation = "Maid's Room - Under Prayer Lamp",
            detectiveNotes = "The complete betrayal revealed: Rajappan took the gold, the land, and left Sreeja's family destroyed.",
            clueTag = "M_MC",
            isUseless = false,
            isMainClue = true,
            artwork = LoadSpriteSecure("diary"),
            isSuspect = false
        });

        foreach (var clue in clueDatabase)
        {
            clueLookup[clue.id] = clue;
        }
    }

    public bool IsConnectionCorrectForActiveBoard(string cardA, string cardB, int boardIndex)
    {
        if (runtimeAdapter != null && runtimeAdapter.IsInitialized)
        {
            return runtimeAdapter.IsConnectionValidForBoard(cardA, cardB, boardIndex);
        }

        string c1 = cardA;
        string c2 = cardB;

        if (boardIndex == 0) // Vikram's Board (Eldest Son)
        {
            if ((c1.StartsWith("B_MC") && c2 == "EldestSonPhoto") || (c2.StartsWith("B_MC") && c1 == "EldestSonPhoto")) return true;
        }
        else if (boardIndex == 1) // Sreeja's Board (Maid)
        {
            if ((c1.StartsWith("M_MC") && c2 == "MaidPhoto") || (c2.StartsWith("M_MC") && c1 == "MaidPhoto")) return true;
        }
        else if (boardIndex == 2) // Mr. Pillai's Board (Manager)
        {
            if ((c1.StartsWith("MM_MC") && c2 == "ManagerPhoto") || (c2.StartsWith("MM_MC") && c1 == "ManagerPhoto")) return true;
        }
        else if (boardIndex == 3) // Akhil's Board (Youngest Son) - unlockable 4th board
        {
            if ((c1.StartsWith("Y_MC") && c2 == "YoungestSonPhoto") || (c2.StartsWith("Y_MC") && c1 == "YoungestSonPhoto")) return true;
        }

        return false;
    }

    public ConnectionOutcomeType ClassifyConnectionOutcome(string cardA, string cardB, int boardIndex)
    {
        if (IsConnectionCorrectForActiveBoard(cardA, cardB, boardIndex))
            return ConnectionOutcomeType.Correct;

        if (IsCardUseless(cardA) || IsCardUseless(cardB))
            return ConnectionOutcomeType.Useless;

        return ConnectionOutcomeType.Wrong;
    }

    private bool IsCardUseless(string cardId)
    {
        if (string.IsNullOrEmpty(cardId)) return false;
        if (runtimeAdapter != null && runtimeAdapter.IsInitialized &&
            runtimeAdapter.TryGetClue(cardId, out ClueDefinitionSO clueDef))
        {
            return clueDef.isUseless || clueDef.category == ClueCategory.Useless;
        }
        if (clueLookup != null && clueLookup.TryGetValue(cardId, out ClueData data))
        {
            return data.isUseless;
        }
        return false;
    }

    public void CheckAndPlayConnectionAudio(string cardA, string cardB)
    {
        if (correctAudioSource == null || wrongAudioSource == null)
        {
            GameObject correctObj = GameObject.Find("CorrectAudio");
            if (correctObj != null) correctAudioSource = correctObj.GetComponent<AudioSource>();
            
            GameObject wrongObj = GameObject.Find("WrongAudio");
            if (wrongObj != null) wrongAudioSource = wrongObj.GetComponent<AudioSource>();
        }

        ConnectionOutcomeType outcome = ClassifyConnectionOutcome(cardA, cardB, activeBoardIndex);
        bool isCorrect = outcome == ConnectionOutcomeType.Correct;
        InvestigationAudioSettingsSO cfg = audioSettings != null ? audioSettings : InvestigationAudioSettingsService.ActiveSettings;

        if (cfg != null)
        {
            AudioSource targetSource = isCorrect
                ? (correctAudioSource != null ? correctAudioSource : wrongAudioSource)
                : (wrongAudioSource != null ? wrongAudioSource : correctAudioSource);
            AudioClip legacyClip = targetSource != null ? targetSource.clip : null;
            ResolvedAudioPlayback resolved = InvestigationAudioSettingsService.ResolveConnectionAudio(cfg, outcome, legacyClip);
            if (resolved.shouldPlay && targetSource != null && resolved.clip != null)
            {
                targetSource.PlayOneShot(resolved.clip, resolved.volume);
            }
        }
        else
        {
            if (isCorrect)
            {
                if (correctAudioSource != null) correctAudioSource.Play();
                else Debug.LogWarning("[DetectiveGameManager] CorrectAudio Source not found in hierarchy.");
            }
            else
            {
                if (wrongAudioSource != null) wrongAudioSource.Play();
                else Debug.LogWarning("[DetectiveGameManager] WrongAudio Source not found in hierarchy.");
            }
        }

        if (isCorrect)
        {
            DeductionRuleSO matchedRule = FindMatchingDeductionRule(cardA, cardB, activeBoardIndex);
            bool isNewDeduction = matchedRule != null && matchedRule.deductionId == lastEvaluatedNewDeductionId;
            lastEvaluatedNewDeductionId = "";
            EnsureReactionTrigger().NotifyConnectionAttempt(
                isCorrect: true,
                cardA: cardA,
                cardB: cardB,
                boardIndex: activeBoardIndex,
                suspectId: GetActiveSuspectId(),
                completedDeduction: matchedRule,
                isNewlyCompletedDeduction: isNewDeduction,
                solvedDeductions: solvedDeductions);
        }
        else
        {
            lastEvaluatedNewDeductionId = "";
            EnsureReactionTrigger().NotifyConnectionAttempt(
                isCorrect: false,
                cardA: cardA,
                cardB: cardB,
                boardIndex: activeBoardIndex,
                suspectId: GetActiveSuspectId(),
                solvedDeductions: solvedDeductions);
        }
    }

    private DeductionRuleSO FindMatchingDeductionRule(string cardA, string cardB, int boardIndex)
    {
        if (runtimeAdapter == null || !runtimeAdapter.IsInitialized) return null;
        var rules = runtimeAdapter.GetDeductionRules();
        for (int i = 0; i < rules.Count; i++)
        {
            var r = rules[i];
            if (r == null || r.boardIndex != boardIndex) continue;
            if ((r.clueAId == cardA && r.clueBId == cardB) || (r.clueAId == cardB && r.clueBId == cardA))
                return r;
        }
        return null;
    }

    private void SetupBoardElements()
    {
        // Find the UI Canvas (HUDCanvas or root Canvas)
        GameObject boardCanvasObj = GetBoardObject();
        GameObject suspectBoardObj = GameObject.Find("SuspectBoard");
        GameObject hudCanvasObj = GameObject.Find("HUDCanvas");

        // 1. Deactivate 3D Model SuspectBoard — Pure UI implementation!
        if (suspectBoardObj != null)
        {
            MeshRenderer mr = suspectBoardObj.GetComponent<MeshRenderer>();
            if (mr != null) mr.enabled = false;
            Collider col = suspectBoardObj.GetComponent<Collider>();
            if (col != null) col.enabled = false;
        }

        // 2. Configure HUDCanvas as ScreenSpaceOverlay with proper reference resolution
        if (hudCanvasObj != null)
        {
            hudCanvas = hudCanvasObj;
            Canvas hCanvas = hudCanvasObj.GetComponent<Canvas>();
            if (hCanvas != null)
            {
                hCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            CanvasScaler hScaler = hudCanvasObj.GetComponent<CanvasScaler>();
            if (hScaler != null)
            {
                hScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                hScaler.referenceResolution = new Vector2(1280f, 720f);
                hScaler.matchWidthOrHeight = 0.5f;
            }

            // Dark detective desk backdrop behind the corkboard
            Transform deskTr = hudCanvasObj.transform.Find("CaseDeskBackground");
            GameObject deskObj = deskTr != null ? deskTr.gameObject : new GameObject("CaseDeskBackground");
            deskObj.transform.SetParent(hudCanvasObj.transform, false);
            deskObj.transform.SetAsFirstSibling();
            RectTransform deskRt = deskObj.GetComponent<RectTransform>();
            if (deskRt == null) deskRt = deskObj.AddComponent<RectTransform>();
            deskRt.anchorMin = Vector2.zero;
            deskRt.anchorMax = Vector2.one;
            deskRt.offsetMin = Vector2.zero;
            deskRt.offsetMax = Vector2.zero;
            Image deskImg = deskObj.GetComponent<Image>();
            if (deskImg == null) deskImg = deskObj.AddComponent<Image>();
            deskImg.color = new Color(0.09f, 0.07f, 0.05f, 1f);
            deskImg.raycastTarget = false;
        }

        // 3. Configure boardCanvasObj as the UI Corkboard Panel inside HUDCanvas
        if (boardCanvasObj != null && hudCanvasObj != null)
        {
            if (boardCanvasObj.transform.parent != hudCanvasObj.transform)
            {
                boardCanvasObj.transform.SetParent(hudCanvasObj.transform, false);
            }
            boardCanvasObj.transform.SetSiblingIndex(1); // Above desk background, beneath HUD widgets

            Canvas bCanvas = boardCanvasObj.GetComponent<Canvas>();
            if (bCanvas != null)
            {
                bCanvas.enabled = false;
            }
            CanvasScaler scaler = boardCanvasObj.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.enabled = false;
            }

            RectTransform bRect = boardCanvasObj.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(0.5f, 0.5f);
            bRect.anchorMax = new Vector2(0.5f, 0.5f);
            bRect.pivot = new Vector2(0.5f, 0.5f);
            bRect.anchoredPosition = Vector2.zero;
            bRect.sizeDelta = new Vector2(900f, 500f);
            bRect.localScale = new Vector3(1.2837f, 1.2837f, 1.2837f);
            bRect.localRotation = Quaternion.identity;

            Image boardImg = boardCanvasObj.GetComponent<Image>();
            if (boardImg != null)
            {
                if (boardImg.sprite == null) boardImg.sprite = LoadSpriteSecure("board");
                boardImg.type = Image.Type.Simple;
                boardImg.color = Color.white;
                boardImg.raycastTarget = true;
            }

            // Remove any existing WoodFrameBorder completely
            Transform frameTr = boardCanvasObj.transform.Find("WoodFrameBorder");
            if (frameTr != null) DestroyImmediate(frameTr.gameObject);
            GameObject existingFrame = GameObject.Find("WoodFrameBorder");
            if (existingFrame != null) DestroyImmediate(existingFrame);

            // Clean up any glow highlights
            RemoveAllGlowHighlights();
        }

        // Remove legacy dummy placeholder clues from hierarchy
        string[] legacyDummyClues = { "Diary", "LandRecord", "PoisonVial", "Letter", "WillDraft", "TeaCup", "PhotoEvidence", "RegistryLog", "BribeEnvelope", "StainedApron" };
        foreach (string dummyName in legacyDummyClues)
        {
            GameObject dObj = GameObject.Find(dummyName);
            if (dObj != null)
            {
                // Never destroy the Physical Diary UI object under DiaryPanel
                if (dObj.name == "Diary" && dObj.transform.parent != null && dObj.transform.parent.name == "DiaryPanel")
                    continue;

                DestroyImmediate(dObj);
            }
        }

        string[] cardIds = { "MaidPhoto", "EldestSonPhoto", "ManagerPhoto", "YoungestSonPhoto" };
        string[] cardSprites = { "maid", "eldest_son", "manager", "youngest_son" };

        // Clean up duplicate suspect cards if any exist
        foreach (string id in cardIds)
        {
            List<GameObject> matchingCards = new List<GameObject>();
            if (boardCanvasObj != null)
            {
                foreach (Transform t in boardCanvasObj.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == id) matchingCards.Add(t.gameObject);
                }
            }
            if (matchingCards.Count > 1)
            {
                for (int m = 1; m < matchingCards.Count; m++)
                {
                    DestroyImmediate(matchingCards[m]);
                }
            }
        }

        // Attach scripts, sprites, and pushpins to suspect cards
        Sprite pushpinSprite = LoadSpriteSecure("pushpin");
        TMP_FontAsset font = FindObjectOfType<TextMeshProUGUI>()?.font;

        for (int i = 0; i < cardIds.Length; i++)
        {
            string id = cardIds[i];
            GameObject card = FindCardAnywhere(id);
            if (card == null && boardCanvasObj != null)
            {
                card = new GameObject(id);
                card.transform.SetParent(boardCanvasObj.transform, false);
                RectTransform rect = card.AddComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(140f, 175f);
                card.AddComponent<CanvasRenderer>();
                Image img = card.AddComponent<Image>();
                img.color = Color.white;
            }

            if (card != null)
            {
                if (boardCanvasObj != null && card.transform.parent != boardCanvasObj.transform)
                {
                    card.transform.SetParent(boardCanvasObj.transform, false);
                }

                if (card.GetComponent<DraggableItem>() == null)
                    card.AddComponent<DraggableItem>();

                RectTransform cRt = card.GetComponent<RectTransform>();
                if (cRt != null) cRt.sizeDelta = new Vector2(140f, 175f);

                UIOutline cardShadow = card.GetComponent<UIOutline>();
                if (cardShadow == null) cardShadow = card.AddComponent<UIOutline>();
                cardShadow.effectColor = new Color(0.08f, 0.05f, 0.02f, 0.5f);
                cardShadow.effectDistance = new Vector2(2f, -3f);

                Image img = card.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = LoadSpriteSecure(cardSprites[i]);
                    img.color = Color.white;
                    img.raycastTarget = true;
                }

                // Pushpin (26x26)
                if (card.transform.Find("Pin") == null)
                {
                    GameObject pinObj = new GameObject("Pin");
                    pinObj.transform.SetParent(card.transform, false);
                    RectTransform pinRect = pinObj.AddComponent<RectTransform>();
                    pinRect.anchorMin = new Vector2(0.5f, 1f);
                    pinRect.anchorMax = new Vector2(0.5f, 1f);
                    pinRect.pivot = new Vector2(0.5f, 0.5f);
                    pinRect.anchoredPosition = new Vector2(0f, -8f);
                    pinRect.sizeDelta = new Vector2(26f, 26f);

                    pinObj.AddComponent<CanvasRenderer>();
                    Image pinImg = pinObj.AddComponent<Image>();
                    pinImg.sprite = pushpinSprite;
                    pinImg.raycastTarget = true;

                    Pin pin = pinObj.AddComponent<Pin>();
                    pin.pinImage = pinImg;
                    pin.cardName = id;
                }
            }
        }

        // Parenting name labels
        ParentNameLabel("MaidPhoto", "MaidName", "MAID - SREEJA");
        ParentNameLabel("EldestSonPhoto", "EldestSonName", "ELDEST SON - VIKRAM");
        ParentNameLabel("YoungestSonPhoto", "YoungestSonName", "YOUNGEST SON - AKHIL");
        ParentNameLabel("ManagerPhoto", "ManagerName", "MANAGER - MR. PILLAI");

        // Sticky Notes
        string[] stickyNames = { "StickyNote1", "StickyNote2", "StickyNote3", "StickyNote4" };
        string[] stickyTexts = { "ADOPTED?", "LAND\nDISPUTE", "MOTIVE?", "REVENGE" };
        Vector2[] stickyPositions = { 
            new Vector2(-270f, 155f), 
            new Vector2(-90f, 160f), 
            new Vector2(90f, 155f), 
            new Vector2(270f, 155f) 
        };
        float[] stickyRotations = { 3f, -4f, 3f, -4f };

        for (int i = 0; i < 4; i++)
        {
            GameObject note = GameObject.Find(stickyNames[i]);
            if (note == null && boardCanvasObj != null)
            {
                CreateStickyNote(boardCanvasObj.transform, stickyNames[i], stickyTexts[i], stickyPositions[i], stickyRotations[i], font, pushpinSprite);
            }
            else if (note != null)
            {
                if (boardCanvasObj != null && note.transform.parent != boardCanvasObj.transform)
                {
                    note.transform.SetParent(boardCanvasObj.transform, false);
                }

                RectTransform nRt = note.GetComponent<RectTransform>();
                if (nRt != null)
                {
                    nRt.sizeDelta = new Vector2(125f, 85f);
                    nRt.anchoredPosition = stickyPositions[i];
                    nRt.localEulerAngles = new Vector3(0f, 0f, stickyRotations[i]);
                }

                if (note.GetComponent<DraggableItem>() == null)
                    note.AddComponent<DraggableItem>();

                UIOutline outline = note.GetComponent<UIOutline>();
                if (outline == null) outline = note.AddComponent<UIOutline>();
                outline.effectColor = new Color(0.3f, 0.3f, 0.1f, 0.4f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);

                Transform txtChild = note.transform.Find("Text");
                if (txtChild != null)
                {
                    TextMeshProUGUI tmp = txtChild.GetComponent<TextMeshProUGUI>();
                    if (tmp != null)
                    {
                        tmp.text = stickyTexts[i];
                        tmp.enableAutoSizing = true;
                        tmp.fontSizeMin = 8f;
                        tmp.fontSizeMax = 15f;
                        tmp.fontSize = 14f;
                        tmp.lineSpacing = -8f;
                        tmp.alignment = TextAlignmentOptions.Center;
                        tmp.textWrappingMode = TextWrappingModes.Normal;
                    }
                }

                Transform pinObj = note.transform.Find("Pin");
                if (pinObj != null)
                {
                    RectTransform pRt = pinObj.GetComponent<RectTransform>();
                    if (pRt != null)
                    {
                        pRt.sizeDelta = new Vector2(22f, 22f);
                        pRt.anchorMin = new Vector2(0.5f, 1f);
                        pRt.anchorMax = new Vector2(0.5f, 1f);
                        pRt.pivot = new Vector2(0.5f, 0.5f);
                        pRt.anchoredPosition = new Vector2(0f, -6f);
                    }
                    Image pinImg = pinObj.GetComponent<Image>();
                    if (pinImg != null)
                    {
                        pinImg.sprite = pushpinSprite;
                        pinImg.raycastTarget = true;
                    }
                    if (pinObj.GetComponent<Pin>() == null)
                    {
                        Pin pinScript = pinObj.gameObject.AddComponent<Pin>();
                        pinScript.pinImage = pinImg;
                    }
                }
            }
        }

        // Dynamically create or update Board Title
        GameObject titleObj = GameObject.Find("BoardTitle");
        if (titleObj == null && boardCanvasObj != null)
        {
            CreateBoardTitle(boardCanvasObj.transform, "CASE FILE: ARJUNAN'S MURDER", new Vector2(0f, 255f), font);
        }
        else if (titleObj != null && boardCanvasObj != null)
        {
            titleObj.transform.SetParent(boardCanvasObj.transform, false);
            RectTransform tr = titleObj.GetComponent<RectTransform>();
            tr.anchoredPosition = new Vector2(0f, 255f);
            tr.sizeDelta = new Vector2(560f, 34f);
        }

        // Suspect Switcher Navigation Panel
        // STRICTLY DO NOT CHANGE POSITION OR REPARENT: Keep it exactly where it is in the editor/scene!
        if (suspectSwitcherPanel != null)
        {
            switcherContainer = suspectSwitcherPanel;
        }
        else
        {
            switcherContainer = GameObject.Find("SuspectSwitchers");
            if (switcherContainer == null && hudCanvasObj != null)
            {
                Transform t = hudCanvasObj.transform.Find("SuspectSwitchers");
                if (t != null) switcherContainer = t.gameObject;
            }
        }

        // Only create a fallback panel if none exists anywhere in the scene
        if (switcherContainer == null)
        {
            Transform switcherParent = hudCanvasObj != null ? hudCanvasObj.transform : null;
            if (switcherParent == null && boardCanvasObj != null) switcherParent = boardCanvasObj.transform.parent;
            switcherContainer = new GameObject("SuspectSwitchers");
            switcherContainer.transform.SetParent(switcherParent, false);
            RectTransform switcherRect = switcherContainer.AddComponent<RectTransform>();
            switcherRect.anchorMin = new Vector2(0f, 0f);
            switcherRect.anchorMax = new Vector2(0f, 0f);
            switcherRect.pivot = new Vector2(0f, 0f);
            switcherRect.anchoredPosition = new Vector2(24f, 208.07f); 
            switcherRect.sizeDelta = new Vector2(96f, 336.5f);
            switcherRect.localScale = Vector3.one;

            Image switcherBg = switcherContainer.AddComponent<Image>();
            switcherBg.color = new Color(0.12f, 0.09f, 0.06f, 0.96f);
            
            UIOutline switcherOutline = switcherContainer.AddComponent<UIOutline>();
            switcherOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.7f);
            switcherOutline.effectDistance = new Vector2(1.5f, 1.5f);

            CanvasGroup switcherCG = switcherContainer.AddComponent<CanvasGroup>();
            switcherCG.alpha = 1f;
            switcherCG.blocksRaycasts = true;

            VerticalLayoutGroup switcherLayout = switcherContainer.AddComponent<VerticalLayoutGroup>();
            switcherLayout.spacing = 5f;
            switcherLayout.childAlignment = TextAnchor.UpperCenter;
            switcherLayout.childControlWidth = false;
            switcherLayout.childControlHeight = false;
            switcherLayout.childForceExpandWidth = false;
            switcherLayout.childForceExpandHeight = false;
            switcherLayout.padding = new RectOffset(4, 4, 6, 6);
        }

        // Wire Close Button: Use inspector-assigned button, or find existing button inside switcherContainer
        if (switcherCloseBtn == null && switcherContainer != null)
        {
            Transform cbTr = switcherContainer.transform.Find("CloseSwitcherBtn");
            if (cbTr == null) cbTr = switcherContainer.transform.Find("HeaderRow/CloseSwitcherBtn");
            if (cbTr == null) cbTr = switcherContainer.transform.Find("CloseBtn");
            if (cbTr != null) switcherCloseBtn = cbTr.GetComponent<Button>();
        }

        if (switcherCloseBtn != null)
        {
            switcherCloseBtn.onClick.RemoveAllListeners();
            switcherCloseBtn.onClick.AddListener(() => SetSwitcherOpen(false));
        }
        else if (switcherContainer != null)
        {
            // If neither assigned nor found, look for HeaderRow to attach one, or attach to switcherContainer
            Transform headerTr = switcherContainer.transform.Find("HeaderRow");
            Transform parentForClose = headerTr != null ? headerTr : switcherContainer.transform;
            GameObject closeBtnObj = new GameObject("CloseSwitcherBtn");
            closeBtnObj.transform.SetParent(parentForClose, false);
            RectTransform closeBtnRt = closeBtnObj.AddComponent<RectTransform>();
            closeBtnRt.anchorMin = new Vector2(0.74f, 0f);
            closeBtnRt.anchorMax = new Vector2(1f, 1f);
            closeBtnRt.offsetMin = Vector2.zero;
            closeBtnRt.offsetMax = Vector2.zero;
            Image closeImg = closeBtnObj.AddComponent<Image>();
            closeImg.color = new Color(0.48f, 0.14f, 0.14f, 0.95f);
            switcherCloseBtn = closeBtnObj.AddComponent<Button>();
            switcherCloseBtn.onClick.AddListener(() => SetSwitcherOpen(false));
            CreateUIText(closeBtnObj.transform, "XText", "✕", font, 9, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);
        }

        // Wire Open Button: Use inspector-assigned button, or find existing button in scene
        if (switcherOpenBtn == null)
        {
            GameObject openObj = GameObject.Find("OpenSuspectsBtn");
            if (openObj == null) openObj = GameObject.Find("ShowSuspectsBtn");
            if (openObj != null) switcherOpenBtn = openObj.GetComponent<Button>();
        }

        if (switcherOpenBtn != null)
        {
            openSwitcherBtnObj = switcherOpenBtn.gameObject;
            switcherOpenBtn.onClick.RemoveAllListeners();
            switcherOpenBtn.onClick.AddListener(() => SetSwitcherOpen(true));
        }
        else
        {
            // Fallback: Create Open button only if none exists
            Transform parentTr = switcherContainer != null ? switcherContainer.transform.parent : (hudCanvasObj != null ? hudCanvasObj.transform : null);
            openSwitcherBtnObj = new GameObject("OpenSuspectsBtn");
            openSwitcherBtnObj.transform.SetParent(parentTr, false);
            RectTransform openBtnRt = openSwitcherBtnObj.AddComponent<RectTransform>();
            openBtnRt.anchorMin = new Vector2(0f, 0f);
            openBtnRt.anchorMax = new Vector2(0f, 0f);
            openBtnRt.pivot = new Vector2(0f, 0f);
            openBtnRt.anchoredPosition = new Vector2(24f, 208.07f);
            openBtnRt.sizeDelta = new Vector2(96f, 32f);
            openBtnRt.localScale = Vector3.one;

            Image openBtnImg = openSwitcherBtnObj.AddComponent<Image>();
            openBtnImg.color = new Color(0.12f, 0.09f, 0.06f, 0.96f);
            openBtnImg.raycastTarget = true;

            UIOutline openBtnOutline = openSwitcherBtnObj.AddComponent<UIOutline>();
            openBtnOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.9f);
            openBtnOutline.effectDistance = new Vector2(1.5f, 1.5f);

            switcherOpenBtn = openSwitcherBtnObj.AddComponent<Button>();
            switcherOpenBtn.onClick.AddListener(() => SetSwitcherOpen(true));

            CreateUIText(openSwitcherBtnObj.transform, "OpenBtnText", "<b>SUSPECTS 👥 ▲</b>", font, 10, new Color(0.95f, 0.85f, 0.60f, 1f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);
        }

        // Initialize display state without touching positions
        SetSwitcherOpen(isSwitcherOpen);

        string[] switcherSprites = { "eldest_son", "maid", "manager", "youngest_son" };
        string[] switcherShortNames = { "VIKRAM\n(ELDEST)", "SREEJA\n(MAID)", "MR. PILLAI\n(MANAGER)", "??\n(LOCKED)" };

        switcherBorders.Clear();
        switcherCountLabels.Clear();

        for (int i = 0; i < 4; i++)
        {
            int index = i;
            bool isLocked = (i == 3) && !isFourthBoardUnlocked;

            Transform btnTr = switcherContainer.transform.Find("SwitchBtn_" + index);
            GameObject btnObj;
            if (btnTr == null)
            {
                btnObj = new GameObject("SwitchBtn_" + index);
                btnObj.transform.SetParent(switcherContainer.transform, false);
                RectTransform btnRt = btnObj.AddComponent<RectTransform>();
                btnRt.sizeDelta = new Vector2(88f, 92f);

                VerticalLayoutGroup vLayout = btnObj.AddComponent<VerticalLayoutGroup>();
                vLayout.spacing = 3f;
                vLayout.childAlignment = TextAnchor.UpperCenter;
                vLayout.childControlWidth = false;
                vLayout.childControlHeight = false;
            }
            else
            {
                btnObj = btnTr.gameObject;
            }

            Transform avatarTr = btnObj.transform.Find("AvatarFrame");
            GameObject avatarFrame;
            if (avatarTr == null)
            {
                avatarFrame = new GameObject("AvatarFrame");
                avatarFrame.transform.SetParent(btnObj.transform, false);
                RectTransform frameRt = avatarFrame.AddComponent<RectTransform>();
                frameRt.sizeDelta = new Vector2(48f, 48f);
            }
            else
            {
                avatarFrame = avatarTr.gameObject;
            }

            Image frameImg = avatarFrame.GetComponent<Image>();
            if (frameImg == null) frameImg = avatarFrame.AddComponent<Image>();
            if (!isLocked)
                frameImg.sprite = LoadSpriteSecure(switcherSprites[i]);
            else
                frameImg.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);

            UIOutline borderOutline = avatarFrame.GetComponent<UIOutline>();
            if (borderOutline == null) borderOutline = avatarFrame.AddComponent<UIOutline>();
            borderOutline.effectColor = isLocked ? new Color(0.4f, 0.4f, 0.4f, 0.5f) : new Color(0.85f, 0.65f, 0.13f, 1f);
            borderOutline.effectDistance = new Vector2(2f, 2f);
            borderOutline.enabled = (i == activeBoardIndex);
            switcherBorders.Add(borderOutline);

            Button btn = avatarFrame.GetComponent<Button>();
            if (btn == null) btn = avatarFrame.AddComponent<Button>();
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => SwitchBoard(index));

            if (isLocked)
            {
                btnObj.SetActive(false);
                fourthSwitchBtnObj = btnObj;
                fourthSwitchBtnBorder = borderOutline;
            }

            Transform lblTr = btnObj.transform.Find("Label");
            TextMeshProUGUI lbl = null;
            if (lblTr != null)
            {
                lbl = lblTr.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                GameObject lblObj = new GameObject("Label");
                lblObj.transform.SetParent(btnObj.transform, false);
                lbl = lblObj.AddComponent<TextMeshProUGUI>();
                lbl.font = font;
                lbl.fontSize = 9.5f;
                lbl.alignment = TextAlignmentOptions.Center;
                lbl.fontStyle = FontStyles.Bold;
                RectTransform lblRt = lblObj.GetComponent<RectTransform>();
                lblRt.sizeDelta = new Vector2(88f, 22f);
            }
            if (lbl != null)
            {
                lbl.color = isLocked ? new Color(0.5f, 0.5f, 0.5f, 1f) : Color.white;
                lbl.text = switcherShortNames[i];
            }

            Transform countTr = btnObj.transform.Find("CountLabel");
            TextMeshProUGUI countLbl = null;
            if (countTr != null)
            {
                countLbl = countTr.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                GameObject countObj = new GameObject("CountLabel");
                countObj.transform.SetParent(btnObj.transform, false);
                countLbl = countObj.AddComponent<TextMeshProUGUI>();
                countLbl.font = font;
                countLbl.fontSize = 8.5f;
                countLbl.color = new Color(0.85f, 0.65f, 0.13f, 0.9f);
                countLbl.alignment = TextAlignmentOptions.Center;
                RectTransform countRt = countObj.GetComponent<RectTransform>();
                countRt.sizeDelta = new Vector2(88f, 14f);
            }
            if (countLbl != null)
            {
                countLbl.text = isLocked ? "" : "0 clues";
                switcherCountLabels.Add(countLbl);
            }
        }

        switcherContainer.transform.SetAsLastSibling();

        // Clear existing legacy connection lines
        GameObject conn1 = GameObject.Find("Connection1");
        if (conn1 != null) Destroy(conn1);

        // Initialize BoardStates list
        if (boardStates.Count == 0)
        {
            boardStates.Add(new BoardState { suspectId = "EldestSonPhoto" });
            boardStates.Add(new BoardState { suspectId = "MaidPhoto" });
            boardStates.Add(new BoardState { suspectId = "ManagerPhoto" });
            boardStates.Add(new BoardState { suspectId = "YoungestSonPhoto" });
        }

        UpdateBagCounter();
    }

    private void SetCardProperties(string cardId, Vector2 pos, Vector2 size)
    {
        GameObject card = GameObject.Find(cardId);
        if (card != null)
        {
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }
    }

    private void ParentNameLabel(string photoName, string labelName, string textVal)
    {
        GameObject photo = FindCardAnywhere(photoName);
        GameObject label = FindCardAnywhere(labelName);

        if (photo != null)
        {
            // Create a dedicated background container GameObject for the paper strip
            string bgName = labelName + "_Bg";
            Transform bgTransform = photo.transform.Find(bgName);
            GameObject bgObj;
            if (bgTransform == null)
            {
                bgObj = new GameObject(bgName);
                bgObj.transform.SetParent(photo.transform, false);
            }
            else
            {
                bgObj = bgTransform.gameObject;
            }
            
            RectTransform bgRect = bgObj.GetComponent<RectTransform>();
            if (bgRect == null)
            {
                bgRect = bgObj.AddComponent<RectTransform>();
            }
            bgRect.anchorMin = new Vector2(0.5f, 0f);
            bgRect.anchorMax = new Vector2(0.5f, 0f);
            bgRect.pivot = new Vector2(0.5f, 1f);
            bgRect.anchoredPosition = new Vector2(0f, -4f);
            bgRect.sizeDelta = new Vector2(140f, 26f);
            
            // Add Image background component to the container GameObject
            Image bg = bgObj.GetComponent<Image>();
            if (bg == null)
            {
                bg = bgObj.AddComponent<Image>();
            }
            bg.color = new Color(0.96f, 0.94f, 0.88f, 0.98f); // off-white parchment paper
            bg.raycastTarget = false;
            
            UIOutline labelOutline = bgObj.GetComponent<UIOutline>();
            if (labelOutline == null)
            {
                labelOutline = bgObj.AddComponent<UIOutline>();
            }
            labelOutline.effectColor = new Color(0.2f, 0.18f, 0.15f, 0.5f);
            labelOutline.effectDistance = new Vector2(1f, 1f);

            // Now parent the text label under the background container
            if (label == null)
            {
                label = new GameObject(labelName);
            }
            label.transform.SetParent(bgObj.transform, false);
            RectTransform rect = label.GetComponent<RectTransform>();
            if (rect == null) rect = label.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;

            TextMeshProUGUI txt = label.GetComponent<TextMeshProUGUI>();
            if (txt == null) txt = label.AddComponent<TextMeshProUGUI>();
            txt.text = textVal;
            txt.fontSize = 12;
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = new Color(0.08f, 0.08f, 0.08f, 1f);
            txt.raycastTarget = false;
        }
    }

    private void CreateStickyNote(Transform parent, string name, string text, Vector2 pos, float rotation, TMP_FontAsset font, Sprite pushpinSprite)
    {
        GameObject note = new GameObject(name);
        note.transform.SetParent(parent, false);
        
        RectTransform rect = note.AddComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(125f, 85f);
        rect.localEulerAngles = new Vector3(0f, 0f, rotation);

        note.AddComponent<CanvasRenderer>();
        Image img = note.AddComponent<Image>();
        img.color = new Color(0.98f, 0.92f, 0.5f, 0.95f); // Sticky note yellow
        img.raycastTarget = true;
        note.AddComponent<DraggableItem>();

        // Premium shadow outline
        UIOutline outline = note.AddComponent<UIOutline>();
        outline.effectColor = new Color(0.3f, 0.3f, 0.1f, 0.4f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        // Text child
        GameObject txtObj = new GameObject("Text");
        txtObj.transform.SetParent(note.transform, false);
        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        tmp.font = font;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 8f;
        tmp.fontSizeMax = 15f;
        tmp.fontSize = 14f;
        tmp.lineSpacing = -8f;
        tmp.color = new Color(0.08f, 0.08f, 0.08f, 1f); // Dark charcoal ink
        tmp.fontStyle = FontStyles.Bold;
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.outlineWidth = 0.05f;
        tmp.outlineColor = new Color(0.98f, 0.92f, 0.5f, 1f);
        tmp.raycastTarget = false;

        RectTransform txtRect = txtObj.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(6f, 6f);
        txtRect.offsetMax = new Vector2(-6f, -6f);

        // Pushpin at top center of sticky note
        if (note.transform.Find("Pin") == null)
        {
            GameObject pinObj = new GameObject("Pin");
            pinObj.transform.SetParent(note.transform, false);
            RectTransform pinRect = pinObj.AddComponent<RectTransform>();
            pinRect.anchorMin = new Vector2(0.5f, 1f);
            pinRect.anchorMax = new Vector2(0.5f, 1f);
            pinRect.pivot = new Vector2(0.5f, 0.5f);
            pinRect.anchoredPosition = new Vector2(0f, -6f);
            pinRect.sizeDelta = new Vector2(22f, 22f);

            pinObj.AddComponent<CanvasRenderer>();
            Image pinImg = pinObj.AddComponent<Image>();
            pinImg.sprite = pushpinSprite;
            pinImg.raycastTarget = true;

            Pin pin = pinObj.AddComponent<Pin>();
            pin.pinImage = pinImg;
        }
    }

    private void CreateBoardTitle(Transform parent, string text, Vector2 pos, TMP_FontAsset font)
    {
        GameObject titleObj = new GameObject("BoardTitle");
        titleObj.transform.SetParent(parent, false);
        
        RectTransform rect = titleObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(560f, 34f);

        Image bg = titleObj.AddComponent<Image>();
        bg.color = new Color(0.14f, 0.10f, 0.07f, 0.92f);
        bg.raycastTarget = false;

        UIOutline outline = titleObj.AddComponent<UIOutline>();
        outline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.7f);
        outline.effectDistance = new Vector2(1.5f, 1.5f);

        GameObject txtObj = new GameObject("TitleText");
        txtObj.transform.SetParent(titleObj.transform, false);
        RectTransform txtRect = txtObj.AddComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = Vector2.zero;
        txtRect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        tmp.font = font;
        tmp.fontSize = 17;
        tmp.color = new Color(0.95f, 0.85f, 0.60f, 1f);
        tmp.fontStyle = FontStyles.Bold;
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
    }

    private void CreateFinalSuspectArea(Transform parent, TMP_FontAsset font)
    {
        GameObject area = new GameObject("FinalSuspectCard");
        area.transform.SetParent(parent, false);
        
        RectTransform rect = area.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-20f, 20f); // Placed at the bottom-right of screen
        rect.sizeDelta = new Vector2(99f, 119f); // Reduced compact size

        area.AddComponent<CanvasRenderer>();
        Image img = area.AddComponent<Image>();
        img.color = new Color(0.15f, 0.05f, 0.05f, 0.65f); // Dark translucent red tint
        
        UIOutline outline = area.AddComponent<UIOutline>();
        outline.effectColor = Color.red;
        outline.effectDistance = new Vector2(2f, 2f);

        // "?" Placeholder text
        GameObject question = new GameObject("QuestionMark");
        question.transform.SetParent(area.transform, false);
        TextMeshProUGUI qTxt = question.AddComponent<TextMeshProUGUI>();
        qTxt.font = font;
        qTxt.fontSize = 50; // Smaller size matching slot
        qTxt.color = new Color(1f, 0.1f, 0.1f, 0.45f);
        qTxt.text = "?";
        qTxt.alignment = TextAlignmentOptions.Center;

        RectTransform qRect = question.GetComponent<RectTransform>();
        qRect.anchorMin = Vector2.zero;
        qRect.anchorMax = Vector2.one;
        qRect.anchoredPosition = Vector2.zero;

        // "FINAL SUSPECT" title text under slot
        GameObject title = new GameObject("TitleText");
        title.transform.SetParent(area.transform, false);
        TextMeshProUGUI tTxt = title.AddComponent<TextMeshProUGUI>();
        tTxt.font = font;
        tTxt.fontSize = 14;
        tTxt.color = Color.red;
        tTxt.fontStyle = FontStyles.Bold;
        tTxt.text = "FINAL SUSPECT";
        tTxt.alignment = TextAlignmentOptions.Center;
        tTxt.outlineWidth = 0.2f;
        tTxt.outlineColor = Color.black;

        RectTransform tRect = title.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0.5f, 0f);
        tRect.anchorMax = new Vector2(0.5f, 0f);
        tRect.anchoredPosition = new Vector2(0f, -15f);
        tRect.sizeDelta = new Vector2(99f, 20f);
        
        finalSuspectSlotRect = rect;

        // ACCUSE Button under the Final Suspect slot
        finalAccuseBtnObj = new GameObject("FinalAccuseButton");
        finalAccuseBtnObj.transform.SetParent(area.transform, false);
        RectTransform accuseRect = finalAccuseBtnObj.AddComponent<RectTransform>();
        accuseRect.anchorMin = new Vector2(0.5f, 0f);
        accuseRect.anchorMax = new Vector2(0.5f, 0f);
        accuseRect.pivot = new Vector2(0.5f, 1f);
        accuseRect.anchoredPosition = new Vector2(0f, -40f); // below title
        accuseRect.sizeDelta = new Vector2(99f, 25f);

        finalAccuseBtnObj.AddComponent<CanvasRenderer>();
        Image accuseImg = finalAccuseBtnObj.AddComponent<Image>();
        accuseImg.color = new Color(0.35f, 0.1f, 0.1f, 0.85f); // dark red

        UIOutline accuseOutline = finalAccuseBtnObj.AddComponent<UIOutline>();
        accuseOutline.effectColor = new Color(0.8f, 0.1f, 0.1f, 0.8f);
        accuseOutline.effectDistance = new Vector2(1f, 1f);

        Button btn = finalAccuseBtnObj.AddComponent<Button>();
        btn.onClick.AddListener(() => {
            if (!string.IsNullOrEmpty(snappedSuspectId))
            {
                AccuseSuspect(snappedSuspectId);
            }
        });

        GameObject accuseTxtObj = new GameObject("AccuseTxt");
        accuseTxtObj.transform.SetParent(finalAccuseBtnObj.transform, false);
        finalAccuseTxt = accuseTxtObj.AddComponent<TextMeshProUGUI>();
        finalAccuseTxt.font = font;
        finalAccuseTxt.fontSize = 12;
        finalAccuseTxt.color = Color.white;
        finalAccuseTxt.text = "ACCUSE";
        finalAccuseTxt.fontStyle = FontStyles.Bold;
        finalAccuseTxt.alignment = TextAlignmentOptions.Center;

        RectTransform accuseTxtRect = accuseTxtObj.GetComponent<RectTransform>();
        accuseTxtRect.anchorMin = Vector2.zero;
        accuseTxtRect.anchorMax = Vector2.one;
        accuseTxtRect.offsetMin = Vector2.zero;
        accuseTxtRect.offsetMax = Vector2.zero;

        finalAccuseBtnObj.SetActive(false); // Hidden until a card is snapped
    }

    public static Camera GetBoardCamera()
    {
        CameraController cc = Object.FindAnyObjectByType<CameraController>();
        if (cc != null)
        {
            Camera c = cc.GetComponent<Camera>();
            if (c != null && c.isActiveAndEnabled) return c;
        }

        GameObject dbCamObj = GameObject.Find("DBoardCamera");
        if (dbCamObj != null)
        {
            Camera c = dbCamObj.GetComponent<Camera>();
            if (c != null && c.isActiveAndEnabled) return c;
        }

        GameObject suspectBoardObj = GameObject.Find("SuspectBoard");
        if (suspectBoardObj != null && suspectBoardObj.scene.isLoaded)
        {
            GameObject[] rootObjs = suspectBoardObj.scene.GetRootGameObjects();
            foreach (GameObject root in rootObjs)
            {
                Camera[] cams = root.GetComponentsInChildren<Camera>(true);
                foreach (Camera c in cams)
                {
                    if (c != null && c.isActiveAndEnabled) return c;
                }
            }
        }

        Camera[] allCams = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
        foreach (Camera c in allCams)
        {
            if (c != null && c.isActiveAndEnabled && c.name != "PlayerCamera")
                return c;
        }

        return Camera.main;
    }

    private void SetupCamera()
    {
        Camera boardCam = GetBoardCamera();
        if (boardCam != null)
        {
            if (boardCam.GetComponent<CameraController>() == null)
            {
                boardCam.gameObject.AddComponent<CameraController>();
            }
        }
    }

    private void CreateHUD()
    {
        TMP_FontAsset defaultFont = null;
        TextMeshProUGUI existingText = FindObjectOfType<TextMeshProUGUI>();
        if (existingText != null) defaultFont = existingText.font;

        Sprite closedDiarySprite = null;
        string closedPath = System.IO.Path.Combine(Application.dataPath, "Images", "closed_diary.png");
        if (System.IO.File.Exists(closedPath))
        {
            Texture2D tex = new Texture2D(2, 2);
            tex.LoadImage(System.IO.File.ReadAllBytes(closedPath));
            closedDiarySprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        Sprite openedDiarySprite = null;
        string openedPath = System.IO.Path.Combine(Application.dataPath, "Images", "opened_diary.png");
        if (System.IO.File.Exists(openedPath))
        {
            Texture2D tex = new Texture2D(2, 2);
            tex.LoadImage(System.IO.File.ReadAllBytes(openedPath));
            openedDiarySprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        hudCanvas = new GameObject("HUDCanvas");
        Canvas canvas = hudCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        
        CanvasScaler scaler = hudCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720); // Changed to 1280x720 for better scale ratio on smaller views
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        
        hudCanvas.AddComponent<GraphicRaycaster>();
        hudCanvas.transform.SetAsLastSibling();

        // Toast - Sleek compact top banner
        GameObject toastObj = new GameObject("ToastToast");
        toastObj.transform.SetParent(hudCanvas.transform, false);

        RectTransform toastRect = toastObj.AddComponent<RectTransform>();
        toastRect.anchorMin = new Vector2(0.5f, 1f);
        toastRect.anchorMax = new Vector2(0.5f, 1f);
        toastRect.pivot = new Vector2(0.5f, 1f);
        toastRect.anchoredPosition = new Vector2(0f, -8f);
        toastRect.sizeDelta = new Vector2(650f, 28f);

        notificationToast = toastObj.AddComponent<TextMeshProUGUI>();
        notificationToast.font = defaultFont;
        notificationToast.fontSize = 12;
        notificationToast.fontStyle = FontStyles.Bold;
        notificationToast.color = new Color(1f, 0.9f, 0.5f, 1f);
        notificationToast.alignment = TextAlignmentOptions.Center;
        notificationToast.outlineWidth = 0.2f;
        notificationToast.outlineColor = new Color(0.08f, 0.06f, 0.04f, 1f);
        notificationToast.raycastTarget = false;
        toastObj.SetActive(false);

        // Notebook Panel (Right side modal popup)
        notebookPanel = CreateUIPanel(hudCanvas.transform, "NotebookPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 600f), Color.white);
        Image notebookImg = notebookPanel.GetComponent<Image>();
        if (openedDiarySprite != null) notebookImg.sprite = openedDiarySprite;
        else notebookImg.color = new Color(0.12f, 0.09f, 0.07f, 0.96f);

        notebookCanvasGroup = notebookPanel.AddComponent<CanvasGroup>();
        notebookCanvasGroup.alpha = 0f;
        notebookCanvasGroup.blocksRaycasts = false;
        isNotebookOpen = false;

        RectTransform notebookRect = notebookPanel.GetComponent<RectTransform>();
        if (notebookRect != null)
        {
            notebookRect.pivot = new Vector2(0.5f, 0.5f);
            notebookRect.anchoredPosition = Vector2.zero;
            notebookRect.localScale = Vector3.zero;
        }
        notebookPanel.SetActive(true); // Keep active for animations

        // Notebook Close Button (Red Close Button at top-right of panel)
        GameObject notebookCloseBtnObj = new GameObject("NotebookCloseBtn");
        notebookCloseBtnObj.transform.SetParent(notebookPanel.transform, false);
        RectTransform notebookCloseRect = notebookCloseBtnObj.AddComponent<RectTransform>();
        notebookCloseRect.anchorMin = new Vector2(1f, 1f);
        notebookCloseRect.anchorMax = new Vector2(1f, 1f);
        notebookCloseRect.anchoredPosition = new Vector2(-40f, -40f);
        notebookCloseRect.sizeDelta = new Vector2(35f, 35f);
        
        Image notebookCloseImg = notebookCloseBtnObj.AddComponent<Image>();
        notebookCloseImg.color = new Color(0.6f, 0.15f, 0.15f, 1f);
        UIOutline notebookCloseOutline = notebookCloseBtnObj.AddComponent<UIOutline>();
        notebookCloseOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.8f);
        notebookCloseOutline.effectDistance = new Vector2(1f, 1f);

        Button notebookCloseBtn = notebookCloseBtnObj.AddComponent<Button>();
        notebookCloseBtn.onClick.AddListener(ToggleNotebook);
        CreateUIText(notebookCloseBtnObj.transform, "NotebookCloseTxt", "X", defaultFont, 20, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(25f, 25f), true);

        // Notebook Pagination UI: Left Page & Right Page
        GameObject leftPageObj = new GameObject("LeftPageText");
        leftPageObj.transform.SetParent(notebookPanel.transform, false);
        diaryLeftPageText = leftPageObj.AddComponent<TextMeshProUGUI>();
        diaryLeftPageText.font = defaultFont;
        diaryLeftPageText.fontSize = 18;
        diaryLeftPageText.color = new Color(0.15f, 0.1f, 0.05f, 1f); // Dark ink
        diaryLeftPageText.alignment = TextAlignmentOptions.TopLeft;
        
        RectTransform leftPageRect = leftPageObj.GetComponent<RectTransform>();
        leftPageRect.anchorMin = new Vector2(0f, 0f);
        leftPageRect.anchorMax = new Vector2(0.5f, 1f);
        leftPageRect.offsetMin = new Vector2(60f, 60f);
        leftPageRect.offsetMax = new Vector2(-40f, -60f);

        GameObject rightPageObj = new GameObject("RightPageText");
        rightPageObj.transform.SetParent(notebookPanel.transform, false);
        diaryRightPageText = rightPageObj.AddComponent<TextMeshProUGUI>();
        diaryRightPageText.font = defaultFont;
        diaryRightPageText.fontSize = 18;
        diaryRightPageText.color = new Color(0.15f, 0.1f, 0.05f, 1f); // Dark ink
        diaryRightPageText.alignment = TextAlignmentOptions.TopLeft;
        
        RectTransform rightPageRect = rightPageObj.GetComponent<RectTransform>();
        rightPageRect.anchorMin = new Vector2(0.5f, 0f);
        rightPageRect.anchorMax = new Vector2(1f, 1f);
        rightPageRect.offsetMin = new Vector2(40f, 60f);
        rightPageRect.offsetMax = new Vector2(-60f, -60f);

        // Navigation Buttons
        GameObject prevBtnObj = new GameObject("PrevPageBtn");
        prevBtnObj.transform.SetParent(notebookPanel.transform, false);
        RectTransform prevRect = prevBtnObj.AddComponent<RectTransform>();
        prevRect.anchorMin = new Vector2(0f, 0.5f);
        prevRect.anchorMax = new Vector2(0f, 0.5f);
        prevRect.anchoredPosition = new Vector2(20f, 0f);
        prevRect.sizeDelta = new Vector2(30f, 100f);
        
        Image prevImg = prevBtnObj.AddComponent<Image>();
        prevImg.color = new Color(0.85f, 0.65f, 0.13f, 0.8f);
        diaryPrevBtn = prevBtnObj.AddComponent<Button>();
        diaryPrevBtn.onClick.AddListener(TurnPagePrev);
        CreateUIText(prevBtnObj.transform, "PrevTxt", "<", defaultFont, 24, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f), true);

        GameObject nextBtnObj = new GameObject("NextPageBtn");
        nextBtnObj.transform.SetParent(notebookPanel.transform, false);
        RectTransform nextRect = nextBtnObj.AddComponent<RectTransform>();
        nextRect.anchorMin = new Vector2(1f, 0.5f);
        nextRect.anchorMax = new Vector2(1f, 0.5f);
        nextRect.anchoredPosition = new Vector2(-20f, 0f);
        nextRect.sizeDelta = new Vector2(30f, 100f);
        
        Image nextImg = nextBtnObj.AddComponent<Image>();
        nextImg.color = new Color(0.85f, 0.65f, 0.13f, 0.8f);
        diaryNextBtn = nextBtnObj.AddComponent<Button>();
        diaryNextBtn.onClick.AddListener(TurnPageNext);
        CreateUIText(nextBtnObj.transform, "NextTxt", ">", defaultFont, 24, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f), true);

        // Keep notebook panel active, CanvasGroup handles visibility

        // DIARY Toggle Button (formerly CASE LOGS)
        GameObject toggleBtnObj = new GameObject("ToggleNotebookButton");
        toggleBtnObj.transform.SetParent(hudCanvas.transform, false);
        RectTransform toggleRect = toggleBtnObj.AddComponent<RectTransform>();
        toggleRect.anchorMin = new Vector2(1f, 1f);
        toggleRect.anchorMax = new Vector2(1f, 1f);
        toggleRect.anchoredPosition = new Vector2(-100f, -100f);
        toggleRect.sizeDelta = new Vector2(100f, 120f);

        Image toggleImg = toggleBtnObj.AddComponent<Image>();
        if (closedDiarySprite != null) {
            toggleImg.sprite = closedDiarySprite;
            toggleImg.color = Color.white;
        } else {
            toggleImg.color = new Color(0.12f, 0.12f, 0.12f, 0.9f);
            CreateUIText(toggleBtnObj.transform, "ToggleText", "DIARY", defaultFont, 14, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 25f), true);
        }

        Button toggleBtn = toggleBtnObj.AddComponent<Button>();
        toggleBtn.onClick.AddListener(() => {
            DiaryUIController diaryUI = hudCanvas != null ? hudCanvas.GetComponentInChildren<DiaryUIController>(true) : null;
            if (diaryUI != null)
            {
                diaryUI.ShowDiaryPanel();
            }
            else if (notebookPanel != null)
            {
                notebookPanel.transform.SetAsLastSibling();
                ToggleNotebook();
            }
        });

        // Case Inspector Background Blocker (Click to close)
        inspectorBg = CreateUIPanel(hudCanvas.transform, "InspectorBg", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
        RectTransform bgRect = inspectorBg.GetComponent<RectTransform>();
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        Button bgBtn = inspectorBg.AddComponent<Button>();
        bgBtn.onClick.AddListener(() => {
            inspectorPanel.SetActive(false);
            inspectorBg.SetActive(false);
        });
        inspectorBg.SetActive(false);

        // Case Inspector Panel (Left Panel)
        inspectorPanel = CreateUIPanel(hudCanvas.transform, "InspectorPanel", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(340f, 600f), new Color(0.12f, 0.09f, 0.07f, 0.96f));
        UIOutline inspOutline = inspectorPanel.AddComponent<UIOutline>();
        inspOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.5f);
        inspOutline.effectDistance = new Vector2(1.5f, 1.5f);
        
        GameObject artObj = new GameObject("InspectorArt");
        artObj.transform.SetParent(inspectorPanel.transform, false);
        inspectorArt = artObj.AddComponent<Image>();
        inspectorArt.preserveAspect = true;
        
        RectTransform artRect = artObj.GetComponent<RectTransform>();
        artRect.anchorMin = new Vector2(0.5f, 1f);
        artRect.anchorMax = new Vector2(0.5f, 1f);
        artRect.anchoredPosition = new Vector2(0f, -140f);
        artRect.sizeDelta = new Vector2(180f, 220f);

        GameObject titleObj = new GameObject("InspectorTitle");
        titleObj.transform.SetParent(inspectorPanel.transform, false);
        inspectorTitle = titleObj.AddComponent<TextMeshProUGUI>();
        inspectorTitle.font = defaultFont;
        inspectorTitle.fontSize = 24; // Increased from 20
        inspectorTitle.color = Color.white;
        inspectorTitle.alignment = TextAlignmentOptions.Center;
        
        RectTransform titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -270f);
        titleRect.sizeDelta = new Vector2(300f, 50f);

        GameObject descObj = new GameObject("InspectorText");
        descObj.transform.SetParent(inspectorPanel.transform, false);
        inspectorText = descObj.AddComponent<TextMeshProUGUI>();
        inspectorText.font = defaultFont;
        inspectorText.fontSize = 18; // Increased from 14
        inspectorText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
        inspectorText.alignment = TextAlignmentOptions.TopLeft;
        inspectorText.enableWordWrapping = true;
        inspectorText.overflowMode = TextOverflowModes.Overflow;
        
        RectTransform descRect = descObj.GetComponent<RectTransform>();
        descRect.anchorMin = new Vector2(0.5f, 0.5f);
        descRect.anchorMax = new Vector2(0.5f, 0.5f);
        descRect.anchoredPosition = new Vector2(0f, -140f);
        descRect.sizeDelta = new Vector2(280f, 200f);

        GameObject closeBtnObj = new GameObject("CloseBtn");
        closeBtnObj.transform.SetParent(inspectorPanel.transform, false);
        RectTransform closeRect = closeBtnObj.AddComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(1f, 1f);
        closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.anchoredPosition = new Vector2(-25f, -25f);
        closeRect.sizeDelta = new Vector2(30f, 30f);
        
        Image closeImg = closeBtnObj.AddComponent<Image>();
        closeImg.color = new Color(0.6f, 0.15f, 0.15f, 1f); // Red close button
        UIOutline closeOutline = closeBtnObj.AddComponent<UIOutline>();
        closeOutline.effectColor = Color.white;
        closeOutline.effectDistance = new Vector2(1f, 1f);

        Button closeBtn = closeBtnObj.AddComponent<Button>();
        closeBtn.onClick.AddListener(() => {
            inspectorPanel.SetActive(false);
            if (inspectorBg != null) inspectorBg.SetActive(false);
        });
        CreateUIText(closeBtnObj.transform, "CloseTxt", "X", defaultFont, 16, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 20f), true);

        inspectorPanel.SetActive(false);

        // Victory Screen
        victoryPanel = CreateUIPanel(hudCanvas.transform, "VictoryPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 500f), new Color(0.05f, 0.05f, 0.05f, 0.98f));
        CreateUIText(victoryPanel.transform, "VictoryHeader", "CASE SOLVED!", defaultFont, 42, Color.yellow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(800f, 60f), true);
        
        GameObject victoryTextObj = new GameObject("VictoryText");
        victoryTextObj.transform.SetParent(victoryPanel.transform, false);
        victoryText = victoryTextObj.AddComponent<TextMeshProUGUI>();
        victoryText.font = defaultFont;
        victoryText.fontSize = 20; // Increased from 16
        victoryText.color = Color.white;
        victoryText.alignment = TextAlignmentOptions.TopLeft;
        victoryText.enableWordWrapping = true;
        victoryText.overflowMode = TextOverflowModes.Overflow;
        
        RectTransform vicTextRect = victoryTextObj.GetComponent<RectTransform>();
        vicTextRect.anchorMin = new Vector2(0.5f, 0.5f);
        vicTextRect.anchorMax = new Vector2(0.5f, 0.5f);
        vicTextRect.anchoredPosition = new Vector2(0f, -20f);
        vicTextRect.sizeDelta = new Vector2(800f, 300f);

        GameObject restartBtnObj = new GameObject("RestartButton");
        restartBtnObj.transform.SetParent(victoryPanel.transform, false);
        RectTransform restRect = restartBtnObj.AddComponent<RectTransform>();
        restRect.anchorMin = new Vector2(0.5f, 0f);
        restRect.anchorMax = new Vector2(0.5f, 0f);
        restRect.anchoredPosition = new Vector2(0f, 50f);
        restRect.sizeDelta = new Vector2(160f, 40f);
        
        Image restImg = restartBtnObj.AddComponent<Image>();
        restImg.color = Color.darkGray;
        Button restBtn = restartBtnObj.AddComponent<Button>();
        restBtn.onClick.AddListener(() => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name));
        CreateUIText(restartBtnObj.transform, "RestTxt", "PLAY AGAIN", defaultFont, 16, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 25f), true);

        victoryPanel.SetActive(false);

        // Bag Button
        bagButtonObj = new GameObject("BagButton");
        bagButtonObj.transform.SetParent(hudCanvas.transform, false);
        RectTransform bagBtnRect = bagButtonObj.AddComponent<RectTransform>();
        bagBtnRect.anchorMin = new Vector2(0f, 0f);
        bagBtnRect.anchorMax = new Vector2(0f, 0f);
        bagBtnRect.pivot = new Vector2(0f, 0f);
        bagBtnRect.anchoredPosition = new Vector2(30f, 25f);
        bagBtnRect.sizeDelta = new Vector2(90f, 90f);

        if (bagClosedSprite == null) bagClosedSprite = LoadTransparentSpriteFromDisk("clue_bag_closed");
        if (bagClosedSprite == null) bagClosedSprite = Resources.Load<Sprite>("clue_bag_closed");
        if (bagOpenSprite == null) bagOpenSprite = LoadTransparentSpriteFromDisk("clue_bag_open");
        if (bagOpenSprite == null) bagOpenSprite = Resources.Load<Sprite>("clue_bag_open");

        Image bagBtnImg = bagButtonObj.AddComponent<Image>();
        bagBtnImg.preserveAspect = true;
        if (bagClosedSprite != null)
        {
            bagBtnImg.sprite = bagClosedSprite;
            bagBtnImg.color = Color.white;
        }
        else
        {
            bagBtnImg.color = new Color(0.29f, 0.18f, 0.11f, 1f); 
        }

        Button bagBtn = bagButtonObj.AddComponent<Button>();
        bagBtn.onClick.AddListener(ToggleBag);

        CreateUIText(bagButtonObj.transform, "BagText", "CLUE BAG", defaultFont, 12, new Color(0.85f, 0.65f, 0.13f, 1f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -15f), new Vector2(100f, 20f), true);

        // Counter badge
        GameObject badgeObj = new GameObject("BadgeBg");
        badgeObj.transform.SetParent(bagButtonObj.transform, false);
        RectTransform badgeRect = badgeObj.AddComponent<RectTransform>();
        badgeRect.anchorMin = new Vector2(1f, 1f);
        badgeRect.anchorMax = new Vector2(1f, 1f);
        badgeRect.pivot = new Vector2(0.5f, 0.5f);
        badgeRect.anchoredPosition = new Vector2(-5f, -5f);
        badgeRect.sizeDelta = new Vector2(28f, 28f);

        Image badgeImg = badgeObj.AddComponent<Image>();
        badgeImg.color = new Color(0.8f, 0.1f, 0.1f, 1f);
        
        UIOutline badgeOutline = badgeObj.AddComponent<UIOutline>();
        badgeOutline.effectColor = Color.white;
        badgeOutline.effectDistance = new Vector2(1f, 1f);

        GameObject badgeTxtObj = new GameObject("BadgeText");
        badgeTxtObj.transform.SetParent(badgeObj.transform, false);
        bagCounterText = badgeTxtObj.AddComponent<TextMeshProUGUI>();
        bagCounterText.font = defaultFont;
        bagCounterText.fontSize = 14;
        bagCounterText.color = Color.white;
        bagCounterText.text = "0";
        bagCounterText.alignment = TextAlignmentOptions.Center;
        
        RectTransform badgeTxtRect = badgeTxtObj.GetComponent<RectTransform>();
        badgeTxtRect.anchorMin = Vector2.zero;
        badgeTxtRect.anchorMax = Vector2.one;
        badgeTxtRect.offsetMin = Vector2.zero;
        badgeTxtRect.offsetMax = Vector2.zero;

        // Bag Tray Panel
        bagTray = new GameObject("BagTray");
        bagTray.transform.SetParent(hudCanvas.transform, false);
        RectTransform trayRect = bagTray.AddComponent<RectTransform>();
        trayRect.anchorMin = new Vector2(0.5f, 0f);
        trayRect.anchorMax = new Vector2(0.5f, 0f);
        trayRect.pivot = new Vector2(0.5f, 0f);
        trayRect.anchoredPosition = new Vector2(0f, -150f); // Hidden initially (completely off-screen)
        trayRect.sizeDelta = new Vector2(900f, 120f); // Shrunk height

        Image trayImg = bagTray.AddComponent<Image>();
        trayImg.color = new Color(0.12f, 0.09f, 0.07f, 0.96f);
        
        UIOutline trayOutline = bagTray.AddComponent<UIOutline>();
        trayOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.5f);
        trayOutline.effectDistance = new Vector2(1.5f, 1.5f);

        GameObject viewport = new GameObject("Viewport");
        viewport.transform.SetParent(bagTray.transform, false);
        RectTransform viewRect = viewport.AddComponent<RectTransform>();
        viewRect.anchorMin = Vector2.zero;
        viewRect.anchorMax = Vector2.one;
        viewRect.offsetMin = new Vector2(15f, 10f); // Adjusted Y for smaller tray
        viewRect.offsetMax = new Vector2(-15f, -20f); // Adjusted Y for header room
        
        viewport.AddComponent<CanvasRenderer>();
        viewport.AddComponent<RectMask2D>();

        bagContentPanel = new GameObject("BagContent");
        bagContentPanel.transform.SetParent(viewport.transform, false);
        RectTransform contentRect = bagContentPanel.AddComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 0f);
        contentRect.anchorMax = new Vector2(0f, 1f);
        contentRect.pivot = new Vector2(0f, 0.5f);
        contentRect.anchoredPosition = Vector2.zero;

        HorizontalLayoutGroup layout = bagContentPanel.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 15f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        layout.padding = new RectOffset(15, 15, 5, 5);

        ContentSizeFitter fitter = bagContentPanel.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        ScrollRect scrollRect = bagTray.AddComponent<ScrollRect>();
        scrollRect.content = contentRect;
        scrollRect.viewport = viewRect;
        scrollRect.horizontal = true;
        scrollRect.vertical = false;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        bagTray.AddComponent<SmoothScrollRect>();

        CreateUIText(bagTray.transform, "TrayLabel", "DRAG EVIDENCE ONTO THE BOARD", defaultFont, 10, new Color(0.7f, 0.65f, 0.6f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(500f, 14f), true);

        // Bag Close Button (Red Close Button at top-right of tray)
        GameObject bagCloseBtnObj = new GameObject("BagCloseBtn");
        bagCloseBtnObj.transform.SetParent(bagTray.transform, false);
        RectTransform bagCloseRect = bagCloseBtnObj.AddComponent<RectTransform>();
        bagCloseRect.anchorMin = new Vector2(1f, 1f);
        bagCloseRect.anchorMax = new Vector2(1f, 1f);
        bagCloseRect.anchoredPosition = new Vector2(-15f, -15f);
        bagCloseRect.sizeDelta = new Vector2(20f, 20f);
        
        Image bagCloseImg = bagCloseBtnObj.AddComponent<Image>();
        bagCloseImg.color = new Color(0.6f, 0.15f, 0.15f, 1f);
        UIOutline bagCloseOutline = bagCloseBtnObj.AddComponent<UIOutline>();
        bagCloseOutline.effectColor = Color.white;
        bagCloseOutline.effectDistance = new Vector2(1f, 1f);

        Button bagCloseBtn = bagCloseBtnObj.AddComponent<Button>();
        bagCloseBtn.onClick.AddListener(ToggleBag);
        CreateUIText(bagCloseBtnObj.transform, "BagCloseTxt", "X", defaultFont, 10, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 14f), true);

        // Create Final Suspect Area on the HUD Canvas (Right Bottom side of screen)
        CreateFinalSuspectArea(hudCanvas.transform, defaultFont);
        // Draw initial state of Notebook
        EvaluateAllBoardDeductions();
    }

    private GameObject CreateUIPanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color color)
    {
        GameObject panel = new GameObject(name);
        panel.transform.SetParent(parent, false);
        RectTransform rect = panel.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;

        panel.AddComponent<CanvasRenderer>();
        Image img = panel.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = true;
        return panel;
    }

    private TextMeshProUGUI CreateUIText(Transform parent, string name, string text, TMP_FontAsset font, int size, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 sizeDelta, bool bold)
    {
        GameObject textObj = new GameObject(name);
        textObj.transform.SetParent(parent, false);
        
        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.font = font;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        if (bold) tmp.fontStyle = FontStyles.Bold;

        RectTransform rect = textObj.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = pos;
        rect.sizeDelta = sizeDelta;
        return tmp;
    }

    private Sprite LoadSpriteSecure(string resourceName)
    {
        // Helper to configure texture quality (trilinear filtering and 16x anisotropic filtering)
        System.Action<Texture2D> configureTexture = (t) => {
            if (t != null)
            {
                t.filterMode = FilterMode.Trilinear;
                t.anisoLevel = 16;
            }
        };

        // 1. Try Resources.Load first
        Sprite sprite = Resources.Load<Sprite>(resourceName);
        if (sprite != null)
        {
            configureTexture(sprite.texture);
            return sprite;
        }

        // 2. Try Resources.Load as Texture2D and convert
        Texture2D tex = Resources.Load<Texture2D>(resourceName);
        if (tex != null)
        {
            configureTexture(tex);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        // 3. Fallback: Try reading directly from disk
        try
        {
            string diskPath = System.IO.Path.Combine(Application.dataPath, "Resources", resourceName + ".png");
            if (System.IO.File.Exists(diskPath))
            {
                byte[] fileData = System.IO.File.ReadAllBytes(diskPath);
                Texture2D newTex = new Texture2D(2, 2);
                if (newTex.LoadImage(fileData))
                {
                    configureTexture(newTex);
                    return Sprite.Create(newTex, new Rect(0, 0, newTex.width, newTex.height), new Vector2(0.5f, 0.5f));
                }
            }
            
            // Try Images folder
            string diskPathImages = System.IO.Path.Combine(Application.dataPath, "Images", resourceName + ".png");
            if (System.IO.File.Exists(diskPathImages))
            {
                byte[] fileData = System.IO.File.ReadAllBytes(diskPathImages);
                Texture2D newTex = new Texture2D(2, 2);
                if (newTex.LoadImage(fileData))
                {
                    configureTexture(newTex);
                    return Sprite.Create(newTex, new Rect(0, 0, newTex.width, newTex.height), new Vector2(0.5f, 0.5f));
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[DetectiveGameManager] Fallback file load failed for {resourceName}: {e.Message}");
        }

        Debug.LogError($"[DetectiveGameManager] Could not load sprite: {resourceName}");
        return null;
    }

    public GameObject EnsureCardExists(string cardId)
    {
        GameObject card = FindCardAnywhere(cardId);
        if (card != null) return card;

        if (bagContentPanel == null) return null;

        ClueData clue = null;
        if (clueLookup.ContainsKey(cardId)) clue = clueLookup[cardId];
        else clue = clueDatabase.Find(c => c.id == cardId);

        GameObject newCard = new GameObject(cardId);
        newCard.layer = bagContentPanel.layer;
        newCard.transform.SetParent(bagContentPanel.transform, false);

        RectTransform rect = newCard.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(75f, 90f);
        rect.localScale = Vector3.one;

        LayoutElement le = newCard.AddComponent<LayoutElement>();
        le.preferredWidth = 75f;
        le.preferredHeight = 90f;
        le.minWidth = 75f;
        le.minHeight = 90f;

        newCard.AddComponent<CanvasRenderer>();
        Image img = newCard.AddComponent<Image>();
        img.sprite = (clue != null && clue.artwork != null) ? clue.artwork : LoadSpriteSecure("letter");
        img.color = Color.white;
        img.preserveAspect = true;
        img.raycastTarget = true;

        newCard.AddComponent<DraggableItem>();

        UIOutline shadow = newCard.AddComponent<UIOutline>();
        shadow.effectColor = new Color(0.08f, 0.05f, 0.02f, 0.5f);
        shadow.effectDistance = new Vector2(2f, -3f);

        // Pin child for corkboard connection
        GameObject pinObj = new GameObject("Pin");
        pinObj.layer = newCard.layer;
        pinObj.transform.SetParent(newCard.transform, false);
        RectTransform pinRect = pinObj.AddComponent<RectTransform>();
        pinRect.anchorMin = new Vector2(0.5f, 1f);
        pinRect.anchorMax = new Vector2(0.5f, 1f);
        pinRect.pivot = new Vector2(0.5f, 0.5f);
        pinRect.anchoredPosition = new Vector2(0f, 0f);
        pinRect.sizeDelta = new Vector2(45f, 45f);
        pinObj.AddComponent<CanvasRenderer>();
        Image pinImg = pinObj.AddComponent<Image>();
        pinImg.sprite = LoadSpriteSecure("pushpin");
        pinImg.raycastTarget = true;
        Pin pin = pinObj.AddComponent<Pin>();
        pin.pinImage = pinImg;
        pin.cardName = cardId;
        pinObj.SetActive(false); // Hidden in bag, active on board

        // Title label: Positioned at bottom inside the card
        // raycastTarget = false ensures this NEVER blocks drag/clicks!
        GameObject txtObj = new GameObject("CardTitle");
        txtObj.layer = newCard.layer;
        txtObj.transform.SetParent(newCard.transform, false);
        RectTransform txtRect = txtObj.AddComponent<RectTransform>();
        txtRect.anchorMin = new Vector2(0f, 0f);
        txtRect.anchorMax = new Vector2(1f, 0f);
        txtRect.pivot = new Vector2(0.5f, 0f);
        txtRect.anchoredPosition = Vector2.zero;
        txtRect.sizeDelta = new Vector2(0f, 22f);

        Image labelBg = txtObj.AddComponent<Image>();
        labelBg.color = new Color(0.10f, 0.08f, 0.05f, 0.92f);
        labelBg.raycastTarget = false; // NEVER block raycasts

        GameObject labelTxt = new GameObject("LabelText");
        labelTxt.layer = newCard.layer;
        labelTxt.transform.SetParent(txtObj.transform, false);
        RectTransform lblRect = labelTxt.AddComponent<RectTransform>();
        lblRect.anchorMin = Vector2.zero;
        lblRect.anchorMax = Vector2.one;
        lblRect.offsetMin = new Vector2(2f, 0f);
        lblRect.offsetMax = new Vector2(-2f, 0f);

        TextMeshProUGUI tmp = labelTxt.AddComponent<TextMeshProUGUI>();
        tmp.font = FindObjectOfType<TextMeshProUGUI>()?.font;
        tmp.fontSize = 8f;
        tmp.color = new Color(0.95f, 0.90f, 0.80f, 1f);
        tmp.fontStyle = FontStyles.Bold;
        tmp.text = clue != null ? clue.displayName : cardId;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = true;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.raycastTarget = false; // NEVER block raycasts

        // Pin is always on top
        pinObj.transform.SetAsLastSibling();

        PutCardInBag(newCard);

        if (!DoesClueBelongToBoard(cardId, activeBoardIndex))
        {
            newCard.SetActive(false);
        }
        else
        {
            newCard.SetActive(true);
        }
        return newCard;
    }


    private Sprite LoadTransparentSpriteFromDisk(string fileName)
    {
        try
        {
            string diskPath = System.IO.Path.Combine(Application.dataPath, "Images", fileName + ".png");
            if (!System.IO.File.Exists(diskPath))
            {
                diskPath = System.IO.Path.Combine(Application.dataPath, "Resources", fileName + ".png");
            }
            if (System.IO.File.Exists(diskPath))
            {
                byte[] fileData = System.IO.File.ReadAllBytes(diskPath);
                Texture2D newTex = new Texture2D(2, 2);
                if (newTex.LoadImage(fileData))
                {
                    newTex.filterMode = FilterMode.Trilinear;
                    newTex.anisoLevel = 16;
                    
                    // Process black background to transparency
                    Color[] pixels = newTex.GetPixels();
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        Color c = pixels[i];
                        float maxVal = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                        if (maxVal < 0.08f)
                        {
                            pixels[i] = Color.clear;
                        }
                        else if (maxVal < 0.18f)
                        {
                            float alpha = (maxVal - 0.08f) / (0.18f - 0.08f);
                            pixels[i] = new Color(c.r, c.g, c.b, alpha);
                        }
                    }
                    newTex.SetPixels(pixels);
                    newTex.Apply();
                    
                    return Sprite.Create(newTex, new Rect(0, 0, newTex.width, newTex.height), new Vector2(0.5f, 0.5f));
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[DetectiveGameManager] Failed to load transparent sprite from disk: {e.Message}");
        }
        
        // Fallback to regular loader if anything goes wrong
        return LoadSpriteSecure(fileName);
    }

    public void InspectClue(string cardId)
    {
        if (clueLookup.TryGetValue(cardId, out ClueData clue))
        {
            inspectorArt.sprite = clue.artwork;
            inspectorTitle.text = clue.displayName;
            inspectorText.text = clue.detailedTranscript;
            
            if (inspectorBg != null)
            {
                inspectorBg.transform.SetAsLastSibling();
                inspectorBg.SetActive(true);
            }
            if (inspectorPanel != null)
            {
                inspectorPanel.transform.SetAsLastSibling();
                inspectorPanel.SetActive(true);
            }
        }
    }

    public void ShowToast(string message)
    {
        ShowToast(message, 6f);
    }

    public void ShowToast(string message, float customDurationSeconds)
    {
        if (notificationToast == null) return;
        notificationToast.text = message;
        notificationToast.gameObject.SetActive(true);
        notificationTimer = Mathf.Max(0.5f, customDurationSeconds);
    }

    public bool IsCardDragging { get; private set; }

    public void OnConnectionsChanged()
    {
        if (isRestoringBoardState) return;
        EvaluateAllBoardDeductions();
        SaveDetectiveBoard();
    }

    // Called when dragging starts
    public void OnCardDragStarted(string cardId)
    {
        IsCardDragging = true;
        reactionTrigger?.NotifyBoardInteraction();
        // Do not auto-close or hide bag while dragging to keep dragging stable and smooth
    }



    public bool IsPointInAccuseSlot(Vector2 screenPoint)
    {
        if (finalSuspectSlotRect == null) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(finalSuspectSlotRect, screenPoint, null);
    }

    // Called when a card drag finishes to check for final suspect accusation snapping
    public void CheckFinalSuspectSnap(DraggableItem item)
    {
        if (item.name.EndsWith("Photo") && finalSuspectSlotRect != null)
        {
            Vector2 cardPos = item.GetComponent<RectTransform>().position;
            Vector2 slotPos = finalSuspectSlotRect.position;
            
            float distance = Vector2.Distance(cardPos, slotPos);
            
            if (distance <= 120f || RectTransformUtility.RectangleContainsScreenPoint(finalSuspectSlotRect, cardPos, null))
            {
                SnapCardToFinalSuspect(item.gameObject);
                
                string displayName = clueLookup.ContainsKey(item.name) ? clueLookup[item.name].displayName : item.name;
                ShowToast($"{displayName} placed in Final Suspect slot. Use ACCUSE to confirm.");
            }
        }
    }

    public void SnapCardToFinalSuspect(GameObject card)
    {
        GameObject slotObj = GameObject.Find("FinalSuspectCard");
        if (slotObj != null && card != null)
        {
            // Clear connections when snapped to the screen space Final Suspect HUD slot
            Pin pin = card.GetComponentInChildren<Pin>();
            if (pin != null)
            {
                pin.ClearAllConnections();
            }

            card.transform.SetParent(slotObj.transform, false);
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.sizeDelta = new Vector2(99f, 119f); // Snapped size matches clue size!
            
            // Hide Pin
            Transform pinTransform = card.transform.Find("Pin");
            if (pinTransform != null) pinTransform.gameObject.SetActive(false);
            
            // Hide slot question mark
            Transform qMark = slotObj.transform.Find("QuestionMark");
            if (qMark != null) qMark.gameObject.SetActive(false);

            // Hide card name label
            string labelBgName = card.name.Replace("Photo", "Name_Bg");
            Transform labelBg = card.transform.Find(labelBgName);
            if (labelBg != null) labelBg.gameObject.SetActive(false);

            snappedSuspectId = card.name;
            
            if (finalAccuseBtnObj != null)
            {
                finalAccuseBtnObj.SetActive(true);
            }
            UpdateAccuseButtonVisuals();
        }
    }

    public void UnsnapAccusedSuspect(GameObject card)
    {
        if (card == null) return;
        
        // Restore card size
        RectTransform rect = card.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.sizeDelta = new Vector2(162f, 198f);
        }

        // Show Pin
        Transform pinTransform = card.transform.Find("Pin");
        if (pinTransform != null) pinTransform.gameObject.SetActive(true);

        // Show card name label
        string labelBgName = card.name.Replace("Photo", "Name_Bg");
        Transform labelBg = card.transform.Find(labelBgName);
        if (labelBg != null) labelBg.gameObject.SetActive(true);

        // Show slot question mark
        GameObject slotObj = GameObject.Find("FinalSuspectCard");
        if (slotObj != null)
        {
            Transform qMark = slotObj.transform.Find("QuestionMark");
            if (qMark != null) qMark.gameObject.SetActive(true);
        }

        if (snappedSuspectId == card.name)
        {
            snappedSuspectId = "";
            if (finalAccuseBtnObj != null)
            {
                finalAccuseBtnObj.SetActive(false);
            }
        }
    }


    // ─── Detective Diary ──────────────────────────────────────────────────────

    /// <summary>
    /// Logs a discovered physical evidence item into the Book of Detective (Diary).
    /// </summary>
    public void AddClueDiscoveryToDiary(string clueId)
    {
        if (string.IsNullOrEmpty(clueId)) return;
        string key = "clue_discovery_" + clueId;
        if (loggedConnections.Contains(key)) return;

        ClueData clue = null;
        if (clueLookup.ContainsKey(clueId))
            clue = clueLookup[clueId];
        else
            clue = clueDatabase.Find(c => c.id == clueId);

        if (clue == null) return;

        string locationText = !string.IsNullOrEmpty(clue.discoveryLocation)
            ? $"<i><color=#554433>Location: {clue.discoveryLocation}</color></i>\n\n"
            : "";

        string noteText = !string.IsNullOrEmpty(clue.detectiveNotes)
            ? $"\n\n<b><color=#8B0000>Rajappan's Note:</color></b> \"{clue.detectiveNotes}\""
            : "";

        string entry = $"<b><color=#7A2E12>─── [EVIDENCE DOSSIER] ───</color></b>\n" +
                       $"<b><color=#1A1A1A>{clue.displayName.ToUpper()}</color></b>\n\n" +
                       locationText +
                       $"{clue.detailedTranscript}" +
                       noteText;

        AddDiaryEntry(key, entry);
    }

    /// <summary>
    /// Logs a new narrative entry to the detective diary (deduplication-safe).
    /// </summary>
    private void AddDiaryEntry(string key, string narrativeEntry)
    {
        if (loggedConnections.Contains(key)) return;
        loggedConnections.Add(key);
        lastEvaluatedNewDeductionId = key;
        string timestamp = $"<color=#9A8860>[{System.DateTime.Now:HH:mm}]</color>\n";
        diaryEntries.Add(timestamp + narrativeEntry); // append to end of book

        // Forward confirmed deductions and meaningful connection observations (never raw clue logs) to DiaryManager
        if (!string.IsNullOrEmpty(key) && !key.StartsWith("clue_discovery_") && !string.IsNullOrEmpty(narrativeEntry))
        {
            DiaryManager.EnsureInstance();
            if (DiaryManager.Instance != null)
            {
                if (key.StartsWith("conn_"))
                    DiaryManager.Instance.RecordConnectionObservation(key, narrativeEntry);
                else
                    DiaryManager.Instance.RecordDeductionEntry(key, narrativeEntry);
            }
        }
        
        // Auto-turn to the last page when a new entry is added so player sees it
        int maxPages = Mathf.Max(1, Mathf.CeilToInt(diaryEntries.Count / 2f));
        diaryCurrentPage = maxPages - 1;

        RefreshDiaryDisplay();
    }

    private void RefreshDiaryDisplay()
    {
        if (notebookLogText != null)
        {
            if (diaryEntries.Count == 0)
            {
                notebookLogText.text = "<b><color=#D4AF37>─── BOOK OF DETECTIVE ───</color></b>\n\n<color=#888888><i>No case entries recorded yet. Investigate the estate to discover physical evidence and clues...</i></color>";
            }
            else
            {
                notebookLogText.text = string.Join("\n\n<color=#D4AF37>───────────────────────────</color>\n\n", diaryEntries);
            }
        }

        if (diaryLeftPageText == null || diaryRightPageText == null) return;

        int totalItems = diaryEntries.Count;
        int maxPages = Mathf.Max(1, Mathf.CeilToInt(totalItems / 2f));

        // Ensure current page is valid
        if (diaryCurrentPage < 0) diaryCurrentPage = 0;
        if (diaryCurrentPage >= maxPages) diaryCurrentPage = maxPages - 1;

        // Left Page Content (Index: currentPage * 2)
        int leftIndex = diaryCurrentPage * 2;
        if (leftIndex < totalItems)
        {
            diaryLeftPageText.text = diaryEntries[leftIndex] + $"\n\n<align=center><size=13><color=#8B7355>— Page {leftIndex + 1} of {Mathf.Max(1, totalItems)} —</color></size></align>";
        }
        else if (leftIndex == 0)
        {
            diaryLeftPageText.text = "<b><color=#4A3823>─── BOOK OF DETECTIVE ───</color></b>\n\n<color=#665544><i>No entries recorded yet. Investigate the estate and store clues [F] to document evidence here...</i></color>";
        }
        else
        {
            diaryLeftPageText.text = "";
        }

        // Right Page Content (Index: currentPage * 2 + 1)
        int rightIndex = leftIndex + 1;
        if (rightIndex < totalItems)
        {
            diaryRightPageText.text = diaryEntries[rightIndex] + $"\n\n<align=center><size=13><color=#8B7355>— Page {rightIndex + 1} of {Mathf.Max(1, totalItems)} —</color></size></align>";
        }
        else
        {
            diaryRightPageText.text = ""; // blank page
        }

        // Accusation overlay on rightmost page if present
        if (!string.IsNullOrEmpty(accusedSuspectId) && diaryCurrentPage == maxPages - 1)
        {
            string suspName = clueLookup.ContainsKey(accusedSuspectId) ? clueLookup[accusedSuspectId].displayName : accusedSuspectId;
            string accuseStr = $"\n\n<color=#FF4444><b>⚖ FORMAL ACCUSATION:</b></color>\nDetective Rajappan formally accuses <b>{suspName}</b> as the prime suspect in this murder.\n";
            
            if (rightIndex < totalItems)
            {
                diaryRightPageText.text += accuseStr;
            }
            else if (leftIndex < totalItems)
            {
                // If right page is blank, put it on left page
                diaryLeftPageText.text += accuseStr;
            }
        }

        // Update button interactability
        if (diaryPrevBtn != null) diaryPrevBtn.interactable = (diaryCurrentPage > 0);
        if (diaryNextBtn != null) diaryNextBtn.interactable = (diaryCurrentPage < maxPages - 1);
    }

    public void TurnPagePrev()
    {
        if (diaryCurrentPage > 0)
        {
            diaryCurrentPage--;
            RefreshDiaryDisplay();
        }
    }

    public void TurnPageNext()
    {
        int maxPages = Mathf.Max(1, Mathf.CeilToInt(diaryEntries.Count / 2f));
        if (diaryCurrentPage < maxPages - 1)
        {
            diaryCurrentPage++;
            RefreshDiaryDisplay();
        }
    }

    /// <summary>
    /// Returns correctness % for a board: (correct connections made / total connections made) * 100
    /// </summary>
    public float GetBoardCorrectnessPercent(int boardIndex)
    {
        List<string[]> connList = (boardIndex == activeBoardIndex)
            ? GetActiveConnectionsList()
            : boardStates[boardIndex].connections;

        if (connList.Count == 0) return 0f;

        int correctCount = 0;
        foreach (var conn in connList)
        {
            if (IsConnectionCorrectForActiveBoard(conn[0], conn[1], boardIndex))
                correctCount++;
        }
        return (float)correctCount / connList.Count * 100f;
    }

    /// <summary>
    /// Returns true if all 3 primary boards (0,1,2) are at ≥60% correctness.
    /// </summary>
    private bool CheckFourthBoardUnlockCondition()
    {
        for (int i = 0; i < 3; i++)
        {
            if (GetBoardCorrectnessPercent(i) < 60f) return false;
        }
        return true;
    }

    /// <summary>
    /// Unlocks the 4th board (Youngest Son) visually and functionally.
    /// </summary>
    private void UnlockFourthBoard()
    {
        if (isFourthBoardUnlocked) return;
        isFourthBoardUnlocked = true;

        // Reveal the 4th button completely
        if (fourthSwitchBtnObj != null)
        {
            fourthSwitchBtnObj.SetActive(true);
        }

        // Update border to gold
        if (fourthSwitchBtnBorder != null)
        {
            fourthSwitchBtnBorder.effectColor = new Color(0.85f, 0.65f, 0.13f, 1f);
        }

        // Update the 4th button's avatar frame image to show Youngest Son
        GameObject switchBtn3 = switcherContainer?.transform.Find("SwitchBtn_3")?.gameObject;
        if (switchBtn3 != null)
        {
            // Update avatar image
            Transform avatarFrame = switchBtn3.transform.Find("AvatarFrame");
            if (avatarFrame != null)
            {
                Image frameImg = avatarFrame.GetComponent<Image>();
                if (frameImg != null)
                {
                    frameImg.sprite = LoadSpriteSecure("youngest_son");
                    frameImg.color = Color.white;
                }

                Button btn = avatarFrame.GetComponent<Button>();
                if (btn != null)
                {
                    btn.interactable = true;
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => SwitchBoard(3));
                }
            }

            // Update label text
            Transform lblObj = switchBtn3.transform.Find("Label");
            if (lblObj != null)
            {
                TextMeshProUGUI lbl = lblObj.GetComponent<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.text = "AKHIL\n(YOUNGEST)";
                    lbl.color = Color.white;
                }
            }
        }

        // Animate a brief scale bounce on the 4th button
        if (fourthSwitchBtnObj != null)
        {
            StartCoroutine(AnimateUnlockBounce(fourthSwitchBtnObj));
        }

        // Add diary entry
        AddDiaryEntry("fourth_board_unlocked",
            "<color=#FFD700><b>🔓 NEW SUSPECT EMERGES:</b></color>\n" +
            "The pattern of evidence across three board investigations has revealed a hidden fourth suspect. " +
            "Someone has been pulling strings from behind the scenes. A new board has been unlocked — " +
            "<b>Akhil Rajappan (Youngest Son)</b>. The web of deception runs deeper than it appeared...");

        ShowToast("A new suspect has emerged! The Youngest Son board is now unlocked.");
        EnsureReactionTrigger().NotifySuspectUnlocked("YoungestSonPhoto", 3);
    }

    private System.Collections.IEnumerator AnimateUnlockBounce(GameObject target)
    {
        if (target == null) yield break;
        RectTransform rect = target.GetComponent<RectTransform>();
        if (rect == null) yield break;

        float elapsed = 0f;
        float duration = 0.5f;
        Vector3 baseScale = rect.localScale;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float punch = Mathf.Sin(t * Mathf.PI * 2.5f) * (1f - t);
            rect.localScale = baseScale * (1f + punch * 0.35f);
            yield return null;
        }
        rect.localScale = baseScale;
    }

    /// <summary>
    /// Player formally accuses a suspect. Called when ACCUSE button is clicked.
    /// </summary>
    public void AccuseSuspect(string suspectId)
    {
        if (accusedSuspectId == suspectId)
        {
            // Clicking again clears the accusation
            accusedSuspectId = "";
            for (int i = 0; i < boardStates.Count; i++) boardStates[i].accusedSuspectId = "";

            string name = clueLookup.ContainsKey(suspectId) ? clueLookup[suspectId].displayName : suspectId;
            AddDiaryEntry("clear_accuse_" + suspectId,
                $"<color=#FF9999>The accusation against <b>{name}</b> has been withdrawn. The investigation continues...</color>");
            ShowToast($"Accusation against {name} cleared.");
        }
        else
        {
            // Clear old accusation
            if (!string.IsNullOrEmpty(accusedSuspectId))
            {
                string oldKey = "accuse_" + accusedSuspectId;
                loggedConnections.Remove(oldKey); // Allow re-logging accusation
            }

            accusedSuspectId = suspectId;
            for (int i = 0; i < boardStates.Count; i++) boardStates[i].accusedSuspectId = suspectId;

            string suspName = clueLookup.ContainsKey(suspectId) ? clueLookup[suspectId].displayName : suspectId;
            AddDiaryEntry("accuse_" + suspectId,
                $"<color=#FF4444><b>⚖ FORMAL ACCUSATION FILED:</b></color>\n" +
                $"Detective Rajappan formally accuses <b>{suspName}</b>. All evidence gathered points to this individual as the prime suspect in the murder of Mr. Rajappan.");
            ShowToast($"You have formally accused: {suspName}!");
        }

        // Update accuse button visuals
        UpdateAccuseButtonVisuals();

        // Check for victory
        EvaluateVictory();

        RefreshDiaryDisplay();
        SaveDetectiveBoard();
    }

    private void UpdateAccuseButtonVisuals()
    {
        if (finalAccuseBtnObj == null) return;

        bool isAccused = (!string.IsNullOrEmpty(accusedSuspectId) && accusedSuspectId == snappedSuspectId);
        
        Image btnImg = finalAccuseBtnObj.GetComponent<Image>();
        if (btnImg != null)
        {
            btnImg.color = isAccused
                ? new Color(0.8f, 0.1f, 0.1f, 1f)   // bright red = accused
                : new Color(0.35f, 0.1f, 0.1f, 0.85f); // dark red = not accused
        }

        if (finalAccuseTxt != null)
        {
            finalAccuseTxt.text = isAccused ? "✓ ACCUSED" : "ACCUSE";
        }
    }



    public void VerifyDeductions()
    {
        EvaluateAllBoardDeductions();

        VictoryEvaluationResult res = DetectiveCaseBridge.EvaluateVictory(
            runtimeAdapter,
            solvedDeductions,
            accusedSuspectId,
            alreadyTriggered: hasTriggeredVictory);

        if (res.isVictoryAchieved)
        {
            EvaluateVictory();
        }
        else if (!hasTriggeredVictory)
        {
            if (res.failureReason == "WRONG_ACCUSED_SUSPECT" || res.failureReason == "LEGACY_ACCUSATION_MISMATCH")
            {
                ShowToast("Detective: 'The evidence doesn't support this accusation. Look more carefully at the clues.'");
            }
            else
            {
                ShowToast("Detective: 'The board doesn't add up yet. Connect clues, then use the ACCUSE button to name the killer.'");
            }
        }
    }

    // --- Helper Clue Bag and Switching methods ---
    public Canvas GetHUDCanvas() { return hudCanvas.GetComponent<Canvas>(); }

    public bool IsPointInBag(Vector2 screenPoint)
    {
        if (isBagOpen && bagTray != null)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint(
                bagTray.GetComponent<RectTransform>(), 
                screenPoint, 
                null
            )) return true;
        }

        if (bagButtonObj != null)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint(
                bagButtonObj.GetComponent<RectTransform>(), 
                screenPoint, 
                null
            )) return true;
        }

        return false;
    }

    public void PutCardInBag(GameObject card)
    {
        if (card == null || bagContentPanel == null) return;

        // Suspect portraits and sticky notes must NEVER enter the clue bag
        if (card.name.EndsWith("Photo") || card.name.StartsWith("StickyNote"))
        {
            return;
        }

        card.transform.SetParent(bagContentPanel.transform, false);
        card.SetActive(true);
        
        // Hide Pin in bag
        Transform pin = card.transform.Find("Pin");
        if (pin != null) pin.gameObject.SetActive(false);

        // Show CardTitle in bag
        Transform cardTitle = card.transform.Find("CardTitle");
        if (cardTitle != null) cardTitle.gameObject.SetActive(true);
        
        // Setup sizing and layout element for horizontal scrolling shelf
        LayoutElement le = card.GetComponent<LayoutElement>();
        if (le == null) le = card.AddComponent<LayoutElement>();
        le.preferredWidth = 75f;
        le.preferredHeight = 90f;
        le.minWidth = 75f;
        le.minHeight = 90f;

        RectTransform rect = card.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(75f, 90f);
        rect.localScale = Vector3.one;
        rect.localPosition = new Vector3(rect.localPosition.x, rect.localPosition.y, 0f);

        DraggableItem drag = card.GetComponent<DraggableItem>();
        if (drag != null) drag.enabled = true;

        card.layer = bagContentPanel.layer;
        foreach (Transform child in card.transform)
        {
            child.gameObject.layer = bagContentPanel.layer;
        }
        
        UpdateBagCounter();

        if (temporarilyHiddenBag)
        {
            temporarilyHiddenBag = false;
            ToggleBag();
        }
    }

    public void PlaceCardOnBoard(GameObject card, Vector2 screenPoint)
    {
        GameObject boardCanvasObj = GetBoardObject();
        if (boardCanvasObj == null) return;
        
        RectTransform boardRect = boardCanvasObj.GetComponent<RectTransform>();
        
        // Check if card was pulled from Clue Bag
        bool wasInBag = card.transform.parent != null && card.transform.parent.name == "BagContent";
        
        card.transform.SetParent(boardCanvasObj.transform, false);
        RectTransform rect = card.GetComponent<RectTransform>();
        
        // Force anchors and pivot to center so positioned coordinates behave correctly on the board
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        
        rect.localScale = Vector3.one;

        // Restore card sizing
        if (card.name.EndsWith("Photo"))
        {
            rect.sizeDelta = new Vector2(140f, 175f);
        }
        else
        {
            rect.sizeDelta = new Vector2(95f, 115f);
        }
        
        // Show Pin and set as last sibling so it sits above the card
        Transform pin = card.transform.Find("Pin");
        if (pin != null)
        {
            pin.gameObject.SetActive(true);
            pin.SetAsLastSibling();
        }

        // Hide CardTitle on the corkboard for clean visual appearance like before
        Transform cardTitle = card.transform.Find("CardTitle");
        if (cardTitle != null) cardTitle.gameObject.SetActive(false);
        
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            boardRect, 
            screenPoint, 
            null, 
            out Vector2 localPoint
        ))
        {
            rect.anchoredPosition = localPoint;
        }
        
        // Clamp to board limits
        float halfWidth = rect.rect.width / 2f;
        float halfHeight = rect.rect.height / 2f;
        float canvasWidth = boardRect.rect.width;
        float canvasHeight = boardRect.rect.height;
        
        Vector3 localPos = rect.localPosition;
        localPos.x = Mathf.Clamp(localPos.x, -canvasWidth/2f + halfWidth, canvasWidth/2f - halfWidth);
        localPos.y = Mathf.Clamp(localPos.y, -canvasHeight/2f + halfHeight, canvasHeight/2f - halfHeight);
        localPos.z = 0f; // Reset Z depth to lie flat on the board
        rect.localPosition = localPos;
        rect.anchoredPosition = new Vector2(localPos.x, localPos.y);

        // Save into board state
        if (activeBoardIndex >= 0 && activeBoardIndex < boardStates.Count)
        {
            boardStates[activeBoardIndex].placedCardPositions[card.name] = rect.anchoredPosition;
        }
        
        // Check final suspect snapping
        DraggableItem item = card.GetComponent<DraggableItem>();
        if (item != null)
        {
            CheckFinalSuspectSnap(item);
        }
        
        UpdateBagCounter();

        if (ConnectionManager.Instance != null)
        {
            ConnectionManager.Instance.UpdateConnections();
        }
        
        EvaluateAllBoardDeductions();

        if (wasInBag)
        {
            bool isCorrect = IsCardCorrectForBoard(card.name, activeBoardIndex);
            if (isCorrect)
            {
                if (correctAudioSource != null) correctAudioSource.Play();
            }
            else
            {
                if (wrongAudioSource != null) wrongAudioSource.Play();
            }
        }

        if (temporarilyHiddenBag)
        {
            temporarilyHiddenBag = false;
        }

        IsCardDragging = false;
        reactionTrigger?.NotifyBoardInteraction();

        SaveDetectiveBoard();
    }

    public static bool DoesClueBelongToBoard(string clueId, int boardIndex)
    {
        if (string.IsNullOrEmpty(clueId)) return false;
        if (Instance != null && Instance.runtimeAdapter != null && Instance.runtimeAdapter.IsInitialized)
        {
            return Instance.runtimeAdapter.IsClueEligibleForBoard(clueId, boardIndex, Instance.isFourthBoardUnlocked);
        }
        switch (boardIndex)
        {
            case 0: return clueId.StartsWith("B_") || clueId == "EldestSonPhoto";
            case 1: return (clueId.StartsWith("M_") && !clueId.StartsWith("MM_")) || clueId == "MaidPhoto";
            case 2: return clueId.StartsWith("MM_") || clueId == "ManagerPhoto";
            case 3: return clueId.StartsWith("Y_") || clueId == "YoungestSonPhoto";
            default: return false;
        }
    }

    public bool IsCardCorrectForBoard(string cardId, int boardIndex)
    {
        if (cardId.StartsWith("StickyNote")) return true;
        if (runtimeAdapter != null && runtimeAdapter.IsInitialized)
        {
            return runtimeAdapter.IsClueOwnedByBoard(cardId, boardIndex);
        }
        return DoesClueBelongToBoard(cardId, boardIndex);
    }

    public void ToggleBag()
    {
        isBagOpen = !isBagOpen;
        if (bagToggleCoroutine != null) StopCoroutine(bagToggleCoroutine);
        bagToggleCoroutine = StartCoroutine(AnimateBag(isBagOpen ? 60f : -150f));

        if (bagButtonAnimCoroutine != null) StopCoroutine(bagButtonAnimCoroutine);
        if (bagButtonObj != null)
        {
            bagButtonAnimCoroutine = StartCoroutine(AnimateBagButton(isBagOpen));
        }
    }

    private System.Collections.IEnumerator AnimateBag(float targetY)
    {
        RectTransform rect = bagTray.GetComponent<RectTransform>();
        float startY = rect.anchoredPosition.y;
        float elapsed = 0f;
        float duration = 0.25f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            t = t * t * (3f - 2f * t); // Smoothstep

            float y = Mathf.Lerp(startY, targetY, t);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);

            yield return null;
        }
        rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, targetY);
        bagToggleCoroutine = null;
    }

    public void SetSwitcherOpen(bool open)
    {
        isSwitcherOpen = open;
        if (switcherContainer != null)
        {
            switcherContainer.SetActive(open);
        }
        if (openSwitcherBtnObj != null)
        {
            openSwitcherBtnObj.SetActive(!open);
        }
    }

    public void ToggleSwitcher()
    {
        SetSwitcherOpen(!isSwitcherOpen);
    }

    public void ToggleNotebook()
    {
        DiaryUIController diaryUI = hudCanvas != null
            ? hudCanvas.GetComponentInChildren<DiaryUIController>(true)
            : null;
        if (diaryUI == null)
            diaryUI = FindFirstObjectByType<DiaryUIController>(FindObjectsInactive.Include);

        if (diaryUI != null)
        {
            if (diaryUI.IsPanelVisible())
                diaryUI.CloseDiary();
            else
                diaryUI.ShowDiaryPanel();
            return;
        }

        isNotebookOpen = !isNotebookOpen;
        if (notebookToggleCoroutine != null) StopCoroutine(notebookToggleCoroutine);
        
        if (isNotebookOpen && notebookPanel != null)
        {
            ScrollRect scrollRect = notebookPanel.GetComponentInChildren<ScrollRect>();
            if (scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }
        
        float targetScale = isNotebookOpen ? 1f : 0f;
        float targetAlpha = isNotebookOpen ? 1f : 0f;
        notebookToggleCoroutine = StartCoroutine(AnimateNotebook(targetScale, targetAlpha));
    }

    private System.Collections.IEnumerator AnimateNotebook(float targetScale, float targetAlpha)
    {
        if (notebookPanel == null) yield break;
        RectTransform rect = notebookPanel.GetComponent<RectTransform>();
        if (notebookCanvasGroup == null)
        {
            notebookCanvasGroup = notebookPanel.GetComponent<CanvasGroup>();
            if (notebookCanvasGroup == null) notebookCanvasGroup = notebookPanel.AddComponent<CanvasGroup>();
        }
        
        Vector3 startScale = rect.localScale;
        Vector3 targetScaleVec = new Vector3(targetScale, targetScale, 1f);
        float startAlpha = notebookCanvasGroup.alpha;
        float elapsed = 0f;
        float duration = 0.2f;
        
        notebookCanvasGroup.blocksRaycasts = isNotebookOpen;

        if (isNotebookOpen)
        {
            ScrollRect scrollRect = notebookPanel.GetComponentInChildren<ScrollRect>();
            if (scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }
        
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            t = t * t * (3f - 2f * t); // Smoothstep
            
            rect.localScale = Vector3.Lerp(startScale, targetScaleVec, t);
            notebookCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);

            if (isNotebookOpen)
            {
                ScrollRect scrollRect = notebookPanel.GetComponentInChildren<ScrollRect>();
                if (scrollRect != null)
                {
                    scrollRect.verticalNormalizedPosition = 1f;
                }
            }
            yield return null;
        }
        
        rect.localScale = targetScaleVec;
        notebookCanvasGroup.alpha = targetAlpha;
        notebookCanvasGroup.blocksRaycasts = isNotebookOpen;

        if (isNotebookOpen)
        {
            ScrollRect scrollRect = notebookPanel.GetComponentInChildren<ScrollRect>();
            if (scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }
        
        notebookToggleCoroutine = null;
    }

    public void UpdateBagCounter()
    {
        if (bagCounterText != null && bagContentPanel != null)
        {
            int count = 0;
            for (int i = 0; i < bagContentPanel.transform.childCount; i++)
            {
                Transform child = bagContentPanel.transform.GetChild(i);
                if (child.gameObject.activeSelf && 
                    !child.name.EndsWith("Photo") && 
                    !child.name.StartsWith("StickyNote") &&
                    DoesClueBelongToBoard(child.name, activeBoardIndex))
                {
                    count++;
                }
            }
            bool allowAll = showAllCluesForTesting || TestModeUnlockAllClues;
            int validCount = 0;
            for (int i = 0; i < bagContentPanel.transform.childCount; i++)
            {
                Transform child = bagContentPanel.transform.GetChild(i);
                if (child.gameObject.activeSelf && 
                    !child.name.EndsWith("Photo") && 
                    !child.name.StartsWith("StickyNote") &&
                    DoesClueBelongToBoard(child.name, activeBoardIndex))
                {
                    if (allowAll || ClueManager.IsClueDiscovered(child.name))
                    {
                        validCount++;
                    }
                }
            }
            bagCounterText.text = validCount.ToString();
            bagCounterText.transform.parent.gameObject.SetActive(validCount > 0);
        }
    }

    public void SwitchBoard(int targetIndex)
    {
        if (targetIndex == activeBoardIndex) return;

        // Block switching to 4th board if it's not unlocked yet
        if (targetIndex == 3 && !isFourthBoardUnlocked)
        {
            ShowToast("This board is locked. Solve more clues on the other boards first!");
            return;
        }

        SaveBoardState(activeBoardIndex);
        isRestoringBoardState = true;
        try
        {
            ClearBoard();
            activeBoardIndex = targetIndex;
            LoadBoardState(activeBoardIndex);
        }
        finally
        {
            isRestoringBoardState = false;
        }
        UpdateSwitcherHighlights();
        EvaluateAllBoardDeductions();
        UpdateAccuseButtonVisuals(); // Refresh accuse button states after board switch
        RefreshDiaryDisplay();
        SaveDetectiveBoardToDisk();

        ShowToast($"Switched to {GetSuspectDisplayName(boardStates[targetIndex].suspectId)}'s board.");
        EnsureReactionTrigger().NotifySuspectSwitched(GetActiveSuspectId(), activeBoardIndex);
    }

    private void SaveBoardState(int index)
    {
        if (index < 0 || index >= boardStates.Count) return;
        
        BoardState state = boardStates[index];
        state.placedCardPositions.Clear();
        state.connections.Clear();
        state.accusedSuspectId = accusedSuspectId;

        GameObject boardCanvasObj = GetBoardObject();
        if (boardCanvasObj != null)
        {
            for (int i = 0; i < boardCanvasObj.transform.childCount; i++)
            {
                Transform child = boardCanvasObj.transform.GetChild(i);
                DraggableItem dragItem = child.GetComponent<DraggableItem>();
                if (dragItem != null && child.gameObject.activeSelf)
                {
                    RectTransform rect = child.GetComponent<RectTransform>();
                    state.placedCardPositions[child.name] = rect.anchoredPosition;
                }
            }
        }

        state.connections = GetActiveConnectionsList();
        SaveDetectiveBoardToDisk();
    }

    // ==================================================
    // PERSISTENT SAVE & LOAD SYSTEM
    // ==================================================

    private const string SAVE_KEY = "DetectiveBoardSaveData";

    public void SaveDetectiveBoard()
    {
        SaveBoardState(activeBoardIndex);
        SaveDetectiveBoardToDisk();
    }

    private void SaveDetectiveBoardToDisk()
    {
        DetectiveBoardSaveData data = new DetectiveBoardSaveData
        {
            activeBoardIndex = activeBoardIndex,
            isFourthBoardUnlocked = isFourthBoardUnlocked,
            globalAccusedSuspectId = accusedSuspectId,
            discoveredClues = new List<string>(ClueManager.GetDiscoveredClues()),
            diaryEntries = new List<string>(diaryEntries),
            loggedConnections = new List<string>(loggedConnections),
            solvedDeductions = new List<string>(solvedDeductions)
        };

        for (int i = 0; i < boardStates.Count; i++)
        {
            BoardState bs = boardStates[i];
            SavedBoardState sbs = new SavedBoardState
            {
                suspectId = bs.suspectId,
                accusedSuspectId = bs.accusedSuspectId
            };

            foreach (var kvp in bs.placedCardPositions)
            {
                sbs.placedCards.Add(new SavedCardPosition
                {
                    cardId = kvp.Key,
                    x = kvp.Value.x,
                    y = kvp.Value.y
                });
            }

            foreach (var conn in bs.connections)
            {
                if (conn != null && conn.Length >= 2)
                {
                    sbs.connections.Add(new SavedConnection
                    {
                        cardA = conn[0],
                        cardB = conn[1]
                    });
                }
            }

            data.boards.Add(sbs);
        }

        string json = JsonUtility.ToJson(data, true);
        PlayerPrefs.SetString(SAVE_KEY, json);
        PlayerPrefs.Save();
    }

    public bool LoadDetectiveBoard()
    {
        if (!PlayerPrefs.HasKey(SAVE_KEY))
            return false;

        string json = PlayerPrefs.GetString(SAVE_KEY);
        if (string.IsNullOrEmpty(json))
            return false;

        try
        {
            DetectiveBoardSaveData data = JsonUtility.FromJson<DetectiveBoardSaveData>(json);
            if (data == null || data.boards == null || data.boards.Count == 0)
                return false;

            activeBoardIndex = Mathf.Clamp(data.activeBoardIndex, 0, 3);
            isFourthBoardUnlocked = data.isFourthBoardUnlocked;
            accusedSuspectId = data.globalAccusedSuspectId;

            HashSet<string> legacyIgnore = new HashSet<string> {
                "Diary", "LandRecord", "PoisonVial", "Letter", "WillDraft", "TeaCup", "PhotoEvidence", "RegistryLog", "BribeEnvelope", "StainedApron"
            };

            if (data.discoveredClues != null)
            {
                foreach (string clue in data.discoveredClues)
                {
                    if (!legacyIgnore.Contains(clue))
                    {
                        ClueManager.RecordClueDiscovered(clue);
                    }
                }
            }

            if (data.diaryEntries != null) diaryEntries = new List<string>(data.diaryEntries);
            if (data.loggedConnections != null) loggedConnections = new HashSet<string>(data.loggedConnections);
            if (data.solvedDeductions != null) solvedDeductions = new HashSet<string>(data.solvedDeductions);

            boardStates.Clear();
            for (int i = 0; i < data.boards.Count; i++)
            {
                SavedBoardState sbs = data.boards[i];
                BoardState bs = new BoardState
                {
                    suspectId = sbs.suspectId,
                    accusedSuspectId = sbs.accusedSuspectId
                };

                foreach (var card in sbs.placedCards)
                {
                    if (!card.cardId.StartsWith("StickyNote") && !legacyIgnore.Contains(card.cardId))
                    {
                        if (DoesClueBelongToBoard(card.cardId, i))
                        {
                            bs.placedCardPositions[card.cardId] = new Vector2(card.x, card.y);
                        }
                    }
                }

                foreach (var conn in sbs.connections)
                {
                    if (!legacyIgnore.Contains(conn.cardA) && !legacyIgnore.Contains(conn.cardB))
                    {
                        bs.connections.Add(new string[] { conn.cardA, conn.cardB });
                    }
                }

                boardStates.Add(bs);
            }

            while (boardStates.Count < 4)
            {
                string sId = (boardStates.Count == 0) ? "EldestSonPhoto" :
                             (boardStates.Count == 1) ? "MaidPhoto" :
                             (boardStates.Count == 2) ? "ManagerPhoto" : "YoungestSonPhoto";
                boardStates.Add(new BoardState { suspectId = sId });
            }

            return true;
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[DetectiveGameManager] Error loading board save: {ex.Message}");
            return false;
        }
    }

    public void ResetDetectiveBoardSave()
    {
        PlayerPrefs.DeleteKey(SAVE_KEY);
        PlayerPrefs.Save();
        ClueManager.ClearDiscoveredClues();
        hasTriggeredVictory = false;
        EnsureReactionTrigger().NotifyInvestigationRestarted();
        ShowToast("Detective board save reset.");
    }

    // ==================================================
    // TESTING & DEBUG OPTION
    // ==================================================

    public void ToggleTestMode()
    {
        showAllCluesForTesting = !showAllCluesForTesting;
        TestModeUnlockAllClues = showAllCluesForTesting;
        UpdateCardVisibilityState();
        UpdateTestModeButtonVisuals();

        if (showAllCluesForTesting)
        {
            ShowToast("<color=#FFD700><b>TEST MODE ON:</b></color> All clues unlocked for testing!");
        }
        else
        {
            ShowToast("<color=#88FF88><b>NORMAL MODE:</b></color> Showing only picked & stored clues.");
        }
    }

    private void CreateTestModeButton(Transform hudParent)
    {
        if (hudParent == null) return;
        Transform existing = hudParent.Find("TestModeToggleBtn");
        if (existing != null)
        {
            testModeBtnObj = existing.gameObject;
            testModeBtnText = testModeBtnObj.GetComponentInChildren<TextMeshProUGUI>();
            Button btn = testModeBtnObj.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(ToggleTestMode);
            }
        }
        else
        {
            testModeBtnObj = new GameObject("TestModeToggleBtn");
            testModeBtnObj.transform.SetParent(hudParent, false);

            RectTransform rt = testModeBtnObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-160f, -20f);
            rt.sizeDelta = new Vector2(165f, 32f);

            Image img = testModeBtnObj.AddComponent<Image>();
            img.color = new Color(0.12f, 0.10f, 0.08f, 0.92f);

            UIOutline outline = testModeBtnObj.AddComponent<UIOutline>();
            outline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.8f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            Button btn = testModeBtnObj.AddComponent<Button>();
            btn.onClick.AddListener(ToggleTestMode);

            GameObject txtObj = new GameObject("BtnText");
            txtObj.transform.SetParent(testModeBtnObj.transform, false);
            RectTransform txtRt = txtObj.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.sizeDelta = Vector2.zero;

            testModeBtnText = txtObj.AddComponent<TextMeshProUGUI>();
            testModeBtnText.alignment = TextAlignmentOptions.Center;
            testModeBtnText.fontSize = 11.5f;
            testModeBtnText.fontStyle = FontStyles.Bold;
        }

        UpdateTestModeButtonVisuals();
    }

    public void UpdateTestModeButtonVisuals()
    {
        if (testModeBtnText != null)
        {
            bool isTest = showAllCluesForTesting || TestModeUnlockAllClues;
            testModeBtnText.text = isTest ? "<color=#FFD700>TEST: ALL CLUES (ON)</color>" : "<color=#AAAAAA>CLUES: FOUND ONLY</color>";
        }
    }

    private void OnDisable()
    {
        SaveDetectiveBoard();
    }

    private void OnApplicationQuit()
    {
        SaveDetectiveBoard();
    }

    private void ClearBoard()
    {
        if (ConnectionManager.Instance != null)
        {
            Pin[] allPins = FindObjectsOfType<Pin>();
            foreach (Pin p in allPins)
            {
                p.ClearAllConnections();
            }

            ConnectionManager.Instance.ClearAllConnectionsImmediate();

            ConnectionLine[] lines = FindObjectsOfType<ConnectionLine>();
            foreach (ConnectionLine line in lines)
            {
                if (line != null) Destroy(line.gameObject);
            }
        }

        GameObject boardCanvasObj = GetBoardObject();
        if (boardCanvasObj != null)
        {
            for (int i = 0; i < boardCanvasObj.transform.childCount; i++)
            {
                Transform child = boardCanvasObj.transform.GetChild(i);
                if (child.name.StartsWith("StickyNote") ||
                    child.name == "WoodFrameBorder" ||
                    child.name == "BoardTitle" ||
                    child.name == "SuspectSwitchers" ||
                    child.name == "SwitcherToggleTab" ||
                    child.name.StartsWith("TempRedStringUI") ||
                    child.name.StartsWith("RedStringConnection_"))
                {
                    continue;
                }
                child.gameObject.SetActive(false);
            }
        }

        if (bagContentPanel != null)
        {
            for (int i = 0; i < bagContentPanel.transform.childCount; i++)
            {
                Transform child = bagContentPanel.transform.GetChild(i);
                child.gameObject.SetActive(false);
            }
        }
    }

    private void LoadBoardState(int index)
    {
        if (index < 0 || index >= boardStates.Count) return;

        isRestoringBoardState = true;
        try
        {
            BoardState state = boardStates[index];
            accusedSuspectId = state.accusedSuspectId;

            // Restore cards and handle uniqueness/visibility across all boards
            UpdateCardVisibilityState();

            // Restore connections (iterate over a copy without re-saving mid-restore)
            if (ConnectionManager.Instance != null && state.connections != null)
            {
                List<string[]> connectionsCopy = new List<string[]>(state.connections);
                foreach (var conn in connectionsCopy)
                {
                    if (conn == null || conn.Length < 2) continue;
                    GameObject card1 = FindCardAnywhere(conn[0]);
                    GameObject card2 = FindCardAnywhere(conn[1]);
                    if (card1 != null && card2 != null)
                    {
                        Pin pin1 = card1.GetComponentInChildren<Pin>();
                        Pin pin2 = card2.GetComponentInChildren<Pin>();
                        if (pin1 != null && pin2 != null)
                        {
                            ConnectionManager.Instance.CreateConnection(pin1, pin2, false);
                        }
                    }
                }
            }

            if (bagTray != null)
            {
                ScrollRect sr = bagTray.GetComponent<ScrollRect>();
                if (sr != null) sr.horizontalNormalizedPosition = 0f;
            }

            UpdateBagCounter();
        }
        finally
        {
            isRestoringBoardState = false;
        }
    }

    private void UpdateSwitcherHighlights()
    {
        bool allowAll = showAllCluesForTesting || TestModeUnlockAllClues;
        var discovered = ClueManager.GetDiscoveredClues();

        for (int i = 0; i < switcherBorders.Count; i++)
        {
            if (switcherBorders[i] != null)
            {
                switcherBorders[i].enabled = (i == activeBoardIndex);
                switcherBorders[i].effectColor = (i == activeBoardIndex)
                    ? new Color(1f, 0.85f, 0.15f, 1f)
                    : new Color(0.4f, 0.4f, 0.4f, 0.5f);
            }

            if (i < switcherCountLabels.Count && switcherCountLabels[i] != null)
            {
                int count = 0;
                if (allowAll)
                {
                    if (runtimeAdapter != null && runtimeAdapter.IsInitialized)
                    {
                        var completeClues = runtimeAdapter.GetCompleteClues();
                        for (int cIdx = 0; cIdx < completeClues.Count; cIdx++)
                        {
                            var c = completeClues[cIdx];
                            if (c != null && !c.isSuspect &&
                                runtimeAdapter.IsClueVisibleOnBoard(c.clueId, i, isFourthBoardUnlocked, isDiscovered: false, testModeUnlockAll: true))
                            {
                                count++;
                            }
                        }
                    }
                    else
                    {
                        count = 15;
                    }
                }
                else
                {
                    if (discovered != null)
                    {
                        foreach (string clueId in discovered)
                        {
                            if (DoesClueBelongToBoard(clueId, i)) count++;
                        }
                    }
                    if (i < boardStates.Count)
                    {
                        foreach (var kvp in boardStates[i].placedCardPositions)
                        {
                            if (!kvp.Key.EndsWith("Photo") && !kvp.Key.StartsWith("StickyNote") && DoesClueBelongToBoard(kvp.Key, i))
                            {
                                if (discovered == null || !discovered.Contains(kvp.Key)) count++;
                            }
                        }
                    }
                }

                if (count > 0)
                {
                    switcherCountLabels[i].text = $"<color=#FFD700><b>{count} CLUES</b></color>";
                }
                else
                {
                    switcherCountLabels[i].text = "<color=#888888>0 clues</color>";
                }
            }
        }

        GameObject titleObj = GameObject.Find("BoardTitle");
        if (titleObj != null)
        {
            TextMeshProUGUI titleTxt = titleObj.GetComponentInChildren<TextMeshProUGUI>();
            if (titleTxt != null)
            {
                string[] titles = {
                    "CASE FILE: VIKRAM RAJAPPAN (ELDEST SON)",
                    "CASE FILE: SREEJA (HOUSE MAID)",
                    "CASE FILE: MR. PILLAI (ESTATE MANAGER)",
                    "CASE FILE: AKHIL RAJAPPAN (YOUNGEST SON)"
                };
                if (runtimeAdapter != null && runtimeAdapter.IsInitialized &&
                    runtimeAdapter.TryGetSuspectByBoardIndex(activeBoardIndex, out SuspectDefinitionSO activeSuspect) &&
                    !string.IsNullOrEmpty(activeSuspect.boardTitle))
                {
                    titleTxt.text = activeSuspect.boardTitle;
                }
                else if (activeBoardIndex >= 0 && activeBoardIndex < titles.Length)
                {
                    titleTxt.text = titles[activeBoardIndex];
                }
            }
        }
    }

    private List<string[]> GetActiveConnectionsList()
    {
        List<string[]> list = new List<string[]>();
        if (ConnectionManager.Instance != null)
        {
            foreach (var conn in ConnectionManager.Instance.GetActiveConnections())
            {
                if (conn != null && conn.startPin != null && conn.endPin != null)
                {
                    list.Add(new string[] { conn.startPin.cardName, conn.endPin.cardName });
                }
            }
        }
        return list;
    }

    private void EvaluateAllBoardDeductions()
    {
        lastEvaluatedNewDeductionId = "";
        solvedDeductions.Clear();

        if (runtimeAdapter != null && runtimeAdapter.IsInitialized)
        {
            for (int i = 0; i < boardStates.Count; i++)
            {
                List<string[]> connList = (i == activeBoardIndex)
                    ? GetActiveConnectionsList()
                    : boardStates[i].connections;

                DetectiveCaseBridge.EvaluateBoardDeductions(
                    runtimeAdapter,
                    i,
                    connList,
                    solvedDeductions,
                    AddDiaryEntry);
            }

            if (!isFourthBoardUnlocked && CheckFourthBoardUnlockCondition())
            {
                UnlockFourthBoard();
            }

            RefreshDiaryDisplay();
            EvaluateVictory();
            return;
        }

        for (int i = 0; i < 4; i++)
        {
            List<string[]> connList = (i == activeBoardIndex)
                ? GetActiveConnectionsList()
                : boardStates[i].connections;

            foreach (var conn in connList)
            {
                string c1 = conn[0];
                string c2 = conn[1];

                bool Match(string clue, string suspect)
                {
                    return (c1 == clue && c2 == suspect) || (c2 == clue && c1 == suspect);
                }

                // ==========================================
                // Board 0: Eldest Son (Vikram)
                // ==========================================
                if (i == 0)
                {
                    if (Match("B_MC-1", "EldestSonPhoto"))
                    {
                        solvedDeductions.Add("b_mc_1");
                        AddDiaryEntry("b_mc_1",
                            "<color=#7EC8A0>VIKRAM'S BOARD:</color> The secret adoption papers in Rajappan's locker confirm that " +
                            "<b>Akhil is not a biological son</b>. Vikram held the legal proof to disinherit his brother.");
                    }
                    if (Match("B_MC-2", "EldestSonPhoto"))
                    {
                        solvedDeductions.Add("b_mc_2");
                        AddDiaryEntry("b_mc_2",
                            "<color=#7EC8A0>VIKRAM'S BOARD:</color> Vikram's diary reveals boiling hatred: " +
                            "'I despise him... I will make sure he is left with nothing.' Sibling rivalry fueled cold malice.");
                    }
                    if (Match("B_MC-3", "EldestSonPhoto"))
                    {
                        solvedDeductions.Add("b_mc_3");
                        AddDiaryEntry("b_mc_3",
                            "<color=#7EC8A0>VIKRAM'S BOARD:</color> The old photograph reveals that Rajappan's close associate was the " +
                            "<b>biological father of Akhil</b>. The family legacy was built on a stolen child.");
                    }
                    if (Match("B_MC-4", "EldestSonPhoto"))
                    {
                        solvedDeductions.Add("b_mc_4");
                        AddDiaryEntry("b_mc_4",
                            "<color=#7EC8A0>VIKRAM'S BOARD:</color> The bankruptcy notice proves Vikram's shop collapsed with ₹45 Lakhs in debt. " +
                            "He was facing imminent criminal insolvency unless he got his hands on the estate money.");
                    }
                    if (Match("B_MC-5", "EldestSonPhoto"))
                    {
                        solvedDeductions.Add("b_mc_5");
                        AddDiaryEntry("b_mc_5",
                            "<color=#7EC8A0>VIKRAM'S BOARD:</color> The lawyer's letter regarding the 50-50 inheritance split has its " +
                            "distribution clause torn away. Vikram wanted to prevent anyone from reading the true terms.");
                    }
                }

                // ==========================================
                // Board 1: Maid (Sreeja)
                // ==========================================
                if (i == 1)
                {
                    if (Match("M_MC-1", "MaidPhoto"))
                    {
                        solvedDeductions.Add("m_mc_1");
                        AddDiaryEntry("m_mc_1",
                            "<color=#C89EFF>SREEJA'S BOARD:</color> The letter from Sreeja's mother proves her father was Rajappan's cheated partner. " +
                            "Sreeja entered the mansion not as a simple maid, but to reclaim the stolen gold!");
                    }
                    if (Match("M_MC-2", "MaidPhoto"))
                    {
                        solvedDeductions.Add("m_mc_2");
                        AddDiaryEntry("m_mc_2",
                            "<color=#C89EFF>SREEJA'S BOARD:</color> The letter detailing her father's love confirms he was framed and destroyed " +
                            "by Rajappan. Generational grievance burned within her.");
                    }
                    if (Match("M_MC-3", "MaidPhoto"))
                    {
                        solvedDeductions.Add("m_mc_3");
                        AddDiaryEntry("m_mc_3",
                            "<color=#C89EFF>SREEJA'S BOARD:</color> The 1982 news clipping about 200 grams of looted gold reveals the true source " +
                            "of the Rajappan fortune — stolen alongside Sreeja's father.");
                    }
                    if (Match("M_MC-4", "MaidPhoto"))
                    {
                        solvedDeductions.Add("m_mc_4");
                        AddDiaryEntry("m_mc_4",
                            "<color=#C89EFF>SREEJA'S BOARD:</color> The family photograph with the father cut out demonstrates the bitter shame " +
                            "and poverty Sreeja endured because of Rajappan's betrayal.");
                    }
                    if (Match("M_MC-5", "MaidPhoto"))
                    {
                        solvedDeductions.Add("m_mc_5");
                        AddDiaryEntry("m_mc_5",
                            "<color=#C89EFF>SREEJA'S BOARD:</color> Mother's diary proves Rajappan took the gold, the land, and the partner's infant son. " +
                            "Sreeja knew the darkest secrets of this household.");
                    }
                }

                // ==========================================
                // Board 2: Manager (Pillai)
                // ==========================================
                if (i == 2)
                {
                    if (Match("MM_MC-1", "ManagerPhoto"))
                    {
                        solvedDeductions.Add("mm_mc_1");
                        AddDiaryEntry("mm_mc_1",
                            "<color=#FFA07A>PILLAI'S BOARD:</color> A knife and poison bottle hidden in his bag show Pillai was armed and ready to kill! " +
                            "Though the forensic poison in the tea differs, his deadly intent is unmasked.");
                    }
                    if (Match("MM_MC-2", "ManagerPhoto"))
                    {
                        solvedDeductions.Add("mm_mc_2");
                        AddDiaryEntry("mm_mc_2",
                            "<color=#FFA07A>PILLAI'S BOARD:</color> The investigative clipping on Rajappan's historical land fraud shows Pillai " +
                            "had assembled a dossier to bring his master down.");
                    }
                    if (Match("MM_MC-3", "ManagerPhoto"))
                    {
                        solvedDeductions.Add("mm_mc_3");
                        AddDiaryEntry("mm_mc_3",
                            "<color=#FFA07A>PILLAI'S BOARD:</color> Pillai's father's suicide note: 'Rajappan took our land with forged papers. Live to avenge us.' " +
                            "A son carrying out a father's dying wish.");
                    }
                    if (Match("MM_MC-4", "ManagerPhoto"))
                    {
                        solvedDeductions.Add("mm_mc_4");
                        AddDiaryEntry("mm_mc_4",
                            "<color=#FFA07A>PILLAI'S BOARD:</color> Pillai's research notes uncover that Rajappan took in the son of his co-conspirator. " +
                            "Pillai realized Akhil was living a lie.");
                    }
                    if (Match("MM_MC-5", "ManagerPhoto"))
                    {
                        solvedDeductions.Add("mm_mc_5");
                        AddDiaryEntry("mm_mc_5",
                            "<color=#FFA07A>PILLAI'S BOARD:</color> Rajappan's name struck out in thick red ink! A hit-list note marking the victim for death.");
                    }
                }

                // ==========================================
                // Board 3: Youngest Son (Akhil) — unlocked board
                // ==========================================
                if (i == 3)
                {
                    if (Match("Diary", "YoungestSonPhoto"))
                    {
                        solvedDeductions.Add("diary_youngest");
                        AddDiaryEntry("diary_youngest",
                            "<color=#FF9999>AKHIL'S BOARD:</color> The personal diary is damning. Dated weeks before the murder, " +
                            "Rajappan wrote that <b>Akhil</b> threatened him over gambling debts, warning he would disinherit him.");
                    }
                    if (Match("Letter", "YoungestSonPhoto"))
                    {
                        solvedDeductions.Add("letter_youngest");
                        AddDiaryEntry("letter_youngest",
                            "<color=#FF9999>AKHIL'S BOARD:</color> The adoption letter confirms: <b>Akhil has no legal birthright</b>. " +
                            "When he found this, murder was his only avenue to secure the wealth before being cast out.");
                    }
                    if (Match("PoisonVial", "YoungestSonPhoto"))
                    {
                        solvedDeductions.Add("poison_youngest");
                        AddDiaryEntry("poison_youngest",
                            "<color=#FF9999>AKHIL'S BOARD:</color> The Potassium Cyanide vial carries <b>Akhil's fingerprints</b>. " +
                            "He purchased the poison under an alias from a town chemist.");
                    }
                    if (Match("TeaCup", "YoungestSonPhoto"))
                    {
                        solvedDeductions.Add("teacup_youngest");
                        AddDiaryEntry("teacup_youngest",
                            "<color=#FF9999>AKHIL'S BOARD:</color> Forensic swabs from the tea cup handle reveal <b>Akhil's DNA</b>. " +
                            "He personally spiked his father's nightly tea and handed it to him. The true killer unmasked!");
                    }
                }
            }
        }

        // Check if 4th board should unlock
        if (!isFourthBoardUnlocked && CheckFourthBoardUnlockCondition())
        {
            UnlockFourthBoard();
        }

        RefreshDiaryDisplay();
        EvaluateVictory();
    }

    /// <summary>
    /// Checks win condition: all 10 clues solved AND Youngest Son is formally accused via ACCUSE button.
    /// </summary>
    private void EvaluateVictory()
    {
        VictoryEvaluationResult res = DetectiveCaseBridge.EvaluateVictory(
            runtimeAdapter,
            solvedDeductions,
            accusedSuspectId,
            alreadyTriggered: hasTriggeredVictory);

        if (res.isVictoryAchieved)
        {
            hasTriggeredVictory = true;
            if (victoryPanel != null && !victoryPanel.activeSelf)
            {
                victoryPanel.transform.SetAsLastSibling();
                victoryPanel.SetActive(true);

                string defaultStory = "<b>Case File: The Death of Mr. Rajappan — CLOSED</b>\n\n" +
                    "<b>The Truth:</b>\n" +
                    "Your detective board has laid bare the entire conspiracy. " +
                    "While Vikram (Eldest Son) broke into the safe to retrieve the will, Mr. Pillai (Manager) committed deed fraud, " +
                    "and Sreeja (the Maid) was bribed to leave the kitchen unattended — " +
                    "the true killer was <b>Akhil Rajappan, the Youngest Son</b>.\n\n" +
                    "Desperate to clear gambling debts and knowing he had no legal birthright, Akhil purchased cyanide, " +
                    "bribed the maid, and personally poisoned his father's nightly tea. " +
                    "The tea cup handle bore his DNA. The poison vial carried his fingerprints.\n\n" +
                    "<b>Congratulations, Detective Rajappan! The case is solved.</b>";

                if (victoryText != null)
                    victoryText.text = !string.IsNullOrWhiteSpace(res.victoryStory) ? res.victoryStory : defaultStory;
                ShowToast("Excellent work, Detective! Case Solved!");

                AddDiaryEntry("victory",
                    "<color=#FFD700><b>★ CASE CLOSED ★</b></color>\n" +
                    "The mystery of Mr. Rajappan's murder has been fully solved. " +
                    "Akhil Rajappan has been formally accused and all evidence conclusively proves his guilt. " +
                    "Justice will be served.");
            }
        }
    }



    private string GetSuspectDisplayName(string id)
    {
        if (id == "EldestSonPhoto") return "Vikram (Eldest Son)";
        if (id == "YoungestSonPhoto") return "Akhil (Youngest Son)";
        if (id == "ManagerPhoto") return "Mr. Pillai (Manager)";
        if (id == "MaidPhoto") return "Sreeja (Maid)";
        if (runtimeAdapter != null && runtimeAdapter.IsInitialized &&
            runtimeAdapter.TryGetSuspect(id, out SuspectDefinitionSO susp) &&
            !string.IsNullOrEmpty(susp.displayName))
        {
            return susp.displayName;
        }
        return id;
    }

    private System.Collections.IEnumerator AnimateBagButton(bool open)
    {
        RectTransform rect = bagButtonObj.GetComponent<RectTransform>();
        Image img = bagButtonObj.GetComponent<Image>();
        
        float elapsed = 0f;
        float duration = 0.3f;
        
        Vector3 startScale = rect.localScale;
        Vector3 targetScale = open ? new Vector3(1.05f, 1.05f, 1.05f) : Vector3.one;
        
        float startRotation = rect.localEulerAngles.z;
        if (startRotation > 180f) startRotation -= 360f;
        
        bool swapped = false;
        
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            
            float punch = Mathf.Sin(t * Mathf.PI);
            float scaleMultiplier = 1f + punch * 0.25f;
            
            rect.localScale = Vector3.Lerp(startScale, targetScale, t) * scaleMultiplier;
            
            float tilt = Mathf.Sin(t * Mathf.PI * 2f) * 12f * (open ? 1f : -1f);
            rect.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(startRotation, 0f, t) + tilt);
            
            if (t >= 0.5f && !swapped)
            {
                swapped = true;
                if (img != null)
                {
                    img.sprite = open ? bagOpenSprite : bagClosedSprite;
                }
            }
            
            yield return null;
        }
        
        rect.localScale = targetScale;
        rect.localEulerAngles = Vector3.zero;
        if (img != null)
        {
            img.sprite = open ? bagOpenSprite : bagClosedSprite;
        }
        
        bagButtonAnimCoroutine = null;
    }

    private GameObject FindCardAnywhere(string cardName)
    {
        GameObject boardObj = GetBoardObject();
        if (boardObj != null)
        {
            Transform t = boardObj.transform.Find(cardName);
            if (t != null) return t.gameObject;
        }
        
        if (bagContentPanel != null)
        {
            Transform t = bagContentPanel.transform.Find(cardName);
            if (t != null) return t.gameObject;
        }
        
        GameObject slotObj = GameObject.Find("FinalSuspectCard");
        if (slotObj != null)
        {
            Transform t = slotObj.transform.Find(cardName);
            if (t != null) return t.gameObject;
        }

        GameObject hudCanvasObj = GameObject.Find("HUDCanvas");
        if (hudCanvasObj != null)
        {
            Transform[] allTrans = hudCanvasObj.GetComponentsInChildren<Transform>(true);
            foreach (var tr in allTrans)
            {
                if (tr.name == cardName) return tr.gameObject;
            }
        }
        if (boardObj != null)
        {
            Transform[] allTrans = boardObj.GetComponentsInChildren<Transform>(true);
            foreach (var tr in allTrans)
            {
                if (tr.name == cardName) return tr.gameObject;
            }
        }

        return null;
    }

    private void UpdateCardVisibilityState()
    {
        GameObject boardCanvasObj = GetBoardObject();
        if (boardCanvasObj == null) return;

        BoardState activeState = (activeBoardIndex >= 0 && activeBoardIndex < boardStates.Count) 
            ? boardStates[activeBoardIndex] 
            : null;
        if (activeState == null) return;

        bool allowAll = showAllCluesForTesting || TestModeUnlockAllClues;

        // 1. Manage Suspect Portraits: ONLY the active suspect photo is on the corkboard
        string[] allSuspectIds = { "EldestSonPhoto", "MaidPhoto", "ManagerPhoto", "YoungestSonPhoto" };
        string activeSuspectId = (activeBoardIndex >= 0 && activeBoardIndex < allSuspectIds.Length) 
            ? allSuspectIds[activeBoardIndex] 
            : "EldestSonPhoto";

        foreach (string suspId in allSuspectIds)
        {
            GameObject suspCard = FindCardAnywhere(suspId);
            if (suspCard == null) continue;

            if (suspId == activeSuspectId)
            {
                suspCard.transform.SetParent(boardCanvasObj.transform, false);
                suspCard.SetActive(true);
                RectTransform rect = suspCard.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                if (activeState.placedCardPositions.ContainsKey(suspId))
                {
                    rect.anchoredPosition = activeState.placedCardPositions[suspId];
                }
                else
                {
                    rect.anchoredPosition = new Vector2(0f, 10f);
                }
                rect.sizeDelta = new Vector2(140f, 175f);
                rect.localScale = Vector3.one;
                rect.localPosition = new Vector3(rect.localPosition.x, rect.localPosition.y, 0f);

                Transform pin = suspCard.transform.Find("Pin");
                if (pin != null)
                {
                    pin.gameObject.SetActive(true);
                    pin.SetAsLastSibling();
                    RectTransform pRt = pin.GetComponent<RectTransform>();
                    if (pRt != null)
                    {
                        pRt.sizeDelta = new Vector2(26f, 26f);
                        pRt.anchoredPosition = new Vector2(0f, -8f);
                    }
                }

                string labelBgName = suspId.Replace("Photo", "Name_Bg");
                Transform labelBg = suspCard.transform.Find(labelBgName);
                if (labelBg != null) labelBg.gameObject.SetActive(true);
            }
            else if (suspId == accusedSuspectId && !string.IsNullOrEmpty(accusedSuspectId))
            {
                suspCard.SetActive(true);
            }
            else
            {
                suspCard.SetActive(false);
            }
        }

        // Safety: deactivate any other suspect photo cards parented to the board
        for (int i = 0; i < boardCanvasObj.transform.childCount; i++)
        {
            Transform ch = boardCanvasObj.transform.GetChild(i);
            if (ch.name.EndsWith("Photo") && ch.name != activeSuspectId && ch.name != accusedSuspectId && ch.name != "FinalSuspectCard")
            {
                ch.gameObject.SetActive(false);
            }
        }

        // 2. Manage Sticky Notes
        string[] stickyNoteIds = { "StickyNote1", "StickyNote2", "StickyNote3", "StickyNote4" };
        string[] stickyNoteTexts = { "ADOPTED?", "LAND\nDISPUTE", "MOTIVE?", "REVENGE" };
        Vector2[] defaultStickyPositions = { 
            new Vector2(-270f, 155f), 
            new Vector2(-90f, 160f), 
            new Vector2(90f, 155f), 
            new Vector2(270f, 155f) 
        };
        for (int i = 0; i < stickyNoteIds.Length; i++)
        {
            string noteId = stickyNoteIds[i];
            GameObject noteCard = FindCardAnywhere(noteId);
            if (noteCard != null)
            {
                noteCard.transform.SetParent(boardCanvasObj.transform, false);
                noteCard.SetActive(true);
                RectTransform rect = noteCard.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                if (activeState.placedCardPositions.ContainsKey(noteId))
                {
                    rect.anchoredPosition = activeState.placedCardPositions[noteId];
                }
                else
                {
                    rect.anchoredPosition = defaultStickyPositions[i];
                }
                rect.sizeDelta = new Vector2(125f, 85f);
                rect.localScale = Vector3.one;
                rect.localPosition = new Vector3(rect.localPosition.x, rect.localPosition.y, 0f);

                Transform txtChild = noteCard.transform.Find("Text");
                if (txtChild != null)
                {
                    TextMeshProUGUI tmp = txtChild.GetComponent<TextMeshProUGUI>();
                    if (tmp != null)
                    {
                        tmp.text = stickyNoteTexts[i];
                        tmp.enableAutoSizing = true;
                        tmp.fontSizeMin = 8f;
                        tmp.fontSizeMax = 15f;
                        tmp.fontSize = 14f;
                        tmp.lineSpacing = -8f;
                        tmp.alignment = TextAlignmentOptions.Center;
                        tmp.textWrappingMode = TextWrappingModes.Normal;
                    }
                }

                Transform pin = noteCard.transform.Find("Pin");
                if (pin != null)
                {
                    pin.gameObject.SetActive(true);
                    RectTransform pRt = pin.GetComponent<RectTransform>();
                    if (pRt != null)
                    {
                        pRt.sizeDelta = new Vector2(22f, 22f);
                        pRt.anchoredPosition = new Vector2(0f, -6f);
                    }
                }
            }
        }

        // 3. Manage Clue cards strictly for this board
        foreach (var clue in clueDatabase)
        {
            if (clue.isSuspect || clue.id.EndsWith("Photo") || clue.id.StartsWith("StickyNote"))
                continue;

            bool belongsToActiveBoard = DoesClueBelongToBoard(clue.id, activeBoardIndex);
            if (!belongsToActiveBoard)
            {
                GameObject otherCard = FindCardAnywhere(clue.id);
                if (otherCard != null) otherCard.SetActive(false);
                continue;
            }

            bool isDiscovered = allowAll || ClueManager.IsClueDiscovered(clue.id) || activeState.placedCardPositions.ContainsKey(clue.id);
            if (!isDiscovered)
            {
                GameObject unCard = FindCardAnywhere(clue.id);
                if (unCard != null) unCard.SetActive(false);
                continue;
            }

            GameObject card = FindCardAnywhere(clue.id);
            if (card == null)
            {
                card = EnsureCardExists(clue.id);
            }
            if (card == null) continue;

            card.SetActive(true);

            if (activeState.placedCardPositions.ContainsKey(clue.id))
            {
                // Card is pinned onto this board
                card.transform.SetParent(boardCanvasObj.transform, false);
                RectTransform rect = card.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = activeState.placedCardPositions[clue.id];
                rect.sizeDelta = new Vector2(100f, 120f);
                rect.localScale = Vector3.one;
                rect.localPosition = new Vector3(rect.localPosition.x, rect.localPosition.y, 0f);

                card.layer = boardCanvasObj.layer;
                foreach (Transform child in card.transform)
                {
                    child.gameObject.layer = boardCanvasObj.layer;
                }

                Transform pin = card.transform.Find("Pin");
                if (pin != null)
                {
                    pin.gameObject.SetActive(true);
                    pin.SetAsLastSibling();
                    RectTransform pRt = pin.GetComponent<RectTransform>();
                    if (pRt != null)
                    {
                        pRt.sizeDelta = new Vector2(24f, 24f);
                        pRt.anchoredPosition = new Vector2(0f, -6f);
                    }
                }

                Transform cardTitle = card.transform.Find("CardTitle");
                if (cardTitle != null) cardTitle.gameObject.SetActive(false);
            }
            else
            {
                // Card is stored in the clue bag
                PutCardInBag(card);
            }
        }

        if (bagContentPanel != null)
        {
            for (int i = 0; i < bagContentPanel.transform.childCount; i++)
            {
                Transform child = bagContentPanel.transform.GetChild(i);
                if (!child.gameObject.activeSelf) continue;

                if (!DoesClueBelongToBoard(child.name, activeBoardIndex))
                {
                    child.gameObject.SetActive(false);
                }
                else if (!allowAll && !ClueManager.IsClueDiscovered(child.name))
                {
                    child.gameObject.SetActive(false);
                }
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(bagContentPanel.GetComponent<RectTransform>());
        }

        UpdateBagCounter();
        UpdateTestModeButtonVisuals();
        UpdateSwitcherHighlights();
    }

    private Sprite radialGlowSprite;
    private Dictionary<string, GameObject> activeGlows = new Dictionary<string, GameObject>();

    private Sprite CreateRadialGlowSprite()
    {
        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size / 2f;
        float maxDist = size / 2f;
        Color[] colors = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float t = Mathf.Clamp01(dist / maxDist);
                // Smooth quadratic falloff for realistic spotlight illumination
                float alpha = Mathf.Clamp01(1f - t);
                alpha = alpha * alpha;
                
                // Pale warm light (soft golden-white spotlight color)
                colors[y * size + x] = new Color(1f, 0.95f, 0.85f, alpha);
            }
        }
        tex.SetPixels(colors);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private void RemoveAllGlowHighlights()
    {
        foreach (var kvp in activeGlows)
        {
            if (kvp.Value != null) DestroyImmediate(kvp.Value);
        }
        activeGlows.Clear();

        GameObject boardCanvasObj = GetBoardObject();
        if (boardCanvasObj != null)
        {
            List<GameObject> toDestroy = new List<GameObject>();
            for (int i = 0; i < boardCanvasObj.transform.childCount; i++)
            {
                Transform child = boardCanvasObj.transform.GetChild(i);
                if (child.name.StartsWith("GlowHighlight_"))
                {
                    toDestroy.Add(child.gameObject);
                }
            }
            foreach (var go in toDestroy)
            {
                DestroyImmediate(go);
            }
        }
    }

    private void UpdateGlowHighlights()
    {
        // Glow highlights removed as requested
    }

#if UNITY_EDITOR
    private DiaryUIController CreateEditorFallbackPhysicalDiary(Transform hudParent)
    {
        if (hudParent == null) return null;

        GameObject diaryPanel = new GameObject("DiaryPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        diaryPanel.transform.SetParent(hudParent, false);
        RectTransform panelRect = diaryPanel.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        Image panelDimmer = diaryPanel.GetComponent<Image>();
        panelDimmer.color = new Color(0f, 0f, 0f, 0.72f);
        panelDimmer.raycastTarget = true;

        CanvasGroup cg = diaryPanel.GetComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.interactable = false;
        cg.blocksRaycasts = false;

        GameObject diaryObj = new GameObject("Diary", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Animator));
        diaryObj.transform.SetParent(diaryPanel.transform, false);
        RectTransform diaryRect = diaryObj.GetComponent<RectTransform>();
        diaryRect.anchorMin = new Vector2(0.5f, 0.5f);
        diaryRect.anchorMax = new Vector2(0.5f, 0.5f);
        diaryRect.sizeDelta = new Vector2(900f, 540f);
        diaryRect.anchoredPosition = Vector2.zero;

        Image diaryImg = diaryObj.GetComponent<Image>();
        diaryImg.preserveAspect = true;
        foreach (Object obj in UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Diary DR/UNITY EXPORTS — COVER OPEN/CLOSE · 7 PNG POSES.png"))
        {
            if (obj is Sprite s) { diaryImg.sprite = s; break; }
        }

        Animator diaryAnim = diaryObj.GetComponent<Animator>();
        diaryAnim.runtimeAnimatorController = UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            "Assets/Diary DR/UNITY EXPORTS — COVER OPEN/Diary.controller");

        GameObject openBtnObj = CreateFallbackButton(diaryObj.transform, "OpenDiaryButton", "OPEN DIARY",
            new Vector2(0.5f, 0.12f), new Vector2(180f, 44f), new Color(0.18f, 0.13f, 0.09f, 0.92f));

        GameObject contentRoot = new GameObject("DiaryContentRoot", typeof(RectTransform));
        contentRoot.transform.SetParent(diaryObj.transform, false);
        RectTransform contentRect = contentRoot.GetComponent<RectTransform>();
        contentRect.anchorMin = Vector2.zero;
        contentRect.anchorMax = Vector2.one;
        contentRect.offsetMin = Vector2.zero;
        contentRect.offsetMax = Vector2.zero;

        TextMeshProUGUI leftTxt = CreateFallbackText(contentRoot.transform, "LeftPageText", "",
            new Vector2(0.14f, 0.18f), new Vector2(0.47f, 0.84f), 16, new Color(0.18f, 0.13f, 0.08f, 1f), TextAlignmentOptions.TopLeft);
        TextMeshProUGUI rightTxt = CreateFallbackText(contentRoot.transform, "RightPageText", "",
            new Vector2(0.53f, 0.18f), new Vector2(0.86f, 0.84f), 16, new Color(0.18f, 0.13f, 0.08f, 1f), TextAlignmentOptions.TopLeft);
        TextMeshProUGUI pageNumTxt = CreateFallbackText(contentRoot.transform, "PageNumberText", "Page 1 / 1",
            new Vector2(0.4f, 0.06f), new Vector2(0.6f, 0.13f), 15, new Color(0.25f, 0.18f, 0.12f, 1f), TextAlignmentOptions.Center);

        GameObject prevBtnObj = CreateFallbackButton(contentRoot.transform, "PreviousPageButton", "< PREV",
            new Vector2(0.14f, 0.09f), new Vector2(110f, 36f), new Color(0.24f, 0.17f, 0.11f, 0.9f));
        GameObject nextBtnObj = CreateFallbackButton(contentRoot.transform, "NextPageButton", "NEXT >",
            new Vector2(0.86f, 0.09f), new Vector2(110f, 36f), new Color(0.24f, 0.17f, 0.11f, 0.9f));
        GameObject closeBtnObj = CreateFallbackButton(contentRoot.transform, "CloseDiaryButton", "CLOSE",
            new Vector2(0.92f, 0.92f), new Vector2(100f, 36f), new Color(0.55f, 0.16f, 0.16f, 0.95f));
        contentRoot.SetActive(false);

        GameObject pageObj = new GameObject("Page", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Animator));
        pageObj.transform.SetParent(diaryObj.transform, false);
        RectTransform pageRect = pageObj.GetComponent<RectTransform>();
        pageRect.anchorMin = Vector2.zero;
        pageRect.anchorMax = Vector2.one;
        pageRect.offsetMin = Vector2.zero;
        pageRect.offsetMax = Vector2.zero;

        Image pageImg = pageObj.GetComponent<Image>();
        pageImg.preserveAspect = true;
        pageImg.raycastTarget = false;
        foreach (Object obj in UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Diary DR/ILLUSTRATED DIARY · PAGE TURN FORWARD · 23 PNG POSES.png"))
        {
            if (obj is Sprite s) { pageImg.sprite = s; break; }
        }

        Animator pageAnim = pageObj.GetComponent<Animator>();
        pageAnim.runtimeAnimatorController = UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            "Assets/Diary DR/Page.controller");
        pageObj.SetActive(false);

        GameObject controllerObj = new GameObject("DiaryController");
        controllerObj.transform.SetParent(hudParent, false);
        DiaryUIController controller = controllerObj.AddComponent<DiaryUIController>();
        controller.ConfigureReferences(
            diaryPanel, cg, diaryAnim, pageAnim, pageObj, contentRoot,
            openBtnObj.GetComponent<Button>(), closeBtnObj.GetComponent<Button>(),
            nextBtnObj.GetComponent<Button>(), prevBtnObj.GetComponent<Button>(),
            leftTxt, rightTxt, pageNumTxt);

        Debug.LogWarning("[DetectiveGameManager] DiaryPanel was not found in the open scene (reload D Board.unity to see it in the Hierarchy). Created runtime fallback Physical Diary.");
        return controller;
    }

    private static GameObject CreateFallbackButton(Transform parent, string name, string label, Vector2 anchor, Vector2 size, Color bgColor)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(parent, false);
        RectTransform rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        btnObj.GetComponent<Image>().color = bgColor;
        CreateFallbackText(btnObj.transform, "Text", label, Vector2.zero, Vector2.one, 15, Color.white, TextAlignmentOptions.Center);
        return btnObj;
    }

    private static TextMeshProUGUI CreateFallbackText(Transform parent, string name, string text, Vector2 anchorMin, Vector2 anchorMax, float fontSize, Color color, TextAlignmentOptions alignment)
    {
        GameObject txtObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(parent, false);
        RectTransform rect = txtObj.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        TextMeshProUGUI tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        return tmp;
    }
#endif
}
