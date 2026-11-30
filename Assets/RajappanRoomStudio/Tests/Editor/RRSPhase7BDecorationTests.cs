using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase7BDecorationTests
    {
        private readonly List<Object> createdAssets = new List<Object>();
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
        public void Catalog_CategorizesWallDecorationsAndPropsAndInfersPlacementMode()
        {
            RRSFurnitureCategory wallCat = RRSFurnitureCatalog.CategorizePrefab("Assets/Props/Portrait.prefab", "Portrait");
            Assert.AreEqual(RRSFurnitureCategory.WallDecorations, wallCat);
            Assert.AreEqual(RRSDecorationPlacementMode.Wall, RRSFurnitureCatalog.InferPlacementMode(wallCat, "Portrait"));

            RRSFurnitureCategory propCat = RRSFurnitureCatalog.CategorizePrefab("Assets/Objects/alarm_clock.prefab", "alarm_clock");
            Assert.AreEqual(RRSFurnitureCategory.Props, propCat);
            Assert.AreEqual(RRSDecorationPlacementMode.Surface, RRSFurnitureCatalog.InferPlacementMode(propCat, "alarm_clock"));

            RRSFurnitureCategory lightCat = RRSFurnitureCatalog.CategorizePrefab("Assets/Lights/CeilingLamp.prefab", "CeilingLamp");
            Assert.AreEqual(RRSFurnitureCategory.Lighting, lightCat);
            Assert.AreEqual(RRSDecorationPlacementMode.Ceiling, RRSFurnitureCatalog.InferPlacementMode(lightCat, "CeilingLamp"));
        }

        [Test]
        public void PlaceDecoration_WallCeilingSurfaceAndFree_PlacesAtExpectedCoordinates()
        {
            RRSRoomRoot root = CreateTestRoom("DecoRoom", 6f, 4f);
            GameObject prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefab.name = "DecorItem";
            createdSceneObjects.Add(prefab);

            // Wall mode (North wall: z = +2.0 - 0.01 = 1.99)
            FurnitureActionResult wallRes = RRSDecorationPlacementUtility.PlaceDecoration(
                root, prefab, RRSDecorationPlacementMode.Wall, RoomWallSide.North, 0.5f, 1.5f, Vector3.zero, 0f, Vector3.one);
            Assert.IsTrue(wallRes.Success);
            Assert.That(wallRes.TargetObject.transform.localPosition.x, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(wallRes.TargetObject.transform.localPosition.y, Is.EqualTo(1.5f).Within(0.01f));
            Assert.That(wallRes.TargetObject.transform.localPosition.z, Is.EqualTo(1.99f).Within(0.01f));

            // Ceiling mode (y = 3.0)
            FurnitureActionResult ceilRes = RRSDecorationPlacementUtility.PlaceDecoration(
                root, prefab, RRSDecorationPlacementMode.Ceiling, RoomWallSide.North, 0f, 0f, new Vector3(1f, 0f, -1f), 0f, Vector3.one);
            Assert.IsTrue(ceilRes.Success);
            Assert.That(ceilRes.TargetObject.transform.localPosition.y, Is.EqualTo(3.0f).Within(0.01f));

            // Surface mode (placed on top of a 0.8m tall table)
            FurnitureActionResult tableRes = RRSDecorationPlacementUtility.PlaceDecoration(
                root, prefab, RRSDecorationPlacementMode.Floor, RoomWallSide.North, 0f, 0f, Vector3.zero, 0f, Vector3.one);
            tableRes.TargetObject.GetComponent<BoxCollider>().size = new Vector3(1f, 0.8f, 1f);
            tableRes.TargetObject.GetComponent<BoxCollider>().center = new Vector3(0f, 0.4f, 0f);

            FurnitureActionResult surfRes = RRSDecorationPlacementUtility.PlaceDecoration(
                root, prefab, RRSDecorationPlacementMode.Surface, RoomWallSide.North, 0f, 0f, Vector3.zero, 0f, Vector3.one, tableRes.TargetObject);
            Assert.IsTrue(surfRes.Success);
            Assert.AreSame(tableRes.TargetObject.transform, surfRes.TargetObject.transform.parent);
            Assert.That(surfRes.TargetObject.transform.localPosition.y, Is.EqualTo(0.8f).Within(0.02f));
        }

        [Test]
        public void GroupAndUngroupDecorations_ParentsAndRestoresWithUndo()
        {
            RRSRoomRoot root = CreateTestRoom("GroupRoom", 6f, 6f);
            GameObject prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            createdSceneObjects.Add(prefab);

            FurnitureActionResult a = RRSDecorationPlacementUtility.PlaceDecoration(
                root, prefab, RRSDecorationPlacementMode.Floor, RoomWallSide.North, 0f, 0f, new Vector3(-1f, 0f, 0f), 0f, Vector3.one);
            FurnitureActionResult b = RRSDecorationPlacementUtility.PlaceDecoration(
                root, prefab, RRSDecorationPlacementMode.Floor, RoomWallSide.North, 0f, 0f, new Vector3(1f, 0f, 0f), 0f, Vector3.one);

            Selection.objects = new Object[] { a.TargetObject, b.TargetObject };

            FurnitureActionResult groupRes = RRSDecorationPlacementUtility.GroupSelectedDecorations(root, "Desk Arrangement");
            Assert.IsTrue(groupRes.Success);
            Assert.AreEqual("Desk Arrangement", groupRes.TargetObject.name);
            Assert.AreEqual(2, groupRes.TargetObject.transform.childCount);

            Selection.activeGameObject = groupRes.TargetObject;
            FurnitureActionResult ungroupRes = RRSDecorationPlacementUtility.UngroupSelectedDecorationGroup(root);
            Assert.IsTrue(ungroupRes.Success);

            Transform container = root.transform.Find(RRSRoomRoot.PlacedFurnitureName);
            Assert.AreSame(container, a.TargetObject.transform.parent);
            Assert.AreSame(container, b.TargetObject.transform.parent);
        }

        [Test]
        public void ValidateLayout_DecorationAboveCeilingHeight_ReportsWarning()
        {
            RRSRoomRoot root = CreateTestRoom("HeightWarnRoom", 5f, 5f);
            GameObject prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            createdSceneObjects.Add(prefab);

            RRSDecorationPlacementUtility.PlaceDecoration(
                root, prefab, RRSDecorationPlacementMode.Free, RoomWallSide.North, 0f, 0f, new Vector3(0f, 4.5f, 0f), 0f, Vector3.one);

            LayoutValidationReport report = RRSLayoutValidator.ValidateRoomLayout(root);
            Assert.IsTrue(report.Issues.Any(i =>
                i.Severity == LayoutIssueSeverity.Warning &&
                i.Message.Contains("vertically outside room height")));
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
