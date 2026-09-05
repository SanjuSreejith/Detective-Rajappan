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

    [Header("Trigger Settings")]
    [SerializeField] private string playerTag = "Player";

    [Header("Objects That Must Stay Active")]
    [Tooltip("Drag Canvas, UIManager, or other objects that must not be disabled.")]
    [SerializeField] private GameObject[] objectsToKeepActive;

    private bool isBoardOpen = false;
    private bool isLoadingScene = false;
    private bool isPlayerInsideTrigger = false;

    private Camera playerCamera;
    private Camera boardCamera;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // Keep this controller alive between scene changes.
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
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
            SetCursorForBoard(false);
        }
    }

    private void Update()
    {
        if (isLoadingScene)
            return;

        if (Keyboard.current == null)
            return;

        if (!Keyboard.current.qKey.wasPressedThisFrame)
            return;

        // Closing is allowed from anywhere while D Board is open.
        if (isBoardOpen)
        {
            CloseBoardView();
            return;
        }

        // Opening is allowed only inside the trigger.
        if (!isPlayerInsideTrigger)
        {
            Debug.Log(
                "[SceneToggleQ] Enter the board trigger before pressing Q."
            );

            return;
        }

        OpenBoardView();
    }

    // ==================================================
    // TRIGGER
    // ==================================================

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag))
            return;

        isPlayerInsideTrigger = true;

        Debug.Log("[SceneToggleQ] Player entered the board trigger.");
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(playerTag))
            return;

        isPlayerInsideTrigger = false;

        Debug.Log("[SceneToggleQ] Player left the board trigger.");
    }

    // ==================================================
    // OPEN BOARD
    // ==================================================

    public void OpenBoardView()
    {
        if (isLoadingScene || isBoardOpen)
            return;

        if (!isPlayerInsideTrigger)
        {
            Debug.Log(
                "[SceneToggleQ] Cannot open board outside the trigger."
            );

            return;
        }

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

        Debug.Log(
            $"[SceneToggleQ] Loading '{boardSceneName}' additively..."
        );

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(
            boardSceneName,
            LoadSceneMode.Additive
        );

        while (!asyncLoad.isDone)
        {
            yield return null;
        }

        Debug.Log(
            $"[SceneToggleQ] '{boardSceneName}' loaded additively."
        );

        yield return null;

        SetBoardActiveState(true);

        isLoadingScene = false;
    }

    // ==================================================
    // CLOSE BOARD
    // ==================================================

    public void CloseBoardView()
    {
        if (isLoadingScene)
            return;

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

        Debug.Log(
            $"[SceneToggleQ] Loading '{nithinSceneName}' additively..."
        );

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(
            nithinSceneName,
            LoadSceneMode.Additive
        );

        while (!asyncLoad.isDone)
        {
            yield return null;
        }

        yield return null;

        SetBoardActiveState(false);

        isLoadingScene = false;
    }

    // ==================================================
    // ACTIVATE / DEACTIVATE SCENES
    // ==================================================

    private void SetBoardActiveState(bool open)
    {
        isBoardOpen = open;

        Scene boardScene = SceneManager.GetSceneByName(boardSceneName);
        Scene nithinScene = SceneManager.GetSceneByName(nithinSceneName);

        // --------------------------------------------------
        // 1. Toggle D Board root objects
        // --------------------------------------------------

        if (boardScene.isLoaded)
        {
            GameObject[] boardRootObjects =
                boardScene.GetRootGameObjects();

            foreach (GameObject rootObj in boardRootObjects)
            {
                if (rootObj == null)
                    continue;

                rootObj.SetActive(open);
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

        // --------------------------------------------------
        // 2. Toggle Nithin root objects
        // --------------------------------------------------

        if (nithinScene.isLoaded)
        {
            GameObject[] nithinRootObjects =
                nithinScene.GetRootGameObjects();

            foreach (GameObject rootObj in nithinRootObjects)
            {
                if (rootObj == null)
                    continue;

                /*
                 * Never disable the persistent SceneToggleQ object.
                 */
                if (rootObj == gameObject)
                    continue;

                /*
                 * Keep Canvas, UIManager, and other assigned
                 * objects active.
                 */
                if (ShouldKeepObjectActive(rootObj))
                {
                    rootObj.SetActive(true);
                    continue;
                }

                rootObj.SetActive(!open);
            }
        }

        // --------------------------------------------------
        // 3. Toggle player movement and camera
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

        // --------------------------------------------------
        // 4. Audio listeners
        // --------------------------------------------------

        ManageAudioListeners(
            open,
            boardScene,
            nithinScene
        );

        // --------------------------------------------------
        // 5. Event systems
        // --------------------------------------------------

        ManageEventSystems(
            open,
            boardScene,
            nithinScene
        );

        // --------------------------------------------------
        // 6. Cursor
        // --------------------------------------------------

        SetCursorForBoard(open);

        Debug.Log(
            $"[SceneToggleQ] Board active: {open}. " +
            "Selected Nithin UI objects remain active."
        );
    }

    // ==================================================
    // KEEP OBJECTS ACTIVE
    // ==================================================

    private bool ShouldKeepObjectActive(GameObject rootObj)
    {
        if (rootObj == null)
            return false;

        if (objectsToKeepActive == null)
            return false;

        foreach (GameObject keepObject in objectsToKeepActive)
        {
            if (keepObject == null)
                continue;

            /*
             * True if:
             * - The root itself is the assigned object, or
             * - The assigned object is a child of this root.
             */
            if (rootObj == keepObject ||
                keepObject.transform.IsChildOf(rootObj.transform))
            {
                return true;
            }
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

        GameObject bgObj = GameObject.Find(
            "DBoardBlueBackgroundPanel"
        );

        if (bgObj != null)
        {
            Destroy(bgObj);
        }

        Camera[] cameras = FindObjectsOfType<Camera>(true);

        boardCamera = null;

        foreach (Camera cam in cameras)
        {
            if (cam == null)
                continue;

            if (cam.gameObject.scene != boardScene)
                continue;

            if (cam.name == "DBoardCamera")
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
            Debug.LogWarning(
                "[SceneToggleQ] No camera found in D Board scene."
            );
        }
    }

    // ==================================================
    // AUDIO LISTENERS
    // ==================================================

    private void ManageAudioListeners(
        bool boardOpen,
        Scene boardScene,
        Scene nithinScene)
    {
        AudioListener[] allListeners =
            FindObjectsOfType<AudioListener>(true);

        foreach (AudioListener listener in allListeners)
        {
            if (listener == null)
                continue;

            if (boardOpen)
            {
                listener.enabled =
                    boardCamera != null &&
                    listener.gameObject == boardCamera.gameObject;
            }
            else
            {
                listener.enabled =
                    playerCamera != null &&
                    listener.gameObject == playerCamera.gameObject;
            }
        }
    }

    // ==================================================
    // EVENT SYSTEMS
    // ==================================================

    private void ManageEventSystems(
        bool boardOpen,
        Scene boardScene,
        Scene nithinScene)
    {
        EventSystem[] allEventSystems =
            FindObjectsOfType<EventSystem>(true);

        EventSystem selectedEventSystem = null;

        foreach (EventSystem es in allEventSystems)
        {
            if (es == null)
                continue;

            if (boardOpen)
            {
                if (boardScene.isLoaded &&
                    es.gameObject.scene == boardScene)
                {
                    selectedEventSystem = es;
                    break;
                }
            }
            else
            {
                if (nithinScene.isLoaded &&
                    es.gameObject.scene == nithinScene)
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

            es.enabled = es == selectedEventSystem;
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
            playerMovement =
                FindObjectOfType<DetectiveMovement>();
        }

        if (playerMovement != null && playerCamera == null)
        {
            playerCamera =
                playerMovement.GetComponentInChildren<Camera>(true);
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
    // PUBLIC METHODS
    // ==================================================

    public bool IsBoardOpen()
    {
        return isBoardOpen;
    }

    public bool IsPlayerInsideTrigger()
    {
        return isPlayerInsideTrigger;
    }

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