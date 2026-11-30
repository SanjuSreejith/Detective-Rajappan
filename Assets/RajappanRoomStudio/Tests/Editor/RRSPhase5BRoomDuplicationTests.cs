using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase5BRoomDuplicationTests
    {
        private readonly List<Object> createdAssets = new List<Object>();
        private readonly List<string> createdAssetPaths = new List<string>();
        private readonly List<GameObject> createdSceneObjects = new List<GameObject>();
        private Object previousSelection;

        [SetUp]
        public void SetUp()
        {
            previousSelection = Selection.activeObject;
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

            for (int i = createdAssetPaths.Count - 1; i >= 0; i--)
            {
                if (!string.IsNullOrEmpty(createdAssetPaths[i]))
                {
                    AssetDatabase.DeleteAsset(createdAssetPaths[i]);
                }
            }

            createdAssetPaths.Clear();

            if (AssetDatabase.IsValidFolder("Assets/RajappanRoomStudio/Tests/_TempPhase5B"))
            {
                AssetDatabase.DeleteAsset("Assets/RajappanRoomStudio/Tests/_TempPhase5B");
            }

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
        public void DuplicateRoom_CreatesIndependentRoomRootAndUniqueRoomId()
        {
            RRSRoomRoot source = CreateTestRoom("Study", 6f, 5f);

            DuplicateRoomResult result = RRSRoomDuplicationUtility.DuplicateRoom(
                source,
                "Study Annex",
                Vector3.zero,
                persistDefinitionAsset: false,
                selectInEditor: true);

            Assert.IsTrue(result.Success);
            Assert.IsNotNull(result.DuplicatedRoot);
            Assert.IsNotNull(result.DuplicatedDefinition);
            createdSceneObjects.Add(result.DuplicatedRoot.gameObject);
            createdAssets.Add(result.DuplicatedDefinition);

            Assert.AreNotSame(source, result.DuplicatedRoot);
            Assert.AreNotSame(source.RoomDefinition, result.DuplicatedDefinition);
            Assert.AreNotEqual(source.RoomDefinition.RoomId, result.DuplicatedDefinition.RoomId);
            Assert.AreEqual(result.DuplicatedDefinition.RoomId, result.DuplicatedRoot.RoomId);
            Assert.AreEqual("Study Annex", result.DuplicatedDefinition.RoomName);
            Assert.AreEqual("RRS_Room_Study Annex", result.DuplicatedRoot.name);
            Assert.AreSame(result.DuplicatedRoot.gameObject, Selection.activeGameObject);
        }

        [Test]
        public void DuplicateRoom_ModifyingDuplicateDefinitionLeavesOriginalUnchanged()
        {
            RRSRoomRoot source = CreateTestRoom("Bedroom", 5f, 4f);
            string originalId = source.RoomDefinition.RoomId;

            DuplicateRoomResult result = RRSRoomDuplicationUtility.DuplicateRoom(
                source,
                "Guest Bedroom",
                persistDefinitionAsset: false,
                selectInEditor: false);

            Assert.IsTrue(result.Success);
            createdSceneObjects.Add(result.DuplicatedRoot.gameObject);
            createdAssets.Add(result.DuplicatedDefinition);

            result.DuplicatedDefinition.Width = 9.5f;
            result.DuplicatedDefinition.RoomType = RoomType.GuestRoom;
            result.DuplicatedDefinition.GenerateCeiling = false;

            Assert.AreEqual(5f, source.RoomDefinition.Width);
            Assert.AreEqual(RoomType.Bedroom, source.RoomDefinition.RoomType);
            Assert.IsTrue(source.RoomDefinition.GenerateCeiling);
            Assert.AreEqual(originalId, source.RoomDefinition.RoomId);
        }

        [Test]
        public void DuplicateRoom_PreservesDimensionsMaterialsAndOpeningsIndependently()
        {
            RRSRoomRoot source = CreateTestRoom("Hall", 7f, 6f);
            Material floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            createdAssets.Add(floorMat);
            source.RoomDefinition.FloorMaterial = floorMat;
            source.RoomDefinition.GenerateAsMeshCraftObjects = true;
            source.RoomDefinition.Openings.Add(new RoomOpening(
                RoomOpeningType.Door,
                RoomWallSide.North,
                1.2f,
                1.0f,
                2.1f,
                0f));

            DuplicateRoomResult result = RRSRoomDuplicationUtility.DuplicateRoom(
                source,
                "Hall Copy",
                persistDefinitionAsset: false,
                selectInEditor: false);

            Assert.IsTrue(result.Success);
            createdSceneObjects.Add(result.DuplicatedRoot.gameObject);
            createdAssets.Add(result.DuplicatedDefinition);

            Assert.AreEqual(7f, result.DuplicatedDefinition.Width);
            Assert.AreEqual(6f, result.DuplicatedDefinition.Length);
            Assert.AreSame(floorMat, result.DuplicatedDefinition.FloorMaterial);
            Assert.IsTrue(result.DuplicatedDefinition.GenerateAsMeshCraftObjects);
            Assert.AreEqual(1, result.DuplicatedDefinition.Openings.Count);
            Assert.AreNotEqual(
                source.RoomDefinition.Openings[0].OpeningId,
                result.DuplicatedDefinition.Openings[0].OpeningId);

            // Mutating duplicate opening does not affect source.
            result.DuplicatedDefinition.Openings[0].HorizontalOffset = -1.5f;
            Assert.AreEqual(1.2f, source.RoomDefinition.Openings[0].HorizontalOffset);
        }

        [Test]
        public void DuplicateRoom_PreservesPlacedFurnitureAndManualContainers()
        {
            RRSRoomRoot source = CreateTestRoom("Living", 6f, 5f);
            Transform placed = RRSFurniturePlacementUtility.EnsurePlacedFurnitureContainer(source);
            var chair = new GameObject("WeavedChair");
            chair.transform.SetParent(placed, false);
            chair.transform.localPosition = new Vector3(1f, 0f, 1f);

            var clue = new GameObject("ClueNote");
            clue.transform.SetParent(source.ManualCluesRoot, false);

            DuplicateRoomResult result = RRSRoomDuplicationUtility.DuplicateRoom(
                source,
                "Living 2",
                persistDefinitionAsset: false,
                selectInEditor: false);

            Assert.IsTrue(result.Success);
            createdSceneObjects.Add(result.DuplicatedRoot.gameObject);
            createdAssets.Add(result.DuplicatedDefinition);

            Transform dupPlaced = result.DuplicatedRoot.transform.Find(RRSRoomRoot.PlacedFurnitureName);
            Assert.IsNotNull(dupPlaced);
            Assert.AreSame(dupPlaced, result.DuplicatedRoot.PlacedFurnitureRoot);
            Assert.AreNotSame(placed, dupPlaced);
            Assert.IsNotNull(dupPlaced.Find("WeavedChair"));
            Assert.AreNotSame(source.ManualCluesRoot, result.DuplicatedRoot.ManualCluesRoot);
            Assert.IsNotNull(result.DuplicatedRoot.ManualCluesRoot.Find("ClueNote"));
        }

        [Test]
        public void DuplicateRoom_PersistsUniqueAssetPathsWithoutOverwriting()
        {
            RRSRoomRoot source = CreateTestRoom("Kitchen", 5f, 4f);
            const string tempFolder = "Assets/RajappanRoomStudio/Tests/_TempPhase5B";

            DuplicateRoomResult first = RRSRoomDuplicationUtility.DuplicateRoom(
                source,
                "Kitchen Copy",
                persistDefinitionAsset: true,
                targetAssetFolder: tempFolder,
                selectInEditor: false);

            Assert.IsTrue(first.Success);
            Assert.IsFalse(string.IsNullOrEmpty(first.AssetPath));
            createdSceneObjects.Add(first.DuplicatedRoot.gameObject);
            createdAssetPaths.Add(first.AssetPath);

            DuplicateRoomResult second = RRSRoomDuplicationUtility.DuplicateRoom(
                source,
                "Kitchen Copy",
                persistDefinitionAsset: true,
                targetAssetFolder: tempFolder,
                selectInEditor: false);

            Assert.IsTrue(second.Success);
            Assert.IsFalse(string.IsNullOrEmpty(second.AssetPath));
            createdSceneObjects.Add(second.DuplicatedRoot.gameObject);
            createdAssetPaths.Add(second.AssetPath);

            Assert.AreNotEqual(first.AssetPath, second.AssetPath);
            Assert.AreNotEqual(first.DuplicatedDefinition.RoomName, second.DuplicatedDefinition.RoomName);
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<RoomDefinition>(first.AssetPath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<RoomDefinition>(second.AssetPath));
        }

        [Test]
        public void DuplicateRoom_AppliesDefaultAndZeroOffsets()
        {
            RRSRoomRoot source = CreateTestRoom("Dining", 5f, 4f);
            source.transform.position = new Vector3(2f, 0f, 3f);

            DuplicateRoomResult withDefault = RRSRoomDuplicationUtility.DuplicateRoom(
                source,
                "Dining Default",
                worldOffset: null,
                persistDefinitionAsset: false,
                selectInEditor: false);

            Assert.IsTrue(withDefault.Success);
            createdSceneObjects.Add(withDefault.DuplicatedRoot.gameObject);
            createdAssets.Add(withDefault.DuplicatedDefinition);
            Assert.AreEqual(new Vector3(9f, 0f, 3f), withDefault.DuplicatedRoot.transform.position);

            DuplicateRoomResult withZero = RRSRoomDuplicationUtility.DuplicateRoom(
                source,
                "Dining Zero",
                worldOffset: Vector3.zero,
                persistDefinitionAsset: false,
                selectInEditor: false);

            Assert.IsTrue(withZero.Success);
            createdSceneObjects.Add(withZero.DuplicatedRoot.gameObject);
            createdAssets.Add(withZero.DuplicatedDefinition);
            Assert.AreEqual(source.transform.position, withZero.DuplicatedRoot.transform.position);
        }

        [Test]
        public void DuplicateRoom_WithMissingRoomDefinition_DuplicatesHierarchyGracefully()
        {
            var go = new GameObject("RRS_Room_Orphan");
            createdSceneObjects.Add(go);
            RRSRoomRoot orphan = go.AddComponent<RRSRoomRoot>();

            DuplicateRoomResult result = RRSRoomDuplicationUtility.DuplicateRoom(
                orphan,
                "Orphan Copy",
                Vector3.right * 4f,
                persistDefinitionAsset: true,
                selectInEditor: false);

            Assert.IsTrue(result.Success);
            Assert.IsNotNull(result.DuplicatedRoot);
            Assert.IsNull(result.DuplicatedDefinition);
            createdSceneObjects.Add(result.DuplicatedRoot.gameObject);
            Assert.AreEqual(new Vector3(4f, 0f, 0f), result.DuplicatedRoot.transform.position);
        }

        [Test]
        public void FindAllRoomRootsInScene_DiscoversAllCreatedRooms()
        {
            RRSRoomRoot r1 = CreateTestRoom("RoomOne", 4f, 4f);
            RRSRoomRoot r2 = CreateTestRoom("RoomTwo", 5f, 5f);

            var found = new List<RRSRoomRoot>();
            RoomRootManager.FindAllRoomRootsInScene(SceneManager.GetActiveScene(), found);

            Assert.IsTrue(found.Contains(r1));
            Assert.IsTrue(found.Contains(r2));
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
