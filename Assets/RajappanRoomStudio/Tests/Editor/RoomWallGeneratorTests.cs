using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RoomWallGeneratorTests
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
            string roomName = "Living Room",
            float width = 6.0f,
            float length = 4.0f,
            float wallHeight = 3.2f,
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

        private Material CreateTestMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            createdAssets.Add(mat);
            return mat;
        }

        [Test]
        public void GenerateWalls_ValidRoom_CreatesFourWallsWithExactDimensionsAndPositions()
        {
            RoomDefinition room = CreateTestRoom("Living", width: 6.0f, length: 4.0f, wallHeight: 3.2f, wallThickness: 0.2f);
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            WallGenerationResult result = RoomWallGenerator.GenerateWalls(room, testScene);

            Assert.IsTrue(result.Success);
            Assert.IsFalse(result.ReplacedExisting);
            Assert.IsNotNull(result.WallsContainer);

            Transform wallsContainer = root.GeneratedStructureRoot.Find(RoomWallGenerator.GeneratedWallsContainerName);
            Assert.IsNotNull(wallsContainer);
            Assert.AreSame(result.WallsContainer.transform, wallsContainer);
            Assert.AreEqual(4, wallsContainer.childCount);

            // Interior footprint is 6 x 4; North/South span 6 + 2*0.2 = 6.4 along X; East/West span 4 along Z.
            AssertWall(wallsContainer, RoomWallGenerator.WallNorthName, new Vector3(0f, 0f, 2.1f), new Vector3(6.4f, 3.2f, 0.2f));
            AssertWall(wallsContainer, RoomWallGenerator.WallSouthName, new Vector3(0f, 0f, -2.1f), new Vector3(6.4f, 3.2f, 0.2f));
            AssertWall(wallsContainer, RoomWallGenerator.WallEastName, new Vector3(3.1f, 0f, 0f), new Vector3(0.2f, 3.2f, 4.0f));
            AssertWall(wallsContainer, RoomWallGenerator.WallWestName, new Vector3(-3.1f, 0f, 0f), new Vector3(0.2f, 3.2f, 4.0f));
        }

        private static void AssertWall(
            Transform wallsContainer,
            string wallName,
            Vector3 expectedLocalPos,
            Vector3 expectedSize)
        {
            Transform wall = wallsContainer.Find(wallName);
            Assert.IsNotNull(wall, $"Missing wall '{wallName}'.");
            Assert.AreEqual(expectedLocalPos.x, wall.localPosition.x, 0.0001f);
            Assert.AreEqual(expectedLocalPos.y, wall.localPosition.y, 0.0001f);
            Assert.AreEqual(expectedLocalPos.z, wall.localPosition.z, 0.0001f);

            MeshFilter mf = wall.GetComponent<MeshFilter>();
            Assert.IsNotNull(mf);
            Assert.IsNotNull(mf.sharedMesh);
            Bounds bounds = mf.sharedMesh.bounds;
            Assert.AreEqual(0f, bounds.min.y, 0.0001f, $"{wallName} must start at Y = 0.");
            Assert.AreEqual(expectedSize.y, bounds.max.y, 0.0001f, $"{wallName} must extend to WallHeight.");
            Assert.AreEqual(expectedSize.x, bounds.size.x, 0.0001f);
            Assert.AreEqual(expectedSize.y, bounds.size.y, 0.0001f);
            Assert.AreEqual(expectedSize.z, bounds.size.z, 0.0001f);

            BoxCollider collider = wall.GetComponent<BoxCollider>();
            Assert.IsNotNull(collider);
            Assert.AreEqual(expectedSize.x, collider.size.x, 0.0001f);
            Assert.AreEqual(expectedSize.y, collider.size.y, 0.0001f);
            Assert.AreEqual(expectedSize.z, collider.size.z, 0.0001f);
        }

        [Test]
        public void GenerateWalls_AssignsConfiguredMaterialOrNeutralFallback()
        {
            RoomDefinition room = CreateTestRoom("FallbackWallRoom");
            CreateTrackedRoomRoot(room);

            WallGenerationResult fallbackResult = RoomWallGenerator.GenerateWalls(room, testScene);
            Assert.IsTrue(fallbackResult.Success);
            Assert.IsTrue(fallbackResult.UsedFallbackMaterial);
            Transform northWall = fallbackResult.WallsContainer.transform.Find(RoomWallGenerator.WallNorthName);
            Assert.IsNotNull(northWall.GetComponent<MeshRenderer>().sharedMaterial);

            Material customMat = CreateTestMaterial();
            room.WallMaterial = customMat;
            WallGenerationResult customResult = RoomWallGenerator.GenerateWalls(room, testScene);
            Assert.IsTrue(customResult.Success);
            Assert.IsFalse(customResult.UsedFallbackMaterial);
            for (int i = 0; i < customResult.WallsContainer.transform.childCount; i++)
            {
                MeshRenderer renderer = customResult.WallsContainer.transform.GetChild(i).GetComponent<MeshRenderer>();
                Assert.AreSame(customMat, renderer.sharedMaterial);
            }
        }

        [Test]
        public void GenerateWalls_Regenerate_ReplacesWithoutDuplicatesAndPreservesFloorAndManualContainers()
        {
            RoomDefinition room = CreateTestRoom("Bedroom", width: 5f, length: 4f, wallHeight: 3f, wallThickness: 0.2f);
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            FloorGenerationResult floorResult = RoomFloorGenerator.GenerateFloor(room, testScene);
            Assert.IsTrue(floorResult.Success);
            GameObject originalFloor = floorResult.FloorObject;

            var manualProp = new GameObject("BrassLamp");
            manualProp.transform.SetParent(root.ManualPropsRoot, false);
            manualProp.transform.localPosition = new Vector3(-1f, 0.8f, 0.5f);

            WallGenerationResult first = RoomWallGenerator.GenerateWalls(room, testScene);
            Assert.IsTrue(first.Success);

            room.Width = 7f;
            room.WallHeight = 3.5f;
            WallGenerationResult second = RoomWallGenerator.GenerateWalls(room, testScene);

            Assert.IsTrue(second.Success);
            Assert.IsTrue(second.ReplacedExisting);
            Assert.AreEqual(2, root.GeneratedStructureRoot.childCount);
            Assert.AreEqual(4, second.WallsContainer.transform.childCount);
            Assert.AreSame(originalFloor, root.GeneratedStructureRoot.Find(RoomFloorGenerator.GeneratedFloorContainerName).Find(RoomFloorGenerator.FloorObjectName).gameObject);
            Assert.AreSame(manualProp.transform, root.ManualPropsRoot.Find("BrassLamp"));
            Assert.AreEqual(new Vector3(-1f, 0.8f, 0.5f), manualProp.transform.localPosition);

            Transform updatedNorth = second.WallsContainer.transform.Find(RoomWallGenerator.WallNorthName);
            Assert.AreEqual(7.4f, updatedNorth.GetComponent<MeshFilter>().sharedMesh.bounds.size.x, 0.0001f);
            Assert.AreEqual(3.5f, updatedNorth.GetComponent<MeshFilter>().sharedMesh.bounds.size.y, 0.0001f);
        }

        [Test]
        public void GenerateWalls_MissingRoomRoot_FailsWithoutCreatingRoot()
        {
            RoomDefinition room = CreateTestRoom("MissingRootRoom");
            int initialCount = testScene.GetRootGameObjects().Length;

            WallGenerationResult result = RoomWallGenerator.GenerateWalls(room, testScene);

            Assert.IsFalse(result.Success);
            Assert.IsNull(result.WallsContainer);
            Assert.AreEqual(initialCount, testScene.GetRootGameObjects().Length);
        }

        [Test]
        public void GenerateWalls_NullOrInvalidRoom_ReturnsFailure()
        {
            WallGenerationResult nullResult = RoomWallGenerator.GenerateWalls((RoomDefinition)null, testScene);
            Assert.IsFalse(nullResult.Success);

            RoomDefinition invalidRoom = CreateTestRoom("InvalidWallsRoom", width: 5f, length: 4f, wallHeight: 0f, wallThickness: -0.2f);
            CreateTrackedRoomRoot(invalidRoom);

            WallGenerationResult invalidResult = RoomWallGenerator.GenerateWalls(invalidRoom, testScene);
            Assert.IsFalse(invalidResult.Success);
            Assert.IsNull(invalidResult.WallsContainer);
        }

        [Test]
        public void GenerateWalls_Undo_RemovesFirstWallsAndRestoresPreviousOnRegeneration()
        {
            RoomDefinition room = CreateTestRoom("UndoWallRoom", width: 4f, length: 4f, wallHeight: 3f, wallThickness: 0.2f);
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            WallGenerationResult first = RoomWallGenerator.GenerateWalls(room, testScene);
            Assert.IsTrue(first.Success);

            room.WallHeight = 4.5f;
            WallGenerationResult second = RoomWallGenerator.GenerateWalls(room, testScene);
            Assert.IsTrue(second.Success);
            Assert.AreEqual(4.5f, root.GeneratedStructureRoot
                .Find(RoomWallGenerator.GeneratedWallsContainerName)
                .Find(RoomWallGenerator.WallNorthName)
                .GetComponent<MeshFilter>().sharedMesh.bounds.size.y, 0.0001f);

            // Undo regeneration -> restores 3.0m walls.
            Undo.PerformUndo();
            Transform restoredNorth = root.GeneratedStructureRoot
                .Find(RoomWallGenerator.GeneratedWallsContainerName)
                ?.Find(RoomWallGenerator.WallNorthName);
            Assert.IsNotNull(restoredNorth);
            Assert.AreEqual(3.0f, restoredNorth.GetComponent<MeshFilter>().sharedMesh.bounds.size.y, 0.0001f);

            // Undo initial generation -> removes _Generated_Walls completely.
            Undo.PerformUndo();
            Assert.IsNull(root.GeneratedStructureRoot.Find(RoomWallGenerator.GeneratedWallsContainerName));
        }
    }
}
