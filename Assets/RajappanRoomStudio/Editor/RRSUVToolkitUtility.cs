using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    public enum RRSUVMode
    {
        SegmentUV = 0,
        ContinuousWallUV = 1
    }

    [Serializable]
    public sealed class RRSUVTransformConfig
    {
        public Vector2 Scale = Vector2.one;
        public Vector2 Offset = Vector2.zero;
        public float RotationDegrees = 0f;
        public float TextureDensity = 1f;
    }

    public sealed class RRSUVDiagnosticIssue
    {
        public GameObject TargetObject { get; }
        public string Message { get; }

        public RRSUVDiagnosticIssue(GameObject targetObject, string message)
        {
            TargetObject = targetObject;
            Message = message ?? string.Empty;
        }
    }

    public sealed class RRSUVDiagnosticReport
    {
        public int InspectedMeshCount { get; set; }
        public List<RRSUVDiagnosticIssue> Issues { get; } = new List<RRSUVDiagnosticIssue>();
    }

    /// <summary>
    /// Phase 10C: Optional UV transformation, continuous wall UV projection, and UV diagnostics.
    /// </summary>
    public static class RRSUVToolkitUtility
    {
        private static readonly Dictionary<int, Mesh> OriginalUVMeshes = new Dictionary<int, Mesh>();

        public static bool HasUVBackup(MeshFilter filter)
        {
            return filter != null && OriginalUVMeshes.ContainsKey(filter.GetInstanceID());
        }

        public static bool RestoreOriginalUVs(MeshFilter filter)
        {
            if (filter == null) return false;
            int id = filter.GetInstanceID();
            if (!OriginalUVMeshes.TryGetValue(id, out Mesh original) || original == null)
            {
                return false;
            }

            Undo.RecordObject(filter, "Restore Original UVs");
            filter.sharedMesh = original;
            EditorUtility.SetDirty(filter);
            return true;
        }

        public static bool ApplyUVTransform(MeshFilter filter, RRSUVTransformConfig config)
        {
            if (filter == null || filter.sharedMesh == null || config == null) return false;
            if (RRSMeshCuttingUtility.IsInsideManualContainer(filter.transform)) return false;

            Mesh src = filter.sharedMesh;
            if (!src.isReadable) return false;

            int id = filter.GetInstanceID();
            if (!OriginalUVMeshes.ContainsKey(id))
            {
                OriginalUVMeshes[id] = src;
            }

            Mesh clone = UnityEngine.Object.Instantiate(src);
            clone.name = src.name.EndsWith("_UV", StringComparison.Ordinal) ? src.name : $"{src.name}_UV";

            Vector2[] uvs = clone.uv;
            if (uvs == null || uvs.Length != clone.vertexCount)
            {
                uvs = new Vector2[clone.vertexCount];
            }

            float rad = config.RotationDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            float density = Mathf.Max(0.01f, config.TextureDensity);

            for (int i = 0; i < uvs.Length; i++)
            {
                Vector2 p = uvs[i];
                p.x *= config.Scale.x * density;
                p.y *= config.Scale.y * density;

                float rx = p.x * cos - p.y * sin;
                float ry = p.x * sin + p.y * cos;
                uvs[i] = new Vector2(rx + config.Offset.x, ry + config.Offset.y);
            }

            clone.uv = uvs;
            clone.RecalculateTangents();

            Undo.RegisterCreatedObjectUndo(clone, "Create UV-Edited Mesh");
            Undo.RecordObject(filter, "Apply UV Transform");
            filter.sharedMesh = clone;
            EditorUtility.SetDirty(filter);
            return true;
        }

        /// <summary>
        /// Projects continuous planar UVs in meters relative to <paramref name="referenceFrame"/>
        /// across all provided wall segment MeshFilters so seams align across openings.
        /// </summary>
        public static int ApplyContinuousWallUVs(
            IReadOnlyList<MeshFilter> wallSegments,
            Transform referenceFrame,
            float textureDensity = 1f)
        {
            if (wallSegments == null || wallSegments.Count == 0) return 0;
            float density = Mathf.Max(0.01f, textureDensity);
            int updated = 0;

            for (int i = 0; i < wallSegments.Count; i++)
            {
                MeshFilter mf = wallSegments[i];
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                if (RRSMeshCuttingUtility.IsInsideManualContainer(mf.transform)) continue;

                int id = mf.GetInstanceID();
                if (!OriginalUVMeshes.ContainsKey(id))
                {
                    OriginalUVMeshes[id] = mf.sharedMesh;
                }

                Mesh clone = UnityEngine.Object.Instantiate(mf.sharedMesh);
                clone.name = mf.sharedMesh.name.EndsWith("_ContUV", StringComparison.Ordinal)
                    ? mf.sharedMesh.name
                    : $"{mf.sharedMesh.name}_ContUV";

                Vector3[] verts = clone.vertices;
                Vector3[] norms = clone.normals;
                var uvs = new Vector2[verts.Length];

                for (int v = 0; v < verts.Length; v++)
                {
                    Vector3 worldPos = mf.transform.TransformPoint(verts[v]);
                    Vector3 refPos = referenceFrame != null ? referenceFrame.InverseTransformPoint(worldPos) : worldPos;

                    Vector3 worldNorm = norms != null && v < norms.Length
                        ? mf.transform.TransformDirection(norms[v])
                        : Vector3.forward;
                    Vector3 refNorm = referenceFrame != null
                        ? referenceFrame.InverseTransformDirection(worldNorm).normalized
                        : worldNorm.normalized;

                    float ax = Mathf.Abs(refNorm.x);
                    float ay = Mathf.Abs(refNorm.y);
                    float az = Mathf.Abs(refNorm.z);

                    if (ay >= ax && ay >= az)
                    {
                        uvs[v] = new Vector2(refPos.x * density, refPos.z * density);
                    }
                    else if (ax >= az)
                    {
                        uvs[v] = new Vector2(refPos.z * density, refPos.y * density);
                    }
                    else
                    {
                        uvs[v] = new Vector2(refPos.x * density, refPos.y * density);
                    }
                }

                clone.uv = uvs;
                clone.RecalculateTangents();

                Undo.RegisterCreatedObjectUndo(clone, "Create Continuous UV Mesh");
                Undo.RecordObject(mf, "Apply Continuous Wall UVs");
                mf.sharedMesh = clone;
                EditorUtility.SetDirty(mf);
                updated++;
            }

            return updated;
        }

        public static RRSUVDiagnosticReport DiagnoseUVs(IReadOnlyList<MeshFilter> targets)
        {
            var report = new RRSUVDiagnosticReport();
            if (targets == null) return report;

            for (int i = 0; i < targets.Count; i++)
            {
                MeshFilter mf = targets[i];
                if (mf == null || mf.sharedMesh == null) continue;
                report.InspectedMeshCount++;

                Mesh mesh = mf.sharedMesh;
                if (!mesh.isReadable)
                {
                    report.Issues.Add(new RRSUVDiagnosticIssue(mf.gameObject, $"'{mf.name}': Mesh is not readable; cannot inspect UVs."));
                    continue;
                }

                Vector2[] uvs = mesh.uv;
                if (uvs == null || uvs.Length == 0 || uvs.Length != mesh.vertexCount)
                {
                    report.Issues.Add(new RRSUVDiagnosticIssue(mf.gameObject, $"'{mf.name}': Missing or mismatched UV0 channel."));
                    continue;
                }

                bool hasInvalid = false;
                for (int u = 0; u < uvs.Length; u++)
                {
                    if (float.IsNaN(uvs[u].x) || float.IsNaN(uvs[u].y) || float.IsInfinity(uvs[u].x) || float.IsInfinity(uvs[u].y))
                    {
                        hasInvalid = true;
                        break;
                    }
                }

                if (hasInvalid)
                {
                    report.Issues.Add(new RRSUVDiagnosticIssue(mf.gameObject, $"'{mf.name}': Contains NaN or Infinity UV coordinates."));
                    continue;
                }

                int[] tris = mesh.triangles;
                int zeroAreaUVTris = 0;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector2 a = uvs[tris[t]];
                    Vector2 b = uvs[tris[t + 1]];
                    Vector2 c = uvs[tris[t + 2]];
                    float area2 = Mathf.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
                    if (area2 <= 1e-6f)
                    {
                        zeroAreaUVTris++;
                    }
                }

                if (zeroAreaUVTris > 0)
                {
                    report.Issues.Add(new RRSUVDiagnosticIssue(
                        mf.gameObject,
                        $"'{mf.name}': {zeroAreaUVTris} triangle(s) have degenerate/zero-area UVs (potential stretching)."));
                }
            }

            return report;
        }
    }
}
