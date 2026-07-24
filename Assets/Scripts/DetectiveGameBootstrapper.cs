using UnityEngine;
using UnityEngine.SceneManagement;

public static class DetectiveGameBootstrapper
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void OnAfterSceneLoad()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        
        // Bootstrap the systems if we load a relevant suspect board scene
        if (sceneName == "D Board" || sceneName == "Test")
        {
            Debug.Log($"[Detective Board] Bootstrapping systems for scene: {sceneName}");

            // Create game engine root object
            GameObject engine = new GameObject("DetectiveGameEngine");
            Object.DontDestroyOnLoad(engine);

            // Add Managers
            engine.AddComponent<ConnectionManager>();
            engine.AddComponent<DetectiveGameManager>();

            Debug.Log("[Detective Board] Systems bootstrapped successfully.");
        }
    }
}
