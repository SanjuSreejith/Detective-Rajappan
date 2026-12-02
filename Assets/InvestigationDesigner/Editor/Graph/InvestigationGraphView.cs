using System;
using System.Collections.Generic;
using System.Linq;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;

namespace InvestigationDesigner.Editor
{
    /// <summary>
    /// Shader Graph-inspired visual canvas for Investigation Designer.
    /// </summary>
    public class InvestigationGraphView : GraphView, IDisposable
    {
        private readonly InvestigationGraphController controller;
        private readonly Action<InvestigationGraphNodeView> onNodeSelected;
        private readonly Action<string> onStatusMessage;
        private readonly Func<Vector2> getScreenMouseOrigin;

        private readonly Dictionary<string, InvestigationGraphNodeView> nodeViews =
            new Dictionary<string, InvestigationGraphNodeView>(StringComparer.Ordinal);
        private readonly Dictionary<string, Edge> edgeViews =
            new Dictionary<string, Edge>(StringComparer.Ordinal);
        private readonly Dictionary<string, StickyNote> stickyNoteViews =
            new Dictionary<string, StickyNote>(StringComparer.Ordinal);
        private readonly Dictionary<string, Group> groupViews =
            new Dictionary<string, Group>(StringComparer.Ordinal);

        private InvestigationNodeSearchProvider searchProvider;
        private MiniMap miniMap;
        private bool suppressGraphCallbacks;

        public InvestigationGraphDisplayPreferences DisplayPreferences { get; } = new InvestigationGraphDisplayPreferences();

        public InvestigationGraphView(
            InvestigationGraphController controller,
            Action<InvestigationGraphNodeView> onNodeSelected,
            Action<string> onStatusMessage,
            Func<Vector2> getScreenMouseOrigin)
        {
            this.controller = controller;
            this.onNodeSelected = onNodeSelected;
            this.onStatusMessage = onStatusMessage;
            this.getScreenMouseOrigin = getScreenMouseOrigin;

            style.flexGrow = 1;

            var grid = new GridBackground();
            Insert(0, grid);
            grid.StretchToParentSize();

            SetupZoom(ContentZoomer.DefaultMinScale, 2.0f);
            this.AddManipulator(new ContentDragger());
            this.AddManipulator(new SelectionDragger());
            this.AddManipulator(new RectangleSelector());

            miniMap = new MiniMap { anchored = true };
            miniMap.SetPosition(new Rect(12, 12, 200, 130));
            Add(miniMap);

            searchProvider = ScriptableObject.CreateInstance<InvestigationNodeSearchProvider>();
            searchProvider.Initialize(OnSearchItemSelected);
            nodeCreationRequest = ctx =>
            {
                Vector2 screenPos = ctx.screenMousePosition;
                if (screenPos == Vector2.zero && getScreenMouseOrigin != null)
                    screenPos = getScreenMouseOrigin();
                SearchWindow.Open(new SearchWindowContext(screenPos), searchProvider);
            };

            graphViewChanged += OnGraphViewChanged;
            viewTransformChanged += OnViewTransformChanged;
            elementsAddedToGroup += OnElementsAddedToGroup;
            elementsRemovedFromGroup += OnElementsRemovedFromGroup;
            groupTitleChanged += OnGroupTitleChanged;

            serializeGraphElements = OnSerializeGraphElements;
            canPasteSerializedData = OnCanPasteSerializedData;
            unserializeAndPaste = OnUnserializeAndPaste;

            RegisterCallback<DragUpdatedEvent>(OnDragUpdated);
            RegisterCallback<DragPerformEvent>(OnDragPerform);
            RegisterCallback<KeyDownEvent>(OnKeyDown);
            RegisterCallback<StickyNoteChangeEvent>(OnStickyNoteChanged);
        }

        public void Dispose()
        {
            graphViewChanged -= OnGraphViewChanged;
            viewTransformChanged -= OnViewTransformChanged;
            elementsAddedToGroup -= OnElementsAddedToGroup;
            elementsRemovedFromGroup -= OnElementsRemovedFromGroup;
            groupTitleChanged -= OnGroupTitleChanged;

            UnregisterCallback<DragUpdatedEvent>(OnDragUpdated);
            UnregisterCallback<DragPerformEvent>(OnDragPerform);
            UnregisterCallback<KeyDownEvent>(OnKeyDown);
            UnregisterCallback<StickyNoteChangeEvent>(OnStickyNoteChanged);

            if (searchProvider != null)
            {
                UnityEngine.Object.DestroyImmediate(searchProvider);
                searchProvider = null;
            }
        }

