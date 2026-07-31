using System.Collections.Generic;
using UnityEngine;

public class ClueManager : MonoBehaviour
{
    public static ClueManager Instance;

    private HashSet<string> clues =
        new HashSet<string>();

    private void Awake()
    {
        Instance = this;
    }

    public void AddClue(string clueID)
    {
        clues.Add(clueID);
    }

    public bool HasClue(string clueID)
    {
        return clues.Contains(clueID);
    }
}