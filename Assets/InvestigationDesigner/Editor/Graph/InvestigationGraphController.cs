using System;
using System.Collections.Generic;
using System.Linq;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Editor
{
    [Serializable]
    public class GraphClipboardPayload
    {
        public List<InvestigationGraphNodeData> nodes = new List<InvestigationGraphNodeData>();
        public List<InvestigationGraphEdgeData> edges = new List<InvestigationGraphEdgeData>();
    }

    /// <summary>
    /// Undo-backed controller managing InvestigationGraphSO edits, asset synchronization,
    /// case population, copy/paste cloning, and auto-layout.
    /// </summary>
    public class InvestigationGraphController
    {
        public InvestigationGraphSO Graph { get; private set; }
        public CaseDefinitionSO ActiveCase { get; private set; }

        public event Action OnGraphMutated;

        public void Bind(InvestigationGraphSO graph, CaseDefinitionSO activeCase)
        {
            Graph = graph;
            ActiveCase = activeCase;
            if (Graph != null && Graph.MigrateIfNeeded())
            {
                EditorUtility.SetDirty(Graph);
            }
        }

        public InvestigationGraphSO CreateGraphAssetForCase(CaseDefinitionSO caseDef)
        {
            string folder = LegacyInvestigationMigrator.DefaultDataRoot;
            CluePrefabRegistryUtility.EnsureFolderExists(folder);

            string safeCase = caseDef != null && !string.IsNullOrEmpty(caseDef.caseId)
                ? CluePrefabRegistryUtility.SanitizeFileName(caseDef.caseId)
                : "Default";
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/Graph_{safeCase}.asset");

            var so = ScriptableObject.CreateInstance<InvestigationGraphSO>();
            so.graphVersion = InvestigationGraphSO.CurrentGraphVersion;
            so.graphName = caseDef != null ? $"{caseDef.caseTitle} — Graph" : "Investigation Graph";
            so.caseId = caseDef != null ? caseDef.caseId : "";

            AssetDatabase.CreateAsset(so, path);
            if (caseDef != null)
            {
                Undo.RecordObject(caseDef, "Assign Investigation Graph to Case");
                caseDef.graph = so;
                EditorUtility.SetDirty(caseDef);
            }
            AssetDatabase.SaveAssets();
            Bind(so, caseDef);
            return so;
        }

        public InvestigationGraphNodeData AddNode(InvestigationNodeType nodeType, Vector2 position, string title = null)
        {
            if (Graph == null) return null;

            RecordUndo($"Add {nodeType} Node");
            var data = new InvestigationGraphNodeData
            {
                nodeGuid = Guid.NewGuid().ToString("N"),
                nodeType = nodeType,
                title = string.IsNullOrEmpty(title) ? $"{nodeType} Node" : title,
                position = position
            };
            Graph.nodes.Add(data);
            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
            return data;
        }

        public InvestigationGraphStickyNoteData AddStickyNote(Vector2 position, string title = "Note", string contents = "")
        {
            if (Graph == null) return null;

            RecordUndo("Add Sticky Note");
            var note = new InvestigationGraphStickyNoteData
            {
                noteGuid = Guid.NewGuid().ToString("N"),
                title = title,
                contents = contents,
                position = position,
                size = new Vector2(200f, 140f)
            };
            Graph.stickyNotes.Add(note);
            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
            return note;
        }

        public InvestigationGraphGroupData AddGroup(Vector2 position, string title, IEnumerable<string> nodeGuids)
        {
            if (Graph == null) return null;

            RecordUndo("Create Graph Group");
            var grp = new InvestigationGraphGroupData
            {
                groupGuid = Guid.NewGuid().ToString("N"),
                title = string.IsNullOrEmpty(title) ? "Group" : title,
                position = position,
                nodeGuids = nodeGuids != null ? nodeGuids.Where(g => !string.IsNullOrEmpty(g)).Distinct().ToList() : new List<string>()
            };
            Graph.groups.Add(grp);
            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
            return grp;
        }

        public bool TryAddEdge(
            string outputNodeGuid,
            string outputPortName,
            InvestigationPortCategory outputCategory,
            string inputNodeGuid,
            string inputPortName,
            InvestigationPortCategory inputCategory,
            out InvestigationGraphEdgeData createdEdge,
            out string rejectionReason)
        {
            createdEdge = null;
            if (Graph == null)
            {
                rejectionReason = "No InvestigationGraphSO bound.";
                return false;
            }

            if (!InvestigationGraphPortMatrix.CanConnect(
                Graph, outputNodeGuid, outputPortName, outputCategory,
                inputNodeGuid, inputPortName, inputCategory, out rejectionReason))
            {
                return false;
            }

            RecordUndo("Connect Graph Ports");
            createdEdge = new InvestigationGraphEdgeData
            {
                edgeGuid = Guid.NewGuid().ToString("N"),
                outputNodeGuid = outputNodeGuid,
                outputPortName = outputPortName,
                outputPortCategory = outputCategory,
                inputNodeGuid = inputNodeGuid,
                inputPortName = inputPortName,
                inputPortCategory = inputCategory,
                edgeType = $"{outputCategory}->{inputCategory}"
            };
            Graph.edges.Add(createdEdge);
            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
            return true;
        }

        public void RemoveEdgeByGuid(string edgeGuid)
        {
            if (Graph == null || string.IsNullOrEmpty(edgeGuid)) return;
            int idx = Graph.edges.FindIndex(e => e != null && e.edgeGuid == edgeGuid);
            if (idx < 0) return;

            RecordUndo("Remove Graph Edge");
            Graph.edges.RemoveAt(idx);
            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
        }

        public void RemoveNodeAndConnectedEdges(string nodeGuid)
        {
            if (Graph == null || string.IsNullOrEmpty(nodeGuid)) return;
            int idx = Graph.nodes.FindIndex(n => n != null && n.nodeGuid == nodeGuid);
            if (idx < 0) return;

            RecordUndo("Delete Graph Node");
            Graph.nodes.RemoveAt(idx);
            Graph.edges.RemoveAll(e => e != null && (e.outputNodeGuid == nodeGuid || e.inputNodeGuid == nodeGuid));
            foreach (var grp in Graph.groups)
            {
                grp?.nodeGuids?.Remove(nodeGuid);
            }
            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
        }

        public void RemoveStickyNote(string noteGuid)
        {
            if (Graph == null || string.IsNullOrEmpty(noteGuid)) return;
            int idx = Graph.stickyNotes.FindIndex(n => n != null && n.noteGuid == noteGuid);
            if (idx < 0) return;

            RecordUndo("Delete Sticky Note");
            Graph.stickyNotes.RemoveAt(idx);
            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
        }

        public void RemoveGroup(string groupGuid)
        {
            if (Graph == null || string.IsNullOrEmpty(groupGuid)) return;
            int idx = Graph.groups.FindIndex(g => g != null && g.groupGuid == groupGuid);
            if (idx < 0) return;

            RecordUndo("Delete Graph Group");
            Graph.groups.RemoveAt(idx);
            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
        }

        public void SetNodePosition(string nodeGuid, Vector2 newPos)
        {
            if (Graph == null) return;
            var node = Graph.nodes.FirstOrDefault(n => n != null && n.nodeGuid == nodeGuid);
            if (node == null || node.position == newPos) return;

            RecordUndo("Move Graph Node");
            node.position = newPos;
            EditorUtility.SetDirty(Graph);
        }

        public void SetGraphName(string newName)
        {
            if (Graph == null || Graph.graphName == newName) return;
            RecordUndo("Rename Investigation Graph");
            Graph.graphName = newName;
            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
        }

        public void SetViewTransform(Vector3 pos, Vector3 scale)
        {
            if (Graph == null) return;
            Graph.viewPosition = pos;
            Graph.viewScale = scale;
            EditorUtility.SetDirty(Graph);
        }

        public string SerializeNodesForClipboard(IEnumerable<string> nodeGuids)
        {
            if (Graph == null || nodeGuids == null) return "";
            var selectedSet = new HashSet<string>(nodeGuids);
            var payload = new GraphClipboardPayload();

            foreach (var n in Graph.nodes)
            {
                if (n != null && selectedSet.Contains(n.nodeGuid))
                {
                    payload.nodes.Add(JsonUtility.FromJson<InvestigationGraphNodeData>(JsonUtility.ToJson(n)));
                }
            }

            foreach (var e in Graph.edges)
            {
                if (e != null && selectedSet.Contains(e.outputNodeGuid) && selectedSet.Contains(e.inputNodeGuid))
                {
                    payload.edges.Add(JsonUtility.FromJson<InvestigationGraphEdgeData>(JsonUtility.ToJson(e)));
                }
            }

            return JsonUtility.ToJson(payload);
        }

        public List<InvestigationGraphNodeData> PasteFromClipboard(string json, Vector2 offset)
        {
            var createdNodes = new List<InvestigationGraphNodeData>();
            if (Graph == null || string.IsNullOrEmpty(json)) return createdNodes;

            GraphClipboardPayload payload;
            try
            {
                payload = JsonUtility.FromJson<GraphClipboardPayload>(json);
            }
            catch
            {
                return createdNodes;
            }

            if (payload == null || payload.nodes == null || payload.nodes.Count == 0)
                return createdNodes;

            RecordUndo("Paste Graph Nodes");
            var guidMap = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var src in payload.nodes)
            {
                if (src == null) continue;
                string oldGuid = src.nodeGuid;
                string newGuid = Guid.NewGuid().ToString("N");
                guidMap[oldGuid] = newGuid;

                src.nodeGuid = newGuid;
                src.position += offset;
                Graph.nodes.Add(src);
                createdNodes.Add(src);
            }

            if (payload.edges != null)
            {
                foreach (var edge in payload.edges)
                {
                    if (edge == null) continue;
                    if (guidMap.TryGetValue(edge.outputNodeGuid, out string newOut) &&
                        guidMap.TryGetValue(edge.inputNodeGuid, out string newIn))
                    {
                        edge.edgeGuid = Guid.NewGuid().ToString("N");
                        edge.outputNodeGuid = newOut;
                        edge.inputNodeGuid = newIn;
                        Graph.edges.Add(edge);
                    }
                }
            }

            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
            return createdNodes;
        }

        public void AutoLayout()
        {
            if (Graph == null || Graph.nodes.Count == 0) return;
            RecordUndo("Auto Layout Investigation Graph");

            var columns = new Dictionary<InvestigationNodeType, int>
            {
                { InvestigationNodeType.Clue, 0 },
                { InvestigationNodeType.Suspect, 0 },
                { InvestigationNodeType.Condition, 1 },
                { InvestigationNodeType.Connection, 1 },
                { InvestigationNodeType.Deduction, 2 },
                { InvestigationNodeType.Event, 3 },
                { InvestigationNodeType.Dialogue, 4 },
                { InvestigationNodeType.Progression, 5 }
            };

            var rowCounters = new Dictionary<int, int>();
            foreach (var node in Graph.nodes)
            {
                if (node == null) continue;
                int col = columns.TryGetValue(node.nodeType, out int c) ? c : 0;
                int row = rowCounters.TryGetValue(col, out int r) ? r : 0;
                rowCounters[col] = row + 1;

                node.position = new Vector2(col * 330f, row * 185f);
            }

            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
        }

        /// <summary>
        /// Populates the graph from ActiveCase's SuspectDefinitionSO, DeductionRuleSO,
        /// and referenced ClueDefinitionSO assets without altering any definition assets.
        /// </summary>
        public void PopulateFromActiveCase()
        {
            if (Graph == null || ActiveCase == null) return;
            RecordUndo("Populate Graph From Case");

            var suspectNodes = new Dictionary<string, InvestigationGraphNodeData>(StringComparer.Ordinal);
            var clueNodes = new Dictionary<string, InvestigationGraphNodeData>(StringComparer.Ordinal);
            var clueMap = ActiveCase.clues
                .Where(c => c != null && !string.IsNullOrEmpty(c.clueId))
                .GroupBy(c => c.clueId)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

            // Reuse existing nodes referencing the same assets to avoid duplicates
            foreach (var n in Graph.nodes)
            {
                if (n == null) continue;
                if (n.nodeType == InvestigationNodeType.Suspect && n.suspectAsset != null)
                    suspectNodes[n.suspectAsset.suspectId] = n;
                else if (n.nodeType == InvestigationNodeType.Clue && n.clueAsset != null)
                    clueNodes[n.clueAsset.clueId] = n;
            }

            int suspectRow = 0;
            foreach (var suspect in ActiveCase.suspects)
            {
                if (suspect == null) continue;
                if (!suspectNodes.ContainsKey(suspect.suspectId))
                {
                    var node = new InvestigationGraphNodeData
                    {
                        nodeGuid = Guid.NewGuid().ToString("N"),
                        nodeType = InvestigationNodeType.Suspect,
                        title = suspect.displayName,
                        targetAssetId = suspect.suspectId,
                        suspectAsset = suspect,
                        position = new Vector2(0f, suspectRow * 240f)
                    };
                    Graph.nodes.Add(node);
                    suspectNodes[suspect.suspectId] = node;
                }
                suspectRow++;
            }

            int clueRow = 0;
            int dedRow = 0;
            foreach (var rule in ActiveCase.deductions)
            {
                if (rule == null) continue;

                // Ensure clue node exists
                InvestigationGraphNodeData clueNode = null;
                if (!string.IsNullOrEmpty(rule.clueAId) && clueMap.TryGetValue(rule.clueAId, out var clueAsset))
                {
                    if (!clueNodes.TryGetValue(clueAsset.clueId, out clueNode))
                    {
                        clueNode = new InvestigationGraphNodeData
                        {
                            nodeGuid = Guid.NewGuid().ToString("N"),
                            nodeType = InvestigationNodeType.Clue,
                            title = clueAsset.displayName,
                            targetAssetId = clueAsset.clueId,
                            clueAsset = clueAsset,
                            position = new Vector2(-360f, clueRow * 165f)
                        };
                        Graph.nodes.Add(clueNode);
                        clueNodes[clueAsset.clueId] = clueNode;
                        clueRow++;
                    }
                }

                // Ensure deduction node exists
                var dedNode = Graph.nodes.FirstOrDefault(n =>
                    n != null && n.nodeType == InvestigationNodeType.Deduction && n.deductionAsset == rule);
                if (dedNode == null)
                {
                    dedNode = new InvestigationGraphNodeData
                    {
                        nodeGuid = Guid.NewGuid().ToString("N"),
                        nodeType = InvestigationNodeType.Deduction,
                        title = string.IsNullOrEmpty(rule.title) ? rule.deductionId : rule.title,
                        targetAssetId = rule.deductionId,
                        deductionAsset = rule,
                        position = new Vector2(420f, dedRow * 170f)
                    };
                    Graph.nodes.Add(dedNode);
                    dedRow++;
                }

                // Wire Clue -> Deduction ("Clue A In") and Suspect -> Deduction ("Suspect In")
                if (clueNode != null)
                {
                    TryAddEdgeInternal(clueNode.nodeGuid, "Clue Out", InvestigationPortCategory.Clue,
                        dedNode.nodeGuid, "Clue A In", InvestigationPortCategory.Clue);
                }

                if (!string.IsNullOrEmpty(rule.targetSuspectId) &&
                    suspectNodes.TryGetValue(rule.targetSuspectId, out var suspNode))
                {
                    TryAddEdgeInternal(suspNode.nodeGuid, "Suspect Out", InvestigationPortCategory.Suspect,
                        dedNode.nodeGuid, "Suspect In", InvestigationPortCategory.Suspect);
                }
            }

            if (ActiveCase.progression != null &&
                !Graph.nodes.Any(n => n != null && n.nodeType == InvestigationNodeType.Progression))
            {
                Graph.nodes.Add(new InvestigationGraphNodeData
                {
                    nodeGuid = Guid.NewGuid().ToString("N"),
                    nodeType = InvestigationNodeType.Progression,
                    title = "Case Victory & Unlocks",
                    progressionAsset = ActiveCase.progression,
                    unlockTargetId = ActiveCase.progression.culpritSuspectId,
                    position = new Vector2(820f, 180f)
                });
            }

            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
        }

        private void TryAddEdgeInternal(
            string outGuid, string outPort, InvestigationPortCategory outCat,
            string inGuid, string inPort, InvestigationPortCategory inCat)
        {
            if (InvestigationGraphPortMatrix.CanConnect(Graph, outGuid, outPort, outCat, inGuid, inPort, inCat, out _))
            {
                Graph.edges.Add(new InvestigationGraphEdgeData
                {
                    edgeGuid = Guid.NewGuid().ToString("N"),
                    outputNodeGuid = outGuid,
                    outputPortName = outPort,
                    outputPortCategory = outCat,
                    inputNodeGuid = inGuid,
                    inputPortName = inPort,
                    inputPortCategory = inCat,
                    edgeType = $"{outCat}->{inCat}"
                });
            }
        }

        public InvestigationGraphNodeData EnsureDeductionNode(DeductionRuleSO rule, Vector2? preferredPos = null)
        {
            if (Graph == null || rule == null) return null;

            var existing = Graph.nodes.FirstOrDefault(n =>
                n != null && n.nodeType == InvestigationNodeType.Deduction && n.deductionAsset == rule);
            if (existing != null) return existing;

            RecordUndo("Create Deduction Graph Node");
            int count = Graph.nodes.Count(n => n != null && n.nodeType == InvestigationNodeType.Deduction);
            var dedNode = new InvestigationGraphNodeData
            {
                nodeGuid = Guid.NewGuid().ToString("N"),
                nodeType = InvestigationNodeType.Deduction,
                title = string.IsNullOrEmpty(rule.title) ? rule.deductionId : rule.title,
                targetAssetId = rule.deductionId,
                deductionAsset = rule,
                position = preferredPos ?? new Vector2(420f, count * 170f)
            };
            Graph.nodes.Add(dedNode);

            // Auto-wire Clue A or Target Suspect if corresponding nodes already exist in this graph
            if (!string.IsNullOrEmpty(rule.clueAId))
            {
                var clueNode = Graph.nodes.FirstOrDefault(n =>
                    n != null && n.nodeType == InvestigationNodeType.Clue &&
                    ((n.clueAsset != null && n.clueAsset.clueId == rule.clueAId) || n.targetAssetId == rule.clueAId));
                if (clueNode != null)
                {
                    TryAddEdgeInternal(clueNode.nodeGuid, "Clue Out", InvestigationPortCategory.Clue,
                        dedNode.nodeGuid, "Clue A In", InvestigationPortCategory.Clue);
                }
            }

            if (!string.IsNullOrEmpty(rule.targetSuspectId))
            {
                var suspNode = Graph.nodes.FirstOrDefault(n =>
                    n != null && n.nodeType == InvestigationNodeType.Suspect &&
                    ((n.suspectAsset != null && n.suspectAsset.suspectId == rule.targetSuspectId) || n.targetAssetId == rule.targetSuspectId));
                if (suspNode != null)
                {
                    TryAddEdgeInternal(suspNode.nodeGuid, "Suspect Out", InvestigationPortCategory.Suspect,
                        dedNode.nodeGuid, "Suspect In", InvestigationPortCategory.Suspect);
                }
            }

            EditorUtility.SetDirty(Graph);
            OnGraphMutated?.Invoke();
            return dedNode;
        }

        public void SyncNodesForDeduction(DeductionRuleSO rule)
        {
            if (Graph == null || rule == null) return;
            bool changed = false;
            foreach (var node in Graph.nodes)
            {
                if (node == null || node.nodeType != InvestigationNodeType.Deduction) continue;
                if (node.deductionAsset != rule) continue;

                string desiredTitle = string.IsNullOrEmpty(rule.title) ? rule.deductionId : rule.title;
                if (node.title != desiredTitle || node.targetAssetId != rule.deductionId)
                {
                    RecordUndo("Sync Deduction Graph Node");
                    node.title = desiredTitle;
                    node.targetAssetId = rule.deductionId;
                    changed = true;
                }
            }
            if (changed)
            {
                EditorUtility.SetDirty(Graph);
                OnGraphMutated?.Invoke();
            }
        }

        public void RecordUndo(string label)
        {
            if (Graph != null)
                Undo.RecordObject(Graph, label);
        }
    }
}