        public void SetMiniMapVisible(bool visible)
        {
            if (miniMap != null)
                miniMap.visible = visible;
        }

        public bool IsMiniMapVisible() => miniMap != null && miniMap.visible;

        public void RebuildFromGraphSO()
        {
            suppressGraphCallbacks = true;
            try
            {
                DeleteElements(graphElements.ToList());
                nodeViews.Clear();
                edgeViews.Clear();
                stickyNoteViews.Clear();
                groupViews.Clear();

                if (controller.Graph == null)
                    return;

                // Restore view transform if valid
                Vector3 scale = controller.Graph.viewScale;
                if (scale.x > 0.05f && scale.y > 0.05f)
                {
                    UpdateViewTransform(controller.Graph.viewPosition, scale);
                }

                foreach (var nodeData in controller.Graph.nodes)
                {
                    if (nodeData == null) continue;
                    CreateNodeView(nodeData);
                }

                foreach (var edgeData in controller.Graph.edges)
                {
                    if (edgeData == null) continue;
                    CreateEdgeView(edgeData);
                }

                foreach (var noteData in controller.Graph.stickyNotes)
                {
                    if (noteData == null) continue;
                    CreateStickyNoteView(noteData);
                }

                foreach (var groupData in controller.Graph.groups)
                {
                    if (groupData == null) continue;
                    CreateGroupView(groupData);
                }
            }
            finally
            {
                suppressGraphCallbacks = false;
            }
        }

        public void RefreshNodeView(string nodeGuid)
        {
            if (string.IsNullOrEmpty(nodeGuid)) return;
            if (nodeViews.TryGetValue(nodeGuid, out var view))
            {
                view.RefreshContent();
                view.RefreshExpandedState();
                view.RefreshPorts();
            }
        }

        public void SetGlobalShowDescriptions(bool show)
        {
            DisplayPreferences.SetGlobalShowDescriptions(show);
            RefreshAllNodeContents();
        }

        public void RefreshAllNodeContents()
        {
            foreach (var view in nodeViews.Values)
            {
                if (view == null) continue;
                view.RefreshContent();
                view.RefreshExpandedState();
                view.RefreshPorts();
            }
        }

        public InvestigationGraphNodeView GetNodeView(string nodeGuid)
        {
            if (string.IsNullOrEmpty(nodeGuid)) return null;
            return nodeViews.TryGetValue(nodeGuid, out var view) ? view : null;
        }

        public void ApplyValidationIssues(List<InvestigationGraphValidationIssue> issues)
        {
            var grouped = new Dictionary<string, List<InvestigationGraphValidationIssue>>(StringComparer.Ordinal);
            if (issues != null)
            {
                foreach (var iss in issues)
                {
                    if (string.IsNullOrEmpty(iss.nodeGuid)) continue;
                    if (!grouped.TryGetValue(iss.nodeGuid, out var list))
                    {
                        list = new List<InvestigationGraphValidationIssue>();
                        grouped[iss.nodeGuid] = list;
                    }
                    list.Add(iss);
                }
            }

            foreach (var kvp in nodeViews)
            {
                grouped.TryGetValue(kvp.Key, out var nodeIssues);
                kvp.Value.SetValidationIssues(nodeIssues);
            }
        }

        public void FocusAndSelectNode(string nodeGuid)
        {
            if (string.IsNullOrEmpty(nodeGuid)) return;
            if (!nodeViews.TryGetValue(nodeGuid, out var view)) return;

            ClearSelection();
            AddToSelection(view);
            FrameSelection();
            onNodeSelected?.Invoke(view);
        }

        public List<InvestigationGraphNodeView> FindMatchingNodes(string query)
        {
            string q = (query ?? "").Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(q)) return new List<InvestigationGraphNodeView>();

            return nodeViews.Values.Where(v =>
                (v.title != null && v.title.ToLowerInvariant().Contains(q)) ||
                (v.NodeData.nodeGuid != null && v.NodeData.nodeGuid.ToLowerInvariant().Contains(q)) ||
                v.NodeData.nodeType.ToString().ToLowerInvariant().Contains(q) ||
                (!string.IsNullOrEmpty(v.NodeData.targetAssetId) && v.NodeData.targetAssetId.ToLowerInvariant().Contains(q))).ToList();
        }

