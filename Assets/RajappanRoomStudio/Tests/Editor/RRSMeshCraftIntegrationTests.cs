#if RRS_HAS_MESHCRAFT
using System.Collections.Generic;
using MeshCraft;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSMeshCraftIntegrationTests
    {
        private readonly List<Object> createdAssets = new List<Object>();
        private readonly List<GameObject> createdSceneObjects = new List<GameObject>();
        private Scene testScene;
        private Object previousSelection;

        [SetUp]
        public void SetUp()
        {
            previousSelection = Selection.activeObject;
            testScene = SceneManager.GetActiveScene();
        }

        [TearDown]
        public void TearDown()
        {
            Selection.activeObject = previousSelection;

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

        private RoomDefinition CreateRoom(float width = 6f, float length = 4f)
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.RoomName = "MeshCraftRoom";
            room.Width = width;
            room.Length = length;
            createdAssets.Add(room);
            return room;
        }

        private RRSRoomRoot CreateTrackedRoot(RoomDefinition room)
        {
            RoomRootResult res = RoomRootManager.CreateRoomInScene(room, testScene, selectInEditor: false);
            Assert.IsTrue(res.Success);
            createdSceneObjects.Add(res.RoomRoot.gameObject);
            return res.RoomRoot;
        }

        [Test]
        public void CreateAndPlaceShape_PlacesMeshCraftShapeInRoomWithColliderAndSupportsUndoAndArrangement()
        {
            RoomDefinition room = CreateRoom(width: 6f, length: 4f);
            RRSRoomRoot root = CreateTrackedRoot(room);

            FurnitureActionResult result = RRSMeshCraftIntegration.CreateAndPlaceShape(
                root,
                MeshCraftShapeType.RoundedCube,
                width: 1.5f,
                height: 0.8f,
                depth: 0.9f,
                settings: null,
                selectInEditor: true);

            Assert.IsTrue(result.Success, result.Message);
            Assert.IsNotNull(result.TargetObject);
            Assert.AreSame(root.PlacedFurnitureRoot, result.TargetObject.transform.parent);
            Assert.IsNotNull(result.TargetObject.GetComponent<MeshCraftShape>());
            Assert.IsNotNull(result.TargetObject.GetComponent<MeshFilter>().sharedMesh);
            Assert.IsNotNull(result.TargetObject.GetComponent<BoxCollider>());
            Assert.IsTrue(RRSFurniturePlacementUtility.IsPlacedFurnitureInRoom(result.TargetObject, root));

            // Compatible with Phase 4D wall arrangement!
            Selection.objects = new Object[] { result.TargetObject };
            Assert.IsTrue(RRSFurnitureArrangementUtility.ArrangeSelectedAgainstWall(root, RoomWallSide.North, 0.1f, true).Success);
            Assert.AreEqual(1.45f, result.TargetObject.transform.localPosition.z, 0.01f); // 2.0 - 0.1 - 0.45

            // Undo arrangement -> Undo creation removes object cleanly.
            Undo.PerformUndo();
            Undo.PerformUndo();
            Assert.AreEqual(0, root.PlacedFurnitureRoot.childCount);
        }

        [Test]
        public void CreateAndPlaceShape_OversizedShape_RejectedCleanly()
        {
            RoomDefinition room = CreateRoom(width: 2f, length: 2f);
            RRSRoomRoot root = CreateTrackedRoot(room);

            FurnitureActionResult result = RRSMeshCraftIntegration.CreateAndPlaceShape(
                root,
                MeshCraftShapeType.Cube,
                width: 3.0f,
                height: 1.0f,
                depth: 1.0f,
                settings: null,
                selectInEditor: false);

            Assert.IsFalse(result.Success);
            Assert.IsNull(result.TargetObject);
        }

        [Test]
        public void AdoptSelectedIntoRoom_ParentsExternalMeshCraftShapeIntoPlacedFurniture()
        {
            RoomDefinition room = CreateRoom();
            RRSRoomRoot root = CreateTrackedRoot(room);

            var externalGo = new GameObject("ExternalMeshCraftPillar");
            externalGo.AddComponent<MeshFilter>();
            externalGo.AddComponent<MeshRenderer>();
            externalGo.AddComponent<MeshCraftShape>();
            createdSceneObjects.Add(externalGo);

            Selection.activeGameObject = externalGo;
            Assert.IsTrue(RRSMeshCraftIntegration.CanAdoptSelectedObject(root, out _));

            FurnitureActionResult adoptResult = RRSMeshCraftIntegration.AdoptSelectedIntoRoom(root);
            Assert.IsTrue(adoptResult.Success);
            Assert.AreSame(root.PlacedFurnitureRoot, externalGo.transform.parent);
            Assert.IsFalse(RRSMeshCraftIntegration.CanAdoptSelectedObject(root, out _));
        }

        [Test]
        public void GenerateRoomShell_WhenGenerateAsMeshCraftObjectsEnabled_AttachesMeshCraftShape()
        {
            RoomDefinition room = CreateRoom(width: 5f, length: 4f);
            room.GenerateCeiling = true;
            room.GenerateAsMeshCraftObjects = true;
            RRSRoomRoot root = CreateTrackedRoot(room);

            RoomShellGenerationResult shell = RoomShellGenerator.GenerateRoomShell(root);
            Assert.IsTrue(shell.Success);

            var floorShape = shell.FloorResult.FloorObject.GetComponent<MeshCraftShape>();
            Assert.IsNotNull(floorShape);
            Assert.AreEqual(MeshCraftUVProjection.Floor, floorShape.UVProjection);
            Assert.AreEqual(5f, floorShape.Parameters.Width, 0.001f);
            Assert.AreEqual(4f, floorShape.Parameters.Depth, 0.001f);

            Transform northWall = shell.WallResult.WallsContainer.transform.Find(RoomWallGenerator.WallNorthName);
            var wallShape = northWall.GetComponent<MeshCraftShape>();
            Assert.IsNotNull(wallShape);
            Assert.AreEqual(MeshCraftUVProjection.Wall, wallShape.UVProjection);
            Assert.AreEqual(room.WallHeight, wallShape.Parameters.Height, 0.001f);

            var ceilingShape = shell.CeilingResult.CeilingObject.GetComponent<MeshCraftShape>();
            Assert.IsNotNull(ceilingShape);
            Assert.AreEqual(MeshCraftUVProjection.Box, ceilingShape.UVProjection);
        }

        [Test]
        public void GenerateRoomShell_WhenGenerateAsMeshCraftObjectsDisabled_DoesNotAttachMeshCraftShape()
        {
            RoomDefinition room = CreateRoom(width: 5f, length: 4f);
            room.GenerateCeiling = true;
            room.GenerateAsMeshCraftObjects = false;
            RRSRoomRoot root = CreateTrackedRoot(room);

            RoomShellGenerationResult shell = RoomShellGenerator.GenerateRoomShell(root);
            Assert.IsTrue(shell.Success);
            Assert.IsNull(shell.FloorResult.FloorObject.GetComponent<MeshCraftShape>());
            Assert.IsNull(shell.CeilingResult.CeilingObject.GetComponent<MeshCraftShape>());
        }
    }
}
#endif
