using System;
using UnityEngine;
[Serializable]
public class DialogueChoice
{
    public string choiceText;

    [TextArea(2, 5)]
    public string playerResponse;

    public DialogueNode nextNode;

    [Header("Requirements")]
    public bool requiresClue;
    public string requiredClueID;

    [Header("Effects")]
    public int suspicionChange;
    public int trustChange;

    public bool gameOver;
}