        public void DuplicateSelectedNodes()
        {
            var selectedGuids = selection.OfType<InvestigationGraphNodeView>().Select(n => n.NodeData.nodeGuid).ToList();
            if (selectedGuids.Count == 0) return;

            string json = controller.SerializeNodesForClipboard(selectedGuids);
            var created = controller.PasteFromClipboard(json, new Vector2(40f, 40f));
            if (created.Count > 0)
            {
                RebuildFromGraphSO();
                ClearSelection();
                foreach (var n in created)
                {
                    if (nodeViews.TryGetValue(n.nodeGuid, out var v))
                        AddToSelection(v);
                }
            }
        }

        public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter)
        {
            var compatible = new List<Port>();
            if (startPort?.node is not InvestigationGraphNodeView startNode) return compatible;
            if (startPort.userData is not InvestigationPortTag startTag) return compatible;

            ports.ForEach(candidate =>
            {
                if (candidate == startPort) return;
                if (candidate.direction == startPort.direction) return;
                if (candidate.node is not InvestigationGraphNodeView endNode) return;
                if (candidate.userData is not InvestigationPortTag endTag) return;

                string outGuid = startPort.direction == Direction.Output ? startNode.NodeData.nodeGuid : endNode.NodeData.nodeGuid;
                string outPort = startPort.direction == Direction.Output ? startTag.PortName : endTag.PortName;
                InvestigationPortCategory outCat = startPort.direction == Direction.Output ? startTag.Category : endTag.Category;

                string inGuid = startPort.direction == Direction.Output ? endNode.NodeData.nodeGuid : startNode.NodeData.nodeGuid;
                string inPort = startPort.direction == Direction.Output ? endTag.PortName : startTag.PortName;
                InvestigationPortCategory inCat = startPort.direction == Direction.Output ? endTag.Category : startTag.Category;

                if (InvestigationGraphPortMatrix.CanConnect(controller.Graph, outGuid, outPort, outCat, inGuid, inPort, inCat, out _))
                {
                    compatible.Add(candidate);
                }
            });

            return compatible;
        }

        public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
        {
            base.BuildContextualMenu(evt);
            if (controller.Graph == null) return;

            Vector2 localMouse = contentViewContainer.WorldToLocal(evt.mousePosition);

            foreach (InvestigationNodeType t in Enum.GetValues(typeof(InvestigationNodeType)))
            {
                InvestigationNodeType captured = t;
                evt.menu.AppendAction($"Create Node/{captured}", _ =>
                {
                    var created = controller.AddNode(captured, localMouse);
                    if (created != null)
                    {
                        var view = CreateNodeView(created);
                        ClearSelection();
                        AddToSelection(view);
                        onNodeSelected?.Invoke(view);
                    }
                });
            }

            evt.menu.AppendSeparator();
            evt.menu.AppendAction("Create Sticky Note", _ =>
            {
                var note = controller.AddStickyNote(localMouse);
                if (note != null) CreateStickyNoteView(note);
            });

            var selectedNodes = selection.OfType<InvestigationGraphNodeView>().ToList();
            evt.menu.AppendAction("Group Selected Nodes", _ =>
            {
                var guids = selectedNodes.Select(n => n.NodeData.nodeGuid).ToList();
                var grp = controller.AddGroup(localMouse, "Investigation Group", guids);
                if (grp != null) CreateGroupView(grp);
            }, selectedNodes.Count > 0 ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);

            evt.menu.AppendAction("Duplicate Selected", _ => DuplicateSelectedNodes(),
                selectedNodes.Count > 0 ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);

            evt.menu.AppendSeparator();
            evt.menu.AppendAction("Frame All", _ => FrameAll());
            evt.menu.AppendAction("Frame Selection", _ => FrameSelection());
            evt.menu.AppendAction("Auto Layout", _ =>
            {
                controller.AutoLayout();
                RebuildFromGraphSO();
            });
        }

        private void OnSearchItemSelected(GraphSearchItem item, Vector2 screenMousePos)
        {
            if (controller.Graph == null) return;
            Vector2 localPos = Vector2.zero;
            if (panel != null && panel.visualTree != null)
            {
                Vector2 windowPos = screenMousePos - (getScreenMouseOrigin != null ? Vector2.zero : Vector2.zero);
                localPos = contentViewContainer.WorldToLocal(this.WorldToLocal(windowPos));
            }
            // Offset cleanly near center of view if world transform was zero
            if (float.IsNaN(localPos.x) || float.IsNaN(localPos.y))
                localPos = Vector2.zero;

            switch (item.Kind)
            {
                case GraphSearchEntryKind.Node:
                    var node = controller.AddNode(item.NodeType, localPos);
                    if (node != null)
                    {
                        var view = CreateNodeView(node);
                        ClearSelection();
                        AddToSelection(view);
                        onNodeSelected?.Invoke(view);
                    }
                    break;

                case GraphSearchEntryKind.StickyNote:
                    var note = controller.AddStickyNote(localPos);
                    if (note != null) CreateStickyNoteView(note);
                    break;

                case GraphSearchEntryKind.Group:
                    var guids = selection.OfType<InvestigationGraphNodeView>().Select(n => n.NodeData.nodeGuid).ToList();
                    var grp = controller.AddGroup(localPos, "Group", guids);
                    if (grp != null) CreateGroupView(grp);
                    break;
            }
        }

        private InvestigationGraphNodeView CreateNodeView(InvestigationGraphNodeData data)
        {
            var view = new InvestigationGraphNodeView(data, onNodeSelected, DisplayPreferences);
            nodeViews[data.nodeGuid] = view;
            AddElement(view);
            return view;
        }

        private Edge CreateEdgeView(InvestigationGraphEdgeData edgeData)
        {
            if (!nodeViews.TryGetValue(edgeData.outputNodeGuid, out var outNode) ||
                !nodeViews.TryGetValue(edgeData.inputNodeGuid, out var inNode))
                return null;

            if (!outNode.OutputPorts.TryGetValue(edgeData.outputPortName, out var outPort) ||
                !inNode.InputPorts.TryGetValue(edgeData.inputPortName, out var inPort))
                return null;

            var edge = outPort.ConnectTo(inPort);
            edge.viewDataKey = edgeData.edgeGuid;
            edge.userData = edgeData;
            edgeViews[edgeData.edgeGuid] = edge;
            AddElement(edge);
            return edge;
        }

        private StickyNote CreateStickyNoteView(InvestigationGraphStickyNoteData noteData)
        {
            var note = new StickyNote
            {
                viewDataKey = noteData.noteGuid,
                title = noteData.title,
                contents = noteData.contents
            };
            note.SetPosition(new Rect(noteData.position, noteData.size));
            stickyNoteViews[noteData.noteGuid] = note;
            AddElement(note);
            return note;
        }

        private Group CreateGroupView(InvestigationGraphGroupData groupData)
        {
            var grp = new Group
            {
                viewDataKey = groupData.groupGuid,
                title = groupData.title
            };
            grp.SetPosition(new Rect(groupData.position, new Vector2(300f, 220f)));
            groupViews[groupData.groupGuid] = grp;
            AddElement(grp);

            if (groupData.nodeGuids != null)
            {
                foreach (string guid in groupData.nodeGuids)
                {
                    if (nodeViews.TryGetValue(guid, out var nodeView))
                    {
                        grp.AddElement(nodeView);
                    }
                }
            }
            return grp;
        }

        private GraphViewChange OnGraphViewChanged(GraphViewChange change)
        {
            if (suppressGraphCallbacks || controller.Graph == null)
                return change;

            if (change.movedElements != null)
            {
                foreach (var el in change.movedElements)
                {
                    if (el is InvestigationGraphNodeView nv)
                    {
                        controller.SetNodePosition(nv.NodeData.nodeGuid, nv.GetPosition().position);
                    }
                    else if (el is StickyNote sn)
                    {
                        var data = controller.Graph.stickyNotes.FirstOrDefault(s => s != null && s.noteGuid == sn.viewDataKey);
                        if (data != null)
                        {
                            controller.RecordUndo("Move Sticky Note");
                            Rect r = sn.GetPosition();
                            data.position = r.position;
                            data.size = r.size;
                            EditorUtility.SetDirty(controller.Graph);
                        }
                    }
                    else if (el is Group grp)
                    {
                        var data = controller.Graph.groups.FirstOrDefault(g => g != null && g.groupGuid == grp.viewDataKey);
                        if (data != null)
                        {
                            controller.RecordUndo("Move Graph Group");
                            data.position = grp.GetPosition().position;
                            EditorUtility.SetDirty(controller.Graph);
                        }
                    }
                }
            }

            if (change.edgesToCreate != null)
            {
                var rejected = new List<Edge>();
                foreach (var edge in change.edgesToCreate)
                {
                    if (edge.output?.node is not InvestigationGraphNodeView outNode ||
                        edge.input?.node is not InvestigationGraphNodeView inNode ||
                        edge.output.userData is not InvestigationPortTag outTag ||
                        edge.input.userData is not InvestigationPortTag inTag)
                    {
                        rejected.Add(edge);
                        continue;
                    }

                    if (controller.TryAddEdge(
                        outNode.NodeData.nodeGuid, outTag.PortName, outTag.Category,
                        inNode.NodeData.nodeGuid, inTag.PortName, inTag.Category,
                        out var createdEdge, out string reason))
                    {
                        edge.viewDataKey = createdEdge.edgeGuid;
                        edge.userData = createdEdge;
                        edgeViews[createdEdge.edgeGuid] = edge;
                    }
                    else
                    {
                        rejected.Add(edge);
                        onStatusMessage?.Invoke($"Connection rejected: {reason}");
                    }
                }

                foreach (var rej in rejected)
                    change.edgesToCreate.Remove(rej);
            }

            if (change.elementsToRemove != null)
            {
                foreach (var el in change.elementsToRemove)
                {
                    if (el is Edge edge && edge.userData is InvestigationGraphEdgeData edgeData)
                    {
                        edgeViews.Remove(edgeData.edgeGuid);
                        controller.RemoveEdgeByGuid(edgeData.edgeGuid);
                    }
                    else if (el is InvestigationGraphNodeView nv)
                    {
                        nodeViews.Remove(nv.NodeData.nodeGuid);
                        controller.RemoveNodeAndConnectedEdges(nv.NodeData.nodeGuid);
                    }
                    else if (el is StickyNote sn)
                    {
                        stickyNoteViews.Remove(sn.viewDataKey);
                        controller.RemoveStickyNote(sn.viewDataKey);
                    }
                    else if (el is Group grp)
                    {
                        groupViews.Remove(grp.viewDataKey);
                        controller.RemoveGroup(grp.viewDataKey);
                    }
                }
            }

            return change;
        }

        private void OnViewTransformChanged(GraphView gv)
        {
            if (suppressGraphCallbacks || controller.Graph == null) return;
            controller.SetViewTransform(viewTransform.position, viewTransform.scale);
        }

        private void OnElementsAddedToGroup(Group grp, IEnumerable<GraphElement> elements)
        {
            if (suppressGraphCallbacks || controller.Graph == null) return;
            var data = controller.Graph.groups.FirstOrDefault(g => g != null && g.groupGuid == grp.viewDataKey);
            if (data == null) return;

            controller.RecordUndo("Add Nodes to Group");
            foreach (var el in elements)
            {
                if (el is InvestigationGraphNodeView nv && !data.nodeGuids.Contains(nv.NodeData.nodeGuid))
                    data.nodeGuids.Add(nv.NodeData.nodeGuid);
            }
            EditorUtility.SetDirty(controller.Graph);
        }

        private void OnElementsRemovedFromGroup(Group grp, IEnumerable<GraphElement> elements)
        {
            if (suppressGraphCallbacks || controller.Graph == null) return;
            var data = controller.Graph.groups.FirstOrDefault(g => g != null && g.groupGuid == grp.viewDataKey);
            if (data == null) return;

            controller.RecordUndo("Remove Nodes from Group");
            foreach (var el in elements)
            {
                if (el is InvestigationGraphNodeView nv)
                    data.nodeGuids.Remove(nv.NodeData.nodeGuid);
            }
            EditorUtility.SetDirty(controller.Graph);
        }

        private void OnGroupTitleChanged(Group grp, string newTitle)
        {
            if (suppressGraphCallbacks || controller.Graph == null) return;
            var data = controller.Graph.groups.FirstOrDefault(g => g != null && g.groupGuid == grp.viewDataKey);
            if (data == null) return;

            controller.RecordUndo("Rename Graph Group");
            data.title = newTitle;
            EditorUtility.SetDirty(controller.Graph);
        }

        private void OnStickyNoteChanged(StickyNoteChangeEvent evt)
        {
            if (suppressGraphCallbacks || controller.Graph == null) return;
            if (evt.target is not StickyNote sn) return;
            var data = controller.Graph.stickyNotes.FirstOrDefault(s => s != null && s.noteGuid == sn.viewDataKey);
            if (data == null) return;

            controller.RecordUndo("Edit Sticky Note");
            data.title = sn.title;
            data.contents = sn.contents;
            Rect r = sn.GetPosition();
            data.position = r.position;
            data.size = r.size;
            EditorUtility.SetDirty(controller.Graph);
        }

        private string OnSerializeGraphElements(IEnumerable<GraphElement> elements)
        {
            var guids = elements.OfType<InvestigationGraphNodeView>().Select(n => n.NodeData.nodeGuid).ToList();
            return controller.SerializeNodesForClipboard(guids);
        }

        private bool OnCanPasteSerializedData(string data)
        {
            return !string.IsNullOrEmpty(data) && data.Contains("\"nodes\"");
        }

        private void OnUnserializeAndPaste(string operationName, string data)
        {
            var created = controller.PasteFromClipboard(data, new Vector2(36f, 36f));
            if (created.Count > 0)
            {
                RebuildFromGraphSO();
                ClearSelection();
                foreach (var n in created)
                {
                    if (nodeViews.TryGetValue(n.nodeGuid, out var v))
                        AddToSelection(v);
                }
            }
        }

        private void OnDragUpdated(DragUpdatedEvent evt)
        {
            if (controller.Graph == null) return;
            bool supported = DragAndDrop.objectReferences.Any(o =>
                o is ClueDefinitionSO || o is SuspectDefinitionSO || o is DeductionRuleSO ||
                o is DialogueGroupSO || o is InvestigationProgressionSO);
            if (supported) DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
        }

        private void OnDragPerform(DragPerformEvent evt)
        {
            if (controller.Graph == null) return;
            Vector2 localPos = contentViewContainer.WorldToLocal(evt.mousePosition);
            bool anyCreated = false;
            DragAndDrop.AcceptDrag();

            foreach (var obj in DragAndDrop.objectReferences)
            {
                InvestigationGraphNodeData created = null;
                if (obj is ClueDefinitionSO clue)
                {
                    created = controller.AddNode(InvestigationNodeType.Clue, localPos, clue.displayName);
                    if (created != null) { created.clueAsset = clue; created.targetAssetId = clue.clueId; }
                }
                else if (obj is SuspectDefinitionSO suspect)
                {
                    created = controller.AddNode(InvestigationNodeType.Suspect, localPos, suspect.displayName);
                    if (created != null) { created.suspectAsset = suspect; created.targetAssetId = suspect.suspectId; }
                }
                else if (obj is DeductionRuleSO ded)
                {
                    created = controller.AddNode(InvestigationNodeType.Deduction, localPos, ded.title);
                    if (created != null) { created.deductionAsset = ded; created.targetAssetId = ded.deductionId; }
                }
                else if (obj is DialogueGroupSO dlg)
                {
                    created = controller.AddNode(InvestigationNodeType.Dialogue, localPos, dlg.groupName);
                    if (created != null) { created.dialogueGroupAsset = dlg; created.targetAssetId = dlg.groupId; }
                }
                else if (obj is InvestigationProgressionSO prog)
                {
                    created = controller.AddNode(InvestigationNodeType.Progression, localPos, prog.name);
                    if (created != null) { created.progressionAsset = prog; }
                }

                if (created != null)
                {
                    anyCreated = true;
                    localPos += new Vector2(30f, 30f);
                }
            }

            if (anyCreated)
            {
                EditorUtility.SetDirty(controller.Graph);
                RebuildFromGraphSO();
            }
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Space)
            {
                Vector2 screenPos = getScreenMouseOrigin != null ? getScreenMouseOrigin() : Vector2.zero;
                SearchWindow.Open(new SearchWindowContext(screenPos), searchProvider);
                evt.StopPropagation();
            }
            else if (evt.keyCode == KeyCode.A && !evt.ctrlKey && !evt.commandKey && !evt.shiftKey)
            {
                FrameAll();
                evt.StopPropagation();
            }
        }
    }
}
