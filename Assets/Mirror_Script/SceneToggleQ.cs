using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class SceneToggleQ : MonoBehaviour
{
    public static SceneToggleQ Instance;

    [Header("Scenes")]
    [SerializeField] private string nithinSceneName = "Nithin";
    [SerializeField] private string boardSceneName = "D Board";

    [Header("Player")]
    [SerializeField] private DetectiveMovement playerMovement;

    private bool isBoardOpen = false;
    private bool isLoadingScene = false;

    // References to player camera in Nithin
    private Camera playerCamera;

    // References to board camera in D Board
    private Camera boardCamera;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        FindPlayerReferences();

        // Check which scene we started in
        Scene currentScene = SceneManager.GetActiveScene();
        if (currentScene.name == boardSceneName)
        {
            isBoardOpen = true;
            SetupBoardCamera();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            isBoardOpen = false;
        }
    }

    private void Update()
    {
        if (isLoadingScene)
            return;

        if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
        {
            ToggleScene();
        }
    }

    public void ToggleScene()
    {
        if (isLoadingScene)
            return;

        if (isBoardOpen)
        {
            CloseBoardView();
        }
        else
        {
            OpenBoardView();
        }
    }

    private void OpenBoardView()
    {
        Scene boardScene = SceneManager.GetSceneByName(boardSceneName);

        if (!boardScene.isLoaded)
        {
            StartCoroutine(LoadBoardAdditivelyAndOpen());
        }
        else
        {
            SetBoardActiveState(true);
        }
    }

    private IEnumerator LoadBoardAdditivelyAndOpen()
    {
        isLoadingScene = true;
        Debug.Log($"[SceneToggleQ] Loading '{boardSceneName}' additively to preserve state...");

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(boardSceneName, LoadSceneMode.Additive);
        while (!asyncLoad.isDone)
        {
            yield return null;
        }

        isLoadingScene = false;
        Debug.Log($"[SceneToggleQ] '{boardSceneName}' loaded additively.");

        yield return null;

        SetBoardActiveState(true);
    }

    private void CloseBoardView()
    {
        Scene nithinScene = SceneManager.GetSceneByName(nithinSceneName);

        if (!nithinScene.isLoaded)
        {
            StartCoroutine(LoadNithinAdditivelyAndCloseBoard());
        }
        else
        {
            SetBoardActiveState(false);
        }
    }

    private IEnumerator LoadNithinAdditivelyAndCloseBoard()
    {
        isLoadingScene = true;
        Debug.Log($"[SceneToggleQ] Loading '{nithinSceneName}' additively...");

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(nithinSceneName, LoadSceneMode.Additive);
        while (!asyncLoad.isDone)
        {
            yield return null;
        }

        isLoadingScene = false;

        yield return null;

        SetBoardActiveState(false);
    }

    private void SetBoardActiveState(bool open)
    {
        isBoardOpen = open;

        Scene boardScene = SceneManager.GetSceneByName(boardSceneName);
        Scene nithinScene = SceneManager.GetSceneByName(nithinSceneName);

        // 1. Toggle D Board scene root objects & engine
        if (boardScene.isLoaded)
        {
            GameObject[] boardRootObjects = boardScene.GetRootGameObjects();
            foreach (GameObject rootObj in boardRootObjects)
            {
                if (rootObj != null)
                {
                    rootObj.SetActive(open);
                }
            }

            if (open)
            {
                SetupBoardCamera();
            }
            else if (boardCamera != null)
            {
                boardCamera.enabled = false;
            }
        }

        GameObject engine = GameObject.Find("DetectiveGameEngine");
        if (engine != null)
        {
            engine.SetActive(open);
        }

        // 2. Toggle Nithin scene root objects (Hide Nithin 3D house/room environment when D Board is open)
        if (nithinScene.isLoaded)
        {
            GameObject[] nithinRootObjects = nithinScene.GetRootGameObjects();
            foreach (GameObject rootObj in nithinRootObjects)
            {
                if (rootObj != null && rootObj != gameObject)
                {
                    rootObj.SetActive(!open);
                }
            }
        }

        // 3. Toggle Nithin Player controls & camera
        FindPlayerReferences();

        if (playerMovement != null)
        {
            playerMovement.enabled = !open;
        }

        if (playerCamera != null)
        {
            playerCamera.enabled = !open;
        }

        // 4. Audio Listener Management (Ensure EXACTLY ONE active AudioListener at all times)
        ManageAudioListeners(open, boardScene, nithinScene);

        // 5. Event System Management (Ensure EXACTLY ONE active EventSystem at all times)
        ManageEventSystems(open, boardScene, nithinScene);

        // 6. Cursor Mode
        if (open)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        Debug.Log($"[SceneToggleQ] Switched view. D Board active: {open}. Nithin house hidden while in D Board. BG is pure BLACK.");
    }

    private void SetupBoardCamera()
    {
        Scene boardScene = SceneManager.GetSceneByName(boardSceneName);
        if (!boardScene.isLoaded) return;

        // Clean up leftover blue background panel object if present
        GameObject bgObj = GameObject.Find("DBoardBlueBackgroundPanel");
        if (bgObj != null)
        {
            Destroy(bgObj);
        }

        Camera[] cameras = FindObjectsOfType<Camera>(true);
        boardCamera = null;

        foreach (Camera cam in cameras)
        {
            if (cam.gameObject.scene == boardScene)
            {
                if (cam.name == "DBoardCamera" || boardCamera == null)
                {
                    boardCamera = cam;
                    if (cam.name == "DBoardCamera") break;
                }
            }
        }

        if (boardCamera != null)
        {
            boardCamera.enabled = true;
            boardCamera.clearFlags = CameraClearFlags.SolidColor;
            boardCamera.backgroundColor = Color.black; // Pure black background every single time
        }
        else
        {
            Debug.LogWarning("[SceneToggleQ] No camera found in D Board scene.");
        }
    }

    private void ManageAudioListeners(bool isBoardOpen, Scene boardScene, Scene nithinScene)
    {
        AudioListener[] allListeners = FindObjectsOfType<AudioListener>(true);

        foreach (AudioListener listener in allListeners)
        {
            if (listener == null) continue;

            if (isBoardOpen)
            {
                if (boardCamera != null && listener.gameObject == boardCamera.gameObject)
                {
                    listener.enabled = true;
                }
                else
                {
                    listener.enabled = false;
                }
            }
            else
            {
                if (playerCamera != null && listener.gameObject == playerCamera.gameObject)
                {
                    listener.enabled = true;
                }
                else
                {
                    listener.enabled = false;
                }
            }
        }
    }

    private void ManageEventSystems(bool isBoardOpen, Scene boardScene, Scene nithinScene)
    {
        EventSystem[] allEventSystems = FindObjectsOfType<EventSystem>(true);
        if (allEventSystems.Length <= 1) return;

        bool activeFound = false;
        foreach (var es in allEventSystems)
        {
            if (es == null) continue;

            if (isBoardOpen)
            {
                if (boardScene.isLoaded && es.gameObject.scene == boardScene && !activeFound)
                {
                    es.gameObject.SetActive(true);
                    es.enabled = true;
                    activeFound = true;
                }
                else
                {
                    es.enabled = false;
                }
            }
            else
            {
                if (nithinScene.isLoaded && es.gameObject.scene == nithinScene && !activeFound)
                {
                    es.gameObject.SetActive(true);
                    es.enabled = true;
                    activeFound = true;
                }
                else
                {
                    es.enabled = false;
                }
            }
        }
    }

    private void FindPlayerReferences()
    {
        if (playerMovement == null)
        {
            playerMovement = FindObjectOfType<DetectiveMovement>();
        }

        if (playerMovement != null)
        {
            if (playerCamera == null)
            {
                playerCamera = playerMovement.GetComponentInChildren<Camera>();
            }
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}