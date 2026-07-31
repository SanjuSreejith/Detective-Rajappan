using UnityEngine;

[CreateAssetMenu(menuName = "Dialogue/Node")]
public class DialogueNode : ScriptableObject
{
    [Header("NPC")]
    public string speakerName;

    [TextArea(3, 8)]
    public string npcDialogue;

    [Header("Voice")]
    public AudioClip voiceLine;

    [Header("Choices")]
    public DialogueChoice[] choices;

    [Header("Ending")]
    public bool endConversation;
}