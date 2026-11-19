using UnityEngine;
using UnityEditor;

public class CreateMaidDialogueTree : MonoBehaviour
{
    [MenuItem("Tools/Create Maid Dialogue Tree")]
    public static void CreateTree()
    {
        string folderPath = "Assets/Dialogue/Maid";

        if (!AssetDatabase.IsValidFolder("Assets/Dialogue"))
            AssetDatabase.CreateFolder("Assets", "Dialogue");

        if (!AssetDatabase.IsValidFolder(folderPath))
            AssetDatabase.CreateFolder("Assets/Dialogue", "Maid");

        // END NODE
        DialogueNode endNode = CreateNode(
            folderPath,
            "Maid_End",
            "Maid",
            "I should go downstairs."
        );

        endNode.endConversation = true;

        // FAIL NODE
        DialogueNode failNode = CreateNode(
            folderPath,
            "Maid_Fail",
            "Maid",
            "I'm calling everyone."
        );

        failNode.endConversation = true;

        // MAIN NODES

        DialogueNode startNode = CreateNode(
            folderPath,
            "Maid_Caught_Start",
            "Maid",
            "Sir... what are you doing in my room?"
        );

        DialogueNode panickedNode = CreateNode(
            folderPath,
            "Maid_Panicked",
            "Maid",
            "You look frightened."
        );

        DialogueNode helpNode = CreateNode(
            folderPath,
            "Maid_HelpRequest",
            "Maid",
            "What do you want to know?"
        );

        DialogueNode accuseNode = CreateNode(
            folderPath,
            "Maid_Accuse",
            "Maid",
            "What are you hiding?"
        );

        DialogueNode photoNode = CreateNode(
            folderPath,
            "Maid_PhotoReveal",
            "Maid",
            "Where did you find that?"
        );

        // START NODE CHOICES

        startNode.choices = new DialogueChoice[]
        {
            new DialogueChoice
            {
                choiceText = "I panicked.",
                suspicionChange = -2,
                nextNode = panickedNode
            },

            new DialogueChoice
            {
                choiceText = "Help me find the killer.",
                suspicionChange = 0,
                nextNode = helpNode
            },

            new DialogueChoice
            {
                choiceText = "What are you hiding?",
                suspicionChange = 10,
                nextNode = accuseNode
            },

            new DialogueChoice
            {
                choiceText = "Show Photograph",
                requiresClue = true,
                requiredClueID = "PHOTO_MAID",
                nextNode = photoNode
            }
        };

        // PANICKED

        panickedNode.choices = new DialogueChoice[]
        {
            new DialogueChoice
            {
                choiceText = "Everyone thinks I killed him.",
                suspicionChange = -5,
                nextNode = endNode
            },

            new DialogueChoice
            {
                choiceText = "Maybe I should leave.",
                suspicionChange = 0,
                nextNode = endNode
            },

            new DialogueChoice
            {
                choiceText = "Did you see anything tonight?",
                suspicionChange = 0,
                nextNode = endNode
            },

            new DialogueChoice
            {
                choiceText = "Leave.",
                nextNode = endNode
            }
        };

        // HELP

        helpNode.choices = new DialogueChoice[]
        {
            new DialogueChoice
            {
                choiceText = "Tell me about tonight.",
                suspicionChange = 0,
                nextNode = endNode
            },

            new DialogueChoice
            {
                choiceText = "Tell me about the family.",
                suspicionChange = 0,
                nextNode = endNode
            },

            new DialogueChoice
            {
                choiceText = "Tell me about the manager.",
                suspicionChange = 0,
                nextNode = endNode
            },

            new DialogueChoice
            {
                choiceText = "Tell me about the eldest son.",
                suspicionChange = 0,
                nextNode = endNode
            }
        };

        // ACCUSE

        accuseNode.choices = new DialogueChoice[]
        {
            new DialogueChoice
            {
                choiceText = "You had a motive.",
                suspicionChange = 25,
                gameOver = true
            },

            new DialogueChoice
            {
                choiceText = "You're hiding something.",
                suspicionChange = 25,
                gameOver = true
            },

            new DialogueChoice
            {
                choiceText = "Tell me the truth.",
                suspicionChange = 25,
                gameOver = true
            },

            new DialogueChoice
            {
                choiceText = "Stay silent.",
                suspicionChange = 25,
                gameOver = true
            }
        };

        // PHOTO

        photoNode.choices = new DialogueChoice[]
        {
            new DialogueChoice
            {
                choiceText = "Who is she?",
                suspicionChange = -5,
                nextNode = endNode
            },

            new DialogueChoice
            {
                choiceText = "Why hide it?",
                suspicionChange = -2,
                nextNode = endNode
            },

            new DialogueChoice
            {
                choiceText = "Tell me the truth.",
                suspicionChange = -2,
                nextNode = endNode
            },

            new DialogueChoice
            {
                choiceText = "I'll show everyone.",
                suspicionChange = 30,
                gameOver = true
            }
        };

        SaveNode(startNode);
        SaveNode(panickedNode);
        SaveNode(helpNode);
        SaveNode(accuseNode);
        SaveNode(photoNode);
        SaveNode(endNode);
        SaveNode(failNode);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("Maid Dialogue Tree Created!");
    }

    static DialogueNode CreateNode(
        string folder,
        string assetName,
        string speaker,
        string dialogue)
    {
        string path = $"{folder}/{assetName}.asset";

        DialogueNode existing =
            AssetDatabase.LoadAssetAtPath<DialogueNode>(path);

        if (existing != null)
            return existing;

        DialogueNode node =
            ScriptableObject.CreateInstance<DialogueNode>();

        node.speakerName = speaker;
        node.npcDialogue = dialogue;

        AssetDatabase.CreateAsset(node, path);

        return node;
    }

    static void SaveNode(DialogueNode node)
    {
        EditorUtility.SetDirty(node);
    }
}