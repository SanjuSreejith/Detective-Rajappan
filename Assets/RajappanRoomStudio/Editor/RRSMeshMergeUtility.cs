using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RajappanRoomStudio.Editor
{
    public sealed class RRSMergePreview
    {
        public int ValidObjectCount { get; set; }
        public int ExcludedObjectCount { get; set; }
        public int TotalVertices { get; set; }
        public int TotalTriangles { get; set; }
        public int UniqueMaterialCount { get; set; }
        public int OutputChunkCount { get; set; }
    }

    public readonly struct RRSMergeResult
    {
        public bool Success { get; }
        public GameObject MergedRoot { get; }
        public int MergedObjectCount { get; }
        public int OutputMeshCount { get; }
        public string Message { get; }

        public RRSMergeResult(bool success, GameObject mergedRoot, int mergedObjectCount, int outputMeshCount, string message)
        {
            Success = success;
            MergedRoot = mergedRoot;
            MergedObjectCount = mergedObjectCount;
            OutputMeshCount = outputMeshCount;
            Message = message;
        }
    }

    /// <summary>
    /// Phase 10B: Optional, non-destructive architectural mesh merging utility.
    /// Excludes manual containers and lights by default, preserves material separation,
    /// UVs, normals, tangents, and respects Unity's 16-bit vertex limit per mesh chunk.
    /// </summary>
    public static class RRSMeshMergeUtility
    {
        public const int DefaultMaxVerticesPerChunk = 65000;

        public static List<GameObject> FilterMergeableObjects(
            IReadOnlyList<GameObject> candidates,
            out int excludedCount)
        {
            var valid = new List<GameObject>();
            excludedCount = 0;
            if (candidates == null) return valid;

            for (int i = 0; i < candidates.Count; i++)
            {
                GameObject go = candidates[i];
                if (go == null || !IsMergeable(go))
                {
                    excludedCount++;
                    continue;
                }

                if (!valid.Contains(go))
                {
                    valid.Add(go);
                }
            }

            return valid;
        }

        public static bool IsMergeable(GameObject go)
        {
            if (go == null) return false;
            if (RRSMeshCuttingUtility.IsInsideManualContainer(go.transform)) return false;
            if (go.GetComponent<Light>() != null) return false;
            if (!go.TryGetComponent<MeshFilter>(out MeshFilter mf) || mf.sharedMesh == null) return false;
            if (!go.TryGetComponent<MeshRenderer>(out _)) return false;
            return mf.sharedMesh.isReadable;
        }

        public static RRSMergePreview BuildMergePreview(
            IReadOnlyList<GameObject> candidates,
            int maxVerticesPerChunk = DefaultMaxVerticesPerChunk)
        {
            List<GameObject> valid = FilterMergeableObjects(candidates, out int excluded);
            var uniqueMats = new HashSet<Material>();
            int totalVerts = 0;
            int totalTris = 0;

            for (int i = 0; i < valid.Count; i++)
            {
                MeshFilter mf = valid[i].GetComponent<MeshFilter>();
                MeshRenderer mr = valid[i].GetComponent<MeshRenderer>();
                Mesh m = mf.sharedMesh;
                totalVerts += m.vertexCount;
                totalTris += m.triangles.Length / 3;

                Material[] mats = mr.sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                {
                    if (mats[k] != null) uniqueMats.Add(mats[k]);
                }
            }

            int limit = Mathf.Max(1000, maxVerticesPerChunk);
            int chunks = totalVerts > 0 ? Mathf.CeilToInt((float)totalVerts / limit) : 0;

            return new RRSMergePreview
            {
                ValidObjectCount = valid.Count,
                ExcludedObjectCount = excluded,
                TotalVertices = totalVerts,
                TotalTriangles = totalTris,
                UniqueMaterialCount = uniqueMats.Count,
                OutputChunkCount = chunks
            };
        }

        public static RRSMergeResult MergeMeshes(
            IReadOnlyList<GameObject> candidates,
            string outputName,
            Transform parent = null,
            bool deactivateSources = false,
            int maxVerticesPerChunk = DefaultMaxVerticesPerChunk)
        {
            List<GameObject> valid = FilterMergeableObjects(candidates, out _);
            if (valid.Count < 2)
            {
                return new RRSMergeResult(
                    false,
                    null,
                    valid.Count,
                    0,
                    "Select at least 2 supported, readable architectural meshes (manual objects & lights are excluded).");
            }

            string rootName = string.IsNullOrWhiteSpace(outputName) ? "RRS_Merged_Architecture" : outputName.Trim();
            var mergedRoot = new GameObject(rootName);
            if (parent != null)
            {
                mergedRoot.transform.SetParent(parent, true);
            }
            Undo.RegisterCreatedObjectUndo(mergedRoot, "Merge Architectural Meshes");

            int limit = Mathf.Max(1000, maxVerticesPerChunk);
            var chunks = PartitionByVertexLimit(valid, limit);
            int outputCount = 0;

            for (int c = 0; c < chunks.Count; c++)
            {
                List<GameObject> chunkObjects = chunks[c];
                string chunkName = chunks.Count == 1 ? rootName : $"{rootName}_Part{c + 1}";
                GameObject targetGo = chunks.Count == 1 ? mergedRoot : new GameObject(chunkName);
                if (chunks.Count > 1)
                {
                    targetGo.transform.SetParent(mergedRoot.transform, false);
                }

                BuildCombinedMeshObject(chunkObjects, targetGo, chunkName);
                outputCount++;
            }

            if (deactivateSources)
            {
                for (int i = 0; i < valid.Count; i++)
                {
                    Undo.RecordObject(valid[i], "Hide Merged Source Object");
                    valid[i].SetActive(false);
                }
            }

            Selection.activeGameObject = mergedRoot;
            return new RRSMergeResult(
                true,
                mergedRoot,
                valid.Count,
                outputCount,
                $"Merged {valid.Count} mesh(es) into '{mergedRoot.name}' ({outputCount} mesh object(s)).");
        }

        public static void RestoreSourceObjects(IReadOnlyList<GameObject> sources, GameObject mergedRootToDelete = null)
        {
            if (sources != null)
            {
                for (int i = 0; i < sources.Count; i++)
                {
                    if (sources[i] != null && !sources[i].activeSelf)
                    {
                        Undo.RecordObject(sources[i], "Restore Merged Source Object");
                        sources[i].SetActive(true);
                    }
                }
            }

            if (mergedRootToDelete != null)
            {
                Undo.DestroyObjectImmediate(mergedRootToDelete);
            }
        }

        private static List<List<GameObject>> PartitionByVertexLimit(List<GameObject> objects, int maxVerts)
        {
            var chunks = new List<List<GameObject>>();
            var current = new List<GameObject>();
            int currentVerts = 0;

            for (int i = 0; i < objects.Count; i++)
            {
                int vCount = objects[i].GetComponent<MeshFilter>().sharedMesh.vertexCount;
                if (current.Count > 0 && currentVerts + vCount > maxVerts)
                {
                    chunks.Add(current);
                    current = new List<GameObject>();
                    currentVerts = 0;
                }
                current.Add(objects[i]);
                currentVerts += vCount;
            }

            if (current.Count > 0)
            {
                chunks.Add(current);
            }

            return chunks;
        }

        private static void BuildCombinedMeshObject(List<GameObject> objects, GameObject targetGo, string meshName)
        {
            var matToCombines = new Dictionary<Material, List<CombineInstance>>();
            var orderedMats = new List<Material>();
            Matrix4x4 targetInv = targetGo.transform.worldToLocalMatrix;

            for (int i = 0; i < objects.Count; i++)
            {
                MeshFilter mf = objects[i].GetComponent<MeshFilter>();
                MeshRenderer mr = objects[i].GetComponent<MeshRenderer>();
                Mesh mesh = mf.sharedMesh;
                Material[] mats = mr.sharedMaterials;
                Matrix4x4 localMatrix = targetInv * mf.transform.localToWorldMatrix;

                int subCount = Mathf.Min(mesh.subMeshCount, Mathf.Max(1, mats.Length));
                for (int s = 0; s < subCount; s++)
                {
                    Material mat = s < mats.Length ? mats[s] : null;
                    if (!matToCombines.TryGetValue(mat, out List<CombineInstance> list))
                    {
                        list = new List<CombineInstance>();
                        matToCombines[mat] = list;
                        orderedMats.Add(mat);
                    }

                    list.Add(new CombineInstance
                    {
                        mesh = mesh,
                        subMeshIndex = s,
                        transform = localMatrix
                    });
                }
            }

            var subMeshes = new List<CombineInstance>();
            for (int m = 0; m < orderedMats.Count; m++)
            {
                List<CombineInstance> list = matToCombines[orderedMats[m]];
                var subMesh = new Mesh();
                subMesh.CombineMeshes(list.ToArray(), mergeSubMeshes: true, useMatrices: true);
                subMeshes.Add(new CombineInstance
                {
                    mesh = subMesh,
                    subMeshIndex = 0,
                    transform = Matrix4x4.identity
                });
            }

            var finalMesh = new Mesh { name = $"{meshName}_Mesh" };
            finalMesh.CombineMeshes(subMeshes.ToArray(), mergeSubMeshes: false, useMatrices: false);
            if (finalMesh.vertexCount > 65535)
            {
                finalMesh.indexFormat = IndexFormat.UInt32;
            }
            finalMesh.RecalculateBounds();
            finalMesh.RecalculateTangents();

            for (int i = 0; i < subMeshes.Count; i++)
            {
                if (subMeshes[i].mesh != null)
                {
                    UnityEngine.Object.DestroyImmediate(subMeshes[i].mesh);
                }
            }

            Undo.RegisterCreatedObjectUndo(finalMesh, "Create Merged Mesh");
            var mfOut = targetGo.GetComponent<MeshFilter>() ?? targetGo.AddComponent<MeshFilter>();
            var mrOut = targetGo.GetComponent<MeshRenderer>() ?? targetGo.AddComponent<MeshRenderer>();
            mfOut.sharedMesh = finalMesh;
            mrOut.sharedMaterials = orderedMats.ToArray();
        }
    }
}
