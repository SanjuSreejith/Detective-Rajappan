using System;
using System.Linq;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace InvestigationDesigner.Editor
{
    public class DashboardView : VisualElement
    {
        private readonly InvestigationDesignerDataContext context;
        private readonly Action<string> navigateToSection;
        private readonly Action<ClueDefinitionSO> selectClueCallback;

        public DashboardView(
            InvestigationDesignerDataContext context,
            Action<string> navigateToSection,
            Action<ClueDefinitionSO> selectClueCallback)
        {
            this.context = context;
            this.navigateToSection = navigateToSection;
            this.selectClueCallback = selectClueCallback;

            style.flexGrow = 1;
            style.paddingLeft = 16;
            style.paddingRight = 16;
            style.paddingTop = 14;
            style.paddingBottom = 14;

            Refresh();
        }

        public void Refresh()
        {
            Clear();

            var scroll = new ScrollView();
            scroll.style.flexGrow = 1;
            Add(scroll);

            var header = new Label("Investigation Designer — Dashboard");
            header.AddToClassList("id-pane-header");
            scroll.Add(header);

            string caseLabel = context.ActiveCase != null
                ? $"{context.ActiveCase.caseTitle} ({context.ActiveCase.caseId})"
                : "No CaseDefinitionSO loaded";
            var sub = new Label($"Active Case: {caseLabel}");
            sub.style.color = new Color(0.72f, 0.72f, 0.72f);
            sub.style.marginBottom = 12;
            scroll.Add(sub);

            // Summary metrics row
            var metricsRow = new VisualElement();
            metricsRow.style.flexDirection = FlexDirection.Row;
            metricsRow.style.flexWrap = Wrap.Wrap;
            metricsRow.style.marginBottom = 12;
            scroll.Add(metricsRow);

            int totalClues = context.AllClues.Count;
            int completeClues = context.AllClues.Count(c => c.authoringStatus == AuthoringStatus.Complete);
            int needsAuthoring = context.AllClues.Count(c => c.authoringStatus == AuthoringStatus.NeedsAuthoring);
            int crossSuspect = context.CountEffectivelySharedClues();
            int totalSuspects = context.AllSuspects.Count;
            int totalDeductions = context.AllDeductions.Count;
            int totalDialogueGroups = context.AllDialogueGroups.Count;

            metricsRow.Add(BuildMetricCard("Cases", context.AllCases.Count.ToString(), () => navigateToSection?.Invoke("Cases")));
            metricsRow.Add(BuildMetricCard("Suspects", totalSuspects.ToString(), () => navigateToSection?.Invoke("Suspects")));
            metricsRow.Add(BuildMetricCard("Total Clues", totalClues.ToString(), () => navigateToSection?.Invoke("Clues")));
            metricsRow.Add(BuildMetricCard("Complete Clues", completeClues.ToString(), () => navigateToSection?.Invoke("Clues")));
            metricsRow.Add(BuildMetricCard("Needs Authoring", needsAuthoring.ToString(), () => navigateToSection?.Invoke("Clues"), needsAuthoring > 0));
            metricsRow.Add(BuildMetricCard("Shared Clues", crossSuspect.ToString(), () => navigateToSection?.Invoke("Clues")));
            metricsRow.Add(BuildMetricCard("Deductions", totalDeductions.ToString(), () => navigateToSection?.Invoke("Deductions")));
            metricsRow.Add(BuildMetricCard("Reaction Groups", totalDialogueGroups.ToString(), () => navigateToSection?.Invoke("Dialogue Designer")));
            metricsRow.Add(BuildMetricCard("Progression", (context.ActiveCase?.progression?.stages?.Count ?? 0).ToString(), () => navigateToSection?.Invoke("Progression")));

            // Minimal Case Visibility Policy Card (since full Cases section is Planned)
            if (context.ActiveCase != null)
            {
                var visPolicyCard = new VisualElement();
                visPolicyCard.AddToClassList("id-card-box");
                visPolicyCard.Add(new Label("Case Visibility Policy") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 4 } });

                var policyChoices = new System.Collections.Generic.List<string>
                {
                    "Assigned Suspect Only (Default)",
                    "Show All By Default"
                };
                int currentIdx = context.ActiveCase.defaultVisibilityPolicy == CaseVisibilityPolicy.ShowAllByDefault ? 1 : 0;
                var policyDropdown = new DropdownField("Default Clue Visibility", policyChoices, currentIdx);
                policyDropdown.RegisterValueChangedCallback(evt =>
                {
                    int newIdx = policyChoices.IndexOf(evt.newValue);
                    Undo.RecordObject(context.ActiveCase, "Change Case Default Visibility Policy");
                    context.ActiveCase.defaultVisibilityPolicy = newIdx == 1
                        ? CaseVisibilityPolicy.ShowAllByDefault
                        : CaseVisibilityPolicy.AssignedSuspectOnly;
                    EditorUtility.SetDirty(context.ActiveCase);
                    Refresh();
                });
                visPolicyCard.Add(policyDropdown);
                visPolicyCard.Add(new Label("Per-clue overrides take precedence over this case-level default. Shared visibility never alters clue ownership or deduction correctness.")
                {
                    style = { fontSize = 10.5f, color = new Color(0.72f, 0.72f, 0.72f), whiteSpace = WhiteSpace.Normal, marginTop = 4 }
                });
                scroll.Add(visPolicyCard);
            }

            // Quick Actions
            var actionsCard = new VisualElement();
            actionsCard.AddToClassList("id-card-box");
            actionsCard.Add(new Label("Quick Actions") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6 } });

            var btnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            var openCluesBtn = new Button(() => navigateToSection?.Invoke("Clues")) { text = "Open Clue Designer" };
            var openSuspectsBtn = new Button(() => navigateToSection?.Invoke("Suspects")) { text = "Open Suspect Designer" };
            var rescanBtn = new Button(() =>
            {
                LegacyInvestigationMigrator.RunMigrationMenu();
                context.Refresh();
                Refresh();
            })
            { text = "Re-Scan Clues & Run Legacy Migrator" };

            btnRow.Add(openCluesBtn);
            btnRow.Add(openSuspectsBtn);
            btnRow.Add(rescanBtn);
            actionsCard.Add(btnRow);
            scroll.Add(actionsCard);

            // Incomplete Clues (Needs Authoring)
            var todoCard = new VisualElement();
            todoCard.AddToClassList("id-card-box");
            todoCard.Add(new Label($"Clues Requiring Authoring ({needsAuthoring})")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6 }
            });

            var incomplete = context.AllClues.Where(c => c.authoringStatus == AuthoringStatus.NeedsAuthoring).ToList();
            if (incomplete.Count == 0)
            {
                todoCard.Add(new Label("All registered clues have complete authoring data.")
                {
                    style = { color = new Color(0.56f, 0.9f, 0.64f) }
                });
            }
            else
            {
                foreach (var clue in incomplete)
                {
                    var row = new VisualElement();
                    row.AddToClassList("id-list-item");

                    var left = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                    var badge = new Label("NEEDS AUTHORING");
                    badge.AddToClassList("id-badge-warning");
                    badge.style.marginRight = 8;
                    left.Add(badge);
                    left.Add(new Label($"{clue.clueId} — {(string.IsNullOrEmpty(clue.displayName) ? "(No Display Name)" : clue.displayName)}"));

                    var editBtn = new Button(() =>
                    {
                        selectClueCallback?.Invoke(clue);
                        navigateToSection?.Invoke("Clues");
                    })
                    { text = "Edit Clue" };

                    row.Add(left);
                    row.Add(editBtn);
                    todoCard.Add(row);
                }
            }

            scroll.Add(todoCard);
        }

        private VisualElement BuildMetricCard(string label, string value, Action onClick, bool highlightWarning = false)
        {
            var card = new VisualElement();
            card.AddToClassList("id-card-box");
            card.style.width = 148;
            card.style.marginRight = 8;
            card.style.alignItems = Align.Center;

            var valLbl = new Label(value);
            valLbl.style.fontSize = 22;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.color = highlightWarning ? new Color(1f, 0.82f, 0.4f) : new Color(0.91f, 0.78f, 0.4f);

            var nameLbl = new Label(label);
            nameLbl.style.fontSize = 11;
            nameLbl.style.color = new Color(0.75f, 0.75f, 0.75f);

            card.Add(valLbl);
            card.Add(nameLbl);
            card.RegisterCallback<MouseDownEvent>(_ => onClick?.Invoke());
            return card;
        }
    }
}
