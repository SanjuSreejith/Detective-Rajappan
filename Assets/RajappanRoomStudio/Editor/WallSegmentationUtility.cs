using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Axis-aligned 2D rectangle on a wall plane (U = horizontal along wall, V = vertical from floor Y = 0).
    /// </summary>
    public readonly struct WallSegmentRect
    {
        public float UMin { get; }
        public float UMax { get; }
        public float VMin { get; }
        public float VMax { get; }

        public float Width => UMax - UMin;
        public float Height => VMax - VMin;
        public float UCenter => (UMin + UMax) * 0.5f;

        public WallSegmentRect(float uMin, float uMax, float vMin, float vMax)
        {
            UMin = uMin;
            UMax = uMax;
            VMin = vMin;
            VMax = vMax;
        }
    }

    /// <summary>
    /// Partitions a rectangular wall face into non-overlapping solid <see cref="WallSegmentRect"/> cells
    /// around rectangular <see cref="RoomOpening"/>s using 2D interval grid decomposition and vertical coalescing.
    /// </summary>
    public static class WallSegmentationUtility
    {
        private const float Epsilon = 0.0001f;

        public static List<WallSegmentRect> ComputeSegments(
            float wallMinU,
            float wallMaxU,
            float wallHeight,
            IReadOnlyList<RoomOpening> wallOpenings)
        {
            var segments = new List<WallSegmentRect>();
            if (wallMaxU - wallMinU <= Epsilon || wallHeight <= Epsilon)
            {
                return segments;
            }

            if (wallOpenings == null || wallOpenings.Count == 0)
            {
                segments.Add(new WallSegmentRect(wallMinU, wallMaxU, 0f, wallHeight));
                return segments;
            }

            var uCoords = new List<float> { wallMinU, wallMaxU };
            var vCoords = new List<float> { 0f, wallHeight };
            var openingRects = new List<WallSegmentRect>(wallOpenings.Count);

            for (int i = 0; i < wallOpenings.Count; i++)
            {
                RoomOpening opening = wallOpenings[i];
                if (opening == null || opening.Width <= Epsilon || opening.Height <= Epsilon)
                {
                    continue;
                }

                float oUMin = Mathf.Clamp(opening.HorizontalOffset - opening.Width * 0.5f, wallMinU, wallMaxU);
                float oUMax = Mathf.Clamp(opening.HorizontalOffset + opening.Width * 0.5f, wallMinU, wallMaxU);
                float oVMin = Mathf.Clamp(opening.VerticalOffset, 0f, wallHeight);
                float oVMax = Mathf.Clamp(opening.VerticalOffset + opening.Height, 0f, wallHeight);

                if (oUMax - oUMin <= Epsilon || oVMax - oVMin <= Epsilon)
                {
                    continue;
                }

                openingRects.Add(new WallSegmentRect(oUMin, oUMax, oVMin, oVMax));
                uCoords.Add(oUMin);
                uCoords.Add(oUMax);
                vCoords.Add(oVMin);
                vCoords.Add(oVMax);
            }

            if (openingRects.Count == 0)
            {
                segments.Add(new WallSegmentRect(wallMinU, wallMaxU, 0f, wallHeight));
                return segments;
            }

            SortAndDeduplicate(uCoords);
            SortAndDeduplicate(vCoords);

            for (int ui = 0; ui < uCoords.Count - 1; ui++)
            {
                float uA = uCoords[ui];
                float uB = uCoords[ui + 1];
                if (uB - uA <= Epsilon)
                {
                    continue;
                }

                float uMid = (uA + uB) * 0.5f;
                bool hasOpenRun = false;
                float runStartV = 0f;
                float runEndV = 0f;

                for (int vi = 0; vi < vCoords.Count - 1; vi++)
                {
                    float vA = vCoords[vi];
                    float vB = vCoords[vi + 1];
                    if (vB - vA <= Epsilon)
                    {
                        continue;
                    }

                    float vMid = (vA + vB) * 0.5f;
                    bool occupiedByOpening = IsPointInsideAnyOpening(uMid, vMid, openingRects);

                    if (!occupiedByOpening)
                    {
                        if (!hasOpenRun)
                        {
                            hasOpenRun = true;
                            runStartV = vA;
                            runEndV = vB;
                        }
                        else
                        {
                            runEndV = vB;
                        }
                    }
                    else if (hasOpenRun)
                    {
                        segments.Add(new WallSegmentRect(uA, uB, runStartV, runEndV));
                        hasOpenRun = false;
                    }
                }

                if (hasOpenRun)
                {
                    segments.Add(new WallSegmentRect(uA, uB, runStartV, runEndV));
                }
            }

            return segments;
        }

        private static bool IsPointInsideAnyOpening(float u, float v, List<WallSegmentRect> openings)
        {
            for (int i = 0; i < openings.Count; i++)
            {
                WallSegmentRect o = openings[i];
                if (u > o.UMin && u < o.UMax && v > o.VMin && v < o.VMax)
                {
                    return true;
                }
            }

            return false;
        }

        private static void SortAndDeduplicate(List<float> values)
        {
            values.Sort();
            for (int i = values.Count - 1; i > 0; i--)
            {
                if (Mathf.Abs(values[i] - values[i - 1]) <= Epsilon)
                {
                    values.RemoveAt(i);
                }
            }
        }
    }
}
