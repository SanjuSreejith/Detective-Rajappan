using System;
using System.Collections.Generic;
using InvestigationDesigner.Runtime;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;

namespace InvestigationDesigner.Editor
{
    public class InvestigationPortTag
    {
        public InvestigationPortCategory Category;
        public string PortName;
    }

    /// <summary>
    /// GraphView node representing one of the 8 investigation node types,
    /// with color-coded category headers, typed ports, inline summary, and validation badge.
    /// </summary>
    public class InvestigationGraphNodeView : Node
    {
        public InvestigationGraphNodeData NodeData { get; }
        public readonly Dictionary<string, Port> InputPorts = new Dictionary<string, Port>(StringComparer.Ordinal);
        public readonly Dictionary<string, Port> OutputPorts = new Dictionary<string, Port>(StringComparer.Ordinal);

        private readonly Label summaryLabel;
        private readonly Label validationBadge;
        private readonly Image thumbnailImage;
        private readonly Action<InvestigationGraphNodeView> onSelected;

        public InvestigationGraphNodeView(
            InvestigationGraphNodeData data,
            Action<InvestigationGraphNodeView> onSelected)
        {
            NodeData = data;
            this.onSelected = onSelected;
            viewDataKey = data.nodeGuid;

            SetPosition(new Rect(data.position, new Vector2(230f, 160f)));
            style.minWidth = 210f;

            // Color-code header by node type
            titleContainer.style.backgroundColor = GetHeaderColor(data.nodeType);

            validationBadge = new Label("OK");
            validationBadge.style.fontSize = 9;
            validationBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            validationBadge.style.paddingLeft = 5;
            validationBadge.style.paddingRight = 5;
            validationBadge.style.paddingTop = 2;
            validationBadge.style.paddingBottom = 2;
            validationBadge.style.marginRight = 4;
            validationBadge.style.borderTopLeftRadius = 3;
            validationBadge.style.borderTopRightRadius = 3;
            validationBadge.style.borderBottomLeftRadius = 3;
            validationBadge.style.borderBottomRightRadius = 3;
            titleContainer.Add(validationBadge);

            // Body summary & optional thumbnail
            var body = new VisualElement();
            body.style.paddingLeft = 8;
            body.style.paddingRight = 8;
            body.style.paddingTop = 6;
            body.style.paddingBottom = 6;
            body.style.backgroundColor = new Color(0.17f, 0.17f, 0.19f, 0.95f);

            thumbnailImage = new Image
            {
                scaleMode = ScaleMode.ScaleToFit,
                style = { width = 44, height = 44, marginBottom = 4, alignSelf = Align.Center, display = DisplayStyle.None }
            };
            body.Add(thumbnailImage);

            summaryLabel = new Label
            {
                style = { fontSize = 10.5f, color = new Color(0.82f, 0.82f, 0.82f), whiteSpace = WhiteSpace.Normal }
            };
            body.Add(summaryLabel);
            extensionContainer.Add(body);

            BuildTypedPorts();
            RefreshContent();
            RefreshExpandedState();
            RefreshPorts();
        }

        public override void OnSelected()
        {
            base.OnSelected();
            onSelected?.Invoke(this);
        }

        private void BuildTypedPorts()
        {
            var descriptors = InvestigationGraphPortMatrix.GetPortsForNodeType(NodeData.nodeType);
            foreach (var desc in descriptors)
            {
                Direction dir = desc.isOutput ? Direction.Output : Direction.Input;
                Port.Capacity cap = desc.isMultiCapacity ? Port.Capacity.Multi : Port.Capacity.Single;
                Port port = Port.Create<Edge>(Orientation.Horizontal, dir, cap, typeof(InvestigationPortTag));
                port.portName = desc.portName;
                port.portColor = GetPortColor(desc.category);
                port.userData = new InvestigationPortTag
                {
                    Category = desc.category,
                    PortName = desc.portName
                };
                port.tooltip = $"{desc.category} ({(desc.isOutput ? "Output" : "Input")})";

                if (desc.isOutput)
                {
                    outputContainer.Add(port);
                    OutputPorts[desc.portName] = port;
                }
                else
                {
                    inputContainer.Add(port);
                    InputPorts[desc.portName] = port;
                }
            }
        }

