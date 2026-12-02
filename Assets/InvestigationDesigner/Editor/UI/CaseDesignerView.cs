using System;
using System.Collections.Generic;
using System.Linq;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace InvestigationDesigner.Editor
{
    /// <summary>
    /// Phase 9 Case Designer inside InvestigationDesignerWindow:
    /// - Case Browser (search, create, safe duplication)
    /// - Case Inspector (metadata, references, visibility/mistake/idle configs)
    /// - Dependency Overview (clickable links to designers)
    /// - Scene Compatibility Overview (explicit confirmation-gated case assignment)
    /// </summary>
    public class CaseDesignerView : VisualElement
    {
        private readonly InvestigationDesignerDataContext context;
        private readonly Action<string> navigateToSection;
        private readonly Action onActiveCaseChanged;
        private readonly Action onDirtyStateChanged;

        private TextField searchField;
        private ListView caseListView;
        private ScrollView inspectorScroll;
        private ScrollView dependencyScroll;

        private List<CaseDefinitionSO> filteredCases = new List<CaseDefinitionSO>();
        private CaseDefinitionSO selectedCase;

        public CaseDesignerView(
            InvestigationDesignerDataContext context,
            Action<string> navigateToSection,
            Action onActiveCaseChanged = null,
            Action onDirtyStateChanged = null)
        {
            this.context = context;
            this.navigateToSection = navigateToSection;
            this.onActiveCaseChanged = onActiveCaseChanged;
            this.onDirtyStateChanged = onDirtyStateChanged;
            style.flexGrow = 1;

            BuildUI();
            RefreshList();
            if (selectedCase == null)
                SelectCase(context.ActiveCase ?? filteredCases.FirstOrDefault());
        }

        private void BuildUI()
        {
            var split = new TwoPaneSplitView(0, 290, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1;
            Add(split);

            // LEFT PANE: Case Browser
            var leftPane = new VisualElement { style = { paddingLeft = 8, paddingRight = 8, paddingTop = 8 } };
            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
            topRow.Add(new Label("Cases Browser") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13 } });
            topRow.Add(new Button(() =>
            {
                var created = context.CreateBlankCase();
                RefreshList();
                SelectCase(created);
                onDirtyStateChanged?.Invoke();
            })
            { text = "+ New Case" });
            leftPane.Add(topRow);

            searchField = new TextField { tooltip = "Search by Case ID or Case Title" };
            searchField.RegisterValueChangedCallback(_ => RefreshList());
            leftPane.Add(searchField);

            caseListView = new ListView { fixedItemHeight = 46, selectionType = SelectionType.Single };
            caseListView.style.flexGrow = 1;
            caseListView.style.marginTop = 6;
            caseListView.makeItem = () =>
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 6, paddingRight = 6 } };
                var title = new Label { name = "title", style = { flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11 } };
                var badge = new Label { name = "badge" };
                row.Add(title);
                row.Add(badge);
                return row;
            };
            caseListView.bindItem = (el, idx) =>
            {
                if (idx < 0 || idx >= filteredCases.Count) return;
                var c = filteredCases[idx];
                int suspCnt = c.suspects?.Count ?? 0;
                int clueCnt = c.clues?.Count ?? 0;
                int dedCnt = c.deductions?.Count ?? 0;
                el.Q<Label>("title").text = $"{c.caseId} — {c.caseTitle}\nS:{suspCnt} C:{clueCnt} D:{dedCnt}";

                var issues = CaseDefinitionValidator.ValidateCase(c, context.AllCases);
                bool hasErr = issues.Any(i => i.severity == CaseValidationSeverity.Error);
                bool hasWarn = issues.Any(i => i.severity == CaseValidationSeverity.Warning);

                var badge = el.Q<Label>("badge");
                badge.RemoveFromClassList("id-badge-error");
                badge.RemoveFromClassList("id-badge-warning");
                badge.RemoveFromClassList("id-badge-ok");
                if (hasErr) { badge.text = "ERR"; badge.AddToClassList("id-badge-error"); }
                else if (hasWarn) { badge.text = "WARN"; badge.AddToClassList("id-badge-warning"); }
                else { badge.text = "OK"; badge.AddToClassList("id-badge-ok"); }
            };
            caseListView.selectionChanged += objs => SelectCase(objs.FirstOrDefault() as CaseDefinitionSO);
            leftPane.Add(caseListView);
            split.Add(leftPane);

            // RIGHT SPLIT: Inspector + Dependency/Scene Panel
            var rightSplit = new TwoPaneSplitView(1, 300, TwoPaneSplitViewOrientation.Horizontal);
            rightSplit.style.flexGrow = 1;

            inspectorScroll = new ScrollView { style = { flexGrow = 1, paddingLeft = 14, paddingRight = 14, paddingTop = 10 } };
            dependencyScroll = new ScrollView { style = { paddingLeft = 10, paddingRight = 10, paddingTop = 10, backgroundColor = new Color(0.14f, 0.14f, 0.15f) } };

            rightSplit.Add(inspectorScroll);
            rightSplit.Add(dependencyScroll);
            split.Add(rightSplit);
        }

        public void RefreshList()
        {
            string q = (searchField?.value ?? "").Trim().ToLowerInvariant();
            filteredCases = context.AllCases.Where(c =>
                c != null && (string.IsNullOrEmpty(q)
                    || (!string.IsNullOrEmpty(c.caseId) && c.caseId.ToLowerInvariant().Contains(q))
                    || (!string.IsNullOrEmpty(c.caseTitle) && c.caseTitle.ToLowerInvariant().Contains(q)))).ToList();

            if (caseListView != null)
            {
                caseListView.itemsSource = filteredCases;
                caseListView.Rebuild();
                if (selectedCase != null)
                {
                    int idx = filteredCases.IndexOf(selectedCase);
                    if (idx >= 0) caseListView.SetSelectionWithoutNotify(new[] { idx });
                }
            }
        }

        public void SelectCase(CaseDefinitionSO caseDef)
        {
            selectedCase = caseDef;
            if (caseListView != null && caseDef != null)
            {
                int idx = filteredCases.IndexOf(caseDef);
                if (idx >= 0) caseListView.SetSelectionWithoutNotify(new[] { idx });
            }
            RebuildInspectorAndDependencies();
        }

        public void RebuildInspectorAndDependencies()
        {
            inspectorScroll.Clear();
            dependencyScroll.Clear();

            if (selectedCase == null)
            {
                inspectorScroll.Add(new Label("Select a CaseDefinitionSO or click '+ New Case' to begin.")
                {
                    style = { color = new Color(0.68f, 0.68f, 0.68f), marginTop = 20 }
                });
                BuildSceneCompatibilityPanel();
                return;
            }

            var headerRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 8 } };
            headerRow.Add(new Label($"Case: {selectedCase.caseId}").WithClass("id-pane-header"));

            var btnRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            if (context.ActiveCase != selectedCase)
            {
                btnRow.Add(new Button(() =>
                {
                    context.SetActiveCase(selectedCase);
                    onActiveCaseChanged?.Invoke();
                    RebuildInspectorAndDependencies();
                })
                { text = "Set Active Case" });
            }
            btnRow.Add(new Button(() =>
            {
                var copy = context.DuplicateCaseSafely(selectedCase);
                RefreshList();
                SelectCase(copy);
                onDirtyStateChanged?.Invoke();
            })
            { text = "Duplicate Safely" });
            btnRow.Add(new Button(() => EditorGUIUtility.PingObject(selectedCase)) { text = "Ping SO" });
            headerRow.Add(btnRow);
            inspectorScroll.Add(headerRow);

            var dupInfo = new Label("Safe Duplication clones case-owned assets (Progression, Graph, BoardLayout) while preserving shared references (Suspects, Clues, Deductions, Dialogue Groups).")
            {
                style = { fontSize = 10, color = new Color(0.7f, 0.78f, 0.85f), whiteSpace = WhiteSpace.Normal, marginBottom = 8 }
            };
            inspectorScroll.Add(dupInfo);

            var so = new SerializedObject(selectedCase);
            void BindCase(string propName, string label, VisualElement parent)
            {
                var p = so.FindProperty(propName);
                if (p == null) return;
                var f = new PropertyField(p, label);
                f.Bind(so);
                f.RegisterValueChangeCallback(_ =>
                {
                    EditorUtility.SetDirty(selectedCase);
                    RefreshList();
                    BuildDependenciesPanel();
                    onDirtyStateChanged?.Invoke();
                });
                parent.Add(f);
            }

            var idBox = CreateBox("1. Case Identity & Startup");
            BindCase("enabled", "Enabled", idBox);
            BindCase("caseId", "Case ID", idBox);
            BindCase("caseTitle", "Display Name", idBox);
            BindCase("caseVersion", "Case Version", idBox);
            BindCase("description", "Description", idBox);
            BindCase("defaultVisibilityPolicy", "Default Clue Visibility Policy", idBox);
            BindCase("enableCorrectDialogueGlobally", "Enable Correct Dialogue Globally", idBox);
            BindCase("autoInitializeOnStart", "Auto Initialize On Start", idBox);
            inspectorScroll.Add(idBox);

            var refsBox = CreateBox("2. Core Modular References");
            BindCase("progression", "Investigation Progression SO", refsBox);
            BindCase("boardLayout", "Default Board Layout SO", refsBox);
            BindCase("graph", "Investigation Graph SO", refsBox);
            BindCase("suspects", "Suspect Definitions", refsBox);
            BindCase("clues", "Clue Definitions", refsBox);
            BindCase("deductions", "Deduction Rules", refsBox);
            BindCase("dialogueGroups", "Dialogue Groups", refsBox);
            BindCase("boardDefinitions", "Board Definitions", refsBox);
            inspectorScroll.Add(refsBox);

            BuildDependenciesPanel();
            BuildSceneCompatibilityPanel();
        }

        private void BuildDependenciesPanel()
        {
            if (selectedCase == null) return;

            var depBox = CreateBox("Case Dependency Overview");
            int suspCount = selectedCase.suspects?.Count(s => s != null) ?? 0;
            int clueCount = selectedCase.clues?.Count(c => c != null) ?? 0;
            int dedCount = selectedCase.deductions?.Count(d => d != null) ?? 0;
            int stageCount = selectedCase.progression?.stages?.Count ?? 0;
            int boardCount = selectedCase.boardDefinitions?.Count ?? 0;
            int dlgCount = selectedCase.dialogueGroups?.Count(g => g != null) ?? 0;

            void AddNavRow(string label, string navTarget, bool ok)
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 4 } };
                row.Add(new Label(label) { style = { fontSize = 11, color = ok ? new Color(0.85f, 0.9f, 0.85f) : new Color(1f, 0.65f, 0.55f) } });
                if (!string.IsNullOrEmpty(navTarget))
                {
                    row.Add(new Button(() => navigateToSection?.Invoke(navTarget)) { text = "Open" });
                }
                depBox.Add(row);
            }

            AddNavRow($"Suspects: {suspCount}", "Suspects", suspCount > 0);
            AddNavRow($"Clues: {clueCount}", "Clues", clueCount > 0);
            AddNavRow($"Deductions: {dedCount}", "Deductions", dedCount > 0);
            AddNavRow($"Progression Stages: {stageCount}", "Progression", selectedCase.progression != null);
            AddNavRow($"Boards: {boardCount} (Layout: {(selectedCase.boardLayout != null ? "Assigned" : "Missing")})", "Board Designer", selectedCase.boardLayout != null);
            AddNavRow($"Dialogue Groups: {dlgCount}", "Dialogue Designer", true);
            AddNavRow($"Investigation Graph: {(selectedCase.graph != null ? selectedCase.graph.name : "Unassigned")}", "Investigation Graph", selectedCase.graph != null);

            var issues = CaseDefinitionValidator.ValidateCase(selectedCase, context.AllCases);
            int errCnt = issues.Count(i => i.severity == CaseValidationSeverity.Error);
            int warnCnt = issues.Count(i => i.severity == CaseValidationSeverity.Warning);
            AddNavRow($"Validation: {errCnt} Error(s), {warnCnt} Warning(s)", "Validator", errCnt == 0);

            dependencyScroll.Add(depBox);
        }

        private void BuildSceneCompatibilityPanel()
        {
            var sceneBox = CreateBox("Scene Runtime Compatibility");
            Scene activeScene = SceneManager.GetActiveScene();
            sceneBox.Add(new Label($"Open Scene: {(string.IsNullOrEmpty(activeScene.name) ? "(Untitled)" : activeScene.name)}")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11, marginBottom = 4 }
            });

            MonoBehaviour dgmComp = FindDetectiveGameManagerInOpenScene();
            if (dgmComp == null)
            {
                sceneBox.Add(new Label("No DetectiveGameManager found in the currently open scene.\nOpen 'D Board.unity' or a board scene to inspect/assign its activeCaseDefinition.")
                {
                    style = { fontSize = 10.5f, color = new Color(0.75f, 0.75f, 0.78f), whiteSpace = WhiteSpace.Normal }
                });
            }
            else
            {
                var dgmSo = new SerializedObject(dgmComp);
                var prop = dgmSo.FindProperty("activeCaseDefinition");
                CaseDefinitionSO assignedCase = prop != null ? prop.objectReferenceValue as CaseDefinitionSO : null;

                var statusBadge = new Label(assignedCase != null ? $"Active Case: {assignedCase.caseId}" : "Legacy Fallback Active");
                statusBadge.AddToClassList(assignedCase != null ? "id-badge-ok" : "id-badge-warning");
                statusBadge.style.alignSelf = Align.FlexStart;
                statusBadge.style.marginBottom = 6;
                sceneBox.Add(statusBadge);

                var assignBtn = new Button(() =>
                {
                    if (selectedCase == null) return;
                    string existingMsg = assignedCase != null
                        ? $"Overwrite existing assigned case '{assignedCase.caseId}' with '{selectedCase.caseId}' in scene '{activeScene.name}'?"
                        : $"Assign case '{selectedCase.caseId}' to DetectiveGameManager in scene '{activeScene.name}'?";
                    if (!EditorUtility.DisplayDialog("Confirm Scene Case Assignment", existingMsg, "Assign Case", "Cancel"))
                        return;

                    Undo.RecordObject(dgmComp, "Assign CaseDefinitionSO To Scene");
                    prop.objectReferenceValue = selectedCase;
                    dgmSo.ApplyModifiedProperties();
                    EditorSceneManager.MarkSceneDirty(activeScene);
                    RebuildInspectorAndDependencies();
                })
                { text = "Assign Selected Case To Open Scene..." };
                assignBtn.SetEnabled(selectedCase != null && prop != null);
                sceneBox.Add(assignBtn);
            }

            sceneBox.Add(new Label("Production scenes (D Board.unity, Nithin.unity, DEMO_EDIT.unity) are never modified automatically.")
            {
                style = { fontSize = 9.5f, color = new Color(0.65f, 0.65f, 0.68f), whiteSpace = WhiteSpace.Normal, marginTop = 6 }
            });

            dependencyScroll.Add(sceneBox);
        }

        private static MonoBehaviour FindDetectiveGameManagerInOpenScene()
        {
            var all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].GetType().Name == "DetectiveGameManager")
                    return all[i];
            }
            return null;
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
