using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    public enum InvestigationPortCategory
    {
        Clue = 0,
        Suspect = 1,
        Connection = 2,
        Deduction = 3,
        Condition = 4,
        Dialogue = 5,
        Event = 6,
        Progression = 7
    }

    [Serializable]
    public class InvestigationGraphNodeData
    {
        public string nodeGuid = "";
        public InvestigationNodeType nodeType = InvestigationNodeType.Clue;
        public string title = "";
        public string targetAssetId = "";
        public Vector2 position = Vector2.zero;
        public string comment = "";

        [Header("Authoring Asset References")]
        public ClueDefinitionSO clueAsset;
        public ClueDefinitionSO secondaryClueAsset;
        public SuspectDefinitionSO suspectAsset;
        public DeductionRuleSO deductionAsset;
        public DialogueGroupSO dialogueGroupAsset;
        public DialogueArraySO dialogueArrayAsset;
        public InvestigationProgressionSO progressionAsset;

        [Header("Node-Specific Configuration")]
        public string connectionType = "EvidenceToSuspect";
        public string connectionConditionSummary = "";
        public string conditionType = "ClueDiscovered";
        public string conditionTargetId = "";
        public string conditionRequiredValue = "";
        public DialogueTriggerType dialogueTriggerContext = DialogueTriggerType.CorrectConnection;
        public string dialogueConditionId = "";
        public string eventCategory = "DeductionCompleted";
        public string eventParameter = "";
        public string progressionStageId = "";
        public string unlockTargetId = "";
        public string progressionRequirementSummary = "";
    }

    [Serializable]
    public class InvestigationGraphEdgeData
    {
        public string edgeGuid = "";
        public string outputNodeGuid = "";
        public string outputPortName = "";
        public InvestigationPortCategory outputPortCategory = InvestigationPortCategory.Clue;
        public string inputNodeGuid = "";
        public string inputPortName = "";
        public InvestigationPortCategory inputPortCategory = InvestigationPortCategory.Connection;
        public string edgeType = "";
    }

    [Serializable]
    public class InvestigationGraphGroupData
    {
        public string groupGuid = "";
        public string title = "Group";
        public Vector2 position = Vector2.zero;
        public List<string> nodeGuids = new List<string>();
    }

    [Serializable]
    public class InvestigationGraphStickyNoteData
    {
        public string noteGuid = "";
        public string title = "Note";
        public string contents = "";
        public Vector2 position = Vector2.zero;
        public Vector2 size = new Vector2(200f, 140f);
    }

    /// <summary>
    /// Persistent layout and topology for the visual Investigation Graph editor.
    /// Stores only serializable data structures and stable ScriptableObject references.
    /// </summary>
    [CreateAssetMenu(fileName = "Graph_", menuName = "Investigation Designer/Investigation Graph")]
    public class InvestigationGraphSO : ScriptableObject
    {
        public const int CurrentGraphVersion = 1;

        public int graphVersion = CurrentGraphVersion;
        public string graphName = "Investigation Graph";
        public string caseId = "";
        public Vector3 viewPosition = Vector3.zero;
        public Vector3 viewScale = Vector3.one;
        public List<InvestigationGraphNodeData> nodes = new List<InvestigationGraphNodeData>();
        public List<InvestigationGraphEdgeData> edges = new List<InvestigationGraphEdgeData>();
        public List<InvestigationGraphGroupData> groups = new List<InvestigationGraphGroupData>();
        public List<InvestigationGraphStickyNoteData> stickyNotes = new List<InvestigationGraphStickyNoteData>();

        /// <summary>
        /// Safely upgrades legacy graph assets (version 0) without losing existing data.
        /// </summary>
        public bool MigrateIfNeeded()
        {
            bool changed = false;

            if (graphVersion < 1)
            {
                graphVersion = CurrentGraphVersion;
                if (string.IsNullOrEmpty(graphName))
                    graphName = string.IsNullOrEmpty(name) ? "Investigation Graph" : name;
                changed = true;
            }

            if (nodes != null)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    if (nodes[i] != null && string.IsNullOrEmpty(nodes[i].nodeGuid))
                    {
                        nodes[i].nodeGuid = Guid.NewGuid().ToString("N");
                        changed = true;
                    }
                }
            }

            if (edges != null)
            {
                for (int i = 0; i < edges.Count; i++)
                {
                    if (edges[i] != null && string.IsNullOrEmpty(edges[i].edgeGuid))
                    {
                        edges[i].edgeGuid = Guid.NewGuid().ToString("N");
                        changed = true;
                    }
                }
            }

            if (groups != null)
            {
                for (int i = 0; i < groups.Count; i++)
                {
                    if (groups[i] != null && string.IsNullOrEmpty(groups[i].groupGuid))
                    {
                        groups[i].groupGuid = Guid.NewGuid().ToString("N");
                        changed = true;
                    }
                }
            }

            if (stickyNotes == null)
            {
                stickyNotes = new List<InvestigationGraphStickyNoteData>();
                changed = true;
            }

            return changed;
        }
    }
}
