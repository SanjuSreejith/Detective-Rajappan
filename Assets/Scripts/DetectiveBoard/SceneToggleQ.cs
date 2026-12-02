using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class SceneToggleQ : MonoBehaviour
{
    public static SceneToggleQ Instance;

    [Header("Scenes")]
    [SerializeField] private string gameplaySceneName = "";
    [SerializeField] private string boardSceneName = "D Board";

    [Header("Player")]
    [SerializeField] private DetectiveMovement playerMovement;

    [Header("Trigger Settings")]
    [SerializeField] private string playerTag = "Player";

    [Header("Objects That Must Stay Active")]
    [SerializeField] private GameObject[] objectsToKeepActive;

    [Header("Time Scale")]
    [SerializeField] private bool useSlowMotionOnBoard = false;
    [SerializeField, Range(0.1f, 1f)] private float thinkingTimeScale = 1f;

    private bool isBoardOpen = false;
    private bool isLoadingScene = false;

    // Tracks all player colliders inside the trigger.
    // This prevents one collider exiting from incorrectly marking
    // the player as outside while another collider is still inside.
    private readonly HashSet<Collider> playerCollidersInside = new HashSet<Collider>();

    private bool isPlayerInsideTrigger => playerCollidersInside.Count > 0;

    private Camera playerCamera;
    private Camera boardCamera;
    private float originalFixedDeltaTime;

    // ==================================================
    // INITIALIZATION
    // ==================================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        originalFixedDeltaTime = Time.fixedDeltaTime;

        ResolveGameplaySceneName();
    }

    private void Start()
    {
        ResolveGameplaySceneName();
        FindPlayerReferences();

        Scene currentScene = SceneManager.GetActiveScene();

        if (currentScene.name == boardSceneName)
        {
            isBoardOpen = true;
            SetupBoardCamera();
            SetCursorForBoard(true);
        }
        else
        {
            isBoardOpen = false;
            ResetGameTime();
            SetCursorForBoard(false);
        }
    }

    private void ResolveGameplaySceneName()
    {
        Scene active = SceneManager.GetActiveScene();

        if (active.name != boardSceneName)
        {
            if (string.IsNullOrEmpty(gameplaySceneName) ||
                gameplaySceneName == "Nithin" ||
                gameplaySceneName == "MainWorld")
            {
                gameplaySceneName = active.name;
            }
        }
    }

    // ==================================================
    // INPUT
    // ==================================================

    private void Update()
    {
        if (isLoadingScene)
            return;

        bool togglePressed = false;

        // New Input System
        if (Keyboard.current != null)
        {
            togglePressed = Keyboard.current.qKey.wasPressedThisFrame ||
                            Keyboard.current.tabKey.wasPressedThisFrame;
        }

        // Legacy Input fallback
        if (!togglePressed)
        {
            togglePressed = Input.GetKeyDown(KeyCode.Q) ||
                            Input.GetKeyDown(KeyCode.Tab);
        }

        if (!togglePressed)
            return;

        ToggleBoard();
    }

    public void ToggleBoard()
    {
        if (isLoadingScene)
            return;

        // Closing is always allowed once the board is open.
        if (isBoardOpen)
        {
            CloseBoardView();
            return;
        }

        // Opening is strictly restricted to the trigger area.
        if (isPlayerInsideTrigger)
        {
            OpenBoardView();
        }
        else
        {
            Debug.Log("[SceneToggleQ] Player must be inside the trigger to open the board.");
        }
    }

    // ==================================================
    // TIME MANAGEMENT
    // ==================================================

    private void ApplyTimeScale(bool boardOpen)
    {
        if (boardOpen && useSlowMotionOnBoard)
        {
            Time.timeScale = thinkingTimeScale;
            Time.fixedDeltaTime = originalFixedDeltaTime * thinkingTimeScale;
        }
        else
        {
            ResetGameTime();
        }
    }

    private void ResetGameTime()
    {
        Time.timeScale = 1f;

        if (originalFixedDeltaTime > 0f)
            Time.fixedDeltaTime = originalFixedDeltaTime;
    }

    // ==================================================
    // TRIGGER
    // ==================================================

    private bool IsPlayer(Collider other)
    {
        if (other == null)
            return false;

        // Check collider itself
        if (other.CompareTag(playerTag))
            return true;

        // Check parent
        if (other.transform.root.CompareTag(playerTag))
            return true;

        // Check hierarchy
        Transform current = other.transform;

        while (current != null)
        {
            if (current.CompareTag(playerTag))
                return true;

            current = current.parent;
        }

        return false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other))
            return;

        playerCollidersInside.Add(other);

        Debug.Log("[SceneToggleQ] Player entered board trigger zone.");
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other))
            return;

        playerCollidersInside.Remove(other);

        Debug.Log("[SceneToggleQ] Player exited board trigger zone.");
    }

    // ==================================================
    // OPEN BOARD
    // ==================================================

    public void OpenBoardView()
    {
        // Absolute restriction: player must be inside trigger.
        if (isLoadingScene || isBoardOpen || !isPlayerInsideTrigger)
            return;

        ResolveGameplaySceneName();
        ResetGameTime();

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
        // Recheck before loading
        if (!isPlayerInsideTrigger)
            yield break;

        isLoadingScene = true;
        ResetGameTime();

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(
            boardSceneName,
            LoadSceneMode.Additive
        );

        if (asyncLoad == null)
        {
            Debug.LogError($"[SceneToggleQ] Failed to load additive scene: {boardSceneName}");
            isLoadingScene = false;
            yield break;
        }

        while (!asyncLoad.isDone)
        {
            yield return null;
        }

        yield return null;

        // Recheck after scene loading
        if (!isPlayerInsideTrigger)
        {
            Scene boardScene = SceneManager.GetSceneByName(boardSceneName);

            if (boardScene.isLoaded)
            {
                GameObject[] roots = boardScene.GetRootGameObjects();

                foreach (GameObject root in roots)
                {
                    if (root != null)
                        root.SetActive(false);
                }
            }

            isLoadingScene = false;
            yield break;
        }

        SetBoardActiveState(true);

        isLoadingScene = false;

        Debug.Log("[SceneToggleQ] Detective Board loaded & opened.");
    }

    // ==================================================
    // CLOSE BOARD
    // ==================================================

    public void CloseBoardView()
    {
        if (isLoadingScene || !isBoardOpen)
            return;

        ResetGameTime();
        ResolveGameplaySceneName();

        Scene gpScene = SceneManager.GetSceneByName(gameplaySceneName);

        if (!gpScene.isLoaded)
        {
            StartCoroutine(LoadGameplayAdditivelyAndCloseBoard());
        }
        else
        {
            SetBoardActiveState(false);
        }
    }

    private IEnumerator LoadGameplayAdditivelyAndCloseBoard()
    {
        isLoadingScene = true;
        ResetGameTime();

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(
            gameplaySceneName,
            LoadSceneMode.Additive
        );

        if (asyncLoad == null)
        {
            Debug.LogError($"[SceneToggleQ] Failed to reload gameplay scene: {gameplaySceneName}");
            isLoadingScene = false;
            yield break;
        }

        while (!asyncLoad.isDone)
        {
            yield return null;
        }

        yield return null;

        SetBoardActiveState(false);

        isLoadingScene = false;

        Debug.Log("[SceneToggleQ] Returned to gameplay scene: " + gameplaySceneName);
    }

    // ==================================================
    // ACTIVATE / DEACTIVATE SCENES
    // ==================================================

    private void SetBoardActiveState(bool open)
    {
        isBoardOpen = open;

        ApplyTimeScale(open);

        Scene boardScene = SceneManager.GetSceneByName(boardSceneName);
        Scene gpScene = SceneManager.GetSceneByName(gameplaySceneName);

        // --------------------------------------------------
        // BOARD SCENE OBJECTS
        // --------------------------------------------------

        if (boardScene.isLoaded)
        {
            GameObject[] boardRoots = boardScene.GetRootGameObjects();

            foreach (GameObject rootObj in boardRoots)
            {
                if (rootObj == null)
                    continue;

                rootObj.SetActive(open);
            }

            if (open)
            {
                SetupBoardCamera();

                SceneManager.SetActiveScene(boardScene);

                if (DetectiveGameManager.Instance != null)
                {
                    DetectiveGameManager.Instance.SyncDiscoveredClues();
                    DetectiveGameManager.Instance.ReactionTrigger?.NotifyBoardOpened(
                        DetectiveGameManager.Instance.GetActiveSuspectId(),
                        DetectiveGameManager.Instance.ActiveBoardIndex);
                }
            }
            else
            {
                if (boardCamera != null)
                {
                    boardCamera.enabled = false;
                }

                if (DetectiveGameManager.Instance != null)
                {
                    DetectiveGameManager.Instance.ReactionTrigger?.NotifyBoardClosed(
                        DetectiveGameManager.Instance.GetActiveSuspectId(),
                        DetectiveGameManager.Instance.ActiveBoardIndex);
                }
            }
        }

        // --------------------------------------------------
        // GAMEPLAY SCENE OBJECTS
        // --------------------------------------------------

        if (gpScene.isLoaded)
        {
            if (!open)
            {
                SceneManager.SetActiveScene(gpScene);
            }

            GameObject[] gpRoots = gpScene.GetRootGameObjects();

            foreach (GameObject rootObj in gpRoots)
            {
                if (rootObj == null)
                    continue;

                // Never disable this persistent controller
                if (rootObj == gameObject)
                    continue;

                // Keep designated objects active
                if (ShouldKeepObjectActive(rootObj))
                {
                    rootObj.SetActive(true);
                    continue;
                }

                // Never deactivate Player root
                if (rootObj.CompareTag(playerTag) || rootObj.name == "Player")
                {
                    rootObj.SetActive(true);
                    continue;
                }

                rootObj.SetActive(!open);
            }
        }

        // --------------------------------------------------
        // PLAYER COMPONENTS
        // --------------------------------------------------

        FindPlayerReferences();

        if (playerMovement != null)
        {
            playerMovement.enabled = !open;
        }

        if (playerCamera != null)
        {
            playerCamera.enabled = !open;
        }

        // Disable Pickup actions while board is open
        PickupManager pickupManager = FindFirstObjectByType<PickupManager>();

        if (pickupManager != null)
        {
            pickupManager.enabled = !open;
        }

        // --------------------------------------------------
        // AUDIO & EVENT SYSTEM
        // --------------------------------------------------

        ManageAudioListeners(open, boardScene, gpScene);
        ManageEventSystems(open, boardScene, gpScene);

        // --------------------------------------------------
        // CURSOR
        // --------------------------------------------------

        SetCursorForBoard(open);

        Debug.Log($"[SceneToggleQ] Board state toggled: {(open ? "OPEN" : "CLOSED")}");
    }

    private bool ShouldKeepObjectActive(GameObject rootObj)
    {
        if (rootObj == null || objectsToKeepActive == null)
            return false;

        foreach (GameObject keepObj in objectsToKeepActive)
        {
            if (keepObj == null)
                continue;

            if (rootObj == keepObj || keepObj.transform.IsChildOf(rootObj.transform))
                return true;
        }

        return false;
    }

    // ==================================================
    // BOARD CAMERA
    // ==================================================

    private void SetupBoardCamera()
    {
        Scene boardScene = SceneManager.GetSceneByName(boardSceneName);

        if (!boardScene.isLoaded)
            return;

        GameObject bgObj = GameObject.Find("DBoardBlueBackgroundPanel");

        if (bgObj != null)
        {
            Destroy(bgObj);
        }

        Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);

        boardCamera = null;

        foreach (Camera cam in cameras)
        {
            if (cam == null)
                continue;

            if (cam.gameObject.scene != boardScene)
                continue;

            if (cam.name == "DBoardCamera" || cam.name == "Main Camera")
            {
                boardCamera = cam;
                break;
            }

            if (boardCamera == null)
            {
                boardCamera = cam;
            }
        }

        if (boardCamera != null)
        {
            boardCamera.enabled = true;
            boardCamera.clearFlags = CameraClearFlags.SolidColor;
            boardCamera.backgroundColor = Color.black;
        }
        else
        {
            Debug.LogWarning("[SceneToggleQ] No camera found in D Board scene.");
        }
    }

    // ==================================================
    // AUDIO LISTENER
    // ==================================================

    private void ManageAudioListeners(bool boardOpen, Scene boardScene, Scene gpScene)
    {
        AudioListener[] allListeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);

        foreach (AudioListener listener in allListeners)
        {
            if (listener == null)
                continue;

            if (boardOpen)
            {
                listener.enabled = boardCamera != null &&
                                   listener.gameObject == boardCamera.gameObject;
            }
            else
            {
                listener.enabled = playerCamera != null &&
                                   listener.gameObject == playerCamera.gameObject;
            }
        }
    }

    // ==================================================
    // EVENT SYSTEM
    // ==================================================

    private void ManageEventSystems(bool boardOpen, Scene boardScene, Scene gpScene)
    {
        EventSystem[] allEventSystems = FindObjectsByType<EventSystem>(FindObjectsSortMode.None);

        EventSystem selectedEventSystem = null;

        foreach (EventSystem es in allEventSystems)
        {
            if (es == null)
                continue;

            if (boardOpen)
            {
                if (boardScene.isLoaded && es.gameObject.scene == boardScene)
                {
                    selectedEventSystem = es;
                    break;
                }
            }
            else
            {
                if (gpScene.isLoaded && es.gameObject.scene == gpScene)
                {
                    selectedEventSystem = es;
                    break;
                }
            }
        }

        foreach (EventSystem es in allEventSystems)
        {
            if (es == null)
                continue;

            es.enabled = (es == selectedEventSystem);
        }

        if (selectedEventSystem != null)
        {
            selectedEventSystem.gameObject.SetActive(true);
            selectedEventSystem.enabled = true;
        }
    }

    // ==================================================
    // PLAYER REFERENCES
    // ==================================================

    private void FindPlayerReferences()
    {
        if (playerMovement == null)
        {
            playerMovement = FindFirstObjectByType<DetectiveMovement>();
        }

        if (playerMovement != null && playerCamera == null)
        {
            playerCamera = playerMovement.GetComponentInChildren<Camera>(true);
        }

        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }
    }

    // ==================================================
    // CURSOR
    // ==================================================

    private void SetCursorForBoard(bool boardOpen)
    {
        if (boardOpen)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    // ==================================================
    // PUBLIC STATUS
    // ==================================================

    public bool IsBoardOpen() => isBoardOpen;

    public bool IsPlayerInsideTrigger() => isPlayerInsideTrigger;

    // ==================================================
    // CLEANUP
    // ==================================================

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}