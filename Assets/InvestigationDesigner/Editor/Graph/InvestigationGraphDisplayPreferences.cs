using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Editor
{
    /// <summary>
    /// Editor-only display preferences for Investigation Graph node descriptions.
    /// Kept strictly separate from InvestigationGraphSO and DeductionRuleSO so
    /// display state never pollutes gameplay or serialized investigation assets.
    /// </summary>
    public class InvestigationGraphDisplayPreferences
    {
        private bool globalShowDescriptions = false;
        private bool globalTemporarilyHidden = false;
        private readonly Dictionary<string, bool> individualNodePreferences =
            new Dictionary<string, bool>(StringComparer.Ordinal);

        public bool GlobalShowDescriptions => globalShowDescriptions && !globalTemporarilyHidden;

        public void SetGlobalShowDescriptions(bool show)
        {
            if (show)
            {
                globalShowDescriptions = true;
                globalTemporarilyHidden = false;
            }
            else
            {
                globalShowDescriptions = false;
                globalTemporarilyHidden = true;
            }
        }

        public void SetNodeExpanded(string nodeGuid, bool expanded)
        {
            if (string.IsNullOrEmpty(nodeGuid)) return;
            globalTemporarilyHidden = false;
            individualNodePreferences[nodeGuid] = expanded;
        }

        public void ToggleNodeExpanded(string nodeGuid)
        {
            if (string.IsNullOrEmpty(nodeGuid)) return;
            bool currentlyVisible = IsNodeDescriptionVisible(nodeGuid);
            globalTemporarilyHidden = false;
            individualNodePreferences[nodeGuid] = !currentlyVisible;
        }

        public bool TryGetIndividualPreference(string nodeGuid, out bool expanded)
        {
            if (string.IsNullOrEmpty(nodeGuid))
            {
                expanded = false;
                return false;
            }
            return individualNodePreferences.TryGetValue(nodeGuid, out expanded);
        }

        public bool IsNodeDescriptionVisible(string nodeGuid)
        {
            if (globalTemporarilyHidden)
                return false;

            if (!string.IsNullOrEmpty(nodeGuid) &&
                individualNodePreferences.TryGetValue(nodeGuid, out bool individual))
            {
                return individual;
            }

            return globalShowDescriptions;
        }

        public void Clear()
        {
            globalShowDescriptions = false;
            globalTemporarilyHidden = false;
            individualNodePreferences.Clear();
        }
    }
}
