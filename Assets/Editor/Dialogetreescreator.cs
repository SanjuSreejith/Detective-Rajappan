
using UnityEngine;
using UnityEditor;
using System.IO;

public class DialogueNodeGenerator
{
    private const string FolderPath = "Assets/Dialogue/Generated";

    [MenuItem("Tools/Detective Rajappan/Generate NPC Dialogue Nodes")]
    public static void GenerateDialogueNodes()
    {
        // Find selected resident
        GameObject selected = Selection.activeGameObject;

        HouseholdResidentAI resident = selected != null
            ? selected.GetComponent<HouseholdResidentAI>()
            : null;

        if (resident == null)
        {
            EditorUtility.DisplayDialog(
                "NPC Dialogue Generator",
                "Select a GameObject containing HouseholdResidentAI first.",
                "OK"
            );
            return;
        }

        // Create folders if necessary
        if (!AssetDatabase.IsValidFolder("Assets/Dialogue"))
            AssetDatabase.CreateFolder("Assets", "Dialogue");

        if (!AssetDatabase.IsValidFolder(FolderPath))
            AssetDatabase.CreateFolder("Assets/Dialogue", "Generated");

        // Create dialogue nodes
        DialogueNode suspicious = CreateNode(
            "SuspiciousReentry",
            "Resident",
            "Why are you coming here again? I already told you to stay away."
        );

        DialogueNode normal = CreateNode(
            "NormalReentry",
            "Resident",
            "Oh, you're back. Is there something you need?"
        );

        DialogueNode expired = CreateNode(
            "EscapeTimeExpired",
            "Resident",
            "You have been here long enough. What are you doing?"
        );

        // Assign nodes to resident
        SerializedObject serializedResident =
            new SerializedObject(resident);

        serializedResident.FindProperty("suspiciousReentryDialogue")
            .objectReferenceValue = suspicious;

        serializedResident.FindProperty("normalReentryDialogue")
            .objectReferenceValue = normal;

        serializedResident.FindProperty("escapeTimeExpiredDialogue")
            .objectReferenceValue = expired;

        serializedResident.ApplyModifiedProperties();

        EditorUtility.SetDirty(resident);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.activeObject = suspicious;

        EditorUtility.DisplayDialog(
            "Success",
            "Three dialogue nodes created and assigned!",
            "OK"
        );
    }

    private static DialogueNode CreateNode(
        string assetName,
        string speaker,
        string dialogue)
    {
        string path = FolderPath + "/" + assetName + ".asset";

        DialogueNode node =
            AssetDatabase.LoadAssetAtPath<DialogueNode>(path);

        if (node == null)
        {
            node = ScriptableObject.CreateInstance<DialogueNode>();
            AssetDatabase.CreateAsset(node, path);
        }

        node.speakerName = speaker;
        node.npcDialogue = dialogue;

        // These are standalone dialogue nodes without choices.
        node.choices = new DialogueChoice[0];
        node.endConversation = true;

        EditorUtility.SetDirty(node);

        return node;
    }
}
