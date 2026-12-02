using System;
using System.Collections.Generic;
using System.Linq;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace InvestigationDesigner.Editor
{
    /// <summary>
    /// Phase 9 Investigation Progression &amp; Victory Designer inside InvestigationDesignerWindow:
    /// - Stage Browser (add/remove/reorder stages)
    /// - Stage Inspector (conditions, required clues/deductions/suspects, transitions, dialogue/event triggers)
    /// - Victory Configuration Editor
    /// - Non-Destructive Progression &amp; Victory Preview Simulator (never touches PlayerPrefs)
    /// </summary>
    public class ProgressionDesignerView : VisualElement
    {
        private readonly InvestigationDesignerDataContext context;
        private readonly Action onDirtyStateChanged;

        private ListView stageListView;
        private ScrollView inspectorScroll;
        private ScrollView simulatorScroll;
        private int selectedStageIndex = -1;

        // Non-destructive simulation state
        private readonly HashSet<string> simSolvedDeductions = new HashSet<string>(StringComparer.Ordinal);
        private string simAccusedSuspectId = "YoungestSonPhoto";
        private InvestigationProgressionService simService;

        public ProgressionDesignerView(InvestigationDesignerDataContext context, Action onDirtyStateChanged = null)
        {
            this.context = context;
            this.onDirtyStateChanged = onDirtyStateChanged;
            style.flexGrow = 1;

            simService = new InvestigationProgressionService(context.ActiveCase?.progression);
            BuildUI();
            RefreshList();
        }

        private void BuildUI()
        {
            var split = new TwoPaneSplitView(0, 290, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1;
            Add(split);

            // LEFT: Stage Browser
            var leftPane = new VisualElement { style = { paddingLeft = 8, paddingRight = 8, paddingTop = 8 } };
            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
            topRow.Add(new Label("Investigation Stages") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13 } });
            topRow.Add(new Button(() =>
            {
                var prog = context.ActiveCase?.progression;
                if (prog == null) return;
                Undo.RecordObject(prog, "Add Investigation Stage");
                int nextIdx = prog.stages.Count;
                prog.stages.Add(new InvestigationStageData
                {
                    stageId = $"stage_{nextIdx + 1}",
                    stageTitle = $"Stage {nextIdx + 1}",
                    orderIndex = nextIdx,
                    enabled = true
                });
                EditorUtility.SetDirty(prog);
                RefreshList();
                selectedStageIndex = prog.stages.Count - 1;
                RebuildInspectorAndSimulator();
                onDirtyStateChanged?.Invoke();
            })
            { text = "+ New Stage" });
            leftPane.Add(topRow);

            stageListView = new ListView { fixedItemHeight = 44, selectionType = SelectionType.Single };
            stageListView.style.flexGrow = 1;
            stageListView.makeItem = () =>
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 6, paddingRight = 6 } };
                var title = new Label { name = "title", style = { flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11 } };
                var badge = new Label { name = "badge" };
                row.Add(title);
                row.Add(badge);
                return row;
            };
            stageListView.bindItem = (el, idx) =>
            {
                var stages = context.ActiveCase?.progression?.stages;
                if (stages == null || idx < 0 || idx >= stages.Count) return;
                var st = stages[idx];
                el.Q<Label>("title").text = $"[{st.orderIndex}] {st.stageId}\n{st.stageTitle} ({st.transitionMode})";
                var badge = el.Q<Label>("badge");
                badge.RemoveFromClassList("id-badge-ok");
                badge.RemoveFromClassList("id-badge-warning");
                badge.text = st.enabled ? "ON" : "OFF";
                badge.AddToClassList(st.enabled ? "id-badge-ok" : "id-badge-warning");
            };
            stageListView.selectionChanged += _ =>
            {
                selectedStageIndex = stageListView.selectedIndex;
                RebuildInspectorAndSimulator();
            };
            leftPane.Add(stageListView);
            split.Add(leftPane);

            // RIGHT SPLIT: Inspector + Non-Destructive Simulator
            var rightSplit = new TwoPaneSplitView(1, 300, TwoPaneSplitViewOrientation.Horizontal);
            rightSplit.style.flexGrow = 1;

            inspectorScroll = new ScrollView { style = { flexGrow = 1, paddingLeft = 14, paddingRight = 14, paddingTop = 10 } };
            simulatorScroll = new ScrollView { style = { paddingLeft = 10, paddingRight = 10, paddingTop = 10, backgroundColor = new Color(0.14f, 0.14f, 0.15f) } };

            rightSplit.Add(inspectorScroll);
            rightSplit.Add(simulatorScroll);
            split.Add(rightSplit);
        }

        public void RefreshList()
        {
            var stages = context.ActiveCase?.progression?.stages ?? new List<InvestigationStageData>();
            if (stageListView != null)
            {
                stageListView.itemsSource = stages;
                stageListView.Rebuild();
                if (selectedStageIndex < 0 && stages.Count > 0) selectedStageIndex = 0;
                if (selectedStageIndex >= 0 && selectedStageIndex < stages.Count)
                    stageListView.SetSelectionWithoutNotify(new[] { selectedStageIndex });
            }
            RebuildInspectorAndSimulator();
        }

        public void RebuildInspectorAndSimulator()
        {
            inspectorScroll.Clear();
            simulatorScroll.Clear();

            var prog = context.ActiveCase?.progression;
            if (prog == null)
            {
                inspectorScroll.Add(new Label("No InvestigationProgressionSO assigned to ActiveCase.")
                {
                    style = { color = new Color(0.7f, 0.7f, 0.7f), marginTop = 20 }
                });
                return;
            }

            var progSo = new SerializedObject(prog);

            // 1. Selected Stage Inspector
            if (prog.stages != null && selectedStageIndex >= 0 && selectedStageIndex < prog.stages.Count)
            {
                var st = prog.stages[selectedStageIndex];
                var hdr = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginBottom = 8 } };
                hdr.Add(new Label($"Stage: {st.stageId}").WithClass("id-pane-header"));
                hdr.Add(new Button(() =>
                {
                    Undo.RecordObject(prog, "Remove Investigation Stage");
                    prog.stages.RemoveAt(selectedStageIndex);
                    selectedStageIndex = Mathf.Min(selectedStageIndex, prog.stages.Count - 1);
                    EditorUtility.SetDirty(prog);
                    RefreshList();
                    onDirtyStateChanged?.Invoke();
                })
                { text = "Remove Stage" });
                inspectorScroll.Add(hdr);

                var stProp = progSo.FindProperty($"stages.Array.data[{selectedStageIndex}]");
                if (stProp != null)
                {
                    var stBox = CreateBox("1. Stage Definition & Transitions");
                    void BindSt(string rel, string label)
                    {
                        var p = stProp.FindPropertyRelative(rel);
                        if (p == null) return;
                        var f = new PropertyField(p, label);
                        f.Bind(progSo);
                        f.RegisterValueChangeCallback(_ =>
                        {
                            EditorUtility.SetDirty(prog);
                            RefreshList();
                            onDirtyStateChanged?.Invoke();
                        });
                        stBox.Add(f);
                    }

                    BindSt("enabled", "Enabled");
                    BindSt("stageId", "Stage ID");
                    BindSt("stageTitle", "Display Name");
                    BindSt("orderIndex", "Order Index");
                    BindSt("description", "Description");
                    BindSt("transitionMode", "Transition Mode (Auto / Manual)");
                    BindSt("conditionLogicMode", "Condition Logic (All / Any)");
                    BindSt("minimumSolvedDeductions", "Minimum Solved Deductions");
                    BindSt("requiredClueIds", "Required Clues");
                    BindSt("requiredDeductionIds", "Required Deductions");
                    BindSt("requiredSuspectIds", "Required Suspects");
                    BindSt("entryConditions", "Entry Conditions");
                    BindSt("completionConditions", "Completion Conditions");
                    BindSt("unlockedSuspectIds", "Suspects Unlocked On Entry");
                    BindSt("nextStageIds", "Next Possible Stage IDs");
                    BindSt("entryDialogueGroupId", "Entry Dialogue Group ID");
                    BindSt("completionDialogueGroupId", "Completion Dialogue Group ID");
                    BindSt("entryEventId", "Entry Event ID");
                    BindSt("completionEventId", "Completion Event ID");
                    inspectorScroll.Add(stBox);
                }
            }
            else
            {
                inspectorScroll.Add(new Label("Click '+ New Stage' to author an investigation stage.")
                {
                    style = { color = new Color(0.7f, 0.7f, 0.7f), marginBottom = 10 }
                });
            }

            // 2. Victory & Accusation Configuration
            var vicBox = CreateBox("2. Victory & Accusation Configuration");
            void BindProg(string propName, string label)
            {
                var p = progSo.FindProperty(propName);
                if (p == null) return;
                var f = new PropertyField(p, label);
                f.Bind(progSo);
                f.RegisterValueChangeCallback(_ =>
                {
                    EditorUtility.SetDirty(prog);
                    BuildSimulatorPanel(prog);
                    onDirtyStateChanged?.Invoke();
                });
                vicBox.Add(f);
            }

            BindProg("fourthBoardUnlockThresholdPercent", "4th Board Unlock Threshold (%)");
            BindProg("primaryBoardIndicesForUnlock", "Primary Board Indices For Unlock");
            BindProg("victoryMode", "Victory Mode");
            BindProg("culpritSuspectId", "Culprit Suspect ID");
            BindProg("requireTargetSuspectAccused", "Require Target Suspect Accused");
            BindProg("requiredDeductionsForVictory", "Required Deductions Count");
            BindProg("useMinimumDeductionCount", "Use >= Minimum Count");
            BindProg("requiredDeductionIds", "Specific Required Deduction IDs");
            BindProg("finalStageId", "Optional Final Stage ID");
            BindProg("victoryDialogueGroupId", "Optional Victory Dialogue Group ID");
            BindProg("caseCompletionEventId", "Optional Case Completion Event ID");
            BindProg("victoryHeader", "Victory Header");
            BindProg("victoryStory", "Victory Story");
            inspectorScroll.Add(vicBox);

            BuildSimulatorPanel(prog);
        }

        private void BuildSimulatorPanel(InvestigationProgressionSO prog)
        {
            simulatorScroll.Clear();
            simulatorScroll.Add(new Label("Progression & Victory Simulator (Read-Only / No Saves Modified)")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12.5f, whiteSpace = WhiteSpace.Normal, marginBottom = 8 }
            });

            if (simService == null)
                simService = new InvestigationProgressionService(prog);

            var ctrlBox = CreateBox("Simulated State");
            var suspChoices = new List<string> { "(None)" };
            suspChoices.AddRange(context.AllSuspects.Where(s => s != null).Select(s => s.suspectId));
            int sIdx = Math.Max(0, suspChoices.IndexOf(simAccusedSuspectId));
            var accuseDrop = new DropdownField("Accused Suspect", suspChoices, sIdx);
            accuseDrop.RegisterValueChangedCallback(evt =>
            {
                simAccusedSuspectId = accuseDrop.index <= 0 ? "" : evt.newValue;
                BuildSimulatorPanel(prog);
            });
            ctrlBox.Add(accuseDrop);

            var countField = new SliderInt("Simulated Solved Deductions", 0, Math.Max(15, context.AllDeductions.Count))
            {
                value = simSolvedDeductions.Count
            };
            countField.RegisterValueChangedCallback(evt =>
            {
                simSolvedDeductions.Clear();
                for (int i = 0; i < evt.newValue && i < context.AllDeductions.Count; i++)
                {
                    if (context.AllDeductions[i] != null)
                        simSolvedDeductions.Add(context.AllDeductions[i].deductionId);
                }
                while (simSolvedDeductions.Count < evt.newValue)
                    simSolvedDeductions.Add($"sim_ded_{simSolvedDeductions.Count + 1}");
                BuildSimulatorPanel(prog);
            });
            ctrlBox.Add(countField);

            var btnBar = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 4 } };
            btnBar.Add(new Button(() =>
            {
                var ctx = new SuspectUnlockContext { solvedDeductionIds = simSolvedDeductions };
                simService.TryEvaluateAutomaticTransition(ctx, out _);
                BuildSimulatorPanel(prog);
            })
            { text = "Step Auto Transition" });
            btnBar.Add(new Button(() =>
            {
                simService = new InvestigationProgressionService(prog);
                BuildSimulatorPanel(prog);
            })
            { text = "Reset Sim" });
            ctrlBox.Add(btnBar);
            simulatorScroll.Add(ctrlBox);

            // Stage Status
            var stageBox = CreateBox("Stage Preview");
            stageBox.Add(new Label($"Current Stage: {(string.IsNullOrEmpty(simService.CurrentStageId) ? "(No Stages Defined)" : simService.CurrentStageId)}"));
            stageBox.Add(new Label($"Completed Stages: {simService.CompletedStageIds.Count}"));
            foreach (var h in simService.TransitionHistory)
            {
                stageBox.Add(new Label($"• {h.fromStageId} → {h.toStageId} ({h.mode})") { style = { fontSize = 10.5f } });
            }
            simulatorScroll.Add(stageBox);

            // Victory Evaluation Preview
            var vicRes = VictoryEvaluationService.Evaluate(context.ActiveCase, simSolvedDeductions, simAccusedSuspectId, simService.CurrentStageId);
            var vicOut = CreateBox("Victory Evaluation Preview");
            var badge = new Label(vicRes.isVictoryAchieved ? "VICTORY ACHIEVED" : $"NOT YET ({vicRes.failureReason})");
            badge.AddToClassList(vicRes.isVictoryAchieved ? "id-badge-ok" : "id-badge-warning");
            badge.style.alignSelf = Align.FlexStart;
            vicOut.Add(badge);
            simulatorScroll.Add(vicOut);
        }

        private static VisualElement CreateBox(string title)
        {
            var box = new VisualElement();
            box.AddToClassList("id-card-box");
            box.Add(new Label(title) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6, color = new Color(0.92f, 0.85f, 0.6f) } });
            return box;
        }
    }
}
