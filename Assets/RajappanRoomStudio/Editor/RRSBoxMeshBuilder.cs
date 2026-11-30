using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Procedural axis-aligned box mesh builder with outward normals and world-meter UVs.
    /// </summary>
    public static class RRSBoxMeshBuilder
    {
        public static Mesh BuildBoxMesh(Vector3 size, Vector3 centerOffset, string meshName = "RRS_BoxMesh")
        {
            float hx = size.x * 0.5f;
            float hy = size.y * 0.5f;
            float hz = size.z * 0.5f;

            float minX = centerOffset.x - hx;
            float maxX = centerOffset.x + hx;
            float minY = centerOffset.y - hy;
            float maxY = centerOffset.y + hy;
            float minZ = centerOffset.z - hz;
            float maxZ = centerOffset.z + hz;

            var vertices = new Vector3[24];
            var normals = new Vector3[24];
            var uvs = new Vector2[24];
            var triangles = new int[36];

            int v = 0;
            int t = 0;

            // Top (+Y)
            AddQuad(
                vertices, normals, uvs, triangles, ref v, ref t,
                new Vector3(minX, maxY, minZ),
                new Vector3(minX, maxY, maxZ),
                new Vector3(maxX, maxY, maxZ),
                new Vector3(maxX, maxY, minZ),
                Vector3.up,
                new Vector2(0f, 0f),
                new Vector2(0f, size.z),
                new Vector2(size.x, size.z),
                new Vector2(size.x, 0f));

            // Bottom (-Y)
            AddQuad(
                vertices, normals, uvs, triangles, ref v, ref t,
                new Vector3(minX, minY, maxZ),
                new Vector3(minX, minY, minZ),
                new Vector3(maxX, minY, minZ),
                new Vector3(maxX, minY, maxZ),
                Vector3.down,
                new Vector2(0f, size.z),
                new Vector2(0f, 0f),
                new Vector2(size.x, 0f),
                new Vector2(size.x, size.z));

            // North (+Z)
            AddQuad(
                vertices, normals, uvs, triangles, ref v, ref t,
                new Vector3(maxX, minY, maxZ),
                new Vector3(maxX, maxY, maxZ),
                new Vector3(minX, maxY, maxZ),
                new Vector3(minX, minY, maxZ),
                Vector3.forward,
                new Vector2(0f, 0f),
                new Vector2(0f, size.y),
                new Vector2(size.x, size.y),
                new Vector2(size.x, 0f));

            // South (-Z)
            AddQuad(
                vertices, normals, uvs, triangles, ref v, ref t,
                new Vector3(minX, minY, minZ),
                new Vector3(minX, maxY, minZ),
                new Vector3(maxX, maxY, minZ),
                new Vector3(maxX, minY, minZ),
                Vector3.back,
                new Vector2(0f, 0f),
                new Vector2(0f, size.y),
                new Vector2(size.x, size.y),
                new Vector2(size.x, 0f));

            // East (+X)
            AddQuad(
                vertices, normals, uvs, triangles, ref v, ref t,
                new Vector3(maxX, minY, minZ),
                new Vector3(maxX, maxY, minZ),
                new Vector3(maxX, maxY, maxZ),
                new Vector3(maxX, minY, maxZ),
                Vector3.right,
                new Vector2(0f, 0f),
                new Vector2(0f, size.y),
                new Vector2(size.z, size.y),
                new Vector2(size.z, 0f));

            // West (-X)
            AddQuad(
                vertices, normals, uvs, triangles, ref v, ref t,
                new Vector3(minX, minY, maxZ),
                new Vector3(minX, maxY, maxZ),
                new Vector3(minX, maxY, minZ),
                new Vector3(minX, minY, minZ),
                Vector3.left,
                new Vector2(0f, 0f),
                new Vector2(0f, size.y),
                new Vector2(size.z, size.y),
                new Vector2(size.z, 0f));

            var mesh = new Mesh
            {
                name = string.IsNullOrWhiteSpace(meshName) ? "RRS_BoxMesh" : meshName
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddQuad(
            Vector3[] vertices,
            Vector3[] normals,
            Vector2[] uvs,
            int[] triangles,
            ref int v,
            ref int t,
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            Vector3 p3,
            Vector3 normal,
            Vector2 uv0,
            Vector2 uv1,
            Vector2 uv2,
            Vector2 uv3)
        {
            int start = v;

            vertices[v] = p0;
            vertices[v + 1] = p1;
            vertices[v + 2] = p2;
            vertices[v + 3] = p3;

            normals[v] = normal;
            normals[v + 1] = normal;
            normals[v + 2] = normal;
            normals[v + 3] = normal;

            uvs[v] = uv0;
            uvs[v + 1] = uv1;
            uvs[v + 2] = uv2;
            uvs[v + 3] = uv3;

            triangles[t] = start;
            triangles[t + 1] = start + 1;
            triangles[t + 2] = start + 2;
            triangles[t + 3] = start;
            triangles[t + 4] = start + 2;
            triangles[t + 5] = start + 3;

            v += 4;
            t += 6;
        }
    }
}
