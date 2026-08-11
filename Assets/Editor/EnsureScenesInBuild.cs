using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

[InitializeOnLoad]
public class EnsureScenesInBuild
{
    static EnsureScenesInBuild()
    {
        AddSceneIfMissing("Assets/Scenes/Nithin.unity");
        AddSceneIfMissing("Assets/Scenes/D Board.unity");
    }

    [MenuItem("Tools/Ensure Scenes In Build Settings")]
    public static void AddScenes()
    {
        AddSceneIfMissing("Assets/Scenes/Nithin.unity");
        AddSceneIfMissing("Assets/Scenes/D Board.unity");
        Debug.Log("Build settings updated with Nithin and D Board scenes.");
    }

    private static void AddSceneIfMissing(string path)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (var scene in scenes)
        {
            if (scene.path == path) return;
        }
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
