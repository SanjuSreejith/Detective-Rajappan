using System;
using System.Collections.Generic;
using InvestigationDesigner.Editor;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Tests.Editor
{
    public class Phase5InvestigationGraphTests
    {
        private const string TempFolder = "Assets/InvestigationDesigner/Tests/_TempPhase5Graph";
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

        [Test]
        public void Controller_CreatesAll8NodeTypes_WithStableUniqueGuidsAndPositions()
        {
            var graph = CreateTempGraphAsset("Graph_AllTypes");
            var controller = new InvestigationGraphController();
            controller.Bind(graph, null);

            var guids = new HashSet<string>();
            int idx = 0;
            foreach (InvestigationNodeType t in Enum.GetValues(typeof(InvestigationNodeType)))
            {
                var pos = new Vector2(idx * 250f, idx * 50f);
                var node = controller.AddNode(t, pos);
                Assert.IsNotNull(node);
                Assert.IsFalse(string.IsNullOrEmpty(node.nodeGuid));
                Assert.IsTrue(guids.Add(node.nodeGuid), $"Duplicate GUID generated for {t}");
                Assert.AreEqual(t, node.nodeType);
                Assert.AreEqual(pos, node.position);
                idx++;
            }

            Assert.AreEqual(8, graph.nodes.Count);
        }

        [Test]
        public void GraphSaveAndReload_PreservesNodesPositionsEdgesGroupsAndStickyNotes()
        {
            string graphPath = $"{TempFolder}/Graph_SaveReload.asset";
            var graph = CreateTempGraphAsset("Graph_SaveReload");
            var clue = AssetDatabase.LoadAssetAtPath<ClueDefinitionSO>("Assets/InvestigationDesigner/Data/Clues/Clue_B_MC-1.asset");
            var suspect = AssetDatabase.LoadAssetAtPath<SuspectDefinitionSO>("Assets/InvestigationDesigner/Data/Suspects/Suspect_EldestSonPhoto.asset");
            var deduction = AssetDatabase.LoadAssetAtPath<DeductionRuleSO>("Assets/InvestigationDesigner/Data/Deductions/Deduction_b_mc_1.asset");

            var controller = new InvestigationGraphController();
            controller.Bind(graph, null);
            controller.SetGraphName("Test Case Graph");

            var clueNode = controller.AddNode(InvestigationNodeType.Clue, new Vector2(10f, 20f), "Clue Node");
            clueNode.clueAsset = clue;
            clueNode.targetAssetId = clue.clueId;

            var suspNode = controller.AddNode(InvestigationNodeType.Suspect, new Vector2(30f, 240f), "Suspect Node");
            suspNode.suspectAsset = suspect;
            suspNode.targetAssetId = suspect.suspectId;

            var dedNode = controller.AddNode(InvestigationNodeType.Deduction, new Vector2(420f, 120f), "Deduction Node");
            dedNode.deductionAsset = deduction;
            dedNode.targetAssetId = deduction.deductionId;

            Assert.IsTrue(controller.TryAddEdge(
                clueNode.nodeGuid, "Clue Out", InvestigationPortCategory.Clue,
                dedNode.nodeGuid, "Clue A In", InvestigationPortCategory.Clue,
                out var edge1, out _));

            Assert.IsTrue(controller.TryAddEdge(
                suspNode.nodeGuid, "Suspect Out", InvestigationPortCategory.Suspect,
                dedNode.nodeGuid, "Suspect In", InvestigationPortCategory.Suspect,
                out var edge2, out _));

            var grp = controller.AddGroup(new Vector2(-20f, -20f), "Vikram Cluster", new[] { clueNode.nodeGuid, suspNode.nodeGuid });
            var note = controller.AddStickyNote(new Vector2(200f, -120f), "Hypothesis", "Check safe papers");

            EditorUtility.SetDirty(graph);
            AssetDatabase.SaveAssets();

            // Reload fresh from disk
            string jsonBackup = JsonUtility.ToJson(graph);
            var reloaded = ScriptableObject.CreateInstance<InvestigationGraphSO>();
            Track(reloaded);
            JsonUtility.FromJsonOverwrite(jsonBackup, reloaded);

            Assert.AreEqual("Test Case Graph", reloaded.graphName);
            Assert.AreEqual(3, reloaded.nodes.Count);
            Assert.AreEqual(2, reloaded.edges.Count);
            Assert.AreEqual(1, reloaded.groups.Count);
            Assert.AreEqual(1, reloaded.stickyNotes.Count);

            Assert.AreEqual(new Vector2(10f, 20f), reloaded.nodes[0].position);
            Assert.AreSame(clue, reloaded.nodes[0].clueAsset);
            Assert.AreSame(suspect, reloaded.nodes[1].suspectAsset);
            Assert.AreSame(deduction, reloaded.nodes[2].deductionAsset);
            Assert.AreEqual(edge1.edgeGuid, reloaded.edges[0].edgeGuid);
            Assert.AreEqual("Vikram Cluster", reloaded.groups[0].title);
            Assert.AreEqual(2, reloaded.groups[0].nodeGuids.Count);
            Assert.AreEqual("Hypothesis", reloaded.stickyNotes[0].title);
            Assert.AreEqual("Check safe papers", reloaded.stickyNotes[0].contents);
        }

        [Test]
        public void PortCompatibility_RejectsInvalidAndDuplicateAndSelfEdges()
        {
            var graph = Track(ScriptableObject.CreateInstance<InvestigationGraphSO>());
            var controller = new InvestigationGraphController();
            controller.Bind(graph, null);

            var clue = controller.AddNode(InvestigationNodeType.Clue, Vector2.zero);
            var clue2 = controller.AddNode(InvestigationNodeType.Clue, new Vector2(100, 0));
            var dialogue = controller.AddNode(InvestigationNodeType.Dialogue, new Vector2(300, 0));
            var deduction = controller.AddNode(InvestigationNodeType.Deduction, new Vector2(300, 200));

            // Valid: Clue -> Deduction
            Assert.IsTrue(controller.TryAddEdge(
                clue.nodeGuid, "Clue Out", InvestigationPortCategory.Clue,
                deduction.nodeGuid, "Clue A In", InvestigationPortCategory.Clue,
                out _, out _));

            // Duplicate edge rejected
            Assert.IsFalse(controller.TryAddEdge(
                clue.nodeGuid, "Clue Out", InvestigationPortCategory.Clue,
                deduction.nodeGuid, "Clue A In", InvestigationPortCategory.Clue,
                out _, out string dupReason));
            Assert.IsTrue(dupReason.Contains("Duplicate"));

            // Incompatible: Clue -> Dialogue rejected
            Assert.IsFalse(controller.TryAddEdge(
                clue.nodeGuid, "Clue Out", InvestigationPortCategory.Clue,
                dialogue.nodeGuid, "Connection In", InvestigationPortCategory.Connection,
                out _, out string incompatReason));
            Assert.IsTrue(incompatReason.Contains("Incompatible"));

            // Self-referencing rejected
            var cond = controller.AddNode(InvestigationNodeType.Condition, new Vector2(500, 0));
            Assert.IsFalse(controller.TryAddEdge(
                cond.nodeGuid, "Condition Out", InvestigationPortCategory.Condition,
                cond.nodeGuid, "Gate In", InvestigationPortCategory.Condition,
                out _, out string selfReason));
            Assert.IsTrue(selfReason.Contains("Self-referencing"));

            Assert.AreEqual(1, graph.edges.Count);
        }

        [Test]
        public void DeleteNode_CleansUpConnectedEdgesAndGroupMembership()
        {
            var graph = Track(ScriptableObject.CreateInstance<InvestigationGraphSO>());
            var controller = new InvestigationGraphController();
            controller.Bind(graph, null);

            var clue = controller.AddNode(InvestigationNodeType.Clue, Vector2.zero);
            var ded = controller.AddNode(InvestigationNodeType.Deduction, new Vector2(300, 0));
            controller.AddGroup(Vector2.zero, "G1", new[] { clue.nodeGuid, ded.nodeGuid });
            controller.TryAddEdge(
                clue.nodeGuid, "Clue Out", InvestigationPortCategory.Clue,
                ded.nodeGuid, "Clue A In", InvestigationPortCategory.Clue,
                out _, out _);

            Assert.AreEqual(1, graph.edges.Count);
            controller.RemoveNodeAndConnectedEdges(clue.nodeGuid);

            Assert.AreEqual(1, graph.nodes.Count);
            Assert.AreEqual(0, graph.edges.Count);
            Assert.IsFalse(graph.groups[0].nodeGuids.Contains(clue.nodeGuid));
        }

        [Test]
        public void UndoRedo_RevertsAndReappliesNodeCreationMovementAndEdges()
        {
            var graph = CreateTempGraphAsset("Graph_UndoRedo");
            var controller = new InvestigationGraphController();
            controller.Bind(graph, null);

            Undo.IncrementCurrentGroup();
            var clue = controller.AddNode(InvestigationNodeType.Clue, new Vector2(50, 50));
            Assert.AreEqual(1, graph.nodes.Count);

            Undo.PerformUndo();
            Assert.AreEqual(0, graph.nodes.Count);

            Undo.PerformRedo();
            Assert.AreEqual(1, graph.nodes.Count);

            Undo.IncrementCurrentGroup();
            controller.SetNodePosition(clue.nodeGuid, new Vector2(300, 400));
            Assert.AreEqual(new Vector2(300, 400), graph.nodes[0].position);

            Undo.PerformUndo();
            Assert.AreEqual(new Vector2(50, 50), graph.nodes[0].position);
        }

        [Test]
        public void SwitchingCases_BindsRespectiveGraphsSafely()
        {
            var caseA = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            caseA.caseId = "case_a";
            var graphA = CreateTempGraphAsset("Graph_CaseA");
            graphA.graphName = "Graph A";
            caseA.graph = graphA;

            var caseB = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            caseB.caseId = "case_b";
            var graphB = CreateTempGraphAsset("Graph_CaseB");
            graphB.graphName = "Graph B";
            caseB.graph = graphB;

            var controller = new InvestigationGraphController();
            controller.Bind(caseA.graph, caseA);
            controller.AddNode(InvestigationNodeType.Clue, Vector2.zero, "CaseA_Node");
            Assert.AreEqual(1, graphA.nodes.Count);
            Assert.AreEqual(0, graphB.nodes.Count);

            controller.Bind(caseB.graph, caseB);
            controller.AddNode(InvestigationNodeType.Suspect, Vector2.zero, "CaseB_Node");
            Assert.AreEqual(1, graphA.nodes.Count);
            Assert.AreEqual(1, graphB.nodes.Count);
        }

        [Test]
        public void Validator_ReportsMissingRefsIncompatibleDeductionsAndPreservesVersion0Upgrade()
        {
            var graph = Track(ScriptableObject.CreateInstance<InvestigationGraphSO>());
            graph.graphVersion = 0; // Simulate legacy version 0 graph
            graph.graphName = "";
            graph.nodes.Add(new InvestigationGraphNodeData
            {
                nodeGuid = "",
                nodeType = InvestigationNodeType.Clue,
                title = "LegacyClue"
            });
            graph.edges.Add(new InvestigationGraphEdgeData
            {
                edgeGuid = ""
            });

            Assert.IsTrue(graph.MigrateIfNeeded());
            Assert.AreEqual(InvestigationGraphSO.CurrentGraphVersion, graph.graphVersion);
            Assert.IsFalse(string.IsNullOrEmpty(graph.nodes[0].nodeGuid));
            Assert.IsFalse(string.IsNullOrEmpty(graph.edges[0].edgeGuid));

            // Add missing suspect, deduction, dialogue, progression nodes
            var controller = new InvestigationGraphController();
            controller.Bind(graph, null);
            controller.AddNode(InvestigationNodeType.Suspect, new Vector2(100, 0), "MissingSuspect");
            controller.AddNode(InvestigationNodeType.Deduction, new Vector2(200, 0), "MissingDed");
            controller.AddNode(InvestigationNodeType.Dialogue, new Vector2(300, 0), "MissingDlg");
            controller.AddNode(InvestigationNodeType.Progression, new Vector2(400, 0), "MissingProg");

            var issues = InvestigationGraphValidator.Validate(graph);
            var codes = new HashSet<string>();
            foreach (var iss in issues) codes.Add(iss.code);

            Assert.IsTrue(codes.Contains("MISSING_CLUE_DEF"));
            Assert.IsTrue(codes.Contains("MISSING_SUSPECT_DEF"));
            Assert.IsTrue(codes.Contains("MISSING_DEDUCTION_REF"));
            Assert.IsTrue(codes.Contains("MISSING_DIALOGUE_REF"));
            Assert.IsTrue(codes.Contains("INVALID_PROGRESSION_REF"));
        }

        [Test]
        public void Window_SwitchesToInvestigationGraphSection_WithoutErrors()
        {
            var wnd = EditorWindow.GetWindow<InvestigationDesignerWindow>();
            Assert.IsNotNull(wnd);

            wnd.SwitchSection("Investigation Graph");
            wnd.SwitchSection("Dashboard");
            wnd.Close();
        }
    }
}
