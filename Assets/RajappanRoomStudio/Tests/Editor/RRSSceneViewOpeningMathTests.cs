using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEngine;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSSceneViewOpeningMathTests
    {
        private readonly List<Object> createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = createdObjects.Count - 1; i >= 0; i--)
            {
                if (createdObjects[i] != null)
                {
                    Object.DestroyImmediate(createdObjects[i]);
                }
            }

            createdObjects.Clear();
        }

        private RoomDefinition CreateRoom()
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.Width = 6.0f;
            room.Length = 4.0f;
            room.WallHeight = 3.0f;
            room.WallThickness = 0.2f;
            createdObjects.Add(room);
            return room;
        }

        [Test]
        public void WallDirectionMapping_ReturnsExpectedHorizontalAxesAndInwardNormals()
        {
            Assert.AreEqual(Vector3.right, RRSSceneViewOpeningMath.GetWallHorizontalAxis(RoomWallSide.North));
            Assert.AreEqual(Vector3.right, RRSSceneViewOpeningMath.GetWallHorizontalAxis(RoomWallSide.South));
            Assert.AreEqual(Vector3.forward, RRSSceneViewOpeningMath.GetWallHorizontalAxis(RoomWallSide.East));
            Assert.AreEqual(Vector3.forward, RRSSceneViewOpeningMath.GetWallHorizontalAxis(RoomWallSide.West));

            Assert.AreEqual(Vector3.back, RRSSceneViewOpeningMath.GetWallInwardNormal(RoomWallSide.North));
            Assert.AreEqual(Vector3.forward, RRSSceneViewOpeningMath.GetWallInwardNormal(RoomWallSide.South));
            Assert.AreEqual(Vector3.left, RRSSceneViewOpeningMath.GetWallInwardNormal(RoomWallSide.East));
            Assert.AreEqual(Vector3.right, RRSSceneViewOpeningMath.GetWallInwardNormal(RoomWallSide.West));
        }

        [Test]
        public void GetOpeningCenterAndCorners_AllFourWalls_MatchRoomDimensionsAndOffsets()
        {
            RoomDefinition room = CreateRoom();

            var northDoor = new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, horizontalOffset: 0.5f, width: 1.0f, height: 2.1f, verticalOffset: 0f);
            Vector3 northCenter = RRSSceneViewOpeningMath.GetOpeningCenterLocal(room, northDoor);
            Assert.AreEqual(new Vector3(0.5f, 1.05f, 2.1f), northCenter);

            RRSSceneViewOpeningMath.GetOpeningCornersLocal(room, northDoor, out Vector3 bl, out Vector3 tl, out Vector3 tr, out Vector3 br);
            Assert.AreEqual(new Vector3(0.0f, 0.0f, 2.1f), bl);
            Assert.AreEqual(new Vector3(0.0f, 2.1f, 2.1f), tl);
            Assert.AreEqual(new Vector3(1.0f, 2.1f, 2.1f), tr);
            Assert.AreEqual(new Vector3(1.0f, 0.0f, 2.1f), br);

            var southWindow = new RoomOpening(RoomOpeningType.Window, RoomWallSide.South, horizontalOffset: -0.5f, width: 1.2f, height: 1.2f, verticalOffset: 0.9f);
            Assert.AreEqual(new Vector3(-0.5f, 1.5f, -2.1f), RRSSceneViewOpeningMath.GetOpeningCenterLocal(room, southWindow));

            var eastDoor = new RoomOpening(RoomOpeningType.Door, RoomWallSide.East, horizontalOffset: 0.25f, width: 1.0f, height: 2.1f, verticalOffset: 0f);
            Assert.AreEqual(new Vector3(3.1f, 1.05f, 0.25f), RRSSceneViewOpeningMath.GetOpeningCenterLocal(room, eastDoor));

            var westWindow = new RoomOpening(RoomOpeningType.Window, RoomWallSide.West, horizontalOffset: -0.25f, width: 1.2f, height: 1.2f, verticalOffset: 0.9f);
            Assert.AreEqual(new Vector3(-3.1f, 1.5f, -0.25f), RRSSceneViewOpeningMath.GetOpeningCenterLocal(room, westWindow));
        }

        [Test]
        public void WorldPointToHorizontalOffset_RespectsTransformedRoomRoot()
        {
            var rootGo = new GameObject("TransformedRoomRoot");
            rootGo.transform.position = new Vector3(10f, 2f, -5f);
            rootGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            createdObjects.Add(rootGo);

            // Local +X (1.5m) rotated 90 deg around Y becomes world -Z (1.5m).
            Vector3 worldPointNorth = rootGo.transform.TransformPoint(new Vector3(1.5f, 1.0f, 2.1f));
            float offsetNorth = RRSSceneViewOpeningMath.WorldPointToHorizontalOffset(RoomWallSide.North, rootGo.transform, worldPointNorth);
            Assert.AreEqual(1.5f, offsetNorth, 0.0001f);

            // Local +Z (-0.8m) for East wall.
            Vector3 worldPointEast = rootGo.transform.TransformPoint(new Vector3(3.1f, 1.0f, -0.8f));
            float offsetEast = RRSSceneViewOpeningMath.WorldPointToHorizontalOffset(RoomWallSide.East, rootGo.transform, worldPointEast);
            Assert.AreEqual(-0.8f, offsetEast, 0.0001f);
        }

        [Test]
        public void OverlaySelection_TracksSelectedIdAndClearsOnRoomChange()
        {
            RoomDefinition roomA = CreateRoom();
            RoomDefinition roomB = CreateRoom();
            var overlay = new RRSSceneViewOpeningOverlay(null, null);

            overlay.SetRoom(roomA, null);
            overlay.SetSelectedOpening("open_123");
            Assert.AreEqual("open_123", overlay.SelectedOpeningId);

            overlay.SetRoom(roomB, null);
            Assert.AreEqual(string.Empty, overlay.SelectedOpeningId);
        }
    }
}
