using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RoomDoorGeneratorTests
    {
        private readonly List<Object> createdAssets = new List<Object>();
        private readonly List<GameObject> createdSceneObjects = new List<GameObject>();
        private Scene testScene;

        [SetUp]
        public void SetUp()
        {
            testScene = SceneManager.GetActiveScene();
        }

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

        private RoomDefinition CreateTestRoom(
            string roomName = "DoorTestRoom",
            float width = 6.0f,
            float length = 4.0f,
            float wallHeight = 3.0f,
            float wallThickness = 0.2f)
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.RoomName = roomName;
            room.Width = width;
            room.Length = length;
            room.WallHeight = wallHeight;
            room.WallThickness = wallThickness;
            createdAssets.Add(room);
            return room;
        }

        private RRSRoomRoot CreateTrackedRoomRoot(RoomDefinition room)
        {
            RoomRootResult result = RoomRootManager.CreateRoomInScene(room, testScene, selectInEditor: false);
            Assert.IsTrue(result.Success);
            createdSceneObjects.Add(result.RoomRoot.gameObject);
            return result.RoomRoot;
        }

        /// <summary>
        /// Creates a bottom-center-pivoted door template GameObject with exact dimensions.
        /// </summary>
        private GameObject CreateDoorTemplate(string name, float width = 1.0f, float height = 2.1f, float depth = 0.1f)
        {
            var root = new GameObject(name);
            var meshGo = new GameObject("DoorMesh");
            meshGo.transform.SetParent(root.transform, false);
            var mf = meshGo.AddComponent<MeshFilter>();
            mf.sharedMesh = RRSBoxMeshBuilder.BuildBoxMesh(
                new Vector3(width, height, depth),
                new Vector3(0f, height * 0.5f, 0f),
                name + "_Mesh");
            meshGo.AddComponent<MeshRenderer>();

            createdSceneObjects.Add(root);
            return root;
        }

        [Test]
        public void GenerateDoors_AllFourWalls_PlacesWithExactPositionsOffsetsAndInwardRotations()
        {
            RoomDefinition room = CreateTestRoom("FourWallDoors", width: 6.0f, length: 4.0f, wallHeight: 3.0f, wallThickness: 0.2f);
            GameObject doorTemplate = CreateDoorTemplate("StandardDoor");

            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, horizontalOffset: 0.5f, width: 1.0f, height: 2.1f, verticalOffset: 0f, openingId: "D_N") { Prefab = doorTemplate });
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.South, horizontalOffset: -0.5f, width: 1.0f, height: 2.1f, verticalOffset: 0f, openingId: "D_S") { Prefab = doorTemplate });
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.East, horizontalOffset: 0.25f, width: 1.0f, height: 2.1f, verticalOffset: 0.1f, openingId: "D_E") { Prefab = doorTemplate });
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.West, horizontalOffset: -0.25f, width: 1.0f, height: 2.1f, verticalOffset: 0f, openingId: "D_W") { Prefab = doorTemplate, FlipFacing = true });

            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            DoorGenerationResult result = RoomDoorGenerator.GenerateDoors(room, testScene);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(4, result.PlacedCount);
            Assert.AreEqual(0, result.SkippedCount);

            Transform doorsContainer = root.GeneratedStructureRoot.Find(RoomDoorGenerator.GeneratedDoorsContainerName);
            Assert.IsNotNull(doorsContainer);
            Assert.AreEqual(4, doorsContainer.childCount);

            AssertDoorTransform(doorsContainer, "Door_D_N", new Vector3(0.5f, 0f, 2.1f), Vector3.back);
            AssertDoorTransform(doorsContainer, "Door_D_S", new Vector3(-0.5f, 0f, -2.1f), Vector3.forward);
            AssertDoorTransform(doorsContainer, "Door_D_E", new Vector3(3.1f, 0.1f, 0.25f), Vector3.left);
            AssertDoorTransform(doorsContainer, "Door_D_W", new Vector3(-3.1f, 0f, -0.25f), Vector3.left); // West inward (+X) flipped -> -X
        }

        private static void AssertDoorTransform(
            Transform doorsContainer,
            string doorName,
            Vector3 expectedLocalPos,
            Vector3 expectedLocalForward)
        {
            Transform door = doorsContainer.Find(doorName);
            Assert.IsNotNull(door, $"Missing '{doorName}'.");
            Assert.AreEqual(expectedLocalPos.x, door.localPosition.x, 0.0001f);
            Assert.AreEqual(expectedLocalPos.y, door.localPosition.y, 0.0001f);
            Assert.AreEqual(expectedLocalPos.z, door.localPosition.z, 0.0001f);

            Vector3 forward = door.localRotation * Vector3.forward;
            Assert.AreEqual(expectedLocalForward.x, forward.x, 0.001f);
            Assert.AreEqual(expectedLocalForward.y, forward.y, 0.001f);
            Assert.AreEqual(expectedLocalForward.z, forward.z, 0.001f);
        }

        [Test]
        public void GenerateDoors_IgnoresWindowOpeningsAndSkipsMissingPrefabsWithWarning()
        {
            RoomDefinition room = CreateTestRoom("MixedOpenings");
            GameObject doorTemplate = CreateDoorTemplate("ValidDoor");

            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, -1.2f, 1.0f, 2.1f, 0f, "D_Valid") { Prefab = doorTemplate });
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 1.2f, 1.0f, 2.1f, 0f, "D_Missing") { Prefab = null });
            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.South, 0f, 1.2f, 1.2f, 0.9f, "W_Ignored") { Prefab = doorTemplate });
            CreateTrackedRoomRoot(room);

            DoorGenerationResult result = RoomDoorGenerator.GenerateDoors(room, testScene);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(1, result.PlacedCount);
            Assert.AreEqual(1, result.SkippedCount);
            Assert.AreEqual(1, result.Warnings.Count);
            Assert.IsNotNull(result.DoorsContainer.transform.Find("Door_D_Valid"));
            Assert.IsNull(result.DoorsContainer.transform.Find("Door_D_Missing"));
            Assert.IsNull(result.DoorsContainer.transform.Find("Door_W_Ignored"));
        }

        [Test]
        public void GenerateDoors_IncompatiblePrefabDimensions_EmitsWarningWithoutDistortingPrefab()
        {
            RoomDefinition room = CreateTestRoom("MismatchRoom");
            GameObject oversizedDoor = CreateDoorTemplate("OversizedDoor", width: 2.0f, height: 2.5f);
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f, 0f, "D_Mismatch") { Prefab = oversizedDoor });
            CreateTrackedRoomRoot(room);

            DoorGenerationResult result = RoomDoorGenerator.GenerateDoors(room, testScene);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(1, result.PlacedCount);
            Assert.GreaterOrEqual(result.Warnings.Count, 1);

            Transform placedWrapper = result.DoorsContainer.transform.Find("Door_D_Mismatch");
            Assert.AreEqual(Vector3.one, placedWrapper.GetChild(0).localScale);
        }

        [Test]
        public void GenerateDoors_RegenerateAndUndo_PreservesShellAndManualContainers()
        {
            RoomDefinition room = CreateTestRoom("DoorRegenRoom");
            GameObject doorTemplate = CreateDoorTemplate("DoorA");
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f, 0f, "D1") { Prefab = doorTemplate });

            RRSRoomRoot root = CreateTrackedRoomRoot(room);
            RoomShellGenerationResult shell = RoomShellGenerator.GenerateRoomShell(room, testScene);
            Assert.IsTrue(shell.Success);

            var manualFurniture = new GameObject("Chair");
            manualFurniture.transform.SetParent(root.ManualFurnitureRoot, false);

            DoorGenerationResult first = RoomDoorGenerator.GenerateDoors(room, testScene);
            Assert.IsTrue(first.Success);
            Assert.AreEqual(1, first.PlacedCount);

            // Add a second door & regenerate.
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.South, 0f, 1.0f, 2.1f, 0f, "D2") { Prefab = doorTemplate });
            DoorGenerationResult second = RoomDoorGenerator.GenerateDoors(room, testScene);

            Assert.IsTrue(second.Success);
            Assert.IsTrue(second.ReplacedExisting);
            Assert.AreEqual(2, second.DoorsContainer.transform.childCount);
            Assert.AreSame(shell.FloorResult.FloorObject, root.GeneratedStructureRoot.Find(RoomFloorGenerator.GeneratedFloorContainerName).Find(RoomFloorGenerator.FloorObjectName).gameObject);
            Assert.IsNotNull(root.GeneratedStructureRoot.Find(RoomWallGenerator.GeneratedWallsContainerName));
            Assert.IsNotNull(root.GeneratedStructureRoot.Find(RoomCeilingGenerator.GeneratedCeilingContainerName));
            Assert.AreSame(manualFurniture.transform, root.ManualFurnitureRoot.Find("Chair"));

            // Undo regeneration -> restores 1 door.
            Undo.PerformUndo();
            Transform restoredDoors = root.GeneratedStructureRoot.Find(RoomDoorGenerator.GeneratedDoorsContainerName);
            Assert.IsNotNull(restoredDoors);
            Assert.AreEqual(1, restoredDoors.childCount);

            // Undo initial door generation -> removes _Generated_Doors.
            Undo.PerformUndo();
            Assert.IsNull(root.GeneratedStructureRoot.Find(RoomDoorGenerator.GeneratedDoorsContainerName));
        }

        [Test]
        public void GenerateDoors_MissingRootOrInvalidRoom_FailsCleanly()
        {
            RoomDefinition unplaced = CreateTestRoom("Unplaced");
            Assert.IsFalse(RoomDoorGenerator.GenerateDoors(unplaced, testScene).Success);

            RoomDefinition invalid = CreateTestRoom("Invalid", width: -2f);
            CreateTrackedRoomRoot(invalid);
            Assert.IsFalse(RoomDoorGenerator.GenerateDoors(invalid, testScene).Success);
            Assert.IsFalse(RoomDoorGenerator.GenerateDoors((RoomDefinition)null, testScene).Success);
        }
    }
}
