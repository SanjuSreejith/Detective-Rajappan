using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Editor utility to set up or repair the Physical Diary UI hierarchy in the active scene's HUDCanvas.
/// </summary>
public static class DiaryUISetupUtility
{
    private const string DiaryControllerPath = "Assets/Diary DR/UNITY EXPORTS — COVER OPEN/Diary.controller";
    private const string PageControllerPath = "Assets/Diary DR/Page.controller";
    private const string ClosedDiarySpriteSheetPath = "Assets/Diary DR/UNITY EXPORTS — COVER OPEN/CLOSE · 7 PNG POSES.png";
    private const string PageSpriteSheetPath = "Assets/Diary DR/ILLUSTRATED DIARY · PAGE TURN FORWARD · 23 PNG POSES.png";

    [MenuItem("Detective Rajappan/Setup Physical Diary UI in Active Scene")]
    public static void SetupInActiveScene()
    {
        GameObject hudCanvas = GameObject.Find("HUDCanvas");
        if (hudCanvas == null)
        {
            EditorUtility.DisplayDialog("Diary Setup", "Could not find 'HUDCanvas' in the active scene.", "OK");
            return;
        }

        // 1. Update CASE LOGS -> DIARY label
        Transform toggleBtn = hudCanvas.transform.Find("ToggleNotebookButton");
        if (toggleBtn != null)
        {
            TextMeshProUGUI label = toggleBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                Undo.RecordObject(label, "Rename CASE LOGS to DIARY");
                label.text = "DIARY";
                EditorUtility.SetDirty(label);
            }
        }

        // 2. Remove existing DiaryPanel and DiaryController if re-running
        Transform existingPanel = hudCanvas.transform.Find("DiaryPanel");
        if (existingPanel != null)
        {
            Undo.DestroyObjectImmediate(existingPanel.gameObject);
        }
        Transform existingCtrl = hudCanvas.transform.Find("DiaryController");
        if (existingCtrl != null)
        {
            Undo.DestroyObjectImmediate(existingCtrl.gameObject);
        }

        // 3. Create DiaryPanel
        GameObject diaryPanel = new GameObject("DiaryPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        Undo.RegisterCreatedObjectUndo(diaryPanel, "Create DiaryPanel");
        diaryPanel.transform.SetParent(hudCanvas.transform, false);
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

        // 4. Create Diary
        GameObject diaryObj = new GameObject("Diary", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Animator));
        diaryObj.transform.SetParent(diaryPanel.transform, false);
        RectTransform diaryRect = diaryObj.GetComponent<RectTransform>();
        diaryRect.anchorMin = new Vector2(0.5f, 0.5f);
        diaryRect.anchorMax = new Vector2(0.5f, 0.5f);
        diaryRect.sizeDelta = new Vector2(900f, 540f);
        diaryRect.anchoredPosition = Vector2.zero;

        Image diaryImg = diaryObj.GetComponent<Image>();
        diaryImg.preserveAspect = true;
        diaryImg.sprite = LoadFirstSprite(ClosedDiarySpriteSheetPath);

        Animator diaryAnim = diaryObj.GetComponent<Animator>();
        diaryAnim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(DiaryControllerPath);

        // 5. OpenDiaryButton
        GameObject openBtnObj = CreateButton(diaryObj.transform, "OpenDiaryButton", "OPEN DIARY",
            new Vector2(0.5f, 0.12f), new Vector2(0.5f, 0.12f), Vector2.zero, new Vector2(180f, 44f),
            new Color(0.18f, 0.13f, 0.09f, 0.92f), Color.white);

        // 6. DiaryContentRoot
        GameObject contentRoot = new GameObject("DiaryContentRoot", typeof(RectTransform));
        contentRoot.transform.SetParent(diaryObj.transform, false);
        RectTransform contentRect = contentRoot.GetComponent<RectTransform>();
        contentRect.anchorMin = Vector2.zero;
        contentRect.anchorMax = Vector2.one;
        contentRect.offsetMin = Vector2.zero;
        contentRect.offsetMax = Vector2.zero;

