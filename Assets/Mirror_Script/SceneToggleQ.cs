using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class SceneToggleQ : MonoBehaviour
{
    private static SceneToggleQ instance;

    private bool isBoardLoaded = false;
    private bool isBoardVisible = false;
    private Scene dBoardScene;
    private Scene nithinScene;

    private Camera nithinCamera;
    private Camera dBoardCamera;
    private DetectiveMovement playerMovement;
    private GameObject fullscreenBgCanvasObj;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        nithinScene = SceneManager.GetActiveScene();
        FindNithinReferences();

        // Preload D Board scene additively in the background
        if (nithinScene.name == "Nithin")
        {
            StartCoroutine(PreloadBoardScene());
        }
    }

    private void FindNithinReferences()
    {
        playerMovement = FindObjectOfType<DetectiveMovement>();
        if (nithinCamera == null)
        {
            Camera[] cams = FindObjectsOfType<Camera>(true);
            foreach (Camera c in cams)
            {
                if (c.gameObject.scene == nithinScene)
                {
                    nithinCamera = c;
                    break;
                }
            }
        }

        // IMPORTANT FIX: Remove any misplaced CameraController from Nithin Player Camera to prevent vibration/shaking
        if (nithinCamera != null)
        {
            CameraController strayCtrl = nithinCamera.GetComponent<CameraController>();
            if (strayCtrl != null)
            {
                DestroyImmediate(strayCtrl);
            }
        }
    }

    private IEnumerator PreloadBoardScene()
    {
        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync("D Board", LoadSceneMode.Additive);
        while (!asyncLoad.isDone)
        {
            yield return null;
        }

        dBoardScene = SceneManager.GetSceneByName("D Board");
        isBoardLoaded = true;

        // Deduplicate EventSystems when adding scenes additively
        UnityEngine.EventSystems.EventSystem[] eventSystems = FindObjectsOfType<UnityEngine.EventSystems.EventSystem>();
        if (eventSystems.Length > 1)
        {
            for (int i = 1; i < eventSystems.Length; i++)
            {
                Destroy(eventSystems[i].gameObject);
            }
        }

        // Find D Board Camera
        GameObject[] dBoardRoots = dBoardScene.GetRootGameObjects();
        foreach (GameObject root in dBoardRoots)
        {
            Camera cam = root.GetComponentInChildren<Camera>(true);
            if (cam != null)
            {
                dBoardCamera = cam;
                break;
            }
        }

        if (dBoardCamera != null)
        {
            CameraController camCtrl = dBoardCamera.GetComponent<CameraController>();
            if (camCtrl == null)
            {
                camCtrl = dBoardCamera.gameObject.AddComponent<CameraController>();
            }
            camCtrl.PositionCameraToBoard();
        }

        // Hide D Board root objects initially on game start so player begins in Nithin
        SetBoardSceneState(false);
    }

    private void Update()
    {
        bool qPressed = false;

        if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
        {
            qPressed = true;
        }
        else if (Input.GetKeyDown(KeyCode.Q))
        {
            qPressed = true;
        }

        if (qPressed && isBoardLoaded)
        {
            ToggleBoardState();
        }
    }

    private void ToggleBoardState()
    {
        isBoardVisible = !isBoardVisible;
        SetBoardSceneState(isBoardVisible);
    }

    private void SetBoardSceneState(bool showBoard)
    {
        if (!dBoardScene.isLoaded) return;

        FindNithinReferences();

        // 1. Toggle D Board Root GameObjects
        GameObject[] dBoardRoots = dBoardScene.GetRootGameObjects();
        foreach (GameObject obj in dBoardRoots)
        {
            if (obj != this.gameObject && obj != fullscreenBgCanvasObj)
            {
                obj.SetActive(showBoard);
            }
        }

        if (showBoard)
        {
            // === SHOW DETECTIVE BOARD ===
            // Turn OFF Nithin Camera to prevent camera overlap & shaking
            if (nithinCamera != null) nithinCamera.enabled = false;

            // Turn ON D Board Camera & apply rich solid dark background
            if (dBoardCamera != null)
            {
                dBoardCamera.gameObject.SetActive(true);
                dBoardCamera.enabled = true;
                dBoardCamera.clearFlags = CameraClearFlags.SolidColor;
                dBoardCamera.backgroundColor = new Color(0.04f, 0.04f, 0.04f, 1.0f);
            }

            // Create dedicated full-screen dark black overlay canvas
            EnsureDarkBackgroundOverlay(true);

            // Freeze player walking/looking in Nithin
            if (playerMovement != null) playerMovement.enabled = false;

            // Unlock mouse cursor for Detective Board UI
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            // === SHOW NITHIN GAMEPLAY ===
            // Hide full-screen dark overlay
            EnsureDarkBackgroundOverlay(false);

            // Turn OFF D Board Camera
            if (dBoardCamera != null) dBoardCamera.enabled = false;

            // Turn ON Nithin Camera
            if (nithinCamera != null) nithinCamera.enabled = true;

            // Unfreeze player walking/looking in Nithin
            if (playerMovement != null) playerMovement.enabled = true;

            // Lock mouse cursor back for First Person gameplay
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void EnsureDarkBackgroundOverlay(bool active)
    {
        if (fullscreenBgCanvasObj == null)
        {
            fullscreenBgCanvasObj = GameObject.Find("FullscreenBackgroundCanvas");
        }

        if (fullscreenBgCanvasObj == null && active)
        {
            fullscreenBgCanvasObj = new GameObject("FullscreenBackgroundCanvas");
            DontDestroyOnLoad(fullscreenBgCanvasObj);

            Canvas c = fullscreenBgCanvasObj.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = -500; // Force to render behind all UI elements

            CanvasScaler scaler = fullscreenBgCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
        }

        if (fullscreenBgCanvasObj != null)
        {
            fullscreenBgCanvasObj.SetActive(active);

            if (active)
            {
                Transform darkOverlayTrans = fullscreenBgCanvasObj.transform.Find("DarkBoardOverlay");
                GameObject darkOverlayObj;
                if (darkOverlayTrans == null)
                {
                    darkOverlayObj = new GameObject("DarkBoardOverlay");
                    darkOverlayObj.transform.SetParent(fullscreenBgCanvasObj.transform, false);
                }
                else
                {
                    darkOverlayObj = darkOverlayTrans.gameObject;
                }

                RectTransform rect = darkOverlayObj.GetComponent<RectTransform>();
                if (rect == null) rect = darkOverlayObj.AddComponent<RectTransform>();

                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                // Expand 2000px beyond screen edges to guarantee 100% full-screen black coverage
                rect.offsetMin = new Vector2(-2000f, -2000f);
                rect.offsetMax = new Vector2(2000f, 2000f);

                Image img = darkOverlayObj.GetComponent<Image>();
                if (img == null) img = darkOverlayObj.AddComponent<Image>();

                img.color = new Color(0.04f, 0.04f, 0.04f, 0.98f);
            }
        }
    }
}
