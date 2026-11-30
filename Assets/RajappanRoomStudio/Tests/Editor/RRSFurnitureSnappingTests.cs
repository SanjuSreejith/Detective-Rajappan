using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSFurnitureSnappingTests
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

        private RoomDefinition CreateRoom(float width = 5f, float length = 4f)
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.RoomName = "SnapTestRoom";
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

        private GameObject CreateMeshFurnitureTemplate(string name, Vector3 size)
        {
            var go = new GameObject(name);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = RRSBoxMeshBuilder.BuildBoxMesh(size, new Vector3(0f, size.y * 0.5f, 0f), name + "_Mesh");
            go.AddComponent<MeshRenderer>();
            createdSceneObjects.Add(go);
            return go;
        }

        [Test]
        public void SnapLocalPosition_RespectsGridSizeAndDisabledState()
        {
            var raw = new Vector3(0.37f, 0f, -0.64f);

            Vector3 snapped025 = RRSFurniturePlacementUtility.SnapLocalPosition(raw, enableGridSnap: true, gridSize: 0.25f);
            Assert.AreEqual(0.25f, snapped025.x, 0.0001f);
            Assert.AreEqual(-0.75f, snapped025.z, 0.0001f);

            Vector3 snapped050 = RRSFurniturePlacementUtility.SnapLocalPosition(raw, enableGridSnap: true, gridSize: 0.5f);
            Assert.AreEqual(0.5f, snapped050.x, 0.0001f);
            Assert.AreEqual(-0.5f, snapped050.z, 0.0001f);

            Vector3 snapped100 = RRSFurniturePlacementUtility.SnapLocalPosition(raw, enableGridSnap: true, gridSize: 1.0f);
            Assert.AreEqual(0.0f, snapped100.x, 0.0001f);
            Assert.AreEqual(-1.0f, snapped100.z, 0.0001f);

            Vector3 unsnapped = RRSFurniturePlacementUtility.SnapLocalPosition(raw, enableGridSnap: false, gridSize: 0.25f);
            Assert.AreEqual(raw, unsnapped);
        }

        [Test]
        public void SnapRotation_RespectsIncrementAndDisabledState()
        {
            Assert.AreEqual(15f, RRSFurniturePlacementUtility.SnapYaw(22f, true, 15f), 0.0001f);
            Assert.AreEqual(45f, RRSFurniturePlacementUtility.SnapYaw(52f, true, 45f), 0.0001f);
            Assert.AreEqual(90f, RRSFurniturePlacementUtility.SnapYaw(80f, true, 90f), 0.0001f);
            Assert.AreEqual(22.4f, RRSFurniturePlacementUtility.SnapYaw(22.4f, false, 15f), 0.0001f);

            Quaternion rot = RRSFurniturePlacementUtility.SnapLocalRotation(Quaternion.Euler(0f, 38f, 0f), true, 15f);
            Assert.AreEqual(45f, rot.eulerAngles.y, 0.01f);
        }

        [Test]
        public void ComputePrefabLocalFootprint_SupportsMeshColliderAndEmptyFallbacks()
        {
            GameObject meshTemplate = CreateMeshFurnitureTemplate("Table", new Vector3(1.6f, 0.8f, 0.9f));
            FurnitureFootprint meshFp = RRSFurniturePlacementUtility.ComputePrefabLocalFootprint(meshTemplate);
            Assert.IsTrue(meshFp.HasBounds);
            Assert.AreEqual(1.6f, meshFp.LocalSize.x, 0.001f);
            Assert.AreEqual(0.9f, meshFp.LocalSize.z, 0.001f);

            var colliderOnly = new GameObject("ColliderOnly");
            var box = colliderOnly.AddComponent<BoxCollider>();
            box.size = new Vector3(1.0f, 1.0f, 0.5f);
            createdSceneObjects.Add(colliderOnly);
            FurnitureFootprint colFp = RRSFurniturePlacementUtility.ComputePrefabLocalFootprint(colliderOnly);
            Assert.IsTrue(colFp.HasBounds);
            Assert.AreEqual(1.0f, colFp.LocalSize.x, 0.001f);
            Assert.AreEqual(0.5f, colFp.LocalSize.z, 0.001f);

            var empty = new GameObject("EmptyPrefab");
            createdSceneObjects.Add(empty);
            FurnitureFootprint emptyFp = RRSFurniturePlacementUtility.ComputePrefabLocalFootprint(empty);
            Assert.IsFalse(emptyFp.HasBounds);
        }

        [Test]
        public void PlaceFurniture_WithFootprint_RejectsFootprintExceedingBoundsAndAppliesSnappingOnRotatedRoot()
        {
            RoomDefinition room = CreateRoom(width: 4f, length: 4f);
            RRSRoomRoot root = CreateTrackedRoot(room);
            root.transform.position = new Vector3(5f, 0f, 5f);
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            GameObject wideBench = CreateMeshFurnitureTemplate("WideBench", new Vector3(2.0f, 0.5f, 0.6f));
            var settings = new RRSFurniturePlacementSettings
            {
                EnableGridSnap = true,
                GridSize = 0.25f,
                EnableRotationSnap = true,
                RotationIncrement = 45f
            };

            // Pivot at (1.5, 0, 0) is inside 4x4 room, but 2.0m width extends to x = 2.5 > 2.0 -> rejected!
            FurnitureActionResult outOfBounds = RRSFurniturePlacementUtility.PlaceFurniture(
                root,
                wideBench,
                new Vector3(1.5f, 0f, 0f),
                Quaternion.identity,
                settings,
                selectInEditor: false);
            Assert.IsFalse(outOfBounds.Success);

            // Pivot at (0.37, 0, -0.12) snaps to (0.25, 0, 0), rotation 38 deg snaps to 45 deg.
            FurnitureActionResult valid = RRSFurniturePlacementUtility.PlaceFurniture(
                root,
                wideBench,
                new Vector3(0.37f, 0f, -0.12f),
                Quaternion.Euler(0f, 38f, 0f),
                settings,
                selectInEditor: true);
            Assert.IsTrue(valid.Success);
            Assert.AreEqual(0.25f, valid.TargetObject.transform.localPosition.x, 0.001f);
            Assert.AreEqual(0.0f, valid.TargetObject.transform.localPosition.z, 0.001f);
            Assert.AreEqual(45f, valid.TargetObject.transform.localEulerAngles.y, 0.01f);
        }

        [Test]
        public void AlignmentHelpers_AlignCenterNearestWallAndAxesWithUndo()
        {
            RoomDefinition room = CreateRoom(width: 6f, length: 4f);
            RRSRoomRoot root = CreateTrackedRoot(room);
            GameObject desk = CreateMeshFurnitureTemplate("Desk", new Vector3(1.0f, 0.8f, 0.6f));

            FurnitureActionResult placed = RRSFurniturePlacementUtility.PlaceFurniture(
                root,
                desk,
                new Vector3(2.0f, 0f, 1.4f),
                Quaternion.Euler(0f, 33f, 0f),
                selectInEditor: true);
            Assert.IsTrue(placed.Success);

            // Align 90 deg -> 0 deg.
            Assert.IsTrue(RRSFurniturePlacementUtility.AlignSelectedRotationToRoomAxes(root).Success);
            Assert.AreEqual(0f, placed.TargetObject.transform.localEulerAngles.y, 0.01f);

            // Align nearest wall (North wall at Z = +2.0, halfZ = 0.3 -> Z = 1.7).
            Assert.IsTrue(RRSFurniturePlacementUtility.AlignSelectedToNearestWall(root).Success);
            Assert.AreEqual(1.7f, placed.TargetObject.transform.localPosition.z, 0.001f);

            // Align Center -> (0, 0, 0).
            Assert.IsTrue(RRSFurniturePlacementUtility.AlignSelectedToRoomCenter(root).Success);
            Assert.AreEqual(0f, placed.TargetObject.transform.localPosition.x, 0.001f);
            Assert.AreEqual(0f, placed.TargetObject.transform.localPosition.z, 0.001f);

            // Undo Align Center -> restores Z = 1.7.
            Undo.PerformUndo();
            Assert.AreEqual(1.7f, placed.TargetObject.transform.localPosition.z, 0.001f);
        }
    }
}
