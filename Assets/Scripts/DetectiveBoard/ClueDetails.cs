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
    public string discoveryLocation;  // Location where item was found (e.g. "Master Bedroom Desk")
    [TextArea(3, 5)]
    public string detectiveNotes;     // Rajappan's personal deduction/investigation notes
    public string clueTag;            // Tag: B_MC, B_C, B_UC, MM_MC, MM_C, MM_UC, M_MC, M_C, M_UC
    public bool isUseless;            // True for useless clues (UC)
    public bool isMainClue;           // True for important/main clues (MC)
    public Sprite artwork;         // Reference to generated high-res image
    public bool isSuspect;         // True for suspects, false for evidence
}
