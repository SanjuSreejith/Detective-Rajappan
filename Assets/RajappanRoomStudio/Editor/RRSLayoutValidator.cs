using System;
using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    public enum LayoutIssueSeverity
    {
        Info,
        Warning,
        Error
    }

    public enum LayoutIssueCategory
    {
        Boundary,
        Overlap,
        OpeningClearance,
        WallClearance,
        Bounds
    }

    [Serializable]
    public sealed class LayoutValidationIssue
    {
        public LayoutIssueSeverity Severity { get; }
        public LayoutIssueCategory Category { get; }
        public GameObject AffectedObject { get; }
        public string AffectedObjectName { get; }
        public string Message { get; }
        public string SuggestedFix { get; }
        public bool HasHighlightBounds { get; }
        public Bounds RoomLocalHighlightBounds { get; }

        public LayoutValidationIssue(
            LayoutIssueSeverity severity,
            LayoutIssueCategory category,
            GameObject affectedObject,
            string message,
            string suggestedFix = null,
            bool hasHighlightBounds = false,
            Bounds roomLocalHighlightBounds = default)
        {
            Severity = severity;
            Category = category;
            AffectedObject = affectedObject;
            AffectedObjectName = affectedObject != null ? affectedObject.name : "(Room)";
            Message = message ?? string.Empty;
            SuggestedFix = suggestedFix ?? string.Empty;
            HasHighlightBounds = hasHighlightBounds;
            RoomLocalHighlightBounds = roomLocalHighlightBounds;
        }
    }

    public sealed class LayoutValidationReport
    {
        public RRSRoomRoot RoomRoot { get; }
        public string RoomName { get; }
        public int InspectedObjectCount { get; }
        public List<LayoutValidationIssue> Issues { get; } = new List<LayoutValidationIssue>();

        public int ErrorCount { get; private set; }
        public int WarningCount { get; private set; }
        public int InfoCount { get; private set; }
        public bool HasIssues => Issues.Count > 0;

        public LayoutValidationReport(RRSRoomRoot roomRoot, int inspectedObjectCount)
        {
            RoomRoot = roomRoot;
            RoomName = roomRoot != null && roomRoot.RoomDefinition != null
                ? roomRoot.RoomDefinition.RoomName
                : (roomRoot != null ? roomRoot.name : "None");
            InspectedObjectCount = inspectedObjectCount;
        }

        public void AddIssue(LayoutValidationIssue issue)
        {
            if (issue == null)
            {
                return;
            }

            Issues.Add(issue);
            switch (issue.Severity)
            {
                case LayoutIssueSeverity.Error:
                    ErrorCount++;
                    break;
                case LayoutIssueSeverity.Warning:
                    WarningCount++;
                    break;
                case LayoutIssueSeverity.Info:
                    InfoCount++;
                    break;
            }
        }
    }

    /// <summary>
    /// Diagnostic, non-destructive layout validator for furniture placed inside an RRSRoomRoot.
    /// </summary>
    public static class RRSLayoutValidator
    {
        private const float Epsilon = 0.005f;
        private const float SevereBoundaryExceedance = 0.10f;

        private sealed class FurnitureItemBounds
        {
            public GameObject GameObject;
            public Vector3 RoomLocalPivot;
            public bool HasBounds;
            public Bounds RoomLocalBounds;
            public string BoundsSource;
        }

        public static LayoutValidationReport ValidateRoomLayout(
            RRSRoomRoot roomRoot,
            float doorClearanceDepth = 0.80f,
            float windowProximityMargin = 0.25f,
            float wallClearanceMargin = 0.02f)
        {
            if (roomRoot == null)
            {
                LayoutValidationReport nullReport = new LayoutValidationReport(null, 0);
                nullReport.AddIssue(new LayoutValidationIssue(
                    LayoutIssueSeverity.Error,
                    LayoutIssueCategory.Boundary,
                    null,
                    "No active RRSRoomRoot found to validate.",
                    "Select or generate an RRS room root in the scene."));
                return nullReport;
            }

            RoomDefinition definition = roomRoot.RoomDefinition;
            if (definition == null)
            {
                LayoutValidationReport missingDefReport = new LayoutValidationReport(roomRoot, 0);
                missingDefReport.AddIssue(new LayoutValidationIssue(
                    LayoutIssueSeverity.Error,
                    LayoutIssueCategory.Boundary,
                    roomRoot.gameObject,
                    $"Room root '{roomRoot.name}' is missing a RoomDefinition reference.",
                    "Assign a valid RoomDefinition asset to the RRSRoomRoot component."));
                return missingDefReport;
            }

            Transform container = roomRoot.transform.Find(RRSRoomRoot.PlacedFurnitureName);
            if (container == null || container.childCount == 0)
            {
                return new LayoutValidationReport(roomRoot, 0);
            }

            List<FurnitureItemBounds> items = CollectPlacedFurnitureItems(roomRoot.transform, container);
            LayoutValidationReport report = new LayoutValidationReport(roomRoot, items.Count);

            for (int i = 0; i < items.Count; i++)
            {
                FurnitureItemBounds item = items[i];
                if (!item.HasBounds)
                {
                    report.AddIssue(new LayoutValidationIssue(
                        LayoutIssueSeverity.Info,
                        LayoutIssueCategory.Bounds,
                        item.GameObject,
                        $"'{item.GameObject.name}' has no active Collider or MeshFilter bounds; overlap and clearance checks were skipped.",
                        "Add a Collider or MeshFilter to enable spatial layout checks."));
                }

                ValidateRoomBoundary(definition, item, report);
                ValidateWallClearance(definition, item, wallClearanceMargin, report);

                if (item.HasBounds && (item.RoomLocalBounds.max.y > definition.WallHeight + 0.1f || item.RoomLocalBounds.min.y < -0.1f))
                {
                    report.AddIssue(new LayoutValidationIssue(
                        LayoutIssueSeverity.Warning,
                        LayoutIssueCategory.Boundary,
                        item.GameObject,
                        $"'{item.GameObject.name}' extends vertically outside room height ([0, {definition.WallHeight:0.##}m]).",
                        "Adjust the object's vertical position or scale.",
                        true,
                        item.RoomLocalBounds));
                }
                ValidateOpeningClearances(definition, item, doorClearanceDepth, windowProximityMargin, report);
            }

            ValidatePairwiseOverlaps(items, report);
            return report;
        }

        private static List<FurnitureItemBounds> CollectPlacedFurnitureItems(Transform roomTransform, Transform container)
        {
            List<FurnitureItemBounds> items = new List<FurnitureItemBounds>(container.childCount);
            Matrix4x4 worldToRoom = roomTransform.worldToLocalMatrix;

            for (int i = 0; i < container.childCount; i++)
            {
                Transform child = container.GetChild(i);
                if (child == null || !child.gameObject.activeInHierarchy)
                {
                    continue;
                }

                bool hasBounds = TryComputeItemRoomLocalBounds(child.gameObject, worldToRoom, out Bounds localBounds, out string source);
                Vector3 localPivot = worldToRoom.MultiplyPoint3x4(child.position);

                items.Add(new FurnitureItemBounds
                {
                    GameObject = child.gameObject,
                    RoomLocalPivot = localPivot,
                    HasBounds = hasBounds,
                    RoomLocalBounds = localBounds,
                    BoundsSource = source
                });
            }

            return items;
        }

        public static bool TryComputeItemRoomLocalBounds(
            GameObject item,
            Matrix4x4 worldToRoom,
            out Bounds roomLocalBounds,
            out string boundsSource)
        {
            roomLocalBounds = default;
            boundsSource = null;

            if (item == null)
            {
                return false;
            }

            bool hasAny = false;
            Collider[] colliders = item.GetComponentsInChildren<Collider>(false);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider col = colliders[i];
                if (col == null || !col.enabled || col.isTrigger)
                {
                    continue;
                }

                if (TryComputeColliderRoomLocalBounds(col, worldToRoom, out Bounds colBounds))
                {
                    if (!hasAny)
                    {
                        roomLocalBounds = colBounds;
                        hasAny = true;
                    }
                    else
                    {
                        roomLocalBounds.Encapsulate(colBounds);
                    }
                }
            }

            if (hasAny)
            {
                boundsSource = "Collider";
                return true;
            }

            MeshFilter[] meshFilters = item.GetComponentsInChildren<MeshFilter>(false);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null)
                {
                    continue;
                }

                Matrix4x4 toRoom = worldToRoom * mf.transform.localToWorldMatrix;
                Bounds transformed = TransformBounds(mf.sharedMesh.bounds, toRoom);
                if (!hasAny)
                {
                    roomLocalBounds = transformed;
                    hasAny = true;
                }
                else
                {
                    roomLocalBounds.Encapsulate(transformed);
                }
            }

            if (hasAny)
            {
                boundsSource = "MeshFilter";
                return true;
            }

            return false;
        }

        private static bool TryComputeColliderRoomLocalBounds(Collider col, Matrix4x4 worldToRoom, out Bounds roomLocalBounds)
        {
            Matrix4x4 toRoom = worldToRoom * col.transform.localToWorldMatrix;

            if (col is BoxCollider box)
            {
                roomLocalBounds = TransformBounds(new Bounds(box.center, box.size), toRoom);
                return true;
            }

            if (col is SphereCollider sphere)
            {
                float diameter = sphere.radius * 2f;
                roomLocalBounds = TransformBounds(new Bounds(sphere.center, new Vector3(diameter, diameter, diameter)), toRoom);
                return true;
            }

            if (col is CapsuleCollider capsule)
            {
                float diameter = capsule.radius * 2f;
                float height = Mathf.Max(diameter, capsule.height);
                Vector3 size = capsule.direction == 0
                    ? new Vector3(height, diameter, diameter)
                    : capsule.direction == 1
                        ? new Vector3(diameter, height, diameter)
                        : new Vector3(diameter, diameter, height);
                roomLocalBounds = TransformBounds(new Bounds(capsule.center, size), toRoom);
                return true;
            }

            if (col is MeshCollider meshCol && meshCol.sharedMesh != null)
            {
                roomLocalBounds = TransformBounds(meshCol.sharedMesh.bounds, toRoom);
                return true;
            }

            Bounds worldBounds = col.bounds;
            if (worldBounds.size.sqrMagnitude > 0f)
            {
                roomLocalBounds = TransformBounds(worldBounds, worldToRoom);
                return true;
            }

            roomLocalBounds = default;
            return false;
        }

        private static Bounds TransformBounds(Bounds localBounds, Matrix4x4 matrix)
        {
            Vector3 center = localBounds.center;
            Vector3 extents = localBounds.extents;

            Vector3 worldCenter = matrix.MultiplyPoint3x4(center);
            Vector3 axisX = matrix.MultiplyVector(new Vector3(extents.x, 0f, 0f));
            Vector3 axisY = matrix.MultiplyVector(new Vector3(0f, extents.y, 0f));
            Vector3 axisZ = matrix.MultiplyVector(new Vector3(0f, 0f, extents.z));

            Vector3 newExtents = new Vector3(
                Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x),
                Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y),
                Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z));

            return new Bounds(worldCenter, newExtents * 2f);
        }

        private static void ValidateRoomBoundary(
            RoomDefinition definition,
            FurnitureItemBounds item,
            LayoutValidationReport report)
        {
            float halfW = definition.Width * 0.5f;
            float halfL = definition.Length * 0.5f;

            bool pivotOutside =
                Mathf.Abs(item.RoomLocalPivot.x) > halfW + Epsilon ||
                Mathf.Abs(item.RoomLocalPivot.z) > halfL + Epsilon;

            if (pivotOutside)
            {
                Bounds highlight = item.HasBounds
                    ? item.RoomLocalBounds
                    : new Bounds(item.RoomLocalPivot, Vector3.one * 0.35f);

                report.AddIssue(new LayoutValidationIssue(
                    LayoutIssueSeverity.Error,
                    LayoutIssueCategory.Boundary,
                    item.GameObject,
                    $"'{item.GameObject.name}' pivot is outside the room footprint ({definition.Width:0.##}m x {definition.Length:0.##}m).",
                    "Move the object back inside the room floor area.",
                    true,
                    highlight));
                return;
            }

            if (!item.HasBounds)
            {
                return;
            }

            float exceedX = Mathf.Max(
                0f,
                Mathf.Max(item.RoomLocalBounds.max.x - halfW, -halfW - item.RoomLocalBounds.min.x));
            float exceedZ = Mathf.Max(
                0f,
                Mathf.Max(item.RoomLocalBounds.max.z - halfL, -halfL - item.RoomLocalBounds.min.z));
            float maxExceed = Mathf.Max(exceedX, exceedZ);

            if (maxExceed > SevereBoundaryExceedance)
            {
                report.AddIssue(new LayoutValidationIssue(
                    LayoutIssueSeverity.Error,
                    LayoutIssueCategory.Boundary,
                    item.GameObject,
                    $"'{item.GameObject.name}' extends {maxExceed:0.00}m outside the room boundary.",
                    "Reposition or rotate the object so its footprint fits inside the room.",
                    true,
                    item.RoomLocalBounds));
            }
            else if (maxExceed > Epsilon)
            {
                report.AddIssue(new LayoutValidationIssue(
                    LayoutIssueSeverity.Warning,
                    LayoutIssueCategory.Boundary,
                    item.GameObject,
                    $"'{item.GameObject.name}' slightly crosses the room boundary by {maxExceed:0.00}m.",
                    "Nudge the object inward to keep its footprint within the room.",
                    true,
                    item.RoomLocalBounds));
            }
        }

        private static void ValidateWallClearance(
            RoomDefinition definition,
            FurnitureItemBounds item,
            float wallClearanceMargin,
            LayoutValidationReport report)
        {
            if (!item.HasBounds)
            {
                return;
            }

            float halfW = definition.Width * 0.5f;
            float halfL = definition.Length * 0.5f;
            float wallThickness = Mathf.Max(0.05f, definition.WallThickness);
            float wallHeight = Mathf.Max(0.5f, definition.WallHeight);
            float margin = Mathf.Max(0f, wallClearanceMargin);

            // Check overlap against each of the four perimeter wall volumes (with inward margin).
            Bounds[] wallVolumes =
            {
                CreateWallVolume(RoomWallSide.North, halfW, halfL, wallThickness, wallHeight, margin),
                CreateWallVolume(RoomWallSide.South, halfW, halfL, wallThickness, wallHeight, margin),
                CreateWallVolume(RoomWallSide.East, halfW, halfL, wallThickness, wallHeight, margin),
                CreateWallVolume(RoomWallSide.West, halfW, halfL, wallThickness, wallHeight, margin)
            };

            string[] wallNames = { "North", "South", "East", "West" };

            for (int i = 0; i < wallVolumes.Length; i++)
            {
                if (BoundsOverlap(item.RoomLocalBounds, wallVolumes[i], Epsilon))
                {
                    report.AddIssue(new LayoutValidationIssue(
                        LayoutIssueSeverity.Warning,
                        LayoutIssueCategory.WallClearance,
                        item.GameObject,
                        $"'{item.GameObject.name}' intersects or is too close to the {wallNames[i]} wall (approximate).",
                        $"Move the object slightly away from the {wallNames[i]} wall.",
                        true,
                        item.RoomLocalBounds));
                }
            }
        }

        private static Bounds CreateWallVolume(
            RoomWallSide side,
            float halfW,
            float halfL,
            float wallThickness,
            float wallHeight,
            float inwardMargin)
        {
            float spanX = (halfW + wallThickness) * 2f;
            float spanZ = (halfL + wallThickness) * 2f;
            float depth = wallThickness + inwardMargin;
            float centerY = wallHeight * 0.5f;

            switch (side)
            {
                case RoomWallSide.North:
                    return new Bounds(
                        new Vector3(0f, centerY, halfL - inwardMargin + depth * 0.5f),
                        new Vector3(spanX, wallHeight, depth));
                case RoomWallSide.South:
                    return new Bounds(
                        new Vector3(0f, centerY, -halfL + inwardMargin - depth * 0.5f),
                        new Vector3(spanX, wallHeight, depth));
                case RoomWallSide.East:
                    return new Bounds(
                        new Vector3(halfW - inwardMargin + depth * 0.5f, centerY, 0f),
                        new Vector3(depth, wallHeight, spanZ));
                case RoomWallSide.West:
                default:
                    return new Bounds(
                        new Vector3(-halfW + inwardMargin - depth * 0.5f, centerY, 0f),
                        new Vector3(depth, wallHeight, spanZ));
            }
        }

        private static void ValidateOpeningClearances(
            RoomDefinition definition,
            FurnitureItemBounds item,
            float doorClearanceDepth,
            float windowProximityMargin,
            LayoutValidationReport report)
        {
            if (!item.HasBounds || definition.Openings == null || definition.Openings.Count == 0)
            {
                return;
            }

            float halfW = definition.Width * 0.5f;
            float halfL = definition.Length * 0.5f;

            for (int i = 0; i < definition.Openings.Count; i++)
            {
                RoomOpening opening = definition.Openings[i];
                if (opening == null)
                {
                    continue;
                }

                float depth = opening.OpeningType == RoomOpeningType.Door
                    ? Mathf.Max(0.1f, doorClearanceDepth)
                    : Mathf.Max(0.05f, windowProximityMargin);

                Bounds clearanceZone = ComputeOpeningClearanceZone(opening, halfW, halfL, depth);
                if (!BoundsOverlap(item.RoomLocalBounds, clearanceZone, Epsilon))
                {
                    continue;
                }

                if (opening.OpeningType == RoomOpeningType.Door)
                {
                    report.AddIssue(new LayoutValidationIssue(
                        LayoutIssueSeverity.Warning,
                        LayoutIssueCategory.OpeningClearance,
                        item.GameObject,
                        $"'{item.GameObject.name}' obstructs the doorway clearance zone on the {opening.Wall} wall (approximate, {depth:0.00}m zone).",
                        $"Move '{item.GameObject.name}' clear of the {opening.Wall} door opening.",
                        true,
                        clearanceZone));
                }
                else
                {
                    report.AddIssue(new LayoutValidationIssue(
                        LayoutIssueSeverity.Warning,
                        LayoutIssueCategory.OpeningClearance,
                        item.GameObject,
                        $"'{item.GameObject.name}' overlaps or blocks the window clearance zone on the {opening.Wall} wall (approximate).",
                        $"Move or lower '{item.GameObject.name}' below the {opening.Wall} window sill ({opening.VerticalOffset:0.00}m).",
                        true,
                        clearanceZone));
                }
            }
        }

        private static Bounds ComputeOpeningClearanceZone(RoomOpening opening, float halfW, float halfL, float depth)
        {
            float width = Mathf.Max(0.1f, opening.Width);
            float height = Mathf.Max(0.1f, opening.Height);
            float centerY = opening.VerticalOffset + height * 0.5f;

            switch (opening.Wall)
            {
                case RoomWallSide.North:
                    return new Bounds(
                        new Vector3(opening.HorizontalOffset, centerY, halfL - depth * 0.5f),
                        new Vector3(width, height, depth));
                case RoomWallSide.South:
                    return new Bounds(
                        new Vector3(opening.HorizontalOffset, centerY, -halfL + depth * 0.5f),
                        new Vector3(width, height, depth));
                case RoomWallSide.East:
                    return new Bounds(
                        new Vector3(halfW - depth * 0.5f, centerY, opening.HorizontalOffset),
                        new Vector3(depth, height, width));
                case RoomWallSide.West:
                default:
                    return new Bounds(
                        new Vector3(-halfW + depth * 0.5f, centerY, opening.HorizontalOffset),
                        new Vector3(depth, height, width));
            }
        }

        private static void ValidatePairwiseOverlaps(
            List<FurnitureItemBounds> items,
            LayoutValidationReport report)
        {
            for (int i = 0; i < items.Count; i++)
            {
                FurnitureItemBounds a = items[i];
                if (!a.HasBounds)
                {
                    continue;
                }

                for (int j = i + 1; j < items.Count; j++)
                {
                    FurnitureItemBounds b = items[j];
                    if (!b.HasBounds)
                    {
                        continue;
                    }

                    if (!BoundsOverlap(a.RoomLocalBounds, b.RoomLocalBounds, Epsilon))
                    {
                        continue;
                    }

                    Bounds intersection = ComputeIntersection(a.RoomLocalBounds, b.RoomLocalBounds);
                    report.AddIssue(new LayoutValidationIssue(
                        LayoutIssueSeverity.Warning,
                        LayoutIssueCategory.Overlap,
                        a.GameObject,
                        $"'{a.GameObject.name}' overlaps '{b.GameObject.name}' (approximate AABB).",
                        $"Separate '{a.GameObject.name}' and '{b.GameObject.name}' so their bounds do not intersect.",
                        true,
                        intersection));
                }
            }
        }

        private static bool BoundsOverlap(Bounds a, Bounds b, float epsilon)
        {
            return a.max.x - epsilon > b.min.x && a.min.x + epsilon < b.max.x
                && a.max.y - epsilon > b.min.y && a.min.y + epsilon < b.max.y
                && a.max.z - epsilon > b.min.z && a.min.z + epsilon < b.max.z;
        }

        private static Bounds ComputeIntersection(Bounds a, Bounds b)
        {
            Vector3 min = Vector3.Max(a.min, b.min);
            Vector3 max = Vector3.Min(a.max, b.max);
            Vector3 size = Vector3.Max(Vector3.zero, max - min);
            return new Bounds((min + max) * 0.5f, size);
        }
    }
}
