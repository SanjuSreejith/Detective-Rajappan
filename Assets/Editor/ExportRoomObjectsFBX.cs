#if UNITY_EDITOR
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Formats.Fbx.Exporter;   // Direct FBX Exporter API

/// <summary>
/// Exports all 12 traditional Kerala room objects from the active scene
/// as individual .fbx files into  Assets/Models/
///
/// HOW TO USE:
///   Menu  →  Detective  →  Export Room Objects as FBX
/// </summary>
public static class ExportRoomObjectsFBX
{
    private static readonly string[] ObjectNames =
    {
        "MannennaVilakk",
        "Petrolmax",
        "TransistorRadio",
        "DrawerMesha",
        "WeavedChair",
        "Trunk",
        "Pathayam",
        "PinjanamBowl",
        "Kooja",
        "Kindi",
        "Ammikall",
        "Torch"
    };

    // ── Main export menu ──────────────────────────────────────────────────────
    [MenuItem("Tools/Detective/Export Room Objects as FBX")]
    public static void ExportAll()
    {
        // Guard: must be in room scene
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (sceneName != "room")
        {
            bool sw = EditorUtility.DisplayDialog(
                "Wrong Scene",
                $"Please open the 'room' scene first.\nCurrent scene: '{sceneName}'",
                "OK");
            return;
        }

        // Ensure output folder exists
        string modelsAsset = "Assets/Models";
        string modelsDisk  = Path.Combine(Application.dataPath, "Models");
        if (!Directory.Exists(modelsDisk))
        {
            Directory.CreateDirectory(modelsDisk);
            AssetDatabase.Refresh();
        }

        int ok = 0, fail = 0;
        var failLog = new System.Text.StringBuilder();

        for (int i = 0; i < ObjectNames.Length; i++)
        {
            string name = ObjectNames[i];
            EditorUtility.DisplayProgressBar(
                "Exporting FBX files…",
                $"{name}  ({i + 1}/{ObjectNames.Length})",
                (i + 1f) / ObjectNames.Length);

            GameObject go = FindInScene(name);
            if (go == null)
            {
                Debug.LogWarning($"[FBX Export] '{name}' not found in scene – skipped.");
                fail++;
                failLog.AppendLine($"  • {name}  (not found)");
                continue;
            }

            // Use absolute path for saving
            string savePath = Path.Combine(modelsDisk, name + ".fbx");

            try
            {
                string exported = ModelExporter.ExportObject(savePath, go);
                if (!string.IsNullOrEmpty(exported))
                {
                    Debug.Log($"[FBX Export] ✓  {name}  →  {exported}");
                    ok++;
                }
                else
                {
                    Debug.LogWarning($"[FBX Export] ✗  {name}  – export returned empty path.");
                    fail++;
                    failLog.AppendLine($"  • {name}  (export returned empty)");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[FBX Export] Exception on '{name}': {ex.Message}");
                fail++;
                failLog.AppendLine($"  • {name}  ({ex.Message})");
            }
        }

        EditorUtility.ClearProgressBar();
        AssetDatabase.Refresh();   // Show the .fbx files in the Project window

        // ── Result dialog ─────────────────────────────────────────────────────
        string msg = fail == 0
            ? $"✅  All {ok} FBX files exported!\n\nFolder:\n{modelsDisk}"
            : $"Exported {ok} / {ObjectNames.Length}\n\nFailed:\n{failLog}\nFolder:\n{modelsDisk}";

        bool openFolder = EditorUtility.DisplayDialog(
            "FBX Export Complete", msg,
            "Open Folder in Explorer", "Close");

        if (openFolder)
            EditorUtility.RevealInFinder(modelsDisk);
    }

    // ── Export a single selected object ───────────────────────────────────────
    [MenuItem("Tools/Detective/Export Selected Object as FBX")]
    public static void ExportSelected()
    {
        var go = Selection.activeGameObject;
        if (go == null)
        {
            EditorUtility.DisplayDialog("Nothing Selected",
                "Select a GameObject in the Hierarchy first.", "OK");
            return;
        }

        string modelsDisk = Path.Combine(Application.dataPath, "Models");
        if (!Directory.Exists(modelsDisk)) Directory.CreateDirectory(modelsDisk);

        string savePath = Path.Combine(modelsDisk, go.name + ".fbx");
        string result   = ModelExporter.ExportObject(savePath, go);
        AssetDatabase.Refresh();

        if (!string.IsNullOrEmpty(result))
        {
            bool open = EditorUtility.DisplayDialog("Export OK",
                $"✅  '{go.name}' exported!\n\n{result}",
                "Open Folder", "Close");
            if (open) EditorUtility.RevealInFinder(result);
        }
        else
        {
            EditorUtility.DisplayDialog("Export Failed",
                $"Could not export '{go.name}'. Check the Console for details.", "OK");
        }
    }

    // ── Helper: find object anywhere in the active scene ─────────────────────
    private static GameObject FindInScene(string name)
    {
        // Direct find (works for top-level objects)
        var go = GameObject.Find(name);
        if (go != null) return go;

        // Search inside TraditionalRoomLayout container
        var root = GameObject.Find("TraditionalRoomLayout");
        if (root != null)
        {
            var t = root.transform.Find(name);
            if (t != null) return t.gameObject;
        }
        return null;
    }
}
#endif
