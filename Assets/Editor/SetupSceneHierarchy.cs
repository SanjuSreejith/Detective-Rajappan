#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UIOutline = UnityEngine.UI.Outline;
public static class SetupSceneHierarchy
{
    [MenuItem("Tools/Detective/Setup Scene Hierarchy")]
    public static void Setup()
    {
        var activeScene = EditorSceneManager.GetActiveScene();
        if (activeScene.name != "D Board")
        {
            if (Application.isBatchMode)
            {
                activeScene = EditorSceneManager.OpenScene("Assets/Scenes/D Board.unity");
            }
            else
            {
                EditorUtility.DisplayDialog("Setup Scene Hierarchy", "Please open the 'D Board' scene before running this setup.", "OK");
                return;
            }
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup Detective Board Hierarchy");
        int undoGroup = Undo.GetCurrentGroup();

        Debug.Log("[Setup] Starting scene hierarchy setup...");

        // 1. Find or create DetectiveGameEngine
        GameObject engine = GameObject.Find("DetectiveGameEngine");
        if (engine == null)
        {
            engine = new GameObject("DetectiveGameEngine");
            Undo.RegisterCreatedObjectUndo(engine, "Create DetectiveGameEngine");
        }
        if (engine.GetComponent<ConnectionManager>() == null)
        {
            Undo.AddComponent<ConnectionManager>(engine);
        }
        if (engine.GetComponent<DetectiveGameManager>() == null)
        {
            Undo.AddComponent<DetectiveGameManager>(engine);
        }
        
        // Load red string material
        Material redMat = Resources.Load<Material>("RedMaterial");
        if (redMat != null)
        {
            engine.GetComponent<ConnectionManager>().redStringMaterial = redMat;
        }

        // Disable playOnAwake on CorrectAudio and WrongAudio to prevent auto-play at startup
        GameObject correctAudioObj = GameObject.Find("CorrectAudio");
        if (correctAudioObj != null)
        {
            AudioSource src = correctAudioObj.GetComponent<AudioSource>();
            if (src != null)
            {
                Undo.RecordObject(src, "Disable playOnAwake on CorrectAudio");
                src.playOnAwake = false;
                EditorUtility.SetDirty(src);
            }
        }
        GameObject wrongAudioObj = GameObject.Find("WrongAudio");
        if (wrongAudioObj != null)
        {
            AudioSource src = wrongAudioObj.GetComponent<AudioSource>();
            if (src != null)
            {
                Undo.RecordObject(src, "Disable playOnAwake on WrongAudio");
                src.playOnAwake = false;
                EditorUtility.SetDirty(src);
            }
        }

        // 2. Find and configure Canvas
        GameObject boardCanvasObj = GameObject.Find("Canvas");
        if (boardCanvasObj == null)
        {
            ShowMessage("Error", "Could not find 'Canvas' in the scene! Setup aborted.");
            return;
        }
        Canvas boardCanvas = boardCanvasObj.GetComponent<Canvas>();
        
        // Remove unwanted Connection1
        GameObject conn1 = GameObject.Find("Connection1");
        if (conn1 != null)
        {
            Undo.DestroyObjectImmediate(conn1);
            Debug.Log("[Setup] Removed unwanted 'Connection1' object from hierarchy.");
        }

        // Find standard TMPro font asset
        TMP_FontAsset defaultFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (defaultFont == null)
        {
            // Fallback: search anywhere
            var tmpText = Object.FindAnyObjectByType<TextMeshProUGUI>();
            if (tmpText != null) defaultFont = tmpText.font;
        }

        Sprite pushpinSprite = LoadSprite("pushpin");

        // 3. Parent and configure suspect photos and labels
        string[] suspects = { "MaidPhoto", "EldestSonPhoto", "ManagerPhoto", "YoungestSonPhoto" };
        string[] suspectNames = { "MaidName", "EldestSonName", "ManagerName", "YoungestSonName" };
        string[] suspectDisplayNames = { "MAID", "ELDEST SON", "MANAGER", "YOUNGEST SON" };
        Vector2[] suspectPositions = { new Vector2(-300f, 135f), new Vector2(-100f, 135f), new Vector2(100f, 135f), new Vector2(300f, 135f) };
        Vector2 suspectSize = new Vector2(162f, 198f);

        for (int i = 0; i < suspects.Length; i++)
        {
            GameObject photoObj = GameObject.Find(suspects[i]);
            if (photoObj == null)
            {
                photoObj = new GameObject(suspects[i]);
                photoObj.transform.SetParent(boardCanvas.transform, false);
                Undo.RegisterCreatedObjectUndo(photoObj, "Create " + suspects[i]);
            }
            
            photoObj.transform.SetParent(boardCanvas.transform, false);
            RectTransform rect = photoObj.GetComponent<RectTransform>();
            if (rect == null) rect = photoObj.AddComponent<RectTransform>();
            
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = suspectPositions[i];
            rect.sizeDelta = suspectSize;
            rect.localScale = Vector3.one;

            if (photoObj.GetComponent<CanvasRenderer>() == null) photoObj.AddComponent<CanvasRenderer>();
            Image img = photoObj.GetComponent<Image>();
            if (img == null) img = photoObj.AddComponent<Image>();
            img.color = Color.white;
            img.raycastTarget = true;

            // Load sprite if clue info exists
            string spriteName = suspects[i].Replace("Photo", "").ToLower();
            if (spriteName == "eldestson") spriteName = "eldest_son";
            if (spriteName == "youngestson") spriteName = "youngest_son";
            Sprite photoSprite = LoadSprite(spriteName);
            if (photoSprite != null) img.sprite = photoSprite;

            if (photoObj.GetComponent<DraggableItem>() == null) Undo.AddComponent<DraggableItem>(photoObj);
            
            UIOutline shadow = photoObj.GetComponent<UIOutline>();
            if (shadow == null) shadow = photoObj.AddComponent<UIOutline>();
            shadow.effectColor = new Color(0.08f, 0.05f, 0.02f, 0.5f);
            shadow.effectDistance = new Vector2(2f, -3f);

            // Setup Pin
            Transform pinTransform = photoObj.transform.Find("Pin");
            GameObject pinObj;
            if (pinTransform == null)
            {
                pinObj = new GameObject("Pin");
                pinObj.transform.SetParent(photoObj.transform, false);
            }
            else
            {
                pinObj = pinTransform.gameObject;
            }
            RectTransform pinRect = pinObj.GetComponent<RectTransform>();
            if (pinRect == null) pinRect = pinObj.AddComponent<RectTransform>();
            pinRect.anchorMin = new Vector2(0.5f, 1f);
            pinRect.anchorMax = new Vector2(0.5f, 1f);
            pinRect.anchoredPosition = Vector2.zero;
            pinRect.sizeDelta = new Vector2(45f, 45f);

            if (pinObj.GetComponent<CanvasRenderer>() == null) pinObj.AddComponent<CanvasRenderer>();
            Image pinImg = pinObj.GetComponent<Image>();
            if (pinImg == null) pinImg = pinObj.AddComponent<Image>();
            pinImg.sprite = pushpinSprite;
            pinImg.raycastTarget = true;

            if (pinObj.GetComponent<Pin>() == null)
            {
                Pin pinScript = pinObj.AddComponent<Pin>();
                pinScript.pinImage = pinImg;
            }

            // Setup Name label background container
            string bgName = suspectNames[i] + "_Bg";
            Transform bgTransform = photoObj.transform.Find(bgName);
            GameObject bgObj;
            if (bgTransform == null)
            {
                bgObj = new GameObject(bgName);
                bgObj.transform.SetParent(photoObj.transform, false);
            }
            else
            {
                bgObj = bgTransform.gameObject;
            }
            RectTransform bgRect = bgObj.GetComponent<RectTransform>();
            if (bgRect == null) bgRect = bgObj.AddComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0.5f, 0.5f);
            bgRect.anchorMax = new Vector2(0.5f, 0.5f);
            bgRect.anchoredPosition = new Vector2(0f, -119f);
            bgRect.sizeDelta = new Vector2(162f, 34f);

            Image bgImg = bgObj.GetComponent<Image>();
            if (bgImg == null) bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.96f, 0.94f, 0.88f, 0.98f); // off-white parchment

            UIOutline bgOutline = bgObj.GetComponent<UIOutline>();
            if (bgOutline == null) bgOutline = bgObj.AddComponent<UIOutline>();
            bgOutline.effectColor = new Color(0.2f, 0.18f, 0.15f, 0.5f);
            bgOutline.effectDistance = new Vector2(1f, 1f);

            // Re-parent name text label under the background container
            GameObject labelObj = GameObject.Find(suspectNames[i]);
            if (labelObj == null)
            {
                labelObj = new GameObject(suspectNames[i]);
                labelObj.transform.SetParent(bgObj.transform, false);
            }
            else
            {
                labelObj.transform.SetParent(bgObj.transform, false);
            }
            RectTransform lblRect = labelObj.GetComponent<RectTransform>();
            if (lblRect == null) lblRect = labelObj.AddComponent<RectTransform>();
            lblRect.anchorMin = Vector2.zero;
            lblRect.anchorMax = Vector2.one;
            lblRect.offsetMin = Vector2.zero;
            lblRect.offsetMax = Vector2.zero;
            lblRect.anchoredPosition = Vector2.zero;

            TextMeshProUGUI txt = labelObj.GetComponent<TextMeshProUGUI>();
            if (txt == null) txt = labelObj.AddComponent<TextMeshProUGUI>();
            txt.font = defaultFont;
            txt.text = suspectDisplayNames[i];
            txt.fontSize = 20;
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = new Color(0.08f, 0.08f, 0.08f, 1f);
            txt.outlineWidth = 0.05f;
            txt.outlineColor = new Color(0.96f, 0.94f, 0.88f, 1f);
        }

        // 4. Setup Evidence Bottom Row
        string[] evidence = { "Letter", "Diary", "LandRecord", "PhotoEvidence", "PoisonVial", "WillDraft", "RegistryLog", "TeaCup", "BribeEnvelope", "StainedApron" };
        string[] evidenceResourceNames = { "letter", "diary", "land_record", "photo_evidence", "poison_vial", "will_draft", "registry_log", "tea_cup", "bribe_envelope", "stained_apron" };
        Vector2[] evidencePositions = {
            new Vector2(-450f, -120f),
            new Vector2(-350f, -120f),
            new Vector2(-250f, -120f),
            new Vector2(-150f, -120f),
            new Vector2(-50f, -120f),
            new Vector2(50f, -120f),
            new Vector2(150f, -120f),
            new Vector2(250f, -120f),
            new Vector2(350f, -120f),
            new Vector2(450f, -120f)
        };
        Vector2 evidenceSize = new Vector2(99f, 119f);

