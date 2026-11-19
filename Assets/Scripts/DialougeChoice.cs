
using System;
using UnityEngine;

[Serializable]
public class DialogueChoice
{
    [Header("Choice")]
    public string choiceText;

    [TextArea(2, 5)]
    public string playerResponse;

    public DialogueNode nextNode;

    [Header("Requirements")]
    public bool requiresClue;
    public string requiredClueID;

    [Header("Usage")]
    [Tooltip("Enable this if the player can select this choice multiple times.")]
    public bool canBeUsedMultipleTimes = false;

    [Header("Effects")]
    public int suspicionChange;
    public int trustChange;

    [Tooltip("Enable only on the choice that successfully convinces the resident to let Rajappan leave.")]
    public bool successfulEscape;

    public bool gameOver;
}
