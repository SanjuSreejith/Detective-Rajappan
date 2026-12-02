using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    [Serializable]
    public class StickyNoteConfig
    {
        public string noteName = "StickyNote1";
        [TextArea(1, 3)]
        public string text = "";
        public Vector2 anchoredPosition = Vector2.zero;
        public float zRotation = 0f;
        public Vector2 size = new Vector2(125f, 85f);
    }

    [Serializable]
    public class BoardCardDefaultPosition
    {
        public string cardId = "";
        public Vector2 anchoredPosition = Vector2.zero;
    }

    /// <summary>
    /// Board layout & presentation configuration preserving HUDCanvas / Board defaults.
    /// </summary>
    [CreateAssetMenu(fileName = "BoardLayout_", menuName = "Investigation Designer/Board Layout Config")]
    public class BoardLayoutConfigSO : ScriptableObject
    {
        [Header("Identification")]
        public string boardId = "default_board";
        public string displayName = "Default Board Layout";

        [Header("Board Dimensions")]
        public string defaultBoardTitle = "CASE FILE: ARJUNAN'S MURDER";
        public Vector2 boardSize = new Vector2(900f, 500f);
        public float boardScale = 1.2837f;

        [Header("Authoring-Only Visual References")]
        public Sprite backgroundSprite;
        public string pinLayoutNote = "Authoring-only note: Runtime pins use card Pin child transforms.";

        [Header("Card Sizing & Default Placements")]
        public Vector2 suspectCardSize = new Vector2(140f, 175f);
        public Vector2 clueCardSize = new Vector2(95f, 115f);
        public Vector2 bagCardSize = new Vector2(75f, 90f);
        public Vector2 defaultSuspectPosition = new Vector2(0f, 10f);
        public List<BoardCardDefaultPosition> defaultCardPositions = new List<BoardCardDefaultPosition>();

        [Header("Clue Bag & Accusation Slot")]
        public Vector2 bagTraySize = new Vector2(900f, 120f);
        public Vector2 finalSuspectSlotAnchoredPos = new Vector2(-20f, 20f);
        public Vector2 finalSuspectSlotSize = new Vector2(99f, 119f);

        [Header("Sticky Notes")]
        public List<StickyNoteConfig> stickyNotes = new List<StickyNoteConfig>();

        public void ResetToDefaults()
        {
            defaultBoardTitle = "CASE FILE: ARJUNAN'S MURDER";
            boardSize = new Vector2(900f, 500f);
            boardScale = 1.2837f;
            suspectCardSize = new Vector2(140f, 175f);
            clueCardSize = new Vector2(95f, 115f);
            bagCardSize = new Vector2(75f, 90f);
            defaultSuspectPosition = new Vector2(0f, 10f);
            bagTraySize = new Vector2(900f, 120f);
            finalSuspectSlotAnchoredPos = new Vector2(-20f, 20f);
            finalSuspectSlotSize = new Vector2(99f, 119f);
        }
    }
}