        for (int i = 0; i < evidence.Length; i++)
        {
            GameObject evObj = GameObject.Find(evidence[i]);
            if (evObj == null)
            {
                evObj = new GameObject(evidence[i]);
                evObj.transform.SetParent(boardCanvas.transform, false);
                Undo.RegisterCreatedObjectUndo(evObj, "Create " + evidence[i]);
            }
            
            evObj.transform.SetParent(boardCanvas.transform, false);
            RectTransform rect = evObj.GetComponent<RectTransform>();
            if (rect == null) rect = evObj.AddComponent<RectTransform>();

            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = evidencePositions[i];
            rect.sizeDelta = evidenceSize;
            rect.localScale = Vector3.one;

            if (evObj.GetComponent<CanvasRenderer>() == null) evObj.AddComponent<CanvasRenderer>();
            Image img = evObj.GetComponent<Image>();
            if (img == null) img = evObj.AddComponent<Image>();
            img.color = Color.white;
            img.raycastTarget = true;

            Sprite evSprite = LoadSprite(evidenceResourceNames[i]);
            if (evSprite != null) img.sprite = evSprite;

            if (evObj.GetComponent<DraggableItem>() == null) Undo.AddComponent<DraggableItem>(evObj);
            
            UIOutline shadow = evObj.GetComponent<UIOutline>();
            if (shadow == null) shadow = evObj.AddComponent<UIOutline>();
            shadow.effectColor = new Color(0.08f, 0.05f, 0.02f, 0.5f);
            shadow.effectDistance = new Vector2(2f, -3f);

            // Setup Pin
            Transform pinTransform = evObj.transform.Find("Pin");
            GameObject pinObj;
            if (pinTransform == null)
            {
                pinObj = new GameObject("Pin");
                pinObj.transform.SetParent(evObj.transform, false);
            }
            else
            {
                pinObj = pinTransform.gameObject;
            }
            RectTransform pinRect = pinObj.GetComponent<RectTransform>();
            if (pinRect == null) pinRect = pinObj.AddComponent<RectTransform>();
            pinRect.anchorMin = new Vector2(0.5f, 1f);
            pinRect.anchorMax = new Vector2(0.5f, 1f);
            pinRect.anchoredPosition = Vector2.zero;
            pinRect.sizeDelta = new Vector2(45f, 45f);

            if (pinObj.GetComponent<CanvasRenderer>() == null) pinObj.AddComponent<CanvasRenderer>();
            Image pinImg = pinObj.GetComponent<Image>();
            if (pinImg == null) pinImg = pinObj.AddComponent<Image>();
            pinImg.sprite = pushpinSprite;
            pinImg.raycastTarget = true;

            if (pinObj.GetComponent<Pin>() == null)
            {
                Pin pinScript = pinObj.AddComponent<Pin>();
                pinScript.pinImage = pinImg;
            }
        }

        // 5. Setup Sticky Notes
        string[] stickyNoteNames = { "StickyNote1", "StickyNote2", "StickyNote3", "StickyNote4" };
        string[] stickyNoteTexts = { "ADOPTED?", "LAND DISPUTE", "MOTIVE?", "REVENGE" };
        Vector2[] stickyNotePositions = { new Vector2(-220f, 10f), new Vector2(40f, 10f), new Vector2(170f, 10f), new Vector2(-90f, 10f) };
        float[] stickyNoteRotations = { 5f, -8f, 3f, -4f };

        for (int i = 0; i < 4; i++)
        {
            GameObject note = GameObject.Find(stickyNoteNames[i]);
            if (note == null)
            {
                note = new GameObject(stickyNoteNames[i]);
                note.transform.SetParent(boardCanvas.transform, false);
                Undo.RegisterCreatedObjectUndo(note, "Create " + stickyNoteNames[i]);
            }
            
            note.transform.SetParent(boardCanvas.transform, false);
            RectTransform rect = note.GetComponent<RectTransform>();
            if (rect == null) rect = note.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = stickyNotePositions[i];
            rect.sizeDelta = new Vector2(117f, 90f);
            rect.localEulerAngles = new Vector3(0f, 0f, stickyNoteRotations[i]);
            rect.localScale = Vector3.one;

            if (note.GetComponent<CanvasRenderer>() == null) note.AddComponent<CanvasRenderer>();
            Image img = note.GetComponent<Image>();
            if (img == null) img = note.AddComponent<Image>();
            img.color = new Color(0.98f, 0.92f, 0.5f, 0.95f); // sticky note yellow
            img.raycastTarget = true;

            if (note.GetComponent<DraggableItem>() == null) Undo.AddComponent<DraggableItem>(note);
            
            UIOutline shadow = note.GetComponent<UIOutline>();
            if (shadow == null) shadow = note.AddComponent<UIOutline>();
            shadow.effectColor = new Color(0.3f, 0.3f, 0.1f, 0.4f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);

            // Text Child
            Transform txtTransform = note.transform.Find("Text");
            GameObject txtObj;
            if (txtTransform == null)
            {
                txtObj = new GameObject("Text");
                txtObj.transform.SetParent(note.transform, false);
            }
            else
            {
                txtObj = txtTransform.gameObject;
            }
            RectTransform txtRect = txtObj.GetComponent<RectTransform>();
            if (txtRect == null) txtRect = txtObj.AddComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(8f, 8f);
            txtRect.offsetMax = new Vector2(-8f, -8f);

            TextMeshProUGUI tmpText = txtObj.GetComponent<TextMeshProUGUI>();
            if (tmpText == null) tmpText = txtObj.AddComponent<TextMeshProUGUI>();
            tmpText.font = defaultFont;
            tmpText.fontSize = 22;
            tmpText.color = new Color(0.08f, 0.08f, 0.08f, 1f);
            tmpText.fontStyle = FontStyles.Bold;
            tmpText.text = stickyNoteTexts[i];
            tmpText.alignment = TextAlignmentOptions.Center;
            tmpText.outlineWidth = 0.05f;
            tmpText.outlineColor = new Color(0.98f, 0.92f, 0.5f, 1f);

            // Pin Child
            Transform pinTransform = note.transform.Find("Pin");
            GameObject pinObj;
            if (pinTransform == null)
            {
                pinObj = new GameObject("Pin");
                pinObj.transform.SetParent(note.transform, false);
            }
            else
            {
                pinObj = pinTransform.gameObject;
            }
            RectTransform pinRect = pinObj.GetComponent<RectTransform>();
            if (pinRect == null) pinRect = pinObj.AddComponent<RectTransform>();
            pinRect.anchorMin = new Vector2(0.5f, 1f);
            pinRect.anchorMax = new Vector2(0.5f, 1f);
            pinRect.anchoredPosition = Vector2.zero;
            pinRect.sizeDelta = new Vector2(45f, 45f);

            if (pinObj.GetComponent<CanvasRenderer>() == null) pinObj.AddComponent<CanvasRenderer>();
            Image pinImg = pinObj.GetComponent<Image>();
            if (pinImg == null) pinImg = pinObj.AddComponent<Image>();
            pinImg.sprite = pushpinSprite;
            pinImg.raycastTarget = true;

            if (pinObj.GetComponent<Pin>() == null)
            {
                Pin pinScript = pinObj.AddComponent<Pin>();
                pinScript.pinImage = pinImg;
            }
        }

        // 6. Setup Board Title
        GameObject titleObj = GameObject.Find("BoardTitle");
        if (titleObj == null)
        {
            titleObj = new GameObject("BoardTitle");
            titleObj.transform.SetParent(boardCanvas.transform, false);
            Undo.RegisterCreatedObjectUndo(titleObj, "Create BoardTitle");
        }
        titleObj.transform.SetParent(boardCanvas.transform, false);
        RectTransform titleRect = titleObj.GetComponent<RectTransform>();
        if (titleRect == null) titleRect = titleObj.AddComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.anchoredPosition = new Vector2(0f, 275f);
        titleRect.sizeDelta = new Vector2(800f, 80f);
        titleRect.localScale = Vector3.one;

        TextMeshProUGUI titleTxt = titleObj.GetComponent<TextMeshProUGUI>();
        if (titleTxt == null) titleTxt = titleObj.AddComponent<TextMeshProUGUI>();
        titleTxt.font = defaultFont;
        titleTxt.fontSize = 48;
        titleTxt.color = Color.white;
        titleTxt.fontStyle = FontStyles.Bold;
        titleTxt.text = "MURDER INVESTIGATION";
        titleTxt.alignment = TextAlignmentOptions.Center;
        titleTxt.outlineWidth = 0.25f;
        titleTxt.outlineColor = Color.black;

        // 7. Setup Suspect Switchers (SuspectSwitchers & SwitcherToggleTab)
        GameObject switcherContainer = GameObject.Find("SuspectSwitchers");
        if (switcherContainer != null)
        {
            Undo.DestroyObjectImmediate(switcherContainer);
        }
        switcherContainer = new GameObject("SuspectSwitchers");
        switcherContainer.transform.SetParent(boardCanvas.transform, false);
        Undo.RegisterCreatedObjectUndo(switcherContainer, "Create SuspectSwitchers");

        switcherContainer.transform.SetParent(boardCanvas.transform, false);
        RectTransform switcherRect = switcherContainer.GetComponent<RectTransform>();
        if (switcherRect == null) switcherRect = switcherContainer.AddComponent<RectTransform>();
        switcherRect.anchorMin = new Vector2(0.5f, 0.5f);
        switcherRect.anchorMax = new Vector2(0.5f, 0.5f);
        switcherRect.pivot = new Vector2(0.5f, 0.5f);
        switcherRect.anchoredPosition = new Vector2(-616.5f, 40f);
        switcherRect.sizeDelta = new Vector2(90f, 440f);
        switcherRect.localScale = Vector3.one;

        if (switcherContainer.GetComponent<CanvasRenderer>() == null) switcherContainer.AddComponent<CanvasRenderer>();
        Image switcherBg = switcherContainer.GetComponent<Image>();
        if (switcherBg == null) switcherBg = switcherContainer.AddComponent<Image>();
        switcherBg.color = new Color(0.18f, 0.15f, 0.12f, 0.95f);

