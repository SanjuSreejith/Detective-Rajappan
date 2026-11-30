using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Stateless Undo-safe helper for creating, removing, and validating <see cref="RoomOpening"/> entries
    /// on a <see cref="RoomDefinition"/> without auto-regenerating scene geometry.
    /// </summary>
    public static class RRSOpeningEditorUtility
    {
        public static RoomOpening AddOpening(
            RoomDefinition room,
            RoomOpeningType type,
            RoomWallSide wall = RoomWallSide.North)
        {
            TryAddOpening(room, type, wall, out RoomOpening added, out _);
            return added;
        }

        public static bool TryAddOpening(
            RoomDefinition room,
            RoomOpeningType type,
            RoomWallSide wall,
            out RoomOpening added,
            out string errorMessage)
        {
            RoomOpeningPreset defaultPreset = type == RoomOpeningType.Door
                ? RoomOpeningPreset.StandardInteriorDoor
                : RoomOpeningPreset.StandardWindow;

            return TryAddPresetOpening(room, defaultPreset, wall, out added, out errorMessage);
        }

        public static RoomOpening AddPresetOpening(
            RoomDefinition room,
            RoomOpeningPreset preset,
            RoomWallSide wall = RoomWallSide.North)
        {
            TryAddPresetOpening(room, preset, wall, out RoomOpening added, out _);
            return added;
        }

        public static bool TryAddPresetOpening(
            RoomDefinition room,
            RoomOpeningPreset preset,
            RoomWallSide wall,
            out RoomOpening added,
            out string errorMessage)
        {
            added = null;
            if (room == null)
            {
                errorMessage = "No RoomDefinition selected.";
                return false;
            }

            if (room.Width <= 0f || room.Length <= 0f || room.WallHeight <= 0f)
            {
                errorMessage = "Cannot add opening: room dimensions must be greater than 0.";
                return false;
            }

            RoomOpeningPresets.GetValues(
                preset,
                out RoomOpeningType type,
                out float width,
                out float height,
                out float verticalOffset);

            float wallSpan = (wall == RoomWallSide.North || wall == RoomWallSide.South) ? room.Width : room.Length;
            if (width > wallSpan + 0.0001f)
            {
                errorMessage = $"Cannot add {preset}: default width ({width:0.##}m) exceeds {wall} wall span ({wallSpan:0.##}m).";
                return false;
            }

            if (verticalOffset + height > room.WallHeight + 0.0001f)
            {
                errorMessage = $"Cannot add {preset}: default top ({verticalOffset + height:0.##}m) exceeds wall height ({room.WallHeight:0.##}m).";
                return false;
            }

            if (!TryFindAvailableHorizontalOffset(room, wall, width, verticalOffset, height, out float offset))
            {
                errorMessage = $"Cannot add {preset} on {wall} wall: no non-overlapping space remains.";
                return false;
            }

            var opening = new RoomOpening(type, wall, offset, width, height, verticalOffset);
            opening.EnsureOpeningId();

            Undo.RecordObject(room, $"Add {type} Opening");
            room.Openings.Add(opening);
            EditorUtility.SetDirty(room);
            added = opening;
            errorMessage = string.Empty;
            return true;
        }

        public static bool RemoveOpeningAt(RoomDefinition room, int index)
        {
            if (room == null || room.Openings == null || index < 0 || index >= room.Openings.Count)
            {
                return false;
            }

            Undo.RecordObject(room, "Remove Opening");
            room.Openings.RemoveAt(index);
            EditorUtility.SetDirty(room);
            return true;
        }

        public static List<RoomValidationIssue> GetOpeningValidationIssues(RoomDefinition room)
        {
            var openingIssues = new List<RoomValidationIssue>();
            if (room == null)
            {
                return openingIssues;
            }

            List<RoomValidationIssue> allIssues = RoomDefinitionValidator.Validate(room);
            for (int i = 0; i < allIssues.Count; i++)
            {
                if (!string.IsNullOrEmpty(allIssues[i].Field) &&
                    allIssues[i].Field.StartsWith("Openings[", StringComparison.Ordinal))
                {
                    openingIssues.Add(allIssues[i]);
                }
            }

            return openingIssues;
        }

        public static List<RoomValidationIssue> GetIssuesForOpeningIndex(
            IReadOnlyList<RoomValidationIssue> openingIssues,
            int index)
        {
            var result = new List<RoomValidationIssue>();
            if (openingIssues == null)
            {
                return result;
            }

            string prefix = $"Openings[{index}]";
            for (int i = 0; i < openingIssues.Count; i++)
            {
                if (openingIssues[i].Field == prefix ||
                    openingIssues[i].Field.StartsWith(prefix + ".", StringComparison.Ordinal))
                {
                    result.Add(openingIssues[i]);
                }
            }

            return result;
        }

        public static bool TryFindAvailableHorizontalOffset(
            RoomDefinition room,
            RoomWallSide wall,
            float width,
            float verticalOffset,
            float height,
            out float offset)
        {
            float wallSpan = (wall == RoomWallSide.North || wall == RoomWallSide.South) ? room.Width : room.Length;
            float maxOffset = Mathf.Max(0f, (wallSpan - width) * 0.5f);

            if (!OverlapsExistingOnWall(room, wall, 0f, width, verticalOffset, height))
            {
                offset = 0f;
                return true;
            }

            const float step = 0.25f;
            for (float dist = step; dist <= maxOffset + 0.001f; dist += step)
            {
                float posCandidate = Mathf.Min(dist, maxOffset);
                if (!OverlapsExistingOnWall(room, wall, posCandidate, width, verticalOffset, height))
                {
                    offset = Mathf.Round(posCandidate * 100f) * 0.01f;
                    return true;
                }

                float negCandidate = -posCandidate;
                if (!OverlapsExistingOnWall(room, wall, negCandidate, width, verticalOffset, height))
                {
                    offset = Mathf.Round(negCandidate * 100f) * 0.01f;
                    return true;
                }
            }

            offset = 0f;
            return false;
        }

        private static bool OverlapsExistingOnWall(
            RoomDefinition room,
            RoomWallSide wall,
            float horizontalOffset,
            float width,
            float verticalOffset,
            float height)
        {
            const float margin = 0.1f;
            float uMin = horizontalOffset - width * 0.5f - margin;
            float uMax = horizontalOffset + width * 0.5f + margin;
            float vMin = verticalOffset;
            float vMax = verticalOffset + height;

            for (int i = 0; i < room.Openings.Count; i++)
            {
                RoomOpening existing = room.Openings[i];
                if (existing == null || existing.Wall != wall)
                {
                    continue;
                }

                float eUMin = existing.HorizontalOffset - existing.Width * 0.5f;
                float eUMax = existing.HorizontalOffset + existing.Width * 0.5f;
                float eVMin = existing.VerticalOffset;
                float eVMax = existing.VerticalOffset + existing.Height;

                if (Mathf.Min(uMax, eUMax) > Mathf.Max(uMin, eUMin) &&
                    Mathf.Min(vMax, eVMax) > Mathf.Max(vMin, eVMin))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
