using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio;
using RajappanRoomStudio.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public sealed class RRSPhase8BExportTests
    {
        private readonly List<Object> createdAssets = new List<Object>();
        private readonly List<GameObject> createdObjects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < createdObjects.Count; i++)
            {
                if (createdObjects[i] != null)
                {
                    Object.DestroyImmediate(createdObjects[i]);
                }
            }
            createdObjects.Clear();

            for (int i = 0; i < createdAssets.Count; i++)
            {
                if (createdAssets[i] != null)
                {
                    Object.DestroyImmediate(createdAssets[i]);
                }
            }
            createdAssets.Clear();
        }

        private RoomDefinition CreateMemoryRoom(string name, string id)
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.RoomName = name;
            room.RoomId = id;
            createdAssets.Add(room);
            return room;
        }

        private RRSRoomRoot CreatePopulatedSceneRoot(RoomDefinition room, Vector3 pos)
        {
            var go = new GameObject($"RRS_Room_{room.RoomName}");
            go.transform.position = pos;
            createdObjects.Add(go);

            var gen = new GameObject(RRSRoomRoot.GeneratedStructureName);
            gen.transform.SetParent(go.transform, false);
            var wall = new GameObject("Wall_North");
            wall.transform.SetParent(gen.transform, false);

            var furn = new GameObject(RRSRoomRoot.PlacedFurnitureName);
            furn.transform.SetParent(go.transform, false);
            var chair = new GameObject("Chair_01");
            chair.transform.SetParent(furn.transform, false);

            var previewTemp = new GameObject("_RRS_Preview_Gizmo");
            previewTemp.transform.SetParent(furn.transform, false);

            var lightContainer = new GameObject(RRSRoomRoot.GeneratedLightingName);
            lightContainer.transform.SetParent(go.transform, false);
            var lightGo = new GameObject("PointLight_01");
            lightGo.transform.SetParent(lightContainer.transform, false);

            var root = go.AddComponent<RRSRoomRoot>();
            root.Initialize(room, gen.transform, null, null, null, null);
            root.SetPlacedFurnitureRoot(furn.transform);
            return root;
        }

        [Test]
        public void ExportValidator_DetectsInvalidDestinationAndMissingRoomDefinition()
        {
            var config = new RRSExportConfig
            {
                ExportMode = RRSExportMode.PrefabAsset,
                DestinationFolder = "C:/OutsideAssets",
                ExportName = "TestExport"
            };

            var emptyGo = new GameObject("EmptyRoot");
            createdObjects.Add(emptyGo);
            var badRoot = emptyGo.AddComponent<RRSRoomRoot>();

            ExportValidationReport report = RRSExportValidator.ValidateForExport(config, new[] { badRoot });

            Assert.IsFalse(report.CanProceed);
            Assert.GreaterOrEqual(report.ErrorCount, 2);
        }

        [Test]
        public void ExportUtility_BuildPreview_IsNonDestructiveAndListsContainers()
        {
            RoomDefinition room = CreateMemoryRoom("Hall", "r_hall");
            RRSRoomRoot root = CreatePopulatedSceneRoot(room, Vector3.zero);

            var config = new RRSExportConfig
            {
                ExportName = "HallTest",
                ExportMode = RRSExportMode.SceneHierarchy
            };

            int childCountBefore = root.transform.childCount;
            RRSExportPreview preview = RRSExportUtility.BuildPreview(config, new[] { root });

            Assert.AreEqual(1, preview.RoomCount);
            Assert.AreEqual("HallTest_Export", preview.ExpectedRootName);
            Assert.IsTrue(preview.HierarchyLines.Exists(l => l.Contains("Room_Hall")));
            Assert.IsTrue(preview.HierarchyLines.Exists(l => l.Contains("Structure")));
            Assert.IsTrue(preview.HierarchyLines.Exists(l => l.Contains("Furniture")));
            Assert.IsTrue(preview.HierarchyLines.Exists(l => l.Contains("Lighting")));
            Assert.AreEqual(childCountBefore, root.transform.childCount);
        }

        [Test]
        public void ExportUtility_ExecuteExport_SceneHierarchy_PreservesSourceAndSkipsPreviewObjects()
        {
            RoomDefinition room = CreateMemoryRoom("Study", "r_study");
            RRSRoomRoot sourceRoot = CreatePopulatedSceneRoot(room, new Vector3(4f, 0f, 2f));

            var config = new RRSExportConfig
            {
                ExportName = "StudyExport",
                ExportMode = RRSExportMode.SceneHierarchy,
                PreserveRoomRoots = false,
                IncludeLighting = false
            };

            RRSExportResult result = RRSExportUtility.ExecuteExport(config, new[] { sourceRoot });
            Assert.IsTrue(result.Success);
            Assert.IsNotNull(result.ExportedSceneRoot);
            createdObjects.Add(result.ExportedSceneRoot);

            Transform exportedRoom = result.ExportedSceneRoot.transform.Find("Room_Study");
            Assert.IsNotNull(exportedRoom);
            Assert.IsNull(exportedRoom.GetComponent<RRSRoomRoot>(), "PreserveRoomRoots=false should omit RRSRoomRoot.");
            Assert.IsNotNull(exportedRoom.Find("Structure/Wall_North"));
            Assert.IsNotNull(exportedRoom.Find("Furniture/Chair_01"));
            Assert.IsNull(exportedRoom.Find("Furniture/_RRS_Preview_Gizmo"), "Temporary preview objects must not be exported.");
            Assert.IsNull(exportedRoom.Find("Lighting"), "IncludeLighting=false should exclude Lighting.");

            // Source remains untouched
            Assert.IsNotNull(sourceRoot.transform.Find(RRSRoomRoot.GeneratedLightingName));
            Assert.IsNotNull(sourceRoot.GetComponent<RRSRoomRoot>());
        }

        [Test]
        public void ExportUtility_ExecuteExport_HouseDuplicateCopy_ExportsMultipleRooms()
        {
            RoomDefinition r1 = CreateMemoryRoom("Entrance", "r1");
            RoomDefinition r2 = CreateMemoryRoom("Living", "r2");
            RRSRoomRoot root1 = CreatePopulatedSceneRoot(r1, Vector3.zero);
            RRSRoomRoot root2 = CreatePopulatedSceneRoot(r2, new Vector3(8f, 0f, 0f));

            var house = ScriptableObject.CreateInstance<HouseDefinition>();
            house.HouseName = "KeralaHouse";
            house.AddRoom(r1);
            house.AddRoom(r2);
            createdAssets.Add(house);

            var config = new RRSExportConfig
            {
                ExportName = "KeralaHouse",
                ExportMode = RRSExportMode.DuplicateCopy,
                TargetScope = RRSExportTargetScope.ActiveHouse,
                TargetHouse = house,
                PreserveRoomRoots = true
            };

            List<RRSRoomRoot> resolved = RRSExportUtility.ResolveTargetRooms(config, null, SceneManager.GetActiveScene());
            Assert.AreEqual(2, resolved.Count);

            RRSExportResult result = RRSExportUtility.ExecuteExport(config, resolved);
            Assert.IsTrue(result.Success);
            Assert.IsNotNull(result.ExportedSceneRoot);
            createdObjects.Add(result.ExportedSceneRoot);

            Assert.AreEqual("KeralaHouse_ExportCopy", result.ExportedSceneRoot.name);
            Assert.IsNotNull(result.ExportedSceneRoot.transform.Find("Room_Entrance"));
            Assert.IsNotNull(result.ExportedSceneRoot.transform.Find("Room_Living"));
            Assert.IsNotNull(result.ExportedSceneRoot.transform.Find("Room_Entrance").GetComponent<RRSRoomRoot>());
        }
    }
}
