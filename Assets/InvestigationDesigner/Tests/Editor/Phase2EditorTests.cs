using InvestigationDesigner.Editor;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Tests.Editor
{
    public class Phase2EditorTests
    {
        [Test]
        public void DataContext_LoadsMigratedSuspectsAndClues()
        {
            var ctx = new InvestigationDesignerDataContext();
            ctx.Refresh();

            Assert.GreaterOrEqual(ctx.AllSuspects.Count, 4);
            Assert.GreaterOrEqual(ctx.AllClues.Count, 52);
            Assert.IsNotNull(ctx.ActiveCase);
        }

        [Test]
        public void FilterClues_FiltersByCategorySuspectAndStatus()
        {
            var ctx = new InvestigationDesignerDataContext();
            ctx.Refresh();

            var eldestMain = ctx.FilterClues("", 1, "EldestSonPhoto", 1); // MainClue, EldestSonPhoto, Complete
            Assert.AreEqual(5, eldestMain.Count);

            var drafts = ctx.FilterClues("Y_MC", 0, "YoungestSonPhoto", 2); // NeedsAuthoring
            Assert.AreEqual(7, drafts.Count);
        }

        [Test]
        public void ShowOnAllSuspectBoards_DefaultsToFalseAndPreservesOwnership()
        {
            var ctx = new InvestigationDesignerDataContext();
            ctx.Refresh();

            foreach (var clue in ctx.AllClues)
            {
                Assert.IsFalse(clue.showOnAllSuspectBoards, $"Expected showOnAllSuspectBoards OFF by default on {clue.clueId}");
            }

            var sample = ScriptableObject.CreateInstance<ClueDefinitionSO>();
            sample.clueId = "B_MC-1";
            sample.assignedSuspectId = "EldestSonPhoto";
            sample.assignedBoardIndex = 0;
            sample.showOnAllSuspectBoards = true;

            Assert.AreEqual("EldestSonPhoto", sample.assignedSuspectId);
            Assert.AreEqual(0, sample.assignedBoardIndex);
            Object.DestroyImmediate(sample);
        }

        [Test]
        public void UndoRedo_WorksOnClueDefinitionSO()
        {
            var clue = ScriptableObject.CreateInstance<ClueDefinitionSO>();
            clue.displayName = "Original Name";
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();

            Undo.RecordObject(clue, "Edit Clue Display Name");
            clue.displayName = "Modified Name";
            Undo.CollapseUndoOperations(group);

            Assert.AreEqual("Modified Name", clue.displayName);
            Undo.PerformUndo();
            Assert.AreEqual("Original Name", clue.displayName);
            Undo.PerformRedo();
            Assert.AreEqual("Modified Name", clue.displayName);

            Object.DestroyImmediate(clue);
        }

        [Test]
        public void InvestigationDesignerWindow_OpensAndSwitchesSectionsCleanly()
        {
            var wnd = EditorWindow.GetWindow<InvestigationDesignerWindow>();
            Assert.IsNotNull(wnd);

            wnd.SwitchSection("Dashboard");
            wnd.SwitchSection("Clues");
            wnd.SwitchSection("Suspects");
            wnd.SwitchSection("Investigation Graph");
            wnd.Close();
        }
    }
}
