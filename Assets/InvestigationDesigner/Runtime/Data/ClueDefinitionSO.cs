using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Persistent authoring definition for a single clue or suspect card.
    /// Uses visibilityOverride as the single serialized visibility configuration
    /// while preserving original ownership (assignedSuspectId / assignedBoardIndex).
    /// </summary>
    [CreateAssetMenu(fileName = "Clue_", menuName = "Investigation Designer/Clue Definition")]
    public class ClueDefinitionSO : ScriptableObject
    {
        [Header("Identification")]
        public string clueId = "";
        public string displayName = "";
        public ClueCategory category = ClueCategory.Clue;
        public string clueTag = "";

        [Header("Legacy Flags (Preserved)")]
        public bool isUseless;
        public bool isMainClue;
        public bool isSuspect;

        [Header("Narrative & Inspection")]
        [TextArea(3, 5)]
        public string shortDescription = "";
        [TextArea(6, 12)]
        public string detailedTranscript = "";
        public string discoveryLocation = "";
        [TextArea(3, 5)]
        public string detectiveNotes = "";

        [Header("Visuals & World Prefab")]
        public Sprite artwork;
        public string artworkResourceName = "";
        public GameObject worldPrefab;

        [Header("Ownership & Board Visibility")]
        [Tooltip("Suspect ID that owns this clue (e.g., EldestSonPhoto, MaidPhoto, ManagerPhoto, YoungestSonPhoto).")]
        public string assignedSuspectId = "";
        [Tooltip("Board index (0..3) this clue belongs to by default, or -1 if unassigned.")]
        public int assignedBoardIndex = -1;
        [Tooltip("Per-clue visibility policy override. UseCaseDefault follows CaseDefinitionSO.defaultVisibilityPolicy.")]
        public ClueVisibilityOverride visibilityOverride = ClueVisibilityOverride.UseCaseDefault;

        /// <summary>
        /// Convenience compatibility property backed by visibilityOverride (single source of truth).
        /// </summary>
        public bool showOnAllSuspectBoards
        {
            get => visibilityOverride == ClueVisibilityOverride.ShowOnAllSuspectBoards;
            set => visibilityOverride = value
                ? ClueVisibilityOverride.ShowOnAllSuspectBoards
                : ClueVisibilityOverride.UseCaseDefault;
        }

        [Header("Discovery & Board Behaviour")]
        [TextArea(2, 4)]
        public string discoveryRequirementNote = "";
        public bool canConnectToAnyPin = true;
        public Vector2 defaultBoardPosition = Vector2.zero;

        [Header("Dialogue & Authoring Status")]
        public List<string> dialogueEventGroupIds = new List<string>();
        public AuthoringStatus authoringStatus = AuthoringStatus.Complete;
        [TextArea(2, 4)]
        public string authoringNotes = "";
    }
}
