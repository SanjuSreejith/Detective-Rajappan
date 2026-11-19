using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public static class DetectiveBoardDebugger
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void DebugStartup()
    {
        // Only run diagnostics in the detective board scene, not in room or other scenes
        string currentScene = SceneManager.GetActiveScene().name;
        if (currentScene != "D Board")
        {
            // Different scene — nothing to check here
            return;
        }

        Debug.Log("[Debugger] Starting diagnostics...");

        // 1. Check if the Resources can be loaded
        Sprite diarySprite = Resources.Load<Sprite>("diary");
        Debug.Log($"[Debugger] Resources.Load<Sprite>(\"diary\") result: {(diarySprite != null ? "SUCCESS" : "NULL")}");

        // 2. Load all sprites in Resources to see what is visible
        Sprite[] allSprites = Resources.LoadAll<Sprite>("");
        Debug.Log($"[Debugger] Total Sprites found in Resources: {allSprites.Length}");
        foreach (var s in allSprites)
        {
            Debug.Log($"  - Sprite name: {s.name}, texture: {s.texture.name}");
        }

        // 3. Inspect Camera and Board transforms
        Camera cam = Camera.main;
        if (cam != null)
        {
            Debug.Log($"[Debugger] Camera position: {cam.transform.position}, rotation: {cam.transform.rotation.eulerAngles}");
        }
        else
        {
            Debug.LogError("[Debugger] Main Camera not found!");
        }

        GameObject board = GameObject.Find("SuspectBoard");
        if (board != null)
        {
            Debug.Log($"[Debugger] SuspectBoard position: {board.transform.position}, scale: {board.transform.localScale}");
        }
        else
        {
            Debug.LogError("[Debugger] SuspectBoard not found!");
        }

        GameObject canvas = DetectiveGameManager.GetBoardObject();
        if (canvas != null)
        {
            RectTransform rect = canvas.GetComponent<RectTransform>();
            Debug.Log($"[Debugger] Board position: {canvas.transform.position}, localPosition: {canvas.transform.localPosition}, scale: {rect.localScale}, size: {rect.rect.width}x{rect.rect.height}");
            
            // Print all children of the Board
            Debug.Log($"[Debugger] Board children count: {canvas.transform.childCount}");
            for (int i = 0; i < canvas.transform.childCount; i++)
            {
                Transform child = canvas.transform.GetChild(i);
                Debug.Log($"  - Child index {i}: name = '{child.name}', active = {child.gameObject.activeSelf}, position = {child.position}, localPosition = {child.localPosition}");
            }
        }
        else
        {
            Debug.LogError("[Debugger] Board not found!");
        }

        // 4. Debug all expected card elements
        string[] cardIds = { "MaidPhoto", "EldestSonPhoto", "ManagerPhoto", "YoungestSonPhoto", "Letter", "Diary", "LandRecord", "PhotoEvidence" };
        Debug.Log("[Debugger] Checking Card Elements in Scene:");
        foreach (string id in cardIds)
        {
            GameObject card = GameObject.Find(id);
            if (card != null)
            {
                RectTransform rect = card.GetComponent<RectTransform>();
                Image img = card.GetComponent<Image>();
                Debug.Log($"  - Card '{id}': parent = '{card.transform.parent?.name}', activeInHierarchy = {card.activeInHierarchy}, localPosition = {rect.localPosition}, localScale = {rect.localScale}, anchoredPosition = {rect.anchoredPosition}, sprite = {(img != null ? (img.sprite != null ? img.sprite.name : "null_sprite") : "no_image_component")}");
            }
            else
            {
                Debug.LogWarning($"  - Card '{id}' NOT FOUND in scene via GameObject.Find!");
            }
        }
    }
}
