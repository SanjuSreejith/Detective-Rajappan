using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RoomRootManagerTests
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

        private RoomDefinition CreateTestRoom(string roomName = "Kitchen")
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.RoomName = roomName;
            createdAssets.Add(room);
            return room;
        }

        private RoomRootResult CreateTrackedRoomInScene(RoomDefinition room, bool selectInEditor)
        {
            RoomRootResult result = RoomRootManager.CreateRoomInScene(room, testScene, selectInEditor);
            if (result.CreatedNew && result.RoomRoot != null)
            {
                createdSceneObjects.Add(result.RoomRoot.gameObject);
            }

            return result;
        }

        [Test]
        public void CreateRoomInScene_NullDefinition_ReturnsFailureAndCreatesNothing()
        {
            int initialCount = testScene.GetRootGameObjects().Length;

            RoomRootResult result = RoomRootManager.CreateRoomInScene(null, testScene, selectInEditor: false);

            Assert.IsFalse(result.Success);
            Assert.IsFalse(result.CreatedNew);
            Assert.IsNull(result.RoomRoot);
            Assert.AreEqual(initialCount, testScene.GetRootGameObjects().Length);
        }

        [Test]
        public void CreateRoomInScene_ValidDefinition_CreatesExpectedHierarchyAndMarksSceneDirty()
        {
            RoomDefinition room = CreateTestRoom("Pooja Room");

            RoomRootResult result = CreateTrackedRoomInScene(room, selectInEditor: true);

            Assert.IsTrue(result.Success);
            Assert.IsTrue(result.CreatedNew);
            Assert.IsFalse(result.AlreadyExisted);
            Assert.IsNotNull(result.RoomRoot);

            RRSRoomRoot root = result.RoomRoot;
            Assert.AreEqual("RRS_Room_Pooja Room", root.name);
            Assert.AreSame(room, root.RoomDefinition);
            Assert.AreEqual(room.RoomId, root.RoomId);
            Assert.AreSame(root.gameObject, Selection.activeGameObject);
            Assert.IsTrue(testScene.isDirty);

            Assert.IsNotNull(root.transform.Find(RRSRoomRoot.GeneratedStructureName));
            Assert.IsNotNull(root.transform.Find(RRSRoomRoot.ManualFurnitureName));
            Assert.IsNotNull(root.transform.Find(RRSRoomRoot.ManualPropsName));
            Assert.IsNotNull(root.transform.Find(RRSRoomRoot.ManualCluesName));
            Assert.IsNotNull(root.transform.Find(RRSRoomRoot.ManualLightingName));
            Assert.AreEqual(5, root.transform.childCount);
        }

        [Test]
        public void CreateRoomInScene_WhenRootAlreadyExists_PreventsDuplicateAndSelectsExisting()
        {
            RoomDefinition room = CreateTestRoom("Study");

            RoomRootResult first = CreateTrackedRoomInScene(room, selectInEditor: false);
            int countAfterFirst = testScene.GetRootGameObjects().Length;
            Selection.activeObject = null;

            RoomRootResult second = RoomRootManager.CreateRoomInScene(room, testScene, selectInEditor: true);

            Assert.IsTrue(second.Success);
            Assert.IsFalse(second.CreatedNew);
            Assert.IsTrue(second.AlreadyExisted);
            Assert.AreSame(first.RoomRoot, second.RoomRoot);
            Assert.AreSame(first.RoomRoot.gameObject, Selection.activeGameObject);
            Assert.AreEqual(countAfterFirst, testScene.GetRootGameObjects().Length);
        }

        [Test]
        public void CreateRoomInScene_PreservesUnrelatedSceneObjects()
        {
            var unrelated = new GameObject("UnrelatedHouseObject");
            SceneManager.MoveGameObjectToScene(unrelated, testScene);
            createdSceneObjects.Add(unrelated);
            int countWithUnrelated = testScene.GetRootGameObjects().Length;
            RoomDefinition room = CreateTestRoom("Maid Room");

            RoomRootResult result = CreateTrackedRoomInScene(room, selectInEditor: false);

            Assert.IsTrue(result.Success);
            Assert.IsNotNull(unrelated);
            Assert.AreEqual("UnrelatedHouseObject", unrelated.name);
            Assert.AreEqual(countWithUnrelated + 1, testScene.GetRootGameObjects().Length);
        }

        [Test]
        public void FindRoomRoot_MatchesOnlyAssociatedDefinition()
        {
            RoomDefinition roomA = CreateTestRoom("Dining");
            RoomDefinition roomB = CreateTestRoom("Guest");

            RoomRootResult created = CreateTrackedRoomInScene(roomA, selectInEditor: false);

            Assert.AreSame(created.RoomRoot, RoomRootManager.FindRoomRoot(roomA, testScene));
            Assert.IsNull(RoomRootManager.FindRoomRoot(roomB, testScene));
        }

        [Test]
        public void SelectExistingRoom_HandlesPresentAndMissingRoots()
        {
            RoomDefinition room = CreateTestRoom("Corridor");

            RoomRootResult missingResult = RoomRootManager.SelectExistingRoom(room, testScene, selectInEditor: true);
            Assert.IsFalse(missingResult.Success);
            Assert.IsNull(missingResult.RoomRoot);

            RoomRootResult created = CreateTrackedRoomInScene(room, selectInEditor: false);
            Selection.activeObject = null;

            RoomRootResult foundResult = RoomRootManager.SelectExistingRoom(room, testScene, selectInEditor: true);
            Assert.IsTrue(foundResult.Success);
            Assert.AreSame(created.RoomRoot, foundResult.RoomRoot);
            Assert.AreSame(created.RoomRoot.gameObject, Selection.activeGameObject);
        }

        [Test]
        public void CreateRoomInScene_Undo_RemovesCreatedHierarchy()
        {
            RoomDefinition room = CreateTestRoom("UndoRoom");
            int initialCount = testScene.GetRootGameObjects().Length;

            RoomRootResult result = CreateTrackedRoomInScene(room, selectInEditor: false);
            Assert.IsNotNull(result.RoomRoot);

            Undo.PerformUndo();

            Assert.IsNull(RoomRootManager.FindRoomRoot(room, testScene));
            Assert.AreEqual(initialCount, testScene.GetRootGameObjects().Length);
        }
    }
}
