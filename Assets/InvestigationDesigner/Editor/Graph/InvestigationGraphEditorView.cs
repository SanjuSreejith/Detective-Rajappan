using System;
using System.Collections.Generic;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace InvestigationDesigner.Editor
{
    /// <summary>
    /// Top-level Investigation Graph tab inside InvestigationDesignerWindow.
    /// </summary>
    public class InvestigationGraphEditorView : VisualElement, IDisposable
    {
        private readonly InvestigationDesignerDataContext context;
        private readonly Func<Vector2> getWindowCenterScreenPos;
        private readonly Action<DeductionRuleSO> onOpenInDeductionDesigner;
        private readonly InvestigationGraphController controller = new InvestigationGraphController();

        private InvestigationGraphView graphView;
        private InvestigationGraphNodeInspector nodeInspector;
        private ObjectField graphAssetField;
        private TextField graphNameField;
        private TextField searchField;
        private Toggle showDescriptionsToggle;
        private Label statusLabel;
        private VisualElement emptyStateBox;
        private TwoPaneSplitView mainSplit;

        private List<InvestigationGraphNodeView> searchMatches = new List<InvestigationGraphNodeView>();
        private int searchMatchIndex = 0;

        public InvestigationGraphEditorView(
            InvestigationDesignerDataContext context,
            Func<Vector2> getWindowCenterScreenPos,
            Action<DeductionRuleSO> onOpenInDeductionDesigner = null)
        {
            this.context = context;
            this.getWindowCenterScreenPos = getWindowCenterScreenPos;
            this.onOpenInDeductionDesigner = onOpenInDeductionDesigner;
            style.flexGrow = 1;
            style.flexDirection = FlexDirection.Column;

            controller.OnGraphMutated += OnGraphMutated;

            BuildToolbar();
            BuildWorkspace();
            BindActiveCaseGraph();
        }

        public void Dispose()
        {
            controller.OnGraphMutated -= OnGraphMutated;
            graphView?.Dispose();
        }

        public void BindActiveCaseGraph()
        {
            InvestigationGraphSO targetGraph = context.ActiveCase != null ? context.ActiveCase.graph : null;
            controller.Bind(targetGraph, context.ActiveCase);
            RefreshAllUI();
        }

        public void RefreshFromUndoRedo()
        {
            controller.Bind(controller.Graph, context.ActiveCase);
            RefreshAllUI();
        }

        private void BuildToolbar()
        {
            var bar1 = new VisualElement();
            bar1.AddToClassList("id-toolbar");
            bar1.style.flexWrap = Wrap.Wrap;
            bar1.style.height = StyleKeyword.Auto;
            bar1.style.paddingTop = 4;
            bar1.style.paddingBottom = 4;

            graphAssetField = new ObjectField("Graph")
            {
                objectType = typeof(InvestigationGraphSO),
                allowSceneObjects = false
            };
            graphAssetField.style.width = 230;
            graphAssetField.RegisterValueChangedCallback(evt =>
            {
                var chosen = evt.newValue as InvestigationGraphSO;
                if (context.ActiveCase != null && chosen != context.ActiveCase.graph)
                {
                    Undo.RecordObject(context.ActiveCase, "Assign Case Graph");
                    context.ActiveCase.graph = chosen;
                    EditorUtility.SetDirty(context.ActiveCase);
                }
                controller.Bind(chosen, context.ActiveCase);
                RefreshAllUI();
            });
            bar1.Add(graphAssetField);

            graphNameField = new TextField { label = "" };
            graphNameField.style.width = 160;
            graphNameField.tooltip = "Graph Name";
            graphNameField.RegisterValueChangedCallback(evt => controller.SetGraphName(evt.newValue));
            bar1.Add(graphNameField);

            bar1.Add(new Button(() =>
            {
                controller.CreateGraphAssetForCase(context.ActiveCase);
                RefreshAllUI();
            })
            { text = "+ New Graph" });

            bar1.Add(new Button(() =>
            {
                if (controller.Graph == null)
                    controller.CreateGraphAssetForCase(context.ActiveCase);
                controller.PopulateFromActiveCase();
                RefreshAllUI();
                graphView?.FrameAll();
            })
            { text = "Populate From Case" });

            bar1.Add(new Button(() =>
            {
                if (controller.Graph != null)
                {
                    EditorUtility.SetDirty(controller.Graph);
                    AssetDatabase.SaveAssets();
                    SetStatus("Graph saved.");
                }
            })
            { text = "Save" });

            bar1.Add(new Button(() => Undo.PerformUndo()) { text = "Undo" });
            bar1.Add(new Button(() => Undo.PerformRedo()) { text = "Redo" });
            bar1.Add(new Button(() => { controller.AutoLayout(); RefreshAllUI(); graphView?.FrameAll(); }) { text = "Auto Layout" });
            bar1.Add(new Button(() => graphView?.FrameAll()) { text = "Frame All" });

            bar1.Add(new Button(() =>
            {
                if (graphView == null) return;
                Vector3 pos = graphView.viewTransform.position;
                Vector3 sc = graphView.viewTransform.scale * 1.15f;
                sc.x = Mathf.Clamp(sc.x, 0.25f, 2.0f);
                sc.y = Mathf.Clamp(sc.y, 0.25f, 2.0f);
                graphView.UpdateViewTransform(pos, sc);
            })
            { text = "Zoom +" });

            bar1.Add(new Button(() =>
            {
                if (graphView == null) return;
                Vector3 pos = graphView.viewTransform.position;
                Vector3 sc = graphView.viewTransform.scale * 0.85f;
                sc.x = Mathf.Clamp(sc.x, 0.25f, 2.0f);
                sc.y = Mathf.Clamp(sc.y, 0.25f, 2.0f);
                graphView.UpdateViewTransform(pos, sc);
            })
            { text = "Zoom -" });

            bar1.Add(new Button(() =>
            {
                if (graphView != null)
                    graphView.SetMiniMapVisible(!graphView.IsMiniMapVisible());
            })
            { text = "MiniMap" });

            showDescriptionsToggle = new Toggle("Show Descriptions")
            {
                value = false,
                tooltip = "Globally show or hide node descriptions without overwriting individual node expand/collapse preferences."
            };
            showDescriptionsToggle.style.marginLeft = 6;
            showDescriptionsToggle.RegisterValueChangedCallback(evt =>
            {
                graphView?.SetGlobalShowDescriptions(evt.newValue);
            });
            bar1.Add(showDescriptionsToggle);

            searchField = new TextField { label = "" };
            searchField.style.width = 140;
            searchField.tooltip = "Search nodes by name, ID, or type";
            searchField.RegisterValueChangedCallback(evt =>
            {
                searchMatches = graphView != null ? graphView.FindMatchingNodes(evt.newValue) : new List<InvestigationGraphNodeView>();
                searchMatchIndex = 0;
                if (searchMatches.Count > 0)
                    graphView.FocusAndSelectNode(searchMatches[0].NodeData.nodeGuid);
            });
            bar1.Add(searchField);

            bar1.Add(new Button(() =>
            {
                if (searchMatches.Count == 0) return;
                searchMatchIndex = (searchMatchIndex + 1) % searchMatches.Count;
                graphView?.FocusAndSelectNode(searchMatches[searchMatchIndex].NodeData.nodeGuid);
            })
            { text = "Next Match" });

            statusLabel = new Label("") { style = { fontSize = 10.5f, color = new Color(1f, 0.82f, 0.4f), marginLeft = 8 } };
            bar1.Add(statusLabel);

            Add(bar1);
        }

        private void BuildWorkspace()
        {
            emptyStateBox = new VisualElement();
            emptyStateBox.AddToClassList("id-card-box");
            emptyStateBox.style.marginLeft = 24;
            emptyStateBox.style.marginRight = 24;
            emptyStateBox.style.marginTop = 24;
            emptyStateBox.Add(new Label("No Investigation Graph Assigned")
            {
                style = { fontSize = 15, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6 }
            });
            emptyStateBox.Add(new Label("Create a new InvestigationGraphSO for the active case or assign an existing graph asset above.")
            {
                style = { color = new Color(0.75f, 0.75f, 0.75f), marginBottom = 8 }
            });
            emptyStateBox.Add(new Button(() =>
            {
                controller.CreateGraphAssetForCase(context.ActiveCase);
                controller.PopulateFromActiveCase();
                RefreshAllUI();
                graphView?.FrameAll();
            })
            { text = "Create & Populate Graph From Active Case" });
            Add(emptyStateBox);

            mainSplit = new TwoPaneSplitView(1, 310, TwoPaneSplitViewOrientation.Horizontal);
            mainSplit.style.flexGrow = 1;

            graphView = new InvestigationGraphView(
                controller,
                nodeView => nodeInspector?.InspectNode(nodeView?.NodeData),
                SetStatus,
                getWindowCenterScreenPos);

            nodeInspector = new InvestigationGraphNodeInspector(
                controller,
                nodeGuid =>
                {
                    graphView?.RefreshNodeView(nodeGuid);
                    RunValidation();
                },
                nodeGuid => graphView?.FocusAndSelectNode(nodeGuid),
                onOpenInDeductionDesigner);

            mainSplit.Add(graphView);
            mainSplit.Add(nodeInspector);
            Add(mainSplit);
        }

        private void RefreshAllUI()
        {
            bool hasGraph = controller.Graph != null;
            emptyStateBox.style.display = hasGraph ? DisplayStyle.None : DisplayStyle.Flex;
            mainSplit.style.display = hasGraph ? DisplayStyle.Flex : DisplayStyle.None;

            graphAssetField?.SetValueWithoutNotify(controller.Graph);
            graphNameField?.SetValueWithoutNotify(hasGraph ? controller.Graph.graphName : "");
            graphNameField?.SetEnabled(hasGraph);
            showDescriptionsToggle?.SetValueWithoutNotify(graphView?.DisplayPreferences?.GlobalShowDescriptions ?? false);

            if (hasGraph)
            {
                graphView.RebuildFromGraphSO();
                RunValidation();
            }
            else
            {
                nodeInspector?.InspectNode(null);
            }
        }

        private void OnGraphMutated()
        {
            RunValidation();
        }

        private void RunValidation()
        {
            if (controller.Graph == null) return;
            var issues = InvestigationGraphValidator.Validate(controller.Graph, context.ActiveCase);
            graphView?.ApplyValidationIssues(issues);
            nodeInspector?.RefreshValidation(issues);
        }

        public bool FocusNodeForDeduction(DeductionRuleSO rule)
        {
            if (rule == null || controller.Graph == null) return false;
            var node = controller.Graph.nodes.Find(n =>
                n != null && n.nodeType == InvestigationNodeType.Deduction &&
                (n.deductionAsset == rule || (!string.IsNullOrEmpty(rule.deductionId) && n.targetAssetId == rule.deductionId)));
            if (node == null) return false;

            graphView?.FocusAndSelectNode(node.nodeGuid);
            nodeInspector?.InspectNode(node);
            SetStatus($"Focused deduction node '{node.title}'.");
            return true;
        }

        private void SetStatus(string msg)
        {
            if (statusLabel != null)
                statusLabel.text = msg ?? "";
        }
    }
}
