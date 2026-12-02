using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    public enum GraphValidationSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    public struct InvestigationGraphValidationIssue
    {
        public GraphValidationSeverity severity;
        public string code;
        public string nodeGuid;
        public string edgeGuid;
        public string message;
    }

    public struct GraphPortDescriptor
    {
        public string portName;
        public InvestigationPortCategory category;
        public bool isOutput;
        public bool isMultiCapacity;
        public bool isRequired;
    }

    /// <summary>
    /// Centralized semantic port definitions and compatibility matrix for Investigation Graph.
    /// </summary>
    public static class InvestigationGraphPortMatrix
    {
        private static readonly Dictionary<InvestigationPortCategory, HashSet<InvestigationPortCategory>> AllowedConnections =
            new Dictionary<InvestigationPortCategory, HashSet<InvestigationPortCategory>>
            {
                { InvestigationPortCategory.Clue, new HashSet<InvestigationPortCategory> { InvestigationPortCategory.Clue } },
                { InvestigationPortCategory.Suspect, new HashSet<InvestigationPortCategory> { InvestigationPortCategory.Suspect } },
                { InvestigationPortCategory.Connection, new HashSet<InvestigationPortCategory> { InvestigationPortCategory.Connection } },
                { InvestigationPortCategory.Deduction, new HashSet<InvestigationPortCategory> { InvestigationPortCategory.Deduction } },
                { InvestigationPortCategory.Condition, new HashSet<InvestigationPortCategory> { InvestigationPortCategory.Condition } },
                { InvestigationPortCategory.Event, new HashSet<InvestigationPortCategory> { InvestigationPortCategory.Event } },
                { InvestigationPortCategory.Dialogue, new HashSet<InvestigationPortCategory> { InvestigationPortCategory.Dialogue } },
                { InvestigationPortCategory.Progression, new HashSet<InvestigationPortCategory> { InvestigationPortCategory.Progression } }
            };

        public static bool IsPortCategoryCompatible(InvestigationPortCategory outputCategory, InvestigationPortCategory inputCategory)
        {
            return AllowedConnections.TryGetValue(outputCategory, out var targets) && targets.Contains(inputCategory);
        }

        public static bool CanConnect(
            InvestigationGraphSO graph,
            string outputNodeGuid,
            string outputPortName,
            InvestigationPortCategory outputCategory,
            string inputNodeGuid,
            string inputPortName,
            InvestigationPortCategory inputCategory,
            out string rejectionReason)
        {
            if (string.IsNullOrEmpty(outputNodeGuid) || string.IsNullOrEmpty(inputNodeGuid))
            {
                rejectionReason = "Source or target node GUID is missing.";
                return false;
            }

            if (outputNodeGuid == inputNodeGuid)
            {
                rejectionReason = "Self-referencing connections are not allowed.";
                return false;
            }

            if (!IsPortCategoryCompatible(outputCategory, inputCategory))
            {
                rejectionReason = $"Incompatible port types: {outputCategory} -> {inputCategory}.";
                return false;
            }

            if (graph != null && graph.edges != null)
            {
                for (int i = 0; i < graph.edges.Count; i++)
                {
                    var e = graph.edges[i];
                    if (e != null &&
                        e.outputNodeGuid == outputNodeGuid &&
                        e.outputPortName == outputPortName &&
                        e.inputNodeGuid == inputNodeGuid &&
                        e.inputPortName == inputPortName)
                    {
                        rejectionReason = "Duplicate edge between these exact ports already exists.";
                        return false;
                    }
                }
            }

            rejectionReason = "";
            return true;
        }

        public static List<GraphPortDescriptor> GetPortsForNodeType(InvestigationNodeType nodeType)
        {
            var ports = new List<GraphPortDescriptor>();
            switch (nodeType)
            {
                case InvestigationNodeType.Clue:
                    ports.Add(new GraphPortDescriptor { portName = "Clue Out", category = InvestigationPortCategory.Clue, isOutput = true, isMultiCapacity = true });
                    break;

                case InvestigationNodeType.Suspect:
                    ports.Add(new GraphPortDescriptor { portName = "Unlock In", category = InvestigationPortCategory.Progression, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Suspect Out", category = InvestigationPortCategory.Suspect, isOutput = true, isMultiCapacity = true });
                    break;

                case InvestigationNodeType.Connection:
                    ports.Add(new GraphPortDescriptor { portName = "Clue A In", category = InvestigationPortCategory.Clue, isOutput = false, isMultiCapacity = false, isRequired = true });
                    ports.Add(new GraphPortDescriptor { portName = "Clue B In", category = InvestigationPortCategory.Clue, isOutput = false, isMultiCapacity = false });
                    ports.Add(new GraphPortDescriptor { portName = "Suspect In", category = InvestigationPortCategory.Suspect, isOutput = false, isMultiCapacity = false });
                    ports.Add(new GraphPortDescriptor { portName = "Condition In", category = InvestigationPortCategory.Condition, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Connection Out", category = InvestigationPortCategory.Connection, isOutput = true, isMultiCapacity = true });
                    break;

                case InvestigationNodeType.Deduction:
                    ports.Add(new GraphPortDescriptor { portName = "Clue A In", category = InvestigationPortCategory.Clue, isOutput = false, isMultiCapacity = false, isRequired = true });
                    ports.Add(new GraphPortDescriptor { portName = "Clue B In", category = InvestigationPortCategory.Clue, isOutput = false, isMultiCapacity = false });
                    ports.Add(new GraphPortDescriptor { portName = "Suspect In", category = InvestigationPortCategory.Suspect, isOutput = false, isMultiCapacity = false, isRequired = true });
                    ports.Add(new GraphPortDescriptor { portName = "Connection In", category = InvestigationPortCategory.Connection, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Condition In", category = InvestigationPortCategory.Condition, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Deduction Out", category = InvestigationPortCategory.Deduction, isOutput = true, isMultiCapacity = true });
                    break;

                case InvestigationNodeType.Condition:
                    ports.Add(new GraphPortDescriptor { portName = "Clue In", category = InvestigationPortCategory.Clue, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Suspect In", category = InvestigationPortCategory.Suspect, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Deduction In", category = InvestigationPortCategory.Deduction, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Event In", category = InvestigationPortCategory.Event, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Gate In", category = InvestigationPortCategory.Condition, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Condition Out", category = InvestigationPortCategory.Condition, isOutput = true, isMultiCapacity = true });
                    break;

                case InvestigationNodeType.Dialogue:
                    ports.Add(new GraphPortDescriptor { portName = "Connection In", category = InvestigationPortCategory.Connection, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Deduction In", category = InvestigationPortCategory.Deduction, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Event In", category = InvestigationPortCategory.Event, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Condition In", category = InvestigationPortCategory.Condition, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Progression In", category = InvestigationPortCategory.Progression, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Dialogue Out", category = InvestigationPortCategory.Dialogue, isOutput = true, isMultiCapacity = true });
                    break;

                case InvestigationNodeType.Event:
                    ports.Add(new GraphPortDescriptor { portName = "Connection In", category = InvestigationPortCategory.Connection, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Deduction In", category = InvestigationPortCategory.Deduction, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Dialogue In", category = InvestigationPortCategory.Dialogue, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Progression In", category = InvestigationPortCategory.Progression, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Event Out", category = InvestigationPortCategory.Event, isOutput = true, isMultiCapacity = true });
                    break;

                case InvestigationNodeType.Progression:
                    ports.Add(new GraphPortDescriptor { portName = "Suspect In", category = InvestigationPortCategory.Suspect, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Deduction In", category = InvestigationPortCategory.Deduction, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Condition In", category = InvestigationPortCategory.Condition, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Event In", category = InvestigationPortCategory.Event, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Dialogue In", category = InvestigationPortCategory.Dialogue, isOutput = false, isMultiCapacity = true });
                    ports.Add(new GraphPortDescriptor { portName = "Progression Out", category = InvestigationPortCategory.Progression, isOutput = true, isMultiCapacity = true });
                    break;
            }
            return ports;
        }
    }

    /// <summary>
    /// Validates topology, port compatibility, asset references, and deduction consistency
    /// for an InvestigationGraphSO without modifying or deleting invalid authoring data.
    /// </summary>
    public static class InvestigationGraphValidator
    {
        public static List<InvestigationGraphValidationIssue> Validate(InvestigationGraphSO graph, CaseDefinitionSO activeCase = null)
        {
            var issues = new List<InvestigationGraphValidationIssue>();
            if (graph == null)
            {
                issues.Add(new InvestigationGraphValidationIssue
                {
                    severity = GraphValidationSeverity.Error,
                    code = "NULL_GRAPH",
                    message = "No InvestigationGraphSO asset assigned."
                });
                return issues;
            }

            var nodesByGuid = new Dictionary<string, InvestigationGraphNodeData>(StringComparer.Ordinal);
            var incomingCount = new Dictionary<string, int>(StringComparer.Ordinal);
            var outgoingCount = new Dictionary<string, int>(StringComparer.Ordinal);
            var connectedInputPorts = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

            // 1. Validate Nodes & Asset References
            foreach (var node in graph.nodes)
            {
                if (node == null) continue;

                if (string.IsNullOrEmpty(node.nodeGuid))
                {
                    issues.Add(new InvestigationGraphValidationIssue
                    {
                        severity = GraphValidationSeverity.Error,
                        code = "MISSING_NODE_ID",
                        message = $"Node '{node.title}' ({node.nodeType}) has an empty nodeGuid."
                    });
                    continue;
                }

                if (nodesByGuid.ContainsKey(node.nodeGuid))
                {
                    issues.Add(new InvestigationGraphValidationIssue
                    {
                        severity = GraphValidationSeverity.Error,
                        code = "DUPLICATE_NODE_ID",
                        nodeGuid = node.nodeGuid,
                        message = $"Duplicate node GUID '{node.nodeGuid}' on '{node.title}'."
                    });
                    continue;
                }

                nodesByGuid[node.nodeGuid] = node;
                incomingCount[node.nodeGuid] = 0;
                outgoingCount[node.nodeGuid] = 0;
                connectedInputPorts[node.nodeGuid] = new HashSet<string>(StringComparer.Ordinal);

                ValidateNodeAssetReferences(node, activeCase, issues);
            }

            // 2. Validate Edges
            var seenEdgeSignatures = new HashSet<string>(StringComparer.Ordinal);
            foreach (var edge in graph.edges)
            {
                if (edge == null) continue;

                if (!nodesByGuid.TryGetValue(edge.outputNodeGuid, out var outNode) ||
                    !nodesByGuid.TryGetValue(edge.inputNodeGuid, out var inNode))
                {
                    issues.Add(new InvestigationGraphValidationIssue
                    {
                        severity = GraphValidationSeverity.Error,
                        code = "BROKEN_EDGE_ENDPOINT",
                        edgeGuid = edge.edgeGuid,
                        message = $"Edge '{edge.outputPortName} -> {edge.inputPortName}' references missing node(s)."
                    });
                    continue;
                }

                if (edge.outputNodeGuid == edge.inputNodeGuid)
                {
                    issues.Add(new InvestigationGraphValidationIssue
                    {
                        severity = GraphValidationSeverity.Error,
                        code = "SELF_REFERENCE_EDGE",
                        nodeGuid = outNode.nodeGuid,
                        edgeGuid = edge.edgeGuid,
                        message = $"Self-referencing connection on node '{outNode.title}'."
                    });
                }

                if (!InvestigationGraphPortMatrix.IsPortCategoryCompatible(edge.outputPortCategory, edge.inputPortCategory))
                {
                    issues.Add(new InvestigationGraphValidationIssue
                    {
                        severity = GraphValidationSeverity.Error,
                        code = "INVALID_PORT_COMPATIBILITY",
                        nodeGuid = inNode.nodeGuid,
                        edgeGuid = edge.edgeGuid,
                        message = $"Incompatible connection '{outNode.title}.{edge.outputPortName}' ({edge.outputPortCategory}) -> '{inNode.title}.{edge.inputPortName}' ({edge.inputPortCategory})."
                    });
                }

                string sig = $"{edge.outputNodeGuid}:{edge.outputPortName}->{edge.inputNodeGuid}:{edge.inputPortName}";
                if (!seenEdgeSignatures.Add(sig))
                {
                    issues.Add(new InvestigationGraphValidationIssue
                    {
                        severity = GraphValidationSeverity.Warning,
                        code = "DUPLICATE_EDGE",
                        nodeGuid = inNode.nodeGuid,
                        edgeGuid = edge.edgeGuid,
                        message = $"Duplicate edge between '{outNode.title}.{edge.outputPortName}' and '{inNode.title}.{edge.inputPortName}'."
                    });
                }

                outgoingCount[outNode.nodeGuid]++;
                incomingCount[inNode.nodeGuid]++;
                connectedInputPorts[inNode.nodeGuid].Add(edge.inputPortName);
            }

            // 3. Required Ports, Missing Inputs, Deduction Consistency, Unreachable Nodes
            foreach (var node in nodesByGuid.Values)
            {
                var ports = InvestigationGraphPortMatrix.GetPortsForNodeType(node.nodeType);
                int requiredPortCount = 0;
                foreach (var p in ports)
                {
                    if (!p.isOutput && p.isRequired)
                    {
                        requiredPortCount++;
                        if (!connectedInputPorts[node.nodeGuid].Contains(p.portName))
                        {
                            issues.Add(new InvestigationGraphValidationIssue
                            {
                                severity = GraphValidationSeverity.Warning,
                                code = "UNCONNECTED_REQUIRED_PORT",
                                nodeGuid = node.nodeGuid,
                                message = $"Node '{node.title}' ({node.nodeType}) is missing required input '{p.portName}'."
                            });
                        }
                    }
                }

                if (requiredPortCount == 0 &&
                    node.nodeType != InvestigationNodeType.Clue &&
                    node.nodeType != InvestigationNodeType.Suspect &&
                    incomingCount[node.nodeGuid] == 0)
                {
                    issues.Add(new InvestigationGraphValidationIssue
                    {
                        severity = GraphValidationSeverity.Warning,
                        code = "MISSING_INPUT_CONNECTION",
                        nodeGuid = node.nodeGuid,
                        message = $"Node '{node.title}' ({node.nodeType}) has no incoming connections."
                    });
                }

                if (incomingCount[node.nodeGuid] == 0 && outgoingCount[node.nodeGuid] == 0)
                {
                    issues.Add(new InvestigationGraphValidationIssue
                    {
                        severity = GraphValidationSeverity.Info,
                        code = "UNREACHABLE_NODE",
                        nodeGuid = node.nodeGuid,
                        message = $"Isolated / unreachable node '{node.title}' ({node.nodeType}) has no connections."
                    });
                }

                if (node.nodeType == InvestigationNodeType.Deduction && node.deductionAsset != null)
                {
                    ValidateDeductionRelationships(node, graph, nodesByGuid, issues);
                }
            }

            return issues;
        }

        private static void ValidateNodeAssetReferences(
            InvestigationGraphNodeData node,
            CaseDefinitionSO activeCase,
            List<InvestigationGraphValidationIssue> issues)
        {
            switch (node.nodeType)
            {
                case InvestigationNodeType.Clue:
                    if (node.clueAsset == null)
                    {
                        issues.Add(new InvestigationGraphValidationIssue
                        {
                            severity = GraphValidationSeverity.Error,
                            code = "MISSING_CLUE_DEF",
                            nodeGuid = node.nodeGuid,
                            message = $"Clue node '{node.title}' is missing its ClueDefinitionSO reference."
                        });
                    }
                    else if (activeCase != null && activeCase.clues != null && !activeCase.clues.Contains(node.clueAsset))
                    {
                        issues.Add(new InvestigationGraphValidationIssue
                        {
                            severity = GraphValidationSeverity.Warning,
                            code = "CLUE_NOT_IN_CASE",
                            nodeGuid = node.nodeGuid,
                            message = $"Clue '{node.clueAsset.clueId}' is not registered in active case '{activeCase.caseId}'."
                        });
                    }
                    break;

                case InvestigationNodeType.Suspect:
                    if (node.suspectAsset == null)
                    {
                        issues.Add(new InvestigationGraphValidationIssue
                        {
                            severity = GraphValidationSeverity.Error,
                            code = "MISSING_SUSPECT_DEF",
                            nodeGuid = node.nodeGuid,
                            message = $"Suspect node '{node.title}' is missing its SuspectDefinitionSO reference."
                        });
                    }
                    else if (activeCase != null && activeCase.suspects != null && !activeCase.suspects.Contains(node.suspectAsset))
                    {
                        issues.Add(new InvestigationGraphValidationIssue
                        {
                            severity = GraphValidationSeverity.Warning,
                            code = "SUSPECT_NOT_IN_CASE",
                            nodeGuid = node.nodeGuid,
                            message = $"Suspect '{node.suspectAsset.suspectId}' is not registered in active case '{activeCase.caseId}'."
                        });
                    }
                    break;

                case InvestigationNodeType.Connection:
                    if (node.clueAsset == null)
                    {
                        issues.Add(new InvestigationGraphValidationIssue
                        {
                            severity = GraphValidationSeverity.Warning,
                            code = "MISSING_ASSET_REF",
                            nodeGuid = node.nodeGuid,
                            message = $"Connection node '{node.title}' has no primary ClueDefinitionSO assigned."
                        });
                    }
                    break;

                case InvestigationNodeType.Deduction:
                    if (node.deductionAsset == null)
                    {
                        bool hasPriorId = !string.IsNullOrEmpty(node.targetAssetId);
                        issues.Add(new InvestigationGraphValidationIssue
                        {
                            severity = GraphValidationSeverity.Error,
                            code = hasPriorId ? "OUTDATED_DEDUCTION_REF" : "MISSING_DEDUCTION_REF",
                            nodeGuid = node.nodeGuid,
                            message = hasPriorId
                                ? $"Deduction node '{node.title}' references missing/deleted DeductionRuleSO '{node.targetAssetId}'."
                                : $"Deduction node '{node.title}' is missing its DeductionRuleSO reference."
                        });
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(node.targetAssetId) && node.targetAssetId != node.deductionAsset.deductionId)
                        {
                            issues.Add(new InvestigationGraphValidationIssue
                            {
                                severity = GraphValidationSeverity.Warning,
                                code = "OUTDATED_DEDUCTION_REF",
                                nodeGuid = node.nodeGuid,
                                message = $"Deduction node '{node.title}' cached ID '{node.targetAssetId}' differs from DeductionRuleSO '{node.deductionAsset.deductionId}'."
                            });
                        }

                        if (activeCase != null && activeCase.deductions != null && !activeCase.deductions.Contains(node.deductionAsset))
                        {
                            issues.Add(new InvestigationGraphValidationIssue
                            {
                                severity = GraphValidationSeverity.Warning,
                                code = "DEDUCTION_NOT_IN_CASE",
                                nodeGuid = node.nodeGuid,
                                message = $"Deduction '{node.deductionAsset.deductionId}' is not registered in active case '{activeCase.caseId}'."
                            });
                        }
                    }
                    break;

                case InvestigationNodeType.Dialogue:
                    if (node.dialogueGroupAsset == null && node.dialogueArrayAsset == null)
                    {
                        issues.Add(new InvestigationGraphValidationIssue
                        {
                            severity = GraphValidationSeverity.Warning,
                            code = "MISSING_DIALOGUE_REF",
                            nodeGuid = node.nodeGuid,
                            message = $"Dialogue node '{node.title}' has no DialogueGroupSO or DialogueArraySO reference."
                        });
                    }
                    break;

                case InvestigationNodeType.Progression:
                    if (node.progressionAsset == null)
                    {
                        issues.Add(new InvestigationGraphValidationIssue
                        {
                            severity = GraphValidationSeverity.Error,
                            code = "INVALID_PROGRESSION_REF",
                            nodeGuid = node.nodeGuid,
                            message = $"Progression node '{node.title}' is missing its InvestigationProgressionSO reference."
                        });
                    }
                    break;
            }
        }

        private static void ValidateDeductionRelationships(
            InvestigationGraphNodeData deductionNode,
            InvestigationGraphSO graph,
            Dictionary<string, InvestigationGraphNodeData> nodesByGuid,
            List<InvestigationGraphValidationIssue> issues)
        {
            DeductionRuleSO rule = deductionNode.deductionAsset;
            var connectedClueIds = new HashSet<string>(StringComparer.Ordinal);
            var connectedSuspectIds = new HashSet<string>(StringComparer.Ordinal);

            foreach (var edge in graph.edges)
            {
                if (edge == null || edge.inputNodeGuid != deductionNode.nodeGuid) continue;
                if (!nodesByGuid.TryGetValue(edge.outputNodeGuid, out var src)) continue;

                if (src.nodeType == InvestigationNodeType.Clue && src.clueAsset != null)
                    connectedClueIds.Add(src.clueAsset.clueId);
                else if (src.nodeType == InvestigationNodeType.Suspect && src.suspectAsset != null)
                    connectedSuspectIds.Add(src.suspectAsset.suspectId);
            }

            if (connectedClueIds.Count > 0 &&
                !string.IsNullOrEmpty(rule.clueAId) &&
                !connectedClueIds.Contains(rule.clueAId))
            {
                issues.Add(new InvestigationGraphValidationIssue
                {
                    severity = GraphValidationSeverity.Warning,
                    code = "INCOMPATIBLE_DEDUCTION_REL",
                    nodeGuid = deductionNode.nodeGuid,
                    message = $"Deduction '{rule.deductionId}' expects clue '{rule.clueAId}', which is not among its connected Clue inputs."
                });
            }

            if (connectedSuspectIds.Count > 0 &&
                !string.IsNullOrEmpty(rule.targetSuspectId) &&
                !connectedSuspectIds.Contains(rule.targetSuspectId))
            {
                issues.Add(new InvestigationGraphValidationIssue
                {
                    severity = GraphValidationSeverity.Warning,
                    code = "INCOMPATIBLE_DEDUCTION_REL",
                    nodeGuid = deductionNode.nodeGuid,
                    message = $"Deduction '{rule.deductionId}' targets suspect '{rule.targetSuspectId}', which mismatches its connected Suspect input."
                });
            }
        }
    }
}
