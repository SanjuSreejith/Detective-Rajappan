using System;
using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio
{
    /// <summary>
    /// Lightweight, stateless validator for <see cref="RoomDefinition"/> data integrity.
    /// </summary>
    public static class RoomDefinitionValidator
    {
        private const float BoundsEpsilon = 0.0001f;

        /// <summary>
        /// Validates the given <see cref="RoomDefinition"/> and returns all detected issues.
        /// </summary>
        public static List<RoomValidationIssue> Validate(RoomDefinition room)
        {
            var issues = new List<RoomValidationIssue>();

            if (room == null)
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Error,
                    nameof(RoomDefinition),
                    "RoomDefinition reference is null."));
                return issues;
            }

            if (string.IsNullOrWhiteSpace(room.RoomId))
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Error,
                    nameof(room.RoomId),
                    "Room ID cannot be empty."));
            }

            if (string.IsNullOrWhiteSpace(room.RoomName))
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Error,
                    nameof(room.RoomName),
                    "Room name cannot be empty."));
            }

            bool validWidth = ValidatePositiveFinite(room.Width, nameof(room.Width), "Room width", issues);
            bool validLength = ValidatePositiveFinite(room.Length, nameof(room.Length), "Room length", issues);
            bool validHeight = ValidatePositiveFinite(room.WallHeight, nameof(room.WallHeight), "Wall height", issues);
            bool validThickness = ValidatePositiveFinite(room.WallThickness, nameof(room.WallThickness), "Wall thickness", issues);
            ValidatePositiveFinite(room.FloorThickness, nameof(room.FloorThickness), "Floor thickness", issues);

            if (validWidth && validLength && validThickness)
            {
                float minFootprint = Mathf.Min(room.Width, room.Length);
                if (room.WallThickness * 2f >= minFootprint)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        nameof(room.WallThickness),
                        "Wall thickness is too large relative to room width/length and leaves no interior space."));
                }
            }

            ValidateWallConfigs(room, issues);
            ValidateOpenings(room, validWidth, validLength, validHeight, issues);
            ValidateArchitecturalDetails(room, validWidth, validLength, validHeight, issues);
            ValidateFloorSurface(room, validWidth, validLength, issues);
            ValidateCeilingDesign(room, validWidth, validLength, validHeight, issues);
            ValidateWallSurfaces(room, validWidth, validLength, issues);
            ValidateLighting(room, validWidth, validLength, validHeight, issues);

            return issues;
        }

        private static void ValidateLighting(
            RoomDefinition room,
            bool validWidth,
            bool validLength,
            bool validHeight,
            List<RoomValidationIssue> issues)
        {
            if (room.Lighting == null || room.Lighting.Lights == null)
            {
                return;
            }

            List<RoomLightEntry> lights = room.Lighting.Lights;
            if (lights.Count > 12)
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Warning,
                    "Lighting.Lights",
                    $"Room has {lights.Count} lights configured; consider reducing count for better runtime performance."));
            }

            var seenIds = new HashSet<string>();
            float halfW = validWidth ? room.Width * 0.5f : 0f;
            float halfL = validLength ? room.Length * 0.5f : 0f;

            for (int i = 0; i < lights.Count; i++)
            {
                RoomLightEntry l = lights[i];
                if (l == null) continue;

                string prefix = $"Lighting.Lights[{i}]";
                if (!string.IsNullOrWhiteSpace(l.LightId) && !seenIds.Add(l.LightId))
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        $"{prefix}.LightId",
                        $"Duplicate light ID '{l.LightId}' on '{l.LightName}'."));
                }

                if (float.IsNaN(l.Intensity) || float.IsInfinity(l.Intensity) || l.Intensity < 0f)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Error,
                        $"{prefix}.Intensity",
                        $"Light '{l.LightName}' intensity must be finite and >= 0."));
                }

                if (l.LightType != RRSLightType.Directional)
                {
                    ValidatePositiveFinite(l.Range, $"{prefix}.Range", $"Light '{l.LightName}' range", issues);
                }

                if (l.LightType == RRSLightType.Spot)
                {
                    if (float.IsNaN(l.SpotAngle) || float.IsInfinity(l.SpotAngle) || l.SpotAngle <= 0f || l.SpotAngle > 179f)
                    {
                        issues.Add(new RoomValidationIssue(
                            RoomValidationSeverity.Error,
                            $"{prefix}.SpotAngle",
                            $"Spot light '{l.LightName}' angle must be between 1 and 179 degrees."));
                    }
                }

                if (validWidth && validLength &&
                    (Mathf.Abs(l.LocalPosition.x) > halfW + BoundsEpsilon ||
                     Mathf.Abs(l.LocalPosition.z) > halfL + BoundsEpsilon ||
                     l.LocalPosition.y < -BoundsEpsilon ||
                     (validHeight && l.LocalPosition.y > room.WallHeight + 0.5f)))
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        $"{prefix}.LocalPosition",
                        $"Light '{l.LightName}' is positioned outside the room bounds."));
                }
            }
        }

        private static void ValidateWallSurfaces(
            RoomDefinition room,
            bool validWidth,
            bool validLength,
            List<RoomValidationIssue> issues)
        {
            if (room.WallConfigs != null)
            {
                for (int i = 0; i < room.WallConfigs.Count; i++)
                {
                    RoomWallConfig wc = room.WallConfigs[i];
                    if (wc == null || wc.SurfaceSettings == null) continue;
                    RoomWallSurfaceSettings s = wc.SurfaceSettings;
                    string prefix = $"WallConfigs[{wc.WallSide}].Surface";

                    if (s.TextureTiling.x <= 0f || s.TextureTiling.y <= 0f ||
                        float.IsNaN(s.TextureTiling.x) || float.IsNaN(s.TextureTiling.y))
                    {
                        issues.Add(new RoomValidationIssue(
                            RoomValidationSeverity.Error,
                            $"{prefix}.TextureTiling",
                            $"{wc.WallSide} wall texture tiling must be positive finite values."));
                    }

                    if (s.FinishMode == RoomWallFinishMode.TwoTone)
                    {
                        float resolvedH = room.GetResolvedWallHeight(wc.WallSide);
                        if (ValidatePositiveFinite(s.SplitHeight, $"{prefix}.SplitHeight", $"{wc.WallSide} two-tone split height", issues) &&
                            s.SplitHeight >= resolvedH - BoundsEpsilon)
                        {
                            issues.Add(new RoomValidationIssue(
                                RoomValidationSeverity.Warning,
                                $"{prefix}.SplitHeight",
                                $"{wc.WallSide} two-tone split height ({s.SplitHeight:0.##}m) must be below wall height ({resolvedH:0.##}m)."));
                        }

                        if (s.AddTransitionTrim)
                        {
                            ValidatePositiveFinite(s.TrimHeight, $"{prefix}.TrimHeight", $"{wc.WallSide} transition trim height", issues);
                            ValidatePositiveFinite(s.TrimDepth, $"{prefix}.TrimDepth", $"{wc.WallSide} transition trim depth", issues);
                        }
                    }
                    else if (s.FinishMode == RoomWallFinishMode.Paneled)
                    {
                        ValidatePositiveFinite(s.PanelWidth, $"{prefix}.PanelWidth", $"{wc.WallSide} panel width", issues);
                        ValidatePositiveFinite(s.PanelHeight, $"{prefix}.PanelHeight", $"{wc.WallSide} panel height", issues);
                        ValidatePositiveFinite(s.PanelDepth, $"{prefix}.PanelDepth", $"{wc.WallSide} panel depth", issues);
                        if (float.IsNaN(s.PanelSpacing) || float.IsInfinity(s.PanelSpacing) || s.PanelSpacing < 0f)
                        {
                            issues.Add(new RoomValidationIssue(
                                RoomValidationSeverity.Error,
                                $"{prefix}.PanelSpacing",
                                $"{wc.WallSide} panel spacing must be finite and >= 0."));
                        }
                    }
                }
            }

            if (room.WallSurfaceSections != null)
            {
                for (int i = 0; i < room.WallSurfaceSections.Count; i++)
                {
                    RoomWallSurfaceSectionConfig sec = room.WallSurfaceSections[i];
                    if (sec == null) continue;

                    string prefix = $"WallSurfaceSections[{i}]";
                    bool validW = ValidatePositiveFinite(sec.Width, $"{prefix}.Width", $"Surface section '{sec.SectionName}' width", issues);
                    bool validH = ValidatePositiveFinite(sec.Height, $"{prefix}.Height", $"Surface section '{sec.SectionName}' height", issues);

                    if (!room.GetResolvedWallEnabled(sec.WallSide))
                    {
                        issues.Add(new RoomValidationIssue(
                            RoomValidationSeverity.Warning,
                            $"{prefix}.WallSide",
                            $"Surface section '{sec.SectionName}' targets disabled {sec.WallSide} wall."));
                    }

                    bool isNS = sec.WallSide == RoomWallSide.North || sec.WallSide == RoomWallSide.South;
                    bool hasSpan = isNS ? validWidth : validLength;
                    if (hasSpan && validW && validH)
                    {
                        float halfSpan = (isNS ? room.Width : room.Length) * 0.5f;
                        float uMin = sec.HorizontalOffset - sec.Width * 0.5f;
                        float uMax = sec.HorizontalOffset + sec.Width * 0.5f;
                        float vMax = sec.VerticalOffset + sec.Height;
                        float wallH = room.GetResolvedWallHeight(sec.WallSide);

                        if (uMin < -halfSpan - BoundsEpsilon || uMax > halfSpan + BoundsEpsilon ||
                            sec.VerticalOffset < -BoundsEpsilon || vMax > wallH + BoundsEpsilon)
                        {
                            issues.Add(new RoomValidationIssue(
                                RoomValidationSeverity.Warning,
                                $"{prefix}.Bounds",
                                $"Surface section '{sec.SectionName}' exceeds {sec.WallSide} wall bounds."));
                        }

                        // Check opening overlap
                        if (room.Openings != null)
                        {
                            for (int o = 0; o < room.Openings.Count; o++)
                            {
                                RoomOpening op = room.Openings[o];
                                if (op == null || op.Wall != sec.WallSide) continue;
                                float oUMin = op.HorizontalOffset - op.Width * 0.5f;
                                float oUMax = op.HorizontalOffset + op.Width * 0.5f;
                                float oVMin = op.VerticalOffset;
                                float oVMax = op.VerticalOffset + op.Height;

                                if (uMax > oUMin + BoundsEpsilon && uMin < oUMax - BoundsEpsilon &&
                                    vMax > oVMin + BoundsEpsilon && sec.VerticalOffset < oVMax - BoundsEpsilon)
                                {
                                    issues.Add(new RoomValidationIssue(
                                        RoomValidationSeverity.Warning,
                                        $"{prefix}.OpeningConflict",
                                        $"Surface section '{sec.SectionName}' overlaps an opening on {sec.WallSide} wall."));
                                }
                            }
                        }
                    }
                }
            }
        }

        private static void ValidateCeilingDesign(
            RoomDefinition room,
            bool validWidth,
            bool validLength,
            bool validHeight,
            List<RoomValidationIssue> issues)
        {
            if (!room.GenerateCeiling || room.CeilingDesign == null)
            {
                return;
            }

            RoomCeilingDesignConfig c = room.CeilingDesign;
            if (c.OverrideHeight)
            {
                ValidatePositiveFinite(c.CeilingHeight, "CeilingDesign.CeilingHeight", "Ceiling height override", issues);
            }

            ValidatePositiveFinite(c.CeilingThickness, "CeilingDesign.CeilingThickness", "Ceiling thickness", issues);

            switch (c.Style)
            {
                case RoomCeilingStyle.Beam:
                    ValidatePositiveFinite(c.BeamWidth, "CeilingDesign.BeamWidth", "Ceiling beam width", issues);
                    ValidatePositiveFinite(c.BeamDepth, "CeilingDesign.BeamDepth", "Ceiling beam depth", issues);
                    ValidatePositiveFinite(c.BeamSpacing, "CeilingDesign.BeamSpacing", "Ceiling beam spacing", issues);
                    break;
                case RoomCeilingStyle.Panel:
                    ValidatePositiveFinite(c.PanelWidth, "CeilingDesign.PanelWidth", "Ceiling panel width", issues);
                    ValidatePositiveFinite(c.PanelLength, "CeilingDesign.PanelLength", "Ceiling panel length", issues);
                    ValidatePositiveFinite(c.PanelDepth, "CeilingDesign.PanelDepth", "Ceiling panel depth", issues);
                    if (float.IsNaN(c.PanelSpacing) || float.IsInfinity(c.PanelSpacing) || c.PanelSpacing < 0f)
                    {
                        issues.Add(new RoomValidationIssue(
                            RoomValidationSeverity.Error,
                            "CeilingDesign.PanelSpacing",
                            "Ceiling panel spacing must be finite and >= 0."));
                    }
                    break;
                case RoomCeilingStyle.Inset:
                    bool validIw = ValidatePositiveFinite(c.InsetWidth, "CeilingDesign.InsetWidth", "Ceiling inset width", issues);
                    bool validIl = ValidatePositiveFinite(c.InsetLength, "CeilingDesign.InsetLength", "Ceiling inset length", issues);
                    ValidatePositiveFinite(c.InsetDepth, "CeilingDesign.InsetDepth", "Ceiling inset depth", issues);
                    if (validWidth && validLength && validIw && validIl &&
                        (c.InsetWidth >= room.Width || c.InsetLength >= room.Length))
                    {
                        issues.Add(new RoomValidationIssue(
                            RoomValidationSeverity.Warning,
                            "CeilingDesign.InsetWidth",
                            $"Ceiling inset ({c.InsetWidth:0.##}m x {c.InsetLength:0.##}m) exceeds or matches room bounds ({room.Width:0.##}m x {room.Length:0.##}m)."));
                    }
                    break;
                case RoomCeilingStyle.Decorative:
                    ValidatePositiveFinite(c.DecorativeBandWidth, "CeilingDesign.DecorativeBandWidth", "Ceiling decorative band width", issues);
                    ValidatePositiveFinite(c.DecorativeDrop, "CeilingDesign.DecorativeDrop", "Ceiling decorative drop", issues);
                    break;
            }
        }

        private static void ValidateFloorSurface(
            RoomDefinition room,
            bool validWidth,
            bool validLength,
            List<RoomValidationIssue> issues)
        {
            RoomFloorConfig floorCfg = room.FloorSurface;
            if (floorCfg == null)
            {
                return;
            }

            ValidateFloorSurfaceSettings(floorCfg.PrimarySurface, "FloorSurface.Primary", "Primary floor", issues);

            float halfW = validWidth ? room.Width * 0.5f : 0f;
            float halfL = validLength ? room.Length * 0.5f : 0f;

            for (int i = 0; i < floorCfg.Zones.Count; i++)
            {
                RoomFloorZoneConfig z = floorCfg.Zones[i];
                if (z == null) continue;

                string prefix = $"FloorSurface.Zones[{i}]";
                bool validZx = ValidatePositiveFinite(z.Size.x, $"{prefix}.Size.x", $"Floor zone '{z.ZoneName}' width", issues);
                bool validZz = ValidatePositiveFinite(z.Size.y, $"{prefix}.Size.y", $"Floor zone '{z.ZoneName}' length", issues);

                if (float.IsNaN(z.YawDegrees) || float.IsInfinity(z.YawDegrees))
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Error,
                        $"{prefix}.YawDegrees",
                        $"Floor zone '{z.ZoneName}' rotation must be a finite number."));
                }

                ValidateFloorSurfaceSettings(z.SurfaceSettings, $"{prefix}.Surface", $"Floor zone '{z.ZoneName}'", issues);

                if (validWidth && validLength && validZx && validZz)
                {
                    float zHalfX = z.Size.x * 0.5f;
                    float zHalfZ = z.Size.y * 0.5f;
                    if (Mathf.Abs(z.LocalCenter.x) + zHalfX > halfW + BoundsEpsilon ||
                        Mathf.Abs(z.LocalCenter.y) + zHalfZ > halfL + BoundsEpsilon)
                    {
                        issues.Add(new RoomValidationIssue(
                            RoomValidationSeverity.Warning,
                            $"{prefix}.LocalCenter",
                            $"Floor zone '{z.ZoneName}' extends outside the room footprint ({room.Width:0.##}m x {room.Length:0.##}m)."));
                    }
                }
            }

            // Pairwise zone overlap warnings
            for (int i = 0; i < floorCfg.Zones.Count; i++)
            {
                RoomFloorZoneConfig a = floorCfg.Zones[i];
                if (a == null) continue;
                for (int j = i + 1; j < floorCfg.Zones.Count; j++)
                {
                    RoomFloorZoneConfig b = floorCfg.Zones[j];
                    if (b == null) continue;

                    bool overlapX = Mathf.Abs(a.LocalCenter.x - b.LocalCenter.x) < (a.Size.x + b.Size.x) * 0.5f - BoundsEpsilon;
                    bool overlapZ = Mathf.Abs(a.LocalCenter.y - b.LocalCenter.y) < (a.Size.y + b.Size.y) * 0.5f - BoundsEpsilon;
                    if (overlapX && overlapZ)
                    {
                        issues.Add(new RoomValidationIssue(
                            RoomValidationSeverity.Warning,
                            $"FloorSurface.Zones[{j}]",
                            $"Floor zone '{b.ZoneName}' overlaps '{a.ZoneName}'."));
                    }
                }
            }
        }

        private static void ValidateFloorSurfaceSettings(
            RoomFloorSurfaceSettings s,
            string prefix,
            string label,
            List<RoomValidationIssue> issues)
        {
            if (s == null || s.SurfaceMode == RoomFloorSurfaceMode.Standard)
            {
                return;
            }

            bool validTw = ValidatePositiveFinite(s.TileWidth, $"{prefix}.TileWidth", $"{label} tile width", issues);
            bool validTl = ValidatePositiveFinite(s.TileLength, $"{prefix}.TileLength", $"{label} tile length", issues);
            ValidatePositiveFinite(s.TileThickness, $"{prefix}.TileThickness", $"{label} tile thickness", issues);

            if (float.IsNaN(s.GroutWidth) || float.IsInfinity(s.GroutWidth) || s.GroutWidth < 0f)
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Error,
                    $"{prefix}.GroutWidth",
                    $"{label} grout width must be finite and >= 0."));
            }
            else if (validTw && validTl && s.GroutWidth >= Mathf.Min(s.TileWidth, s.TileLength))
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Warning,
                    $"{prefix}.GroutWidth",
                    $"{label} grout width ({s.GroutWidth:0.###}m) is >= tile size and will hide tiles."));
            }

            if (float.IsNaN(s.PatternRotationDegrees) || float.IsInfinity(s.PatternRotationDegrees))
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Error,
                    $"{prefix}.PatternRotationDegrees",
                    $"{label} pattern rotation must be finite."));
            }
        }

        private static void ValidateArchitecturalDetails(
            RoomDefinition room,
            bool validWidth,
            bool validLength,
            bool validHeight,
            List<RoomValidationIssue> issues)
        {
            RoomArchitecturalDetailsConfig details = room.ArchitecturalDetails;
            if (details == null)
            {
                return;
            }

            if (details.Skirting.Enabled)
            {
                ValidatePositiveFinite(details.Skirting.Height, "ArchitecturalDetails.Skirting.Height", "Skirting height", issues);
                ValidatePositiveFinite(details.Skirting.Thickness, "ArchitecturalDetails.Skirting.Thickness", "Skirting thickness", issues);
                WarnIfDetailTargetsDisabledWall(room, details.Skirting.Walls, "Skirting", issues);
            }

            if (details.Cornice.Enabled)
            {
                ValidatePositiveFinite(details.Cornice.Height, "ArchitecturalDetails.Cornice.Height", "Cornice height", issues);
                ValidatePositiveFinite(details.Cornice.Depth, "ArchitecturalDetails.Cornice.Depth", "Cornice depth", issues);
                WarnIfDetailTargetsDisabledWall(room, details.Cornice.Walls, "Cornice", issues);
            }

            if (details.WallTrim.Enabled)
            {
                ValidatePositiveFinite(details.WallTrim.BandHeight, "ArchitecturalDetails.WallTrim.BandHeight", "Wall trim band height", issues);
                ValidatePositiveFinite(details.WallTrim.Thickness, "ArchitecturalDetails.WallTrim.Thickness", "Wall trim thickness", issues);
                if (float.IsNaN(details.WallTrim.HeightFromFloor) || float.IsInfinity(details.WallTrim.HeightFromFloor) || details.WallTrim.HeightFromFloor < 0f)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Error,
                        "ArchitecturalDetails.WallTrim.HeightFromFloor",
                        "Wall trim height from floor must be finite and >= 0."));
                }

                WarnIfDetailTargetsDisabledWall(room, details.WallTrim.Walls, "Wall trim", issues);
            }

            float halfW = validWidth ? room.Width * 0.5f : 0f;
            float halfL = validLength ? room.Length * 0.5f : 0f;

            for (int i = 0; i < details.Pillars.Count; i++)
            {
                RoomPillarConfig p = details.Pillars[i];
                if (p == null) continue;

                ValidatePositiveFinite(p.Width, $"ArchitecturalDetails.Pillars[{i}].Width", $"Pillar '{p.PillarName}' width", issues);
                ValidatePositiveFinite(p.Height, $"ArchitecturalDetails.Pillars[{i}].Height", $"Pillar '{p.PillarName}' height", issues);
                if (p.Shape != RoomPillarShape.Square)
                {
                    ValidatePositiveFinite(p.Depth, $"ArchitecturalDetails.Pillars[{i}].Depth", $"Pillar '{p.PillarName}' depth", issues);
                }

                if (validWidth && validLength && (Mathf.Abs(p.LocalPosition.x) > halfW || Mathf.Abs(p.LocalPosition.z) > halfL))
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        $"ArchitecturalDetails.Pillars[{i}].LocalPosition",
                        $"Pillar '{p.PillarName}' is positioned outside the room footprint."));
                }

                if (validHeight && p.LocalPosition.y + p.Height > room.WallHeight + BoundsEpsilon)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        $"ArchitecturalDetails.Pillars[{i}].Height",
                        $"Pillar '{p.PillarName}' extends above room wall height ({room.WallHeight:0.##}m)."));
                }
            }

            for (int i = 0; i < details.Beams.Count; i++)
            {
                RoomBeamConfig b = details.Beams[i];
                if (b == null) continue;

                ValidatePositiveFinite(b.Length, $"ArchitecturalDetails.Beams[{i}].Length", $"Beam '{b.BeamName}' length", issues);
                ValidatePositiveFinite(b.Width, $"ArchitecturalDetails.Beams[{i}].Width", $"Beam '{b.BeamName}' width", issues);
                ValidatePositiveFinite(b.Height, $"ArchitecturalDetails.Beams[{i}].Height", $"Beam '{b.BeamName}' height", issues);

                if (validWidth && validLength && (Mathf.Abs(b.LocalPosition.x) > halfW || Mathf.Abs(b.LocalPosition.z) > halfL))
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        $"ArchitecturalDetails.Beams[{i}].LocalPosition",
                        $"Beam '{b.BeamName}' is positioned outside the room footprint."));
                }
            }
        }

        private static void WarnIfDetailTargetsDisabledWall(
            RoomDefinition room,
            RoomWallMask mask,
            string detailLabel,
            List<RoomValidationIssue> issues)
        {
            RoomWallSide[] sides = { RoomWallSide.North, RoomWallSide.South, RoomWallSide.East, RoomWallSide.West };
            RoomWallMask[] flags = { RoomWallMask.North, RoomWallMask.South, RoomWallMask.East, RoomWallMask.West };

            for (int i = 0; i < sides.Length; i++)
            {
                if ((mask & flags[i]) != 0 && !room.GetResolvedWallEnabled(sides[i]))
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        $"ArchitecturalDetails.{detailLabel}",
                        $"{detailLabel} targets {sides[i]} wall, which is currently disabled; {detailLabel.ToLowerInvariant()} will be skipped on {sides[i]}."));
                }
            }
        }

        private static void ValidateWallConfigs(RoomDefinition room, List<RoomValidationIssue> issues)
        {
            IReadOnlyList<RoomWallConfig> configs = room.WallConfigs;
            if (configs == null || configs.Count == 0)
            {
                return;
            }

            for (int i = 0; i < configs.Count; i++)
            {
                RoomWallConfig cfg = configs[i];
                if (cfg == null) continue;

                if (cfg.OverrideHeight)
                {
                    ValidatePositiveFinite(cfg.HeightOverride, $"WallConfigs[{cfg.WallSide}].Height", $"{cfg.WallSide} wall height override", issues);
                }

                if (cfg.OverrideThickness)
                {
                    ValidatePositiveFinite(cfg.ThicknessOverride, $"WallConfigs[{cfg.WallSide}].Thickness", $"{cfg.WallSide} wall thickness override", issues);
                }

                if (!cfg.Enabled && room.Openings != null)
                {
                    int openingCount = 0;
                    for (int o = 0; o < room.Openings.Count; o++)
                    {
                        if (room.Openings[o] != null && room.Openings[o].Wall == cfg.WallSide)
                        {
                            openingCount++;
                        }
                    }

                    if (openingCount > 0)
                    {
                        issues.Add(new RoomValidationIssue(
                            RoomValidationSeverity.Warning,
                            $"WallConfigs[{cfg.WallSide}].Enabled",
                            $"{cfg.WallSide} wall is disabled but has {openingCount} opening(s) assigned; openings will be preserved without wall geometry."));
                    }
                }
            }
        }

        /// <summary>
        /// Returns true if <see cref="Validate"/> produces no <see cref="RoomValidationSeverity.Error"/> issues.
        /// </summary>
        public static bool IsValid(RoomDefinition room)
        {
            var issues = Validate(room);
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].Severity == RoomValidationSeverity.Error)
                    return false;
            }

            return true;
        }

        private static bool ValidatePositiveFinite(
            float value,
            string fieldName,
            string label,
            List<RoomValidationIssue> issues)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
            {
                issues.Add(new RoomValidationIssue(
                    RoomValidationSeverity.Error,
                    fieldName,
                    $"{label} must be a finite number greater than 0."));
                return false;
            }

            return true;
        }

        private static void ValidateOpenings(
            RoomDefinition room,
            bool validWidth,
            bool validLength,
            bool validHeight,
            List<RoomValidationIssue> issues)
        {
            IReadOnlyList<RoomOpening> openings = room.Openings;
            if (openings == null || openings.Count == 0)
            {
                return;
            }

            var seenIds = new HashSet<string>();
            var validBoundsPerWall = new List<(int index, RoomWallSide wall, float uMin, float uMax, float vMin, float vMax)>();

            for (int i = 0; i < openings.Count; i++)
            {
                RoomOpening opening = openings[i];
                string prefix = $"Openings[{i}]";

                if (opening == null)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Error,
                        prefix,
                        "Opening entry is null."));
                    continue;
                }

                if (string.IsNullOrWhiteSpace(opening.OpeningId))
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Error,
                        $"{prefix}.OpeningId",
                        "Opening ID cannot be empty."));
                }
                else if (!seenIds.Add(opening.OpeningId))
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Error,
                        $"{prefix}.OpeningId",
                        $"Duplicate Opening ID '{opening.OpeningId}'."));
                }

                bool validWall = Enum.IsDefined(typeof(RoomWallSide), opening.Wall);
                if (!validWall)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Error,
                        $"{prefix}.Wall",
                        "Invalid wall identifier."));
                }

                if (!Enum.IsDefined(typeof(RoomOpeningType), opening.OpeningType))
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Error,
                        $"{prefix}.OpeningType",
                        "Invalid opening type."));
                }

                bool validOpeningWidth = ValidatePositiveFinite(opening.Width, $"{prefix}.Width", "Opening width", issues);
                bool validOpeningHeight = ValidatePositiveFinite(opening.Height, $"{prefix}.Height", "Opening height", issues);

                bool validHorizontalOffset = !float.IsNaN(opening.HorizontalOffset) && !float.IsInfinity(opening.HorizontalOffset);
                if (!validHorizontalOffset)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Error,
                        $"{prefix}.HorizontalOffset",
                        "Opening horizontal offset must be a finite number."));
                }

                bool validVerticalOffset = !float.IsNaN(opening.VerticalOffset) && !float.IsInfinity(opening.VerticalOffset) && opening.VerticalOffset >= 0f;
                if (!validVerticalOffset)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Error,
                        $"{prefix}.VerticalOffset",
                        "Opening vertical offset must be a finite number greater than or equal to 0."));
                }

                bool fitsHorizontally = false;
                float uMin = 0f;
                float uMax = 0f;
                if (validWall && validOpeningWidth && validHorizontalOffset)
                {
                    bool isNorthSouth = opening.Wall == RoomWallSide.North || opening.Wall == RoomWallSide.South;
                    bool hasWallSpan = isNorthSouth ? validWidth : validLength;
                    if (hasWallSpan)
                    {
                        float usableWallSpan = isNorthSouth ? room.Width : room.Length;
                        float halfSpan = usableWallSpan * 0.5f;
                        uMin = opening.HorizontalOffset - opening.Width * 0.5f;
                        uMax = opening.HorizontalOffset + opening.Width * 0.5f;

                        if (uMin < -halfSpan - BoundsEpsilon || uMax > halfSpan + BoundsEpsilon)
                        {
                            issues.Add(new RoomValidationIssue(
                                RoomValidationSeverity.Error,
                                $"{prefix}.HorizontalOffset",
                                $"Opening on {opening.Wall} wall ([{uMin:0.##}, {uMax:0.##}]m) exceeds usable wall bounds ([{-halfSpan:0.##}, {halfSpan:0.##}]m)."));
                        }
                        else
                        {
                            fitsHorizontally = true;
                        }
                    }
                }

                bool fitsVertically = false;
                float vMin = opening.VerticalOffset;
                float vMax = opening.VerticalOffset + opening.Height;
                float resolvedWallHeight = room.GetResolvedWallHeight(opening.Wall);
                bool validResolvedHeight = !float.IsNaN(resolvedWallHeight) && !float.IsInfinity(resolvedWallHeight) && resolvedWallHeight > 0f;
                if (validOpeningHeight && validVerticalOffset && (validHeight || validResolvedHeight))
                {
                    if (vMax > resolvedWallHeight + BoundsEpsilon)
                    {
                        issues.Add(new RoomValidationIssue(
                            RoomValidationSeverity.Error,
                            $"{prefix}.Height",
                            $"Opening top ({vMax:0.##}m) exceeds {opening.Wall} wall height ({resolvedWallHeight:0.##}m)."));
                    }
                    else
                    {
                        fitsVertically = true;
                    }
                }

                if (validWall && fitsHorizontally && fitsVertically)
                {
                    validBoundsPerWall.Add((i, opening.Wall, uMin, uMax, vMin, vMax));
                }

                ValidateOpeningConstruction(opening, prefix, issues);
            }

            // Check pairwise overlaps among openings on the same wall.
            for (int a = 0; a < validBoundsPerWall.Count; a++)
            {
                var first = validBoundsPerWall[a];
                for (int b = a + 1; b < validBoundsPerWall.Count; b++)
                {
                    var second = validBoundsPerWall[b];
                    if (first.wall != second.wall)
                    {
                        continue;
                    }

                    float overlapU = Mathf.Min(first.uMax, second.uMax) - Mathf.Max(first.uMin, second.uMin);
                    float overlapV = Mathf.Min(first.vMax, second.vMax) - Mathf.Max(first.vMin, second.vMin);
                    if (overlapU > BoundsEpsilon && overlapV > BoundsEpsilon)
                    {
                        issues.Add(new RoomValidationIssue(
                            RoomValidationSeverity.Error,
                            $"Openings[{second.index}]",
                            $"Opening on {second.wall} wall overlaps with Openings[{first.index}]."));
                    }
                }
            }
        }

        private static void ValidateOpeningConstruction(
            RoomOpening opening,
            string prefix,
            List<RoomValidationIssue> issues)
        {
            if (opening.FrameConfig != null && opening.FrameConfig.Enabled)
            {
                ValidatePositiveFinite(
                    opening.FrameConfig.FrameThickness,
                    $"{prefix}.FrameConfig.FrameThickness",
                    "Opening frame thickness",
                    issues);

                if (float.IsNaN(opening.FrameConfig.FrameDepthOffset) || float.IsInfinity(opening.FrameConfig.FrameDepthOffset))
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Error,
                        $"{prefix}.FrameConfig.FrameDepthOffset",
                        "Opening frame depth offset must be a finite number."));
                }

                if (opening.FrameConfig.FramePrefab == null)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        $"{prefix}.FrameConfig.FramePrefab",
                        $"Frame is enabled on {opening.Wall} {opening.OpeningType} but no Frame Prefab is assigned."));
                }
            }

            if (opening.TrimConfig != null && opening.TrimConfig.Enabled)
            {
                ValidatePositiveFinite(
                    opening.TrimConfig.TrimWidth,
                    $"{prefix}.TrimConfig.TrimWidth",
                    "Opening trim width",
                    issues);
                ValidatePositiveFinite(
                    opening.TrimConfig.TrimThickness,
                    $"{prefix}.TrimConfig.TrimThickness",
                    "Opening trim thickness",
                    issues);

                if (opening.TrimConfig.TrimPrefab == null)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        $"{prefix}.TrimConfig.TrimPrefab",
                        $"Trim is enabled on {opening.Wall} {opening.OpeningType} but no Trim Prefab is assigned."));
                }
            }

            if (opening.ThresholdConfig != null && opening.ThresholdConfig.Enabled)
            {
                if (opening.OpeningType != RoomOpeningType.Door)
                {
                    issues.Add(new RoomValidationIssue(
                        RoomValidationSeverity.Warning,
                        $"{prefix}.ThresholdConfig.Enabled",
                        $"Threshold is enabled on a Window ({opening.Wall}); thresholds only apply to Doors."));
                }
                else
                {
                    ValidatePositiveFinite(
                        opening.ThresholdConfig.ThresholdHeight,
                        $"{prefix}.ThresholdConfig.ThresholdHeight",
                        "Door threshold height",
                        issues);
                    ValidatePositiveFinite(
                        opening.ThresholdConfig.ThresholdDepth,
                        $"{prefix}.ThresholdConfig.ThresholdDepth",
                        "Door threshold depth",
                        issues);

                    if (opening.ThresholdConfig.ThresholdPrefab == null)
                    {
                        issues.Add(new RoomValidationIssue(
                            RoomValidationSeverity.Warning,
                            $"{prefix}.ThresholdConfig.ThresholdPrefab",
                            $"Threshold is enabled on {opening.Wall} Door but no Threshold Prefab is assigned."));
                    }
                }
            }
        }
    }
}
