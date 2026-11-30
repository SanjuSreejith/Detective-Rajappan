using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Pure coordinate-mapping and geometry helpers for SceneView opening visualization and constrained dragging.
    /// </summary>
    public static class RRSSceneViewOpeningMath
    {
        /// <summary>
        /// Returns the room-local unit axis along which <see cref="RoomOpening.HorizontalOffset"/> increases.
        /// </summary>
        public static Vector3 GetWallHorizontalAxis(RoomWallSide wall)
        {
            switch (wall)
            {
                case RoomWallSide.North:
                case RoomWallSide.South:
                    return Vector3.right; // +X
                case RoomWallSide.East:
                case RoomWallSide.West:
                    return Vector3.forward; // +Z
                default:
                    return Vector3.right;
            }
        }

        /// <summary>
        /// Returns the room-local inward-facing unit normal for the specified wall.
        /// </summary>
        public static Vector3 GetWallInwardNormal(RoomWallSide wall)
        {
            switch (wall)
            {
                case RoomWallSide.North:
                    return Vector3.back;    // -Z
                case RoomWallSide.South:
                    return Vector3.forward; // +Z
                case RoomWallSide.East:
                    return Vector3.left;    // -X
                case RoomWallSide.West:
                    return Vector3.right;   // +X
                default:
                    return Vector3.forward;
            }
        }

        /// <summary>
        /// Returns the center point of the opening rectangle in room-local space.
        /// </summary>
        public static Vector3 GetOpeningCenterLocal(RoomDefinition room, RoomOpening opening)
        {
            Vector3 basePos = RRSOpeningPlacementUtility.ComputeOpeningLocalPosition(room, opening);
            return basePos + Vector3.up * (opening.Height * 0.5f);
        }

        /// <summary>
        /// Computes the 4 corner points (bottom-left, top-left, top-right, bottom-right)
        /// of the opening rectangle in room-local space.
        /// </summary>
        public static void GetOpeningCornersLocal(
            RoomDefinition room,
            RoomOpening opening,
            out Vector3 bottomLeft,
            out Vector3 topLeft,
            out Vector3 topRight,
            out Vector3 bottomRight)
        {
            Vector3 baseCenter = RRSOpeningPlacementUtility.ComputeOpeningLocalPosition(room, opening);
            Vector3 hAxis = GetWallHorizontalAxis(opening.Wall);
            float halfW = opening.Width * 0.5f;

            bottomLeft = baseCenter - hAxis * halfW;
            bottomRight = baseCenter + hAxis * halfW;
            topLeft = bottomLeft + Vector3.up * opening.Height;
            topRight = bottomRight + Vector3.up * opening.Height;
        }

        /// <summary>
        /// Converts a world-space handle position back to a constrained wall <see cref="RoomOpening.HorizontalOffset"/>.
        /// </summary>
        public static float WorldPointToHorizontalOffset(
            RoomWallSide wall,
            Transform roomRootTransform,
            Vector3 worldPoint)
        {
            Vector3 localPoint = roomRootTransform.InverseTransformPoint(worldPoint);
            Vector3 axis = GetWallHorizontalAxis(wall);
            return Vector3.Dot(localPoint, axis);
        }
    }
}
