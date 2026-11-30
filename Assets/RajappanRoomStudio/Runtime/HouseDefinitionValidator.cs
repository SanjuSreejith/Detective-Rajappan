using System;
using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio
{
    /// <summary>
    /// Stateless data validator for <see cref="HouseDefinition"/> assets.
    /// </summary>
    public static class HouseDefinitionValidator
    {
        public static List<RoomValidationIssue> Validate(HouseDefinition house)
        {
            var issues = new List<RoomValidationIssue>();

            if (house == null)
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Error,
                    nameof(HouseDefinition),
                    "HouseDefinition reference is null."));
                return issues;
            }

            if (string.IsNullOrWhiteSpace(house.HouseId))
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Error,
                    nameof(house.HouseId),
                    "House ID cannot be empty."));
            }

            if (string.IsNullOrWhiteSpace(house.HouseName))
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Error,
                    nameof(house.HouseName),
                    "House name cannot be empty."));
            }

            if (house.Settings != null)
            {
                ValidatePositiveFinite(house.Settings.DefaultWallHeight, "Settings.DefaultWallHeight", "Default wall height", issues);
                ValidatePositiveFinite(house.Settings.DefaultWallThickness, "Settings.DefaultWallThickness", "Default wall thickness", issues);
                ValidatePositiveFinite(house.Settings.DefaultFloorThickness, "Settings.DefaultFloorThickness", "Default floor thickness", issues);
            }

            List<RoomDefinition> rooms = house.Rooms;
            if (rooms == null || rooms.Count == 0)
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Info,
                    nameof(house.Rooms),
                    "House has no associated rooms yet."));
                return issues;
            }

            var seenRooms = new HashSet<RoomDefinition>();
            var seenRoomIds = new Dictionary<string, RoomDefinition>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < rooms.Count; i++)
            {
                RoomDefinition room = rooms[i];
                if (room == null)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Error,
                        $"Rooms[{i}]",
                        $"Room entry at index {i} is missing (null reference)."));
                    continue;
                }

                if (!seenRooms.Add(room))
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        $"Rooms[{i}]",
                        $"Room '{room.RoomName}' is associated multiple times in this house."));
                }

                if (!string.IsNullOrWhiteSpace(room.RoomId))
                {
                    if (seenRoomIds.TryGetValue(room.RoomId, out RoomDefinition existing) && existing != room)
                    {
                        issues.Add(new RoomValidationIssue(
                            RoomValidationSeverity.Error,
                            $"Rooms[{i}].RoomId",
                            $"Duplicate RoomId '{room.RoomId}' shared between '{existing.RoomName}' and '{room.RoomName}'."));
                    }
                    else
                    {
                        seenRoomIds[room.RoomId] = room;
                    }
                }
            }

            return issues;
        }

        private static void ValidatePositiveFinite(
            float value,
            string propertyName,
            string displayName,
            List<RoomValidationIssue> issues)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Error,
                    propertyName,
                    $"{displayName} must be a finite value greater than 0."));
            }
        }
    }
}
