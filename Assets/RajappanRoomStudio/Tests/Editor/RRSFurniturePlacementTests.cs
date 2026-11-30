using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSFurniturePlacementTests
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

        private RoomDefinition CreateTestRoom(string name = "SittingRoom", float width = 6f, float length = 4f)
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.RoomName = name;
            room.Width = width;
            room.Length = length;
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

        private GameObject CreateFurnitureTemplate(string name = "DrawerMesha")
        {
            var go = new GameObject(name);
            createdSceneObjects.Add(go);
            return go;
        }

        [Test]
        public void EnsurePlacedFurnitureContainer_CreatesIfMissingAndPreservesExisting()
        {
            RoomDefinition room = CreateTestRoom();
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            Assert.IsNull(root.transform.Find(RRSRoomRoot.PlacedFurnitureName));

            Transform first = RRSFurniturePlacementUtility.EnsurePlacedFurnitureContainer(root);
            Assert.IsNotNull(first);
            Assert.AreEqual(RRSRoomRoot.PlacedFurnitureName, first.name);
            Assert.AreSame(root.transform, first.parent);

            var existingChild = new GameObject("ExistingChair");
            existingChild.transform.SetParent(first, false);

            Transform second = RRSFurniturePlacementUtility.EnsurePlacedFurnitureContainer(root);
            Assert.AreSame(first, second);
            Assert.AreSame(existingChild.transform, second.Find("ExistingChair"));
        }

        [Test]
        public void PlaceFurniture_ValidPosition_ParentsUnderContainerAndSelects()
        {
            RoomDefinition room = CreateTestRoom();
            RRSRoomRoot root = CreateTrackedRoomRoot(room);
            GameObject template = CreateFurnitureTemplate("WeavedChair");

            var localPos = new Vector3(1.25f, 0f, -0.75f);
            Quaternion localRot = Quaternion.Euler(0f, 45f, 0f);

            FurnitureActionResult result = RRSFurniturePlacementUtility.PlaceFurniture(
                room,
                template,
                localPos,
                localRot,
                testScene,
                selectInEditor: true);

            Assert.IsTrue(result.Success);
            Assert.IsNotNull(result.TargetObject);
            Assert.AreSame(root.PlacedFurnitureRoot, result.TargetObject.transform.parent);
            Assert.AreEqual(localPos, result.TargetObject.transform.localPosition);
            Assert.AreEqual(45f, result.TargetObject.transform.localEulerAngles.y, 0.01f);
            Assert.AreSame(result.TargetObject, Selection.activeGameObject);
            Assert.IsTrue(RRSFurniturePlacementUtility.IsPlacedFurnitureInRoom(result.TargetObject, root));
        }

        [Test]
        public void PlaceFurniture_OutOfBoundsOrMissingRootOrNullPrefab_FailsSafely()
        {
            RoomDefinition unplaced = CreateTestRoom("Unplaced");
            GameObject template = CreateFurnitureTemplate("Table");

            Assert.IsFalse(RRSFurniturePlacementUtility.PlaceFurniture(unplaced, template, Vector3.zero, Quaternion.identity, testScene, false).Success);

            RoomDefinition room = CreateTestRoom("Bounded", width: 4f, length: 4f);
            CreateTrackedRoomRoot(room);

            Assert.IsFalse(RRSFurniturePlacementUtility.PlaceFurniture(room, null, Vector3.zero, Quaternion.identity, testScene, false).Success);
            Assert.IsFalse(RRSFurniturePlacementUtility.PlaceFurniture(room, template, new Vector3(3.0f, 0f, 0f), Quaternion.identity, testScene, false).Success);
        }

        [Test]
        public void TryProjectRayOntoRoomFloor_RotatedRoomRoot_ComputesCorrectLocalFootprintAndBounds()
        {
            RoomDefinition room = CreateTestRoom("RotatedRoom", width: 4f, length: 4f);
            RRSRoomRoot root = CreateTrackedRoomRoot(room);
            root.transform.position = new Vector3(10f, 2f, -5f);
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            Vector3 targetWorld = root.transform.TransformPoint(new Vector3(1.0f, 0f, -1.0f));
            var rayInside = new Ray(targetWorld + Vector3.up * 3f, Vector3.down);

            bool hitInside = RRSFurniturePlacementUtility.TryProjectRayOntoRoomFloor(
                rayInside,
                root,
                out _,
                out Vector3 localInside,
                out bool isWithinInside);

            Assert.IsTrue(hitInside);
            Assert.IsTrue(isWithinInside);
            Assert.AreEqual(1.0f, localInside.x, 0.001f);
            Assert.AreEqual(0f, localInside.y, 0.001f);
            Assert.AreEqual(-1.0f, localInside.z, 0.001f);

            Vector3 outsideWorld = root.transform.TransformPoint(new Vector3(5.0f, 0f, 0f));
            var rayOutside = new Ray(outsideWorld + Vector3.up * 3f, Vector3.down);

            bool hitOutside = RRSFurniturePlacementUtility.TryProjectRayOntoRoomFloor(
                rayOutside,
                root,
                out _,
                out _,
                out bool isWithinOutside);

            Assert.IsTrue(hitOutside);
            Assert.IsFalse(isWithinOutside);
        }

        [Test]
        public void DuplicateAndDeleteSelectedFurniture_SupportUndoAndRestrictToRoomContainer()
        {
            RoomDefinition room = CreateTestRoom("ActionRoom");
            RRSRoomRoot root = CreateTrackedRoomRoot(room);
            GameObject template = CreateFurnitureTemplate("Desk");

            var manualProp = new GameObject("ManualBrassLamp");
            manualProp.transform.SetParent(root.ManualPropsRoot, false);
            Selection.activeGameObject = manualProp;

            // Cannot duplicate or delete objects outside _RRS_Placed_Furniture.
            Assert.IsFalse(RRSFurniturePlacementUtility.DuplicateSelectedFurniture(root).Success);
            Assert.IsFalse(RRSFurniturePlacementUtility.DeleteSelectedFurniture(root).Success);
            Assert.IsNotNull(manualProp);

            // Place furniture -> Undo removes it.
            FurnitureActionResult placed = RRSFurniturePlacementUtility.PlaceFurniture(room, template, Vector3.zero, Quaternion.identity, testScene, selectInEditor: true);
            Assert.IsTrue(placed.Success);
            Assert.AreEqual(1, root.PlacedFurnitureRoot.childCount);

            // Duplicate -> creates second item.
            FurnitureActionResult dup = RRSFurniturePlacementUtility.DuplicateSelectedFurniture(root);
            Assert.IsTrue(dup.Success);
            Assert.AreEqual(2, root.PlacedFurnitureRoot.childCount);

            // Delete selected duplicate -> Undo restores it.
            FurnitureActionResult del = RRSFurniturePlacementUtility.DeleteSelectedFurniture(root);
            Assert.IsTrue(del.Success);
            Assert.AreEqual(1, root.PlacedFurnitureRoot.childCount);

            Undo.PerformUndo();
            Assert.AreEqual(2, root.PlacedFurnitureRoot.childCount);

            // Undo duplicate -> 1 item; Undo place -> 0 items.
            Undo.PerformUndo();
            Assert.AreEqual(1, root.PlacedFurnitureRoot.childCount);
            Assert.AreSame(manualProp.transform, root.ManualPropsRoot.Find("ManualBrassLamp"));
        }

        [Test]
        public void RoomShellGeneration_DoesNotAffectPlacedFurniture()
        {
            RoomDefinition room = CreateTestRoom("ShellSafeRoom");
            RRSRoomRoot root = CreateTrackedRoomRoot(room);
            GameObject template = CreateFurnitureTemplate("Bed");

            FurnitureActionResult placed = RRSFurniturePlacementUtility.PlaceFurniture(
                room,
                template,
                new Vector3(0.5f, 0f, 0.5f),
                Quaternion.identity,
                testScene,
                selectInEditor: false);
            Assert.IsTrue(placed.Success);

            RoomShellGenerationResult shell = RoomShellGenerator.GenerateRoomShell(room, testScene);
            Assert.IsTrue(shell.Success);
            Assert.AreSame(root.PlacedFurnitureRoot, placed.TargetObject.transform.parent);
            Assert.AreEqual(new Vector3(0.5f, 0f, 0.5f), placed.TargetObject.transform.localPosition);
        }
    }
}
