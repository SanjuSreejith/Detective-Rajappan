using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RoomCeilingAndShellTests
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
            string roomName = "Formal Room",
            float width = 6.0f,
            float length = 4.0f,
            float wallHeight = 3.0f,
            float wallThickness = 0.2f,
            bool generateCeiling = true)
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.RoomName = roomName;
            room.Width = width;
            room.Length = length;
            room.WallHeight = wallHeight;
            room.WallThickness = wallThickness;
            room.GenerateCeiling = generateCeiling;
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
        public void GenerateCeiling_WhenEnabled_CreatesCeilingAtWallHeightWithPerimeterAlignment()
        {
            RoomDefinition room = CreateTestRoom("Guest", width: 5.0f, length: 4.0f, wallHeight: 3.2f, wallThickness: 0.25f, generateCeiling: true);
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            CeilingGenerationResult result = RoomCeilingGenerator.GenerateCeiling(room, testScene);

            Assert.IsTrue(result.Success);
            Assert.IsTrue(result.Generated);
            Assert.IsNotNull(result.CeilingObject);

            Transform ceilingContainer = root.GeneratedStructureRoot.Find(RoomCeilingGenerator.GeneratedCeilingContainerName);
            Assert.IsNotNull(ceilingContainer);

            Transform ceilingTransform = ceilingContainer.Find(RoomCeilingGenerator.CeilingObjectName);
            Assert.IsNotNull(ceilingTransform);
            Assert.AreEqual(new Vector3(0f, 3.2f, 0f), ceilingTransform.localPosition);

            MeshFilter mf = ceilingTransform.GetComponent<MeshFilter>();
            Assert.IsNotNull(mf);
            Bounds bounds = mf.sharedMesh.bounds;
            Assert.AreEqual(5.5f, bounds.size.x, 0.0001f); // 5.0 + 2 * 0.25
            Assert.AreEqual(RoomCeilingGenerator.DefaultCeilingThickness, bounds.size.y, 0.0001f);
            Assert.AreEqual(4.5f, bounds.size.z, 0.0001f); // 4.0 + 2 * 0.25
            Assert.AreEqual(0f, bounds.min.y, 0.0001f);
        }

        [Test]
        public void GenerateCeiling_AssignsConfiguredMaterialOrFallback()
        {
            RoomDefinition room = CreateTestRoom("CeilingMatRoom");
            CreateTrackedRoomRoot(room);

            CeilingGenerationResult fallbackResult = RoomCeilingGenerator.GenerateCeiling(room, testScene);
            Assert.IsTrue(fallbackResult.Success);
            Assert.IsTrue(fallbackResult.UsedFallbackMaterial);
            Assert.IsNotNull(fallbackResult.CeilingObject.GetComponent<MeshRenderer>().sharedMaterial);

            Material customMat = CreateTestMaterial();
            room.CeilingMaterial = customMat;
            CeilingGenerationResult customResult = RoomCeilingGenerator.GenerateCeiling(room, testScene);
            Assert.IsTrue(customResult.Success);
            Assert.IsFalse(customResult.UsedFallbackMaterial);
            Assert.AreSame(customMat, customResult.CeilingObject.GetComponent<MeshRenderer>().sharedMaterial);
        }

        [Test]
        public void GenerateCeiling_WhenDisabled_RemovesExistingCeilingWithoutTouchingManualObjects()
        {
            RoomDefinition room = CreateTestRoom("ToggleCeilingRoom", generateCeiling: true);
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            var manualLight = new GameObject("CeilingFan");
            manualLight.transform.SetParent(root.ManualLightingRoot, false);

            Assert.IsTrue(RoomCeilingGenerator.GenerateCeiling(room, testScene).Generated);
            Assert.IsNotNull(root.GeneratedStructureRoot.Find(RoomCeilingGenerator.GeneratedCeilingContainerName));

            room.GenerateCeiling = false;
            CeilingGenerationResult disabledResult = RoomCeilingGenerator.GenerateCeiling(room, testScene);

            Assert.IsTrue(disabledResult.Success);
            Assert.IsFalse(disabledResult.Generated);
            Assert.IsTrue(disabledResult.RemovedExisting);
            Assert.IsNull(root.GeneratedStructureRoot.Find(RoomCeilingGenerator.GeneratedCeilingContainerName));
            Assert.AreSame(manualLight.transform, root.ManualLightingRoot.Find("CeilingFan"));
        }

        [Test]
        public void GenerateRoomShell_GeneratesCompleteShellWithoutDuplicatesAndPreservesManualContainers()
        {
            RoomDefinition room = CreateTestRoom("MasterBedroom", width: 6f, length: 5f, wallHeight: 3f, wallThickness: 0.2f, generateCeiling: true);
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            var manualFurniture = new GameObject("TeakBed");
            manualFurniture.transform.SetParent(root.ManualFurnitureRoot, false);
            var manualClue = new GameObject("DiaryClue");
            manualClue.transform.SetParent(root.ManualCluesRoot, false);

            RoomShellGenerationResult first = RoomShellGenerator.GenerateRoomShell(room, testScene);
            Assert.IsTrue(first.Success);
            Assert.IsTrue(first.FloorResult.Success);
            Assert.IsTrue(first.WallResult.Success);
            Assert.IsTrue(first.CeilingResult.Success);
            Assert.AreEqual(3, root.GeneratedStructureRoot.childCount);

            // Regenerate with updated dimensions & ceiling disabled.
            room.Width = 7f;
            room.GenerateCeiling = false;
            RoomShellGenerationResult second = RoomShellGenerator.GenerateRoomShell(room, testScene);

            Assert.IsTrue(second.Success);
            Assert.AreEqual(2, root.GeneratedStructureRoot.childCount); // Floor + Walls only
            Assert.IsNotNull(root.GeneratedStructureRoot.Find(RoomFloorGenerator.GeneratedFloorContainerName));
            Assert.IsNotNull(root.GeneratedStructureRoot.Find(RoomWallGenerator.GeneratedWallsContainerName));
            Assert.IsNull(root.GeneratedStructureRoot.Find(RoomCeilingGenerator.GeneratedCeilingContainerName));

            Assert.AreEqual(7f, second.FloorResult.FloorObject.GetComponent<MeshFilter>().sharedMesh.bounds.size.x, 0.0001f);
            Assert.AreEqual(4, second.WallResult.WallsContainer.transform.childCount);
            Assert.AreSame(manualFurniture.transform, root.ManualFurnitureRoot.Find("TeakBed"));
            Assert.AreSame(manualClue.transform, root.ManualCluesRoot.Find("DiaryClue"));
        }

        [Test]
        public void GenerateRoomShell_SingleUndo_RestoresPreviousShellAndRemovesInitialShell()
        {
            RoomDefinition room = CreateTestRoom("UndoShellRoom", width: 4f, length: 4f, wallHeight: 3f, wallThickness: 0.2f, generateCeiling: true);
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            RoomShellGenerationResult first = RoomShellGenerator.GenerateRoomShell(room, testScene);
            Assert.IsTrue(first.Success);
            Assert.AreEqual(3, root.GeneratedStructureRoot.childCount);

            room.Width = 8f;
            room.GenerateCeiling = false;
            RoomShellGenerationResult second = RoomShellGenerator.GenerateRoomShell(room, testScene);
            Assert.IsTrue(second.Success);
            Assert.AreEqual(2, root.GeneratedStructureRoot.childCount);

            // Single Undo restores 4m shell + ceiling!
            Undo.PerformUndo();
            Assert.AreEqual(3, root.GeneratedStructureRoot.childCount);
            Transform restoredFloor = root.GeneratedStructureRoot.Find(RoomFloorGenerator.GeneratedFloorContainerName).Find(RoomFloorGenerator.FloorObjectName);
            Assert.AreEqual(4f, restoredFloor.GetComponent<MeshFilter>().sharedMesh.bounds.size.x, 0.0001f);
            Assert.IsNotNull(root.GeneratedStructureRoot.Find(RoomCeilingGenerator.GeneratedCeilingContainerName));

            // Second Undo removes entire initial shell!
            Undo.PerformUndo();
            Assert.AreEqual(0, root.GeneratedStructureRoot.childCount);
        }

        [Test]
        public void GenerateRoomShell_MissingRootOrInvalidRoom_FailsCleanly()
        {
            RoomDefinition unplacedRoom = CreateTestRoom("Unplaced");
            Assert.IsFalse(RoomShellGenerator.GenerateRoomShell(unplacedRoom, testScene).Success);

            RoomDefinition invalidRoom = CreateTestRoom("Invalid", width: -1f);
            CreateTrackedRoomRoot(invalidRoom);
            Assert.IsFalse(RoomShellGenerator.GenerateRoomShell(invalidRoom, testScene).Success);
            Assert.IsFalse(RoomShellGenerator.GenerateRoomShell((RoomDefinition)null, testScene).Success);
        }
    }
}
