using System;
using System.Collections.Generic;
using InvestigationDesigner.Editor;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace InvestigationDesigner.Tests.Editor
{
    public class PhaseGraphLabelsAndDescriptionsTests
    {
        private const string TempFolder = "Assets/InvestigationDesigner/Tests/_TempPhaseGraphLabels";
        private readonly List<UnityEngine.Object> tempMemoryObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in tempMemoryObjects)
            {
                if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
            tempMemoryObjects.Clear();

            if (AssetDatabase.IsValidFolder(TempFolder))
            {
                AssetDatabase.DeleteAsset(TempFolder);
                AssetDatabase.Refresh();
            }
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            tempMemoryObjects.Add(obj);
            return obj;
        }

        private InvestigationGraphSO CreateTempGraphAsset(string fileName)
        {
            CluePrefabRegistryUtility.EnsureFolderExists(TempFolder);
            string path = $"{TempFolder}/{fileName}.asset";
            var g = ScriptableObject.CreateInstance<InvestigationGraphSO>();
            AssetDatabase.CreateAsset(g, path);
            return g;
        }

        private DeductionRuleSO CreateTempDeduction(string id, string title, string description)
        {
            var rule = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            rule.deductionId = id;
            rule.title = title;
            rule.description = description;
            return rule;
        }

        private InvestigationGraphNodeData CreateDeductionNodeData(string guid, DeductionRuleSO rule, string nodeTitle = "Deduction")
        {
            return new InvestigationGraphNodeData
            {
                nodeGuid = guid,
                nodeType = InvestigationNodeType.Deduction,
                title = nodeTitle,
                deductionAsset = rule,
                position = new Vector2(100, 100)
            };
        }

        // 1. Deduction title displayed as primary label (+ fallbacks)
        [Test]
        public void DeductionNode_DisplaysRuleTitleAsPrimaryLabel_WithFallbackWhenEmpty()
        {
            var ruleWithTitle = CreateTempDeduction("ded_001", "Broken Alibi", "Suspect lied about timing.");
            var nodeWithTitle = new InvestigationGraphNodeView(CreateDeductionNodeData("g1", ruleWithTitle), null);

            Assert.AreEqual("Broken Alibi", nodeWithTitle.PrimaryTitleText);
            Assert.IsTrue(nodeWithTitle.title.Contains("Broken Alibi"));

            var ruleWithoutTitle = CreateTempDeduction("ded_002", "", "Some description");
            var nodeWithoutTitle = new InvestigationGraphNodeView(CreateDeductionNodeData("g2", ruleWithoutTitle, "Deduction"), null);
            Assert.AreEqual("ded_002", nodeWithoutTitle.PrimaryTitleText);

            var ruleWithNoTitleOrId = CreateTempDeduction("", "", "");
            var nodeFallback = new InvestigationGraphNodeView(CreateDeductionNodeData("g3", ruleWithNoTitleOrId, "Deduction"), null);
            Assert.AreEqual("Untitled Deduction", nodeFallback.PrimaryTitleText);
        }

        // 2. Description appears when enabled
        [Test]
        public void DeductionNode_DescriptionAppearsWhenEnabled()
        {
            var prefs = new InvestigationGraphDisplayPreferences();
            var rule = CreateTempDeduction("ded_003", "Forged Signature", "Ink does not match 1998 records.");
            var nodeView = new InvestigationGraphNodeView(CreateDeductionNodeData("g1", rule), null, prefs);

            prefs.SetGlobalShowDescriptions(true);
            nodeView.RefreshContent();

            Assert.IsTrue(nodeView.IsDescriptionVisible);
            Assert.AreEqual("Ink does not match 1998 records.", nodeView.DisplayedDescriptionText);
        }

        // 3. Description hidden by default
        [Test]
        public void DeductionNode_DescriptionIsHiddenByDefault()
        {
            var prefs = new InvestigationGraphDisplayPreferences();
            var rule = CreateTempDeduction("ded_004", "Hidden Motive", "Financial debt discovered.");
            var nodeView = new InvestigationGraphNodeView(CreateDeductionNodeData("g1", rule), null, prefs);

            Assert.IsFalse(prefs.GlobalShowDescriptions);
            Assert.IsFalse(nodeView.IsDescriptionVisible);
        }

        // 4. Global show/hide works across graph view
        [Test]
        public void GraphView_GlobalShowAndHideDescriptions_UpdatesAllSupportedNodes()
        {
            var graph = CreateTempGraphAsset("Graph_GlobalDesc");
            var controller = new InvestigationGraphController();
            controller.Bind(graph, null);

            var n1 = controller.AddNode(InvestigationNodeType.Deduction, new Vector2(100, 100));
            n1.deductionAsset = CreateTempDeduction("ded_a", "Deduction A", "Description A");
            var n2 = controller.AddNode(InvestigationNodeType.Deduction, new Vector2(400, 100));
            n2.deductionAsset = CreateTempDeduction("ded_b", "Deduction B", "Description B");

            var graphView = new InvestigationGraphView(controller, null, null, null);
            var v1 = graphView.GetNodeView(n1.nodeGuid);
            var v2 = graphView.GetNodeView(n2.nodeGuid);

            Assert.IsFalse(v1.IsDescriptionVisible);
            Assert.IsFalse(v2.IsDescriptionVisible);

            graphView.SetGlobalShowDescriptions(true);
            Assert.IsTrue(v1.IsDescriptionVisible);
            Assert.IsTrue(v2.IsDescriptionVisible);

            graphView.SetGlobalShowDescriptions(false);
            Assert.IsFalse(v1.IsDescriptionVisible);
            Assert.IsFalse(v2.IsDescriptionVisible);
        }

        // 5. Individual expansion works independently
        [Test]
        public void DeductionNode_IndividualExpansionWorksIndependently()
        {
            var prefs = new InvestigationGraphDisplayPreferences();
            var r1 = CreateTempDeduction("ded_1", "Title 1", "Desc 1");
            var r2 = CreateTempDeduction("ded_2", "Title 2", "Desc 2");

            var v1 = new InvestigationGraphNodeView(CreateDeductionNodeData("g1", r1), null, prefs);
            var v2 = new InvestigationGraphNodeView(CreateDeductionNodeData("g2", r2), null, prefs);

            v1.ToggleDescription();

            Assert.IsTrue(v1.IsDescriptionVisible);
            Assert.IsFalse(v2.IsDescriptionVisible);
        }

        // 6. Global hiding preserves individual preferences
        [Test]
        public void GlobalHide_PreservesIndividualNodePreferences_WhenRestored()
        {
            var prefs = new InvestigationGraphDisplayPreferences();
            var r1 = CreateTempDeduction("ded_1", "Title 1", "Desc 1");
            var r2 = CreateTempDeduction("ded_2", "Title 2", "Desc 2");

            var v1 = new InvestigationGraphNodeView(CreateDeductionNodeData("g1", r1), null, prefs);
            var v2 = new InvestigationGraphNodeView(CreateDeductionNodeData("g2", r2), null, prefs);

            // Enable globally, then collapse v2 individually and keep v1 expanded
            prefs.SetGlobalShowDescriptions(true);
            v1.RefreshContent();
            v2.RefreshContent();
            Assert.IsTrue(v1.IsDescriptionVisible);
            Assert.IsTrue(v2.IsDescriptionVisible);

            v2.ToggleDescription(); // collapse v2 -> individual preference false
            Assert.IsTrue(v1.IsDescriptionVisible);
            Assert.IsFalse(v2.IsDescriptionVisible);

            // Global hide temporarily collapses everything
            prefs.SetGlobalShowDescriptions(false);
            v1.RefreshContent();
            v2.RefreshContent();
            Assert.IsFalse(v1.IsDescriptionVisible);
            Assert.IsFalse(v2.IsDescriptionVisible);

            // Re-enabling global show restores individual preferences (v2 stays collapsed, v1 visible)
            prefs.SetGlobalShowDescriptions(true);
            v1.RefreshContent();
            v2.RefreshContent();
            Assert.IsTrue(v1.IsDescriptionVisible);
            Assert.IsFalse(v2.IsDescriptionVisible);
        }

        // 7. Empty descriptions are handled cleanly
        [Test]
        public void DeductionNode_EmptyDescription_IsHandledCleanly()
        {
            var prefs = new InvestigationGraphDisplayPreferences();
            prefs.SetGlobalShowDescriptions(true);

            var rule = CreateTempDeduction("ded_empty", "Empty Desc Deduction", "   \n  ");
            var nodeView = new InvestigationGraphNodeView(CreateDeductionNodeData("g1", rule), null, prefs);

            Assert.IsFalse(nodeView.IsDescriptionVisible);
            Assert.AreEqual(string.Empty, nodeView.DisplayedDescriptionText);
        }

        // 8. Long and multiline descriptions wrap and clamp height without breaking ports
        [Test]
        public void DeductionNode_LongAndMultilineDescription_WrapsAndClampsHeight()
        {
            var prefs = new InvestigationGraphDisplayPreferences();
            prefs.SetGlobalShowDescriptions(true);

            string longText = "Line 1: Suspect entered at 21:00.\nLine 2: Security camera flickered.\n" +
                              new string('A', 400);
            var rule = CreateTempDeduction("ded_long", "Long Deduction", longText);
            var nodeView = new InvestigationGraphNodeView(CreateDeductionNodeData("g1", rule), null, prefs);

            Assert.IsTrue(nodeView.IsDescriptionVisible);
            Assert.AreEqual(longText, nodeView.DisplayedDescriptionText);

            var descLabel = nodeView.Q<Label>("description-text");
            var descContainer = nodeView.Q<VisualElement>("description-container");
            Assert.IsNotNull(descLabel);
            Assert.IsNotNull(descContainer);
            Assert.AreEqual(WhiteSpace.Normal, descLabel.resolvedStyle.whiteSpace == WhiteSpace.Normal ? WhiteSpace.Normal : descLabel.style.whiteSpace.value);
            Assert.AreEqual(Overflow.Hidden, descContainer.style.overflow.value);
            Assert.Greater(descContainer.style.maxHeight.value.value, 0f);
            Assert.Greater(nodeView.inputContainer.childCount, 0);
            Assert.Greater(nodeView.outputContainer.childCount, 0);
        }

        // 9. Asset title and description changes refresh the node
        [Test]
        public void GraphView_AssetTitleAndDescriptionChanges_RefreshNodeView()
        {
            var graph = CreateTempGraphAsset("Graph_Refresh");
            var controller = new InvestigationGraphController();
            controller.Bind(graph, null);

            var rule = CreateTempDeduction("ded_ref", "Initial Title", "Initial Desc");
            var nodeData = controller.AddNode(InvestigationNodeType.Deduction, new Vector2(150, 150));
            nodeData.deductionAsset = rule;

            var graphView = new InvestigationGraphView(controller, null, null, null);
            graphView.SetGlobalShowDescriptions(true);

            var nodeView = graphView.GetNodeView(nodeData.nodeGuid);
            Assert.AreEqual("Initial Title", nodeView.PrimaryTitleText);
            Assert.AreEqual("Initial Desc", nodeView.DisplayedDescriptionText);

            rule.title = "Updated Deduction Title";
            rule.description = "Updated multi-line\ndescription text.";
            graphView.RefreshNodeView(nodeData.nodeGuid);

            Assert.AreEqual("Updated Deduction Title", nodeView.PrimaryTitleText);
            Assert.AreEqual("Updated multi-line\ndescription text.", nodeView.DisplayedDescriptionText);
        }

        // 10. Existing graph serialization & connections remain intact
        [Test]
        public void DisplayPreferences_DoNotMutateGraphSerializationOrConnections()
        {
            var graph = CreateTempGraphAsset("Graph_Serialization");
            var controller = new InvestigationGraphController();
            controller.Bind(graph, null);

            var clue = controller.AddNode(InvestigationNodeType.Clue, new Vector2(50, 100));
            var ded = controller.AddNode(InvestigationNodeType.Deduction, new Vector2(300, 100));
            ded.deductionAsset = CreateTempDeduction("ded_ser", "Serialized Deduction", "Preserved description");
            Assert.IsTrue(controller.TryAddEdge(clue.nodeGuid, "Clue Out", InvestigationPortCategory.Clue, ded.nodeGuid, "Clue A In", InvestigationPortCategory.Clue, out _, out _));

            int nodeCountBefore = graph.nodes.Count;
            int edgeCountBefore = graph.edges.Count;
            string dedIdBefore = ded.deductionAsset.deductionId;

            var graphView = new InvestigationGraphView(controller, null, null, null);
            graphView.SetGlobalShowDescriptions(true);
            graphView.GetNodeView(ded.nodeGuid)?.ToggleDescription();
            graphView.SetGlobalShowDescriptions(false);

            Assert.AreEqual(nodeCountBefore, graph.nodes.Count);
            Assert.AreEqual(edgeCountBefore, graph.edges.Count);
            Assert.AreEqual(dedIdBefore, ded.deductionAsset.deductionId);
            Assert.AreEqual(clue.nodeGuid, graph.edges[0].outputNodeGuid);
            Assert.AreEqual(ded.nodeGuid, graph.edges[0].inputNodeGuid);
        }

        // 11. Graph inspector displays collapsible Narrative & Descriptions section cleanly
        [Test]
        public void GraphInspector_ShowsDeductionNarrativeAndDiaryEntry()
        {
            var graph = CreateTempGraphAsset("Graph_InspectorNarrative");
            var controller = new InvestigationGraphController();
            controller.Bind(graph, null);

            var rule = CreateTempDeduction("ded_nar", "Adoption Papers", "");
            rule.deductionNarrative = "VIKRAM'S BOARD: Adoption papers confirm Akhil is not biological.";
            rule.diaryEntry = "<color=#7EC8A0>VIKRAM'S BOARD:</color> Adoption papers confirm Akhil is not biological.";

            var nodeData = controller.AddNode(InvestigationNodeType.Deduction, new Vector2(100, 100));
            nodeData.deductionAsset = rule;

            var inspector = new InvestigationGraphNodeInspector(controller, null, null);
            inspector.InspectNode(nodeData);

            var foldout = inspector.Q<Foldout>("narrative-foldout");
            Assert.IsNotNull(foldout);
            Assert.IsFalse(foldout.value); // Hidden by default

            // Empty description is omitted cleanly
            Assert.IsNull(inspector.Q<Label>("full-description-text"));

            foldout.value = true;
            var narrativeLabel = inspector.Q<Label>("deduction-narrative-text");
            var diaryLabel = inspector.Q<Label>("diary-entry-text");

            Assert.IsNotNull(narrativeLabel);
            Assert.AreEqual(rule.deductionNarrative, narrativeLabel.text);
            Assert.IsNotNull(diaryLabel);
            Assert.AreEqual(rule.diaryEntry, diaryLabel.text);
            Assert.IsTrue(diaryLabel.enableRichText);
        }
    }
}
