using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RoomWindowGeneratorTests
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
            string roomName = "WindowTestRoom",
            float width = 6.0f,
            float length = 4.0f,
            float wallHeight = 3.0f,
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

        private GameObject CreateWindowTemplate(string name, float width = 1.2f, float height = 1.2f, float depth = 0.12f)
        {
            var root = new GameObject(name);
            var meshGo = new GameObject("WindowMesh");
            meshGo.transform.SetParent(root.transform, false);
            var mf = meshGo.AddComponent<MeshFilter>();
            mf.sharedMesh = RRSBoxMeshBuilder.BuildBoxMesh(
                new Vector3(width, height, depth),
                new Vector3(0f, height * 0.5f, 0f),
                name + "_Mesh");
            meshGo.AddComponent<MeshRenderer>();

            createdSceneObjects.Add(root);
            return root;
        }

        [Test]
        public void GenerateWindows_AllFourWalls_PlacesWithExactHorizontalOffsetsSillHeightsAndRotations()
        {
            RoomDefinition room = CreateTestRoom("FourWallWindows", width: 6.0f, length: 4.0f, wallHeight: 3.0f, wallThickness: 0.2f);
            GameObject windowTemplate = CreateWindowTemplate("KeralaWindow");

            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.North, horizontalOffset: 0.75f, width: 1.2f, height: 1.2f, verticalOffset: 0.9f, openingId: "W_N") { Prefab = windowTemplate });
            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.South, horizontalOffset: -0.75f, width: 1.2f, height: 1.2f, verticalOffset: 1.0f, openingId: "W_S") { Prefab = windowTemplate });
            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.East, horizontalOffset: 0.4f, width: 1.2f, height: 1.2f, verticalOffset: 0.85f, openingId: "W_E") { Prefab = windowTemplate });
            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.West, horizontalOffset: -0.4f, width: 1.2f, height: 1.2f, verticalOffset: 1.1f, openingId: "W_W") { Prefab = windowTemplate, FlipFacing = true });

            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            WindowGenerationResult result = RoomWindowGenerator.GenerateWindows(room, testScene);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(4, result.PlacedCount);
            Assert.AreEqual(0, result.SkippedCount);

            Transform windowsContainer = root.GeneratedStructureRoot.Find(RoomWindowGenerator.GeneratedWindowsContainerName);
            Assert.IsNotNull(windowsContainer);
            Assert.AreEqual(4, windowsContainer.childCount);

            AssertWindowTransform(windowsContainer, "Window_W_N", new Vector3(0.75f, 0.9f, 2.1f), Vector3.back);
            AssertWindowTransform(windowsContainer, "Window_W_S", new Vector3(-0.75f, 1.0f, -2.1f), Vector3.forward);
            AssertWindowTransform(windowsContainer, "Window_W_E", new Vector3(3.1f, 0.85f, 0.4f), Vector3.left);
            AssertWindowTransform(windowsContainer, "Window_W_W", new Vector3(-3.1f, 1.1f, -0.4f), Vector3.left);
        }

        private static void AssertWindowTransform(
            Transform windowsContainer,
            string windowName,
            Vector3 expectedLocalPos,
            Vector3 expectedLocalForward)
        {
            Transform win = windowsContainer.Find(windowName);
            Assert.IsNotNull(win, $"Missing '{windowName}'.");
            Assert.AreEqual(expectedLocalPos.x, win.localPosition.x, 0.0001f);
            Assert.AreEqual(expectedLocalPos.y, win.localPosition.y, 0.0001f);
            Assert.AreEqual(expectedLocalPos.z, win.localPosition.z, 0.0001f);

            Vector3 forward = win.localRotation * Vector3.forward;
            Assert.AreEqual(expectedLocalForward.x, forward.x, 0.001f);
            Assert.AreEqual(expectedLocalForward.y, forward.y, 0.001f);
            Assert.AreEqual(expectedLocalForward.z, forward.z, 0.001f);
        }

        [Test]
        public void GenerateWindows_IgnoresDoorOpeningsAndSkipsMissingPrefabsWithWarning()
        {
            RoomDefinition room = CreateTestRoom("MixedWindowRoom");
            GameObject windowTemplate = CreateWindowTemplate("ValidWindow");

            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.North, -1.2f, 1.2f, 1.2f, 0.9f, "W_Valid") { Prefab = windowTemplate });
            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.North, 1.2f, 1.2f, 1.2f, 0.9f, "W_Missing") { Prefab = null });
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.South, 0f, 1.0f, 2.1f, 0f, "D_Ignored") { Prefab = windowTemplate });
            CreateTrackedRoomRoot(room);

            WindowGenerationResult result = RoomWindowGenerator.GenerateWindows(room, testScene);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(1, result.PlacedCount);
            Assert.AreEqual(1, result.SkippedCount);
            Assert.AreEqual(1, result.Warnings.Count);
            Assert.IsNotNull(result.WindowsContainer.transform.Find("Window_W_Valid"));
            Assert.IsNull(result.WindowsContainer.transform.Find("Window_W_Missing"));
            Assert.IsNull(result.WindowsContainer.transform.Find("Window_D_Ignored"));
        }

        [Test]
        public void GenerateWindows_RegenerateAndUndo_PreservesDoorsWallsFloorCeilingAndManualContainers()
        {
            RoomDefinition room = CreateTestRoom("WindowRegenRoom");
            GameObject windowTemplate = CreateWindowTemplate("WinA");
            GameObject doorTemplate = CreateWindowTemplate("DoorA", width: 1.0f, height: 2.1f);

            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.South, 0f, 1.0f, 2.1f, 0f, "D1") { Prefab = doorTemplate });
            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.North, -1.0f, 1.2f, 1.2f, 0.9f, "W1") { Prefab = windowTemplate });

            RRSRoomRoot root = CreateTrackedRoomRoot(room);
            RoomShellGenerationResult shell = RoomShellGenerator.GenerateRoomShell(room, testScene);
            DoorGenerationResult doors = RoomDoorGenerator.GenerateDoors(room, testScene);
            Assert.IsTrue(shell.Success && doors.Success);

            var manualProp = new GameObject("BrassLamp");
            manualProp.transform.SetParent(root.ManualPropsRoot, false);

            WindowGenerationResult first = RoomWindowGenerator.GenerateWindows(room, testScene);
            Assert.IsTrue(first.Success);
            Assert.AreEqual(1, first.PlacedCount);

            // Add a second window & regenerate.
            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.North, 1.0f, 1.2f, 1.2f, 0.9f, "W2") { Prefab = windowTemplate });
            WindowGenerationResult second = RoomWindowGenerator.GenerateWindows(room, testScene);

            Assert.IsTrue(second.Success);
            Assert.IsTrue(second.ReplacedExisting);
            Assert.AreEqual(2, second.WindowsContainer.transform.childCount);
            Assert.AreSame(shell.FloorResult.FloorObject, root.GeneratedStructureRoot.Find(RoomFloorGenerator.GeneratedFloorContainerName).Find(RoomFloorGenerator.FloorObjectName).gameObject);
            Assert.IsNotNull(root.GeneratedStructureRoot.Find(RoomWallGenerator.GeneratedWallsContainerName));
            Assert.IsNotNull(root.GeneratedStructureRoot.Find(RoomCeilingGenerator.GeneratedCeilingContainerName));
            Assert.AreSame(doors.DoorsContainer, root.GeneratedStructureRoot.Find(RoomDoorGenerator.GeneratedDoorsContainerName).gameObject);
            Assert.AreSame(manualProp.transform, root.ManualPropsRoot.Find("BrassLamp"));

            // Undo regeneration -> restores 1 window.
            Undo.PerformUndo();
            Transform restoredWindows = root.GeneratedStructureRoot.Find(RoomWindowGenerator.GeneratedWindowsContainerName);
            Assert.IsNotNull(restoredWindows);
            Assert.AreEqual(1, restoredWindows.childCount);

            // Undo initial window generation -> removes _Generated_Windows.
            Undo.PerformUndo();
            Assert.IsNull(root.GeneratedStructureRoot.Find(RoomWindowGenerator.GeneratedWindowsContainerName));
        }

        [Test]
        public void GenerateWindows_MissingRootOrInvalidRoom_FailsCleanly()
        {
            RoomDefinition unplaced = CreateTestRoom("Unplaced");
            Assert.IsFalse(RoomWindowGenerator.GenerateWindows(unplaced, testScene).Success);

            RoomDefinition invalid = CreateTestRoom("Invalid", width: -2f);
            CreateTrackedRoomRoot(invalid);
            Assert.IsFalse(RoomWindowGenerator.GenerateWindows(invalid, testScene).Success);
            Assert.IsFalse(RoomWindowGenerator.GenerateWindows((RoomDefinition)null, testScene).Success);
        }
    }
}
