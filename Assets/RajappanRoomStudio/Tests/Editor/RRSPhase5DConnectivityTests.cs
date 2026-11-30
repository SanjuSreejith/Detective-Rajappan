using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase5DConnectivityTests
    {
        private readonly List<Object> createdAssets = new List<Object>();
        private readonly List<GameObject> createdSceneObjects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = createdSceneObjects.Count - 1; i >= 0; i--)
            {
                if (createdSceneObjects[i] != null)
                {
                    Object.DestroyImmediate(createdSceneObjects[i]);
                }
            }

            createdSceneObjects.Clear();

            for (int i = createdAssets.Count - 1; i >= 0; i--)
            {
                if (createdAssets[i] != null)
                {
                    Object.DestroyImmediate(createdAssets[i]);
                }
            }

            createdAssets.Clear();
        }

        [Test]
        public void AnalyzeConnections_AdjacentRoomsWithAlignedDoors_ConnectsRooms()
        {
            RRSRoomRoot roomA = CreateTestRoom("RoomA", 4f, 4f);
            RRSRoomRoot roomB = CreateTestRoom("RoomB", 4f, 4f);
            roomB.transform.position = new Vector3(4.2f, 0f, 0f); // shared wall thickness ~0.2m

            roomA.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.East, 0f, 1.0f, 2.1f));
            roomB.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.West, 0f, 1.0f, 2.1f));

            RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(new[] { roomA, roomB });

            Assert.AreEqual(2, graph.TotalRoomCount);
            Assert.AreEqual(2, graph.ConnectedRoomCount);
            Assert.AreEqual(0, graph.UnconnectedRoomCount);
            Assert.AreEqual(1, graph.Connections.Count);
            Assert.AreEqual(0, graph.UnmatchedDoors.Count);
        }

        [Test]
        public void AnalyzeConnections_RotatedRoomsWithCompatibleDoors_ConnectsRooms()
        {
            RRSRoomRoot roomA = CreateTestRoom("RotA", 4f, 4f);
            RRSRoomRoot roomB = CreateTestRoom("RotB", 4f, 4f);

            // Rotate RoomA 90 deg so its North (+Z) wall now faces East (+X) in world space.
            roomA.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            roomA.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f));

            // Place RoomB to the East (+X) with its West (-X) door facing RoomA.
            roomB.transform.position = new Vector3(4.2f, 0f, 0f);
            roomB.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.West, 0f, 1.0f, 2.1f));

            RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(new[] { roomA, roomB });

            Assert.AreEqual(1, graph.Connections.Count);
            Assert.AreEqual(2, graph.ConnectedRoomCount);
        }

        [Test]
        public void AnalyzeConnections_IncompatibleOrientations_DoesNotConnect()
        {
            RRSRoomRoot roomA = CreateTestRoom("SameFaceA", 4f, 4f);
            RRSRoomRoot roomB = CreateTestRoom("SameFaceB", 4f, 4f);
            roomB.transform.position = new Vector3(0.3f, 0f, 0f);

            // Both doors face North (+Z) — parallel, not opposite!
            roomA.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f));
            roomB.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f));

            RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(new[] { roomA, roomB });

            Assert.AreEqual(0, graph.Connections.Count);
            Assert.AreEqual(2, graph.UnmatchedDoors.Count);
            Assert.AreEqual(2, graph.IsolatedRooms.Count);
        }

        [Test]
        public void AnalyzeConnections_DoorsTooFarApart_ReportsUnmatchedAndIsolated()
        {
            RRSRoomRoot roomA = CreateTestRoom("FarA", 4f, 4f);
            RRSRoomRoot roomB = CreateTestRoom("FarB", 4f, 4f);
            roomB.transform.position = new Vector3(8.0f, 0f, 0f);

            roomA.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.East, 0f, 1.0f, 2.1f));
            roomB.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.West, 0f, 1.0f, 2.1f));

            RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(new[] { roomA, roomB });

            Assert.AreEqual(0, graph.Connections.Count);
            Assert.AreEqual(2, graph.UnmatchedDoors.Count);
            Assert.AreEqual(2, graph.IsolatedRooms.Count);
        }

        [Test]
        public void AnalyzeConnections_PartiallyAlignedWithinTolerance_ConnectsRooms()
        {
            RRSRoomRoot roomA = CreateTestRoom("PartialA", 4f, 4f);
            RRSRoomRoot roomB = CreateTestRoom("PartialB", 4f, 4f);
            roomB.transform.position = new Vector3(4.2f, 0f, 0f);

            // Offset laterally by 0.4m with 1.0m wide doors -> 0.6m overlap (>= 0.30m min overlap)
            roomA.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.East, 0f, 1.0f, 2.1f));
            roomB.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.West, 0.4f, 1.0f, 2.1f));

            RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(new[] { roomA, roomB });

            Assert.AreEqual(1, graph.Connections.Count);
            Assert.That(graph.Connections[0].HorizontalOverlap, Is.EqualTo(0.6f).Within(0.02f));
        }

        [Test]
        public void AnalyzeConnections_WindowsAreIgnored_DoesNotConnect()
        {
            RRSRoomRoot roomA = CreateTestRoom("WinA", 4f, 4f);
            RRSRoomRoot roomB = CreateTestRoom("WinB", 4f, 4f);
            roomB.transform.position = new Vector3(4.2f, 0f, 0f);

            roomA.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.East, 0f, 1.2f, 1.2f, 1.0f));
            roomB.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.West, 0f, 1.2f, 1.2f, 1.0f));

            RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(new[] { roomA, roomB });

            Assert.AreEqual(0, graph.Connections.Count);
            Assert.AreEqual(0, graph.UnmatchedDoors.Count);
            Assert.AreEqual(2, graph.IsolatedRooms.Count);
        }

        [Test]
        public void AnalyzeConnections_RoomsWithoutOpenings_ReportsIsolatedRoomsAsWarnings()
        {
            RRSRoomRoot roomA = CreateTestRoom("StoreRoom", 3f, 3f);

            RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(new[] { roomA });

            Assert.AreEqual(1, graph.TotalRoomCount);
            Assert.AreEqual(1, graph.IsolatedRooms.Count);
            Assert.IsTrue(graph.Warnings.Any(w =>
                w.Severity == ConnectivityWarningSeverity.Warning &&
                w.RoomRoot == roomA));
        }

        [Test]
        public void AnalyzeConnections_AmbiguousCandidates_FlagsAmbiguity()
        {
            RRSRoomRoot roomA = CreateTestRoom("Hall", 6f, 4f);
            RRSRoomRoot roomB = CreateTestRoom("Side1", 4f, 4f);
            RRSRoomRoot roomC = CreateTestRoom("Side2", 4f, 4f);

            roomA.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.East, 0f, 1.2f, 2.1f));
            roomB.transform.position = new Vector3(5.2f, 0f, 0.25f);
            roomB.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.West, 0f, 1.0f, 2.1f));

            roomC.transform.position = new Vector3(5.3f, 0f, -0.25f);
            roomC.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.West, 0f, 1.0f, 2.1f));

            RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(new[] { roomA, roomB, roomC });

            Assert.AreEqual(1, graph.Connections.Count);
            Assert.IsTrue(graph.Connections[0].IsAmbiguous);
            Assert.IsTrue(graph.Warnings.Any(w => w.Severity == ConnectivityWarningSeverity.Warning && w.Message.Contains("candidates")));
        }

        [Test]
        public void AnalyzeConnections_MultipleRoomsChain_BuildsFullGraph()
        {
            RRSRoomRoot r1 = CreateTestRoom("Chain1", 4f, 4f);
            RRSRoomRoot r2 = CreateTestRoom("Chain2", 4f, 4f);
            RRSRoomRoot r3 = CreateTestRoom("Chain3", 4f, 4f);

            r2.transform.position = new Vector3(4.2f, 0f, 0f);
            r3.transform.position = new Vector3(8.4f, 0f, 0f);

            r1.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.East, 0f, 1.0f, 2.1f));
            r2.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.West, 0f, 1.0f, 2.1f));
            r2.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.East, 0f, 1.0f, 2.1f));
            r3.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.West, 0f, 1.0f, 2.1f));

            RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(new[] { r1, r2, r3 });

            Assert.AreEqual(3, graph.ConnectedRoomCount);
            Assert.AreEqual(2, graph.Connections.Count);
            Assert.AreEqual(0, graph.IsolatedRooms.Count);
        }

        [Test]
        public void AnalyzeConnections_MissingRoomDefinition_HandlesGracefullyWithWarning()
        {
            var go = new GameObject("RRS_Room_MissingDef");
            createdSceneObjects.Add(go);
            RRSRoomRoot invalid = go.AddComponent<RRSRoomRoot>();

            RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(new[] { invalid });

            Assert.AreEqual(1, graph.TotalRoomCount);
            Assert.AreEqual(1, graph.IsolatedRooms.Count);
            Assert.IsTrue(graph.Warnings.Any(w => w.Message.Contains("no RoomDefinition")));
        }

        [Test]
        public void AnalyzeConnections_RoomTransformChange_UpdatesDetection()
        {
            RRSRoomRoot roomA = CreateTestRoom("MoveA", 4f, 4f);
            RRSRoomRoot roomB = CreateTestRoom("MoveB", 4f, 4f);
            roomB.transform.position = new Vector3(10f, 0f, 0f);

            roomA.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.East, 0f, 1.0f, 2.1f));
            roomB.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.West, 0f, 1.0f, 2.1f));

            RoomConnectivityGraph disconnected = RRSRoomConnectivityUtility.AnalyzeConnections(new[] { roomA, roomB });
            Assert.AreEqual(0, disconnected.Connections.Count);

            // Move RoomB adjacent to RoomA.
            roomB.transform.position = new Vector3(4.2f, 0f, 0f);
            RoomConnectivityGraph connected = RRSRoomConnectivityUtility.AnalyzeConnections(new[] { roomA, roomB });
            Assert.AreEqual(1, connected.Connections.Count);
        }

        private RRSRoomRoot CreateTestRoom(string roomName, float width, float length)
        {
            RoomDefinition def = ScriptableObject.CreateInstance<RoomDefinition>();
            def.name = roomName;
            def.RoomName = roomName;
            def.Width = width;
            def.Length = length;
            def.EnsureRoomId();
            createdAssets.Add(def);

            RoomRootResult result = RoomRootManager.CreateRoomInScene(def, SceneManager.GetActiveScene(), selectInEditor: false);
            Assert.IsTrue(result.Success);
            createdSceneObjects.Add(result.RoomRoot.gameObject);
            return result.RoomRoot;
        }
    }
}
