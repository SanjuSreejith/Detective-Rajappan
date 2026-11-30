using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    public enum HouseIssueSeverity
    {
        Info,
        Warning,
        Error
    }

    public enum HouseIssueCategory
    {
        HouseData,
        MissingReference,
        ScenePresence,
        Association,
        DuplicateIdentity,
        SpatialOverlap,
        Connectivity,
        RoomData,
        RoomLayout
    }

    public sealed class HouseValidationIssue
    {
        public HouseIssueSeverity Severity { get; }
        public HouseIssueCategory Category { get; }
        public RoomDefinition AffectedRoom { get; }
        public RRSRoomRoot AffectedRoomRoot { get; }
        public string Message { get; }
        public string SuggestedFix { get; }

        public HouseValidationIssue(
            HouseIssueSeverity severity,
            HouseIssueCategory category,
            RoomDefinition affectedRoom,
            RRSRoomRoot affectedRoomRoot,
            string message,
            string suggestedFix = null)
        {
            Severity = severity;
            Category = category;
            AffectedRoom = affectedRoom;
            AffectedRoomRoot = affectedRoomRoot;
            Message = message ?? string.Empty;
            SuggestedFix = suggestedFix ?? string.Empty;
        }
    }

    public sealed class HouseValidationReport
    {
        public HouseDefinition House { get; }
        public List<HouseValidationIssue> Issues { get; } = new List<HouseValidationIssue>();
        public int ErrorCount { get; private set; }
        public int WarningCount { get; private set; }
        public int InfoCount { get; private set; }
        public bool HasIssues => Issues.Count > 0;

        public HouseValidationReport(HouseDefinition house)
        {
            House = house;
        }

        public void AddIssue(HouseValidationIssue issue)
        {
            if (issue == null)
            {
                return;
            }

            Issues.Add(issue);
            switch (issue.Severity)
            {
                case HouseIssueSeverity.Error:
                    ErrorCount++;
                    break;
                case HouseIssueSeverity.Warning:
                    WarningCount++;
                    break;
                case HouseIssueSeverity.Info:
                    InfoCount++;
                    break;
            }
        }
    }

    /// <summary>
    /// Diagnostic, non-destructive validator for a <see cref="HouseDefinition"/> and its
    /// associated rooms in the active scene. Never auto-fixes errors.
    /// </summary>
    public static class RRSHouseValidator
    {
        public static HouseValidationReport ValidateHouse(
            HouseDefinition house,
            Scene targetScene,
            IReadOnlyList<RRSRoomRoot> cachedSceneRooms = null)
        {
            var report = new HouseValidationReport(house);

            if (house == null)
            {
                report.AddIssue(new HouseValidationIssue(
                    HouseIssueSeverity.Error,
                    HouseIssueCategory.HouseData,
                    null,
                    null,
                    "No HouseDefinition is selected.",
                    "Select or create a HouseDefinition asset."));
                return report;
            }

            // 1. Data-level HouseDefinition validation
            List<RoomValidationIssue> dataIssues = HouseDefinitionValidator.Validate(house);
            for (int i = 0; i < dataIssues.Count; i++)
            {
                RoomValidationIssue issue = dataIssues[i];
                HouseIssueCategory cat = HouseIssueCategory.HouseData;
                if (issue.Field != null && issue.Field.StartsWith("Rooms[", StringComparison.Ordinal))
                {
                    cat = issue.Message.Contains("missing", StringComparison.OrdinalIgnoreCase)
                        ? HouseIssueCategory.MissingReference
                        : (issue.Message.Contains("Duplicate RoomId", StringComparison.OrdinalIgnoreCase)
                            ? HouseIssueCategory.DuplicateIdentity
                            : HouseIssueCategory.Association);
                }

                report.AddIssue(new HouseValidationIssue(
                    MapSeverity(issue.Severity),
                    cat,
                    null,
                    null,
                    issue.Message));
            }

            // Collect scene room roots (use cache if supplied)
            List<RRSRoomRoot> sceneRoots = new List<RRSRoomRoot>();
            if (cachedSceneRooms != null)
            {
                for (int i = 0; i < cachedSceneRooms.Count; i++)
                {
                    if (cachedSceneRooms[i] != null)
                    {
                        sceneRoots.Add(cachedSceneRooms[i]);
                    }
                }
            }
            else if (targetScene.IsValid() && targetScene.isLoaded)
            {
                RoomRootManager.FindAllRoomRootsInScene(targetScene, sceneRoots);
            }

            // Map RoomDefinition -> scene RRSRoomRoots
            var defToRoots = new Dictionary<RoomDefinition, List<RRSRoomRoot>>();
            for (int i = 0; i < sceneRoots.Count; i++)
            {
                RRSRoomRoot root = sceneRoots[i];
                if (root == null) continue;

                if (root.RoomDefinition == null)
                {
                    report.AddIssue(new HouseValidationIssue(
                        HouseIssueSeverity.Error,
                        HouseIssueCategory.Association,
                        null,
                        root,
                        $"Scene room '{root.name}' has no RoomDefinition assigned.",
                        "Assign a valid RoomDefinition asset to this RRSRoomRoot."));
                    continue;
                }

                if (!defToRoots.TryGetValue(root.RoomDefinition, out List<RRSRoomRoot> list))
                {
                    list = new List<RRSRoomRoot>();
                    defToRoots[root.RoomDefinition] = list;
                }
                list.Add(root);

                if (!house.ContainsRoom(root.RoomDefinition))
                {
                    report.AddIssue(new HouseValidationIssue(
                        HouseIssueSeverity.Info,
                        HouseIssueCategory.Association,
                        root.RoomDefinition,
                        root,
                        $"Scene room '{root.RoomDefinition.RoomName}' is not associated with house '{house.HouseName}'.",
                        "Add this room to the house if it belongs to this house project."));
                }
            }

            // 2. Check associated rooms against scene & per-room validation
            var associatedSceneRoots = new List<RRSRoomRoot>();
            var footprints = new List<RoomFootprintInfo>();
            var seenRoomDefs = new HashSet<RoomDefinition>();

            for (int i = 0; i < house.Rooms.Count; i++)
            {
                RoomDefinition room = house.Rooms[i];
                if (room == null || !seenRoomDefs.Add(room))
                {
                    continue;
                }

                RRSRoomRoot primaryRoot = null;
                if (!defToRoots.TryGetValue(room, out List<RRSRoomRoot> matchingRoots) || matchingRoots.Count == 0)
                {
                    report.AddIssue(new HouseValidationIssue(
                        HouseIssueSeverity.Warning,
                        HouseIssueCategory.ScenePresence,
                        room,
                        null,
                        $"Associated room '{room.RoomName}' is not present in the active scene.",
                        "Create/place this room in the active scene or remove the unused association."));
                }
                else
                {
                    primaryRoot = matchingRoots[0];
                    associatedSceneRoots.Add(primaryRoot);
                    footprints.Add(RRSLayoutPlannerUtility.ComputeRoomFootprint(primaryRoot));

                    if (matchingRoots.Count > 1)
                    {
                        report.AddIssue(new HouseValidationIssue(
                            HouseIssueSeverity.Warning,
                            HouseIssueCategory.DuplicateIdentity,
                            room,
                            primaryRoot,
                            $"Room '{room.RoomName}' has {matchingRoots.Count} instances in the active scene.",
                            "Keep a single RRSRoomRoot per RoomDefinition in the house scene."));
                    }
                }

                // RoomDefinition-level validation
                List<RoomValidationIssue> roomIssues = RoomDefinitionValidator.Validate(room);
                for (int r = 0; r < roomIssues.Count; r++)
                {
                    RoomValidationIssue ri = roomIssues[r];
                    report.AddIssue(new HouseValidationIssue(
                        MapSeverity(ri.Severity),
                        HouseIssueCategory.RoomData,
                        room,
                        primaryRoot,
                        $"[{room.RoomName}] {ri.Message}"));
                }

                // Room layout validation if present in scene
                if (primaryRoot != null)
                {
                    LayoutValidationReport layoutReport = RRSLayoutValidator.ValidateRoomLayout(primaryRoot);
                    if (layoutReport != null)
                    {
                        for (int l = 0; l < layoutReport.Issues.Count; l++)
                        {
                            LayoutValidationIssue li = layoutReport.Issues[l];
                            report.AddIssue(new HouseValidationIssue(
                                MapLayoutSeverity(li.Severity),
                                HouseIssueCategory.RoomLayout,
                                room,
                                primaryRoot,
                                $"[{room.RoomName}] {li.Message}",
                                li.SuggestedFix));
                        }
                    }
                }
            }

            // 3. Spatial overlaps among associated scene rooms
            if (footprints.Count >= 2)
            {
                var conflicts = new List<RoomSpatialConflict>();
                RRSLayoutPlannerUtility.CheckRoomSpatialConflicts(footprints, conflicts);
                for (int i = 0; i < conflicts.Count; i++)
                {
                    RoomSpatialConflict c = conflicts[i];
                    RoomDefinition roomA = c.RoomA != null ? c.RoomA.RoomDefinition : null;
                    report.AddIssue(new HouseValidationIssue(
                        c.IsOverlap ? HouseIssueSeverity.Error : HouseIssueSeverity.Warning,
                        HouseIssueCategory.SpatialOverlap,
                        roomA,
                        c.RoomA,
                        c.Message,
                        "Move or rotate the overlapping rooms in the Layout view."));
                }
            }

            // 4. Connectivity analysis among associated scene rooms
            if (associatedSceneRoots.Count >= 2)
            {
                RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(associatedSceneRoots);
                for (int i = 0; i < graph.IsolatedRooms.Count; i++)
                {
                    RRSRoomRoot isolated = graph.IsolatedRooms[i];
                    if (isolated == null) continue;
                    string rName = isolated.RoomDefinition != null ? isolated.RoomDefinition.RoomName : isolated.name;
                    report.AddIssue(new HouseValidationIssue(
                        HouseIssueSeverity.Warning,
                        HouseIssueCategory.Connectivity,
                        isolated.RoomDefinition,
                        isolated,
                        $"Room '{rName}' is isolated (no doorway connections to other house rooms).",
                        "Align a doorway with an adjacent room."));
                }

                for (int i = 0; i < graph.Warnings.Count; i++)
                {
                    RoomConnectivityWarning w = graph.Warnings[i];
                    if (w == null) continue;
                    report.AddIssue(new HouseValidationIssue(
                        w.Severity == ConnectivityWarningSeverity.Warning ? HouseIssueSeverity.Warning : HouseIssueSeverity.Info,
                        HouseIssueCategory.Connectivity,
                        w.RoomRoot != null ? w.RoomRoot.RoomDefinition : null,
                        w.RoomRoot,
                        w.Message));
                }
            }

            return report;
        }

        private static HouseIssueSeverity MapSeverity(RoomValidationSeverity severity)
        {
            switch (severity)
            {
                case RoomValidationSeverity.Error: return HouseIssueSeverity.Error;
                case RoomValidationSeverity.Warning: return HouseIssueSeverity.Warning;
                default: return HouseIssueSeverity.Info;
            }
        }

        private static HouseIssueSeverity MapLayoutSeverity(LayoutIssueSeverity severity)
        {
            switch (severity)
            {
                case LayoutIssueSeverity.Error: return HouseIssueSeverity.Error;
                case LayoutIssueSeverity.Warning: return HouseIssueSeverity.Warning;
                default: return HouseIssueSeverity.Info;
            }
        }
    }
}