        public void RefreshContent()
        {
            title = string.IsNullOrWhiteSpace(NodeData.title)
                ? $"{NodeData.nodeType}"
                : NodeData.title;

            Sprite thumb = null;
            string details = "";

            switch (NodeData.nodeType)
            {
                case InvestigationNodeType.Clue:
                    if (NodeData.clueAsset != null)
                    {
                        title = string.IsNullOrEmpty(NodeData.clueAsset.displayName)
                            ? NodeData.clueAsset.clueId
                            : NodeData.clueAsset.displayName;
                        thumb = NodeData.clueAsset.artwork;
                        string vis = NodeData.clueAsset.visibilityOverride == ClueVisibilityOverride.ShowOnAllSuspectBoards
                            ? "All Boards" : "Owner Board";
                        details = $"ID: {NodeData.clueAsset.clueId}\nCat: {NodeData.clueAsset.category} • Owner: {NodeData.clueAsset.assignedSuspectId}\nVis: {vis}";
                    }
                    else
                    {
                        details = "No ClueDefinitionSO assigned";
                    }
                    break;

                case InvestigationNodeType.Suspect:
                    if (NodeData.suspectAsset != null)
                    {
                        title = NodeData.suspectAsset.displayName;
                        thumb = NodeData.suspectAsset.portrait;
                        details = $"ID: {NodeData.suspectAsset.suspectId}\nBoard Index: {NodeData.suspectAsset.boardIndex}";
                    }
                    else
                    {
                        details = "No SuspectDefinitionSO assigned";
                    }
                    break;

                case InvestigationNodeType.Connection:
                    string cA = NodeData.clueAsset != null ? NodeData.clueAsset.clueId : "(None)";
                    string cB = NodeData.secondaryClueAsset != null ? NodeData.secondaryClueAsset.clueId : "(Suspect)";
                    string targ = NodeData.suspectAsset != null ? NodeData.suspectAsset.suspectId : "(None)";
                    details = $"Type: {NodeData.connectionType}\nClues: {cA} + {cB}\nSuspect: {targ}";
                    break;

                case InvestigationNodeType.Deduction:
                    if (NodeData.deductionAsset != null)
                    {
                        var rule = NodeData.deductionAsset;
                        title = string.IsNullOrEmpty(rule.title)
                            ? rule.deductionId
                            : rule.title;
                        int extraCount = rule.additionalClueIds != null ? rule.additionalClueIds.Count : 0;
                        string pairStr = $"{rule.clueAId} ↔ {rule.clueBId}" + (extraCount > 0 ? $" (+{extraCount})" : "");
                        details = $"ID: {rule.deductionId}\nReq: {pairStr}\nMode: {rule.requirementMode}\nVictory Req: {(rule.requiredForVictory ? "Yes" : "No")}";
                    }
                    else if (!string.IsNullOrEmpty(NodeData.targetAssetId))
                    {
                        details = $"Missing/Deleted DeductionRuleSO\nLast ID: {NodeData.targetAssetId}";
                    }
                    else
                    {
                        details = "No DeductionRuleSO assigned";
                    }
                    break;

                case InvestigationNodeType.Condition:
                    details = $"Type: {NodeData.conditionType}\nTarget: {(string.IsNullOrEmpty(NodeData.conditionTargetId) ? "(Any)" : NodeData.conditionTargetId)}";
                    break;

                case InvestigationNodeType.Dialogue:
                    string grpName = NodeData.dialogueGroupAsset != null ? NodeData.dialogueGroupAsset.groupId : "(None)";
                    details = $"Trigger: {NodeData.dialogueTriggerContext}\nGroup: {grpName}";
                    break;

                case InvestigationNodeType.Event:
                    details = $"Event: {NodeData.eventCategory}\nParam: {(string.IsNullOrEmpty(NodeData.eventParameter) ? "-" : NodeData.eventParameter)}";
                    break;

                case InvestigationNodeType.Progression:
                    string progName = NodeData.progressionAsset != null ? NodeData.progressionAsset.name : "(None)";
                    details = $"Asset: {progName}\nStage: {(string.IsNullOrEmpty(NodeData.progressionStageId) ? "-" : NodeData.progressionStageId)}\nUnlock: {NodeData.unlockTargetId}";
                    break;
            }

            if (thumb != null)
            {
                thumbnailImage.sprite = thumb;
                thumbnailImage.style.display = DisplayStyle.Flex;
            }
            else
            {
                thumbnailImage.style.display = DisplayStyle.None;
            }

            summaryLabel.text = details;
        }

