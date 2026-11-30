using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Modular builder for Phase 6G wall surface finishes:
    /// Two-Tone segment splitting & transition trim, combined Wall Paneling meshes,
    /// UV tiling, and Wall Surface Feature Sections.
    /// </summary>
    public static class RoomWallSurfaceBuilder
    {
        private const float Epsilon = 0.001f;
        private const int MaxPanels = 200;

        public static void SplitSegmentsAtHeight(
            IReadOnlyList<WallSegmentRect> segments,
            float splitY,
            out List<WallSegmentRect> lower,
            out List<WallSegmentRect> upper)
        {
            lower = new List<WallSegmentRect>(segments.Count);
            upper = new List<WallSegmentRect>(segments.Count);

            for (int i = 0; i < segments.Count; i++)
            {
                WallSegmentRect s = segments[i];
                if (s.VMax <= splitY + Epsilon)
                {
                    lower.Add(s);
                }
                else if (s.VMin >= splitY - Epsilon)
                {
                    upper.Add(s);
                }
                else
                {
                    lower.Add(new WallSegmentRect(s.UMin, s.UMax, s.VMin, splitY));
                    upper.Add(new WallSegmentRect(s.UMin, s.UMax, splitY, s.VMax));
                }
            }
        }

        public static void ApplyUVTiling(Mesh mesh, Vector2 tiling)
        {
            if (mesh == null || (Mathf.Approximately(tiling.x, 1f) && Mathf.Approximately(tiling.y, 1f)))
            {
                return;
            }

            Vector2[] uvs = mesh.uv;
            for (int i = 0; i < uvs.Length; i++)
            {
                uvs[i] = new Vector2(uvs[i].x * tiling.x, uvs[i].y * tiling.y);
            }

            mesh.uv = uvs;
        }

        public static Mesh BuildWallPanelMesh(
            float innerSpan,
            float wallHeight,
            float wallThickness,
            RoomWallSide side,
            RoomWallSurfaceSettings settings,
            IReadOnlyList<RoomOpening> wallOpenings,
            string meshName)
        {
            var boxes = new List<(Vector3 size, Vector3 center)>();
            float pw = Mathf.Max(0.1f, settings.PanelWidth);
            float ph = Mathf.Max(0.1f, settings.PanelHeight);
            float gap = Mathf.Max(0.01f, settings.PanelSpacing);
            float depth = Mathf.Max(0.005f, settings.PanelDepth);

            if (settings.PanelStyle == RoomWallPanelStyle.Vertical)
            {
                pw = Mathf.Min(pw, 0.35f);
                ph = Mathf.Max(0.3f, wallHeight - settings.BaseHeight - 0.15f);
            }
            else if (settings.PanelStyle == RoomWallPanelStyle.Horizontal)
            {
                pw = Mathf.Max(0.5f, innerSpan - settings.StartOffset - settings.EndOffset);
                ph = Mathf.Min(ph, 0.35f);
            }

            float uStart = -innerSpan * 0.5f + Mathf.Max(0f, settings.StartOffset);
            float uEnd = innerSpan * 0.5f - Mathf.Max(0f, settings.EndOffset);
            float vStart = Mathf.Max(0f, settings.BaseHeight);
            float vEnd = Mathf.Max(vStart + 0.1f, wallHeight - 0.12f);

            float stepU = pw + gap;
            float stepV = ph + gap;

            bool runsAlongX = side == RoomWallSide.North || side == RoomWallSide.South;
            float innerOffset = (side == RoomWallSide.North || side == RoomWallSide.East)
                ? -(wallThickness * 0.5f + depth * 0.5f)
                : (wallThickness * 0.5f + depth * 0.5f);

            for (float v = vStart; v + ph <= vEnd + Epsilon; v += stepV)
            {
                for (float u = uStart; u + pw <= uEnd + Epsilon; u += stepU)
                {
                    if (boxes.Count >= MaxPanels) break;
                    if (OverlapsAnyOpening(u, u + pw, v, v + ph, wallOpenings)) continue;

                    float uCenter = u + pw * 0.5f;
                    float vCenter = v + ph * 0.5f;
                    Vector3 center = runsAlongX
                        ? new Vector3(uCenter, vCenter, innerOffset)
                        : new Vector3(innerOffset, vCenter, uCenter);
                    Vector3 size = runsAlongX
                        ? new Vector3(pw, ph, depth)
                        : new Vector3(depth, ph, pw);

                    boxes.Add((size, center));
                }

                if (boxes.Count >= MaxPanels) break;
            }

            return boxes.Count > 0 ? RoomCeilingDesignMeshBuilder.CombineBoxes(boxes, meshName) : null;
        }

        public static Mesh BuildTwoToneTrimMesh(
            float innerSpan,
            float wallThickness,
            RoomWallSide side,
            RoomWallSurfaceSettings settings,
            IReadOnlyList<RoomOpening> wallOpenings,
            string meshName)
        {
            float th = Mathf.Max(0.01f, settings.TrimHeight);
            float td = Mathf.Max(0.005f, settings.TrimDepth);
            float yCenter = settings.SplitHeight;
            float vMin = yCenter - th * 0.5f;
            float vMax = yCenter + th * 0.5f;

            bool runsAlongX = side == RoomWallSide.North || side == RoomWallSide.South;
            float innerOffset = (side == RoomWallSide.North || side == RoomWallSide.East)
                ? -(wallThickness * 0.5f + td * 0.5f)
                : (wallThickness * 0.5f + td * 0.5f);

            var boxes = new List<(Vector3 size, Vector3 center)>();
            float uStart = -innerSpan * 0.5f;
            float uEnd = innerSpan * 0.5f;

            // Simple 0.05m stepping or direct opening subtraction
            List<(float a, float b)> spans = SubtractOpenings(uStart, uEnd, vMin, vMax, wallOpenings);
            for (int i = 0; i < spans.Count; i++)
            {
                float len = spans[i].b - spans[i].a;
                if (len <= Epsilon) continue;
                float uCenter = (spans[i].a + spans[i].b) * 0.5f;
                Vector3 center = runsAlongX
                    ? new Vector3(uCenter, yCenter, innerOffset)
                    : new Vector3(innerOffset, yCenter, uCenter);
                Vector3 size = runsAlongX
                    ? new Vector3(len, th, td)
                    : new Vector3(td, th, len);
                boxes.Add((size, center));
            }

            return boxes.Count > 0 ? RoomCeilingDesignMeshBuilder.CombineBoxes(boxes, meshName) : null;
        }

        private static bool OverlapsAnyOpening(
            float uMin,
            float uMax,
            float vMin,
            float vMax,
            IReadOnlyList<RoomOpening> openings)
        {
            if (openings == null) return false;
            for (int i = 0; i < openings.Count; i++)
            {
                RoomOpening op = openings[i];
                if (op == null) continue;
                float oUMin = op.HorizontalOffset - op.Width * 0.5f;
                float oUMax = op.HorizontalOffset + op.Width * 0.5f;
                float oVMin = op.VerticalOffset;
                float oVMax = op.VerticalOffset + op.Height;

                if (uMax > oUMin + Epsilon && uMin < oUMax - Epsilon &&
                    vMax > oVMin + Epsilon && vMin < oVMax - Epsilon)
                {
                    return true;
                }
            }

            return false;
        }

        private static List<(float a, float b)> SubtractOpenings(
            float minU,
            float maxU,
            float vMin,
            float vMax,
            IReadOnlyList<RoomOpening> openings)
        {
            var list = new List<(float a, float b)> { (minU, maxU) };
            if (openings == null) return list;

            for (int i = 0; i < openings.Count; i++)
            {
                RoomOpening op = openings[i];
                if (op == null) continue;
                if (op.VerticalOffset + op.Height <= vMin + Epsilon || op.VerticalOffset >= vMax - Epsilon) continue;

                float cutA = op.HorizontalOffset - op.Width * 0.5f;
                float cutB = op.HorizontalOffset + op.Width * 0.5f;
                var next = new List<(float a, float b)>(list.Count + 1);
                for (int k = 0; k < list.Count; k++)
                {
                    var cur = list[k];
                    if (cutB <= cur.a + Epsilon || cutA >= cur.b - Epsilon)
                    {
                        next.Add(cur);
                        continue;
                    }

                    if (cutA > cur.a + Epsilon) next.Add((cur.a, Mathf.Min(cutA, cur.b)));
                    if (cutB < cur.b - Epsilon) next.Add((Mathf.Max(cutB, cur.a), cur.b));
                }

                list = next;
            }

            return list;
        }
    }
}
