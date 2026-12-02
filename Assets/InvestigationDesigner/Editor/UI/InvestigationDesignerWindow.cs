using System.Collections.Generic;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace InvestigationDesigner.Editor
{
    /// <summary>
    /// Main Investigation Designer EditorWindow accessible via Tools -> Investigation Designer.
    /// </summary>
    public class InvestigationDesignerWindow : EditorWindow
    {
        private static readonly string[] NavSections =
        {
            "Dashboard",
            "Cases",
            "Suspects",
            "Clues",
            "Investigation Graph",
            "Deductions",
            "Dialogue Designer",
            "Board Designer",
            "Progression",
            "Validator",
            "Settings"
        };

        private static readonly HashSet<string> ImplementedSections = new HashSet<string>
        {
            "Dashboard",
            "Cases",
            "Suspects",
            "Clues",
            "Investigation Graph",
            "Deductions",
            "Dialogue Designer",
            "Board Designer",
            "Progression",
            "Validator",
            "Settings"
        };

        private InvestigationDesignerDataContext context;
        private string activeSection = "Dashboard";

        private VisualElement sidebarHost;
        private VisualElement contentHost;
        private Label dirtyLabel;
        private ObjectField caseField;

        private DashboardView dashboardView;
        private CaseDesignerView caseDesignerView;
        private ClueDesignerView clueDesignerView;
        private SuspectDesignerView suspectDesignerView;
        private InvestigationGraphEditorView graphEditorView;
        private DeductionDesignerView deductionDesignerView;
        private DialogueReactionDesignerView dialogueReactionView;
        private BoardDesignerView boardDesignerView;
        private ProgressionDesignerView progressionDesignerView;
        private CaseValidatorView validatorView;
        private SettingsView settingsView;

        private readonly Dictionary<string, Button> navButtons = new Dictionary<string, Button>();

        [MenuItem("Tools/Investigation Designer/Open Investigation Designer", false, 1)]
        public static void OpenWindow()
        {
            var wnd = GetWindow<InvestigationDesignerWindow>();
            wnd.titleContent = new GUIContent("Investigation Designer");
            wnd.minSize = new Vector2(980f, 600f);
        }

        public void CreateGUI()
        {
            context = new InvestigationDesignerDataContext();
            context.Refresh();
            context.OnDataChanged += UpdateDirtyIndicator;
            Undo.undoRedoPerformed += OnUndoRedo;

            var root = rootVisualElement;
            root.Clear();
            root.AddToClassList("id-root");

            var theme = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                "Assets/InvestigationDesigner/Editor/UI/InvestigationDesignerTheme.uss");
            if (theme != null) root.styleSheets.Add(theme);

            BuildToolbar(root);

            var body = new VisualElement();
            body.AddToClassList("id-body");
            root.Add(body);

            sidebarHost = new VisualElement();
            sidebarHost.AddToClassList("id-sidebar");
            body.Add(sidebarHost);

            contentHost = new VisualElement();
            contentHost.AddToClassList("id-content-host");
            body.Add(contentHost);

            BuildSidebar();
            SwitchSection(activeSection);
            UpdateDirtyIndicator();
        }

        private void OnDestroy()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            graphEditorView?.Dispose();
            settingsView?.Dispose();
            if (context != null)
                context.OnDataChanged -= UpdateDirtyIndicator;
        }

        private void OnUndoRedo()
        {
            context?.Refresh();
            dashboardView?.Refresh();
            caseDesignerView?.RefreshList();
            caseDesignerView?.RebuildInspectorAndDependencies();
            clueDesignerView?.RefreshList();
            suspectDesignerView?.RefreshList();
            graphEditorView?.RefreshFromUndoRedo();
            deductionDesignerView?.RefreshList();
            deductionDesignerView?.RebuildInspectorAndPreview();
            dialogueReactionView?.RefreshList();
            dialogueReactionView?.RebuildInspectorAndPreview();
            boardDesignerView?.RefreshList();
            progressionDesignerView?.RefreshList();
            validatorView?.RunValidation();
            settingsView?.Rebuild();
            UpdateDirtyIndicator();
        }

        private void BuildToolbar(VisualElement root)
        {
            var toolbar = new VisualElement();
            toolbar.AddToClassList("id-toolbar");

            var title = new Label("INVESTIGATION DESIGNER");
            title.AddToClassList("id-toolbar-title");
            toolbar.Add(title);

            caseField = new ObjectField("Active Case")
            {
                objectType = typeof(CaseDefinitionSO),
                value = context.ActiveCase,
                allowSceneObjects = false
            };
            caseField.style.width = 300;
            caseField.RegisterValueChangedCallback(evt =>
            {
                context.SetActiveCase(evt.newValue as CaseDefinitionSO);
                SwitchSection(activeSection);
            });
            toolbar.Add(caseField);

            var spacer = new VisualElement { style = { flexGrow = 1 } };
            toolbar.Add(spacer);

            dirtyLabel = new Label("All Saved");
            dirtyLabel.style.marginRight = 10;
            dirtyLabel.style.fontSize = 11;
            toolbar.Add(dirtyLabel);

            var refreshBtn = new Button(() =>
            {
                context.Refresh();
                SwitchSection(activeSection);
            })
            { text = "Refresh" };
            toolbar.Add(refreshBtn);

            var saveBtn = new Button(() =>
            {
                context.SaveAllDirtyAssets();
                UpdateDirtyIndicator();
            })
            { text = "Save All" };
            saveBtn.style.backgroundColor = new Color(0.22f, 0.44f, 0.25f);
            toolbar.Add(saveBtn);

            root.Add(toolbar);
        }

        private void BuildSidebar()
        {
            sidebarHost.Clear();
            navButtons.Clear();

            sidebarHost.Add(new Label("WORKSPACE").WithClass("id-nav-section-label"));

            foreach (string section in NavSections)
            {
                bool isImplemented = ImplementedSections.Contains(section);
                string labelText = isImplemented ? section : $"{section} (Planned)";

                var btn = new Button(() => SwitchSection(section))
                {
                    text = labelText
                };
                btn.AddToClassList("id-nav-btn");
                if (!isImplemented) btn.AddToClassList("id-nav-btn-placeholder");

                navButtons[section] = btn;
                sidebarHost.Add(btn);
            }
        }

        public void SwitchSection(string section)
        {
            activeSection = section;

            foreach (var kvp in navButtons)
            {
                kvp.Value.RemoveFromClassList("id-nav-btn-active");
                if (kvp.Key == section) kvp.Value.AddToClassList("id-nav-btn-active");
            }

            if (graphEditorView != null)
            {
                graphEditorView.Dispose();
                graphEditorView = null;
            }
            if (settingsView != null)
            {
                settingsView.Dispose();
                settingsView = null;
            }

            contentHost.Clear();

            switch (section)
            {
                case "Dashboard":
                    dashboardView = new DashboardView(
                        context,
                        SwitchSection,
                        clue =>
                        {
                            SwitchSection("Clues");
                            clueDesignerView?.SelectClue(clue);
                        });
                    contentHost.Add(dashboardView);
                    break;

                case "Cases":
                    caseDesignerView = new CaseDesignerView(
                        context,
                        SwitchSection,
                        () =>
                        {
                            caseField?.SetValueWithoutNotify(context.ActiveCase);
                            UpdateDirtyIndicator();
                        },
                        UpdateDirtyIndicator);
                    contentHost.Add(caseDesignerView);
                    break;

                case "Clues":
                    clueDesignerView = new ClueDesignerView(context);
                    contentHost.Add(clueDesignerView);
                    break;

                case "Suspects":
                    suspectDesignerView = new SuspectDesignerView(
                        context,
                        clue =>
                        {
                            SwitchSection("Clues");
                            clueDesignerView?.SelectClue(clue);
                        });
                    contentHost.Add(suspectDesignerView);
                    break;

                case "Investigation Graph":
                    graphEditorView = new InvestigationGraphEditorView(
                        context,
                        () => position.center,
                        rule =>
                        {
                            SwitchSection("Deductions");
                            deductionDesignerView?.SelectDeduction(rule);
                        });
                    contentHost.Add(graphEditorView);
                    break;

                case "Deductions":
                    deductionDesignerView = new DeductionDesignerView(
                        context,
                        rule =>
                        {
                            SwitchSection("Investigation Graph");
                            graphEditorView?.FocusNodeForDeduction(rule);
                        },
                        UpdateDirtyIndicator);
                    contentHost.Add(deductionDesignerView);
                    break;

                case "Dialogue Designer":
                    dialogueReactionView = new DialogueReactionDesignerView(context, UpdateDirtyIndicator);
                    contentHost.Add(dialogueReactionView);
                    break;

                case "Board Designer":
                    boardDesignerView = new BoardDesignerView(context, UpdateDirtyIndicator);
                    contentHost.Add(boardDesignerView);
                    break;

                case "Progression":
                    progressionDesignerView = new ProgressionDesignerView(context, UpdateDirtyIndicator);
                    contentHost.Add(progressionDesignerView);
                    break;

                case "Validator":
                    validatorView = new CaseValidatorView(context);
                    contentHost.Add(validatorView);
                    break;

                case "Settings":
                    settingsView = new SettingsView(context, UpdateDirtyIndicator);
                    contentHost.Add(settingsView);
                    break;

                default:
                    contentHost.Add(BuildPlaceholderView(section));
                    break;
            }
        }

        private VisualElement BuildPlaceholderView(string sectionName)
        {
            var box = new VisualElement();
            box.AddToClassList("id-card-box");
            box.style.marginLeft = 24;
            box.style.marginRight = 24;
            box.style.marginTop = 24;

            box.Add(new Label($"{sectionName} — Planned") { style = { fontSize = 16, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6 } });
            box.Add(new Label("This section is scheduled for a subsequent implementation phase and is intentionally stubbed in Phase 2.")
            {
                style = { color = new Color(0.75f, 0.75f, 0.75f), whiteSpace = WhiteSpace.Normal }
            });
            return box;
        }

        private void UpdateDirtyIndicator()
        {
            if (dirtyLabel == null || context == null) return;
            bool dirty = context.HasAnyDirtyAssets();
            dirtyLabel.text = dirty ? "● Unsaved Changes" : "✓ Saved";
            dirtyLabel.style.color = dirty ? new Color(1f, 0.8f, 0.35f) : new Color(0.55f, 0.88f, 0.62f);
        }
    }
}
