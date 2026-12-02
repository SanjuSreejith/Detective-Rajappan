using System.Collections.Generic;
using System.Linq;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace InvestigationDesigner.Editor
{
    /// <summary>
    /// Phase 9 Centralized Validator View inside InvestigationDesignerWindow.
    /// Runs CaseDefinitionValidator without modifying or auto-repairing invalid assets.
    /// </summary>
    public class CaseValidatorView : VisualElement
    {
        private readonly InvestigationDesignerDataContext context;
        private DropdownField severityFilter;
        private DropdownField categoryFilter;
        private ScrollView resultsScroll;
        private Label summaryLabel;

        public CaseValidatorView(InvestigationDesignerDataContext context)
        {
            this.context = context;
            style.flexGrow = 1;
            style.paddingLeft = 14;
            style.paddingRight = 14;
            style.paddingTop = 10;

            BuildUI();
            RunValidation();
        }

        private void BuildUI()
        {
            var hdr = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 8 } };
            hdr.Add(new Label("Case Validator & Diagnostics").WithClass("id-pane-header"));
            hdr.Add(new Button(RunValidation) { text = "Re-Run Validation" });
            Add(hdr);

            var filterRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 8 } };
            severityFilter = new DropdownField("Severity", new List<string> { "All", "Errors Only", "Warnings & Errors", "Info Only" }, 0);
            severityFilter.style.flexGrow = 1;
            severityFilter.RegisterValueChangedCallback(_ => RunValidation());

            categoryFilter = new DropdownField("Category", new List<string> { "All", "Case", "Board", "Clue", "Deduction", "Progression", "Dialogue", "RuntimeCompatibility" }, 0);
            categoryFilter.style.flexGrow = 1;
            categoryFilter.RegisterValueChangedCallback(_ => RunValidation());

            filterRow.Add(severityFilter);
            filterRow.Add(categoryFilter);
            Add(filterRow);

            summaryLabel = new Label("") { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 8 } };
            Add(summaryLabel);

            resultsScroll = new ScrollView { style = { flexGrow = 1 } };
            Add(resultsScroll);
        }

        public void RunValidation()
        {
            resultsScroll.Clear();
            var issues = CaseDefinitionValidator.ValidateCase(context.ActiveCase, context.AllCases);

            int errCount = issues.Count(i => i.severity == CaseValidationSeverity.Error);
            int warnCount = issues.Count(i => i.severity == CaseValidationSeverity.Warning);
            int infoCount = issues.Count(i => i.severity == CaseValidationSeverity.Info);
            summaryLabel.text = $"Active Case '{context.ActiveCase?.caseId ?? "None"}': {errCount} Error(s), {warnCount} Warning(s), {infoCount} Info";

            IEnumerable<CaseValidationIssue> filtered = issues;
            switch (severityFilter?.index ?? 0)
            {
                case 1: filtered = filtered.Where(i => i.severity == CaseValidationSeverity.Error); break;
                case 2: filtered = filtered.Where(i => i.severity != CaseValidationSeverity.Info); break;
                case 3: filtered = filtered.Where(i => i.severity == CaseValidationSeverity.Info); break;
            }

            string cat = categoryFilter?.value;
            if (!string.IsNullOrEmpty(cat) && cat != "All")
                filtered = filtered.Where(i => i.category == cat);

            var list = filtered.ToList();
            if (list.Count == 0)
            {
                resultsScroll.Add(new Label("No validation issues match the current filter.") { style = { color = new Color(0.55f, 0.88f, 0.62f), marginTop = 10 } });
                return;
            }

            foreach (var issue in list)
            {
                var card = new VisualElement();
                card.AddToClassList("id-card-box");
                Color borderCol = issue.severity == CaseValidationSeverity.Error
                    ? new Color(0.85f, 0.28f, 0.28f)
                    : (issue.severity == CaseValidationSeverity.Warning ? new Color(0.9f, 0.7f, 0.25f) : new Color(0.45f, 0.7f, 0.9f));
                card.style.borderLeftWidth = 3;
                card.style.borderLeftColor = borderCol;

                var top = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center } };
                top.Add(new Label($"[{issue.severity}] [{issue.category}] {issue.code} ({issue.fieldOrDependency})")
                {
                    style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11 }
                });
                if (issue.asset != null)
                {
                    var assetObj = issue.asset;
                    top.Add(new Button(() => EditorGUIUtility.PingObject(assetObj)) { text = "Ping Asset" });
                }
                card.Add(top);

                card.Add(new Label(issue.problem) { style = { fontSize = 11, whiteSpace = WhiteSpace.Normal, marginTop = 2 } });
                if (!string.IsNullOrEmpty(issue.suggestedFix))
                {
                    card.Add(new Label($"Suggested Fix: {issue.suggestedFix}") { style = { fontSize = 10, color = new Color(0.75f, 0.82f, 0.75f), whiteSpace = WhiteSpace.Normal, marginTop = 2 } });
                }
                resultsScroll.Add(card);
            }
        }
    }
}
