using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase5CLayoutPlannerTests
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
        public void ComputeRoomFootprint_AxisAlignedAndRotated_ComputesExactWorldCorners()
        {
            RRSRoomRoot root = CreateTestRoom("Hall", 6f, 4f);
            root.transform.position = new Vector3(10f, 1.5f, -4f);
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            RoomFootprintInfo fp = RRSLayoutPlannerUtility.ComputeRoomFootprint(root);

            Assert.IsNotNull(fp);
            Assert.IsTrue(fp.HasValidDefinition);
            Assert.AreEqual(6f, fp.Width);
            Assert.AreEqual(4f, fp.Length);
            Assert.AreEqual(new Vector3(10f, 1.5f, -4f), fp.WorldCenter);
            // Rotated 90 deg around Y: local +X (width 6) maps to world -Z; local +Z (length 4) maps to world +X.
            Assert.That(fp.RightAxis.z, Is.EqualTo(-1f).Within(0.001f));
            Assert.That(fp.ForwardAxis.x, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void ComputeRoomFootprint_MissingRoomDefinition_FallsBackGracefully()
        {
            var go = new GameObject("RRS_Room_NoDef");
            createdSceneObjects.Add(go);
            RRSRoomRoot root = go.AddComponent<RRSRoomRoot>();

            RoomFootprintInfo fp = RRSLayoutPlannerUtility.ComputeRoomFootprint(root);

            Assert.IsNotNull(fp);
            Assert.IsFalse(fp.HasValidDefinition);
            Assert.AreEqual(RoomDefinition.DefaultWidth, fp.Width);
            Assert.AreEqual(RoomDefinition.DefaultLength, fp.Length);
        }

        [Test]
        public void CheckRoomSpatialConflicts_EmptyOrSingleRoom_ReturnsNoConflicts()
        {
            var conflicts = new List<RoomSpatialConflict>();
            RRSLayoutPlannerUtility.CheckRoomSpatialConflicts(new List<RoomFootprintInfo>(), conflicts);
            Assert.AreEqual(0, conflicts.Count);

            RRSRoomRoot single = CreateTestRoom("Single", 4f, 4f);
            RRSLayoutPlannerUtility.CheckRoomSpatialConflicts(
                new[] { RRSLayoutPlannerUtility.ComputeRoomFootprint(single) },
                conflicts);
            Assert.AreEqual(0, conflicts.Count);
        }

        [Test]
        public void CheckRoomSpatialConflicts_OverlappingAxisAlignedAndRotated_DetectsOverlap()
        {
            RRSRoomRoot r1 = CreateTestRoom("RoomA", 6f, 4f);
            RRSRoomRoot r2 = CreateTestRoom("RoomB", 6f, 4f);
            r2.transform.position = new Vector3(4f, 0f, 0f);
            r2.transform.rotation = Quaternion.Euler(0f, 35f, 0f);

            var conflicts = new List<RoomSpatialConflict>();
            RRSLayoutPlannerUtility.CheckRoomSpatialConflicts(
                new[]
                {
                    RRSLayoutPlannerUtility.ComputeRoomFootprint(r1),
                    RRSLayoutPlannerUtility.ComputeRoomFootprint(r2)
                },
                conflicts);

            Assert.AreEqual(1, conflicts.Count);
            Assert.IsTrue(conflicts[0].IsOverlap);
        }

        [Test]
        public void CheckRoomSpatialConflicts_SeparatedRotatedRooms_ReturnsNoOverlap()
        {
            RRSRoomRoot r1 = CreateTestRoom("Room1", 4f, 4f);
            RRSRoomRoot r2 = CreateTestRoom("Room2", 4f, 4f);
            r1.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            r2.transform.position = new Vector3(6.5f, 0f, 0f);
            r2.transform.rotation = Quaternion.Euler(0f, 45f, 0f);

            var conflicts = new List<RoomSpatialConflict>();
            RRSLayoutPlannerUtility.CheckRoomSpatialConflicts(
                new[]
                {
                    RRSLayoutPlannerUtility.ComputeRoomFootprint(r1),
                    RRSLayoutPlannerUtility.ComputeRoomFootprint(r2)
                },
                conflicts);

            Assert.AreEqual(0, conflicts.Count);
        }

        [Test]
        public void CheckRoomSpatialConflicts_ProximityMargin_DetectsTooCloseRooms()
        {
            RRSRoomRoot r1 = CreateTestRoom("RoomNearA", 4f, 4f);
            RRSRoomRoot r2 = CreateTestRoom("RoomNearB", 4f, 4f);
            // Edge-to-edge gap = 0.4m (center distance 4.4m for 4m wide rooms).
            r2.transform.position = new Vector3(4.4f, 0f, 0f);

            var conflicts = new List<RoomSpatialConflict>();
            RRSLayoutPlannerUtility.CheckRoomSpatialConflicts(
                new[]
                {
                    RRSLayoutPlannerUtility.ComputeRoomFootprint(r1),
                    RRSLayoutPlannerUtility.ComputeRoomFootprint(r2)
                },
                conflicts,
                minClearanceMargin: 1.0f);

            Assert.AreEqual(1, conflicts.Count);
            Assert.IsFalse(conflicts[0].IsOverlap);
            Assert.That(conflicts[0].SeparationDistance, Is.EqualTo(0.4f).Within(0.02f));
        }

        [Test]
        public void SnapRoomWorldPositionXZ_PreservesYAndRespectsToggle()
        {
            var raw = new Vector3(1.37f, 2.75f, -0.82f);

            Vector3 snapped = RRSLayoutPlannerUtility.SnapRoomWorldPositionXZ(raw, true, 0.5f);
            Assert.That(snapped.x, Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(snapped.y, Is.EqualTo(2.75f).Within(0.001f));
            Assert.That(snapped.z, Is.EqualTo(-1.0f).Within(0.001f));

            Vector3 unsnapped = RRSLayoutPlannerUtility.SnapRoomWorldPositionXZ(raw, false, 0.5f);
            Assert.AreEqual(raw, unsnapped);
        }

        [Test]
        public void SnapRoomWorldRotation_SnapsYawAndRespectsToggle()
        {
            Quaternion raw = Quaternion.Euler(0f, 22f, 0f);

            Quaternion snapped = RRSLayoutPlannerUtility.SnapRoomWorldRotation(raw, true, 15f);
            Assert.That(snapped.eulerAngles.y, Is.EqualTo(15f).Within(0.01f));

            Quaternion unsnapped = RRSLayoutPlannerUtility.SnapRoomWorldRotation(raw, false, 15f);
            Assert.That(unsnapped.eulerAngles.y, Is.EqualTo(22f).Within(0.01f));
        }

        [Test]
        public void MoveAndRotateRoomRootWithUndo_PreservesChildStructureAndDoesNotModifyDefinition()
        {
            RRSRoomRoot root = CreateTestRoom("PreserveRoom", 5f, 4f);
            root.transform.position = new Vector3(0f, 3.0f, 0f);

            var childWall = new GameObject("Wall_North");
            childWall.transform.SetParent(root.GeneratedStructureRoot, false);
            childWall.transform.localPosition = new Vector3(0f, 1.5f, 2f);

            float originalWidth = root.RoomDefinition.Width;

            RRSLayoutPlannerUtility.MoveRoomRootWithUndo(root, new Vector3(8f, 99f, -3f), preserveHeight: true);
            RRSLayoutPlannerUtility.RotateRoomRootWithUndo(root, Quaternion.Euler(0f, 90f, 0f));

            Assert.AreEqual(new Vector3(8f, 3.0f, -3f), root.transform.position);
            Assert.That(root.transform.eulerAngles.y, Is.EqualTo(90f).Within(0.01f));
            Assert.AreEqual(new Vector3(0f, 1.5f, 2f), childWall.transform.localPosition);
            Assert.AreEqual(originalWidth, root.RoomDefinition.Width);
        }

        [Test]
        public void IsWorldPointInsideFootprint_HitTestsRotatedRoomCorrectly()
        {
            RRSRoomRoot root = CreateTestRoom("HitRoom", 6f, 2f);
            root.transform.position = new Vector3(5f, 0f, 5f);
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            RoomFootprintInfo fp = RRSLayoutPlannerUtility.ComputeRoomFootprint(root);

            // Along Z (was local X, width 6 -> ±3m)
            Assert.IsTrue(RRSLayoutPlannerUtility.IsWorldPointInsideFootprint(fp, new Vector3(5f, 0f, 7.5f)));
            // Along X (was local Z, length 2 -> ±1m)
            Assert.IsFalse(RRSLayoutPlannerUtility.IsWorldPointInsideFootprint(fp, new Vector3(7.0f, 0f, 5f)));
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
