using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    public enum ExportIssueSeverity
    {
        Info,
        Warning,
        Error
    }

    public sealed class ExportValidationIssue
    {
        public ExportIssueSeverity Severity { get; }
        public RRSRoomRoot RoomRoot { get; }
        public GameObject AffectedObject { get; }
        public string Message { get; }

        public ExportValidationIssue(
            ExportIssueSeverity severity,
            RRSRoomRoot roomRoot,
            GameObject affectedObject,
            string message)
        {
            Severity = severity;
            RoomRoot = roomRoot;
            AffectedObject = affectedObject;
            Message = message ?? string.Empty;
        }
    }

    public sealed class ExportValidationReport
    {
        public List<ExportValidationIssue> Issues { get; } = new List<ExportValidationIssue>();
        public int ErrorCount { get; private set; }
        public int WarningCount { get; private set; }
        public int InfoCount { get; private set; }
        public bool CanProceed => ErrorCount == 0;

        public void AddIssue(ExportValidationIssue issue)
        {
            if (issue == null) return;
            Issues.Add(issue);
            switch (issue.Severity)
            {
                case ExportIssueSeverity.Error: ErrorCount++; break;
                case ExportIssueSeverity.Warning: WarningCount++; break;
                case ExportIssueSeverity.Info: InfoCount++; break;
            }
        }
    }

    /// <summary>
    /// Pre-export diagnostic validator checking room references, generated hierarchy integrity,
    /// missing materials, broken prefab references, and multi-room connectivity.
    /// Never modifies source objects.
    /// </summary>
    public static class RRSExportValidator
    {
        public static ExportValidationReport ValidateForExport(
            RRSExportConfig config,
            IReadOnlyList<RRSRoomRoot> resolvedRooms)
        {
            var report = new ExportValidationReport();

            if (config == null)
            {
                report.AddIssue(new ExportValidationIssue(ExportIssueSeverity.Error, null, null, "Export configuration is null."));
                return report;
            }

            if (string.IsNullOrWhiteSpace(config.ExportName))
            {
                report.AddIssue(new ExportValidationIssue(ExportIssueSeverity.Error, null, null, "Export name cannot be empty."));
            }

            if (config.ExportMode == RRSExportMode.PrefabAsset)
            {
                if (string.IsNullOrWhiteSpace(config.DestinationFolder) || !config.DestinationFolder.StartsWith("Assets", StringComparison.Ordinal))
                {
                    report.AddIssue(new ExportValidationIssue(
                        ExportIssueSeverity.Error,
                        null,
                        null,
                        "Prefab export destination folder must be inside 'Assets/'."));
                }
                else
                {
                    string prefabPath = BuildExpectedPrefabPath(config);
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
                    {
                        report.AddIssue(new ExportValidationIssue(
                            ExportIssueSeverity.Warning,
                            null,
                            null,
                            $"A prefab already exists at '{prefabPath}'. Exporting will generate a unique asset path to avoid overwriting."));
                    }
                }
            }

            if (resolvedRooms == null || resolvedRooms.Count == 0)
            {
                report.AddIssue(new ExportValidationIssue(
                    ExportIssueSeverity.Error,
                    null,
                    null,
                    "No valid RRSRoomRoot instances resolved for export."));
                return report;
            }

            for (int i = 0; i < resolvedRooms.Count; i++)
            {
                RRSRoomRoot root = resolvedRooms[i];
                if (root == null) continue;

                if (root.RoomDefinition == null)
                {
                    report.AddIssue(new ExportValidationIssue(
                        ExportIssueSeverity.Error,
                        root,
                        root.gameObject,
                        $"Room '{root.name}' is missing its RoomDefinition reference."));
                }
                else
                {
                    List<RoomValidationIssue> defIssues = RoomDefinitionValidator.Validate(root.RoomDefinition);
                    for (int d = 0; d < defIssues.Count; d++)
                    {
                        if (defIssues[d].Severity == RoomValidationSeverity.Error)
                        {
                            report.AddIssue(new ExportValidationIssue(
                                ExportIssueSeverity.Warning,
                                root,
                                root.gameObject,
                                $"[{root.RoomDefinition.RoomName}] {defIssues[d].Message}"));
                        }
                    }
                }

                if (config.IncludeGeneratedContent)
                {
                    Transform gen = RRSGenerationUtility.ResolveGeneratedStructure(root);
                    if (gen == null || gen.childCount == 0)
                    {
                        report.AddIssue(new ExportValidationIssue(
                            ExportIssueSeverity.Warning,
                            root,
                            root.gameObject,
                            $"Room '{root.name}' has no generated structure under '{RRSRoomRoot.GeneratedStructureName}'."));
                    }
                }

                CheckMissingMaterialsAndBrokenPrefabs(root, report);
            }

            if (resolvedRooms.Count >= 2)
            {
                RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(resolvedRooms);
                for (int i = 0; i < graph.IsolatedRooms.Count; i++)
                {
                    RRSRoomRoot iso = graph.IsolatedRooms[i];
                    if (iso == null) continue;
                    string rName = iso.RoomDefinition != null ? iso.RoomDefinition.RoomName : iso.name;
                    report.AddIssue(new ExportValidationIssue(
                        ExportIssueSeverity.Warning,
                        iso,
                        iso.gameObject,
                        $"Room '{rName}' has no doorway connection to other exported rooms."));
                }
            }

            return report;
        }

        public static string BuildExpectedPrefabPath(RRSExportConfig config)
        {
            string folder = string.IsNullOrWhiteSpace(config.DestinationFolder)
                ? RRSExportConfig.DefaultExportFolder
                : config.DestinationFolder.TrimEnd('/', '\\');
            string safeName = string.IsNullOrWhiteSpace(config.ExportName) ? "RRS_Export" : config.ExportName.Trim();
            return $"{folder}/{safeName}.prefab".Replace("\\", "/");
        }

        private static void CheckMissingMaterialsAndBrokenPrefabs(RRSRoomRoot root, ExportValidationReport report)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null)
                    {
                        report.AddIssue(new ExportValidationIssue(
                            ExportIssueSeverity.Warning,
                            root,
                            r.gameObject,
                            $"Object '{r.name}' in '{root.name}' has a missing (null) material slot."));
                        break;
                    }
                }
            }

            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform t = transforms[i];
                if (t == null) continue;
                if (PrefabUtility.GetPrefabInstanceStatus(t.gameObject) == PrefabInstanceStatus.MissingAsset)
                {
                    report.AddIssue(new ExportValidationIssue(
                        ExportIssueSeverity.Error,
                        root,
                        t.gameObject,
                        $"Object '{t.name}' in '{root.name}' has a broken/missing prefab reference."));
                }
            }
        }
    }
}
