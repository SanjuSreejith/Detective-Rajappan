using System;
using UnityEngine;

[Serializable]
public class ClueData
{
    public string id;              // Matches the GameObject name (e.g. "Diary", "EldestSonPhoto")
    public string displayName;     // Display name (e.g. "Victim's Personal Diary")
    [TextArea(3, 5)]
    public string shortDescription;
    [TextArea(6, 12)]
    public string detailedTranscript; // Reading diary page or suspect biography
    public Sprite artwork;         // Reference to generated high-res image
    public bool isSuspect;         // True for suspects, false for evidence
}
