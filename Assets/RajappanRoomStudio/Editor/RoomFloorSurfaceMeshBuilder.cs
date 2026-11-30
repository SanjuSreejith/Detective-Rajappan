using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Builds a single dual-submesh floor surface Mesh (Submesh 0 = Grout/Base slab, Submesh 1 = Clipped Tile quads)
    /// supporting Grid, OffsetBrick, and Diagonal patterns with arbitrary rotation and Sutherland-Hodgman clipping.
    /// </summary>
    public static class RoomFloorSurfaceMeshBuilder
    {
        public const int MaxTileCount = 2500;

        public static Mesh BuildSurfaceMesh(
            float width,
            float length,
            float slabThickness,
            RoomFloorSurfaceSettings settings,
            string meshName,
            out int generatedTileCount,
            out bool hitTileCap)
        {
            generatedTileCount = 0;
            hitTileCap = false;

            if (settings == null || settings.SurfaceMode == RoomFloorSurfaceMode.Standard)
            {
                return RoomFloorMeshBuilder.BuildFloorMesh(width, length, slabThickness, meshName);
            }

            float safeW = Mathf.Max(0.1f, width);
            float safeL = Mathf.Max(0.1f, length);
            float safeSlab = Mathf.Max(0.002f, slabThickness);

            // Base slab (Submesh 0)
            Mesh baseSlab = RoomFloorMeshBuilder.BuildFloorMesh(safeW, safeL, safeSlab, meshName);
            var vertices = new List<Vector3>(baseSlab.vertices);
            var normals = new List<Vector3>(baseSlab.normals);
            var uvs = new List<Vector2>(baseSlab.uv);
            int[] baseTris = baseSlab.triangles;
            Object.DestroyImmediate(baseSlab);

            var tileTris = new List<int>();

            float tileW = Mathf.Max(0.05f, settings.TileWidth);
            float tileL = Mathf.Max(0.05f, settings.TileLength);
            float grout = Mathf.Clamp(settings.GroutWidth, 0f, Mathf.Min(tileW, tileL) * 0.45f);
            float stepX = tileW + grout;
            float stepZ = tileL + grout;
            float tileRaise = Mathf.Clamp(settings.TileThickness, 0.001f, 0.02f);

            float angleDeg = settings.PatternRotationDegrees +
                             (settings.PatternType == RoomFloorPatternType.Diagonal ? 45f : 0f);
            float rad = angleDeg * Mathf.Deg2Rad;
            float cosA = Mathf.Cos(rad);
            float sinA = Mathf.Sin(rad);

            float halfW = safeW * 0.5f;
            float halfL = safeL * 0.5f;
            float diagRadius = Mathf.Sqrt(halfW * halfW + halfL * halfL) + Mathf.Max(stepX, stepZ);

            int minIx = Mathf.FloorToInt(-diagRadius / stepX);
            int maxIx = Mathf.CeilToInt(diagRadius / stepX);
            int minIz = Mathf.FloorToInt(-diagRadius / stepZ);
            int maxIz = Mathf.CeilToInt(diagRadius / stepZ);

            bool offsetRows = settings.PatternType == RoomFloorPatternType.OffsetBrick;
            var poly = new List<Vector2>(8);

            for (int iz = minIz; iz <= maxIz; iz++)
            {
                float rowShift = (offsetRows && (iz & 1) != 0) ? stepX * 0.5f : 0f;
                for (int ix = minIx; ix <= maxIx; ix++)
                {
                    if (generatedTileCount >= MaxTileCount)
                    {
                        hitTileCap = true;
                        break;
                    }

                    float cx = ix * stepX + rowShift;
                    float cz = iz * stepZ;
                    float hx = tileW * 0.5f;
                    float hz = tileL * 0.5f;

                    poly.Clear();
                    poly.Add(Rotate2D(cx - hx, cz - hz, cosA, sinA));
                    poly.Add(Rotate2D(cx + hx, cz - hz, cosA, sinA));
                    poly.Add(Rotate2D(cx + hx, cz + hz, cosA, sinA));
                    poly.Add(Rotate2D(cx - hx, cz + hz, cosA, sinA));

                    ClipPolygonToRect(poly, -halfW, halfW, -halfL, halfL);
                    if (poly.Count < 3)
                    {
                        continue;
                    }

                    int startVert = vertices.Count;
                    for (int v = 0; v < poly.Count; v++)
                    {
                        Vector2 p = poly[v];
                        vertices.Add(new Vector3(p.x, tileRaise, p.y));
                        normals.Add(Vector3.up);
                        uvs.Add(new Vector2(p.x + halfW, p.y + halfL));
                    }

                    for (int t = 1; t < poly.Count - 1; t++)
                    {
                        // Clockwise winding when viewed from +Y
                        tileTris.Add(startVert);
                        tileTris.Add(startVert + t + 1);
                        tileTris.Add(startVert + t);
                    }

                    generatedTileCount++;
                }

                if (hitTileCap) break;
            }

            var mesh = new Mesh { name = string.IsNullOrWhiteSpace(meshName) ? "RRS_FloorSurface" : meshName };
            mesh.subMeshCount = 2;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(baseTris, 0);
            mesh.SetTriangles(tileTris, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector2 Rotate2D(float x, float z, float cosA, float sinA)
        {
            return new Vector2(x * cosA - z * sinA, x * sinA + z * cosA);
        }

        private static void ClipPolygonToRect(List<Vector2> poly, float minX, float maxX, float minZ, float maxZ)
        {
            ClipEdge(poly, p => p.x >= minX, (a, b) => IntersectX(a, b, minX));
            ClipEdge(poly, p => p.x <= maxX, (a, b) => IntersectX(a, b, maxX));
            ClipEdge(poly, p => p.y >= minZ, (a, b) => IntersectY(a, b, minZ));
            ClipEdge(poly, p => p.y <= maxZ, (a, b) => IntersectY(a, b, maxZ));
        }

        private static void ClipEdge(
            List<Vector2> poly,
            System.Func<Vector2, bool> isInside,
            System.Func<Vector2, Vector2, Vector2> intersect)
        {
            if (poly.Count == 0) return;
            var output = new List<Vector2>(poly.Count + 2);
            Vector2 prev = poly[poly.Count - 1];
            bool prevIn = isInside(prev);

            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 cur = poly[i];
                bool curIn = isInside(cur);

                if (curIn)
                {
                    if (!prevIn) output.Add(intersect(prev, cur));
                    output.Add(cur);
                }
                else if (prevIn)
                {
                    output.Add(intersect(prev, cur));
                }

                prev = cur;
                prevIn = curIn;
            }

            poly.Clear();
            poly.AddRange(output);
        }

        private static Vector2 IntersectX(Vector2 a, Vector2 b, float x)
        {
            float dx = b.x - a.x;
            float t = Mathf.Abs(dx) > 1e-6f ? (x - a.x) / dx : 0f;
            return new Vector2(x, a.y + t * (b.y - a.y));
        }

        private static Vector2 IntersectY(Vector2 a, Vector2 b, float y)
        {
            float dy = b.y - a.y;
            float t = Mathf.Abs(dy) > 1e-6f ? (y - a.y) / dy : 0f;
            return new Vector2(a.x + t * (b.x - a.x), y);
        }
    }
}
