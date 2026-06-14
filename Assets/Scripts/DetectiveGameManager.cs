using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class DetectiveGameManager : MonoBehaviour
{
    public static DetectiveGameManager Instance { get; private set; }

    [Header("Game Data")]
    public List<ClueData> clueDatabase = new List<ClueData>();
    private Dictionary<string, ClueData> clueLookup = new Dictionary<string, ClueData>();

    [Header("Connections Solution")]
    private HashSet<string> solvedDeductions = new HashSet<string>();
    private string accusedSuspectId = ""; // Track who is placed in the Final Suspect slot

    [System.Serializable]
    public class BoardState
    {
        public string suspectId;
        public Dictionary<string, Vector2> placedCardPositions = new Dictionary<string, Vector2>();
        public List<string[]> connections = new List<string[]>();
        public string accusedSuspectId = "";
    }

    [Header("Switch Board System")]
    private int activeBoardIndex = 0;
    private List<BoardState> boardStates = new List<BoardState>();
    private List<Outline> switcherBorders = new List<Outline>();
    private GameObject switcherContainer;
    private TextMeshProUGUI switcherArrowText;
    private bool isSwitcherOpen = false;
    private Coroutine switcherToggleCoroutine;
    
    private GameObject bagTray;
    private GameObject bagContentPanel;
    private GameObject bagButtonObj;
    private TextMeshProUGUI bagCounterText;
    private bool isBagOpen = false;
    private bool temporarilyHiddenBag = false;
    private Coroutine bagToggleCoroutine;
    private Sprite bagClosedSprite;
    private Sprite bagOpenSprite;
    private Coroutine bagButtonAnimCoroutine;

    [Header("HUD UI Elements")]
    private GameObject hudCanvas;
    private GameObject inspectorBg;
    private GameObject inspectorPanel;
    private Image inspectorArt;
    private TextMeshProUGUI inspectorTitle;
    private TextMeshProUGUI inspectorText;

    private GameObject notebookPanel;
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
        if (GameObject.Find("Canvas") != null && GameObject.Find("HUDCanvas") == null)
        {
            InitializeGame();
        }
    }

    private void InitializeGame()
    {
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

        // Initialize BoardStates list early to prevent circular reference NullExceptions
        if (boardStates.Count == 0)
        {
            boardStates.Add(new BoardState { suspectId = "EldestSonPhoto" });
            boardStates.Add(new BoardState { suspectId = "YoungestSonPhoto" });
            boardStates.Add(new BoardState { suspectId = "ManagerPhoto" });
        }

        CreateHUD();
        SetupBoardElements();
        SetupCamera();
        ShowToast("Welcome, Detective. Click CASE LOGS (top-right) for your checklist. Drag suspects into the FINAL SUSPECT box to accuse them!");
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (scene.name == "D Board")
        {
            InitializeGame();
        }
    }

    private void Update()
    {
        // Handle notification fade out
        if (notificationTimer > 0f)
        {
            notificationTimer -= Time.deltaTime;
            if (notificationTimer <= 0f)
            {
                notificationToast.gameObject.SetActive(false);
            }
        }
    }

    private void InitializeClueDatabase()
    {
        clueDatabase.Add(new ClueData
        {
            id = "Diary",
            displayName = "Victim's Personal Diary",
            shortDescription = "A private journal belonging to Mr. Rajappan. Found hidden in his bedroom desk.",
            detailedTranscript = "Entry dated May 24th:\n\"My adopted youngest son, Akhil, threatened me again last night. He screamed that if I don't give him his inheritance early to pay his debts, he will make me pay. I am locking the vault. If he continues this behavior, I will write him out of the will completely.\"",
            artwork = LoadSpriteSecure("diary"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "LandRecord",
            displayName = "Estate Title Deed",
            shortDescription = "Official land record showing ownership of Rajappan's 100-acre rubber plantation.",
            detailedTranscript = "Document shows a major dispute between Mr. Rajappan and his Manager, Mr. Pillai, regarding land registry errors. Mr. Pillai stood to lose his job and face fraud charges if Rajappan audited the estate papers.",
            artwork = LoadSpriteSecure("land_record"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "PhotoEvidence",
            displayName = "Crime Scene Photo - Vault",
            shortDescription = "A forensic photo of the wall safe in Rajappan's study. The lock is cracked open.",
            detailedTranscript = "The main safe was forced open. Inside lay a copy of Rajappan's will. Forensic analysis shows shoeprints matching Vikram (the Eldest Son), who broke in seeking to secure the inheritance before his brother could.",
            artwork = LoadSpriteSecure("photo_evidence"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "Letter",
            displayName = "Secret Adoption Letter",
            shortDescription = "An old correspondence letter found in a locked lockbox in the attic.",
            detailedTranscript = "The letter confirms a secret adoption:\n\"Dear Rajappan, the child has been delivered to your mansion. You must never let the boy know he is adopted. It would break his pride, but legally, he has no birthright to your estate.\"\nThe adoption papers name Akhil (the Youngest Son) as the child.",
            artwork = LoadSpriteSecure("letter"),
            isSuspect = false
        });

        clueDatabase.Add(new ClueData
        {
            id = "EldestSonPhoto",
            displayName = "Eldest Son - Vikram Rajappan",
            shortDescription = "The firstborn son. He was deep in debt and stood to inherit the family mansion.",
            detailedTranscript = "Vikram admits to breaking into the safe to find the will. He wanted to make sure he wasn't being disinherited in favor of his younger brother, but he claims he did not poison his father.",
            artwork = LoadSpriteSecure("eldest_son"),
            isSuspect = true
        });

        clueDatabase.Add(new ClueData
        {
            id = "YoungestSonPhoto",
            displayName = "Youngest Son - Akhil Rajappan",
            shortDescription = "The youngest child. Known for reckless behavior and heavy gambling.",
            detailedTranscript = "Akhil was desperate for money to clear gambling debts. He recently discovered the secret adoption letter, realizing he had no birthright to the estate. When his father threatened to cut him off, Akhil poisoned his father to get the inheritance immediately.",
            artwork = LoadSpriteSecure("youngest_son"),
            isSuspect = true
        });

        clueDatabase.Add(new ClueData
        {
            id = "ManagerPhoto",
            displayName = "Estate Manager - Mr. Pillai",
            shortDescription = "The long-time business manager of Rajappan's rubber estate.",
            detailedTranscript = "Mr. Pillai was accused of transferring land registry rights. He claims it was a bookkeeping error and that he was framing no one, but he remains a key suspect for fraud.",
            artwork = LoadSpriteSecure("manager"),
            isSuspect = true
        });

        clueDatabase.Add(new ClueData
        {
            id = "MaidPhoto",
            displayName = "House Maid - Sreeja",
            shortDescription = "The personal maid who served the poisoned tea.",
            detailedTranscript = "Sreeja prepared the nightly tea as usual. She claims the kitchen was left unattended, leaving an opportunity for anyone to add the poison.",
            artwork = LoadSpriteSecure("maid"),
            isSuspect = true
        });

        foreach (var clue in clueDatabase)
        {
            clueLookup[clue.id] = clue;
        }
    }

    private void SetupBoardElements()
    {
        // Find the World-Space canvas
        GameObject boardCanvasObj = GameObject.Find("Canvas");
        if (boardCanvasObj == null)
        {
            Debug.LogError("World Space Canvas not found!");
            return;
        }
        Canvas boardCanvas = boardCanvasObj.GetComponent<Canvas>();
        boardCanvas.worldCamera = Camera.main;

        // Ensure the World-Space Canvas has a GraphicRaycaster component for clicking pins/cards
        GraphicRaycaster raycaster = boardCanvasObj.GetComponent<GraphicRaycaster>();
        if (raycaster == null)
        {
            raycaster = boardCanvasObj.AddComponent<GraphicRaycaster>();
        }

        // Assign materials
        GameObject suspectBoardObj = GameObject.Find("SuspectBoard");
        if (suspectBoardObj != null)
        {
            MeshRenderer renderer = suspectBoardObj.GetComponent<MeshRenderer>();
            Material boardMat = Resources.Load<Material>("BoardMaterial");
            if (renderer != null && boardMat != null)
            {
                renderer.sharedMaterial = boardMat;
                
                // Dynamically apply the realistic detective board texture
                Sprite sprite = LoadSpriteSecure("detective_board_texture");
                if (sprite != null && sprite.texture != null)
                {
                    boardMat.mainTexture = sprite.texture;
                    if (boardMat.HasProperty("_BaseMap"))
                    {
                        boardMat.SetTexture("_BaseMap", sprite.texture);
                    }
                    
                    // Dim the background board texture slightly to make interactive cards pop
                    Color dimColor = new Color(0.72f, 0.68f, 0.64f, 1f); // Muted warm grey
                    boardMat.color = dimColor;
                    if (boardMat.HasProperty("_BaseColor"))
                    {
                        boardMat.SetColor("_BaseColor", dimColor);
                    }
                }
            }

            // Unparent the canvas to avoid inheriting non-uniform scale from SuspectBoard.
            // Move it slightly in front of the board (Z = 0.06f units in front).
            boardCanvas.transform.SetParent(null);
            boardCanvas.transform.position = suspectBoardObj.transform.position + Vector3.back * 0.06f;
            
            // Force Canvas to use identity rotation to ensure all text and cards render right-side up (not mirrored or flipped)
            boardCanvas.transform.rotation = Quaternion.identity;
            boardCanvas.transform.localScale = new Vector3(0.0035f, 0.0035f, 0.0035f);

            // Set high-quality canvas scaling settings
            CanvasScaler scaler = boardCanvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.referencePixelsPerUnit = 100f;
                scaler.dynamicPixelsPerUnit = 10f; // Extremely sharp world-space text
            }
        }

        // Create MaidPhoto if missing
        GameObject maidNamePlate = GameObject.Find("MaidName");
        if (maidNamePlate != null && GameObject.Find("MaidPhoto") == null)
        {
            GameObject maidPhotoCard = new GameObject("MaidPhoto");
            maidPhotoCard.transform.SetParent(boardCanvas.transform, false);
            
            RectTransform rect = maidPhotoCard.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(162f, 198f);
            
            maidPhotoCard.AddComponent<CanvasRenderer>();
            Image img = maidPhotoCard.AddComponent<Image>();
            img.color = Color.white;
        }

        // Parenting name labels
        ParentNameLabel("MaidPhoto", "MaidName", "MAID");
        ParentNameLabel("EldestSonPhoto", "EldestSonName", "ELDEST SON");
        ParentNameLabel("YoungestSonPhoto", "YoungestSonName", "YOUNGEST SON");
        ParentNameLabel("ManagerPhoto", "ManagerName", "MANAGER");

        // Apply positions exactly as specified in GDD (with spacing to prevent overlaps):
        // Suspects Top Row (162 x 198 - reduced 10%)
        SetCardProperties("MaidPhoto", new Vector2(-300f, 135f), new Vector2(162f, 198f));
        SetCardProperties("EldestSonPhoto", new Vector2(-100f, 135f), new Vector2(162f, 198f));
        SetCardProperties("ManagerPhoto", new Vector2(100f, 135f), new Vector2(162f, 198f));
        SetCardProperties("YoungestSonPhoto", new Vector2(300f, 135f), new Vector2(162f, 198f));

        // Evidence Bottom Row (99 x 119 - reduced 10%) - Shifted left to separate from Final Suspect Slot
        SetCardProperties("Letter", new Vector2(-320f, -120f), new Vector2(99f, 119f));
        SetCardProperties("Diary", new Vector2(-180f, -120f), new Vector2(99f, 119f));
        SetCardProperties("LandRecord", new Vector2(-40f, -120f), new Vector2(99f, 119f));
        SetCardProperties("PhotoEvidence", new Vector2(100f, -120f), new Vector2(99f, 119f));

        // Attach scripts and pushpins
        Sprite pushpinSprite = LoadSpriteSecure("pushpin");
        TMP_FontAsset font = FindObjectOfType<TextMeshProUGUI>()?.font;

        string[] cardIds = { "MaidPhoto", "EldestSonPhoto", "ManagerPhoto", "YoungestSonPhoto", "Letter", "Diary", "LandRecord", "PhotoEvidence" };
        foreach (string id in cardIds)
        {
            GameObject card = GameObject.Find(id);
            if (card != null)
            {
                if (card.GetComponent<DraggableItem>() == null)
                    card.AddComponent<DraggableItem>();

                // Add drop-shadow Outline to lift it off the corkboard
                Outline cardShadow = card.GetComponent<Outline>();
                if (cardShadow == null) cardShadow = card.AddComponent<Outline>();
                cardShadow.effectColor = new Color(0.08f, 0.05f, 0.02f, 0.5f); // soft dark shadow
                cardShadow.effectDistance = new Vector2(2f, -3f);

                Image img = card.GetComponent<Image>();
                if (img != null && clueLookup.ContainsKey(id))
                    img.sprite = clueLookup[id].artwork;

                // Pushpin (Enlarged to 45x45 for easy and comfortable clicking)
                if (card.transform.Find("Pin") == null)
                {
                    GameObject pinObj = new GameObject("Pin");
                    pinObj.transform.SetParent(card.transform, false);
                    RectTransform pinRect = pinObj.AddComponent<RectTransform>();
                    pinRect.anchorMin = new Vector2(0.5f, 1f);
                    pinRect.anchorMax = new Vector2(0.5f, 1f);
                    pinRect.anchoredPosition = new Vector2(0f, 0f);
                    pinRect.sizeDelta = new Vector2(45f, 45f); // Expanded hitbox for easy click interaction

                    pinObj.AddComponent<CanvasRenderer>();
                    Image pinImg = pinObj.AddComponent<Image>();
                    pinImg.sprite = pushpinSprite;
                    pinImg.raycastTarget = true; // Clickable anywhere in the 45x45 bounds

                    Pin pin = pinObj.AddComponent<Pin>();
                    pin.pinImage = pinImg;
                }
            }
        }

        // Dynamically create the 4 yellow Sticky Notes (avoiding overlaps in the middle row)
        CreateStickyNote(boardCanvas.transform, "StickyNote1", "ADOPTED?", new Vector2(-220f, 10f), 5f, font, pushpinSprite);
        CreateStickyNote(boardCanvas.transform, "StickyNote2", "LAND DISPUTE", new Vector2(40f, 10f), -8f, font, pushpinSprite);
        CreateStickyNote(boardCanvas.transform, "StickyNote3", "MOTIVE?", new Vector2(170f, 10f), 3f, font, pushpinSprite);
        CreateStickyNote(boardCanvas.transform, "StickyNote4", "REVENGE", new Vector2(-90f, 10f), -4f, font, pushpinSprite);

        // Dynamically create the Board Title (Phase 7)
        CreateBoardTitle(boardCanvas.transform, "MURDER INVESTIGATION", new Vector2(0f, 275f), font);

        // Suspect Board Switchers Container (Slides in/out next to the suspect board)
        switcherContainer = new GameObject("SuspectSwitchers");
        switcherContainer.transform.SetParent(boardCanvas.transform, false);
        RectTransform switcherRect = switcherContainer.AddComponent<RectTransform>();
        switcherRect.anchorMin = new Vector2(0.5f, 0.5f);
        switcherRect.anchorMax = new Vector2(0.5f, 0.5f);
        switcherRect.pivot = new Vector2(0.5f, 0.5f);
        // Starts collapsed: X = -616.5f, Y = 40f
        switcherRect.anchoredPosition = new Vector2(-616.5f, 40f); 
        switcherRect.sizeDelta = new Vector2(90f, 340f);

        Image switcherBg = switcherContainer.AddComponent<Image>();
        switcherBg.color = new Color(0.18f, 0.15f, 0.12f, 0.95f); // Match the dark brown panel background
        
        Outline switcherOutline = switcherContainer.AddComponent<Outline>();
        switcherOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.5f); // Gold border
        switcherOutline.effectDistance = new Vector2(1.5f, 1.5f);

        CanvasGroup switcherCG = switcherContainer.AddComponent<CanvasGroup>();
        switcherCG.alpha = 0f; // Invisible initially
        switcherCG.blocksRaycasts = false; // Non-interactive initially

        VerticalLayoutGroup switcherLayout = switcherContainer.AddComponent<VerticalLayoutGroup>();
        switcherLayout.spacing = 10f;
        switcherLayout.childAlignment = TextAnchor.UpperCenter;
        switcherLayout.childControlWidth = false;
        switcherLayout.childControlHeight = false;
        switcherLayout.childForceExpandWidth = false;
        switcherLayout.childForceExpandHeight = false;
        switcherLayout.padding = new RectOffset(5, 5, 15, 10);

        // Suspect Board Switchers Collapsible Toggle Tab (Arrow Button)
        GameObject arrowBtnObj = new GameObject("SwitcherToggleTab");
        arrowBtnObj.transform.SetParent(boardCanvas.transform, false);
        RectTransform arrowBtnRect = arrowBtnObj.AddComponent<RectTransform>();
        arrowBtnRect.anchorMin = new Vector2(0.5f, 0.5f);
        arrowBtnRect.anchorMax = new Vector2(0.5f, 0.5f);
        arrowBtnRect.pivot = new Vector2(0.5f, 0.5f);
        arrowBtnRect.anchoredPosition = new Vector2(-589f, 40f); // Positioned outside next to the board
        arrowBtnRect.sizeDelta = new Vector2(35f, 70f); // Vertical tab shape

        Image arrowBtnImg = arrowBtnObj.AddComponent<Image>();
        arrowBtnImg.color = new Color(0.18f, 0.15f, 0.12f, 0.95f); // Match the dark brown panel background
        
        Outline arrowBtnOutline = arrowBtnObj.AddComponent<Outline>();
        arrowBtnOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.8f); // Gold border
        arrowBtnOutline.effectDistance = new Vector2(1.5f, 1.5f);

        Button arrowBtn = arrowBtnObj.AddComponent<Button>();
        arrowBtn.onClick.AddListener(ToggleSwitcher);

        // Arrow text inside the tab
        GameObject arrowTxtObj = new GameObject("ArrowText");
        arrowTxtObj.transform.SetParent(arrowBtnObj.transform, false);
        switcherArrowText = arrowTxtObj.AddComponent<TextMeshProUGUI>();
        switcherArrowText.font = font;
        switcherArrowText.fontSize = 20;
        switcherArrowText.color = new Color(0.85f, 0.65f, 0.13f, 1f); // Gold arrow
        switcherArrowText.text = "<"; // Initial state closed: points left (click to slide left)
        switcherArrowText.alignment = TextAlignmentOptions.Center;

        RectTransform arrowTxtRect = arrowTxtObj.GetComponent<RectTransform>();
        arrowTxtRect.anchorMin = Vector2.zero;
        arrowTxtRect.anchorMax = Vector2.one;
        arrowTxtRect.offsetMin = Vector2.zero;
        arrowTxtRect.offsetMax = Vector2.zero;

        // Ensure the arrow button draws on top of the sliding container
        arrowBtnObj.transform.SetAsLastSibling();

        // Title
        GameObject sTitleObj = new GameObject("SwitcherTitle");
        sTitleObj.transform.SetParent(switcherContainer.transform, false);
        TextMeshProUGUI sTitle = sTitleObj.AddComponent<TextMeshProUGUI>();
        sTitle.font = font;
        sTitle.fontSize = 12;
        sTitle.color = new Color(0.85f, 0.65f, 0.13f, 0.9f); // Gold tint
        sTitle.text = "BOARDS";
        sTitle.fontStyle = FontStyles.Bold;
        sTitle.alignment = TextAlignmentOptions.Center;
        
        RectTransform sTitleRect = sTitleObj.GetComponent<RectTransform>();
        sTitleRect.sizeDelta = new Vector2(80f, 20f);

        string[] suspects = { "EldestSonPhoto", "YoungestSonPhoto", "ManagerPhoto" };
        string[] suspectShortNames = { "VIKRAM\n(ELDEST)", "AKHIL\n(YOUNGEST)", "MR. PILLAI\n(MANAGER)" };
        string[] suspectSprites = { "eldest_son", "youngest_son", "manager" };

        switcherBorders.Clear();

        for (int i = 0; i < 3; i++)
        {
            int index = i;
            GameObject btnObj = new GameObject("SwitchBtn_" + index);
            btnObj.transform.SetParent(switcherContainer.transform, false);
            RectTransform btnRt = btnObj.AddComponent<RectTransform>();
            btnRt.sizeDelta = new Vector2(80f, 90f);

            VerticalLayoutGroup vLayout = btnObj.AddComponent<VerticalLayoutGroup>();
            vLayout.spacing = 3f;
            vLayout.childAlignment = TextAnchor.UpperCenter;
            vLayout.childControlWidth = false;
            vLayout.childControlHeight = false;

            GameObject avatarFrame = new GameObject("AvatarFrame");
            avatarFrame.transform.SetParent(btnObj.transform, false);
            RectTransform frameRt = avatarFrame.AddComponent<RectTransform>();
            frameRt.sizeDelta = new Vector2(50f, 50f); // Small avatar frame size

            Image frameImg = avatarFrame.AddComponent<Image>();
            frameImg.sprite = LoadSpriteSecure(suspectSprites[i]);

            Outline borderOutline = avatarFrame.AddComponent<Outline>();
            borderOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 1f);
            borderOutline.effectDistance = new Vector2(2f, 2f);
            borderOutline.enabled = (i == 0);
            switcherBorders.Add(borderOutline);

            Button btn = avatarFrame.AddComponent<Button>();
            btn.onClick.AddListener(() => SwitchBoard(index));

            GameObject lblObj = new GameObject("Label");
            lblObj.transform.SetParent(btnObj.transform, false);
            TextMeshProUGUI lbl = lblObj.AddComponent<TextMeshProUGUI>();
            lbl.font = font;
            lbl.fontSize = 8; // Small font size
            lbl.color = Color.white;
            lbl.text = suspectShortNames[i];
            lbl.alignment = TextAlignmentOptions.Center;
            lbl.fontStyle = FontStyles.Bold;
            
            RectTransform lblRt = lblObj.GetComponent<RectTransform>();
            lblRt.sizeDelta = new Vector2(80f, 24f);
        }

        switcherContainer.transform.SetAsLastSibling();
        arrowBtnObj.transform.SetAsLastSibling();

        // Final Suspect Area is now created on the HUD canvas, not the board canvas

        // Clear existing strings from scene file
        GameObject conn1 = GameObject.Find("Connection1");
        if (conn1 != null) Destroy(conn1);

        // Initialize BoardStates list
        if (boardStates.Count == 0)
        {
            boardStates.Add(new BoardState { suspectId = "EldestSonPhoto" });
            boardStates.Add(new BoardState { suspectId = "YoungestSonPhoto" });
            boardStates.Add(new BoardState { suspectId = "ManagerPhoto" });
        }

        // Return all items to the clue bag content panel initially
        string[] allManagedItems = { 
            "MaidPhoto", "EldestSonPhoto", "ManagerPhoto", "YoungestSonPhoto", 
            "Letter", "Diary", "LandRecord", "PhotoEvidence", 
            "StickyNote1", "StickyNote2", "StickyNote3", "StickyNote4" 
        };
        
        foreach (string itemId in allManagedItems)
        {
            GameObject itemObj = GameObject.Find(itemId);
            if (itemObj != null)
            {
                PutCardInBag(itemObj);
            }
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
        GameObject photo = GameObject.Find(photoName);
        GameObject label = GameObject.Find(labelName);

        if (photo != null && label != null)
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
            bgRect.anchoredPosition = new Vector2(0f, -119f);
            bgRect.sizeDelta = new Vector2(162f, 34f);
            
            // Add Image background component to the container GameObject
            Image bg = bgObj.GetComponent<Image>();
            if (bg == null)
            {
                bg = bgObj.AddComponent<Image>();
            }
            bg.color = new Color(0.96f, 0.94f, 0.88f, 0.98f); // off-white parchment paper
            
            Outline labelOutline = bgObj.GetComponent<Outline>();
            if (labelOutline == null)
            {
                labelOutline = bgObj.AddComponent<Outline>();
            }
            labelOutline.effectColor = new Color(0.2f, 0.18f, 0.15f, 0.5f);
            labelOutline.effectDistance = new Vector2(1f, 1f);

            // Now parent the text label (which has TextMeshProUGUI) under the background container
            label.transform.SetParent(bgObj.transform, false);
            RectTransform rect = label.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;

            TextMeshProUGUI txt = label.GetComponent<TextMeshProUGUI>();
            if (txt != null)
            {
                txt.text = textVal;
                txt.fontSize = 20; // Drastically increased from 15 for max legibility
                txt.fontStyle = FontStyles.Bold;
                txt.alignment = TextAlignmentOptions.Center;
                txt.color = new Color(0.08f, 0.08f, 0.08f, 1f); // Dark charcoal ink
                txt.outlineWidth = 0.05f;
                txt.outlineColor = new Color(0.96f, 0.94f, 0.88f, 1f); // match parchment color to soften edges
            }
        }
    }

    private void CreateStickyNote(Transform parent, string name, string text, Vector2 pos, float rotation, TMP_FontAsset font, Sprite pushpinSprite)
    {
        GameObject note = new GameObject(name);
        note.transform.SetParent(parent, false);
        
        RectTransform rect = note.AddComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(117f, 90f); // Decreased size by 10%
        rect.localEulerAngles = new Vector3(0f, 0f, rotation);

        note.AddComponent<CanvasRenderer>();
        Image img = note.AddComponent<Image>();
        img.color = new Color(0.98f, 0.92f, 0.5f, 0.95f); // Sticky note yellow
        img.raycastTarget = true;
        note.AddComponent<DraggableItem>();

        // Premium shadow outline
        Outline outline = note.AddComponent<Outline>();
        outline.effectColor = new Color(0.3f, 0.3f, 0.1f, 0.4f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        // Text child
        GameObject txtObj = new GameObject("Text");
        txtObj.transform.SetParent(note.transform, false);
        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        tmp.font = font;
        tmp.fontSize = 22; // Drastically increased from 16 for clarity
        tmp.color = new Color(0.08f, 0.08f, 0.08f, 1f); // Dark charcoal ink
        tmp.fontStyle = FontStyles.Bold;
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.outlineWidth = 0.05f;
        tmp.outlineColor = new Color(0.98f, 0.92f, 0.5f, 1f); // Match note yellow to soften edges

        RectTransform txtRect = txtObj.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(8f, 8f);
        txtRect.offsetMax = new Vector2(-8f, -8f);

        // Pushpin at top center of sticky note (Enlarged to 45x45 for easy and comfortable clicking)
        if (note.transform.Find("Pin") == null)
        {
            GameObject pinObj = new GameObject("Pin");
            pinObj.transform.SetParent(note.transform, false);
            RectTransform pinRect = pinObj.AddComponent<RectTransform>();
            pinRect.anchorMin = new Vector2(0.5f, 1f);
            pinRect.anchorMax = new Vector2(0.5f, 1f);
            pinRect.anchoredPosition = new Vector2(0f, 0f);
            pinRect.sizeDelta = new Vector2(45f, 45f); // Expanded hitbox for easy click interaction

            pinObj.AddComponent<CanvasRenderer>();
            Image pinImg = pinObj.AddComponent<Image>();
            pinImg.sprite = pushpinSprite;
            pinImg.raycastTarget = true; // Clickable anywhere in the 45x45 bounds

            Pin pin = pinObj.AddComponent<Pin>();
            pin.pinImage = pinImg;
        }
    }

    private void CreateBoardTitle(Transform parent, string text, Vector2 pos, TMP_FontAsset font)
    {
        GameObject titleObj = new GameObject("BoardTitle");
        titleObj.transform.SetParent(parent, false);
        
        TextMeshProUGUI tmp = titleObj.AddComponent<TextMeshProUGUI>();
        tmp.font = font;
        tmp.fontSize = 48; // Increased from 38
        tmp.color = Color.white; // Pure chalk white
        tmp.fontStyle = FontStyles.Bold;
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.outlineWidth = 0.25f;
        tmp.outlineColor = Color.black;

        RectTransform rect = titleObj.GetComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(800f, 80f);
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
        
        Outline outline = area.AddComponent<Outline>();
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
    }

    private void SetupCamera()
    {
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            if (mainCam.GetComponent<CameraController>() == null)
            {
                mainCam.gameObject.AddComponent<CameraController>();
            }
        }
    }

    private void CreateHUD()
    {
        TMP_FontAsset defaultFont = null;
        TextMeshProUGUI existingText = FindObjectOfType<TextMeshProUGUI>();
        if (existingText != null) defaultFont = existingText.font;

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

        // Toast
        GameObject toastObj = new GameObject("ToastToast");
        toastObj.transform.SetParent(hudCanvas.transform, false);
        notificationToast = toastObj.AddComponent<TextMeshProUGUI>();
        notificationToast.font = defaultFont;
        notificationToast.fontSize = 26; // Increased from 20
        notificationToast.color = Color.yellow;
        notificationToast.alignment = TextAlignmentOptions.Center;
        
        RectTransform toastRect = toastObj.GetComponent<RectTransform>();
        toastRect.anchorMin = new Vector2(0.5f, 1f);
        toastRect.anchorMax = new Vector2(0.5f, 1f);
        toastRect.anchoredPosition = new Vector2(0f, -40f);
        toastRect.sizeDelta = new Vector2(800f, 100f);
        notificationToast.gameObject.SetActive(false);

        // Notebook Panel
        notebookPanel = CreateUIPanel(hudCanvas.transform, "NotebookPanel", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(340f, 600f), new Color(0.95f, 0.92f, 0.82f, 0.95f));
        CreateUIText(notebookPanel.transform, "NotebookTitle", "DETECTIVE LOG", defaultFont, 28, Color.black, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(300f, 40f), true);

        // Notebook Close Button (Red Close Button at top-right of panel)
        GameObject notebookCloseBtnObj = new GameObject("NotebookCloseBtn");
        notebookCloseBtnObj.transform.SetParent(notebookPanel.transform, false);
        RectTransform notebookCloseRect = notebookCloseBtnObj.AddComponent<RectTransform>();
        notebookCloseRect.anchorMin = new Vector2(1f, 1f);
        notebookCloseRect.anchorMax = new Vector2(1f, 1f);
        notebookCloseRect.anchoredPosition = new Vector2(-25f, -25f);
        notebookCloseRect.sizeDelta = new Vector2(30f, 30f);
        
        Image notebookCloseImg = notebookCloseBtnObj.AddComponent<Image>();
        notebookCloseImg.color = new Color(0.6f, 0.15f, 0.15f, 1f);
        Outline notebookCloseOutline = notebookCloseBtnObj.AddComponent<Outline>();
        notebookCloseOutline.effectColor = Color.white;
        notebookCloseOutline.effectDistance = new Vector2(1f, 1f);

        Button notebookCloseBtn = notebookCloseBtnObj.AddComponent<Button>();
        notebookCloseBtn.onClick.AddListener(() => {
            notebookPanel.SetActive(false);
        });
        CreateUIText(notebookCloseBtnObj.transform, "NotebookCloseTxt", "X", defaultFont, 16, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 20f), true);

        GameObject logContentObj = new GameObject("NotebookLog");
        logContentObj.transform.SetParent(notebookPanel.transform, false);
        notebookLogText = logContentObj.AddComponent<TextMeshProUGUI>();
        notebookLogText.font = defaultFont;
        notebookLogText.fontSize = 18; // Increased from 15
        notebookLogText.color = new Color(0.1f, 0.1f, 0.1f, 1f);
        notebookLogText.alignment = TextAlignmentOptions.TopLeft;
        
        RectTransform logRect = logContentObj.GetComponent<RectTransform>();
        logRect.anchorMin = new Vector2(0.5f, 0.5f);
        logRect.anchorMax = new Vector2(0.5f, 0.5f);
        logRect.anchoredPosition = new Vector2(0f, 20f);
        logRect.sizeDelta = new Vector2(300f, 440f); // Slightly wider and taller
        
        // Solve Button
        GameObject solveButtonObj = new GameObject("SolveButton");
        solveButtonObj.transform.SetParent(notebookPanel.transform, false);
        RectTransform btnRect = solveButtonObj.AddComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(0.5f, 0f);
        btnRect.anchorMax = new Vector2(0.5f, 0f);
        btnRect.anchoredPosition = new Vector2(0f, 40f);
        btnRect.sizeDelta = new Vector2(200f, 50f);

        Image btnImg = solveButtonObj.AddComponent<Image>();
        btnImg.color = new Color(0.5f, 0.1f, 0.1f, 1f);
        solveButton = solveButtonObj.AddComponent<Button>();
        solveButton.onClick.AddListener(VerifyDeductions);
        CreateUIText(solveButtonObj.transform, "SolveText", "SOLVE CASE", defaultFont, 20, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 30f), true);

        notebookPanel.SetActive(false);

        // CASE LOGS Toggle Button
        GameObject toggleBtnObj = new GameObject("ToggleNotebookButton");
        toggleBtnObj.transform.SetParent(hudCanvas.transform, false);
        RectTransform toggleRect = toggleBtnObj.AddComponent<RectTransform>();
        toggleRect.anchorMin = new Vector2(1f, 1f);
        toggleRect.anchorMax = new Vector2(1f, 1f);
        toggleRect.anchoredPosition = new Vector2(-100f, -40f);
        toggleRect.sizeDelta = new Vector2(160f, 40f);

        Image toggleImg = toggleBtnObj.AddComponent<Image>();
        toggleImg.color = new Color(0.12f, 0.12f, 0.12f, 0.9f);
        Button toggleBtn = toggleBtnObj.AddComponent<Button>();
        toggleBtn.onClick.AddListener(() => {
            notebookPanel.transform.SetAsLastSibling();
            notebookPanel.SetActive(!notebookPanel.activeSelf);
        });
        CreateUIText(toggleBtnObj.transform, "ToggleText", "CASE LOGS", defaultFont, 16, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 25f), true);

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
        inspectorPanel = CreateUIPanel(hudCanvas.transform, "InspectorPanel", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(180f, 0f), new Vector2(340f, 600f), new Color(0.18f, 0.15f, 0.12f, 0.98f));
        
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
        Outline closeOutline = closeBtnObj.AddComponent<Outline>();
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
        bagBtnRect.anchoredPosition = new Vector2(40f, 40f);
        bagBtnRect.sizeDelta = new Vector2(100f, 100f);

        bagClosedSprite = LoadTransparentSpriteFromDisk("clue_bag_closed");
        bagOpenSprite = LoadTransparentSpriteFromDisk("clue_bag_open");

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
        
        Outline badgeOutline = badgeObj.AddComponent<Outline>();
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
        
        Outline trayOutline = bagTray.AddComponent<Outline>();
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
        layout.spacing = 20f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = bagContentPanel.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.MinSize;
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
        Outline bagCloseOutline = bagCloseBtnObj.AddComponent<Outline>();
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
        notificationToast.text = message;
        notificationToast.gameObject.SetActive(true);
        notificationTimer = 6f;
    }

    public void OnConnectionsChanged()
    {
        EvaluateAllBoardDeductions();
    }

    // Called when dragging starts to clear accusation if they drag him out
    public void OnCardDragStarted(string cardId)
    {
        if (isBagOpen)
        {
            temporarilyHiddenBag = true;
            ToggleBag();
        }

        if (accusedSuspectId == cardId)
        {
            accusedSuspectId = "";
            ShowToast("Cleared Prime Suspect accusation.");

            // Restore normal suspect card size and Pin when dragging it out
            GameObject cardObj = GameObject.Find(cardId);
            if (cardObj != null)
            {
                RectTransform rect = cardObj.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(162f, 198f);
                
                Transform pin = cardObj.transform.Find("Pin");
                if (pin != null) pin.gameObject.SetActive(true);
            }
        }
    }

    // Called when a card drag finishes to check for final suspect accusation snapping
    public void CheckFinalSuspectSnap(DraggableItem item)
    {
        if (item.name.EndsWith("Photo") && finalSuspectSlotRect != null)
        {
            // Convert card's world position to screen space before checking distance to the screen-space HUD slot
            Vector2 cardScreenPos = Camera.main.WorldToScreenPoint(item.GetComponent<RectTransform>().position);
            Vector2 slotScreenPos = finalSuspectSlotRect.position;
            
            float distance = Vector2.Distance(cardScreenPos, slotScreenPos);
            
            if (distance <= 80f) // Snaps when dropped within 80 pixels in screen space
            {
                SnapCardToFinalSuspect(item.gameObject);
                
                string displayName = clueLookup.ContainsKey(item.name) ? clueLookup[item.name].displayName : item.name;
                ShowToast($"Accused: {displayName} is placed as the Prime Suspect!");
                
                if (ConnectionManager.Instance != null)
                {
                    ConnectionManager.Instance.UpdateConnections();
                }
                
                EvaluateAllBoardDeductions();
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
            
            accusedSuspectId = card.name;
        }
    }

    private void UpdateDeductionsLog(string globalAccusedId)
    {
        string log = "<b>CASE LOGS & EVIDENCE</b>\n\n";

        log += "• <b>Gambling & Revenge:</b>\n  ";
        if (solvedDeductions.Contains("diary_youngest"))
            log += "<color=green>[LOGGED] Diary links Akhil (Youngest) to disinheritance anger.</color>\n";
        else
            log += "<color=grey>[UNSOLVED] Link the Diary threat to a family member.</color>\n";

        log += "\n• <b>Adoption Secret:</b>\n  ";
        if (solvedDeductions.Contains("letter_youngest"))
            log += "<color=green>[LOGGED] Secret Letter reveals Akhil is adopted.</color>\n";
        else
            log += "<color=grey>[UNSOLVED] Link the Adoption Letter to the correct child.</color>\n";

        log += "\n• <b>Estate Registry Dispute:</b>\n  ";
        if (solvedDeductions.Contains("land_manager"))
            log += "<color=green>[LOGGED] Land record links Pillai (Manager) to fraud motive.</color>\n";
        else
            log += "<color=grey>[UNSOLVED] Link the Land Record to the accused registry manager.</color>\n";

        log += "\n• <b>Breached Vault:</b>\n  ";
        if (solvedDeductions.Contains("photo_eldest"))
            log += "<color=green>[LOGGED] Safe prints confirm Vikram (Eldest) searched for the will.</color>\n";
        else
            log += "<color=grey>[UNSOLVED] Identify who broke open the wall safe.</color>\n";

        log += "\n• <b>Prime Accusation:</b>\n  ";
        if (!string.IsNullOrEmpty(globalAccusedId))
        {
            string name = clueLookup.ContainsKey(globalAccusedId) ? clueLookup[globalAccusedId].displayName : globalAccusedId;
            log += $"<color=green>[ACCUSED] {name} is the accused culprit.</color>\n";
        }
        else
        {
            log += "<color=grey>[UNSOLVED] Drag the killer's photo into the FINAL SUSPECT frame.</color>\n";
        }

        notebookLogText.text = log;
    }

    public void VerifyDeductions()
    {
        EvaluateAllBoardDeductions();

        string globalAccusedId = "";
        for (int i = 0; i < 3; i++)
        {
            string accused = (i == activeBoardIndex) ? accusedSuspectId : boardStates[i].accusedSuspectId;
            if (!string.IsNullOrEmpty(accused))
            {
                globalAccusedId = accused;
            }
        }

        if (solvedDeductions.Count == 4 && globalAccusedId == "YoungestSonPhoto")
        {
            // Case solved!
            victoryPanel.transform.SetAsLastSibling();
            victoryPanel.SetActive(true);
            
            string victoryStory = "<b>Case File: The Death of Mr. Rajappan - CLOSED</b>\n\n" +
                                  "<b>The Truth:</b>\n" +
                                  "Your detective case board has laid bare the conspiracy. " +
                                  "While Vikram (Eldest Son) broke into the safe to seek the will, and Pillai (Manager) was embroiled in a land dispute, the actual killer was the Youngest Son, Akhil.\n\n" +
                                  "Desperate to clear gambling debts, Akhil discovered the secret adoption letter confirming he was adopted and had no legal birthright to the estate. " +
                                  "When Rajappan threatened to disinherit him, Akhil poisoned his father's nightly tea to inherit before the will could be modified.\n\n" +
                                  "With the red string of fate connecting the clues, you trapped the culprit in the Final Suspect slot. " +
                                  "Congratulations, Detective Rajappan! The case is solved!";
            
            victoryText.text = victoryStory;
            ShowToast("Excellent work, Detective! Case Solved!");
        }
        else
        {
            if (globalAccusedId != "YoungestSonPhoto" && !string.IsNullOrEmpty(globalAccusedId))
            {
                ShowToast("Detective: 'No, my prime suspect doesn't match the evidence. The timeline doesn't fit.'");
            }
            else
            {
                ShowToast("Detective: 'The board doesn't add up yet. I must connect more clues and accuse the true killer.'");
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
        card.transform.SetParent(bagContentPanel.transform, false);
        card.GetComponent<RectTransform>().localScale = new Vector3(0.4f, 0.4f, 0.4f);
        
        // Hide Pin
        Transform pin = card.transform.Find("Pin");
        if (pin != null) pin.gameObject.SetActive(false);
        
        // Setup appropriate anchors for layout group
        RectTransform rect = card.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        
        UpdateBagCounter();

        if (temporarilyHiddenBag)
        {
            temporarilyHiddenBag = false;
            ToggleBag();
        }
    }

    public void PlaceCardOnBoard(GameObject card, Vector2 screenPoint)
    {
        GameObject boardCanvasObj = GameObject.Find("Canvas");
        if (boardCanvasObj == null) return;
        
        Canvas boardCanvas = boardCanvasObj.GetComponent<Canvas>();
        RectTransform boardRect = boardCanvasObj.GetComponent<RectTransform>();
        
        card.transform.SetParent(boardCanvas.transform, false);
        RectTransform rect = card.GetComponent<RectTransform>();
        
        // Force anchors and pivot to center so positioned coordinates behave correctly on the board
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        
        rect.localScale = Vector3.one;

        // Restore card sizing
        if (card.name.EndsWith("Photo"))
        {
            rect.sizeDelta = new Vector2(162f, 198f);
        }
        else
        {
            rect.sizeDelta = new Vector2(99f, 119f);
        }
        
        // Show Pin
        Transform pin = card.transform.Find("Pin");
        if (pin != null) pin.gameObject.SetActive(true);
        
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            boardRect, 
            screenPoint, 
            Camera.main, 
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

        if (temporarilyHiddenBag)
        {
            temporarilyHiddenBag = false;
            ToggleBag();
        }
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

    public void ToggleSwitcher()
    {
        isSwitcherOpen = !isSwitcherOpen;
        if (switcherArrowText != null)
        {
            switcherArrowText.text = isSwitcherOpen ? ">" : "<";
        }
        if (switcherToggleCoroutine != null) StopCoroutine(switcherToggleCoroutine);
        
        float targetX = isSwitcherOpen ? -651.5f : -616.5f;
        float targetAlpha = isSwitcherOpen ? 1f : 0f;
        switcherToggleCoroutine = StartCoroutine(AnimateSwitcher(targetX, targetAlpha));
    }

    private System.Collections.IEnumerator AnimateSwitcher(float targetX, float targetAlpha)
    {
        RectTransform rect = switcherContainer.GetComponent<RectTransform>();
        CanvasGroup cg = switcherContainer.GetComponent<CanvasGroup>();
        float startX = rect.anchoredPosition.x;
        float startAlpha = cg.alpha;
        float elapsed = 0f;
        float duration = 0.2f;
        
        cg.blocksRaycasts = isSwitcherOpen;
        
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            t = t * t * (3f - 2f * t); // Smoothstep
            
            float x = Mathf.Lerp(startX, targetX, t);
            float alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
            cg.alpha = alpha;
            yield return null;
        }
        
        rect.anchoredPosition = new Vector2(targetX, rect.anchoredPosition.y);
        cg.alpha = targetAlpha;
        cg.blocksRaycasts = isSwitcherOpen;
        switcherToggleCoroutine = null;
    }

    public void UpdateBagCounter()
    {
        if (bagCounterText != null && bagContentPanel != null)
        {
            int count = bagContentPanel.transform.childCount;
            bagCounterText.text = count.ToString();
            bagCounterText.transform.parent.gameObject.SetActive(count > 0);
        }
    }

    public void SwitchBoard(int targetIndex)
    {
        if (targetIndex == activeBoardIndex) return;

        SaveBoardState(activeBoardIndex);
        ClearBoard();
        activeBoardIndex = targetIndex;
        LoadBoardState(activeBoardIndex);
        UpdateSwitcherHighlights();
        EvaluateAllBoardDeductions();

        ShowToast($"Switched to {GetSuspectDisplayName(boardStates[targetIndex].suspectId)}'s board.");
    }

    private void SaveBoardState(int index)
    {
        if (index < 0 || index >= boardStates.Count) return;
        
        BoardState state = boardStates[index];
        state.placedCardPositions.Clear();
        state.connections.Clear();
        state.accusedSuspectId = accusedSuspectId;

        GameObject boardCanvasObj = GameObject.Find("Canvas");
        if (boardCanvasObj != null)
        {
            for (int i = 0; i < boardCanvasObj.transform.childCount; i++)
            {
                Transform child = boardCanvasObj.transform.GetChild(i);
                DraggableItem dragItem = child.GetComponent<DraggableItem>();
                if (dragItem != null)
                {
                    RectTransform rect = child.GetComponent<RectTransform>();
                    state.placedCardPositions[child.name] = rect.anchoredPosition;
                }
            }
        }

        state.connections = GetActiveConnectionsList();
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
            
            ConnectionLine[] lines = FindObjectsOfType<ConnectionLine>();
            foreach (ConnectionLine line in lines)
            {
                Destroy(line.gameObject);
            }
        }

        GameObject boardCanvasObj = GameObject.Find("Canvas");
        if (boardCanvasObj != null)
        {
            List<GameObject> cardsOnBoard = new List<GameObject>();
            for (int i = 0; i < boardCanvasObj.transform.childCount; i++)
            {
                Transform child = boardCanvasObj.transform.GetChild(i);
                if (child.GetComponent<DraggableItem>() != null)
                {
                    cardsOnBoard.Add(child.gameObject);
                }
            }

            foreach (GameObject card in cardsOnBoard)
            {
                PutCardInBag(card);
            }
        }
        
        // Return snapped card to the bag if present
        if (!string.IsNullOrEmpty(accusedSuspectId))
        {
            GameObject accusedCard = GameObject.Find(accusedSuspectId);
            if (accusedCard != null)
            {
                PutCardInBag(accusedCard);
            }
            accusedSuspectId = "";
        }
    }

    private void LoadBoardState(int index)
    {
        if (index < 0 || index >= boardStates.Count) return;
        
        BoardState state = boardStates[index];
        accusedSuspectId = state.accusedSuspectId;

        // Restore cards
        foreach (var kvp in state.placedCardPositions)
        {
            GameObject card = GameObject.Find(kvp.Key);
            if (card != null)
            {
                card.transform.SetParent(GameObject.Find("Canvas").transform, false);
                RectTransform rect = card.GetComponent<RectTransform>();
                
                // Force anchors and pivot back to center to align with saved coordinates
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                
                rect.anchoredPosition = kvp.Value;
                rect.localScale = Vector3.one;
                
                // Restore card sizing
                if (kvp.Key.EndsWith("Photo"))
                {
                    rect.sizeDelta = new Vector2(162f, 198f);
                }
                else
                {
                    rect.sizeDelta = new Vector2(99f, 119f);
                }

                // Reset Z depth to lie flat on the board
                rect.localPosition = new Vector3(rect.localPosition.x, rect.localPosition.y, 0f);
                
                Transform pin = card.transform.Find("Pin");
                if (pin != null) pin.gameObject.SetActive(true);
            }
        }

        // Restore connections
        if (ConnectionManager.Instance != null)
        {
            foreach (var conn in state.connections)
            {
                GameObject card1 = GameObject.Find(conn[0]);
                GameObject card2 = GameObject.Find(conn[1]);
                if (card1 != null && card2 != null)
                {
                    Pin pin1 = card1.GetComponentInChildren<Pin>();
                    Pin pin2 = card2.GetComponentInChildren<Pin>();
                    if (pin1 != null && pin2 != null)
                      ConnectionManager.Instance.CreateConnection(pin1, pin2);
                }
            }
        }
        
        UpdateBagCounter();

        // Snap the accused suspect to the HUD Final Suspect slot if loaded
        if (!string.IsNullOrEmpty(state.accusedSuspectId))
        {
            GameObject accusedCard = GameObject.Find(state.accusedSuspectId);
            if (accusedCard != null)
            {
                SnapCardToFinalSuspect(accusedCard);
            }
        }
    }

    private void UpdateSwitcherHighlights()
    {
        for (int i = 0; i < switcherBorders.Count; i++)
        {
            if (switcherBorders[i] != null)
            {
                switcherBorders[i].enabled = (i == activeBoardIndex);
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
        solvedDeductions.Clear();
        
        for (int i = 0; i < 3; i++)
        {
            List<string[]> connList = (i == activeBoardIndex) 
                ? GetActiveConnectionsList() 
                : boardStates[i].connections;

            foreach (var conn in connList)
            {
                string c1 = conn[0];
                string c2 = conn[1];

                if ((c1 == "Diary" && c2 == "YoungestSonPhoto") || (c2 == "Diary" && c1 == "YoungestSonPhoto"))
                {
                    solvedDeductions.Add("diary_youngest");
                }
                if ((c1 == "Letter" && c2 == "YoungestSonPhoto") || (c2 == "Letter" && c1 == "YoungestSonPhoto"))
                {
                    solvedDeductions.Add("letter_youngest");
                }
                if ((c1 == "LandRecord" && c2 == "ManagerPhoto") || (c2 == "LandRecord" && c1 == "ManagerPhoto"))
                {
                    solvedDeductions.Add("land_manager");
                }
                if ((c1 == "PhotoEvidence" && c2 == "EldestSonPhoto") || (c2 == "PhotoEvidence" && c1 == "EldestSonPhoto"))
                {
                    solvedDeductions.Add("photo_eldest");
                }
            }
        }

        string globalAccusedId = "";
        for (int i = 0; i < 3; i++)
        {
            string accused = (i == activeBoardIndex) ? accusedSuspectId : boardStates[i].accusedSuspectId;
            if (!string.IsNullOrEmpty(accused))
            {
                globalAccusedId = accused;
            }
        }
        
        UpdateDeductionsLog(globalAccusedId);
    }

    private string GetSuspectDisplayName(string id)
    {
        if (id == "EldestSonPhoto") return "Vikram (Eldest Son)";
        if (id == "YoungestSonPhoto") return "Akhil (Youngest Son)";
        if (id == "ManagerPhoto") return "Mr. Pillai (Manager)";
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
}