        UIOutline switcherOutline = switcherContainer.GetComponent<UIOutline>();
        if (switcherOutline == null) switcherOutline = switcherContainer.AddComponent<UIOutline>();
        switcherOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.5f);
        switcherOutline.effectDistance = new Vector2(1.5f, 1.5f);

        CanvasGroup switcherCG = switcherContainer.GetComponent<CanvasGroup>();
        if (switcherCG == null) switcherCG = switcherContainer.AddComponent<CanvasGroup>();
        switcherCG.alpha = 0f;
        switcherCG.blocksRaycasts = false;
        var sLayout = switcherContainer.GetComponent<VerticalLayoutGroup>();
        if (sLayout == null) sLayout = switcherContainer.AddComponent<VerticalLayoutGroup>();
        sLayout.spacing = 10f;
        sLayout.childAlignment = TextAnchor.UpperCenter;
        sLayout.childControlWidth = false;
        sLayout.childControlHeight = false;
        sLayout.childForceExpandWidth = false;
        sLayout.childForceExpandHeight = false;
        sLayout.padding = new RectOffset(5, 5, 15, 10);

        // Switcher Title
        Transform sTitleTransform = switcherContainer.transform.Find("SwitcherTitle");
        GameObject sTitleObj;
        if (sTitleTransform == null)
        {
            sTitleObj = new GameObject("SwitcherTitle");
            sTitleObj.transform.SetParent(switcherContainer.transform, false);
        }
        else
        {
            sTitleObj = sTitleTransform.gameObject;
        }
        RectTransform sTitleRect = sTitleObj.GetComponent<RectTransform>();
        if (sTitleRect == null) sTitleRect = sTitleObj.AddComponent<RectTransform>();
        sTitleRect.sizeDelta = new Vector2(80f, 20f);
        TextMeshProUGUI sTitleTxt = sTitleObj.GetComponent<TextMeshProUGUI>();
        if (sTitleTxt == null) sTitleTxt = sTitleObj.AddComponent<TextMeshProUGUI>();
        sTitleTxt.font = defaultFont;
        sTitleTxt.fontSize = 12;
        sTitleTxt.color = new Color(0.85f, 0.65f, 0.13f, 0.9f);
        sTitleTxt.text = "BOARDS";
        sTitleTxt.fontStyle = FontStyles.Bold;
        sTitleTxt.alignment = TextAlignmentOptions.Center;

        // Switcher buttons
        string[] switcherSprites = { "eldest_son", "youngest_son", "manager", "maid" };
        string[] switcherShortNames = { "VIKRAM\n(ELDEST)", "AKHIL\n(YOUNGEST)", "MR. PILLAI\n(MANAGER)", "MAID\n(STAFF)" };

        for (int i = 0; i < 4; i++)
        {
            string btnName = "SwitchBtn_" + i;
            Transform btnTransform = switcherContainer.transform.Find(btnName);
            GameObject btnObj;
            if (btnTransform == null)
            {
                btnObj = new GameObject(btnName);
                btnObj.transform.SetParent(switcherContainer.transform, false);
            }
            else
            {
                btnObj = btnTransform.gameObject;
            }
            RectTransform btnRt = btnObj.GetComponent<RectTransform>();
            if (btnRt == null) btnRt = btnObj.AddComponent<RectTransform>();
            btnRt.sizeDelta = new Vector2(80f, 90f);

            var vLayout = btnObj.GetComponent<VerticalLayoutGroup>();
            if (vLayout == null) vLayout = btnObj.AddComponent<VerticalLayoutGroup>();
            vLayout.spacing = 3f;
            vLayout.childAlignment = TextAnchor.UpperCenter;
            vLayout.childControlWidth = false;
            vLayout.childControlHeight = false;

            Transform frameTransform = btnObj.transform.Find("AvatarFrame");
            GameObject frameObj;
            if (frameTransform == null)
            {
                frameObj = new GameObject("AvatarFrame");
                frameObj.transform.SetParent(btnObj.transform, false);
            }
            else
            {
                frameObj = frameTransform.gameObject;
            }
            RectTransform frameRt = frameObj.GetComponent<RectTransform>();
            if (frameRt == null) frameRt = frameObj.AddComponent<RectTransform>();
            frameRt.sizeDelta = new Vector2(50f, 50f);

            if (frameObj.GetComponent<CanvasRenderer>() == null) frameObj.AddComponent<CanvasRenderer>();
            Image frameImg = frameObj.GetComponent<Image>();
            if (frameImg == null) frameImg = frameObj.AddComponent<Image>();
            frameImg.sprite = LoadSprite(switcherSprites[i]);
            if (frameObj.GetComponent<Button>() == null) frameObj.AddComponent<Button>();

            UIOutline borderOutline = frameObj.GetComponent<UIOutline>();
            if (borderOutline == null) borderOutline = frameObj.AddComponent<UIOutline>();
            borderOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 1f);
            borderOutline.effectDistance = new Vector2(2f, 2f);
            borderOutline.enabled = (i == 0);

            Transform labelTransform = btnObj.transform.Find("Label");
            GameObject labelObj;
            if (labelTransform == null)
            {
                labelObj = new GameObject("Label");
                labelObj.transform.SetParent(btnObj.transform, false);
            }
            else
            {
                labelObj = labelTransform.gameObject;
            }
            RectTransform lblRt = labelObj.GetComponent<RectTransform>();
            if (lblRt == null) lblRt = labelObj.AddComponent<RectTransform>();
            lblRt.sizeDelta = new Vector2(80f, 24f);

            TextMeshProUGUI lblTxt = labelObj.GetComponent<TextMeshProUGUI>();
            if (lblTxt == null) lblTxt = labelObj.AddComponent<TextMeshProUGUI>();
            lblTxt.font = defaultFont;
            lblTxt.fontSize = 8;
            lblTxt.color = Color.white;
            lblTxt.text = switcherShortNames[i];
            lblTxt.alignment = TextAlignmentOptions.Center;
            lblTxt.fontStyle = FontStyles.Bold;
        }

        // Switcher Toggle tab
        GameObject arrowBtnObj = GameObject.Find("SwitcherToggleTab");
        if (arrowBtnObj == null)
        {
            arrowBtnObj = new GameObject("SwitcherToggleTab");
            arrowBtnObj.transform.SetParent(boardCanvas.transform, false);
            Undo.RegisterCreatedObjectUndo(arrowBtnObj, "Create SwitcherToggleTab");
        }
        arrowBtnObj.transform.SetParent(boardCanvas.transform, false);
        RectTransform arrowBtnRect = arrowBtnObj.GetComponent<RectTransform>();
        if (arrowBtnRect == null) arrowBtnRect = arrowBtnObj.AddComponent<RectTransform>();
        arrowBtnRect.anchorMin = new Vector2(0.5f, 0.5f);
        arrowBtnRect.anchorMax = new Vector2(0.5f, 0.5f);
        arrowBtnRect.pivot = new Vector2(0.5f, 0.5f);
        arrowBtnRect.anchoredPosition = new Vector2(-589f, 40f);
        arrowBtnRect.sizeDelta = new Vector2(35f, 70f);
        arrowBtnRect.localScale = Vector3.one;

        if (arrowBtnObj.GetComponent<CanvasRenderer>() == null) arrowBtnObj.AddComponent<CanvasRenderer>();
        Image arrowBtnImg = arrowBtnObj.GetComponent<Image>();
        if (arrowBtnImg == null) arrowBtnImg = arrowBtnObj.AddComponent<Image>();
        arrowBtnImg.color = new Color(0.18f, 0.15f, 0.12f, 0.95f);
        if (arrowBtnObj.GetComponent<Button>() == null) arrowBtnObj.AddComponent<Button>();

        UIOutline arrowBtnOutline = arrowBtnObj.GetComponent<UIOutline>();
        if (arrowBtnOutline == null) arrowBtnOutline = arrowBtnObj.AddComponent<UIOutline>();
        arrowBtnOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.8f);
        arrowBtnOutline.effectDistance = new Vector2(1.5f, 1.5f);

        Transform arrowTxtTransform = arrowBtnObj.transform.Find("ArrowText");
        GameObject arrowTxtObj;
        if (arrowTxtTransform == null)
        {
            arrowTxtObj = new GameObject("ArrowText");
            arrowTxtObj.transform.SetParent(arrowBtnObj.transform, false);
        }
        else
        {
            arrowTxtObj = arrowTxtTransform.gameObject;
        }
        RectTransform arrowTxtRect = arrowTxtObj.GetComponent<RectTransform>();
        if (arrowTxtRect == null) arrowTxtRect = arrowTxtObj.AddComponent<RectTransform>();
        arrowTxtRect.anchorMin = Vector2.zero;
        arrowTxtRect.anchorMax = Vector2.one;
        arrowTxtRect.offsetMin = Vector2.zero;
        arrowTxtRect.offsetMax = Vector2.zero;

        TextMeshProUGUI arrowTxt = arrowTxtObj.GetComponent<TextMeshProUGUI>();
        if (arrowTxt == null) arrowTxt = arrowTxtObj.AddComponent<TextMeshProUGUI>();
        arrowTxt.font = defaultFont;
        arrowTxt.fontSize = 20;
        arrowTxt.color = new Color(0.85f, 0.65f, 0.13f, 1f);
        arrowTxt.text = "<";
        arrowTxt.alignment = TextAlignmentOptions.Center;

        switcherContainer.transform.SetAsLastSibling();
        arrowBtnObj.transform.SetAsLastSibling();

        // 8. Create or configure HUDCanvas (Screen Space Canvas)
        GameObject hudCanvasObj = GameObject.Find("HUDCanvas");
        if (hudCanvasObj == null)
        {
            hudCanvasObj = new GameObject("HUDCanvas");
            Undo.RegisterCreatedObjectUndo(hudCanvasObj, "Create HUDCanvas");
        }
        Canvas hudCanvas = hudCanvasObj.GetComponent<Canvas>();
        if (hudCanvas == null) hudCanvas = hudCanvasObj.AddComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        
        CanvasScaler scaler = hudCanvasObj.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = hudCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (hudCanvasObj.GetComponent<GraphicRaycaster>() == null) hudCanvasObj.AddComponent<GraphicRaycaster>();
        hudCanvasObj.transform.SetAsLastSibling();

        // Setup ToastToast
        Transform toastTransform = hudCanvasObj.transform.Find("ToastToast");
        GameObject toastObj;
        if (toastTransform == null)
        {
            toastObj = new GameObject("ToastToast");
            toastObj.transform.SetParent(hudCanvasObj.transform, false);
        }
        else
        {
            toastObj = toastTransform.gameObject;
        }
        RectTransform toastRect = toastObj.GetComponent<RectTransform>();
        if (toastRect == null) toastRect = toastObj.AddComponent<RectTransform>();
        toastRect.anchorMin = new Vector2(0.5f, 1f);
        toastRect.anchorMax = new Vector2(0.5f, 1f);
        toastRect.anchoredPosition = new Vector2(0f, -40f);
        toastRect.sizeDelta = new Vector2(800f, 100f);
        toastRect.localScale = Vector3.one;

        TextMeshProUGUI toastTxt = toastObj.GetComponent<TextMeshProUGUI>();
        if (toastTxt == null) toastTxt = toastObj.AddComponent<TextMeshProUGUI>();
        toastTxt.font = defaultFont;
        toastTxt.fontSize = 26;
        toastTxt.color = Color.yellow;
        toastTxt.alignment = TextAlignmentOptions.Center;
        toastObj.SetActive(false);

        // Setup NotebookPanel
        Transform notebookTransform = hudCanvasObj.transform.Find("NotebookPanel");
        GameObject notebookPanel;
        if (notebookTransform == null)
        {
            notebookPanel = new GameObject("NotebookPanel");
            notebookPanel.transform.SetParent(hudCanvasObj.transform, false);
        }
        else
        {
            notebookPanel = notebookTransform.gameObject;
        }
        RectTransform notebookRect = notebookPanel.GetComponent<RectTransform>();
        if (notebookRect == null) notebookRect = notebookPanel.AddComponent<RectTransform>();
        notebookRect.anchorMin = new Vector2(1f, 0.5f);
        notebookRect.anchorMax = new Vector2(1f, 0.5f);
        notebookRect.pivot = new Vector2(1f, 0.5f);
        notebookRect.anchoredPosition = new Vector2(-30f, 0f);
        notebookRect.sizeDelta = new Vector2(500f, 600f);
        notebookRect.localScale = Vector3.zero;

        if (notebookPanel.GetComponent<CanvasRenderer>() == null) notebookPanel.AddComponent<CanvasRenderer>();
        Image notebookBg = notebookPanel.GetComponent<Image>();
        if (notebookBg == null) notebookBg = notebookPanel.AddComponent<Image>();
        notebookBg.color = new Color(0.12f, 0.09f, 0.07f, 0.96f);

        UIOutline notebookOutline = notebookPanel.GetComponent<UIOutline>();
        if (notebookOutline == null) notebookOutline = notebookPanel.AddComponent<UIOutline>();
        notebookOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.5f);
        notebookOutline.effectDistance = new Vector2(1.5f, 1.5f);

        CanvasGroup notebookCG = notebookPanel.GetComponent<CanvasGroup>();
        if (notebookCG == null) notebookCG = notebookPanel.AddComponent<CanvasGroup>();
        notebookCG.alpha = 0f;
        notebookCG.blocksRaycasts = false;

        notebookPanel.SetActive(true);

        // Notebook Title
        Transform nbTitleTransform = notebookPanel.transform.Find("NotebookTitle");
        GameObject nbTitleObj;
        if (nbTitleTransform == null)
        {
            nbTitleObj = new GameObject("NotebookTitle");
            nbTitleObj.transform.SetParent(notebookPanel.transform, false);
        }
        else
        {
            nbTitleObj = nbTitleTransform.gameObject;
        }
        RectTransform nbTitleRect = nbTitleObj.GetComponent<RectTransform>();
        if (nbTitleRect == null) nbTitleRect = nbTitleObj.AddComponent<RectTransform>();
        nbTitleRect.anchorMin = new Vector2(0.5f, 1f);
        nbTitleRect.anchorMax = new Vector2(0.5f, 1f);
        nbTitleRect.anchoredPosition = new Vector2(0f, -30f);
        nbTitleRect.sizeDelta = new Vector2(300f, 40f);
        nbTitleRect.localScale = Vector3.one;

        TextMeshProUGUI nbTitleTxt = nbTitleObj.GetComponent<TextMeshProUGUI>();
        if (nbTitleTxt == null) nbTitleTxt = nbTitleObj.AddComponent<TextMeshProUGUI>();
        nbTitleTxt.font = defaultFont;
        nbTitleTxt.fontSize = 28;
        nbTitleTxt.color = new Color(0.85f, 0.65f, 0.13f, 1f);
        nbTitleTxt.text = "DETECTIVE LOG";
        nbTitleTxt.fontStyle = FontStyles.Bold;
        nbTitleTxt.alignment = TextAlignmentOptions.Center;

        // Notebook Close Button
        Transform nbCloseBtnTransform = notebookPanel.transform.Find("NotebookCloseBtn");
        GameObject nbCloseBtnObj;
        if (nbCloseBtnTransform == null)
        {
            nbCloseBtnObj = new GameObject("NotebookCloseBtn");
            nbCloseBtnObj.transform.SetParent(notebookPanel.transform, false);
        }
        else
        {
            nbCloseBtnObj = nbCloseBtnTransform.gameObject;
        }
        RectTransform nbCloseRect = nbCloseBtnObj.GetComponent<RectTransform>();
        if (nbCloseRect == null) nbCloseRect = nbCloseBtnObj.AddComponent<RectTransform>();
        nbCloseRect.anchorMin = new Vector2(1f, 1f);
        nbCloseRect.anchorMax = new Vector2(1f, 1f);
        nbCloseRect.anchoredPosition = new Vector2(-25f, -25f);
        nbCloseRect.sizeDelta = new Vector2(30f, 30f);
        nbCloseRect.localScale = Vector3.one;

        if (nbCloseBtnObj.GetComponent<CanvasRenderer>() == null) nbCloseBtnObj.AddComponent<CanvasRenderer>();
        Image nbCloseImg = nbCloseBtnObj.GetComponent<Image>();
        if (nbCloseImg == null) nbCloseImg = nbCloseBtnObj.AddComponent<Image>();
        nbCloseImg.color = new Color(0.6f, 0.15f, 0.15f, 1f);
        if (nbCloseBtnObj.GetComponent<Button>() == null) nbCloseBtnObj.AddComponent<Button>();

        UIOutline nbCloseOutline = nbCloseBtnObj.GetComponent<UIOutline>();
        if (nbCloseOutline == null) nbCloseOutline = nbCloseBtnObj.AddComponent<UIOutline>();
        nbCloseOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.8f);
        nbCloseOutline.effectDistance = new Vector2(1f, 1f);

        Transform nbCloseTxtTransform = nbCloseBtnObj.transform.Find("NotebookCloseTxt");
        GameObject nbCloseTxtObj;
        if (nbCloseTxtTransform == null)
        {
            nbCloseTxtObj = new GameObject("NotebookCloseTxt");
            nbCloseTxtObj.transform.SetParent(nbCloseBtnObj.transform, false);
        }
        else
        {
            nbCloseTxtObj = nbCloseTxtTransform.gameObject;
        }
        RectTransform nbCloseTxtRect = nbCloseTxtObj.GetComponent<RectTransform>();
        if (nbCloseTxtRect == null) nbCloseTxtRect = nbCloseTxtObj.AddComponent<RectTransform>();
        nbCloseTxtRect.anchorMin = new Vector2(0.5f, 0.5f);
        nbCloseTxtRect.anchorMax = new Vector2(0.5f, 0.5f);
        nbCloseTxtRect.anchoredPosition = Vector2.zero;
        nbCloseTxtRect.sizeDelta = new Vector2(20f, 20f);

        TextMeshProUGUI nbCloseTxt = nbCloseTxtObj.GetComponent<TextMeshProUGUI>();
        if (nbCloseTxt == null) nbCloseTxt = nbCloseTxtObj.AddComponent<TextMeshProUGUI>();
        nbCloseTxt.font = defaultFont;
        nbCloseTxt.fontSize = 16;
        nbCloseTxt.color = Color.white;
        nbCloseTxt.text = "X";
        nbCloseTxt.alignment = TextAlignmentOptions.Center;
        nbCloseTxt.fontStyle = FontStyles.Bold;

        // Notebook Log Scroll View (Vertical scrolling container for dynamic text overflow)
        Transform scrollViewTransform = notebookPanel.transform.Find("LogScrollView");
        GameObject scrollViewObj;
        if (scrollViewTransform == null)
        {
            scrollViewObj = new GameObject("LogScrollView");
            scrollViewObj.transform.SetParent(notebookPanel.transform, false);
        }
        else
        {
            scrollViewObj = scrollViewTransform.gameObject;
        }
        RectTransform scrollRectTrans = scrollViewObj.GetComponent<RectTransform>();
        if (scrollRectTrans == null) scrollRectTrans = scrollViewObj.AddComponent<RectTransform>();
        scrollRectTrans.anchorMin = Vector2.zero;
        scrollRectTrans.anchorMax = Vector2.one;
        scrollRectTrans.offsetMin = new Vector2(25f, 25f);
        scrollRectTrans.offsetMax = new Vector2(-25f, -80f);
        scrollRectTrans.localScale = Vector3.one;

        ScrollRect notebookScroll = scrollViewObj.GetComponent<ScrollRect>();
        if (notebookScroll == null) notebookScroll = scrollViewObj.AddComponent<ScrollRect>();
        notebookScroll.horizontal = false;
        notebookScroll.vertical = true;
        notebookScroll.movementType = ScrollRect.MovementType.Clamped;

        // Viewport
        Transform viewportTransform = scrollViewObj.transform.Find("Viewport");
        GameObject viewportObj;
        if (viewportTransform == null)
        {
            viewportObj = new GameObject("Viewport");
            viewportObj.transform.SetParent(scrollViewObj.transform, false);
        }
        else
        {
            viewportObj = viewportTransform.gameObject;
        }
        RectTransform viewRectTrans = viewportObj.GetComponent<RectTransform>();
        if (viewRectTrans == null) viewRectTrans = viewportObj.AddComponent<RectTransform>();
        viewRectTrans.anchorMin = Vector2.zero;
        viewRectTrans.anchorMax = Vector2.one;
        viewRectTrans.offsetMin = Vector2.zero;
        viewRectTrans.offsetMax = Vector2.zero;
        viewRectTrans.localScale = Vector3.one;

        if (viewportObj.GetComponent<CanvasRenderer>() == null) viewportObj.AddComponent<CanvasRenderer>();
        Image viewImg = viewportObj.GetComponent<Image>();
        if (viewImg == null) viewImg = viewportObj.AddComponent<Image>();
        viewImg.color = Color.clear;
        viewImg.raycastTarget = true;

        if (viewportObj.GetComponent<RectMask2D>() == null) viewportObj.AddComponent<RectMask2D>();

        // Content
        Transform contentTransform = viewportObj.transform.Find("Content");
        GameObject contentObj;
        if (contentTransform == null)
        {
            contentObj = new GameObject("Content");
            contentObj.transform.SetParent(viewportObj.transform, false);
        }
        else
        {
            contentObj = contentTransform.gameObject;
        }
        RectTransform contentRectTrans = contentObj.GetComponent<RectTransform>();
        if (contentRectTrans == null) contentRectTrans = contentObj.AddComponent<RectTransform>();
        contentRectTrans.anchorMin = new Vector2(0f, 1f);
        contentRectTrans.anchorMax = new Vector2(1f, 1f);
        contentRectTrans.pivot = new Vector2(0.5f, 1f);
        contentRectTrans.anchoredPosition = Vector2.zero;
        contentRectTrans.sizeDelta = new Vector2(0f, 0f);
        contentRectTrans.localScale = Vector3.one;

        ContentSizeFitter sizeFitter = contentObj.GetComponent<ContentSizeFitter>();
        if (sizeFitter == null) sizeFitter = contentObj.AddComponent<ContentSizeFitter>();
        sizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        sizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TextMeshProUGUI nbLogTxt = contentObj.GetComponent<TextMeshProUGUI>();
        if (nbLogTxt == null) nbLogTxt = contentObj.AddComponent<TextMeshProUGUI>();
        nbLogTxt.font = defaultFont;
        nbLogTxt.fontSize = 22;
        nbLogTxt.color = new Color(0.9f, 0.9f, 0.9f, 1f);
        nbLogTxt.alignment = TextAlignmentOptions.TopLeft;
        nbLogTxt.enableWordWrapping = true;
        nbLogTxt.overflowMode = TextOverflowModes.Overflow;

        notebookScroll.content = contentRectTrans;
        notebookScroll.viewport = viewRectTrans;

        // Destroy legacy elements to keep hierarchy clean
        Transform legacyLog = notebookPanel.transform.Find("NotebookLog");
        if (legacyLog != null)
        {
            Undo.DestroyObjectImmediate(legacyLog.gameObject);
        }
        Transform solveTransform = notebookPanel.transform.Find("SolveButton");
        if (solveTransform != null)
        {
            Undo.DestroyObjectImmediate(solveTransform.gameObject);
        }

        // Toggle Notebook Button
        Transform toggleTransform = hudCanvasObj.transform.Find("ToggleNotebookButton");
        GameObject toggleBtnObj;
        if (toggleTransform == null)
        {
            toggleBtnObj = new GameObject("ToggleNotebookButton");
            toggleBtnObj.transform.SetParent(hudCanvasObj.transform, false);
        }
        else
        {
            toggleBtnObj = toggleTransform.gameObject;
        }
        RectTransform toggleRect = toggleBtnObj.GetComponent<RectTransform>();
        if (toggleRect == null) toggleRect = toggleBtnObj.AddComponent<RectTransform>();
        toggleRect.anchorMin = new Vector2(1f, 1f);
        toggleRect.anchorMax = new Vector2(1f, 1f);
        toggleRect.anchoredPosition = new Vector2(-100f, -40f);
        toggleRect.sizeDelta = new Vector2(160f, 40f);
        toggleRect.localScale = Vector3.one;

        if (toggleBtnObj.GetComponent<CanvasRenderer>() == null) toggleBtnObj.AddComponent<CanvasRenderer>();
        Image toggleImg = toggleBtnObj.GetComponent<Image>();
        if (toggleImg == null) toggleImg = toggleBtnObj.AddComponent<Image>();
        toggleImg.color = new Color(0.12f, 0.12f, 0.12f, 0.9f);
        if (toggleBtnObj.GetComponent<Button>() == null) toggleBtnObj.AddComponent<Button>();

        Transform toggleTxtTransform = toggleBtnObj.transform.Find("ToggleText");
        GameObject toggleTxtObj;
        if (toggleTxtTransform == null)
        {
            toggleTxtObj = new GameObject("ToggleText");
            toggleTxtObj.transform.SetParent(toggleBtnObj.transform, false);
        }
        else
        {
            toggleTxtObj = toggleTxtTransform.gameObject;
        }
        RectTransform toggleTxtRect = toggleTxtObj.GetComponent<RectTransform>();
        if (toggleTxtRect == null) toggleTxtRect = toggleTxtObj.AddComponent<RectTransform>();
        toggleTxtRect.anchorMin = new Vector2(0.5f, 0.5f);
        toggleTxtRect.anchorMax = new Vector2(0.5f, 0.5f);
        toggleTxtRect.anchoredPosition = Vector2.zero;
        toggleTxtRect.sizeDelta = new Vector2(140f, 25f);

        TextMeshProUGUI toggleTxt = toggleTxtObj.GetComponent<TextMeshProUGUI>();
        if (toggleTxt == null) toggleTxt = toggleTxtObj.AddComponent<TextMeshProUGUI>();
        toggleTxt.font = defaultFont;
        toggleTxt.fontSize = 16;
        toggleTxt.color = Color.white;
        toggleTxt.text = "CASE LOGS";
        toggleTxt.fontStyle = FontStyles.Bold;
        toggleTxt.alignment = TextAlignmentOptions.Center;

        // Inspector Blocker
        Transform inspBgTransform = hudCanvasObj.transform.Find("InspectorBg");
        GameObject inspectorBg;
        if (inspBgTransform == null)
        {
            inspectorBg = new GameObject("InspectorBg");
            inspectorBg.transform.SetParent(hudCanvasObj.transform, false);
        }
        else
        {
            inspectorBg = inspBgTransform.gameObject;
        }
        RectTransform inspBgRect = inspectorBg.GetComponent<RectTransform>();
        if (inspBgRect == null) inspBgRect = inspectorBg.AddComponent<RectTransform>();
        inspBgRect.anchorMin = Vector2.zero;
        inspBgRect.anchorMax = Vector2.one;
        inspBgRect.offsetMin = Vector2.zero;
        inspBgRect.offsetMax = Vector2.zero;
        inspBgRect.localScale = Vector3.one;

        if (inspectorBg.GetComponent<CanvasRenderer>() == null) inspectorBg.AddComponent<CanvasRenderer>();
        Image inspBgImg = inspectorBg.GetComponent<Image>();
        if (inspBgImg == null) inspBgImg = inspectorBg.AddComponent<Image>();
        inspBgImg.color = new Color(0f, 0f, 0f, 0.6f);
        if (inspectorBg.GetComponent<Button>() == null) inspectorBg.AddComponent<Button>();
        inspectorBg.SetActive(false);

        // Inspector Panel
        Transform inspTransform = hudCanvasObj.transform.Find("InspectorPanel");
        GameObject inspectorPanel;
        if (inspTransform == null)
        {
            inspectorPanel = new GameObject("InspectorPanel");
            inspectorPanel.transform.SetParent(hudCanvasObj.transform, false);
        }
        else
        {
            inspectorPanel = inspTransform.gameObject;
        }
        RectTransform inspRect = inspectorPanel.GetComponent<RectTransform>();
        if (inspRect == null) inspRect = inspectorPanel.AddComponent<RectTransform>();
        inspRect.anchorMin = new Vector2(0f, 0.5f);
        inspRect.anchorMax = new Vector2(0f, 0.5f);
        inspRect.pivot = new Vector2(0f, 0.5f);
        inspRect.anchoredPosition = new Vector2(30f, 0f);
        inspRect.sizeDelta = new Vector2(340f, 600f);
        inspRect.localScale = Vector3.one;

        if (inspectorPanel.GetComponent<CanvasRenderer>() == null) inspectorPanel.AddComponent<CanvasRenderer>();
        Image inspImg = inspectorPanel.GetComponent<Image>();
        if (inspImg == null) inspImg = inspectorPanel.AddComponent<Image>();
        inspImg.color = new Color(0.12f, 0.09f, 0.07f, 0.96f);

        UIOutline inspOutline = inspectorPanel.GetComponent<UIOutline>();
        if (inspOutline == null) inspOutline = inspectorPanel.AddComponent<UIOutline>();
        inspOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.5f);
        inspOutline.effectDistance = new Vector2(1.5f, 1.5f);

        inspectorPanel.SetActive(false);

        // Inspector Art
        Transform inspArtTransform = inspectorPanel.transform.Find("InspectorArt");
        GameObject inspArtObj;
        if (inspArtTransform == null)
        {
            inspArtObj = new GameObject("InspectorArt");
            inspArtObj.transform.SetParent(inspectorPanel.transform, false);
        }
        else
        {
            inspArtObj = inspArtTransform.gameObject;
        }
        RectTransform inspArtRect = inspArtObj.GetComponent<RectTransform>();
        if (inspArtRect == null) inspArtRect = inspArtObj.AddComponent<RectTransform>();
        inspArtRect.anchorMin = new Vector2(0.5f, 1f);
        inspArtRect.anchorMax = new Vector2(0.5f, 1f);
        inspArtRect.anchoredPosition = new Vector2(0f, -140f);
        inspArtRect.sizeDelta = new Vector2(180f, 220f);
        inspArtRect.localScale = Vector3.one;

        if (inspArtObj.GetComponent<CanvasRenderer>() == null) inspArtObj.AddComponent<CanvasRenderer>();
        Image inspArt = inspArtObj.GetComponent<Image>();
        if (inspArt == null) inspArt = inspArtObj.AddComponent<Image>();
        inspArt.preserveAspect = true;

        // Inspector Title
        Transform inspTitleTransform = inspectorPanel.transform.Find("InspectorTitle");
        GameObject inspTitleObj;
        if (inspTitleTransform == null)
        {
            inspTitleObj = new GameObject("InspectorTitle");
            inspTitleObj.transform.SetParent(inspectorPanel.transform, false);
        }
        else
        {
            inspTitleObj = inspTitleTransform.gameObject;
        }
        RectTransform inspTitleRect = inspTitleObj.GetComponent<RectTransform>();
        if (inspTitleRect == null) inspTitleRect = inspTitleObj.AddComponent<RectTransform>();
        inspTitleRect.anchorMin = new Vector2(0.5f, 1f);
        inspTitleRect.anchorMax = new Vector2(0.5f, 1f);
        inspTitleRect.anchoredPosition = new Vector2(0f, -270f);
        inspTitleRect.sizeDelta = new Vector2(300f, 50f);
        inspTitleRect.localScale = Vector3.one;

        TextMeshProUGUI inspTitle = inspTitleObj.GetComponent<TextMeshProUGUI>();
        if (inspTitle == null) inspTitle = inspTitleObj.AddComponent<TextMeshProUGUI>();
        inspTitle.font = defaultFont;
        inspTitle.fontSize = 24;
        inspTitle.color = Color.white;
        inspTitle.alignment = TextAlignmentOptions.Center;

        // Inspector Text
        Transform inspTextTransform = inspectorPanel.transform.Find("InspectorText");
        GameObject inspTextObj;
        if (inspTextTransform == null)
        {
            inspTextObj = new GameObject("InspectorText");
            inspTextObj.transform.SetParent(inspectorPanel.transform, false);
        }
        else
        {
            inspTextObj = inspTextTransform.gameObject;
        }
        RectTransform inspTextRect = inspTextObj.GetComponent<RectTransform>();
        if (inspTextRect == null) inspTextRect = inspTextObj.AddComponent<RectTransform>();
        inspTextRect.anchorMin = new Vector2(0.5f, 0.5f);
        inspTextRect.anchorMax = new Vector2(0.5f, 0.5f);
        inspTextRect.anchoredPosition = new Vector2(0f, -140f);
        inspTextRect.sizeDelta = new Vector2(280f, 200f);
        inspTextRect.localScale = Vector3.one;

        TextMeshProUGUI inspText = inspTextObj.GetComponent<TextMeshProUGUI>();
        if (inspText == null) inspText = inspTextObj.AddComponent<TextMeshProUGUI>();
        inspText.font = defaultFont;
        inspText.fontSize = 18;
        inspText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
        inspText.alignment = TextAlignmentOptions.TopLeft;
        inspText.enableWordWrapping = true;
        inspText.overflowMode = TextOverflowModes.Overflow;

        // Inspector Close
        Transform inspCloseTransform = inspectorPanel.transform.Find("CloseBtn");
        GameObject inspCloseObj;
        if (inspCloseTransform == null)
        {
            inspCloseObj = new GameObject("CloseBtn");
            inspCloseObj.transform.SetParent(inspectorPanel.transform, false);
        }
        else
        {
            inspCloseObj = inspCloseTransform.gameObject;
        }
        RectTransform inspCloseRect = inspCloseObj.GetComponent<RectTransform>();
        if (inspCloseRect == null) inspCloseRect = inspCloseObj.AddComponent<RectTransform>();
        inspCloseRect.anchorMin = new Vector2(1f, 1f);
        inspCloseRect.anchorMax = new Vector2(1f, 1f);
        inspCloseRect.anchoredPosition = new Vector2(-25f, -25f);
        inspCloseRect.sizeDelta = new Vector2(30f, 30f);
        inspCloseRect.localScale = Vector3.one;

        if (inspCloseObj.GetComponent<CanvasRenderer>() == null) inspCloseObj.AddComponent<CanvasRenderer>();
        Image inspCloseImg = inspCloseObj.GetComponent<Image>();
        if (inspCloseImg == null) inspCloseImg = inspCloseObj.AddComponent<Image>();
        inspCloseImg.color = new Color(0.6f, 0.15f, 0.15f, 1f);
        if (inspCloseObj.GetComponent<Button>() == null) inspCloseObj.AddComponent<Button>();

        UIOutline inspCloseOutline = inspCloseObj.GetComponent<UIOutline>();
        if (inspCloseOutline == null) inspCloseOutline = inspCloseObj.AddComponent<UIOutline>();
        inspCloseOutline.effectColor = Color.white;
        inspCloseOutline.effectDistance = new Vector2(1f, 1f);

        Transform inspCloseTxtTransform = inspCloseObj.transform.Find("CloseTxt");
        GameObject inspCloseTxtObj;
        if (inspCloseTxtTransform == null)
        {
            inspCloseTxtObj = new GameObject("CloseTxt");
            inspCloseTxtObj.transform.SetParent(inspCloseObj.transform, false);
        }
        else
        {
            inspCloseTxtObj = inspCloseTxtTransform.gameObject;
        }
        RectTransform inspCloseTxtRect = inspCloseTxtObj.GetComponent<RectTransform>();
        if (inspCloseTxtRect == null) inspCloseTxtRect = inspCloseTxtObj.AddComponent<RectTransform>();
        inspCloseTxtRect.anchorMin = new Vector2(0.5f, 0.5f);
        inspCloseTxtRect.anchorMax = new Vector2(0.5f, 0.5f);
        inspCloseTxtRect.anchoredPosition = Vector2.zero;
        inspCloseTxtRect.sizeDelta = new Vector2(20f, 20f);

        TextMeshProUGUI inspCloseTxt = inspCloseTxtObj.GetComponent<TextMeshProUGUI>();
        if (inspCloseTxt == null) inspCloseTxt = inspCloseTxtObj.AddComponent<TextMeshProUGUI>();
        inspCloseTxt.font = defaultFont;
        inspCloseTxt.fontSize = 16;
        inspCloseTxt.color = Color.white;
        inspCloseTxt.text = "X";
        inspCloseTxt.alignment = TextAlignmentOptions.Center;
        inspCloseTxt.fontStyle = FontStyles.Bold;

        // Victory Panel
        Transform vicTransform = hudCanvasObj.transform.Find("VictoryPanel");
        GameObject victoryPanel;
        if (vicTransform == null)
        {
            victoryPanel = new GameObject("VictoryPanel");
            victoryPanel.transform.SetParent(hudCanvasObj.transform, false);
        }
        else
        {
            victoryPanel = vicTransform.gameObject;
        }
        RectTransform vicRect = victoryPanel.GetComponent<RectTransform>();
        if (vicRect == null) vicRect = victoryPanel.AddComponent<RectTransform>();
        vicRect.anchorMin = new Vector2(0.5f, 0.5f);
        vicRect.anchorMax = new Vector2(0.5f, 0.5f);
        vicRect.pivot = new Vector2(0.5f, 0.5f);
        vicRect.anchoredPosition = Vector2.zero;
        vicRect.sizeDelta = new Vector2(900f, 500f);
        vicRect.localScale = Vector3.one;

        if (victoryPanel.GetComponent<CanvasRenderer>() == null) victoryPanel.AddComponent<CanvasRenderer>();
        Image vicImg = victoryPanel.GetComponent<Image>();
        if (vicImg == null) vicImg = victoryPanel.AddComponent<Image>();
        vicImg.color = new Color(0.05f, 0.05f, 0.05f, 0.98f);
        victoryPanel.SetActive(false);

        // Victory Header
        Transform vicHeaderTransform = victoryPanel.transform.Find("VictoryHeader");
        GameObject vicHeaderObj;
        if (vicHeaderTransform == null)
        {
            vicHeaderObj = new GameObject("VictoryHeader");
            vicHeaderObj.transform.SetParent(victoryPanel.transform, false);
        }
        else
        {
            vicHeaderObj = vicHeaderTransform.gameObject;
        }
        RectTransform vicHeaderRect = vicHeaderObj.GetComponent<RectTransform>();
        if (vicHeaderRect == null) vicHeaderRect = vicHeaderObj.AddComponent<RectTransform>();
        vicHeaderRect.anchorMin = new Vector2(0.5f, 1f);
        vicHeaderRect.anchorMax = new Vector2(0.5f, 1f);
        vicHeaderRect.anchoredPosition = new Vector2(0f, -50f);
        vicHeaderRect.sizeDelta = new Vector2(800f, 60f);
        vicHeaderRect.localScale = Vector3.one;

        TextMeshProUGUI vicHeaderTxt = vicHeaderObj.GetComponent<TextMeshProUGUI>();
        if (vicHeaderTxt == null) vicHeaderTxt = vicHeaderObj.AddComponent<TextMeshProUGUI>();
        vicHeaderTxt.font = defaultFont;
        vicHeaderTxt.fontSize = 42;
        vicHeaderTxt.color = Color.yellow;
        vicHeaderTxt.text = "CASE SOLVED!";
        vicHeaderTxt.fontStyle = FontStyles.Bold;
        vicHeaderTxt.alignment = TextAlignmentOptions.Center;

        // Victory Text
        Transform vicTextTransform = victoryPanel.transform.Find("VictoryText");
        GameObject vicTextObj;
        if (vicTextTransform == null)
        {
            vicTextObj = new GameObject("VictoryText");
            vicTextObj.transform.SetParent(victoryPanel.transform, false);
        }
        else
        {
            vicTextObj = vicTextTransform.gameObject;
        }
        RectTransform vicTextRect = vicTextObj.GetComponent<RectTransform>();
        if (vicTextRect == null) vicTextRect = vicTextObj.AddComponent<RectTransform>();
        vicTextRect.anchorMin = new Vector2(0.5f, 0.5f);
        vicTextRect.anchorMax = new Vector2(0.5f, 0.5f);
        vicTextRect.anchoredPosition = new Vector2(0f, -20f);
        vicTextRect.sizeDelta = new Vector2(800f, 300f);
        vicTextRect.localScale = Vector3.one;

        TextMeshProUGUI vicText = vicTextObj.GetComponent<TextMeshProUGUI>();
        if (vicText == null) vicText = vicTextObj.AddComponent<TextMeshProUGUI>();
        vicText.font = defaultFont;
        vicText.fontSize = 20;
        vicText.color = Color.white;
        vicText.alignment = TextAlignmentOptions.TopLeft;
        vicText.enableWordWrapping = true;
        vicText.overflowMode = TextOverflowModes.Overflow;

        // Restart button
        Transform restTransform = victoryPanel.transform.Find("RestartButton");
        GameObject restBtnObj;
        if (restTransform == null)
        {
            restBtnObj = new GameObject("RestartButton");
            restBtnObj.transform.SetParent(victoryPanel.transform, false);
        }
        else
        {
            restBtnObj = restTransform.gameObject;
        }
        RectTransform restRect = restBtnObj.GetComponent<RectTransform>();
        if (restRect == null) restRect = restBtnObj.AddComponent<RectTransform>();
        restRect.anchorMin = new Vector2(0.5f, 0f);
        restRect.anchorMax = new Vector2(0.5f, 0f);
        restRect.anchoredPosition = new Vector2(0f, 50f);
        restRect.sizeDelta = new Vector2(160f, 40f);
        restRect.localScale = Vector3.one;

        if (restBtnObj.GetComponent<CanvasRenderer>() == null) restBtnObj.AddComponent<CanvasRenderer>();
        Image restImg = restBtnObj.GetComponent<Image>();
        if (restImg == null) restImg = restBtnObj.AddComponent<Image>();
        restImg.color = Color.darkGray;
        if (restBtnObj.GetComponent<Button>() == null) restBtnObj.AddComponent<Button>();

        Transform restTxtTransform = restBtnObj.transform.Find("RestTxt");
        GameObject restTxtObj;
        if (restTxtTransform == null)
        {
            restTxtObj = new GameObject("RestTxt");
            restTxtObj.transform.SetParent(restBtnObj.transform, false);
        }
        else
        {
            restTxtObj = restTxtTransform.gameObject;
        }
        RectTransform restTxtRect = restTxtObj.GetComponent<RectTransform>();
        if (restTxtRect == null) restTxtRect = restTxtObj.AddComponent<RectTransform>();
        restTxtRect.anchorMin = new Vector2(0.5f, 0.5f);
        restTxtRect.anchorMax = new Vector2(0.5f, 0.5f);
        restTxtRect.anchoredPosition = Vector2.zero;
        restTxtRect.sizeDelta = new Vector2(140f, 25f);

        TextMeshProUGUI restTxt = restTxtObj.GetComponent<TextMeshProUGUI>();
        if (restTxt == null) restTxt = restTxtObj.AddComponent<TextMeshProUGUI>();
        restTxt.font = defaultFont;
        restTxt.fontSize = 16;
        restTxt.color = Color.white;
        restTxt.text = "PLAY AGAIN";
        restTxt.fontStyle = FontStyles.Bold;
        restTxt.alignment = TextAlignmentOptions.Center;

        // Bag Button
        Transform bagBtnTransform = hudCanvasObj.transform.Find("BagButton");
        GameObject bagButtonObj;
        if (bagBtnTransform == null)
        {
            bagButtonObj = new GameObject("BagButton");
            bagButtonObj.transform.SetParent(hudCanvasObj.transform, false);
        }
        else
        {
            bagButtonObj = bagBtnTransform.gameObject;
        }
        RectTransform bagBtnRect = bagButtonObj.GetComponent<RectTransform>();
        if (bagBtnRect == null) bagBtnRect = bagButtonObj.AddComponent<RectTransform>();
        bagBtnRect.anchorMin = new Vector2(0f, 0f);
        bagBtnRect.anchorMax = new Vector2(0f, 0f);
        bagBtnRect.pivot = new Vector2(0f, 0f);
        bagBtnRect.anchoredPosition = new Vector2(40f, 40f);
        bagBtnRect.sizeDelta = new Vector2(100f, 100f);
        bagBtnRect.localScale = Vector3.one;

        if (bagButtonObj.GetComponent<CanvasRenderer>() == null) bagButtonObj.AddComponent<CanvasRenderer>();
        Image bagBtnImg = bagButtonObj.GetComponent<Image>();
        if (bagBtnImg == null) bagBtnImg = bagButtonObj.AddComponent<Image>();
        bagBtnImg.preserveAspect = true;
        Sprite bagClosedSprite = LoadSprite("clue_bag_closed");
        if (bagClosedSprite != null) bagBtnImg.sprite = bagClosedSprite;
        if (bagButtonObj.GetComponent<Button>() == null) bagButtonObj.AddComponent<Button>();

        Transform bagTxtTransform = bagButtonObj.transform.Find("BagText");
        GameObject bagTxtObj;
        if (bagTxtTransform == null)
        {
            bagTxtObj = new GameObject("BagText");
            bagTxtObj.transform.SetParent(bagButtonObj.transform, false);
        }
        else
        {
            bagTxtObj = bagTxtTransform.gameObject;
        }
        RectTransform bagTxtRect = bagTxtObj.GetComponent<RectTransform>();
        if (bagTxtRect == null) bagTxtRect = bagTxtObj.AddComponent<RectTransform>();
        bagTxtRect.anchorMin = new Vector2(0.5f, 0f);
        bagTxtRect.anchorMax = new Vector2(0.5f, 0f);
        bagTxtRect.anchoredPosition = new Vector2(0f, -15f);
        bagTxtRect.sizeDelta = new Vector2(100f, 20f);

        TextMeshProUGUI bagTxt = bagTxtObj.GetComponent<TextMeshProUGUI>();
        if (bagTxt == null) bagTxt = bagTxtObj.AddComponent<TextMeshProUGUI>();
        bagTxt.font = defaultFont;
        bagTxt.fontSize = 12;
        bagTxt.color = new Color(0.85f, 0.65f, 0.13f, 1f);
        bagTxt.text = "CLUE BAG";
        bagTxt.alignment = TextAlignmentOptions.Center;
        bagTxt.fontStyle = FontStyles.Bold;

        // Counter badge
        Transform badgeBgTransform = bagButtonObj.transform.Find("BadgeBg");
        GameObject badgeBgObj;
        if (badgeBgTransform == null)
        {
            badgeBgObj = new GameObject("BadgeBg");
            badgeBgObj.transform.SetParent(bagButtonObj.transform, false);
        }
        else
        {
            badgeBgObj = badgeBgTransform.gameObject;
        }
        RectTransform badgeBgRect = badgeBgObj.GetComponent<RectTransform>();
        if (badgeBgRect == null) badgeBgRect = badgeBgObj.AddComponent<RectTransform>();
        badgeBgRect.anchorMin = new Vector2(1f, 1f);
        badgeBgRect.anchorMax = new Vector2(1f, 1f);
        badgeBgRect.pivot = new Vector2(0.5f, 0.5f);
        badgeBgRect.anchoredPosition = new Vector2(-5f, -5f);
        badgeBgRect.sizeDelta = new Vector2(28f, 28f);

        if (badgeBgObj.GetComponent<CanvasRenderer>() == null) badgeBgObj.AddComponent<CanvasRenderer>();
        Image badgeBgImg = badgeBgObj.GetComponent<Image>();
        if (badgeBgImg == null) badgeBgImg = badgeBgObj.AddComponent<Image>();
        badgeBgImg.color = new Color(0.8f, 0.1f, 0.1f, 1f);

        UIOutline badgeOutline = badgeBgObj.GetComponent<UIOutline>();
        if (badgeOutline == null) badgeOutline = badgeBgObj.AddComponent<UIOutline>();
        badgeOutline.effectColor = Color.white;
        badgeOutline.effectDistance = new Vector2(1f, 1f);

        Transform badgeTxtTransform = badgeBgObj.transform.Find("BadgeText");
        GameObject badgeTxtObj;
        if (badgeTxtTransform == null)
        {
            badgeTxtObj = new GameObject("BadgeText");
            badgeTxtObj.transform.SetParent(badgeBgObj.transform, false);
        }
        else
        {
            badgeTxtObj = badgeTxtTransform.gameObject;
        }
        RectTransform badgeTxtRect = badgeTxtObj.GetComponent<RectTransform>();
        if (badgeTxtRect == null) badgeTxtRect = badgeTxtObj.AddComponent<RectTransform>();
        badgeTxtRect.anchorMin = Vector2.zero;
        badgeTxtRect.anchorMax = Vector2.one;
        badgeTxtRect.offsetMin = Vector2.zero;
        badgeTxtRect.offsetMax = Vector2.zero;

        TextMeshProUGUI badgeTxt = badgeTxtObj.GetComponent<TextMeshProUGUI>();
        if (badgeTxt == null) badgeTxt = badgeTxtObj.AddComponent<TextMeshProUGUI>();
        badgeTxt.font = defaultFont;
        badgeTxt.fontSize = 14;
        badgeTxt.color = Color.white;
        badgeTxt.text = "0";
        badgeTxt.alignment = TextAlignmentOptions.Center;

        // Bag Tray
        Transform trayTransform = hudCanvasObj.transform.Find("BagTray");
        GameObject bagTray;
        if (trayTransform == null)
        {
            bagTray = new GameObject("BagTray");
            bagTray.transform.SetParent(hudCanvasObj.transform, false);
        }
        else
        {
            bagTray = trayTransform.gameObject;
        }
        RectTransform trayRect = bagTray.GetComponent<RectTransform>();
        if (trayRect == null) trayRect = bagTray.AddComponent<RectTransform>();
        trayRect.anchorMin = new Vector2(0.5f, 0f);
        trayRect.anchorMax = new Vector2(0.5f, 0f);
        trayRect.pivot = new Vector2(0.5f, 0f);
        trayRect.anchoredPosition = new Vector2(0f, -150f);
        trayRect.sizeDelta = new Vector2(900f, 120f);
        trayRect.localScale = Vector3.one;

        if (bagTray.GetComponent<CanvasRenderer>() == null) bagTray.AddComponent<CanvasRenderer>();
        Image trayImg = bagTray.GetComponent<Image>();
        if (trayImg == null) trayImg = bagTray.AddComponent<Image>();
        trayImg.color = new Color(0.12f, 0.09f, 0.07f, 0.96f);

        UIOutline trayOutline = bagTray.GetComponent<UIOutline>();
        if (trayOutline == null) trayOutline = bagTray.AddComponent<UIOutline>();
        trayOutline.effectColor = new Color(0.85f, 0.65f, 0.13f, 0.5f);
        trayOutline.effectDistance = new Vector2(1.5f, 1.5f);

        Transform bagViewportTransform = bagTray.transform.Find("Viewport");
        GameObject viewport;
        if (bagViewportTransform == null)
        {
            viewport = new GameObject("Viewport");
            viewport.transform.SetParent(bagTray.transform, false);
        }
        else
        {
            viewport = bagViewportTransform.gameObject;
        }
        RectTransform viewRect = viewport.GetComponent<RectTransform>();
        if (viewRect == null) viewRect = viewport.AddComponent<RectTransform>();
        viewRect.anchorMin = Vector2.zero;
        viewRect.anchorMax = Vector2.one;
        viewRect.offsetMin = new Vector2(15f, 10f);
        viewRect.offsetMax = new Vector2(-15f, -20f);

        if (viewport.GetComponent<CanvasRenderer>() == null) viewport.AddComponent<CanvasRenderer>();
        if (viewport.GetComponent<RectMask2D>() == null) viewport.AddComponent<RectMask2D>();

        Transform bagContentTransform = viewport.transform.Find("BagContent");
        GameObject bagContent;
        if (bagContentTransform == null)
        {
            bagContent = new GameObject("BagContent");
            bagContent.transform.SetParent(viewport.transform, false);
        }
        else
        {
            bagContent = bagContentTransform.gameObject;
        }
        RectTransform bagContentRect = bagContent.GetComponent<RectTransform>();
        if (bagContentRect == null) bagContentRect = bagContent.AddComponent<RectTransform>();
        bagContentRect.anchorMin = new Vector2(0f, 0f);
        bagContentRect.anchorMax = new Vector2(0f, 1f);
        bagContentRect.pivot = new Vector2(0f, 0.5f);
        bagContentRect.anchoredPosition = Vector2.zero;

        HorizontalLayoutGroup bagContentLayout = bagContent.GetComponent<HorizontalLayoutGroup>();
        if (bagContentLayout == null) bagContentLayout = bagContent.AddComponent<HorizontalLayoutGroup>();
        bagContentLayout.spacing = 20f;
        bagContentLayout.childAlignment = TextAnchor.MiddleLeft;
        bagContentLayout.childControlWidth = false;
        bagContentLayout.childControlHeight = false;
        bagContentLayout.childForceExpandWidth = false;
        bagContentLayout.childForceExpandHeight = false;

        ContentSizeFitter bagContentFitter = bagContent.GetComponent<ContentSizeFitter>();
        if (bagContentFitter == null) bagContentFitter = bagContent.AddComponent<ContentSizeFitter>();
        bagContentFitter.horizontalFit = ContentSizeFitter.FitMode.MinSize;
        bagContentFitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        ScrollRect scrollRect = bagTray.GetComponent<ScrollRect>();
        if (scrollRect == null) scrollRect = bagTray.AddComponent<ScrollRect>();
        scrollRect.content = bagContentRect;
        scrollRect.viewport = viewRect;
        scrollRect.horizontal = true;
        scrollRect.vertical = false;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;

        if (bagTray.GetComponent<SmoothScrollRect>() == null) bagTray.AddComponent<SmoothScrollRect>();

        Transform trayLabelTransform = bagTray.transform.Find("TrayLabel");
        GameObject trayLabelObj;
        if (trayLabelTransform == null)
        {
            trayLabelObj = new GameObject("TrayLabel");
            trayLabelObj.transform.SetParent(bagTray.transform, false);
        }
        else
        {
            trayLabelObj = trayLabelTransform.gameObject;
        }
        RectTransform trayLabelRect = trayLabelObj.GetComponent<RectTransform>();
        if (trayLabelRect == null) trayLabelRect = trayLabelObj.AddComponent<RectTransform>();
        trayLabelRect.anchorMin = new Vector2(0.5f, 1f);
        trayLabelRect.anchorMax = new Vector2(0.5f, 1f);
        trayLabelRect.anchoredPosition = new Vector2(0f, -6f);
        trayLabelRect.sizeDelta = new Vector2(500f, 14f);

        TextMeshProUGUI trayLabelTxt = trayLabelObj.GetComponent<TextMeshProUGUI>();
        if (trayLabelTxt == null) trayLabelTxt = trayLabelObj.AddComponent<TextMeshProUGUI>();
        trayLabelTxt.font = defaultFont;
        trayLabelTxt.fontSize = 10;
        trayLabelTxt.color = new Color(0.7f, 0.65f, 0.6f, 1f);
        trayLabelTxt.text = "DRAG EVIDENCE ONTO THE BOARD";
        trayLabelTxt.alignment = TextAlignmentOptions.Center;
        trayLabelTxt.fontStyle = FontStyles.Bold;

        // Tray close btn
        Transform trayCloseTransform = bagTray.transform.Find("BagCloseBtn");
        GameObject trayCloseObj;
        if (trayCloseTransform == null)
        {
            trayCloseObj = new GameObject("BagCloseBtn");
            trayCloseObj.transform.SetParent(bagTray.transform, false);
        }
        else
        {
            trayCloseObj = trayCloseTransform.gameObject;
        }
        RectTransform trayCloseRect = trayCloseObj.GetComponent<RectTransform>();
        if (trayCloseRect == null) trayCloseRect = trayCloseObj.AddComponent<RectTransform>();
        trayCloseRect.anchorMin = new Vector2(1f, 1f);
        trayCloseRect.anchorMax = new Vector2(1f, 1f);
        trayCloseRect.anchoredPosition = new Vector2(-15f, -15f);
        trayCloseRect.sizeDelta = new Vector2(20f, 20f);
        trayCloseRect.localScale = Vector3.one;

        if (trayCloseObj.GetComponent<CanvasRenderer>() == null) trayCloseObj.AddComponent<CanvasRenderer>();
        Image trayCloseImg = trayCloseObj.GetComponent<Image>();
        if (trayCloseImg == null) trayCloseImg = trayCloseObj.AddComponent<Image>();
        trayCloseImg.color = new Color(0.6f, 0.15f, 0.15f, 1f);
        if (trayCloseObj.GetComponent<Button>() == null) trayCloseObj.AddComponent<Button>();

        UIOutline trayCloseOutline = trayCloseObj.GetComponent<UIOutline>();
        if (trayCloseOutline == null) trayCloseOutline = trayCloseObj.AddComponent<UIOutline>();
        trayCloseOutline.effectColor = Color.white;
        trayCloseOutline.effectDistance = new Vector2(1f, 1f);

        Transform trayCloseTxtTransform = trayCloseObj.transform.Find("BagCloseTxt");
        GameObject trayCloseTxtObj;
        if (trayCloseTxtTransform == null)
        {
            trayCloseTxtObj = new GameObject("BagCloseTxt");
            trayCloseTxtObj.transform.SetParent(trayCloseObj.transform, false);
        }
        else
        {
            trayCloseTxtObj = trayCloseTxtTransform.gameObject;
        }
        RectTransform trayCloseTxtRect = trayCloseTxtObj.GetComponent<RectTransform>();
        if (trayCloseTxtRect == null) trayCloseTxtRect = trayCloseTxtObj.AddComponent<RectTransform>();
        trayCloseTxtRect.anchorMin = new Vector2(0.5f, 0.5f);
        trayCloseTxtRect.anchorMax = new Vector2(0.5f, 0.5f);
        trayCloseTxtRect.anchoredPosition = Vector2.zero;
        trayCloseTxtRect.sizeDelta = new Vector2(14f, 14f);

        TextMeshProUGUI trayCloseTxt = trayCloseTxtObj.GetComponent<TextMeshProUGUI>();
        if (trayCloseTxt == null) trayCloseTxt = trayCloseTxtObj.AddComponent<TextMeshProUGUI>();
        trayCloseTxt.font = defaultFont;
        trayCloseTxt.fontSize = 10;
        trayCloseTxt.color = Color.white;
        trayCloseTxt.text = "X";
        trayCloseTxt.alignment = TextAlignmentOptions.Center;

        // FinalSuspectCard (accuse slot)
        Transform finalSuspectTransform = hudCanvasObj.transform.Find("FinalSuspectCard");
        GameObject finalSuspectCard;
        if (finalSuspectTransform == null)
        {
            finalSuspectCard = new GameObject("FinalSuspectCard");
            finalSuspectCard.transform.SetParent(hudCanvasObj.transform, false);
        }
        else
        {
            finalSuspectCard = finalSuspectTransform.gameObject;
        }
        RectTransform fsRect = finalSuspectCard.GetComponent<RectTransform>();
        if (fsRect == null) fsRect = finalSuspectCard.AddComponent<RectTransform>();
        fsRect.anchorMin = new Vector2(1f, 0f);
        fsRect.anchorMax = new Vector2(1f, 0f);
        fsRect.pivot = new Vector2(1f, 0f);
        fsRect.anchoredPosition = new Vector2(-20f, 20f);
        fsRect.sizeDelta = new Vector2(99f, 119f);
        fsRect.localScale = Vector3.one;

        if (finalSuspectCard.GetComponent<CanvasRenderer>() == null) finalSuspectCard.AddComponent<CanvasRenderer>();
        Image fsImg = finalSuspectCard.GetComponent<Image>();
        if (fsImg == null) fsImg = finalSuspectCard.AddComponent<Image>();
        fsImg.color = new Color(0.15f, 0.05f, 0.05f, 0.65f);

        UIOutline fsOutline = finalSuspectCard.GetComponent<UIOutline>();
        if (fsOutline == null) fsOutline = finalSuspectCard.AddComponent<UIOutline>();
        fsOutline.effectColor = Color.red;
        fsOutline.effectDistance = new Vector2(2f, 2f);

        Transform qTransform = finalSuspectCard.transform.Find("QuestionMark");
        GameObject qObj;
        if (qTransform == null)
        {
            qObj = new GameObject("QuestionMark");
            qObj.transform.SetParent(finalSuspectCard.transform, false);
        }
        else
        {
            qObj = qTransform.gameObject;
        }
        RectTransform qRect = qObj.GetComponent<RectTransform>();
        if (qRect == null) qRect = qObj.AddComponent<RectTransform>();
        qRect.anchorMin = Vector2.zero;
        qRect.anchorMax = Vector2.one;
        qRect.anchoredPosition = Vector2.zero;

        TextMeshProUGUI qTxt = qObj.GetComponent<TextMeshProUGUI>();
        if (qTxt == null) qTxt = qObj.AddComponent<TextMeshProUGUI>();
        qTxt.font = defaultFont;
        qTxt.fontSize = 50;
        qTxt.color = new Color(1f, 0.1f, 0.1f, 0.45f);
        qTxt.text = "?";
        qTxt.alignment = TextAlignmentOptions.Center;

        Transform titleTextTransform = finalSuspectCard.transform.Find("TitleText");
        GameObject titleTextObj;
        if (titleTextTransform == null)
        {
            titleTextObj = new GameObject("TitleText");
            titleTextObj.transform.SetParent(finalSuspectCard.transform, false);
        }
        else
        {
            titleTextObj = titleTextTransform.gameObject;
        }
        RectTransform tRect = titleTextObj.GetComponent<RectTransform>();
        if (tRect == null) tRect = titleTextObj.AddComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0.5f, 0f);
        tRect.anchorMax = new Vector2(0.5f, 0f);
        tRect.anchoredPosition = new Vector2(0f, -15f);
        tRect.sizeDelta = new Vector2(99f, 20f);

        TextMeshProUGUI titleTxtComp = titleTextObj.GetComponent<TextMeshProUGUI>();
        if (titleTxtComp == null) titleTxtComp = titleTextObj.AddComponent<TextMeshProUGUI>();
        titleTxtComp.font = defaultFont;
        titleTxtComp.fontSize = 14;
        titleTxtComp.color = Color.red;
        titleTxtComp.fontStyle = FontStyles.Bold;
        titleTxtComp.text = "FINAL SUSPECT";
        titleTxtComp.alignment = TextAlignmentOptions.Center;
        titleTxtComp.outlineWidth = 0.2f;
        titleTxtComp.outlineColor = Color.black;

        // Force all GameObjects dirty
        EditorUtility.SetDirty(boardCanvasObj);
        EditorUtility.SetDirty(hudCanvasObj);
        EditorUtility.SetDirty(engine);
        
        EditorSceneManager.MarkSceneDirty(activeScene);
        EditorSceneManager.SaveScene(activeScene);

        Undo.CollapseUndoOperations(undoGroup);
        ShowMessage("Setup Scene Hierarchy", "Hierarchy setup completed and D Board scene saved successfully!");
        Debug.Log("[Setup] Hierarchy setup completed and scene saved.");
    }

    private static void ShowMessage(string title, string message)
    {
        if (Application.isBatchMode)
        {
            Debug.Log($"[{title}] {message}");
        }
        else
        {
            EditorUtility.DisplayDialog(title, message, "OK");
        }
    }

    private static Sprite LoadSprite(string path)
    {
        Sprite sprite = Resources.Load<Sprite>(path);
        if (sprite != null) return sprite;

        Texture2D tex = Resources.Load<Texture2D>(path);
        if (tex != null)
        {
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
        return null;
    }
}
#endif
