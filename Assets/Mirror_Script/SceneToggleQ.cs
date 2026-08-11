using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class SceneToggleQ : MonoBehaviour
{
    public static SceneToggleQ Instance;

    [Header("Scenes")]
    [SerializeField] private string nithinSceneName = "Nithin";
    [SerializeField] private string boardSceneName = "D Board";

    [Header("Player")]
    [SerializeField] private DetectiveMovement playerMovement;

    // ============================================================
    // SAVED PLAYER TRANSFORM
    // ============================================================

    private Vector3 savedPlayerPosition;
    private Quaternion savedPlayerRotation;

    private bool hasSavedPlayerPosition = false;

    private bool isLoadingScene = false;


    // ============================================================
    // AWAKE
    // ============================================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded += OnSceneLoaded;
    }


    // ============================================================
    // START
    // ============================================================

    private void Start()
    {
        // Find player if it wasn't assigned
        FindPlayer();
    }


    // ============================================================
    // UPDATE
    // ============================================================

    private void Update()
    {
        if (isLoadingScene)
            return;

        if (Keyboard.current != null &&
            Keyboard.current.qKey.wasPressedThisFrame)
        {
            ToggleScene();
        }
    }


    // ============================================================
    // TOGGLE SCENE
    // ============================================================

    private void ToggleScene()
    {
        Scene currentScene = SceneManager.GetActiveScene();

        if (currentScene.name == nithinSceneName)
        {
            OpenBoard();
        }
        else if (currentScene.name == boardSceneName)
        {
            ReturnToNithin();
        }
    }


    // ============================================================
    // OPEN D BOARD
    // ============================================================

    private void OpenBoard()
    {
        if (isLoadingScene)
            return;

        // --------------------------------------------------------
        // Find player
        // --------------------------------------------------------

        FindPlayer();

        // --------------------------------------------------------
        // Save player position and rotation
        // --------------------------------------------------------

        if (playerMovement != null)
        {
            Transform playerTransform =
                playerMovement.transform;

            savedPlayerPosition =
                playerTransform.position;

            savedPlayerRotation =
                playerTransform.rotation;

            hasSavedPlayerPosition = true;

            Debug.Log(
                "SceneToggleQ: Player position saved: " +
                savedPlayerPosition
            );
        }
        else
        {
            Debug.LogWarning(
                "SceneToggleQ: DetectiveMovement not found. " +
                "Player position was not saved."
            );
        }


        // --------------------------------------------------------
        // Load D Board
        // --------------------------------------------------------

        isLoadingScene = true;

        Debug.Log(
            "SceneToggleQ: Loading " +
            boardSceneName
        );

        SceneManager.LoadScene(boardSceneName);
    }


    // ============================================================
    // RETURN TO NITHIN
    // ============================================================

    private void ReturnToNithin()
    {
        if (isLoadingScene)
            return;

        isLoadingScene = true;

        Debug.Log(
            "SceneToggleQ: Returning to " +
            nithinSceneName
        );

        SceneManager.LoadScene(nithinSceneName);
    }


    // ============================================================
    // SCENE LOADED
    // ============================================================

    private void OnSceneLoaded(
        Scene scene,
        LoadSceneMode mode)
    {
        isLoadingScene = false;


        // ========================================================
        // NITHIN LOADED
        // ========================================================

        if (scene.name == nithinSceneName)
        {
            Debug.Log(
                "SceneToggleQ: Nithin loaded."
            );

            // Give Unity a frame to initialize scene objects
            StartCoroutine(RestorePlayerAfterLoad());

            return;
        }


        // ========================================================
        // D BOARD LOADED
        // ========================================================

        if (scene.name == boardSceneName)
        {
            Debug.Log(
                "SceneToggleQ: D Board loaded."
            );

            SetupBoardScene();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }


    // ============================================================
    // RESTORE PLAYER
    // ============================================================

    private System.Collections.IEnumerator RestorePlayerAfterLoad()
    {
        // Wait one frame so all scene objects initialize
        yield return null;

        FindPlayer();

        if (playerMovement == null)
        {
            Debug.LogError(
                "SceneToggleQ: Could not find " +
                "DetectiveMovement after returning to Nithin."
            );

            yield break;
        }


        if (!hasSavedPlayerPosition)
        {
            Debug.LogWarning(
                "SceneToggleQ: No saved player position."
            );

            yield break;
        }


        Transform playerTransform =
            playerMovement.transform;


        // --------------------------------------------------------
        // CharacterController
        // --------------------------------------------------------

        CharacterController characterController =
            playerMovement.GetComponent<CharacterController>();


        if (characterController != null)
        {
            characterController.enabled = false;
        }


        // --------------------------------------------------------
        // Restore position
        // --------------------------------------------------------

        playerTransform.position =
            savedPlayerPosition;

        playerTransform.rotation =
            savedPlayerRotation;


        // --------------------------------------------------------
        // Re-enable CharacterController
        // --------------------------------------------------------

        if (characterController != null)
        {
            characterController.enabled = true;
        }


        Debug.Log(
            "SceneToggleQ: Player position restored: " +
            savedPlayerPosition
        );


        // --------------------------------------------------------
        // Restore gameplay cursor
        // --------------------------------------------------------

        Cursor.lockState =
            CursorLockMode.Locked;

        Cursor.visible = false;
    }


    // ============================================================
    // FIND PLAYER
    // ============================================================

    private void FindPlayer()
    {
        if (playerMovement != null)
            return;

        playerMovement =
            FindObjectOfType<DetectiveMovement>();
    }


    // ============================================================
    // SETUP D BOARD
    // ============================================================

    private void SetupBoardScene()
    {
        // --------------------------------------------------------
        // Find all cameras in D Board
        // --------------------------------------------------------

        Camera[] cameras =
            FindObjectsOfType<Camera>(true);

        Camera boardCamera = null;

        foreach (Camera camera in cameras)
        {
            // Prefer camera named DBoardCamera
            if (camera.name == "DBoardCamera")
            {
                boardCamera = camera;
                break;
            }
        }


        // If there isn't a specifically named camera,
        // use the first camera in D Board.
        if (boardCamera == null)
        {
            foreach (Camera camera in cameras)
            {
                if (camera.gameObject.scene ==
                    SceneManager.GetActiveScene())
                {
                    boardCamera = camera;
                    break;
                }
            }
        }


        // --------------------------------------------------------
        // Setup board camera
        // --------------------------------------------------------

        if (boardCamera != null)
        {
            boardCamera.enabled = true;

            boardCamera.clearFlags =
                CameraClearFlags.SolidColor;

            boardCamera.backgroundColor =
                new Color(
                    0.04f,
                    0.04f,
                    0.04f,
                    1f
                );


            Debug.Log(
                "SceneToggleQ: D Board camera activated: " +
                boardCamera.name
            );
        }
        else
        {
            Debug.LogWarning(
                "SceneToggleQ: No camera found in D Board."
            );
        }


        // --------------------------------------------------------
        // Find any DetectiveMovement accidentally present
        // --------------------------------------------------------

        playerMovement = null;
    }


    // ============================================================
    // DESTROY
    // ============================================================

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (Instance == this)
        {
            Instance = null;
        }
    }
}