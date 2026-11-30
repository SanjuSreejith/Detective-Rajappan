using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    public enum RRSMeshCutAxisMode
    {
        Auto = 0,
        WallAlongX_CutThroughZ = 1,
        WallAlongZ_CutThroughX = 2
    }

    public enum RRSMeshCutOpeningKind
    {
        Window = 0,
        Door = 1,
        Custom = 2
    }

    [Serializable]
    public sealed class RRSMeshCutSpec
    {
        public RRSMeshCutOpeningKind OpeningKind = RRSMeshCutOpeningKind.Window;
        public RRSMeshCutAxisMode AxisMode = RRSMeshCutAxisMode.Auto;
        public float Width = 1.2f;
        public float Height = 1.1f;
        public float HorizontalOffset = 0f;
        public float VerticalOffset = 0.9f;
        public float CutDepth = 0f; // <= 0 means full through-wall cut
    }

    public readonly struct RRSMeshCutResult
    {
        public bool Success { get; }
        public Mesh ResultingMesh { get; }
        public string Message { get; }
        public int TriangleCount { get; }

        public RRSMeshCutResult(bool success, Mesh resultingMesh, string message, int triangleCount)
        {
            Success = success;
            ResultingMesh = resultingMesh;
            Message = message;
            TriangleCount = triangleCount;
        }
    }

    /// <summary>
    /// Phase 10A: Non-destructive rectangular mesh cutting utility.
    /// Clips existing triangles around a rectangular opening and generates interior reveal faces
    /// (jambs, sill, header) while preserving normals, UVs, and submeshes.
    /// </summary>
    public static class RRSMeshCuttingUtility
    {
        private const float Eps = 1e-4f;
        private static readonly Dictionary<int, Mesh> OriginalMeshes = new Dictionary<int, Mesh>();

        private struct Vert
        {
            public Vector3 Pos;
            public Vector3 Normal;
            public Vector2 UV;

            public static Vert Lerp(Vert a, Vert b, float t)
            {
                return new Vert
                {
                    Pos = Vector3.Lerp(a.Pos, b.Pos, t),
                    Normal = Vector3.Slerp(a.Normal, b.Normal, t).normalized,
                    UV = Vector2.Lerp(a.UV, b.UV, t)
                };
            }
        }

        public static bool HasBackup(MeshFilter filter)
        {
            return filter != null && OriginalMeshes.ContainsKey(filter.GetInstanceID());
        }

        public static bool IsSupportedMeshFilter(MeshFilter filter, out string reason)
        {
            if (filter == null)
            {
                reason = "No MeshFilter selected.";
                return false;
            }

            if (IsInsideManualContainer(filter.transform))
            {
                reason = "Objects inside _Manual_* containers are protected from architectural mesh cutting.";
                return false;
            }

            Mesh mesh = filter.sharedMesh;
            if (mesh == null)
            {
                reason = "Selected MeshFilter has no Mesh assigned.";
                return false;
            }

            if (!mesh.isReadable)
            {
                reason = $"Mesh '{mesh.name}' is not CPU-readable. Enable Read/Write in import settings.";
                return false;
            }

            if (mesh.vertexCount < 4 || mesh.triangles.Length < 6)
            {
                reason = "Mesh has too few vertices/triangles to cut.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        public static void ResolveWallAxes(
            Bounds localBounds,
            RRSMeshCutAxisMode mode,
            out Vector3 uAxis,
            out Vector3 vAxis,
            out Vector3 dAxis)
        {
            bool alongX = mode == RRSMeshCutAxisMode.WallAlongX_CutThroughZ ||
                          (mode == RRSMeshCutAxisMode.Auto && localBounds.size.x >= localBounds.size.z);

            if (alongX)
            {
                uAxis = Vector3.right;
                vAxis = Vector3.up;
                dAxis = Vector3.forward;
            }
            else
            {
                uAxis = Vector3.forward;
                vAxis = Vector3.up;
                dAxis = Vector3.right;
            }
        }

        public static bool RestoreOriginalMesh(MeshFilter filter)
        {
            if (filter == null) return false;
            int id = filter.GetInstanceID();
            if (!OriginalMeshes.TryGetValue(id, out Mesh original) || original == null)
            {
                return false;
            }

            Undo.RecordObject(filter, "Restore Original Wall Mesh");
            filter.sharedMesh = original;
            SyncMeshCollider(filter.gameObject, original);
            EditorUtility.SetDirty(filter);
            return true;
        }

        public static RRSMeshCutResult CutRectangularOpening(MeshFilter filter, RRSMeshCutSpec spec)
        {
            if (!IsSupportedMeshFilter(filter, out string reason))
            {
                return new RRSMeshCutResult(false, null, reason, 0);
            }

            if (spec == null || spec.Width <= 0.05f || spec.Height <= 0.05f)
            {
                return new RRSMeshCutResult(false, null, "Opening width and height must be greater than 0.05m.", 0);
            }

            Mesh sourceMesh = filter.sharedMesh;
            int id = filter.GetInstanceID();
            if (!OriginalMeshes.ContainsKey(id))
            {
                OriginalMeshes[id] = sourceMesh;
            }

            Mesh cutMesh = BuildCutMesh(sourceMesh, spec, out string buildError);
            if (cutMesh == null)
            {
                return new RRSMeshCutResult(false, null, buildError, 0);
            }

            Undo.RegisterCreatedObjectUndo(cutMesh, "Create Cut Wall Mesh");
            Undo.RecordObject(filter, "Cut Opening In Wall Mesh");
            filter.sharedMesh = cutMesh;
            SyncMeshCollider(filter.gameObject, cutMesh);
            EditorUtility.SetDirty(filter);

            return new RRSMeshCutResult(
                true,
                cutMesh,
                $"Cut {spec.OpeningKind} opening ({spec.Width:0.##}m × {spec.Height:0.##}m) into '{filter.name}'.",
                cutMesh.triangles.Length / 3);
        }

        public static Mesh BuildCutMesh(Mesh sourceMesh, RRSMeshCutSpec spec, out string error)
        {
            error = string.Empty;
            Bounds bounds = sourceMesh.bounds;
            ResolveWallAxes(bounds, spec.AxisMode, out Vector3 uAxis, out Vector3 vAxis, out Vector3 dAxis);

            float wallCenterU = Vector3.Dot(bounds.center, uAxis);
            float wallMinV = Vector3.Dot(bounds.min, vAxis);
            float wallMinD = Vector3.Dot(bounds.min, dAxis);
            float wallMaxD = Vector3.Dot(bounds.max, dAxis);

            float uMin = wallCenterU + spec.HorizontalOffset - spec.Width * 0.5f;
            float uMax = wallCenterU + spec.HorizontalOffset + spec.Width * 0.5f;
            float vMin = wallMinV + Mathf.Max(0f, spec.VerticalOffset);
            float vMax = vMin + spec.Height;

            if (spec.OpeningKind == RRSMeshCutOpeningKind.Door && spec.VerticalOffset <= 0.001f)
            {
                vMin = wallMinV;
                vMax = wallMinV + spec.Height;
            }

            float wallMinU = Vector3.Dot(bounds.min, uAxis);
            float wallMaxU = Vector3.Dot(bounds.max, uAxis);
            float wallMaxV = Vector3.Dot(bounds.max, vAxis);

            if (uMax <= wallMinU + Eps || uMin >= wallMaxU - Eps || vMax <= wallMinV + Eps || vMin >= wallMaxV - Eps)
            {
                error = "Cut rectangle lies completely outside the mesh bounds.";
                return null;
            }

            float cutDMin = wallMinD - Eps;
            float cutDMax = wallMaxD + Eps;
            if (spec.CutDepth > 0.01f && spec.CutDepth < (wallMaxD - wallMinD))
            {
                cutDMin = wallMaxD - spec.CutDepth;
                cutDMax = wallMaxD + Eps;
            }

            Vector3[] srcVerts = sourceMesh.vertices;
            Vector3[] srcNorms = sourceMesh.normals;
            Vector2[] srcUVs = sourceMesh.uv;
            bool hasNorms = srcNorms != null && srcNorms.Length == srcVerts.Length;
            bool hasUVs = srcUVs != null && srcUVs.Length == srcVerts.Length;

            int subMeshCount = Mathf.Max(1, sourceMesh.subMeshCount);
            var outVerts = new List<Vector3>();
            var outNorms = new List<Vector3>();
            var outUVs = new List<Vector2>();
            var outSubTris = new List<int>[subMeshCount];
            for (int s = 0; s < subMeshCount; s++)
            {
                outSubTris[s] = new List<int>();
            }

            var poly = new List<Vert>(8);
            var temp = new List<Vert>(8);

            for (int s = 0; s < subMeshCount; s++)
            {
                int[] tris = sourceMesh.GetTriangles(s);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vert a = MakeVert(tris[i], srcVerts, srcNorms, srcUVs, hasNorms, hasUVs);
                    Vert b = MakeVert(tris[i + 1], srcVerts, srcNorms, srcUVs, hasNorms, hasUVs);
                    Vert c = MakeVert(tris[i + 2], srcVerts, srcNorms, srcUVs, hasNorms, hasUVs);

                    // Depth check: if triangle lies completely outside partial cut depth, keep intact.
                    float da = Vector3.Dot(a.Pos, dAxis);
                    float db = Vector3.Dot(b.Pos, dAxis);
                    float dc = Vector3.Dot(c.Pos, dAxis);
                    if (Mathf.Max(da, Mathf.Max(db, dc)) < cutDMin - Eps ||
                        Mathf.Min(da, Mathf.Min(db, dc)) > cutDMax + Eps)
                    {
                        EmitTriangle(a, b, c, outVerts, outNorms, outUVs, outSubTris[s]);
                        continue;
                    }

                    // 4-strip exact partition of the plane outside [uMin, uMax] x [vMin, vMax]
                    // Strip 1: u <= uMin
                    EmitClippedStrip(a, b, c, uAxis, vAxis, float.NegativeInfinity, uMin, float.NegativeInfinity, float.PositiveInfinity, poly, temp, outVerts, outNorms, outUVs, outSubTris[s]);
                    // Strip 2: u >= uMax
                    EmitClippedStrip(a, b, c, uAxis, vAxis, uMax, float.PositiveInfinity, float.NegativeInfinity, float.PositiveInfinity, poly, temp, outVerts, outNorms, outUVs, outSubTris[s]);
                    // Strip 3: u in [uMin, uMax], v <= vMin
                    EmitClippedStrip(a, b, c, uAxis, vAxis, uMin, uMax, float.NegativeInfinity, vMin, poly, temp, outVerts, outNorms, outUVs, outSubTris[s]);
                    // Strip 4: u in [uMin, uMax], v >= vMax
                    EmitClippedStrip(a, b, c, uAxis, vAxis, uMin, uMax, vMax, float.PositiveInfinity, poly, temp, outVerts, outNorms, outUVs, outSubTris[s]);
                }
            }

            // Generate interior reveal faces (Left jamb, Right jamb, Bottom sill, Top header)
            float clampedUMin = Mathf.Max(uMin, wallMinU);
            float clampedUMax = Mathf.Min(uMax, wallMaxU);
            float clampedVMin = Mathf.Max(vMin, wallMinV);
            float clampedVMax = Mathf.Min(vMax, wallMaxV);
            float revealDMin = Mathf.Max(cutDMin, wallMinD);
            float revealDMax = Mathf.Min(cutDMax, wallMaxD);

            if (clampedUMax > clampedUMin + Eps && clampedVMax > clampedVMin + Eps && revealDMax > revealDMin + Eps)
            {
                List<int> revealTris = outSubTris[0];
                // Left jamb (normal +uAxis, facing into opening)
                if (uMin > wallMinU + Eps)
                {
                    EmitRevealQuad(
                        PointFromUVD(clampedUMin, clampedVMin, revealDMin, uAxis, vAxis, dAxis),
                        PointFromUVD(clampedUMin, clampedVMax, revealDMin, uAxis, vAxis, dAxis),
                        PointFromUVD(clampedUMin, clampedVMax, revealDMax, uAxis, vAxis, dAxis),
                        PointFromUVD(clampedUMin, clampedVMin, revealDMax, uAxis, vAxis, dAxis),
                        uAxis, revealDMax - revealDMin, clampedVMax - clampedVMin,
                        outVerts, outNorms, outUVs, revealTris);
                }

                // Right jamb (normal -uAxis)
                if (uMax < wallMaxU - Eps)
                {
                    EmitRevealQuad(
                        PointFromUVD(clampedUMax, clampedVMin, revealDMax, uAxis, vAxis, dAxis),
                        PointFromUVD(clampedUMax, clampedVMax, revealDMax, uAxis, vAxis, dAxis),
                        PointFromUVD(clampedUMax, clampedVMax, revealDMin, uAxis, vAxis, dAxis),
                        PointFromUVD(clampedUMax, clampedVMin, revealDMin, uAxis, vAxis, dAxis),
                        -uAxis, revealDMax - revealDMin, clampedVMax - clampedVMin,
                        outVerts, outNorms, outUVs, revealTris);
                }

                // Bottom sill (normal +vAxis)
                if (vMin > wallMinV + Eps)
                {
                    EmitRevealQuad(
                        PointFromUVD(clampedUMin, clampedVMin, revealDMax, uAxis, vAxis, dAxis),
                        PointFromUVD(clampedUMax, clampedVMin, revealDMax, uAxis, vAxis, dAxis),
                        PointFromUVD(clampedUMax, clampedVMin, revealDMin, uAxis, vAxis, dAxis),
                        PointFromUVD(clampedUMin, clampedVMin, revealDMin, uAxis, vAxis, dAxis),
                        vAxis, clampedUMax - clampedUMin, revealDMax - revealDMin,
                        outVerts, outNorms, outUVs, revealTris);
                }

                // Top header (normal -vAxis)
                if (vMax < wallMaxV - Eps)
                {
                    EmitRevealQuad(
                        PointFromUVD(clampedUMin, clampedVMax, revealDMin, uAxis, vAxis, dAxis),
                        PointFromUVD(clampedUMax, clampedVMax, revealDMin, uAxis, vAxis, dAxis),
                        PointFromUVD(clampedUMax, clampedVMax, revealDMax, uAxis, vAxis, dAxis),
                        PointFromUVD(clampedUMin, clampedVMax, revealDMax, uAxis, vAxis, dAxis),
                        -vAxis, clampedUMax - clampedUMin, revealDMax - revealDMin,
                        outVerts, outNorms, outUVs, revealTris);
                }
            }

            var result = new Mesh
            {
                name = $"{sourceMesh.name}_Cut"
            };
            if (outVerts.Count > 65535)
            {
                result.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }
            result.SetVertices(outVerts);
            result.SetNormals(outNorms);
            result.SetUVs(0, outUVs);
            result.subMeshCount = subMeshCount;
            for (int s = 0; s < subMeshCount; s++)
            {
                result.SetTriangles(outSubTris[s], s);
            }
            result.RecalculateBounds();
            result.RecalculateTangents();
            return result;
        }

        private static Vert MakeVert(int idx, Vector3[] verts, Vector3[] norms, Vector2[] uvs, bool hasNorms, bool hasUVs)
        {
            return new Vert
            {
                Pos = verts[idx],
                Normal = hasNorms ? norms[idx] : Vector3.up,
                UV = hasUVs ? uvs[idx] : Vector2.zero
            };
        }

        private static void EmitClippedStrip(
            Vert a, Vert b, Vert c,
            Vector3 uAxis, Vector3 vAxis,
            float uMin, float uMax, float vMin, float vMax,
            List<Vert> poly, List<Vert> temp,
            List<Vector3> outVerts, List<Vector3> outNorms, List<Vector2> outUVs, List<int> outTris)
        {
            poly.Clear();
            poly.Add(a);
            poly.Add(b);
            poly.Add(c);

            if (!float.IsNegativeInfinity(uMin)) ClipAgainstHalfPlane(poly, temp, uAxis, uMin, keepGreater: true);
            if (poly.Count < 3) return;
            if (!float.IsPositiveInfinity(uMax)) ClipAgainstHalfPlane(poly, temp, uAxis, uMax, keepGreater: false);
            if (poly.Count < 3) return;
            if (!float.IsNegativeInfinity(vMin)) ClipAgainstHalfPlane(poly, temp, vAxis, vMin, keepGreater: true);
            if (poly.Count < 3) return;
            if (!float.IsPositiveInfinity(vMax)) ClipAgainstHalfPlane(poly, temp, vAxis, vMax, keepGreater: false);
            if (poly.Count < 3) return;

            for (int i = 1; i < poly.Count - 1; i++)
            {
                EmitTriangle(poly[0], poly[i], poly[i + 1], outVerts, outNorms, outUVs, outTris);
            }
        }

        private static void ClipAgainstHalfPlane(List<Vert> poly, List<Vert> temp, Vector3 axis, float limit, bool keepGreater)
        {
            temp.Clear();
            int count = poly.Count;
            if (count == 0) return;

            for (int i = 0; i < count; i++)
            {
                Vert curr = poly[i];
                Vert prev = poly[(i + count - 1) % count];

                float dc = Vector3.Dot(curr.Pos, axis) - limit;
                float dp = Vector3.Dot(prev.Pos, axis) - limit;
                bool currIn = keepGreater ? dc >= -Eps : dc <= Eps;
                bool prevIn = keepGreater ? dp >= -Eps : dp <= Eps;

                if (currIn != prevIn)
                {
                    float denom = dp - dc;
                    float t = Mathf.Abs(denom) > 1e-7f ? dp / denom : 0f;
                    temp.Add(Vert.Lerp(prev, curr, Mathf.Clamp01(t)));
                }

                if (currIn)
                {
                    temp.Add(curr);
                }
            }

            poly.Clear();
            poly.AddRange(temp);
        }

        private static void EmitTriangle(
            Vert a, Vert b, Vert c,
            List<Vector3> outVerts, List<Vector3> outNorms, List<Vector2> outUVs, List<int> outTris)
        {
            Vector3 cross = Vector3.Cross(b.Pos - a.Pos, c.Pos - a.Pos);
            if (cross.sqrMagnitude <= 1e-10f) return;

            int baseIdx = outVerts.Count;
            outVerts.Add(a.Pos); outNorms.Add(a.Normal); outUVs.Add(a.UV);
            outVerts.Add(b.Pos); outNorms.Add(b.Normal); outUVs.Add(b.UV);
            outVerts.Add(c.Pos); outNorms.Add(c.Normal); outUVs.Add(c.UV);
            outTris.Add(baseIdx);
            outTris.Add(baseIdx + 1);
            outTris.Add(baseIdx + 2);
        }

        private static void EmitRevealQuad(
            Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector3 normal, float uSize, float vSize,
            List<Vector3> outVerts, List<Vector3> outNorms, List<Vector2> outUVs, List<int> outTris)
        {
            int baseIdx = outVerts.Count;
            outVerts.Add(p0); outNorms.Add(normal); outUVs.Add(new Vector2(0f, 0f));
            outVerts.Add(p1); outNorms.Add(normal); outUVs.Add(new Vector2(0f, vSize));
            outVerts.Add(p2); outNorms.Add(normal); outUVs.Add(new Vector2(uSize, vSize));
            outVerts.Add(p3); outNorms.Add(normal); outUVs.Add(new Vector2(uSize, 0f));

            outTris.Add(baseIdx); outTris.Add(baseIdx + 1); outTris.Add(baseIdx + 2);
            outTris.Add(baseIdx); outTris.Add(baseIdx + 2); outTris.Add(baseIdx + 3);
        }

        private static Vector3 PointFromUVD(float u, float v, float d, Vector3 uAxis, Vector3 vAxis, Vector3 dAxis)
        {
            return uAxis * u + vAxis * v + dAxis * d;
        }

        private static void SyncMeshCollider(GameObject go, Mesh mesh)
        {
            if (go != null && go.TryGetComponent<MeshCollider>(out MeshCollider mc))
            {
                Undo.RecordObject(mc, "Sync MeshCollider");
                mc.sharedMesh = mesh;
            }
        }

        public static bool IsInsideManualContainer(Transform t)
        {
            while (t != null)
            {
                if (t.name == RRSRoomRoot.ManualFurnitureName ||
                    t.name == RRSRoomRoot.ManualPropsName ||
                    t.name == RRSRoomRoot.ManualCluesName ||
                    t.name == RRSRoomRoot.ManualLightingName ||
                    t.name == RRSRoomRoot.PlacedFurnitureName)
                {
                    return true;
                }
                t = t.parent;
            }
            return false;
        }
    }
}
