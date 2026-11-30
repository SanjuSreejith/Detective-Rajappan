using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RoomFloorGeneratorTests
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
            string roomName = "Dining Room",
            float width = 6.0f,
            float length = 4.5f,
            float floorThickness = 0.15f)
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.RoomName = roomName;
            room.Width = width;
            room.Length = length;
            room.FloorThickness = floorThickness;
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
        public void GenerateFloor_ValidRoom_CreatesFloorWithCorrectDimensionsPositionNormalsAndUVs()
        {
            RoomDefinition room = CreateTestRoom("Hall", width: 6.0f, length: 4.5f, floorThickness: 0.15f);
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            FloorGenerationResult result = RoomFloorGenerator.GenerateFloor(room, testScene);

            Assert.IsTrue(result.Success);
            Assert.IsFalse(result.ReplacedExisting);
            Assert.IsNotNull(result.FloorObject);

            Transform floorContainer = root.GeneratedStructureRoot.Find(RoomFloorGenerator.GeneratedFloorContainerName);
            Assert.IsNotNull(floorContainer);
            Assert.AreEqual(Vector3.zero, floorContainer.localPosition);

            Transform floorTransform = floorContainer.Find(RoomFloorGenerator.FloorObjectName);
            Assert.IsNotNull(floorTransform);
            Assert.AreSame(result.FloorObject.transform, floorTransform);
            Assert.AreEqual(Vector3.zero, floorTransform.localPosition);
            Assert.AreEqual(Vector3.one, floorTransform.localScale);

            MeshFilter mf = floorTransform.GetComponent<MeshFilter>();
            Assert.IsNotNull(mf);
            Assert.IsNotNull(mf.sharedMesh);

            Bounds bounds = mf.sharedMesh.bounds;
            Assert.AreEqual(0f, bounds.center.x, 0.0001f);
            Assert.AreEqual(-0.075f, bounds.center.y, 0.0001f);
            Assert.AreEqual(0f, bounds.center.z, 0.0001f);
            Assert.AreEqual(6.0f, bounds.size.x, 0.0001f);
            Assert.AreEqual(0.15f, bounds.size.y, 0.0001f);
            Assert.AreEqual(4.5f, bounds.size.z, 0.0001f);
            Assert.AreEqual(0f, bounds.max.y, 0.0001f, "Floor top surface must sit at local Y = 0.");

            // Verify top quad winding produces upward (+Y) geometric normal and world-meter UVs.
            Vector3[] verts = mf.sharedMesh.vertices;
            Vector2[] uvs = mf.sharedMesh.uv;
            int[] tris = mf.sharedMesh.triangles;
            Vector3 topGeoNormal = Vector3.Cross(verts[tris[1]] - verts[tris[0]], verts[tris[2]] - verts[tris[0]]);
            Assert.Greater(topGeoNormal.y, 0f);
            Assert.AreEqual(new Vector2(6.0f, 4.5f), uvs[2]);

            BoxCollider boxCollider = floorTransform.GetComponent<BoxCollider>();
            Assert.IsNotNull(boxCollider);
            Assert.AreEqual(new Vector3(0f, -0.075f, 0f), boxCollider.center);
            Assert.AreEqual(new Vector3(6.0f, 0.15f, 4.5f), boxCollider.size);
        }

        [Test]
        public void GenerateFloor_AssignsConfiguredMaterialOrNeutralFallback()
        {
            RoomDefinition roomWithoutMat = CreateTestRoom("FallbackFloorRoom");
            CreateTrackedRoomRoot(roomWithoutMat);

            FloorGenerationResult fallbackResult = RoomFloorGenerator.GenerateFloor(roomWithoutMat, testScene);
            Assert.IsTrue(fallbackResult.Success);
            Assert.IsTrue(fallbackResult.UsedFallbackMaterial);
            Assert.IsNotNull(fallbackResult.FloorObject.GetComponent<MeshRenderer>().sharedMaterial);

            Material customMat = CreateTestMaterial();
            roomWithoutMat.FloorMaterial = customMat;
            FloorGenerationResult customResult = RoomFloorGenerator.GenerateFloor(roomWithoutMat, testScene);
            Assert.IsTrue(customResult.Success);
            Assert.IsFalse(customResult.UsedFallbackMaterial);
            Assert.AreSame(customMat, customResult.FloorObject.GetComponent<MeshRenderer>().sharedMaterial);
        }

        [Test]
        public void GenerateFloor_Regenerate_ReplacesWithoutDuplicatesAndPreservesManualContainers()
        {
            RoomDefinition room = CreateTestRoom("Study", width: 4f, length: 3f, floorThickness: 0.1f);
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            var manualChair = new GameObject("TestChair");
            manualChair.transform.SetParent(root.ManualFurnitureRoot, false);
            manualChair.transform.localPosition = new Vector3(1f, 0f, -1f);

            var manualClue = new GameObject("TestClue");
            manualClue.transform.SetParent(root.ManualCluesRoot, false);

            var otherStructureMarker = new GameObject("OtherStructurePlaceholder");
            otherStructureMarker.transform.SetParent(root.GeneratedStructureRoot, false);

            FloorGenerationResult first = RoomFloorGenerator.GenerateFloor(room, testScene);
            Assert.IsTrue(first.Success);

            room.Width = 7f;
            room.Length = 5f;
            FloorGenerationResult second = RoomFloorGenerator.GenerateFloor(room, testScene);

            Assert.IsTrue(second.Success);
            Assert.IsTrue(second.ReplacedExisting);
            Assert.AreEqual(2, root.GeneratedStructureRoot.childCount);
            Assert.IsNotNull(root.GeneratedStructureRoot.Find("OtherStructurePlaceholder"));
            Assert.AreEqual(7f, second.FloorObject.GetComponent<MeshFilter>().sharedMesh.bounds.size.x, 0.0001f);
            Assert.AreEqual(5f, second.FloorObject.GetComponent<MeshFilter>().sharedMesh.bounds.size.z, 0.0001f);

            Assert.AreSame(manualChair.transform, root.ManualFurnitureRoot.Find("TestChair"));
            Assert.AreEqual(new Vector3(1f, 0f, -1f), manualChair.transform.localPosition);
            Assert.AreSame(manualClue.transform, root.ManualCluesRoot.Find("TestClue"));
        }

        [Test]
        public void GenerateFloor_MissingRoomRoot_FailsWithoutCreatingRoot()
        {
            RoomDefinition room = CreateTestRoom("UnplacedRoom");
            int initialCount = testScene.GetRootGameObjects().Length;

            FloorGenerationResult result = RoomFloorGenerator.GenerateFloor(room, testScene);

            Assert.IsFalse(result.Success);
            Assert.IsNull(result.FloorObject);
            Assert.AreEqual(initialCount, testScene.GetRootGameObjects().Length);
        }

        [Test]
        public void GenerateFloor_NullOrInvalidRoom_ReturnsFailure()
        {
            FloorGenerationResult nullResult = RoomFloorGenerator.GenerateFloor((RoomDefinition)null, testScene);
            Assert.IsFalse(nullResult.Success);

            RoomDefinition invalidRoom = CreateTestRoom("InvalidRoom", width: 0f, length: 4f, floorThickness: 0.1f);
            CreateTrackedRoomRoot(invalidRoom);

            FloorGenerationResult invalidResult = RoomFloorGenerator.GenerateFloor(invalidRoom, testScene);
            Assert.IsFalse(invalidResult.Success);
            Assert.IsNull(invalidResult.FloorObject);
        }

        [Test]
        public void GenerateFloor_Undo_RemovesFirstFloorAndRestoresPreviousOnRegeneration()
        {
            RoomDefinition room = CreateTestRoom("UndoFloorRoom", width: 4f, length: 4f, floorThickness: 0.1f);
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            FloorGenerationResult first = RoomFloorGenerator.GenerateFloor(room, testScene);
            Assert.IsTrue(first.Success);

            room.Width = 8f;
            FloorGenerationResult second = RoomFloorGenerator.GenerateFloor(room, testScene);
            Assert.IsTrue(second.Success);
            Assert.AreEqual(8f, root.GeneratedStructureRoot.Find(RoomFloorGenerator.GeneratedFloorContainerName)
                .Find(RoomFloorGenerator.FloorObjectName).GetComponent<MeshFilter>().sharedMesh.bounds.size.x, 0.0001f);

            // Undo regeneration -> restores 4m floor.
            Undo.PerformUndo();
            Transform restoredFloor = root.GeneratedStructureRoot
                .Find(RoomFloorGenerator.GeneratedFloorContainerName)
                ?.Find(RoomFloorGenerator.FloorObjectName);
            Assert.IsNotNull(restoredFloor);
            Assert.AreEqual(4f, restoredFloor.GetComponent<MeshFilter>().sharedMesh.bounds.size.x, 0.0001f);

            // Undo initial generation -> removes floor container completely.
            Undo.PerformUndo();
            Assert.IsNull(root.GeneratedStructureRoot.Find(RoomFloorGenerator.GeneratedFloorContainerName));
        }
    }
}
