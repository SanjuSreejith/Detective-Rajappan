using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    public enum RRSOptimizeCategory
    {
        Walls = 0,
        Floors = 1,
        Ceilings = 2,
        ArchitecturalDetails = 3,
        AllGenerated = 4
    }

    public sealed class RRSConstructionAnalysisReport
    {
        public string RoomName { get; set; }
        public int GameObjectCount { get; set; }
        public int GeneratedArchitecturalObjectCount { get; set; }
        public int MeshCount { get; set; }
        public int RendererCount { get; set; }
        public int MaterialAssignmentCount { get; set; }
        public int UniqueMaterialCount { get; set; }
        public int ColliderCount { get; set; }
        public int VertexCount { get; set; }
        public int TriangleCount { get; set; }

        // Estimated opportunities (clearly separated from measured values)
        public int EstimatedCombinableDrawCalls { get; set; }
        public int EstimatedShareableMaterialPairs { get; set; }
        public int EstimatedColliderSimplificationCandidates { get; set; }

        public List<string> MaterialAuditFindings { get; } = new List<string>();
        public List<string> ColliderAuditFindings { get; } = new List<string>();
    }

    public readonly struct RRSOptimizationResult
    {
        public bool Success { get; }
        public GameObject OptimizedCopyRoot { get; }
        public int CombinedSourceCount { get; }
        public int OutputMeshCount { get; }
        public string Message { get; }

        public RRSOptimizationResult(bool success, GameObject optimizedCopyRoot, int combinedSourceCount, int outputMeshCount, string message)
        {
            Success = success;
            OptimizedCopyRoot = optimizedCopyRoot;
            CombinedSourceCount = combinedSourceCount;
            OutputMeshCount = outputMeshCount;
            Message = message;
        }
    }

    /// <summary>
    /// Phase 10D & 10E: Selective construction mesh optimization, material/collider audits,
    /// and room-level construction performance analysis.
    /// </summary>
    public static class RRSMeshOptimizationUtility
    {
        public const string OptimizedCopyName = "_RRS_Optimized_Copy";

        public static RRSConstructionAnalysisReport AnalyzeRoomConstruction(RRSRoomRoot roomRoot)
        {
            var report = new RRSConstructionAnalysisReport();
            if (roomRoot == null)
            {
                report.RoomName = "None";
                return report;
            }

            report.RoomName = roomRoot.RoomDefinition != null ? roomRoot.RoomDefinition.RoomName : roomRoot.name;

            Transform[] allTransforms = roomRoot.GetComponentsInChildren<Transform>(true);
            report.GameObjectCount = allTransforms.Length;

            var uniqueMeshes = new HashSet<Mesh>();
            var uniqueMats = new HashSet<Material>();
            var matSignatureCounts = new Dictionary<string, List<Material>>();
            var matRendererCounts = new Dictionary<Material, int>();

            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;

                bool isGeneratedArch = IsGeneratedArchitecturalTransform(t);
                if (isGeneratedArch)
                {
                    report.GeneratedArchitecturalObjectCount++;
                }

                if (t.TryGetComponent<MeshFilter>(out MeshFilter mf) && mf.sharedMesh != null)
                {
                    uniqueMeshes.Add(mf.sharedMesh);
                    report.VertexCount += mf.sharedMesh.vertexCount;
                    report.TriangleCount += mf.sharedMesh.triangles.Length / 3;
                }

                if (t.TryGetComponent<MeshRenderer>(out MeshRenderer mr))
                {
                    report.RendererCount++;
                    Material[] mats = mr.sharedMaterials;
                    report.MaterialAssignmentCount += mats.Length;

                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material mat = mats[m];
                        if (mat == null) continue;
                        uniqueMats.Add(mat);

                        matRendererCounts.TryGetValue(mat, out int rc);
                        matRendererCounts[mat] = rc + 1;
                    }
                }

                Collider[] cols = t.GetComponents<Collider>();
                report.ColliderCount += cols.Length;
                if (isGeneratedArch && cols.Length > 1)
                {
                    report.EstimatedColliderSimplificationCandidates++;
                    report.ColliderAuditFindings.Add($"'{t.name}' has {cols.Length} colliders on a single generated object.");
                }
            }

            report.MeshCount = uniqueMeshes.Count;
            report.UniqueMaterialCount = uniqueMats.Count;

            foreach (var kvp in matRendererCounts)
            {
                if (kvp.Value > 1)
                {
                    report.EstimatedCombinableDrawCalls += kvp.Value - 1;
                }
            }

            // Material Audit: detect materials with identical shader + base color + main texture
            foreach (Material mat in uniqueMats)
            {
                if (mat == null || mat.shader == null) continue;
                Color col = mat.HasProperty("_BaseColor")
                    ? mat.GetColor("_BaseColor")
                    : (mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white);
                Texture tex = mat.mainTexture;
                string sig = $"{mat.shader.name}|{col.r:F2},{col.g:F2},{col.b:F2},{col.a:F2}|{(tex != null ? tex.GetInstanceID() : 0)}";

                if (!matSignatureCounts.TryGetValue(sig, out List<Material> list))
                {
                    list = new List<Material>();
                    matSignatureCounts[sig] = list;
                }
                list.Add(mat);
            }

            foreach (var kvp in matSignatureCounts)
            {
                if (kvp.Value.Count > 1)
                {
                    report.EstimatedShareableMaterialPairs += kvp.Value.Count - 1;
                    report.MaterialAuditFindings.Add(
                        $"{kvp.Value.Count} materials share identical shader/color/texture settings ({kvp.Value[0].name}, ...).");
                }
            }

            if (report.UniqueMaterialCount > 8)
            {
                report.MaterialAuditFindings.Add(
                    $"Room uses {report.UniqueMaterialCount} unique materials; consider consolidating via RRSMaterialLibrary.");
            }

            // Collider Audit: check generated walls/details with many small colliders
            Transform genStruct = roomRoot.transform.Find(RRSRoomRoot.GeneratedStructureName);
            if (genStruct != null)
            {
                Collider[] genCols = genStruct.GetComponentsInChildren<Collider>(true);
                if (genCols.Length > 12)
                {
                    report.EstimatedColliderSimplificationCandidates += genCols.Length - 12;
                    report.ColliderAuditFindings.Add(
                        $"Generated structure contains {genCols.Length} colliders; segmented walls/details may benefit from simplified box colliders.");
                }
            }

            return report;
        }

        public static List<GameObject> CollectCategoryObjects(
            RRSRoomRoot roomRoot,
            RRSOptimizeCategory category,
            HashSet<GameObject> exclusions = null)
        {
            var results = new List<GameObject>();
            if (roomRoot == null) return results;

            if (category == RRSOptimizeCategory.Floors || category == RRSOptimizeCategory.AllGenerated)
            {
                AddMatchingUnder(roomRoot.transform.Find(RRSRoomRoot.GeneratedStructureName), "Floor", results, exclusions);
            }

            if (category == RRSOptimizeCategory.Walls || category == RRSOptimizeCategory.AllGenerated)
            {
                AddMatchingUnder(roomRoot.transform.Find(RRSRoomRoot.GeneratedStructureName), "Wall", results, exclusions);
            }

            if (category == RRSOptimizeCategory.Ceilings || category == RRSOptimizeCategory.AllGenerated)
            {
                AddMatchingUnder(roomRoot.transform.Find(RRSRoomRoot.GeneratedStructureName), "Ceiling", results, exclusions);
            }

            if (category == RRSOptimizeCategory.ArchitecturalDetails || category == RRSOptimizeCategory.AllGenerated)
            {
                Transform details = roomRoot.transform.Find(RRSRoomRoot.GeneratedDetailsName);
                if (details != null)
                {
                    MeshFilter[] mfs = details.GetComponentsInChildren<MeshFilter>(false);
                    for (int i = 0; i < mfs.Length; i++)
                    {
                        if (mfs[i] != null && (exclusions == null || !exclusions.Contains(mfs[i].gameObject)))
                        {
                            results.Add(mfs[i].gameObject);
                        }
                    }
                }
            }

            return results;
        }

        public static RRSOptimizationResult GenerateOptimizedCopy(
            RRSRoomRoot roomRoot,
            RRSOptimizeCategory category,
            HashSet<GameObject> exclusions = null,
            bool deactivateSources = true)
        {
            if (roomRoot == null)
            {
                return new RRSOptimizationResult(false, null, 0, 0, "No active RRSRoomRoot found.");
            }

            List<GameObject> targets = CollectCategoryObjects(roomRoot, category, exclusions);
            if (targets.Count < 2)
            {
                return new RRSOptimizationResult(false, null, targets.Count, 0, $"Need at least 2 active {category} meshes to combine.");
            }

            string copyName = $"{OptimizedCopyName}_{category}";
            RRSMergeResult mergeRes = RRSMeshMergeUtility.MergeMeshes(
                targets,
                copyName,
                roomRoot.transform,
                deactivateSources: deactivateSources);

            return new RRSOptimizationResult(
                mergeRes.Success,
                mergeRes.MergedRoot,
                mergeRes.MergedObjectCount,
                mergeRes.OutputMeshCount,
                mergeRes.Message);
        }

        public static void RestoreOriginalStructure(RRSRoomRoot roomRoot)
        {
            if (roomRoot == null) return;

            var toReactivate = new List<GameObject>();
            Transform genStruct = roomRoot.transform.Find(RRSRoomRoot.GeneratedStructureName);
            if (genStruct != null)
            {
                foreach (Transform t in genStruct.GetComponentsInChildren<Transform>(true))
                {
                    if (t != null && !t.gameObject.activeSelf) toReactivate.Add(t.gameObject);
                }
            }

            Transform genDetails = roomRoot.transform.Find(RRSRoomRoot.GeneratedDetailsName);
            if (genDetails != null)
            {
                foreach (Transform t in genDetails.GetComponentsInChildren<Transform>(true))
                {
                    if (t != null && !t.gameObject.activeSelf) toReactivate.Add(t.gameObject);
                }
            }

            for (int i = 0; i < toReactivate.Count; i++)
            {
                Undo.RecordObject(toReactivate[i], "Restore Original Architectural Object");
                toReactivate[i].SetActive(true);
            }

            var toDestroy = new List<GameObject>();
            for (int i = 0; i < roomRoot.transform.childCount; i++)
            {
                Transform child = roomRoot.transform.GetChild(i);
                if (child != null && child.name.StartsWith(OptimizedCopyName, StringComparison.Ordinal))
                {
                    toDestroy.Add(child.gameObject);
                }
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                Undo.DestroyObjectImmediate(toDestroy[i]);
            }
        }

        private static void AddMatchingUnder(
            Transform parent,
            string nameContains,
            List<GameObject> results,
            HashSet<GameObject> exclusions)
        {
            if (parent == null) return;
            MeshFilter[] mfs = parent.GetComponentsInChildren<MeshFilter>(false);
            for (int i = 0; i < mfs.Length; i++)
            {
                MeshFilter mf = mfs[i];
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                if (exclusions != null && exclusions.Contains(mf.gameObject)) continue;
                if (mf.name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (mf.transform.parent != null && mf.transform.parent.name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    if (!results.Contains(mf.gameObject))
                    {
                        results.Add(mf.gameObject);
                    }
                }
            }
        }

        private static bool IsGeneratedArchitecturalTransform(Transform t)
        {
            Transform cur = t;
            while (cur != null)
            {
                if (cur.name == RRSRoomRoot.GeneratedStructureName || cur.name == RRSRoomRoot.GeneratedDetailsName)
                {
                    return true;
                }
                cur = cur.parent;
            }
            return false;
        }
    }
}
