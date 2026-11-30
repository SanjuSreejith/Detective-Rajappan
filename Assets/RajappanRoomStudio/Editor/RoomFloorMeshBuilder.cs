using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Generates a clean rectangular slab mesh for a room floor.
    /// Coordinate convention: X/Z footprint centered at local (0, 0), top walkable surface at local Y = 0,
    /// slab thickness extending downward to local Y = -thickness, and world-meter UVs.
    /// </summary>
    public static class RoomFloorMeshBuilder
    {
        public static Mesh BuildFloorMesh(float width, float length, float thickness, string meshName = "RRS_FloorMesh")
        {
            return RRSBoxMeshBuilder.BuildBoxMesh(
                new Vector3(width, thickness, length),
                new Vector3(0f, -thickness * 0.5f, 0f),
                string.IsNullOrWhiteSpace(meshName) ? "RRS_FloorMesh" : meshName);
        }
    }
}