        public void SetValidationIssues(List<InvestigationGraphValidationIssue> nodeIssues)
        {
            GraphValidationSeverity worst = GraphValidationSeverity.Info;
            bool hasWarningOrError = false;
            var tips = new List<string>();

            if (nodeIssues != null)
            {
                foreach (var iss in nodeIssues)
                {
                    tips.Add($"[{iss.severity}] {iss.message}");
                    if (iss.severity >= GraphValidationSeverity.Warning)
                    {
                        hasWarningOrError = true;
                        if (iss.severity > worst) worst = iss.severity;
                    }
                }
            }

            if (!hasWarningOrError)
            {
                validationBadge.text = "OK";
                validationBadge.style.backgroundColor = new Color(0.14f, 0.35f, 0.2f);
                validationBadge.style.color = new Color(0.6f, 0.95f, 0.68f);
            }
            else if (worst == GraphValidationSeverity.Warning)
            {
                validationBadge.text = "WARN";
                validationBadge.style.backgroundColor = new Color(0.45f, 0.32f, 0.08f);
                validationBadge.style.color = new Color(1f, 0.84f, 0.38f);
            }
            else
            {
                validationBadge.text = "ERR";
                validationBadge.style.backgroundColor = new Color(0.5f, 0.14f, 0.14f);
                validationBadge.style.color = new Color(1f, 0.6f, 0.6f);
            }

            validationBadge.tooltip = tips.Count > 0 ? string.Join("\n", tips) : "Node valid";
        }

        public static Color GetHeaderColor(InvestigationNodeType type)
        {
            switch (type)
            {
                case InvestigationNodeType.Clue: return new Color(0.18f, 0.34f, 0.50f);
                case InvestigationNodeType.Suspect: return new Color(0.48f, 0.22f, 0.22f);
                case InvestigationNodeType.Connection: return new Color(0.45f, 0.34f, 0.16f);
                case InvestigationNodeType.Deduction: return new Color(0.20f, 0.42f, 0.26f);
                case InvestigationNodeType.Condition: return new Color(0.36f, 0.26f, 0.48f);
                case InvestigationNodeType.Dialogue: return new Color(0.16f, 0.40f, 0.42f);
                case InvestigationNodeType.Event: return new Color(0.46f, 0.28f, 0.14f);
                case InvestigationNodeType.Progression: return new Color(0.42f, 0.36f, 0.14f);
                default: return new Color(0.25f, 0.25f, 0.25f);
            }
        }

        public static Color GetPortColor(InvestigationPortCategory cat)
        {
            switch (cat)
            {
                case InvestigationPortCategory.Clue: return new Color(0.40f, 0.76f, 1.0f);
                case InvestigationPortCategory.Suspect: return new Color(1.0f, 0.45f, 0.45f);
                case InvestigationPortCategory.Connection: return new Color(1.0f, 0.78f, 0.35f);
                case InvestigationPortCategory.Deduction: return new Color(0.45f, 0.92f, 0.55f);
                case InvestigationPortCategory.Condition: return new Color(0.75f, 0.55f, 1.0f);
                case InvestigationPortCategory.Dialogue: return new Color(0.38f, 0.90f, 0.90f);
                case InvestigationPortCategory.Event: return new Color(1.0f, 0.58f, 0.28f);
                case InvestigationPortCategory.Progression: return new Color(0.98f, 0.88f, 0.35f);
                default: return Color.white;
            }
        }
    }
}
