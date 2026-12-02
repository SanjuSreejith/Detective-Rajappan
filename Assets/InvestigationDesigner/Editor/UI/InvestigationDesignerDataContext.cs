using System;
using System.Collections.Generic;
using System.Linq;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Editor
{
    /// <summary>
    /// Shared data & validation context for Investigation Designer editor views.
    /// Operates directly on persistent ScriptableObject assets with Undo/Redo support.
    /// </summary>
    public class InvestigationDesignerDataContext
    {
        public CaseDefinitionSO ActiveCase { get; private set; }
        public InvestigationAudioSettingsSO AudioSettings { get; private set; }
        public List<CaseDefinitionSO> AllCases { get; } = new List<CaseDefinitionSO>();
        public List<BoardLayoutConfigSO> AllBoardLayouts { get; } = new List<BoardLayoutConfigSO>();
        public List<ClueDefinitionSO> AllClues { get; } = new List<ClueDefinitionSO>();
        public List<SuspectDefinitionSO> AllSuspects { get; } = new List<SuspectDefinitionSO>();
        public List<DeductionRuleSO> AllDeductions { get; } = new List<DeductionRuleSO>();
        public List<DialogueGroupSO> AllDialogueGroups { get; } = new List<DialogueGroupSO>();
        public List<DialogueArraySO> AllDialogueArrays { get; } = new List<DialogueArraySO>();
        public List<DialogueEntrySO> AllDialogueEntries { get; } = new List<DialogueEntrySO>();

        public event Action OnDataChanged;

        public void Refresh()
        {
            AllCases.Clear();
            AllBoardLayouts.Clear();
            AllClues.Clear();
            AllSuspects.Clear();
            AllDeductions.Clear();
            AllDialogueGroups.Clear();
            AllDialogueArrays.Clear();
            AllDialogueEntries.Clear();

            string[] audioGuids = AssetDatabase.FindAssets("t:InvestigationAudioSettingsSO");
            if (audioGuids.Length > 0)
            {
                AudioSettings = AssetDatabase.LoadAssetAtPath<InvestigationAudioSettingsSO>(
                    AssetDatabase.GUIDToAssetPath(audioGuids[0]));
            }
            InvestigationAudioSettingsService.ActiveSettings = AudioSettings;

            string[] caseGuids = AssetDatabase.FindAssets("t:CaseDefinitionSO");
            foreach (string guid in caseGuids)
            {
                var so = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (so != null) AllCases.Add(so);
            }
            AllCases.Sort((a, b) => string.Compare(a.caseId, b.caseId, StringComparison.Ordinal));
            if (ActiveCase == null && AllCases.Count > 0)
            {
                ActiveCase = AllCases[0];
            }

            string[] layoutGuids = AssetDatabase.FindAssets("t:BoardLayoutConfigSO");
            foreach (string guid in layoutGuids)
            {
                var so = AssetDatabase.LoadAssetAtPath<BoardLayoutConfigSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (so != null) AllBoardLayouts.Add(so);
            }

            string[] suspectGuids = AssetDatabase.FindAssets("t:SuspectDefinitionSO");
            foreach (string guid in suspectGuids)
            {
                var so = AssetDatabase.LoadAssetAtPath<SuspectDefinitionSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (so != null) AllSuspects.Add(so);
            }
            AllSuspects.Sort((a, b) => a.boardIndex.CompareTo(b.boardIndex));

            string[] clueGuids = AssetDatabase.FindAssets("t:ClueDefinitionSO");
            foreach (string guid in clueGuids)
            {
                var so = AssetDatabase.LoadAssetAtPath<ClueDefinitionSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (so != null) AllClues.Add(so);
            }
            AllClues.Sort((a, b) => string.Compare(a.clueId, b.clueId, StringComparison.Ordinal));

            string[] deductionGuids = AssetDatabase.FindAssets("t:DeductionRuleSO");
            foreach (string guid in deductionGuids)
            {
                var so = AssetDatabase.LoadAssetAtPath<DeductionRuleSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (so != null) AllDeductions.Add(so);
            }
            AllDeductions.Sort((a, b) => string.Compare(a.deductionId, b.deductionId, StringComparison.Ordinal));

            string[] grpGuids = AssetDatabase.FindAssets("t:DialogueGroupSO");
            foreach (string guid in grpGuids)
            {
                var so = AssetDatabase.LoadAssetAtPath<DialogueGroupSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (so != null) AllDialogueGroups.Add(so);
            }
            AllDialogueGroups.Sort((a, b) => string.Compare(a.groupId, b.groupId, StringComparison.Ordinal));

            string[] arrGuids = AssetDatabase.FindAssets("t:DialogueArraySO");
            foreach (string guid in arrGuids)
            {
                var so = AssetDatabase.LoadAssetAtPath<DialogueArraySO>(AssetDatabase.GUIDToAssetPath(guid));
                if (so != null) AllDialogueArrays.Add(so);
            }
            AllDialogueArrays.Sort((a, b) => string.Compare(a.arrayId, b.arrayId, StringComparison.Ordinal));

            string[] entryGuids = AssetDatabase.FindAssets("t:DialogueEntrySO");
            foreach (string guid in entryGuids)
            {
                var so = AssetDatabase.LoadAssetAtPath<DialogueEntrySO>(AssetDatabase.GUIDToAssetPath(guid));
                if (so != null) AllDialogueEntries.Add(so);
            }
            AllDialogueEntries.Sort((a, b) => string.Compare(a.dialogueId, b.dialogueId, StringComparison.Ordinal));

            OnDataChanged?.Invoke();
        }

        public void SetActiveCase(CaseDefinitionSO caseSo)
        {
            ActiveCase = caseSo;
            Refresh();
        }

        public List<ClueDefinitionSO> FilterClues(
            string searchQuery,
            int categoryFilterIndex, // 0=All, 1=MainClue, 2=Clue, 3=Useless, 4=Suspect
            string suspectIdFilter,  // "" or "ALL" = All
            int statusFilterIndex)   // 0=All, 1=Complete, 2=NeedsAuthoring
        {
            string q = (searchQuery ?? "").Trim().ToLowerInvariant();
            return AllClues.Where(c =>
            {
                if (c == null) return false;

                if (categoryFilterIndex > 0)
                {
                    ClueCategory targetCat = (ClueCategory)(categoryFilterIndex - 1);
                    if (c.category != targetCat) return false;
                }

                if (!string.IsNullOrEmpty(suspectIdFilter) && suspectIdFilter != "ALL")
                {
                    if (suspectIdFilter == "UNASSIGNED")
                    {
                        if (!string.IsNullOrEmpty(c.assignedSuspectId)) return false;
                    }
                    else if (c.assignedSuspectId != suspectIdFilter)
                    {
                        return false;
                    }
                }

                if (statusFilterIndex == 1 && c.authoringStatus != AuthoringStatus.Complete) return false;
                if (statusFilterIndex == 2 && c.authoringStatus != AuthoringStatus.NeedsAuthoring) return false;

                if (!string.IsNullOrEmpty(q))
                {
                    bool match = (!string.IsNullOrEmpty(c.clueId) && c.clueId.ToLowerInvariant().Contains(q))
                        || (!string.IsNullOrEmpty(c.displayName) && c.displayName.ToLowerInvariant().Contains(q))
                        || (!string.IsNullOrEmpty(c.clueTag) && c.clueTag.ToLowerInvariant().Contains(q))
                        || (!string.IsNullOrEmpty(c.discoveryLocation) && c.discoveryLocation.ToLowerInvariant().Contains(q));
                    if (!match) return false;
                }

                return true;
            }).ToList();
        }

        public List<string> ValidateClue(ClueDefinitionSO clue)
        {
            var warnings = new List<string>();
            if (clue == null) return warnings;

            if (string.IsNullOrWhiteSpace(clue.clueId))
                warnings.Add("Clue ID is empty.");
            else if (AllClues.Count(c => c != null && c.clueId == clue.clueId) > 1)
                warnings.Add($"Duplicate Clue ID detected: '{clue.clueId}'.");

            if (clue.authoringStatus == AuthoringStatus.NeedsAuthoring)
                warnings.Add("Marked as 'Needs Authoring' — complete missing narrative/visual fields.");

            if (!Enum.IsDefined(typeof(ClueVisibilityOverride), clue.visibilityOverride))
                warnings.Add($"Clue '{clue.clueId}' has invalid Visibility Override value ({(int)clue.visibilityOverride}).");

            if (ActiveCase == null)
                warnings.Add("No Active CaseDefinitionSO selected; case-level visibility policy cannot be verified.");
            else if (!Enum.IsDefined(typeof(CaseVisibilityPolicy), ActiveCase.defaultVisibilityPolicy))
                warnings.Add($"Case '{ActiveCase.caseId}' has invalid CaseVisibilityPolicy ({(int)ActiveCase.defaultVisibilityPolicy}).");

            if (string.IsNullOrWhiteSpace(clue.displayName))
                warnings.Add("Display Name is empty.");
            if (string.IsNullOrWhiteSpace(clue.shortDescription))
                warnings.Add("Short Description is empty.");
            if (string.IsNullOrWhiteSpace(clue.detailedTranscript))
                warnings.Add("Detailed Transcript is empty.");
            if (clue.artwork == null)
                warnings.Add("Artwork Sprite is not assigned.");
            if (!clue.isSuspect && clue.worldPrefab == null)
                warnings.Add("World Prefab reference is not assigned.");

            if (!clue.isSuspect)
            {
                if (string.IsNullOrWhiteSpace(clue.assignedSuspectId))
                {
                    warnings.Add($"Clue '{clue.clueId}' has no Assigned Suspect ID (owner).");
                }
                else if (AllSuspects.All(s => s == null || s.suspectId != clue.assignedSuspectId))
                {
                    warnings.Add($"Clue '{clue.clueId}' references missing SuspectDefinitionSO '{clue.assignedSuspectId}'.");
                }

                if (clue.assignedBoardIndex >= 0 && AllSuspects.All(s => s == null || s.boardIndex != clue.assignedBoardIndex))
                {
                    warnings.Add($"Clue '{clue.clueId}' references invalid Board Index {clue.assignedBoardIndex} (no matching suspect).");
                }

                if (ActiveCase != null &&
                    ActiveCase.defaultVisibilityPolicy == CaseVisibilityPolicy.ShowAllByDefault &&
                    clue.visibilityOverride == ClueVisibilityOverride.AssignedSuspectOnly)
                {
                    warnings.Add($"Visibility conflict/override: Clue '{clue.clueId}' is restricted to AssignedSuspectOnly while Case '{ActiveCase.caseId}' uses ShowAllByDefault.");
                }
            }

            return warnings;
        }

        public int CountEffectivelySharedClues()
        {
            return AllClues.Count(c =>
                c != null &&
                !c.isSuspect &&
                ClueVisibilityService.ResolveEffectiveVisibility(c, ActiveCase) == EffectiveClueVisibility.ShowOnAllSuspectBoards);
        }

        public List<string> ValidateSuspect(SuspectDefinitionSO suspect)
        {
            var warnings = new List<string>();
            if (suspect == null) return warnings;

            if (string.IsNullOrWhiteSpace(suspect.suspectId))
                warnings.Add("Suspect ID is empty.");
            else if (AllSuspects.Count(s => s != null && s.suspectId == suspect.suspectId) > 1)
                warnings.Add($"Duplicate Suspect ID detected: '{suspect.suspectId}'.");

            if (string.IsNullOrWhiteSpace(suspect.displayName))
                warnings.Add("Display Name is empty.");
            if (suspect.portrait == null)
                warnings.Add("Portrait Sprite is not assigned.");
            if (AllSuspects.Count(s => s != null && s.boardIndex == suspect.boardIndex) > 1)
                warnings.Add($"Duplicate Board Index {suspect.boardIndex} shared with another suspect.");

            return warnings;
        }

        public ClueDefinitionSO RegisterPrefab(GameObject prefab)
        {
            if (prefab == null) return null;

            ClueDefinitionSO existing = AllClues.FirstOrDefault(
                c => c != null && (c.worldPrefab == prefab || c.clueId == prefab.name));

            PrefabRegistrationResult res = CluePrefabRegistryUtility.RegisterPrefabAsDraft(
                prefab,
                $"{LegacyInvestigationMigrator.DefaultDataRoot}/Clues",
                existing);

            if (res.createdNew && ActiveCase != null && !ActiveCase.clues.Contains(res.asset))
            {
                Undo.RecordObject(ActiveCase, "Add Registered Clue to Case");
                ActiveCase.clues.Add(res.asset);
                EditorUtility.SetDirty(ActiveCase);
            }

            AssetDatabase.SaveAssets();
            Refresh();
            return res.asset;
        }

        public ClueDefinitionSO CreateBlankClue()
        {
            string folder = $"{LegacyInvestigationMigrator.DefaultDataRoot}/Clues";
            CluePrefabRegistryUtility.EnsureFolderExists(folder);

            string uniqueId = $"NEW_CLUE_{AllClues.Count + 1}";
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/Clue_{uniqueId}.asset");

            var so = ScriptableObject.CreateInstance<ClueDefinitionSO>();
            so.clueId = uniqueId;
            so.displayName = "New Clue";
            so.category = ClueCategory.Clue;
            so.showOnAllSuspectBoards = false;
            so.authoringStatus = AuthoringStatus.NeedsAuthoring;
            so.authoringNotes = "Created via Investigation Designer.";

            AssetDatabase.CreateAsset(so, path);
            if (ActiveCase != null)
            {
                Undo.RecordObject(ActiveCase, "Add Clue to Case");
                ActiveCase.clues.Add(so);
                EditorUtility.SetDirty(ActiveCase);
            }
            AssetDatabase.SaveAssets();
            Refresh();
            return so;
        }

        public SuspectDefinitionSO CreateBlankSuspect()
        {
            string folder = $"{LegacyInvestigationMigrator.DefaultDataRoot}/Suspects";
            CluePrefabRegistryUtility.EnsureFolderExists(folder);

            string uniqueId = $"Suspect_{AllSuspects.Count + 1}Photo";
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/Suspect_{uniqueId}.asset");

            var so = ScriptableObject.CreateInstance<SuspectDefinitionSO>();
            so.suspectId = uniqueId;
            so.displayName = "New Suspect";
            so.boardIndex = AllSuspects.Count;
            so.startsUnlocked = true;
            so.authoringStatus = AuthoringStatus.NeedsAuthoring;

            AssetDatabase.CreateAsset(so, path);
            if (ActiveCase != null)
            {
                Undo.RecordObject(ActiveCase, "Add Suspect to Case");
                ActiveCase.suspects.Add(so);
                EditorUtility.SetDirty(ActiveCase);
            }
            AssetDatabase.SaveAssets();
            Refresh();
            return so;
        }

        public List<DeductionValidationIssue> ValidateDeduction(DeductionRuleSO rule)
        {
            return DeductionValidator.ValidateRule(rule, AllDeductions, ActiveCase);
        }

        public List<DeductionValidationIssue> ValidateVictoryConfig()
        {
            return DeductionValidator.ValidateCaseVictoryConfig(ActiveCase, AllDeductions);
        }

        public List<DeductionRuleSO> FilterDeductions(
            string searchQuery,
            string targetSuspectFilter, // "" or "ALL" = All, "UNASSIGNED" = empty
            int victoryFilterIndex,     // 0=All, 1=Required For Victory, 2=Optional
            int validationFilterIndex,  // 0=All, 1=Valid, 2=Incomplete (Warnings), 3=Invalid (Errors)
            int sortModeIndex)          // 0=ID, 1=Title, 2=Suspect
        {
            string q = (searchQuery ?? "").Trim().ToLowerInvariant();
            IEnumerable<DeductionRuleSO> query = AllDeductions.Where(d =>
            {
                if (d == null) return false;

                if (!string.IsNullOrEmpty(targetSuspectFilter) && targetSuspectFilter != "ALL")
                {
                    if (targetSuspectFilter == "UNASSIGNED")
                    {
                        if (!string.IsNullOrEmpty(d.targetSuspectId)) return false;
                    }
                    else if (d.targetSuspectId != targetSuspectFilter)
                    {
                        return false;
                    }
                }

                if (victoryFilterIndex == 1 && !d.requiredForVictory) return false;
                if (victoryFilterIndex == 2 && d.requiredForVictory) return false;

                if (validationFilterIndex > 0)
                {
                    var issues = ValidateDeduction(d);
                    bool hasError = issues.Any(i => i.severity == DeductionValidationSeverity.Error);
                    bool hasWarning = issues.Any(i => i.severity == DeductionValidationSeverity.Warning);

                    if (validationFilterIndex == 1 && (hasError || hasWarning)) return false;
                    if (validationFilterIndex == 2 && (!hasWarning || hasError)) return false;
                    if (validationFilterIndex == 3 && !hasError) return false;
                }

                if (!string.IsNullOrEmpty(q))
                {
                    bool match = (!string.IsNullOrEmpty(d.deductionId) && d.deductionId.ToLowerInvariant().Contains(q))
                        || (!string.IsNullOrEmpty(d.title) && d.title.ToLowerInvariant().Contains(q))
                        || (!string.IsNullOrEmpty(d.clueAId) && d.clueAId.ToLowerInvariant().Contains(q))
                        || (!string.IsNullOrEmpty(d.clueBId) && d.clueBId.ToLowerInvariant().Contains(q))
                        || (!string.IsNullOrEmpty(d.targetSuspectId) && d.targetSuspectId.ToLowerInvariant().Contains(q));
                    if (!match) return false;
                }

                return true;
            });

            switch (sortModeIndex)
            {
                case 1:
                    query = query.OrderBy(d => string.IsNullOrEmpty(d.title) ? d.deductionId : d.title, StringComparer.OrdinalIgnoreCase)
                                 .ThenBy(d => d.deductionId, StringComparer.Ordinal);
                    break;
                case 2:
                    query = query.OrderBy(d => d.boardIndex)
                                 .ThenBy(d => d.targetSuspectId ?? "", StringComparer.Ordinal)
                                 .ThenBy(d => d.deductionId, StringComparer.Ordinal);
                    break;
                default:
                    query = query.OrderBy(d => d.deductionId ?? "", StringComparer.Ordinal);
                    break;
            }

            return query.ToList();
        }

        public DeductionRuleSO CreateBlankDeduction(bool alsoCreateGraphNode = false)
        {
            string folder = $"{LegacyInvestigationMigrator.DefaultDataRoot}/Deductions";
            CluePrefabRegistryUtility.EnsureFolderExists(folder);

            int suffix = AllDeductions.Count + 1;
            string uniqueId = $"ded_{suffix}";
            while (AllDeductions.Any(d => d != null && d.deductionId == uniqueId))
            {
                suffix++;
                uniqueId = $"ded_{suffix}";
            }

            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/Deduction_{uniqueId}.asset");

            var so = ScriptableObject.CreateInstance<DeductionRuleSO>();
            so.deductionId = uniqueId;
            so.title = $"New Deduction {suffix}";
            so.requiredForVictory = true;
            so.enableCorrectDialogue = true;
            if (ActiveCase != null && ActiveCase.progression != null)
                so.progressionAsset = ActiveCase.progression;

            AssetDatabase.CreateAsset(so, path);
            if (ActiveCase != null)
            {
                Undo.RecordObject(ActiveCase, "Add Deduction to Case");
                ActiveCase.deductions.Add(so);
                EditorUtility.SetDirty(ActiveCase);
            }

            if (alsoCreateGraphNode)
            {
                EnsureGraphNodeForDeduction(so);
            }

            AssetDatabase.SaveAssets();
            Refresh();
            return so;
        }

        public InvestigationGraphNodeData EnsureGraphNodeForDeduction(DeductionRuleSO rule)
        {
            if (rule == null || ActiveCase == null || ActiveCase.graph == null) return null;

            var existing = ActiveCase.graph.nodes.FirstOrDefault(
                n => n != null && n.nodeType == InvestigationNodeType.Deduction && n.deductionAsset == rule);
            if (existing != null) return existing;

            Undo.RecordObject(ActiveCase.graph, "Create Graph Node for Deduction");
            int existingCount = ActiveCase.graph.nodes.Count(n => n != null && n.nodeType == InvestigationNodeType.Deduction);
            var node = new InvestigationGraphNodeData
            {
                nodeGuid = Guid.NewGuid().ToString("N"),
                nodeType = InvestigationNodeType.Deduction,
                title = string.IsNullOrEmpty(rule.title) ? rule.deductionId : rule.title,
                targetAssetId = rule.deductionId,
                deductionAsset = rule,
                position = new Vector2(420f, existingCount * 170f)
            };
            ActiveCase.graph.nodes.Add(node);
            EditorUtility.SetDirty(ActiveCase.graph);
            return node;
        }

        public List<InvestigationGraphNodeData> GetLinkedGraphNodes(DeductionRuleSO rule)
        {
            var result = new List<InvestigationGraphNodeData>();
            if (rule == null || ActiveCase == null || ActiveCase.graph == null) return result;

            foreach (var node in ActiveCase.graph.nodes)
            {
                if (node == null || node.nodeType != InvestigationNodeType.Deduction) continue;
                if (node.deductionAsset == rule || (!string.IsNullOrEmpty(rule.deductionId) && node.targetAssetId == rule.deductionId))
                    result.Add(node);
            }
            return result;
        }

        public void SyncGraphNodesForDeduction(DeductionRuleSO rule)
        {
            if (rule == null || ActiveCase == null || ActiveCase.graph == null) return;
            bool changed = false;
            string desiredTitle = string.IsNullOrEmpty(rule.title) ? rule.deductionId : rule.title;

            foreach (var node in ActiveCase.graph.nodes)
            {
                if (node == null || node.nodeType != InvestigationNodeType.Deduction) continue;
                if (node.deductionAsset != rule) continue;

                if (node.title != desiredTitle || node.targetAssetId != rule.deductionId)
                {
                    Undo.RecordObject(ActiveCase.graph, "Sync Graph Node With Deduction");
                    node.title = desiredTitle;
                    node.targetAssetId = rule.deductionId;
                    changed = true;
                }
            }

            if (changed)
            {
                EditorUtility.SetDirty(ActiveCase.graph);
            }
        }

        public List<DialogueGroupSO> FilterDialogueGroups(
            string searchQuery,
            string suspectFilter,  // "ALL", "GLOBAL", or suspectId
            int eventTypeFilterIndex) // 0=All, >0=(DialogueTriggerType)(index-1)
        {
            string q = (searchQuery ?? "").Trim().ToLowerInvariant();
            return AllDialogueGroups.Where(g =>
            {
                if (g == null) return false;

                if (!string.IsNullOrEmpty(suspectFilter) && suspectFilter != "ALL")
                {
                    if (suspectFilter == "GLOBAL")
                    {
                        if (!string.IsNullOrEmpty(g.associatedSuspectId)) return false;
                    }
                    else if (g.associatedSuspectId != suspectFilter)
                    {
                        return false;
                    }
                }

                if (eventTypeFilterIndex > 0)
                {
                    var targetType = (DialogueTriggerType)(eventTypeFilterIndex - 1);
                    if (!g.MatchesEventType(targetType)) return false;
                }

                if (!string.IsNullOrEmpty(q))
                {
                    bool match = (!string.IsNullOrEmpty(g.groupId) && g.groupId.ToLowerInvariant().Contains(q))
                        || (!string.IsNullOrEmpty(g.groupName) && g.groupName.ToLowerInvariant().Contains(q))
                        || (!string.IsNullOrEmpty(g.associatedSuspectId) && g.associatedSuspectId.ToLowerInvariant().Contains(q));
                    if (!match) return false;
                }

                return true;
            }).ToList();
        }

        public DialogueGroupSO CreateBlankDialogueGroup()
        {
            string folder = $"{LegacyInvestigationMigrator.DefaultDataRoot}/Dialogue";
            CluePrefabRegistryUtility.EnsureFolderExists(folder);

            int suffix = AllDialogueGroups.Count + 1;
            string uniqueId = $"react_group_{suffix}";
            while (AllDialogueGroups.Any(g => g != null && g.groupId == uniqueId))
            {
                suffix++;
                uniqueId = $"react_group_{suffix}";
            }

            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/DialogueGroup_{uniqueId}.asset");

            var so = ScriptableObject.CreateInstance<DialogueGroupSO>();
            so.groupId = uniqueId;
            so.groupName = $"New Reaction Group {suffix}";
            so.triggerType = DialogueTriggerType.IncorrectConnection;
            so.applicableEventTypes = new List<DialogueTriggerType> { DialogueTriggerType.IncorrectConnection };
            so.enabled = true;

            AssetDatabase.CreateAsset(so, path);
            if (ActiveCase != null)
            {
                Undo.RecordObject(ActiveCase, "Add Dialogue Group to Case");
                ActiveCase.dialogueGroups.Add(so);
                EditorUtility.SetDirty(ActiveCase);
            }
            AssetDatabase.SaveAssets();
            Refresh();
            return so;
        }

        public DialogueEntrySO CreateDialogueEntryForGroup(DialogueGroupSO targetGroup)
        {
            string folder = $"{LegacyInvestigationMigrator.DefaultDataRoot}/Dialogue/Entries";
            CluePrefabRegistryUtility.EnsureFolderExists(folder);

            int suffix = AllDialogueEntries.Count + 1;
            string uniqueId = $"line_{suffix}";
            while (AllDialogueEntries.Any(e => e != null && e.dialogueId == uniqueId))
            {
                suffix++;
                uniqueId = $"line_{suffix}";
            }

            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/DialogueEntry_{uniqueId}.asset");

            var entry = ScriptableObject.CreateInstance<DialogueEntrySO>();
            entry.dialogueId = uniqueId;
            entry.speaker = "Detective Rajappan";
            entry.text = "Hmm... let me examine that clue connection.";
            entry.enabled = true;

            AssetDatabase.CreateAsset(entry, path);
            if (targetGroup != null)
            {
                Undo.RecordObject(targetGroup, "Add Dialogue Entry to Group");
                targetGroup.entries.Add(entry);
                EditorUtility.SetDirty(targetGroup);
            }
            AssetDatabase.SaveAssets();
            Refresh();
            return entry;
        }

        public List<DialogueArraySO> FilterDialogueArrays(
            string searchQuery,
            int selectionModeFilterIndex, // 0=All, >0=(DialoguePlaybackMode)(index-1)
            int repeatPolicyFilterIndex)  // 0=All, >0=(DialogueRepeatPolicy)(index-1)
        {
            string q = (searchQuery ?? "").Trim().ToLowerInvariant();
            return AllDialogueArrays.Where(a =>
            {
                if (a == null) return false;
                if (selectionModeFilterIndex > 0 && a.playbackMode != (DialoguePlaybackMode)(selectionModeFilterIndex - 1))
                    return false;
                if (repeatPolicyFilterIndex > 0 && a.repeatPolicy != (DialogueRepeatPolicy)(repeatPolicyFilterIndex - 1))
                    return false;
                if (!string.IsNullOrEmpty(q))
                {
                    bool match = (!string.IsNullOrEmpty(a.arrayId) && a.arrayId.ToLowerInvariant().Contains(q))
                        || (!string.IsNullOrEmpty(a.displayName) && a.displayName.ToLowerInvariant().Contains(q));
                    if (!match) return false;
                }
                return true;
            }).ToList();
        }

        public DialogueArraySO CreateBlankDialogueArray()
        {
            string folder = $"{LegacyInvestigationMigrator.DefaultDataRoot}/Dialogue/Arrays";
            CluePrefabRegistryUtility.EnsureFolderExists(folder);

            int suffix = AllDialogueArrays.Count + 1;
            string uniqueId = $"array_{suffix}";
            while (AllDialogueArrays.Any(a => a != null && a.arrayId == uniqueId))
            {
                suffix++;
                uniqueId = $"array_{suffix}";
            }

            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/DialogueArray_{uniqueId}.asset");
            var arr = ScriptableObject.CreateInstance<DialogueArraySO>();
            arr.arrayId = uniqueId;
            arr.displayName = $"New Dialogue Array {suffix}";
            arr.enabled = true;
            arr.playbackMode = DialoguePlaybackMode.ShuffleBag;
            arr.repeatPolicy = DialogueRepeatPolicy.RepeatIndefinitely;

            AssetDatabase.CreateAsset(arr, path);
            AssetDatabase.SaveAssets();
            Refresh();
            return arr;
        }

        public DialogueArraySO DuplicateDialogueArray(DialogueArraySO source)
        {
            if (source == null) return null;
            string folder = $"{LegacyInvestigationMigrator.DefaultDataRoot}/Dialogue/Arrays";
            CluePrefabRegistryUtility.EnsureFolderExists(folder);

            string baseId = string.IsNullOrEmpty(source.arrayId) ? source.name : source.arrayId;
            int suffix = 1;
            string uniqueId = $"{baseId}_copy";
            while (AllDialogueArrays.Any(a => a != null && a.arrayId == uniqueId))
            {
                suffix++;
                uniqueId = $"{baseId}_copy{suffix}";
            }

            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/DialogueArray_{uniqueId}.asset");
            var copy = UnityEngine.Object.Instantiate(source);
            copy.arrayId = uniqueId;
            copy.displayName = $"{source.displayName} (Copy)";
            AssetDatabase.CreateAsset(copy, path);
            AssetDatabase.SaveAssets();
            Refresh();
            return copy;
        }

        public DialogueEntrySO CreateDialogueEntryForArray(DialogueArraySO targetArray)
        {
            var entry = CreateDialogueEntryForGroup(null);
            if (targetArray != null && entry != null)
            {
                Undo.RecordObject(targetArray, "Add Dialogue Entry to Array");
                targetArray.entries.Add(entry);
                EditorUtility.SetDirty(targetArray);
                AssetDatabase.SaveAssets();
                Refresh();
            }
            return entry;
        }

        public CaseDefinitionSO CreateBlankCase(string folderOverride = null)
        {
            string folder = string.IsNullOrEmpty(folderOverride)
                ? $"{LegacyInvestigationMigrator.DefaultDataRoot}/Cases"
                : folderOverride;
            CluePrefabRegistryUtility.EnsureFolderExists(folder);

            int suffix = AllCases.Count + 1;
            string uniqueId = $"case_{suffix}";
            while (AllCases.Any(c => c != null && c.caseId == uniqueId))
            {
                suffix++;
                uniqueId = $"case_{suffix}";
            }

            var prog = ScriptableObject.CreateInstance<InvestigationProgressionSO>();
            AssetDatabase.CreateAsset(prog, AssetDatabase.GenerateUniqueAssetPath($"{folder}/Progression_{uniqueId}.asset"));

            var layout = ScriptableObject.CreateInstance<BoardLayoutConfigSO>();
            layout.boardId = $"{uniqueId}_board";
            layout.displayName = $"Default Layout ({uniqueId})";
            AssetDatabase.CreateAsset(layout, AssetDatabase.GenerateUniqueAssetPath($"{folder}/BoardLayout_{uniqueId}.asset"));

            var caseSo = ScriptableObject.CreateInstance<CaseDefinitionSO>();
            caseSo.caseId = uniqueId;
            caseSo.caseTitle = $"New Case {suffix}";
            caseSo.progression = prog;
            caseSo.boardLayout = layout;

            AssetDatabase.CreateAsset(caseSo, AssetDatabase.GenerateUniqueAssetPath($"{folder}/Case_{uniqueId}.asset"));
            AssetDatabase.SaveAssets();
            Refresh();
            return caseSo;
        }

        /// <summary>
        /// Safely duplicates a case:
        /// - Clones case-owned mutable sub-assets (Progression, Graph, BoardLayout) into a new case folder.
        /// - Preserves intentional shared references (Suspects, Clues, Deductions, DialogueGroups) without corrupting the source.
        /// </summary>
        public CaseDefinitionSO DuplicateCaseSafely(CaseDefinitionSO source, string folderOverride = null)
        {
            if (source == null) return null;

            string baseId = string.IsNullOrEmpty(source.caseId) ? source.name : source.caseId;
            int suffix = 1;
            string uniqueId = $"{baseId}_copy";
            while (AllCases.Any(c => c != null && c.caseId == uniqueId))
            {
                suffix++;
                uniqueId = $"{baseId}_copy{suffix}";
            }

            string folder = string.IsNullOrEmpty(folderOverride)
                ? $"{LegacyInvestigationMigrator.DefaultDataRoot}/Cases/{uniqueId}"
                : folderOverride;
            CluePrefabRegistryUtility.EnsureFolderExists(folder);

            var dup = UnityEngine.Object.Instantiate(source);
            dup.caseId = uniqueId;
            dup.caseTitle = $"{source.caseTitle} (Copy)";

            // Clone case-owned mutable assets
            if (source.progression != null)
            {
                var progCopy = UnityEngine.Object.Instantiate(source.progression);
                AssetDatabase.CreateAsset(progCopy, AssetDatabase.GenerateUniqueAssetPath($"{folder}/Progression_{uniqueId}.asset"));
                dup.progression = progCopy;
            }
            if (source.graph != null)
            {
                var graphCopy = UnityEngine.Object.Instantiate(source.graph);
                graphCopy.graphName = $"{source.graph.graphName} ({uniqueId})";
                AssetDatabase.CreateAsset(graphCopy, AssetDatabase.GenerateUniqueAssetPath($"{folder}/Graph_{uniqueId}.asset"));
                dup.graph = graphCopy;
            }
            if (source.boardLayout != null)
            {
                var layoutCopy = UnityEngine.Object.Instantiate(source.boardLayout);
                layoutCopy.boardId = $"{source.boardLayout.boardId}_{uniqueId}";
                AssetDatabase.CreateAsset(layoutCopy, AssetDatabase.GenerateUniqueAssetPath($"{folder}/BoardLayout_{uniqueId}.asset"));
                dup.boardLayout = layoutCopy;
            }

            AssetDatabase.CreateAsset(dup, AssetDatabase.GenerateUniqueAssetPath($"{folder}/Case_{uniqueId}.asset"));
            AssetDatabase.SaveAssets();
            Refresh();
            return dup;
        }

        public BoardLayoutConfigSO CreateBlankBoardLayout(string folderOverride = null)
        {
            string folder = string.IsNullOrEmpty(folderOverride)
                ? $"{LegacyInvestigationMigrator.DefaultDataRoot}/Boards"
                : folderOverride;
            CluePrefabRegistryUtility.EnsureFolderExists(folder);

            int suffix = AllBoardLayouts.Count + 1;
            string uniqueId = $"board_layout_{suffix}";
            var layout = ScriptableObject.CreateInstance<BoardLayoutConfigSO>();
            layout.boardId = uniqueId;
            layout.displayName = $"Board Layout {suffix}";
            AssetDatabase.CreateAsset(layout, AssetDatabase.GenerateUniqueAssetPath($"{folder}/BoardLayout_{uniqueId}.asset"));
            AssetDatabase.SaveAssets();
            Refresh();
            return layout;
        }

        public void EnsureBoardDefinitionsFromSuspects(CaseDefinitionSO caseDef)
        {
            if (caseDef == null || caseDef.suspects == null) return;
            if (caseDef.boardDefinitions == null) caseDef.boardDefinitions = new List<BoardDefinitionData>();
            if (caseDef.boardDefinitions.Count > 0) return;

            Undo.RecordObject(caseDef, "Populate Board Definitions From Suspects");
            foreach (var s in caseDef.suspects.OrderBy(x => x != null ? x.boardIndex : int.MaxValue))
            {
                if (s == null) continue;
                caseDef.boardDefinitions.Add(new BoardDefinitionData
                {
                    boardIndex = s.boardIndex,
                    boardId = $"board_{s.boardIndex}_{s.suspectId}",
                    displayName = string.IsNullOrEmpty(s.boardTitle) ? s.displayName : s.boardTitle,
                    assignedSuspectId = s.suspectId,
                    startsUnlocked = s.startsUnlocked,
                    layoutOverride = caseDef.boardLayout,
                    boardDialogueGroupIds = s.dialogueGroupIds != null ? new List<string>(s.dialogueGroupIds) : new List<string>()
                });
            }
            EditorUtility.SetDirty(caseDef);
        }

        public InvestigationAudioSettingsSO EnsureAudioSettingsAsset(string folderOverride = null)
        {
            if (AudioSettings != null) return AudioSettings;

            string folder = string.IsNullOrEmpty(folderOverride)
                ? LegacyInvestigationMigrator.DefaultDataRoot
                : folderOverride;
            CluePrefabRegistryUtility.EnsureFolderExists(folder);

            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/InvestigationAudioSettings.asset");
            var so = ScriptableObject.CreateInstance<InvestigationAudioSettingsSO>();
            so.ResetToDefaults();
            AssetDatabase.CreateAsset(so, path);
            AssetDatabase.SaveAssets();
            AudioSettings = so;
            InvestigationAudioSettingsService.ActiveSettings = so;
            OnDataChanged?.Invoke();
            return so;
        }

        public bool HasAnyDirtyAssets()
        {
            if (AudioSettings != null && EditorUtility.IsDirty(AudioSettings)) return true;
            if (AllCases.Any(c => c != null && EditorUtility.IsDirty(c))) return true;
            if (AllBoardLayouts.Any(b => b != null && EditorUtility.IsDirty(b))) return true;
            if (ActiveCase != null && EditorUtility.IsDirty(ActiveCase)) return true;
            if (ActiveCase != null && ActiveCase.graph != null && EditorUtility.IsDirty(ActiveCase.graph)) return true;
            if (ActiveCase != null && ActiveCase.progression != null && EditorUtility.IsDirty(ActiveCase.progression)) return true;
            if (AllClues.Any(c => c != null && EditorUtility.IsDirty(c))) return true;
            if (AllSuspects.Any(s => s != null && EditorUtility.IsDirty(s))) return true;
            if (AllDeductions.Any(d => d != null && EditorUtility.IsDirty(d))) return true;
            if (AllDialogueGroups.Any(g => g != null && EditorUtility.IsDirty(g))) return true;
            if (AllDialogueArrays.Any(a => a != null && EditorUtility.IsDirty(a))) return true;
            if (AllDialogueEntries.Any(e => e != null && EditorUtility.IsDirty(e))) return true;
            return false;
        }

        public void SaveAllDirtyAssets()
        {
            AssetDatabase.SaveAssets();
            OnDataChanged?.Invoke();
        }
    }
}
