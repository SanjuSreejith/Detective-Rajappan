using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSFurnitureArrangementTests
    {
        private readonly List<Object> createdAssets = new List<Object>();
        private readonly List<GameObject> createdSceneObjects = new List<GameObject>();
        private Scene testScene;
        private Object[] previousSelection;

        [SetUp]
        public void SetUp()
        {
            previousSelection = Selection.objects;
            testScene = SceneManager.GetActiveScene();
        }

        [TearDown]
        public void TearDown()
        {
            Selection.objects = previousSelection;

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
            room.RoomName = "ArrangementRoom";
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

        private GameObject CreateBoxFurniture(string name, Vector3 size)
        {
            var go = new GameObject(name);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = RRSBoxMeshBuilder.BuildBoxMesh(size, new Vector3(0f, size.y * 0.5f, 0f), name + "_Mesh");
            go.AddComponent<MeshRenderer>();
            createdSceneObjects.Add(go);
            return go;
        }

        private GameObject Place(RRSRoomRoot root, GameObject template, Vector3 localPos, float yaw = 0f)
        {
            FurnitureActionResult res = RRSFurniturePlacementUtility.PlaceFurniture(
                root,
                template,
                localPos,
                Quaternion.Euler(0f, yaw, 0f),
                settings: null,
                selectInEditor: false);
            Assert.IsTrue(res.Success, res.Message);
            return res.TargetObject;
        }

        [Test]
        public void GetSelectedFurnitureInRoom_FiltersOutUnrelatedAndManualObjects()
        {
            RoomDefinition room = CreateRoom();
            RRSRoomRoot root = CreateTrackedRoot(room);
            GameObject chairTemplate = CreateBoxFurniture("Chair", new Vector3(0.5f, 0.8f, 0.5f));

            GameObject f1 = Place(root, chairTemplate, new Vector3(-1f, 0f, 0f));
            GameObject f2 = Place(root, chairTemplate, new Vector3(1f, 0f, 0f));

            var unrelated = new GameObject("UnrelatedSceneObj");
            createdSceneObjects.Add(unrelated);
            var manual = new GameObject("ManualProp");
            manual.transform.SetParent(root.ManualPropsRoot, false);

            Selection.objects = new Object[] { f1, f2, unrelated, manual };
            Selection.activeGameObject = f2;

            List<GameObject> filtered = RRSFurnitureArrangementUtility.GetSelectedFurnitureInRoom(root, out GameObject reference);

            Assert.AreEqual(2, filtered.Count);
            Assert.AreSame(f2, reference);
            Assert.IsFalse(filtered.Contains(unrelated));
            Assert.IsFalse(filtered.Contains(manual));
        }

        [Test]
        public void AlignSelected_UsesReferenceObjectPreservesYAndSupportsRotatedRoom()
        {
            RoomDefinition room = CreateRoom();
            RRSRoomRoot root = CreateTrackedRoot(room);
            root.transform.position = new Vector3(10f, 1f, -4f);
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            GameObject wideTable = CreateBoxFurniture("WideTable", new Vector3(2.0f, 0.8f, 0.8f));
            GameObject smallChair = CreateBoxFurniture("SmallChair", new Vector3(0.6f, 0.8f, 0.6f));

            GameObject refTable = Place(root, wideTable, new Vector3(0.5f, 0.25f, 1.0f));
            GameObject chair = Place(root, smallChair, new Vector3(-1.0f, 0.5f, -0.5f));

            Selection.objects = new Object[] { refTable, chair };
            Selection.activeGameObject = refTable;

            // Align Left: refTable left edge = 0.5 - 1.0 = -0.5 -> chair center = -0.5 + 0.3 = -0.2, Y preserved at 0.5!
            Assert.IsTrue(RRSFurnitureArrangementUtility.AlignSelected(root, FurnitureAlignMode.Left).Success);
            Assert.AreEqual(-0.2f, chair.transform.localPosition.x, 0.001f);
            Assert.AreEqual(0.5f, chair.transform.localPosition.y, 0.001f);

            // Align CenterZ -> chair Z matches refTable Z (1.0).
            Assert.IsTrue(RRSFurnitureArrangementUtility.AlignSelected(root, FurnitureAlignMode.CenterZ).Success);
            Assert.AreEqual(1.0f, chair.transform.localPosition.z, 0.001f);
        }

        [Test]
        public void DistributeSelected_RequiresThreeObjectsAndEvenlyDistributesIntermediate()
        {
            RoomDefinition room = CreateRoom(width: 8f, length: 4f);
            RRSRoomRoot root = CreateTrackedRoot(room);
            GameObject chair = CreateBoxFurniture("Chair", new Vector3(0.5f, 0.8f, 0.5f));

            GameObject a = Place(root, chair, new Vector3(-3.0f, 0f, 0f));
            GameObject b = Place(root, chair, new Vector3(-2.5f, 0.1f, 1.0f));
            GameObject c = Place(root, chair, new Vector3(3.0f, 0f, 0f));

            // Fewer than 3 -> fails.
            Selection.objects = new Object[] { a, b };
            Assert.IsFalse(RRSFurnitureArrangementUtility.DistributeSelected(root, alongX: true).Success);

            // 3 objects along X: a (-3) and c (+3) stay fixed, b moves to 0 while preserving b's Y (0.1) and Z (1.0).
            Selection.objects = new Object[] { a, b, c };
            Assert.IsTrue(RRSFurnitureArrangementUtility.DistributeSelected(root, alongX: true).Success);
            Assert.AreEqual(-3.0f, a.transform.localPosition.x, 0.001f);
            Assert.AreEqual(0.0f, b.transform.localPosition.x, 0.001f);
            Assert.AreEqual(0.1f, b.transform.localPosition.y, 0.001f);
            Assert.AreEqual(1.0f, b.transform.localPosition.z, 0.001f);
            Assert.AreEqual(3.0f, c.transform.localPosition.x, 0.001f);
        }

        [Test]
        public void SpaceSelected_AppliesFixedStepAlongZAndSupportsUndo()
        {
            RoomDefinition room = CreateRoom(width: 6f, length: 8f);
            RRSRoomRoot root = CreateTrackedRoot(room);
            GameObject stool = CreateBoxFurniture("Stool", new Vector3(0.4f, 0.5f, 0.4f));

            GameObject s1 = Place(root, stool, new Vector3(0f, 0f, -2.0f));
            GameObject s2 = Place(root, stool, new Vector3(0f, 0f, -1.5f));
            GameObject s3 = Place(root, stool, new Vector3(0f, 0f, 2.5f));

            Selection.objects = new Object[] { s1, s2, s3 };
            Assert.IsTrue(RRSFurnitureArrangementUtility.SpaceSelected(root, alongX: false, spacingMeters: 1.5f).Success);
            Assert.AreEqual(-2.0f, s1.transform.localPosition.z, 0.001f);
            Assert.AreEqual(-0.5f, s2.transform.localPosition.z, 0.001f);
            Assert.AreEqual(1.0f, s3.transform.localPosition.z, 0.001f);

            Undo.PerformUndo();
            Assert.AreEqual(-1.5f, s2.transform.localPosition.z, 0.001f);
            Assert.AreEqual(2.5f, s3.transform.localPosition.z, 0.001f);
        }

        [Test]
        public void RotationAndWallArrangement_OrientAndOffsetCorrectlyWithBounds()
        {
            RoomDefinition room = CreateRoom(width: 6f, length: 4f);
            RRSRoomRoot root = CreateTrackedRoot(room);
            GameObject cabinet = CreateBoxFurniture("Cabinet", new Vector3(1.2f, 1.8f, 0.6f));

            GameObject placed = Place(root, cabinet, new Vector3(0f, 0f, 0f), yaw: 0f);
            Selection.objects = new Object[] { placed };

            Assert.IsTrue(RRSFurnitureArrangementUtility.RotateSelectedRelative(root, 90f).Success);
            Assert.AreEqual(90f, placed.transform.localEulerAngles.y, 0.01f);

            Assert.IsTrue(RRSFurnitureArrangementUtility.SetSelectedRoomYaw(root, 180f).Success);
            Assert.AreEqual(180f, placed.transform.localEulerAngles.y, 0.01f);

            // Place near East wall (X = +3.0) with 0.1m offset and OrientInward (yaw 270 -> local Z=1.2, X=0.6 -> halfX=0.3).
            // Expected X = 3.0 - 0.1 - 0.3 = 2.6!
            Assert.IsTrue(RRSFurnitureArrangementUtility.ArrangeSelectedAgainstWall(root, RoomWallSide.East, 0.1f, orientTowardRoom: true).Success);
            Assert.AreEqual(270f, placed.transform.localEulerAngles.y, 0.01f);
            Assert.AreEqual(2.6f, placed.transform.localPosition.x, 0.001f);
        }
    }
}