        TextMeshProUGUI leftText = CreateText(contentRoot.transform, "LeftPageText", "",
            new Vector2(0.14f, 0.18f), new Vector2(0.47f, 0.84f), 16, new Color(0.18f, 0.13f, 0.08f, 1f), TextAlignmentOptions.TopLeft);
        TextMeshProUGUI rightText = CreateText(contentRoot.transform, "RightPageText", "",
            new Vector2(0.53f, 0.18f), new Vector2(0.86f, 0.84f), 16, new Color(0.18f, 0.13f, 0.08f, 1f), TextAlignmentOptions.TopLeft);
        TextMeshProUGUI pageNumText = CreateText(contentRoot.transform, "PageNumberText", "Page 1 / 1",
            new Vector2(0.4f, 0.06f), new Vector2(0.6f, 0.13f), 15, new Color(0.25f, 0.18f, 0.12f, 1f), TextAlignmentOptions.Center);

        GameObject prevBtnObj = CreateButton(contentRoot.transform, "PreviousPageButton", "< PREV",
            new Vector2(0.14f, 0.09f), new Vector2(0.14f, 0.09f), Vector2.zero, new Vector2(110f, 36f),
            new Color(0.24f, 0.17f, 0.11f, 0.9f), Color.white);
        GameObject nextBtnObj = CreateButton(contentRoot.transform, "NextPageButton", "NEXT >",
            new Vector2(0.86f, 0.09f), new Vector2(0.86f, 0.09f), Vector2.zero, new Vector2(110f, 36f),
            new Color(0.24f, 0.17f, 0.11f, 0.9f), Color.white);
        GameObject closeBtnObj = CreateButton(contentRoot.transform, "CloseDiaryButton", "CLOSE",
            new Vector2(0.92f, 0.92f), new Vector2(0.92f, 0.92f), Vector2.zero, new Vector2(100f, 36f),
            new Color(0.55f, 0.16f, 0.16f, 0.95f), Color.white);

        contentRoot.SetActive(false);

        // 7. Page (animated page-turn overlay)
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
        pageImg.sprite = LoadFirstSprite(PageSpriteSheetPath);

        Animator pageAnim = pageObj.GetComponent<Animator>();
        pageAnim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(PageControllerPath);
        pageObj.SetActive(false);

        // 8. Create empty DiaryController GameObject and wire DiaryUIController serialized fields
        GameObject controllerObj = new GameObject("DiaryController", typeof(DiaryUIController));
        Undo.RegisterCreatedObjectUndo(controllerObj, "Create DiaryController");
        controllerObj.transform.SetParent(hudCanvas.transform, false);
        DiaryUIController controller = controllerObj.GetComponent<DiaryUIController>();
        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("diaryPanel").objectReferenceValue = diaryPanel;
        so.FindProperty("panelCanvasGroup").objectReferenceValue = cg;
        so.FindProperty("diaryAnimator").objectReferenceValue = diaryAnim;
        so.FindProperty("pageAnimator").objectReferenceValue = pageAnim;
        so.FindProperty("pageObject").objectReferenceValue = pageObj;
        so.FindProperty("diaryContentRoot").objectReferenceValue = contentRoot;
        so.FindProperty("openDiaryButton").objectReferenceValue = openBtnObj.GetComponent<Button>();
        so.FindProperty("closeDiaryButton").objectReferenceValue = closeBtnObj.GetComponent<Button>();
        so.FindProperty("nextPageButton").objectReferenceValue = nextBtnObj.GetComponent<Button>();
        so.FindProperty("previousPageButton").objectReferenceValue = prevBtnObj.GetComponent<Button>();
        so.FindProperty("leftPageText").objectReferenceValue = leftText;
        so.FindProperty("rightPageText").objectReferenceValue = rightText;
        so.FindProperty("pageNumberText").objectReferenceValue = pageNumText;
        so.ApplyModifiedPropertiesWithoutUndo();

        diaryPanel.SetActive(false);
        EditorSceneManager.MarkSceneDirty(diaryPanel.scene);
        Debug.Log("[DiaryUISetupUtility] Physical Diary UI setup complete in active scene.");
    }

    private static Sprite LoadFirstSprite(string assetPath)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        foreach (Object obj in assets)
        {
            if (obj is Sprite sprite)
                return sprite;
        }
        return null;
    }

    private static GameObject CreateButton(Transform parent, string name, string label, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color bgColor, Color textColor)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(parent, false);
        RectTransform rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;

        Image img = btnObj.GetComponent<Image>();
        img.color = bgColor;

        CreateText(btnObj.transform, "Text", label, Vector2.zero, Vector2.one, 15, textColor, TextAlignmentOptions.Center);
        return btnObj;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, string text, Vector2 anchorMin, Vector2 anchorMax, float fontSize, Color color, TextAlignmentOptions alignment)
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
}
