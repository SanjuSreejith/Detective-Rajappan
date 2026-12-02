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
    /// Phase 6 Deduction Designer section inside InvestigationDesignerWindow.
    /// Provides searchable/filterable/sortable deduction authoring, validation diagnostics,
    /// victory condition configuration, live preview, and Graph synchronization.
    /// </summary>
    public class DeductionDesignerView : VisualElement
    {
        private readonly InvestigationDesignerDataContext context;
        private readonly Action<DeductionRuleSO> onFocusDeductionInGraph;
        private readonly Action onDirtyStateChanged;

        private TextField searchField;
        private DropdownField suspectFilter;
        private DropdownField victoryFilter;
        private DropdownField validationFilter;
        private DropdownField sortDropdown;
        private Toggle createGraphNodeOnCreateToggle;
        private Label countLabel;
        private ListView deductionListView;

        private ScrollView inspectorScroll;
        private ScrollView previewScroll;

        private List<DeductionRuleSO> filteredDeductions = new List<DeductionRuleSO>();
        private DeductionRuleSO selectedDeduction;

        public DeductionDesignerView(
            InvestigationDesignerDataContext context,
            Action<DeductionRuleSO> onFocusDeductionInGraph = null,
            Action onDirtyStateChanged = null)
        {
            this.context = context;
            this.onFocusDeductionInGraph = onFocusDeductionInGraph;
            this.onDirtyStateChanged = onDirtyStateChanged;
            style.flexGrow = 1;

            BuildUI();
            RefreshList();
            if (filteredDeductions.Count > 0 && selectedDeduction == null)
                SelectDeduction(filteredDeductions[0]);
        }

        private void BuildUI()
        {
            var split = new TwoPaneSplitView(0, 320, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1;
            Add(split);

            // LEFT PANE: Deduction Browser
            var leftPane = new VisualElement();
            leftPane.style.paddingLeft = 8;
            leftPane.style.paddingRight = 8;
            leftPane.style.paddingTop = 8;

            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 4 } };
            topRow.Add(new Label("Deduction Browser") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13 } });
            var newBtn = new Button(() =>
            {
                bool addNode = createGraphNodeOnCreateToggle != null && createGraphNodeOnCreateToggle.value;
                var created = context.CreateBlankDeduction(addNode);
                RefreshList();
                SelectDeduction(created);
                onDirtyStateChanged?.Invoke();
            })
            { text = "+ New Deduction" };
            topRow.Add(newBtn);
            leftPane.Add(topRow);

            createGraphNodeOnCreateToggle = new Toggle("Also Create Graph Node On New") { value = false };
            createGraphNodeOnCreateToggle.style.fontSize = 10.5f;
            createGraphNodeOnCreateToggle.style.marginBottom = 4;
            leftPane.Add(createGraphNodeOnCreateToggle);

            searchField = new TextField { label = "" };
            searchField.tooltip = "Search by Deduction ID, Title, Clue ID, or Suspect ID";
            searchField.RegisterValueChangedCallback(_ => RefreshList());
            leftPane.Add(searchField);

            var filterRow1 = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 4 } };
            suspectFilter = new DropdownField(BuildSuspectFilterChoices(), 0);
            suspectFilter.style.flexGrow = 1;
            suspectFilter.RegisterValueChangedCallback(_ => RefreshList());

            victoryFilter = new DropdownField(new List<string> { "All Victory", "Required Only", "Optional Only" }, 0);
            victoryFilter.style.flexGrow = 1;
            victoryFilter.RegisterValueChangedCallback(_ => RefreshList());

            filterRow1.Add(suspectFilter);
            filterRow1.Add(victoryFilter);
            leftPane.Add(filterRow1);

            var filterRow2 = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 4 } };
            validationFilter = new DropdownField(new List<string> { "All Validation", "Valid Only", "Incomplete (Warn)", "Invalid (Error)" }, 0);
            validationFilter.style.flexGrow = 1;
            validationFilter.RegisterValueChangedCallback(_ => RefreshList());

            sortDropdown = new DropdownField(new List<string> { "Sort: ID", "Sort: Title", "Sort: Suspect" }, 0);
            sortDropdown.style.flexGrow = 1;
            sortDropdown.RegisterValueChangedCallback(_ => RefreshList());

            filterRow2.Add(validationFilter);
            filterRow2.Add(sortDropdown);
            leftPane.Add(filterRow2);

            countLabel = new Label("")
            {
                style = { fontSize = 10.5f, color = new Color(0.68f, 0.68f, 0.7f), marginTop = 4, marginBottom = 2 }
            };
            leftPane.Add(countLabel);

            deductionListView = new ListView
            {
                fixedItemHeight = 44,
                selectionType = SelectionType.Single
            };
            deductionListView.style.flexGrow = 1;
            deductionListView.style.marginTop = 4;
            deductionListView.makeItem = () =>
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 6, paddingRight = 6 } };
                var title = new Label { name = "title", style = { flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11 } };
                var badge = new Label { name = "badge" };
                row.Add(title);
                row.Add(badge);
                return row;
            };
            deductionListView.bindItem = (el, idx) =>
            {
                if (idx < 0 || idx >= filteredDeductions.Count) return;
                var d = filteredDeductions[idx];
                string disp = string.IsNullOrEmpty(d.title) ? "(Untitled)" : d.title;
                string pair = $"{(string.IsNullOrEmpty(d.clueAId) ? "?" : d.clueAId)} + {(string.IsNullOrEmpty(d.clueBId) ? "?" : d.clueBId)}";
                el.Q<Label>("title").text = $"{d.deductionId} — {disp}\n{pair} → {d.targetSuspectId}";

                var issues = context.ValidateDeduction(d);
                bool hasErr = issues.Any(i => i.severity == DeductionValidationSeverity.Error);
                bool hasWarn = issues.Any(i => i.severity == DeductionValidationSeverity.Warning);

                var badge = el.Q<Label>("badge");
                badge.RemoveFromClassList("id-badge-error");
                badge.RemoveFromClassList("id-badge-warning");
                badge.RemoveFromClassList("id-badge-ok");

                if (hasErr)
                {
                    badge.text = "ERR";
                    badge.AddToClassList("id-badge-error");
                }
                else if (hasWarn)
                {
                    badge.text = "WARN";
                    badge.AddToClassList("id-badge-warning");
                }
                else
                {
                    badge.text = "VALID";
                    badge.AddToClassList("id-badge-ok");
                }
            };
            deductionListView.selectionChanged += objs =>
            {
                var d = objs.FirstOrDefault() as DeductionRuleSO;
                SelectDeduction(d);
            };
            leftPane.Add(deductionListView);
            split.Add(leftPane);

            // RIGHT SPLIT: Center Inspector + Right Preview & Graph Sync
            var rightSplit = new TwoPaneSplitView(1, 270, TwoPaneSplitViewOrientation.Horizontal);
            rightSplit.style.flexGrow = 1;

            inspectorScroll = new ScrollView();
            inspectorScroll.style.flexGrow = 1;
            inspectorScroll.style.paddingLeft = 14;
            inspectorScroll.style.paddingRight = 14;
            inspectorScroll.style.paddingTop = 10;

            previewScroll = new ScrollView();
            previewScroll.style.paddingLeft = 10;
            previewScroll.style.paddingRight = 10;
            previewScroll.style.paddingTop = 10;
            previewScroll.style.backgroundColor = new Color(0.14f, 0.14f, 0.15f);

            rightSplit.Add(inspectorScroll);
            rightSplit.Add(previewScroll);
            split.Add(rightSplit);
        }

        private List<string> BuildSuspectFilterChoices()
        {
            var list = new List<string> { "ALL", "UNASSIGNED" };
            foreach (var s in context.AllSuspects)
            {
                if (s != null && !string.IsNullOrEmpty(s.suspectId))
                    list.Add(s.suspectId);
            }
            return list;
        }

        public void RefreshList()
        {
            if (suspectFilter != null)
            {
                string prev = suspectFilter.value;
                var choices = BuildSuspectFilterChoices();
                suspectFilter.choices = choices;
                if (!choices.Contains(prev)) suspectFilter.SetValueWithoutNotify("ALL");
            }

            filteredDeductions = context.FilterDeductions(
                searchField?.value,
                suspectFilter?.value ?? "ALL",
                victoryFilter?.index ?? 0,
                validationFilter?.index ?? 0,
                sortDropdown?.index ?? 0);

            int totalCount = context.AllDeductions.Count;
            int validCount = context.AllDeductions.Count(d =>
                d != null && !context.ValidateDeduction(d).Any(i => i.severity != DeductionValidationSeverity.Info));
            if (countLabel != null)
                countLabel.text = $"Showing {filteredDeductions.Count} of {totalCount} rules ({validCount} valid)";

            if (deductionListView != null)
            {
                deductionListView.itemsSource = filteredDeductions;
                deductionListView.Rebuild();

                if (selectedDeduction != null)
                {
                    int idx = filteredDeductions.IndexOf(selectedDeduction);
                    if (idx >= 0) deductionListView.SetSelectionWithoutNotify(new[] { idx });
                }
            }
        }

        public void SelectDeduction(DeductionRuleSO rule)
        {
            selectedDeduction = rule;
            if (deductionListView != null && rule != null)
            {
                int idx = filteredDeductions.IndexOf(rule);
                if (idx >= 0) deductionListView.SetSelectionWithoutNotify(new[] { idx });
            }
            RebuildInspectorAndPreview();
        }

        public void RebuildInspectorAndPreview()
        {
            inspectorScroll.Clear();
            previewScroll.Clear();

            if (selectedDeduction == null)
            {
                inspectorScroll.Add(new Label("Select a DeductionRuleSO from the browser or click '+ New Deduction' to author a rule.")
                {
                    style = { color = new Color(0.65f, 0.65f, 0.65f), marginTop = 20 }
                });
                BuildVictoryConditionSection();
                return;
            }

            var issues = context.ValidateDeduction(selectedDeduction);
            if (issues.Count > 0)
            {
                var warnBox = new VisualElement();
                warnBox.AddToClassList("id-card-box");
                bool hasErr = issues.Any(i => i.severity == DeductionValidationSeverity.Error);
                Color borderCol = hasErr ? new Color(0.85f, 0.28f, 0.28f) : new Color(0.9f, 0.7f, 0.25f);
                warnBox.style.borderTopColor = borderCol;
                warnBox.style.borderBottomColor = borderCol;
                warnBox.style.borderLeftColor = borderCol;
                warnBox.style.borderRightColor = borderCol;

                warnBox.Add(new Label(hasErr ? "Validation Errors & Warnings" : "Validation Warnings")
                {
                    style =
                    {
                        unityFontStyleAndWeight = FontStyle.Bold,
                        color = hasErr ? new Color(1f, 0.6f, 0.6f) : new Color(1f, 0.82f, 0.4f),
                        marginBottom = 4
                    }
                });

                foreach (var issue in issues)
                {
                    warnBox.Add(new Label($"[{issue.severity}] {issue.code}: {issue.message}")
                    {
                        style = { fontSize = 11, whiteSpace = WhiteSpace.Normal, marginBottom = 2 }
                    });
                }
                inspectorScroll.Add(warnBox);
            }

            // Header + Actions
            var headerRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 8 } };
            headerRow.Add(new Label($"Deduction: {selectedDeduction.deductionId}").WithClass("id-pane-header"));
            var btnRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };

            if (context.ActiveCase != null && context.ActiveCase.deductions != null && !context.ActiveCase.deductions.Contains(selectedDeduction))
            {
                btnRow.Add(new Button(() =>
                {
                    Undo.RecordObject(context.ActiveCase, "Add Deduction To Active Case");
                    context.ActiveCase.deductions.Add(selectedDeduction);
                    EditorUtility.SetDirty(context.ActiveCase);
                    RefreshList();
                    RebuildInspectorAndPreview();
                    onDirtyStateChanged?.Invoke();
                })
                { text = "Add To Case" });
            }

            btnRow.Add(new Button(() => EditorGUIUtility.PingObject(selectedDeduction)) { text = "Ping SO" });
            headerRow.Add(btnRow);
            inspectorScroll.Add(headerRow);

            var so = new SerializedObject(selectedDeduction);

            // 1. Identity Section
            var idBox = CreateSectionBox("1. Identity");
            AddBoundField(so, "deductionId", "Deduction ID", idBox, syncGraph: true);
            AddBoundField(so, "title", "Title", idBox, syncGraph: true);
            AddBoundField(so, "description", "Authoring Description", idBox);
            inspectorScroll.Add(idBox);

            // 2. Evidence & Suspect Ownership Section
            var evBox = CreateSectionBox("2. Required Evidence & Target Suspect");
            AddCluePickerRow(so, "clueAId", "Required Clue A", () => selectedDeduction.clueAId, val => selectedDeduction.clueAId = val, evBox);
            AddCluePickerRow(so, "clueBId", "Required Clue B", () => selectedDeduction.clueBId, val => selectedDeduction.clueBId = val, evBox);
            AddBoundField(so, "requirementMode", "Requirement Mode", evBox);
            AddBoundField(so, "additionalClueIds", "Additional Required Clues (>2)", evBox);
            AddSuspectPickerRow(so, evBox);
            AddBoundField(so, "boardIndex", "Board Index (0..3)", evBox);
            inspectorScroll.Add(evBox);

            // 3. Validity Conditions Section
            BuildConditionsSection(inspectorScroll);

            // 4. Narrative, Diary, Audio & Triggers Section
            var outBox = CreateSectionBox("4. Outcomes, Diary & Dialogue Triggers");
            AddBoundField(so, "deductionNarrative", "Deduction Narrative", outBox);
            AddBoundField(so, "diaryEntry", "Diary Entry", outBox);
            AddBoundField(so, "successFeedback", "Success Feedback", outBox);
            AddBoundField(so, "failureFeedback", "Failure Feedback", outBox);
            AddBoundField(so, "successAudio", "Success Audio Clip", outBox);
            AddBoundField(so, "requiredForVictory", "Required For Victory", outBox);
            AddBoundField(so, "progressionAsset", "Progression Asset", outBox);
            AddBoundField(so, "unlockEventIds", "Unlock Event IDs", outBox);
            AddBoundField(so, "optionalDialogueGroupId", "Dialogue Group ID (Phase 7 Ready)", outBox);
            AddBoundField(so, "enableCorrectDialogue", "Enable Correct Dialogue (Phase 7 Ready)", outBox);
            inspectorScroll.Add(outBox);

            // 5. Case Victory Condition Configuration Section
            BuildVictoryConditionSection();

            // Right Pane: Visual Preview + Graph Sync
            BuildPreviewAndGraphPanel();
        }

        private VisualElement CreateSectionBox(string title)
        {
            var box = new VisualElement();
            box.AddToClassList("id-card-box");
            box.Add(new Label(title) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6, color = new Color(0.92f, 0.85f, 0.6f) } });
            return box;
        }

        private void AddBoundField(SerializedObject so, string propName, string label, VisualElement parent, bool syncGraph = false)
        {
            var prop = so.FindProperty(propName);
            if (prop == null) return;
            var field = new PropertyField(prop, label);
            field.Bind(so);
            field.RegisterValueChangeCallback(_ =>
            {
                EditorUtility.SetDirty(selectedDeduction);
                if (syncGraph)
                    context.SyncGraphNodesForDeduction(selectedDeduction);
                RefreshList();
                BuildPreviewAndGraphPanel();
                onDirtyStateChanged?.Invoke();
            });
            parent.Add(field);
        }

        private void AddCluePickerRow(
            SerializedObject so,
            string propName,
            string label,
            Func<string> getter,
            Action<string> setter,
            VisualElement parent)
        {
            AddBoundField(so, propName, label, parent);

            var choices = new List<string> { "(Pick Case Clue...)" };
            choices.AddRange(context.AllClues.Where(c => c != null && !string.IsNullOrEmpty(c.clueId)).Select(c => c.clueId));
            string current = getter();
            int idx = Mathf.Max(0, choices.IndexOf(current));

            var quickDrop = new DropdownField($"Quick Pick {label}", choices, idx);
            quickDrop.style.marginBottom = 4;
            quickDrop.RegisterValueChangedCallback(evt =>
            {
                if (quickDrop.index <= 0) return;
                Undo.RecordObject(selectedDeduction, $"Set {label}");
                setter(evt.newValue);
                EditorUtility.SetDirty(selectedDeduction);
                RefreshList();
                RebuildInspectorAndPreview();
                onDirtyStateChanged?.Invoke();
            });
            parent.Add(quickDrop);
        }

        private void AddSuspectPickerRow(SerializedObject so, VisualElement parent)
        {
            AddBoundField(so, "targetSuspectId", "Target Suspect ID", parent);

            var choices = new List<string> { "(Pick Case Suspect...)" };
            choices.AddRange(context.AllSuspects.Where(s => s != null && !string.IsNullOrEmpty(s.suspectId)).Select(s => s.suspectId));
            int idx = Mathf.Max(0, choices.IndexOf(selectedDeduction.targetSuspectId));

            var quickDrop = new DropdownField("Quick Pick Target Suspect", choices, idx);
            quickDrop.style.marginBottom = 4;
            quickDrop.RegisterValueChangedCallback(evt =>
            {
                if (quickDrop.index <= 0) return;
                Undo.RecordObject(selectedDeduction, "Set Target Suspect");
                selectedDeduction.targetSuspectId = evt.newValue;
                var susp = context.AllSuspects.FirstOrDefault(s => s != null && s.suspectId == evt.newValue);
                if (susp != null)
                    selectedDeduction.boardIndex = susp.boardIndex;
                EditorUtility.SetDirty(selectedDeduction);
                RefreshList();
                RebuildInspectorAndPreview();
                onDirtyStateChanged?.Invoke();
            });
            parent.Add(quickDrop);
        }

        private void BuildConditionsSection(VisualElement parent)
        {
            var condBox = CreateSectionBox("3. Additional Validity Conditions");
            if (selectedDeduction.validityConditions == null)
                selectedDeduction.validityConditions = new List<DeductionCondition>();

            var headerRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginBottom = 6 } };
            headerRow.Add(new Label($"{selectedDeduction.validityConditions.Count} condition(s)") { style = { fontSize = 11, color = new Color(0.75f, 0.75f, 0.75f) } });
            headerRow.Add(new Button(() =>
            {
                Undo.RecordObject(selectedDeduction, "Add Deduction Condition");
                selectedDeduction.validityConditions.Add(new DeductionCondition());
                EditorUtility.SetDirty(selectedDeduction);
                RebuildInspectorAndPreview();
                onDirtyStateChanged?.Invoke();
            })
            { text = "+ Add Condition" });
            condBox.Add(headerRow);

            var knownTypes = new List<string>(DeductionValidator.SupportedConditionTypes);
            for (int i = 0; i < selectedDeduction.validityConditions.Count; i++)
            {
                int index = i;
                var cond = selectedDeduction.validityConditions[index];
                if (cond == null) continue;

                var rowCard = new VisualElement
                {
                    style =
                    {
                        backgroundColor = new Color(0.18f, 0.18f, 0.2f),
                        borderTopWidth = 1, borderBottomWidth = 1, borderLeftWidth = 1, borderRightWidth = 1,
                        borderTopColor = new Color(0.28f, 0.28f, 0.3f),
                        borderBottomColor = new Color(0.28f, 0.28f, 0.3f),
                        borderLeftColor = new Color(0.28f, 0.28f, 0.3f),
                        borderRightColor = new Color(0.28f, 0.28f, 0.3f),
                        paddingLeft = 8, paddingRight = 8, paddingTop = 6, paddingBottom = 6,
                        marginBottom = 6
                    }
                };

                var top = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center } };
                var typeChoices = new List<string>(knownTypes);
                if (!string.IsNullOrEmpty(cond.conditionType) && !typeChoices.Contains(cond.conditionType))
                    typeChoices.Add(cond.conditionType);

                var typeDrop = new DropdownField($"Condition #{index + 1}", typeChoices, Mathf.Max(0, typeChoices.IndexOf(cond.conditionType)));
                typeDrop.style.flexGrow = 1;
                typeDrop.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(selectedDeduction, "Edit Deduction Condition Type");
                    cond.conditionType = evt.newValue;
                    EditorUtility.SetDirty(selectedDeduction);
                    RefreshList();
                    onDirtyStateChanged?.Invoke();
                });
                top.Add(typeDrop);

                top.Add(new Button(() =>
                {
                    Undo.RecordObject(selectedDeduction, "Remove Deduction Condition");
                    selectedDeduction.validityConditions.RemoveAt(index);
                    EditorUtility.SetDirty(selectedDeduction);
                    RefreshList();
                    RebuildInspectorAndPreview();
                    onDirtyStateChanged?.Invoke();
                })
                { text = "Remove" });
                rowCard.Add(top);

                var targetField = new TextField("Target ID") { value = cond.targetId ?? "" };
                targetField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(selectedDeduction, "Edit Deduction Condition Target");
                    cond.targetId = evt.newValue;
                    EditorUtility.SetDirty(selectedDeduction);
                    RefreshList();
                    onDirtyStateChanged?.Invoke();
                });
                rowCard.Add(targetField);

                var valField = new TextField("Required Value") { value = cond.requiredValue ?? "" };
                valField.RegisterValueChangedCallback(evt =>
                {
                    Undo.RecordObject(selectedDeduction, "Edit Deduction Condition Value");
                    cond.requiredValue = evt.newValue;
                    EditorUtility.SetDirty(selectedDeduction);
                    onDirtyStateChanged?.Invoke();
                });
                rowCard.Add(valField);

                condBox.Add(rowCard);
            }

            parent.Add(condBox);
        }

        private void BuildVictoryConditionSection()
        {
            var vicBox = CreateSectionBox("5. Case Victory Condition Configuration (Authoring Data)");

            var legacyNote = new VisualElement
            {
                style =
                {
                    backgroundColor = new Color(0.27f, 0.22f, 0.12f),
                    borderLeftWidth = 3,
                    borderLeftColor = new Color(0.95f, 0.72f, 0.25f),
                    paddingLeft = 8, paddingRight = 8, paddingTop = 6, paddingBottom = 6,
                    marginBottom = 8
                }
            };
            legacyNote.Add(new Label("Current Legacy Production Behaviour (DetectiveGameManager.cs)")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11, color = new Color(1f, 0.85f, 0.45f) }
            });
            legacyNote.Add(new Label("Production VerifyDeductions() & EvaluateVictory() currently evaluate:\n  solvedDeductions.Count == 10 && accusedSuspectId == \"YoungestSonPhoto\".\nEditing InvestigationProgressionSO here configures the authoring model for later integration without altering existing runtime victory behaviour.")
            {
                style = { fontSize = 10.5f, color = new Color(0.9f, 0.88f, 0.82f), whiteSpace = WhiteSpace.Normal, marginTop = 2 }
            });
            vicBox.Add(legacyNote);

            if (context.ActiveCase == null || context.ActiveCase.progression == null)
            {
                vicBox.Add(new Label("No InvestigationProgressionSO assigned to ActiveCase.") { style = { color = new Color(0.75f, 0.75f, 0.75f) } });
                inspectorScroll.Add(vicBox);
                return;
            }

            var prog = context.ActiveCase.progression;
            var progSo = new SerializedObject(prog);

            void BindProgField(string propName, string label)
            {
                var p = progSo.FindProperty(propName);
                if (p == null) return;
                var f = new PropertyField(p, label);
                f.Bind(progSo);
                f.RegisterValueChangeCallback(_ =>
                {
                    EditorUtility.SetDirty(prog);
                    BuildVictoryIssuesSummary(vicBox);
                    onDirtyStateChanged?.Invoke();
                });
                vicBox.Add(f);
            }

            var pingRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginBottom = 4 } };
            pingRow.Add(new Label($"Progression Asset: {prog.name}") { style = { fontSize = 11, color = new Color(0.8f, 0.8f, 0.82f) } });
            pingRow.Add(new Button(() => EditorGUIUtility.PingObject(prog)) { text = "Ping Progression SO" });
            vicBox.Add(pingRow);

            BindProgField("victoryMode", "Victory Mode");
            BindProgField("culpritSuspectId", "Target Culprit Suspect ID");
            BindProgField("requireTargetSuspectAccused", "Require Target Suspect Accused");
            BindProgField("requiredDeductionsForVictory", "Required Deductions Count");
            BindProgField("useMinimumDeductionCount", "Use >= Minimum Count");
            BindProgField("requiredDeductionIds", "Specific Required Deduction IDs");
            BindProgField("victoryHeader", "Victory Header");
            BindProgField("victoryStory", "Victory Story");

            BuildVictoryIssuesSummary(vicBox);
            inspectorScroll.Add(vicBox);
        }

        private void BuildVictoryIssuesSummary(VisualElement vicBox)
        {
            var existing = vicBox.Q<VisualElement>("victory-issues-container");
            existing?.RemoveFromHierarchy();

            var container = new VisualElement { name = "victory-issues-container", style = { marginTop = 6 } };
            var vIssues = context.ValidateVictoryConfig();
            if (vIssues.Count == 0)
            {
                var ok = new Label("Victory configuration passes validation.")
                {
                    style = { fontSize = 10.5f, color = new Color(0.55f, 0.88f, 0.62f) }
                };
                container.Add(ok);
            }
            else
            {
                foreach (var vi in vIssues)
                {
                    container.Add(new Label($"[{vi.severity}] {vi.code}: {vi.message}")
                    {
                        style = { fontSize = 10.5f, color = new Color(1f, 0.72f, 0.45f), whiteSpace = WhiteSpace.Normal }
                    });
                }
            }
            vicBox.Add(container);
        }

        private void BuildPreviewAndGraphPanel()
        {
            previewScroll.Clear();
            if (selectedDeduction == null) return;

            previewScroll.Add(new Label("Deduction Summary Preview")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, marginBottom = 8 }
            });

            var card = new VisualElement();
            card.AddToClassList("id-card-box");

            var issues = context.ValidateDeduction(selectedDeduction);
            bool hasErr = issues.Any(i => i.severity == DeductionValidationSeverity.Error);
            bool hasWarn = issues.Any(i => i.severity == DeductionValidationSeverity.Warning);

            var statusPill = new Label(hasErr ? "INVALID" : (hasWarn ? "INCOMPLETE" : "VALID"));
            statusPill.AddToClassList(hasErr ? "id-badge-error" : (hasWarn ? "id-badge-warning" : "id-badge-ok"));
            statusPill.style.alignSelf = Align.FlexStart;
            statusPill.style.marginBottom = 6;
            card.Add(statusPill);

            string dispTitle = string.IsNullOrEmpty(selectedDeduction.title) ? selectedDeduction.deductionId : selectedDeduction.title;
            card.Add(new Label(dispTitle) { style = { fontSize = 14, unityFontStyleAndWeight = FontStyle.Bold, whiteSpace = WhiteSpace.Normal, marginBottom = 4 } });
            card.Add(new Label($"ID: {selectedDeduction.deductionId} • Board {selectedDeduction.boardIndex}") { style = { fontSize = 10.5f, color = new Color(0.75f, 0.75f, 0.78f), marginBottom = 8 } });

            string cA = string.IsNullOrEmpty(selectedDeduction.clueAId) ? "(Missing A)" : selectedDeduction.clueAId;
            string cB = string.IsNullOrEmpty(selectedDeduction.clueBId) ? "(Missing B)" : selectedDeduction.clueBId;
            string targ = string.IsNullOrEmpty(selectedDeduction.targetSuspectId) ? "(Unassigned)" : selectedDeduction.targetSuspectId;
            string op = selectedDeduction.requirementMode == DeductionRequirementMode.AnyAlternativeClue ? "OR" : "+";
            int extra = selectedDeduction.additionalClueIds != null ? selectedDeduction.additionalClueIds.Count : 0;

            var formulaBox = new VisualElement
            {
                style =
                {
                    backgroundColor = new Color(0.18f, 0.22f, 0.26f),
                    paddingLeft = 8, paddingRight = 8, paddingTop = 8, paddingBottom = 8,
                    marginBottom = 8
                }
            };
            formulaBox.Add(new Label($"[ {cA} ]  {op}  [ {cB} ]" + (extra > 0 ? $"  (+{extra} more)" : "") + $"\n  ==>\nTarget: {targ}")
            {
                style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.85f, 0.94f, 1f), whiteSpace = WhiteSpace.Normal }
            });
            card.Add(formulaBox);

            card.Add(new Label($"Victory Requirement: {(selectedDeduction.requiredForVictory ? "Required" : "Optional")}")
            {
                style = { fontSize = 11, marginBottom = 4 }
            });

            if (!string.IsNullOrEmpty(selectedDeduction.diaryEntry))
            {
                card.Add(new Label("Diary Entry:") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 10.5f, marginTop = 4 } });
                card.Add(new Label(selectedDeduction.diaryEntry) { style = { fontSize = 10.5f, color = new Color(0.82f, 0.8f, 0.74f), whiteSpace = WhiteSpace.Normal, marginBottom = 6 } });
            }

            if (!string.IsNullOrEmpty(selectedDeduction.successFeedback))
            {
                card.Add(new Label("Success Feedback:") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 10.5f } });
                card.Add(new Label(selectedDeduction.successFeedback) { style = { fontSize = 10.5f, color = new Color(0.68f, 0.9f, 0.74f), whiteSpace = WhiteSpace.Normal } });
            }

            previewScroll.Add(card);

            // Graph Synchronization Box
            var graphBox = new VisualElement();
            graphBox.AddToClassList("id-card-box");
            graphBox.Add(new Label("Investigation Graph Sync") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12, marginBottom = 6 } });

            var linkedNodes = context.GetLinkedGraphNodes(selectedDeduction);
            if (linkedNodes.Count == 0)
            {
                graphBox.Add(new Label("No Deduction node currently references this rule in the active graph.")
                {
                    style = { fontSize = 10.5f, color = new Color(0.75f, 0.75f, 0.75f), whiteSpace = WhiteSpace.Normal, marginBottom = 6 }
                });
                var createNodeBtn = new Button(() =>
                {
                    var node = context.EnsureGraphNodeForDeduction(selectedDeduction);
                    if (node != null)
                    {
                        AssetDatabase.SaveAssets();
                        BuildPreviewAndGraphPanel();
                        onDirtyStateChanged?.Invoke();
                        onFocusDeductionInGraph?.Invoke(selectedDeduction);
                    }
                })
                { text = "Create Graph Node & Highlight" };
                createNodeBtn.SetEnabled(context.ActiveCase != null && context.ActiveCase.graph != null);
                graphBox.Add(createNodeBtn);
            }
            else
            {
                foreach (var n in linkedNodes)
                {
                    var nodeCard = new VisualElement
                    {
                        style =
                        {
                            backgroundColor = new Color(0.18f, 0.18f, 0.2f),
                            paddingLeft = 6, paddingRight = 6, paddingTop = 5, paddingBottom = 5,
                            marginBottom = 4
                        }
                    };
                    nodeCard.Add(new Label($"Node: {n.title} ({n.nodeGuid.Substring(0, Math.Min(8, n.nodeGuid.Length))}...)")
                    {
                        style = { fontSize = 11, unityFontStyleAndWeight = FontStyle.Bold }
                    });
                    nodeCard.Add(new Button(() => onFocusDeductionInGraph?.Invoke(selectedDeduction))
                    {
                        text = "Highlight in Graph"
                    });
                    graphBox.Add(nodeCard);
                }
            }

            graphBox.Add(new Label("Note: Deleting a Deduction node in the Graph does not delete its DeductionRuleSO asset.")
            {
                style = { fontSize = 9.5f, color = new Color(0.65f, 0.65f, 0.68f), whiteSpace = WhiteSpace.Normal, marginTop = 6 }
            });

            previewScroll.Add(graphBox);
        }
    }
}
