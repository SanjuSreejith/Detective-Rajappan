using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public sealed class RRSPhase8AHouseWorkflowTests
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

        private HouseDefinition CreateMemoryHouse(string name, string id = "house_01")
        {
            var house = ScriptableObject.CreateInstance<HouseDefinition>();
            house.HouseName = name;
            house.HouseId = id;
            createdAssets.Add(house);
            return house;
        }

        private RoomDefinition CreateMemoryRoom(string name, string id, RoomType type, float width, float length)
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.RoomName = name;
            room.RoomId = id;
            room.RoomType = type;
            room.Width = width;
            room.Length = length;
            createdAssets.Add(room);
            return room;
        }

        private RRSRoomRoot CreateSceneRoot(RoomDefinition room, Vector3 position)
        {
            var go = new GameObject($"RRS_Room_{room.RoomName}");
            go.transform.position = position;
            var root = go.AddComponent<RRSRoomRoot>();
            root.Initialize(room, null, null, null, null, null);
            createdObjects.Add(go);
            return root;
        }

        [Test]
        public void HouseDefinition_CreationAndValidation_DetectsInvalidAndMissingEntries()
        {
            HouseDefinition house = CreateMemoryHouse(string.Empty, string.Empty);
            house.Settings.DefaultWallHeight = 0f;
            house.Rooms.Add(null);

            List<RoomValidationIssue> issues = HouseDefinitionValidator.Validate(house);

            Assert.IsTrue(issues.Exists(i => i.Severity == RoomValidationSeverity.Error && i.Field == nameof(house.HouseId)));
            Assert.IsTrue(issues.Exists(i => i.Severity == RoomValidationSeverity.Error && i.Field == nameof(house.HouseName)));
            Assert.IsTrue(issues.Exists(i => i.Severity == RoomValidationSeverity.Error && i.Field == "Settings.DefaultWallHeight"));
            Assert.IsTrue(issues.Exists(i => i.Severity == RoomValidationSeverity.Error && i.Field == "Rooms[0]"));
        }

        [Test]
        public void HouseManager_AssociateAndRemoveRoom_IsNonDestructive()
        {
            HouseDefinition house = CreateMemoryHouse("Test Villa");
            RoomDefinition room = CreateMemoryRoom("Kitchen", "room_kitchen", RoomType.Kitchen, 4f, 5f);
            RRSRoomRoot root = CreateSceneRoot(room, Vector3.zero);

            Assert.IsTrue(RRSHouseManager.AssociateRoom(house, room));
            Assert.IsFalse(RRSHouseManager.AssociateRoom(house, room), "Duplicate association should return false.");
            Assert.IsTrue(house.ContainsRoom(room));

            Assert.IsTrue(RRSHouseManager.RemoveRoomAssociation(house, room));
            Assert.IsFalse(house.ContainsRoom(room));
            Assert.IsNotNull(room, "Removing association must not destroy RoomDefinition.");
            Assert.IsNotNull(root, "Removing association must not destroy scene RRSRoomRoot.");
        }

        [Test]
        public void HouseManager_BuildHouseSummary_CalculatesAccurateMetrics()
        {
            HouseDefinition house = CreateMemoryHouse("Summary House");
            RoomDefinition living = CreateMemoryRoom("Living", "r1", RoomType.LivingRoom, 6f, 5f);
            RoomDefinition bath = CreateMemoryRoom("Bath", "r2", RoomType.Bathroom, 2f, 3f);
            RoomDefinition missingFromScene = CreateMemoryRoom("Attic", "r3", RoomType.Other, 4f, 4f);

            RRSHouseManager.AssociateRoom(house, living);
            RRSHouseManager.AssociateRoom(house, bath);
            RRSHouseManager.AssociateRoom(house, missingFromScene);
            house.Rooms.Add(null); // missing reference

            RRSRoomRoot livingRoot = CreateSceneRoot(living, Vector3.zero);
            RRSRoomRoot bathRoot = CreateSceneRoot(bath, new Vector3(10f, 0f, 0f));

            HouseOverviewSummary summary = RRSHouseManager.BuildHouseSummary(
                house,
                SceneManager.GetActiveScene(),
                new[] { livingRoot, bathRoot },
                includeValidation: true);

            Assert.AreEqual(4, summary.TotalAssociatedEntries);
            Assert.AreEqual(3, summary.ValidRoomReferences);
            Assert.AreEqual(1, summary.MissingRoomReferences);
            Assert.AreEqual(2, summary.RoomsInScene);
            Assert.AreEqual(1, summary.RoomsAbsentFromScene);
            Assert.AreEqual(30f + 6f + 16f, summary.TotalApproximateFloorArea, 0.01f);
            Assert.AreEqual(1, summary.RoomTypeDistribution[RoomType.LivingRoom]);
            Assert.AreEqual(1, summary.RoomTypeDistribution[RoomType.Bathroom]);
            Assert.AreEqual(1, summary.RoomTypeDistribution[RoomType.Other]);
        }

        [Test]
        public void HouseValidator_DetectsDuplicateRoomIdsAndSpatialOverlaps()
        {
            HouseDefinition house = CreateMemoryHouse("Overlap House");
            RoomDefinition roomA = CreateMemoryRoom("Room A", "dup_id", RoomType.Bedroom, 5f, 5f);
            RoomDefinition roomB = CreateMemoryRoom("Room B", "dup_id", RoomType.Bedroom, 5f, 5f);

            RRSHouseManager.AssociateRoom(house, roomA);
            RRSHouseManager.AssociateRoom(house, roomB);

            RRSRoomRoot rootA = CreateSceneRoot(roomA, Vector3.zero);
            RRSRoomRoot rootB = CreateSceneRoot(roomB, new Vector3(1f, 0f, 0f)); // overlaps roomA

            HouseValidationReport report = RRSHouseValidator.ValidateHouse(
                house,
                SceneManager.GetActiveScene(),
                new[] { rootA, rootB });

            Assert.IsTrue(report.Issues.Exists(i => i.Category == HouseIssueCategory.DuplicateIdentity && i.Severity == HouseIssueSeverity.Error));
            Assert.IsTrue(report.Issues.Exists(i => i.Category == HouseIssueCategory.SpatialOverlap && i.Severity == HouseIssueSeverity.Error));
            Assert.IsTrue(report.Issues.Exists(i => i.Category == HouseIssueCategory.Connectivity && i.Severity == HouseIssueSeverity.Warning));
        }

        [Test]
        public void HouseManager_OrganizeAndUnpackHouseRoot_PreservesWorldTransformAndUndo()
        {
            HouseDefinition house = CreateMemoryHouse("Hierarchy House");
            RoomDefinition room = CreateMemoryRoom("Study", "r_study", RoomType.Study, 4f, 4f);
            RRSHouseManager.AssociateRoom(house, room);

            Vector3 originalPos = new Vector3(3.5f, 0f, -2.25f);
            RRSRoomRoot root = CreateSceneRoot(room, originalPos);

            GameObject houseRoot = RRSHouseManager.OrganizeRoomsUnderHouseRoot(house, new[] { root });
            Assert.IsNotNull(houseRoot);
            createdObjects.Add(houseRoot);
            Assert.AreEqual(houseRoot.transform, root.transform.parent);
            Assert.Less(Vector3.Distance(originalPos, root.transform.position), 0.001f);

            RRSHouseManager.UnpackRoomsFromHouseRoot(houseRoot);
            Assert.IsNull(root.transform.parent);
            Assert.Less(Vector3.Distance(originalPos, root.transform.position), 0.001f);
        }
    }
}
