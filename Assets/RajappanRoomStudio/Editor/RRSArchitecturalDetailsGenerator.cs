using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    public readonly struct ArchitecturalDetailsResult
    {
        public bool Success { get; }
        public int GeneratedElementCount { get; }
        public GameObject DetailsRoot { get; }
        public string Message { get; }

        public ArchitecturalDetailsResult(bool success, int generatedElementCount, GameObject detailsRoot, string message)
        {
            Success = success;
            GeneratedElementCount = generatedElementCount;
            DetailsRoot = detailsRoot;
            Message = message;
        }
    }

    /// <summary>
    /// Modular generator for Phase 6D architectural details (Skirting, Cornices, WallTrim, Pillars, Beams)
    /// under <c>_Generated_ArchitecturalDetails</c>, preserving <c>_Generated_Structure</c> and manual containers.
    /// </summary>
    public static class RRSArchitecturalDetailsGenerator
    {
        public const string SkirtingContainerName = "Skirting";
        public const string CornicesContainerName = "Cornices";
        public const string WallTrimContainerName = "WallTrim";
        public const string PillarsContainerName = "Pillars";
        public const string BeamsContainerName = "Beams";

        private const float Epsilon = 0.001f;

        public static ArchitecturalDetailsResult GenerateDetails(RRSRoomRoot roomRoot)
        {
            if (roomRoot == null)
            {
                return new ArchitecturalDetailsResult(false, 0, null, "No RRSRoomRoot provided.");
            }

            RoomDefinition def = roomRoot.RoomDefinition;
            if (def == null)
            {
                return new ArchitecturalDetailsResult(false, 0, null, $"Room root '{roomRoot.name}' is missing a RoomDefinition.");
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Generate Architectural Details ({def.RoomName})");

            RemoveExistingDetailsRoot(roomRoot.transform);

            RoomArchitecturalDetailsConfig details = def.ArchitecturalDetails;
            bool hasAny = details.Skirting.Enabled ||
                          details.Cornice.Enabled ||
                          details.WallTrim.Enabled ||
                          details.Pillars.Count > 0 ||
                          details.Beams.Count > 0;

            if (!hasAny)
            {
                Undo.CollapseUndoOperations(undoGroup);
                EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
                return new ArchitecturalDetailsResult(true, 0, null, "Cleared architectural details (no detail types enabled or configured).");
            }

            var detailsRoot = new GameObject(RRSRoomRoot.GeneratedDetailsName);
            detailsRoot.transform.SetParent(roomRoot.transform, false);
            RRSGenerationUtility.ResetLocalTransform(detailsRoot.transform);

            int count = 0;

            if (details.Skirting.Enabled)
            {
                count += GenerateSkirting(detailsRoot.transform, def, details.Skirting);
            }

            if (details.Cornice.Enabled)
            {
                count += GenerateCornices(detailsRoot.transform, def, details.Cornice);
            }

            if (details.WallTrim.Enabled)
            {
                count += GenerateWallTrim(detailsRoot.transform, def, details.WallTrim);
            }

            if (details.Pillars.Count > 0)
            {
                count += GeneratePillars(detailsRoot.transform, def, details.Pillars);
            }

            if (details.Beams.Count > 0)
            {
                count += GenerateBeams(detailsRoot.transform, def, details.Beams);
            }

            Undo.RegisterCreatedObjectUndo(detailsRoot, $"Generate Architectural Details ({def.RoomName})");
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            return new ArchitecturalDetailsResult(
                true,
                count,
                detailsRoot,
                $"Generated {count} architectural detail element(s) under '{RRSRoomRoot.GeneratedDetailsName}'.");
        }

        public static ArchitecturalDetailsResult ClearDetails(RRSRoomRoot roomRoot)
        {
            if (roomRoot == null)
            {
                return new ArchitecturalDetailsResult(false, 0, null, "No RRSRoomRoot provided.");
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            bool removed = RemoveExistingDetailsRoot(roomRoot.transform);
            Undo.CollapseUndoOperations(undoGroup);

            if (removed)
            {
                EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            }

            return new ArchitecturalDetailsResult(
                true,
                0,
                null,
                removed ? "Cleared generated architectural details." : "No architectural details to clear.");
        }

        private static bool RemoveExistingDetailsRoot(Transform roomTransform)
        {
            Transform existing = roomTransform.Find(RRSRoomRoot.GeneratedDetailsName);
            if (existing == null)
            {
                return false;
            }

            Undo.DestroyObjectImmediate(existing.gameObject);
            return true;
        }

        private static int GenerateSkirting(Transform parent, RoomDefinition def, RoomSkirtingConfig cfg)
        {
            if (cfg.Height <= Epsilon || cfg.Thickness <= Epsilon || cfg.Walls == RoomWallMask.None)
            {
                return 0;
            }

            Transform container = CreateSubContainer(parent, SkirtingContainerName);
            Material mat = RRSFallbackMaterials.ResolveWallMaterial(cfg.Material != null ? cfg.Material : def.WallMaterial, out _);
            int count = 0;

            RoomWallSide[] sides = { RoomWallSide.North, RoomWallSide.South, RoomWallSide.East, RoomWallSide.West };
            for (int s = 0; s < sides.Length; s++)
            {
                RoomWallSide side = sides[s];
                if (!IsWallIncluded(def, cfg.Walls, side))
                {
                    continue;
                }

                float wallSpan = GetInnerWallSpan(def, side);
                List<(float minU, float maxU)> intervals = SubtractOpeningsForBand(
                    -wallSpan * 0.5f,
                    wallSpan * 0.5f,
                    0f,
                    cfg.Height,
                    def.Openings,
                    side);

                for (int i = 0; i < intervals.Count; i++)
                {
                    float uCenter = (intervals[i].minU + intervals[i].maxU) * 0.5f;
                    float segLen = intervals[i].maxU - intervals[i].minU;
                    if (segLen <= Epsilon) continue;

                    Vector3 localPos = ComputeInnerWallBandPosition(def, side, uCenter, 0f, cfg.Thickness, cfg.WallOffset);
                    bool runsAlongX = side == RoomWallSide.North || side == RoomWallSide.South;
                    Vector3 size = runsAlongX
                        ? new Vector3(segLen, cfg.Height, cfg.Thickness)
                        : new Vector3(cfg.Thickness, cfg.Height, segLen);

                    CreateDetailElement(
                        container,
                        $"Skirting_{side}_{i}",
                        localPos,
                        Quaternion.identity,
                        size,
                        mat,
                        cfg.PrefabOverride,
                        $"RRS_Skirting_{side}_{i}");
                    count++;
                }
            }

            return count;
        }

        private static int GenerateCornices(Transform parent, RoomDefinition def, RoomCorniceConfig cfg)
        {
            if (cfg.Height <= Epsilon || cfg.Depth <= Epsilon || cfg.Walls == RoomWallMask.None)
            {
                return 0;
            }

            Transform container = CreateSubContainer(parent, CornicesContainerName);
            Material mat = RRSFallbackMaterials.ResolveWallMaterial(cfg.Material != null ? cfg.Material : def.WallMaterial, out _);
            int count = 0;

            RoomWallSide[] sides = { RoomWallSide.North, RoomWallSide.South, RoomWallSide.East, RoomWallSide.West };
            for (int s = 0; s < sides.Length; s++)
            {
                RoomWallSide side = sides[s];
                if (!IsWallIncluded(def, cfg.Walls, side))
                {
                    continue;
                }

                float wallSpan = GetInnerWallSpan(def, side);
                float wallHeight = Mathf.Max(cfg.Height, def.GetResolvedWallHeight(side));
                float yBase = wallHeight - cfg.Height;
                bool runsAlongX = side == RoomWallSide.North || side == RoomWallSide.South;

                if (cfg.Profile == RoomTrimProfileType.Stepped && cfg.PrefabOverride == null)
                {
                    float upperH = cfg.Height * 0.55f;
                    float lowerH = cfg.Height * 0.45f;
                    float lowerDepth = cfg.Depth * 0.6f;

                    Vector3 upperPos = ComputeInnerWallBandPosition(def, side, 0f, yBase + lowerH, cfg.Depth, 0f);
                    Vector3 upperSize = runsAlongX
                        ? new Vector3(wallSpan, upperH, cfg.Depth)
                        : new Vector3(cfg.Depth, upperH, wallSpan);
                    CreateDetailElement(container, $"Cornice_{side}_Upper", upperPos, Quaternion.identity, upperSize, mat, null, $"RRS_Cornice_{side}_U");

                    Vector3 lowerPos = ComputeInnerWallBandPosition(def, side, 0f, yBase, lowerDepth, 0f);
                    Vector3 lowerSize = runsAlongX
                        ? new Vector3(wallSpan, lowerH, lowerDepth)
                        : new Vector3(lowerDepth, lowerH, wallSpan);
                    CreateDetailElement(container, $"Cornice_{side}_Lower", lowerPos, Quaternion.identity, lowerSize, mat, null, $"RRS_Cornice_{side}_L");
                    count += 2;
                }
                else
                {
                    Vector3 pos = ComputeInnerWallBandPosition(def, side, 0f, yBase, cfg.Depth, 0f);
                    Vector3 size = runsAlongX
                        ? new Vector3(wallSpan, cfg.Height, cfg.Depth)
                        : new Vector3(cfg.Depth, cfg.Height, wallSpan);
                    CreateDetailElement(container, $"Cornice_{side}", pos, Quaternion.identity, size, mat, cfg.PrefabOverride, $"RRS_Cornice_{side}");
                    count++;
                }
            }

            return count;
        }

        private static int GenerateWallTrim(Transform parent, RoomDefinition def, RoomWallTrimConfig cfg)
        {
            if (cfg.BandHeight <= Epsilon || cfg.Thickness <= Epsilon || cfg.Walls == RoomWallMask.None)
            {
                return 0;
            }

            Transform container = CreateSubContainer(parent, WallTrimContainerName);
            Material mat = RRSFallbackMaterials.ResolveWallMaterial(cfg.Material != null ? cfg.Material : def.WallMaterial, out _);
            int count = 0;

            RoomWallSide[] sides = { RoomWallSide.North, RoomWallSide.South, RoomWallSide.East, RoomWallSide.West };
            for (int s = 0; s < sides.Length; s++)
            {
                RoomWallSide side = sides[s];
                if (!IsWallIncluded(def, cfg.Walls, side))
                {
                    continue;
                }

                float wallSpan = GetInnerWallSpan(def, side);
                List<(float minU, float maxU)> intervals = SubtractOpeningsForBand(
                    -wallSpan * 0.5f,
                    wallSpan * 0.5f,
                    cfg.HeightFromFloor,
                    cfg.HeightFromFloor + cfg.BandHeight,
                    def.Openings,
                    side);

                bool runsAlongX = side == RoomWallSide.North || side == RoomWallSide.South;
                for (int i = 0; i < intervals.Count; i++)
                {
                    float uCenter = (intervals[i].minU + intervals[i].maxU) * 0.5f;
                    float segLen = intervals[i].maxU - intervals[i].minU;
                    if (segLen <= Epsilon) continue;

                    Vector3 localPos = ComputeInnerWallBandPosition(def, side, uCenter, cfg.HeightFromFloor, cfg.Thickness, 0f);
                    Vector3 size = runsAlongX
                        ? new Vector3(segLen, cfg.BandHeight, cfg.Thickness)
                        : new Vector3(cfg.Thickness, cfg.BandHeight, segLen);

                    CreateDetailElement(
                        container,
                        $"WallTrim_{side}_{i}",
                        localPos,
                        Quaternion.identity,
                        size,
                        mat,
                        cfg.PrefabOverride,
                        $"RRS_WallTrim_{side}_{i}");
                    count++;
                }
            }

            return count;
        }

        private static int GeneratePillars(Transform parent, RoomDefinition def, List<RoomPillarConfig> pillars)
        {
            Transform container = CreateSubContainer(parent, PillarsContainerName);
            int count = 0;

            for (int i = 0; i < pillars.Count; i++)
            {
                RoomPillarConfig p = pillars[i];
                if (p == null || p.Width <= Epsilon || p.Height <= Epsilon)
                {
                    continue;
                }

                float d = p.Shape == RoomPillarShape.Square ? p.Width : Mathf.Max(Epsilon, p.Depth);
                Material mat = RRSFallbackMaterials.ResolveWallMaterial(p.Material != null ? p.Material : def.WallMaterial, out _);
                string goName = string.IsNullOrWhiteSpace(p.PillarName) ? $"Pillar_{i}" : p.PillarName;
                Quaternion rot = Quaternion.Euler(0f, p.YawDegrees, 0f);

                if (p.PrefabOverride != null)
                {
                    InstantiateDetailPrefab(container, p.PrefabOverride, goName, p.LocalPosition, rot);
                }
                else if (p.Shape == RoomPillarShape.Cylindrical)
                {
                    Mesh cylMesh = BuildCylinderMesh(p.Width * 0.5f, d * 0.5f, p.Height, 16, $"RRS_PillarCyl_{i}");
                    CreateMeshObject(container, goName, p.LocalPosition, rot, cylMesh, mat);
                }
                else
                {
                    Vector3 size = new Vector3(p.Width, p.Height, d);
                    Mesh boxMesh = RRSBoxMeshBuilder.BuildBoxMesh(size, new Vector3(0f, p.Height * 0.5f, 0f), $"RRS_PillarBox_{i}");
                    CreateMeshObject(container, goName, p.LocalPosition, rot, boxMesh, mat);
                }

                count++;
            }

            return count;
        }

        private static int GenerateBeams(Transform parent, RoomDefinition def, List<RoomBeamConfig> beams)
        {
            Transform container = CreateSubContainer(parent, BeamsContainerName);
            int count = 0;

            for (int i = 0; i < beams.Count; i++)
            {
                RoomBeamConfig b = beams[i];
                if (b == null || b.Length <= Epsilon || b.Width <= Epsilon || b.Height <= Epsilon)
                {
                    continue;
                }

                Material mat = RRSFallbackMaterials.ResolveWallMaterial(b.Material != null ? b.Material : def.WallMaterial, out _);
                string goName = string.IsNullOrWhiteSpace(b.BeamName) ? $"Beam_{i}" : b.BeamName;
                Quaternion rot = Quaternion.Euler(0f, b.YawDegrees, 0f);
                Vector3 size = new Vector3(b.Width, b.Height, b.Length);

                CreateDetailElement(container, goName, b.LocalPosition, rot, size, mat, b.PrefabOverride, $"RRS_Beam_{i}");
                count++;
            }

            return count;
        }

        private static bool IsWallIncluded(RoomDefinition def, RoomWallMask mask, RoomWallSide side)
        {
            if (!def.GetResolvedWallEnabled(side))
            {
                return false;
            }

            switch (side)
            {
                case RoomWallSide.North: return (mask & RoomWallMask.North) != 0;
                case RoomWallSide.South: return (mask & RoomWallMask.South) != 0;
                case RoomWallSide.East: return (mask & RoomWallMask.East) != 0;
                case RoomWallSide.West: return (mask & RoomWallMask.West) != 0;
                default: return false;
            }
        }

        private static float GetInnerWallSpan(RoomDefinition def, RoomWallSide side)
        {
            return (side == RoomWallSide.North || side == RoomWallSide.South) ? def.Width : def.Length;
        }

        private static Vector3 ComputeInnerWallBandPosition(
            RoomDefinition def,
            RoomWallSide side,
            float uCenter,
            float yBase,
            float thickness,
            float inwardOffset)
        {
            float hx = def.Width * 0.5f;
            float hz = def.Length * 0.5f;
            float inset = thickness * 0.5f + inwardOffset;

            switch (side)
            {
                case RoomWallSide.North:
                    return new Vector3(uCenter, yBase, hz - inset);
                case RoomWallSide.South:
                    return new Vector3(uCenter, yBase, -(hz - inset));
                case RoomWallSide.East:
                    return new Vector3(hx - inset, yBase, uCenter);
                case RoomWallSide.West:
                default:
                    return new Vector3(-(hx - inset), yBase, uCenter);
            }
        }

        private static List<(float minU, float maxU)> SubtractOpeningsForBand(
            float minU,
            float maxU,
            float bandVMin,
            float bandVMax,
            IReadOnlyList<RoomOpening> openings,
            RoomWallSide side)
        {
            var intervals = new List<(float minU, float maxU)> { (minU, maxU) };
            if (openings == null || openings.Count == 0)
            {
                return intervals;
            }

            for (int i = 0; i < openings.Count; i++)
            {
                RoomOpening op = openings[i];
                if (op == null || op.Wall != side) continue;

                float opVMin = op.VerticalOffset;
                float opVMax = op.VerticalOffset + op.Height;
                if (opVMax <= bandVMin + Epsilon || opVMin >= bandVMax - Epsilon)
                {
                    continue;
                }

                float cutMin = op.HorizontalOffset - op.Width * 0.5f;
                float cutMax = op.HorizontalOffset + op.Width * 0.5f;

                var next = new List<(float minU, float maxU)>(intervals.Count + 1);
                for (int k = 0; k < intervals.Count; k++)
                {
                    var cur = intervals[k];
                    if (cutMax <= cur.minU + Epsilon || cutMin >= cur.maxU - Epsilon)
                    {
                        next.Add(cur);
                        continue;
                    }

                    if (cutMin > cur.minU + Epsilon)
                    {
                        next.Add((cur.minU, Mathf.Min(cutMin, cur.maxU)));
                    }

                    if (cutMax < cur.maxU - Epsilon)
                    {
                        next.Add((Mathf.Max(cutMax, cur.minU), cur.maxU));
                    }
                }

                intervals = next;
            }

            return intervals;
        }

        private static Transform CreateSubContainer(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RRSGenerationUtility.ResetLocalTransform(go.transform);
            return go.transform;
        }

        private static void CreateDetailElement(
            Transform parent,
            string name,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 size,
            Material material,
            GameObject prefabOverride,
            string meshName)
        {
            if (prefabOverride != null)
            {
                InstantiateDetailPrefab(parent, prefabOverride, name, localPos, localRot);
                return;
            }

            Mesh mesh = RRSBoxMeshBuilder.BuildBoxMesh(size, new Vector3(0f, size.y * 0.5f, 0f), meshName);
            CreateMeshObject(parent, name, localPos, localRot, mesh, material);
        }

        private static void InstantiateDetailPrefab(
            Transform parent,
            GameObject prefab,
            string name,
            Vector3 localPos,
            Quaternion localRot)
        {
            GameObject inst = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (inst == null)
            {
                inst = UnityEngine.Object.Instantiate(prefab);
            }

            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = localRot;
        }

        private static void CreateMeshObject(
            Transform parent,
            string name,
            Vector3 localPos,
            Quaternion localRot,
            Mesh mesh,
            Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = Vector3.one;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;

            var bc = go.AddComponent<BoxCollider>();
            bc.center = mesh.bounds.center;
            bc.size = mesh.bounds.size;
        }

        private static Mesh BuildCylinderMesh(float radiusX, float radiusZ, float height, int segments, string meshName)
        {
            int segs = Mathf.Max(8, segments);
            var vertices = new Vector3[segs * 4 + 2];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var tris = new List<int>(segs * 12);

            int bottomCenter = 0;
            int topCenter = 1;
            vertices[bottomCenter] = Vector3.zero;
            normals[bottomCenter] = Vector3.down;
            uvs[bottomCenter] = new Vector2(0.5f, 0.5f);

            vertices[topCenter] = new Vector3(0f, height, 0f);
            normals[topCenter] = Vector3.up;
            uvs[topCenter] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                float cos0 = Mathf.Cos(a0);
                float sin0 = Mathf.Sin(a0);
                float cos1 = Mathf.Cos(a1);
                float sin1 = Mathf.Sin(a1);

                Vector3 b0 = new Vector3(cos0 * radiusX, 0f, sin0 * radiusZ);
                Vector3 b1 = new Vector3(cos1 * radiusX, 0f, sin1 * radiusZ);
                Vector3 t0 = new Vector3(b0.x, height, b0.z);
                Vector3 t1 = new Vector3(b1.x, height, b1.z);

                int idx = 2 + i * 4;
                vertices[idx] = b0;
                vertices[idx + 1] = b1;
                vertices[idx + 2] = t1;
                vertices[idx + 3] = t0;

                Vector3 n0 = new Vector3(cos0, 0f, sin0).normalized;
                Vector3 n1 = new Vector3(cos1, 0f, sin1).normalized;
                normals[idx] = n0;
                normals[idx + 1] = n1;
                normals[idx + 2] = n1;
                normals[idx + 3] = n0;

                uvs[idx] = new Vector2(i / (float)segs, 0f);
                uvs[idx + 1] = new Vector2((i + 1) / (float)segs, 0f);
                uvs[idx + 2] = new Vector2((i + 1) / (float)segs, height);
                uvs[idx + 3] = new Vector2(i / (float)segs, height);

                tris.Add(idx);
                tris.Add(idx + 2);
                tris.Add(idx + 1);
                tris.Add(idx);
                tris.Add(idx + 3);
                tris.Add(idx + 2);

                // Bottom cap
                tris.Add(bottomCenter);
                tris.Add(idx);
                tris.Add(idx + 1);

                // Top cap
                tris.Add(topCenter);
                tris.Add(idx + 2);
                tris.Add(idx + 3);
            }

            var mesh = new Mesh { name = meshName };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
