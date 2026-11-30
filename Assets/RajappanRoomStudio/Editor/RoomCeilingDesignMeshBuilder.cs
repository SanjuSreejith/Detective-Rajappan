using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Builds combined procedural meshes for Phase 6F ceiling styles (Beam, Panel, Inset, Decorative)
    /// to avoid spawning excessive individual GameObjects.
    /// </summary>
    public static class RoomCeilingDesignMeshBuilder
    {
        private const int MaxElements = 400;

        public static Mesh BuildBeamCeilingMesh(float width, float length, RoomCeilingDesignConfig cfg, string meshName)
        {
            var boxes = new List<(Vector3 size, Vector3 center)>();
            float bw = Mathf.Max(0.04f, cfg.BeamWidth);
            float bd = Mathf.Max(0.04f, cfg.BeamDepth);
            float spacing = Mathf.Max(0.25f, cfg.BeamSpacing);
            float cy = -bd * 0.5f;

            if (cfg.BeamDirection == RoomCeilingBeamDirection.AlongX || cfg.BeamDirection == RoomCeilingBeamDirection.CrossGrid)
            {
                int count = Mathf.Min(MaxElements, Mathf.Max(1, Mathf.FloorToInt(length / spacing)));
                float span = (count - 1) * spacing;
                float startZ = -span * 0.5f;
                for (int i = 0; i < count; i++)
                {
                    float z = startZ + i * spacing;
                    boxes.Add((new Vector3(width, bd, bw), new Vector3(0f, cy, z)));
                }
            }

            if (cfg.BeamDirection == RoomCeilingBeamDirection.AlongZ || cfg.BeamDirection == RoomCeilingBeamDirection.CrossGrid)
            {
                int count = Mathf.Min(MaxElements, Mathf.Max(1, Mathf.FloorToInt(width / spacing)));
                float span = (count - 1) * spacing;
                float startX = -span * 0.5f;
                for (int i = 0; i < count; i++)
                {
                    float x = startX + i * spacing;
                    boxes.Add((new Vector3(bw, bd, length), new Vector3(x, cy, 0f)));
                }
            }

            return CombineBoxes(boxes, meshName);
        }

        public static Mesh BuildPanelCeilingMesh(float width, float length, RoomCeilingDesignConfig cfg, string meshName)
        {
            var boxes = new List<(Vector3 size, Vector3 center)>();
            float pw = Mathf.Max(0.15f, cfg.PanelWidth);
            float pl = Mathf.Max(0.15f, cfg.PanelLength);
            float gap = Mathf.Max(0f, cfg.PanelSpacing);
            float pd = Mathf.Max(0.01f, cfg.PanelDepth);

            float stepX = pw + gap;
            float stepZ = pl + gap;
            int countX = Mathf.Max(1, Mathf.FloorToInt((width + gap) / stepX));
            int countZ = Mathf.Max(1, Mathf.FloorToInt((length + gap) / stepZ));

            float totalW = countX * pw + (countX - 1) * gap;
            float totalL = countZ * pl + (countZ - 1) * gap;
            float startX = -totalW * 0.5f + pw * 0.5f;
            float startZ = -totalL * 0.5f + pl * 0.5f;
            float cy = -pd * 0.5f;

            for (int iz = 0; iz < countZ; iz++)
            {
                for (int ix = 0; ix < countX; ix++)
                {
                    if (boxes.Count >= MaxElements) break;
                    float x = startX + ix * stepX;
                    float z = startZ + iz * stepZ;
                    boxes.Add((new Vector3(pw, pd, pl), new Vector3(x, cy, z)));
                }

                if (boxes.Count >= MaxElements) break;
            }

            return CombineBoxes(boxes, meshName);
        }

        public static Mesh BuildInsetBorderMesh(float width, float length, RoomCeilingDesignConfig cfg, string meshName)
        {
            var boxes = new List<(Vector3 size, Vector3 center)>(4);
            float iw = Mathf.Clamp(cfg.InsetWidth, 0.2f, Mathf.Max(0.2f, width - 0.1f));
            float il = Mathf.Clamp(cfg.InsetLength, 0.2f, Mathf.Max(0.2f, length - 0.1f));
            float depth = Mathf.Max(0.02f, cfg.InsetDepth);
            float cy = -depth * 0.5f;

            float sideX = (width - iw) * 0.5f;
            float sideZ = (length - il) * 0.5f;

            if (sideZ > 0.01f)
            {
                boxes.Add((new Vector3(width, depth, sideZ), new Vector3(0f, cy, (il + sideZ) * 0.5f)));
                boxes.Add((new Vector3(width, depth, sideZ), new Vector3(0f, cy, -(il + sideZ) * 0.5f)));
            }

            if (sideX > 0.01f)
            {
                boxes.Add((new Vector3(sideX, depth, il), new Vector3((iw + sideX) * 0.5f, cy, 0f)));
                boxes.Add((new Vector3(sideX, depth, il), new Vector3(-(iw + sideX) * 0.5f, cy, 0f)));
            }

            return CombineBoxes(boxes, meshName);
        }

        public static Mesh BuildDecorativeBorderMesh(float width, float length, RoomCeilingDesignConfig cfg, string meshName)
        {
            var boxes = new List<(Vector3 size, Vector3 center)>(4);
            float bw = Mathf.Clamp(cfg.DecorativeBandWidth, 0.04f, Mathf.Min(width, length) * 0.4f);
            float drop = Mathf.Max(0.01f, cfg.DecorativeDrop);
            float cy = -drop * 0.5f;

            float innerW = Mathf.Max(0.1f, width - bw * 2f);
            float innerL = Mathf.Max(0.1f, length - bw * 2f);

            boxes.Add((new Vector3(width, drop, bw), new Vector3(0f, cy, (innerL + bw) * 0.5f)));
            boxes.Add((new Vector3(width, drop, bw), new Vector3(0f, cy, -(innerL + bw) * 0.5f)));
            boxes.Add((new Vector3(bw, drop, innerL), new Vector3((innerW + bw) * 0.5f, cy, 0f)));
            boxes.Add((new Vector3(bw, drop, innerL), new Vector3(-(innerW + bw) * 0.5f, cy, 0f)));

            return CombineBoxes(boxes, meshName);
        }

        public static Mesh CombineBoxes(List<(Vector3 size, Vector3 center)> boxes, string meshName)
        {
            var vertices = new List<Vector3>(boxes.Count * 24);
            var normals = new List<Vector3>(boxes.Count * 24);
            var uvs = new List<Vector2>(boxes.Count * 24);
            var triangles = new List<int>(boxes.Count * 36);

            for (int i = 0; i < boxes.Count; i++)
            {
                Mesh box = RRSBoxMeshBuilder.BuildBoxMesh(boxes[i].size, boxes[i].center, "TempBox");
                int baseIndex = vertices.Count;
                vertices.AddRange(box.vertices);
                normals.AddRange(box.normals);
                uvs.AddRange(box.uv);

                int[] boxTris = box.triangles;
                for (int t = 0; t < boxTris.Length; t++)
                {
                    triangles.Add(baseIndex + boxTris[t]);
                }

                Object.DestroyImmediate(box);
            }

            var mesh = new Mesh { name = string.IsNullOrWhiteSpace(meshName) ? "RRS_CeilingDetailMesh" : meshName };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
