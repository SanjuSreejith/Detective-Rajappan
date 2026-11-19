#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using TMPro;

public static class DetectiveBoardSceneFixer
{
    [MenuItem("Tools/Fix and Align D Board Scene")]
    public static void FixDBoardScene()
    {
        if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[DetectiveBoardSceneFixer] Cannot align scene while in Play mode.");
            return;
        }

        var activeScene = EditorSceneManager.GetActiveScene();
        if (!activeScene.IsValid() || activeScene.name != "D Board")
        {
            string scenePath = "Assets/Scenes/D Board.unity";
            if (System.IO.File.Exists(scenePath))
            {
                activeScene = EditorSceneManager.OpenScene(scenePath);
            }
        }

        GameObject hudCanvasObj = GameObject.Find("HUDCanvas");
        if (hudCanvasObj == null)
        {
            Debug.LogWarning("[DetectiveBoardSceneFixer] HUDCanvas not found in scene!");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(hudCanvasObj, "Fix D Board Scene Layout");

        // 1. Configure HUDCanvas
        Canvas hCanvas = hudCanvasObj.GetComponent<Canvas>();
        if (hCanvas != null) hCanvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler hScaler = hudCanvasObj.GetComponent<CanvasScaler>();
        if (hScaler != null)
        {
            hScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            hScaler.referenceResolution = new Vector2(1280f, 720f);
            hScaler.matchWidthOrHeight = 0.5f;
        }

        // 2. CaseDeskBackground behind Board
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

        // 3. Clean up legacy dummy clues and old artifacts
        string[] legacyDummyClues = { "Diary", "LandRecord", "PoisonVial", "Letter", "WillDraft", "TeaCup", "PhotoEvidence", "RegistryLog", "BribeEnvelope", "StainedApron", "WoodFrameBorder", "SwitcherToggleTab" };
        foreach (string dummyName in legacyDummyClues)
        {
            GameObject dObj = GameObject.Find(dummyName);
            if (dObj != null) Object.DestroyImmediate(dObj);
        }

        // 4. Configure Board
        GameObject boardCanvasObj = GameObject.Find("Board");
        if (boardCanvasObj != null)
        {
            boardCanvasObj.transform.SetParent(hudCanvasObj.transform, false);
            boardCanvasObj.transform.SetSiblingIndex(1);

            Canvas bCanvas = boardCanvasObj.GetComponent<Canvas>();
            if (bCanvas != null) bCanvas.enabled = false;
            CanvasScaler scaler = boardCanvasObj.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.enabled = false;

            RectTransform bRect = boardCanvasObj.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(0.5f, 0.5f);
            bRect.anchorMax = new Vector2(0.5f, 0.5f);
            bRect.pivot = new Vector2(0.5f, 0.5f);
            bRect.anchoredPosition = Vector2.zero;
            bRect.sizeDelta = new Vector2(900f, 500f);
            bRect.localScale = new Vector3(1.2837f, 1.2837f, 1.2837f);
            bRect.localRotation = Quaternion.identity;
            bRect.localPosition = Vector3.zero;

            // Remove any glow highlights or wood borders under board
            for (int i = boardCanvasObj.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = boardCanvasObj.transform.GetChild(i);
                if (child.name.StartsWith("GlowHighlight_") || child.name == "WoodFrameBorder")
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        Sprite pushpinSprite = Resources.Load<Sprite>("pushpin");
        if (pushpinSprite == null)
        {
            string ppPath = "Assets/Resources/pushpin.png";
            pushpinSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ppPath);
        }

        // 5. Configure Sticky Notes
        string[] stickyNames = { "StickyNote1", "StickyNote2", "StickyNote3", "StickyNote4" };
        string[] stickyTexts = { "ADOPTED?", "LAND\nDISPUTE", "MOTIVE?", "REVENGE" };
        Vector2[] stickyPositions = { 
            new Vector2(-270f, 155f), 
            new Vector2(-90f, 160f), 
            new Vector2(90f, 155f), 
            new Vector2(270f, 155f) 
        };
        float[] stickyRotations = { 3f, -4f, 3f, -4f };

        if (boardCanvasObj != null)
        {
            for (int i = 0; i < 4; i++)
            {
                GameObject note = GameObject.Find(stickyNames[i]);
                if (note != null)
                {
                    note.transform.SetParent(boardCanvasObj.transform, false);
                    RectTransform nRt = note.GetComponent<RectTransform>();
                    nRt.anchorMin = new Vector2(0.5f, 0.5f);
                    nRt.anchorMax = new Vector2(0.5f, 0.5f);
                    nRt.pivot = new Vector2(0.5f, 0.5f);
                    nRt.anchoredPosition = stickyPositions[i];
                    nRt.sizeDelta = new Vector2(125f, 85f);
                    nRt.localScale = Vector3.one;
                    nRt.localEulerAngles = new Vector3(0f, 0f, stickyRotations[i]);
                    nRt.localPosition = new Vector3(nRt.localPosition.x, nRt.localPosition.y, 0f);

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
                    }
                }
            }
        }

        // 6. Configure Suspect Photos
        string[] cardIds = { "EldestSonPhoto", "MaidPhoto", "ManagerPhoto", "YoungestSonPhoto" };
        string[] cardLabels = { "ELDEST SON - VIKRAM", "MAID - SREEJA", "MANAGER - MR. PILLAI", "YOUNGEST SON - AKHIL" };
        for (int i = 0; i < cardIds.Length; i++)
        {
            string id = cardIds[i];
            GameObject card = GameObject.Find(id);
            if (card != null && boardCanvasObj != null)
            {
                card.transform.SetParent(boardCanvasObj.transform, false);
                RectTransform cRt = card.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(0.5f, 0.5f);
                cRt.anchorMax = new Vector2(0.5f, 0.5f);
                cRt.pivot = new Vector2(0.5f, 0.5f);
                cRt.anchoredPosition = new Vector2(0f, 10f);
                cRt.sizeDelta = new Vector2(140f, 175f);
                cRt.localScale = Vector3.one;
                cRt.localPosition = new Vector3(0f, 10f, 0f);

                // In Editor, show EldestSonPhoto as the initial board state, others inactive
                card.SetActive(i == 0);

                Transform pinObj = card.transform.Find("Pin");
                if (pinObj != null)
                {
                    RectTransform pRt = pinObj.GetComponent<RectTransform>();
                    if (pRt != null)
                    {
                        pRt.sizeDelta = new Vector2(26f, 26f);
                        pRt.anchorMin = new Vector2(0.5f, 1f);
                        pRt.anchorMax = new Vector2(0.5f, 1f);
                        pRt.pivot = new Vector2(0.5f, 0.5f);
                        pRt.anchoredPosition = new Vector2(0f, -8f);
                    }
                }

                string labelName = id.Replace("Photo", "Name");
                string bgName = labelName + "_Bg";
                Transform bgTr = card.transform.Find(bgName);
                if (bgTr != null)
                {
                    RectTransform bgRt = bgTr.GetComponent<RectTransform>();
                    bgRt.anchorMin = new Vector2(0.5f, 0f);
                    bgRt.anchorMax = new Vector2(0.5f, 0f);
                    bgRt.pivot = new Vector2(0.5f, 1f);
                    bgRt.anchoredPosition = new Vector2(0f, -4f);
                    bgRt.sizeDelta = new Vector2(140f, 26f);
                }
            }
        }

        // 7. SuspectSwitchers Drawer - DO NOT change position or parent (keep where user placed it in scene)
        GameObject switchersObj = GameObject.Find("SuspectSwitchers");
        if (switchersObj != null)
        {
            Transform tabChild = switchersObj.transform.Find("SwitcherToggleTab");
            if (tabChild != null) Object.DestroyImmediate(tabChild.gameObject);
        }

        // 8. ShowSuspectsBtn / OpenSuspectsBtn - DO NOT change position (keep where user placed it in scene)

        // 9. Configure BagButton (Bottom-Left)
        GameObject bagBtnObj = GameObject.Find("BagButton");
        if (bagBtnObj != null)
        {
            bagBtnObj.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform bRt = bagBtnObj.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(0f, 0f);
            bRt.pivot = new Vector2(0f, 0f);
            bRt.anchoredPosition = new Vector2(30f, 25f);
            bRt.sizeDelta = new Vector2(90f, 90f);
            bRt.localScale = Vector3.one;
            bRt.localPosition = new Vector3(30f, 25f, 0f);
        }

        // 10. Configure ToastToast (Top-Center Banner)
        GameObject toastObj = GameObject.Find("ToastToast");
        if (toastObj != null)
        {
            toastObj.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform tRt = toastObj.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.5f, 1f);
            tRt.anchorMax = new Vector2(0.5f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -8f);
            tRt.sizeDelta = new Vector2(620f, 26f);
            tRt.localScale = Vector3.one;
            tRt.localPosition = new Vector3(0f, -8f, 0f);

            TextMeshProUGUI toastTmp = toastObj.GetComponent<TextMeshProUGUI>();
            if (toastTmp != null)
            {
                toastTmp.fontSize = 12;
                toastTmp.fontStyle = FontStyles.Bold;
                toastTmp.color = new Color(1f, 0.9f, 0.5f, 1f);
                toastTmp.alignment = TextAlignmentOptions.Center;
            }
            toastObj.SetActive(false);
        }

        // 11. Configure FinalSuspectCard (Bottom-Right)
        GameObject finalSlotObj = GameObject.Find("FinalSuspectCard");
        if (finalSlotObj != null)
        {
            finalSlotObj.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform fsRt = finalSlotObj.GetComponent<RectTransform>();
            fsRt.anchorMin = new Vector2(1f, 0f);
            fsRt.anchorMax = new Vector2(1f, 0f);
            fsRt.pivot = new Vector2(1f, 0f);
            fsRt.anchoredPosition = new Vector2(-20f, 20f);
            fsRt.sizeDelta = new Vector2(99f, 119f);
            fsRt.localScale = Vector3.one;
            fsRt.localPosition = new Vector3(-20f, 20f, 0f);
        }

        EditorSceneManager.MarkSceneDirty(activeScene);
        EditorSceneManager.SaveScene(activeScene);
        Debug.Log("[DetectiveBoardSceneFixer] Successfully aligned and saved D Board scene!");
    }
}
#endif
