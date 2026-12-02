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
    /// Right-hand inspector and validation panel for the Visual Investigation Graph.
    /// </summary>
    public class InvestigationGraphNodeInspector : VisualElement
    {
        private readonly InvestigationGraphController controller;
        private readonly Action<string> onNodeUpdated;
        private readonly Action<string> onSelectAndFrameNode;
        private readonly Action<DeductionRuleSO> onOpenInDeductionDesigner;

        private ScrollView inspectorScroll;
        private ScrollView validationScroll;
        private Label validationHeader;
        private InvestigationGraphNodeData selectedNode;
        private List<InvestigationGraphValidationIssue> currentIssues = new List<InvestigationGraphValidationIssue>();
        private bool showNarrativeDetails;

        public InvestigationGraphNodeInspector(
            InvestigationGraphController controller,
            Action<string> onNodeUpdated,
            Action<string> onSelectAndFrameNode,
            Action<DeductionRuleSO> onOpenInDeductionDesigner = null)
        {
            this.controller = controller;
            this.onNodeUpdated = onNodeUpdated;
            this.onSelectAndFrameNode = onSelectAndFrameNode;
            this.onOpenInDeductionDesigner = onOpenInDeductionDesigner;

            style.flexGrow = 1;
            style.backgroundColor = new Color(0.15f, 0.15f, 0.16f);

            var split = new TwoPaneSplitView(1, 210, TwoPaneSplitViewOrientation.Vertical);
            split.style.flexGrow = 1;
            Add(split);

            inspectorScroll = new ScrollView();
            inspectorScroll.style.paddingLeft = 10;
            inspectorScroll.style.paddingRight = 10;
            inspectorScroll.style.paddingTop = 10;
            split.Add(inspectorScroll);

            var valBox = new VisualElement();
            valBox.style.paddingLeft = 10;
            valBox.style.paddingRight = 10;
            valBox.style.paddingTop = 6;
            valBox.style.borderTopWidth = 1;
            valBox.style.borderTopColor = new Color(0.24f, 0.24f, 0.26f);

            validationHeader = new Label("Graph Validation (0)")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 4 }
            };
            valBox.Add(validationHeader);

            validationScroll = new ScrollView();
            validationScroll.style.flexGrow = 1;
            valBox.Add(validationScroll);
            split.Add(valBox);

            InspectNode(null);
        }

        public void SetValidationVisible(bool visible)
        {
            validationScroll.parent.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void RefreshValidation(List<InvestigationGraphValidationIssue> issues)
        {
            currentIssues = issues ?? new List<InvestigationGraphValidationIssue>();
            validationScroll.Clear();

            int errors = currentIssues.Count(i => i.severity == GraphValidationSeverity.Error);
            int warnings = currentIssues.Count(i => i.severity == GraphValidationSeverity.Warning);
            validationHeader.text = $"Graph Validation ({errors} Errors, {warnings} Warnings, {currentIssues.Count} Total)";

            if (currentIssues.Count == 0)
            {
                validationScroll.Add(new Label("✓ Graph passed all validation checks.")
                {
                    style = { color = new Color(0.55f, 0.9f, 0.62f), fontSize = 11 }
                });
            }
            else
            {
                foreach (var iss in currentIssues)
                {
                    var row = new VisualElement();
                    row.AddToClassList("id-list-item");
                    row.style.flexDirection = FlexDirection.Row;

                    var badge = new Label(iss.severity.ToString().ToUpperInvariant());
                    badge.AddToClassList(iss.severity == GraphValidationSeverity.Error ? "id-badge-error" :
                                         iss.severity == GraphValidationSeverity.Warning ? "id-badge-warning" : "id-badge-ok");
                    badge.style.marginRight = 6;

                    var msg = new Label(iss.message) { style = { fontSize = 10.5f, flexShrink = 1, flexGrow = 1, whiteSpace = WhiteSpace.Normal } };
                    row.Add(badge);
                    row.Add(msg);

                    if (!string.IsNullOrEmpty(iss.nodeGuid))
                    {
                        string guid = iss.nodeGuid;
                        row.RegisterCallback<MouseDownEvent>(_ => onSelectAndFrameNode?.Invoke(guid));
                        row.tooltip = "Click to select and frame affected node";
                    }

                    validationScroll.Add(row);
                }
            }

            if (selectedNode != null)
                InspectNode(selectedNode);
        }

        public void InspectNode(InvestigationGraphNodeData node)
        {
            selectedNode = node;
            inspectorScroll.Clear();

            if (node == null)
            {
                inspectorScroll.Add(new Label("Node Inspector") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, marginBottom = 6 } });
                inspectorScroll.Add(new Label("Select any node on the canvas to inspect and edit its references and configuration.")
                {
                    style = { color = new Color(0.65f, 0.65f, 0.65f), whiteSpace = WhiteSpace.Normal }
                });
                return;
            }

            inspectorScroll.Add(new Label($"{node.nodeType} Node Inspector")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 14, marginBottom = 6 }
            });

            // Node-specific validation warnings
            var nodeIssues = currentIssues.Where(i => i.nodeGuid == node.nodeGuid).ToList();
            if (nodeIssues.Count > 0)
            {
                var box = new VisualElement();
                box.AddToClassList("id-card-box");
                foreach (var iss in nodeIssues)
                    box.Add(new Label($"[{iss.severity}] {iss.message}") { style = { fontSize = 10.5f, whiteSpace = WhiteSpace.Normal } });
                inspectorScroll.Add(box);
            }

            // Read-only stable GUID
            var guidField = new TextField("Node GUID") { value = node.nodeGuid };
            guidField.SetEnabled(false);
            inspectorScroll.Add(guidField);

            var titleField = new TextField("Display Title") { value = node.title };
            titleField.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Node Title");
                node.title = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(titleField);

            switch (node.nodeType)
            {
                case InvestigationNodeType.Clue:
                    BuildClueInspector(node);
                    break;
                case InvestigationNodeType.Suspect:
                    BuildSuspectInspector(node);
                    break;
                case InvestigationNodeType.Connection:
                    BuildConnectionInspector(node);
                    break;
                case InvestigationNodeType.Deduction:
                    BuildDeductionInspector(node);
                    break;
                case InvestigationNodeType.Condition:
                    BuildConditionInspector(node);
                    break;
                case InvestigationNodeType.Dialogue:
                    BuildDialogueInspector(node);
                    break;
                case InvestigationNodeType.Event:
                    BuildEventInspector(node);
                    break;
                case InvestigationNodeType.Progression:
                    BuildProgressionInspector(node);
                    break;
            }

            var commentField = new TextField("Comment / Notes") { value = node.comment, multiline = true };
            commentField.style.minHeight = 45;
            commentField.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Node Comment");
                node.comment = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(commentField);
        }

        private void BuildClueInspector(InvestigationGraphNodeData node)
        {
            AddAssetPickerWithPing("Clue Asset", node.clueAsset, typeof(ClueDefinitionSO), obj =>
            {
                node.clueAsset = obj as ClueDefinitionSO;
                node.targetAssetId = node.clueAsset != null ? node.clueAsset.clueId : "";
                if (node.clueAsset != null && !string.IsNullOrEmpty(node.clueAsset.displayName))
                    node.title = node.clueAsset.displayName;
                InspectNode(node);
            });

            if (node.clueAsset != null)
            {
                AddReadOnlyField("Clue ID", node.clueAsset.clueId);
                AddReadOnlyField("Category", node.clueAsset.category.ToString());
                AddReadOnlyField("Original Owner", node.clueAsset.assignedSuspectId);
                AddReadOnlyField("Visibility Mode", node.clueAsset.visibilityOverride.ToString());
                AddReadOnlyField("Discovery Req", node.clueAsset.discoveryRequirementNote);
            }
        }

        private void BuildSuspectInspector(InvestigationGraphNodeData node)
        {
            AddAssetPickerWithPing("Suspect Asset", node.suspectAsset, typeof(SuspectDefinitionSO), obj =>
            {
                node.suspectAsset = obj as SuspectDefinitionSO;
                node.targetAssetId = node.suspectAsset != null ? node.suspectAsset.suspectId : "";
                if (node.suspectAsset != null && !string.IsNullOrEmpty(node.suspectAsset.displayName))
                    node.title = node.suspectAsset.displayName;
                InspectNode(node);
            });

            if (node.suspectAsset != null)
            {
                AddReadOnlyField("Suspect ID", node.suspectAsset.suspectId);
                AddReadOnlyField("Display Name", node.suspectAsset.displayName);
                AddReadOnlyField("Board Index", node.suspectAsset.boardIndex.ToString());
            }
        }

        private void BuildConnectionInspector(InvestigationGraphNodeData node)
        {
            AddAssetPickerWithPing("First Clue", node.clueAsset, typeof(ClueDefinitionSO), obj => node.clueAsset = obj as ClueDefinitionSO);
            AddAssetPickerWithPing("Second Clue", node.secondaryClueAsset, typeof(ClueDefinitionSO), obj => node.secondaryClueAsset = obj as ClueDefinitionSO);
            AddAssetPickerWithPing("Target Suspect", node.suspectAsset, typeof(SuspectDefinitionSO), obj => node.suspectAsset = obj as SuspectDefinitionSO);

            var types = new List<string> { "EvidenceToSuspect", "EvidenceToEvidence", "MotiveLink", "Contradiction" };
            int idx = Mathf.Max(0, types.IndexOf(node.connectionType));
            var typeDrop = new DropdownField("Connection Type", types, idx);
            typeDrop.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Connection Type");
                node.connectionType = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(typeDrop);

            var condField = new TextField("Condition Notes") { value = node.connectionConditionSummary };
            condField.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Connection Condition");
                node.connectionConditionSummary = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(condField);
        }

        private void BuildDeductionInspector(InvestigationGraphNodeData node)
        {
            AddAssetPickerWithPing("Deduction Rule", node.deductionAsset, typeof(DeductionRuleSO), obj =>
            {
                node.deductionAsset = obj as DeductionRuleSO;
                node.targetAssetId = node.deductionAsset != null ? node.deductionAsset.deductionId : "";
                if (node.deductionAsset != null && !string.IsNullOrEmpty(node.deductionAsset.title))
                    node.title = node.deductionAsset.title;
                InspectNode(node);
            });

            if (node.deductionAsset != null)
            {
                AddReadOnlyField("Title", string.IsNullOrWhiteSpace(node.deductionAsset.title) ? "(Untitled)" : node.deductionAsset.title);
                AddReadOnlyField("Deduction ID", node.deductionAsset.deductionId);
                AddReadOnlyField("Target Suspect", node.deductionAsset.targetSuspectId);
                AddReadOnlyField("Required Clue A", node.deductionAsset.clueAId);
                AddReadOnlyField("Required Clue B", node.deductionAsset.clueBId);
                AddReadOnlyField("Req Mode", node.deductionAsset.requirementMode.ToString());
                if (node.deductionAsset.additionalClueIds != null && node.deductionAsset.additionalClueIds.Count > 0)
                    AddReadOnlyField("Additional Clues", string.Join(", ", node.deductionAsset.additionalClueIds));
                AddReadOnlyField("Required For Victory", node.deductionAsset.requiredForVictory ? "Yes" : "No");

                AddCollapsibleNarrativeSection(node.deductionAsset);

                if (onOpenInDeductionDesigner != null)
                {
                    var openBtn = new Button(() => onOpenInDeductionDesigner(node.deductionAsset))
                    {
                        text = "Open in Deduction Designer"
                    };
                    openBtn.style.marginTop = 8;
                    inspectorScroll.Add(openBtn);
                }
            }
            else if (!string.IsNullOrEmpty(node.targetAssetId))
            {
                AddReadOnlyField("Missing Ref ID", node.targetAssetId);
            }
        }

        private void BuildConditionInspector(InvestigationGraphNodeData node)
        {
            var condTypes = new List<string>
            {
                "ClueDiscovered",
                "SuspectUnlocked",
                "DeductionCompleted",
                "BoardUnlocked",
                "InvestigationStageReached",
                "AllSatisfied",
                "AnySatisfied"
            };
            int idx = Mathf.Max(0, condTypes.IndexOf(node.conditionType));
            var drop = new DropdownField("Condition Type", condTypes, idx);
            drop.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Condition Type");
                node.conditionType = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(drop);

            var targetField = new TextField("Target ID") { value = node.conditionTargetId };
            targetField.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Condition Target");
                node.conditionTargetId = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(targetField);

            var valField = new TextField("Required Value") { value = node.conditionRequiredValue };
            valField.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Condition Value");
                node.conditionRequiredValue = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(valField);
        }

        private void BuildDialogueInspector(InvestigationGraphNodeData node)
        {
            AddAssetPickerWithPing("Dialogue Group", node.dialogueGroupAsset, typeof(DialogueGroupSO), obj =>
            {
                node.dialogueGroupAsset = obj as DialogueGroupSO;
                node.targetAssetId = node.dialogueGroupAsset != null ? node.dialogueGroupAsset.groupId : "";
            });
            AddAssetPickerWithPing("Dialogue Array", node.dialogueArrayAsset, typeof(DialogueArraySO), obj => node.dialogueArrayAsset = obj as DialogueArraySO);

            var trigField = new EnumField("Trigger Context", node.dialogueTriggerContext);
            trigField.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Dialogue Trigger Context");
                node.dialogueTriggerContext = (DialogueTriggerType)evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(trigField);

            var condField = new TextField("Condition Ref ID") { value = node.dialogueConditionId };
            condField.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Dialogue Condition ID");
                node.dialogueConditionId = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(condField);
        }

        private void BuildEventInspector(InvestigationGraphNodeData node)
        {
            var eventTypes = new List<string>
            {
                "ClueDiscovered",
                "CorrectConnection",
                "IncorrectConnection",
                "DeductionCompleted",
                "SuspectSwitched",
                "BoardOpened",
                "BoardClosed",
                "MilestoneReached"
            };
            int idx = Mathf.Max(0, eventTypes.IndexOf(node.eventCategory));
            var drop = new DropdownField("Event Category", eventTypes, idx);
            drop.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Event Category");
                node.eventCategory = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(drop);

            var paramField = new TextField("Event Parameter") { value = node.eventParameter };
            paramField.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Event Parameter");
                node.eventParameter = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(paramField);
        }

        private void BuildProgressionInspector(InvestigationGraphNodeData node)
        {
            AddAssetPickerWithPing("Progression Asset", node.progressionAsset, typeof(InvestigationProgressionSO),
                obj => node.progressionAsset = obj as InvestigationProgressionSO);

            var stageField = new TextField("Stage Reference") { value = node.progressionStageId };
            stageField.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Progression Stage");
                node.progressionStageId = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(stageField);

            var unlockField = new TextField("Unlock Target ID") { value = node.unlockTargetId };
            unlockField.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Progression Unlock Target");
                node.unlockTargetId = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(unlockField);

            var reqField = new TextField("Required Conditions") { value = node.progressionRequirementSummary };
            reqField.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo("Edit Progression Requirements");
                node.progressionRequirementSummary = evt.newValue;
                MarkDirtyAndNotify(node.nodeGuid);
            });
            inspectorScroll.Add(reqField);
        }

        private void AddAssetPickerWithPing(string label, UnityEngine.Object currentValue, Type assetType, Action<UnityEngine.Object> onChanged)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 2 } };
            var picker = new ObjectField(label)
            {
                objectType = assetType,
                value = currentValue,
                allowSceneObjects = false
            };
            picker.style.flexGrow = 1;
            picker.RegisterValueChangedCallback(evt =>
            {
                controller.RecordUndo($"Assign {label}");
                onChanged?.Invoke(evt.newValue);
                MarkDirtyAndNotify(selectedNode?.nodeGuid);
            });
            row.Add(picker);

            var pingBtn = new Button(() =>
            {
                if (currentValue != null) EditorGUIUtility.PingObject(currentValue);
            })
            { text = "Ping" };
            pingBtn.SetEnabled(currentValue != null);
            row.Add(pingBtn);

            inspectorScroll.Add(row);
        }

        private void AddReadOnlyField(string label, string value)
        {
            var f = new TextField(label) { value = value ?? "" };
            f.SetEnabled(false);
            inspectorScroll.Add(f);
        }

        private void AddCollapsibleNarrativeSection(DeductionRuleSO rule)
        {
            if (rule == null) return;

            bool hasDesc = !string.IsNullOrWhiteSpace(rule.description);
            bool hasNarrative = !string.IsNullOrWhiteSpace(rule.deductionNarrative);
            bool hasDiary = !string.IsNullOrWhiteSpace(rule.diaryEntry);

            if (!hasDesc && !hasNarrative && !hasDiary)
                return;

            var foldout = new Foldout
            {
                text = "Narrative & Descriptions",
                value = showNarrativeDetails,
                name = "narrative-foldout"
            };
            foldout.style.marginTop = 8;
            foldout.style.marginBottom = 4;
            foldout.RegisterValueChangedCallback(evt => showNarrativeDetails = evt.newValue);

            if (hasDesc)
                AddNarrativeCard(foldout, "DESCRIPTION", rule.description, "full-description-text", false);

            if (hasNarrative)
                AddNarrativeCard(foldout, "DEDUCTION NARRATIVE", rule.deductionNarrative, "deduction-narrative-text", false);

            if (hasDiary)
                AddNarrativeCard(foldout, "DIARY ENTRY", rule.diaryEntry, "diary-entry-text", true);

            inspectorScroll.Add(foldout);
        }

        private static void AddNarrativeCard(VisualElement parent, string heading, string bodyText, string textElementName, bool richText)
        {
            var card = new VisualElement();
            card.style.backgroundColor = new Color(0.11f, 0.11f, 0.12f);
            card.style.borderTopWidth = 1;
            card.style.borderBottomWidth = 1;
            card.style.borderLeftWidth = 1;
            card.style.borderRightWidth = 1;
            var borderColor = new Color(0.24f, 0.24f, 0.26f);
            card.style.borderTopColor = borderColor;
            card.style.borderBottomColor = borderColor;
            card.style.borderLeftColor = borderColor;
            card.style.borderRightColor = borderColor;
            card.style.borderTopLeftRadius = 4;
            card.style.borderTopRightRadius = 4;
            card.style.borderBottomLeftRadius = 4;
            card.style.borderBottomRightRadius = 4;
            card.style.paddingTop = 6;
            card.style.paddingBottom = 6;
            card.style.paddingLeft = 8;
            card.style.paddingRight = 8;
            card.style.marginTop = 4;

            var headerLabel = new Label(heading);
            headerLabel.style.fontSize = 9.5f;
            headerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            headerLabel.style.color = new Color(0.58f, 0.62f, 0.68f);
            headerLabel.style.marginBottom = 3;
            card.Add(headerLabel);

            var bodyLabel = new Label(bodyText) { name = textElementName };
            bodyLabel.enableRichText = richText;
            bodyLabel.style.whiteSpace = WhiteSpace.Normal;
            bodyLabel.style.fontSize = 11f;
            bodyLabel.style.color = new Color(0.88f, 0.88f, 0.90f);
            card.Add(bodyLabel);

            parent.Add(card);
        }

        private void MarkDirtyAndNotify(string nodeGuid)
        {
            if (controller.Graph != null)
                EditorUtility.SetDirty(controller.Graph);
            onNodeUpdated?.Invoke(nodeGuid);
        }
    }
}
