using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase7CScenePolishTests
    {
        private readonly List<Object> createdAssets = new List<Object>();
        private readonly List<GameObject> createdSceneObjects = new List<GameObject>();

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

        [Test]
        public void ToolCoordinator_ActivateTool_DeactivatesConflictingOverlays()
        {
            var layoutOverlay = new RRSSceneViewLayoutOverlay(null, null);
            var wallOverlay = new RRSSceneViewWallOverlay(null);
            var lightingOverlay = new RRSSceneViewLightingOverlay(null, null);

            var coordinator = new RRSSceneViewToolCoordinator
            {
                LayoutOverlay = layoutOverlay,
                WallOverlay = wallOverlay,
                LightingOverlay = lightingOverlay
            };

            coordinator.ActivateTool(RRSSceneViewToolMode.Layout);
            Assert.AreEqual(RRSSceneViewToolMode.Layout, coordinator.ActiveTool);
            Assert.IsTrue(layoutOverlay.IsEnabled);
            Assert.IsFalse(wallOverlay.ShowWalls);
            Assert.IsFalse(lightingOverlay.ShowLightingGuides);

            coordinator.ActivateTool(RRSSceneViewToolMode.Walls);
            Assert.AreEqual(RRSSceneViewToolMode.Walls, coordinator.ActiveTool);
            Assert.IsFalse(layoutOverlay.IsEnabled);
            Assert.IsTrue(wallOverlay.ShowWalls);

            coordinator.DeactivateAllTools();
            Assert.AreEqual(RRSSceneViewToolMode.None, coordinator.ActiveTool);
            Assert.IsFalse(wallOverlay.ShowWalls);

            layoutOverlay.Unregister();
            wallOverlay.Unregister();
            lightingOverlay.Unregister();
        }

        [Test]
        public void ToolCoordinator_IsolateAndRestoreAllRooms_PreservesNonRRSObjects()
        {
            RRSRoomRoot roomA = CreateTestRoom("RoomA");
            RRSRoomRoot roomB = CreateTestRoom("RoomB");
            var unrelated = new GameObject("UnrelatedLight");
            createdSceneObjects.Add(unrelated);

            var coordinator = new RRSSceneViewToolCoordinator();
            Assert.IsTrue(coordinator.IsolateRoom(roomA));
            Assert.IsTrue(coordinator.IsRoomIsolated);
            Assert.IsTrue(roomA.gameObject.activeSelf);
            Assert.IsFalse(roomB.gameObject.activeSelf);
            Assert.IsTrue(unrelated.activeSelf);

            coordinator.RestoreAllRooms();
            Assert.IsFalse(coordinator.IsRoomIsolated);
            Assert.IsTrue(roomA.gameObject.activeSelf);
            Assert.IsTrue(roomB.gameObject.activeSelf);
        }

        [Test]
        public void ToolCoordinator_ToggleContainerVisibility_SupportsUndo()
        {
            RRSRoomRoot room = CreateTestRoom("VisRoom");
            Assert.IsTrue(room.GeneratedStructureRoot.gameObject.activeSelf);

            Assert.IsTrue(RRSSceneViewToolCoordinator.ToggleContainerVisibility(
                room,
                RRSRoomRoot.GeneratedStructureName,
                false));
            Assert.IsFalse(room.GeneratedStructureRoot.gameObject.activeSelf);

            Undo.PerformUndo();
            Assert.IsTrue(room.GeneratedStructureRoot.gameObject.activeSelf);
        }

        [Test]
        public void StudioWindow_InitializesCoordinatorAndCleansUpOnClose()
        {
            RajappanRoomStudioWindow window = EditorWindow.GetWindow<RajappanRoomStudioWindow>();
            Assert.IsNotNull(window.ToolCoordinator);
            window.ToolCoordinator.ActivateTool(RRSSceneViewToolMode.Walls);
            Assert.AreEqual(RRSSceneViewToolMode.Walls, window.ToolCoordinator.ActiveTool);

            window.ToolCoordinator.DeactivateAllTools();
            window.Close();
        }

        private RRSRoomRoot CreateTestRoom(string roomName)
        {
            RoomDefinition def = ScriptableObject.CreateInstance<RoomDefinition>();
            def.name = roomName;
            def.RoomName = roomName;
            def.EnsureRoomId();
            createdAssets.Add(def);

            RoomRootResult result = RoomRootManager.CreateRoomInScene(def, SceneManager.GetActiveScene(), selectInEditor: false);
            Assert.IsTrue(result.Success);
            createdSceneObjects.Add(result.RoomRoot.gameObject);
            return result.RoomRoot;
        }
    }
}
