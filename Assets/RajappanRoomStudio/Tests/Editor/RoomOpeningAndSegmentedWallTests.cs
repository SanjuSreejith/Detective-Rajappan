using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RoomOpeningAndSegmentedWallTests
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
            string roomName = "Kitchen",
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

        [Test]
        public void ComputeSegments_DoorOpening_LeavesExactEmptySpaceAndPreservesArea()
        {
            var door = new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, horizontalOffset: 0f, width: 1.0f, height: 2.1f, verticalOffset: 0f);
            List<WallSegmentRect> segments = WallSegmentationUtility.ComputeSegments(-3.2f, 3.2f, 3.0f, new[] { door });

            // Expected: Left [-3.2, -0.5] x [0, 3.0], Header [-0.5, 0.5] x [2.1, 3.0], Right [0.5, 3.2] x [0, 3.0].
            Assert.AreEqual(3, segments.Count);
            AssertNoSegmentOverlapsOpening(segments, -0.5f, 0.5f, 0f, 2.1f);

            float totalArea = SumArea(segments);
            float expectedArea = (6.4f * 3.0f) - (1.0f * 2.1f);
            Assert.AreEqual(expectedArea, totalArea, 0.0001f);
        }

        [Test]
        public void ComputeSegments_WindowOpening_RetainsSillAndHeader()
        {
            var window = new RoomOpening(RoomOpeningType.Window, RoomWallSide.East, horizontalOffset: 0f, width: 1.2f, height: 1.2f, verticalOffset: 0.9f);
            List<WallSegmentRect> segments = WallSegmentationUtility.ComputeSegments(-2.0f, 2.0f, 3.0f, new[] { window });

            // Expected: Left, Sill [0, 0.9], Header [2.1, 3.0], Right -> 4 segments.
            Assert.AreEqual(4, segments.Count);
            AssertNoSegmentOverlapsOpening(segments, -0.6f, 0.6f, 0.9f, 2.1f);

            float totalArea = SumArea(segments);
            float expectedArea = (4.0f * 3.0f) - (1.2f * 1.2f);
            Assert.AreEqual(expectedArea, totalArea, 0.0001f);
        }

        [Test]
        public void GenerateWalls_DoorAndWindowOnSameWall_GeneratesNonOverlappingSegments()
        {
            RoomDefinition room = CreateTestRoom("Hall", width: 6.0f, length: 4.0f, wallHeight: 3.0f, wallThickness: 0.2f);
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, horizontalOffset: -1.5f, width: 1.0f, height: 2.1f, verticalOffset: 0f));
            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.North, horizontalOffset: 1.5f, width: 1.2f, height: 1.2f, verticalOffset: 0.9f));
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            WallGenerationResult result = RoomWallGenerator.GenerateWalls(room, testScene);

            Assert.IsTrue(result.Success);
            Transform northGroup = result.WallsContainer.transform.Find(RoomWallGenerator.WallNorthName);
            Assert.IsNotNull(northGroup);
            // Left, DoorHeader, Middle, WindowSill, WindowHeader, Right => 6 segments.
            Assert.AreEqual(6, northGroup.childCount);

            // Other 3 walls have 0 openings -> single solid mesh each.
            Assert.IsNotNull(result.WallsContainer.transform.Find(RoomWallGenerator.WallSouthName).GetComponent<MeshFilter>());
            Assert.IsNotNull(result.WallsContainer.transform.Find(RoomWallGenerator.WallEastName).GetComponent<MeshFilter>());
            Assert.IsNotNull(result.WallsContainer.transform.Find(RoomWallGenerator.WallWestName).GetComponent<MeshFilter>());

            // Verify raycast through doorway center at Y = 1.0m passes freely.
            Vector3 doorWorldCenter = root.transform.TransformPoint(new Vector3(-1.5f, 1.0f, 1.5f));
            Assert.IsFalse(Physics.Raycast(doorWorldCenter, Vector3.forward, 2.0f), "Doorway should be open for raycast/player passage.");
        }

        [Test]
        public void GenerateWalls_OpeningsOnDifferentWalls_SegmentsEachWallIndependently()
        {
            RoomDefinition room = CreateTestRoom("Study", width: 5.0f, length: 4.0f, wallHeight: 3.0f, wallThickness: 0.2f);
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.South, horizontalOffset: 0f, width: 1.0f, height: 2.1f, verticalOffset: 0f));
            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.West, horizontalOffset: 0f, width: 1.2f, height: 1.1f, verticalOffset: 1.0f));
            CreateTrackedRoomRoot(room);

            WallGenerationResult result = RoomWallGenerator.GenerateWalls(room, testScene);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(3, result.WallsContainer.transform.Find(RoomWallGenerator.WallSouthName).childCount);
            Assert.AreEqual(4, result.WallsContainer.transform.Find(RoomWallGenerator.WallWestName).childCount);
            Assert.AreEqual(0, result.WallsContainer.transform.Find(RoomWallGenerator.WallNorthName).childCount);
            Assert.AreEqual(0, result.WallsContainer.transform.Find(RoomWallGenerator.WallEastName).childCount);
        }

        [Test]
        public void Validate_InvalidOpeningDimensionsOutOfBoundsAndOverlaps_ReturnsErrors()
        {
            RoomDefinition room = CreateTestRoom("ValidationRoom", width: 4.0f, length: 4.0f, wallHeight: 3.0f, wallThickness: 0.2f);

            // Invalid dimensions + negative vertical offset + empty ID.
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, width: 0f, height: -1f, verticalOffset: -0.2f, openingId: "") { OpeningId = "" });
            // Out of horizontal bounds on East (usable span [-2, 2]).
            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.East, horizontalOffset: 1.8f, width: 1.0f, height: 1.0f, verticalOffset: 1.0f));
            // Out of vertical bounds (top 3.5 > 3.0).
            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.West, horizontalOffset: 0f, width: 1.0f, height: 1.5f, verticalOffset: 2.0f));
            // Two overlapping openings on South.
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.South, horizontalOffset: 0f, width: 1.2f, height: 2.1f, verticalOffset: 0f));
            room.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.South, horizontalOffset: 0.4f, width: 1.0f, height: 1.0f, verticalOffset: 1.0f));

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(room);

            Assert.IsFalse(RoomDefinitionValidator.IsValid(room));
            Assert.IsTrue(issues.Exists(i => i.Field == "Openings[0].OpeningId"));
            Assert.IsTrue(issues.Exists(i => i.Field == "Openings[0].Width"));
            Assert.IsTrue(issues.Exists(i => i.Field == "Openings[0].Height"));
            Assert.IsTrue(issues.Exists(i => i.Field == "Openings[0].VerticalOffset"));
            Assert.IsTrue(issues.Exists(i => i.Field == "Openings[1].HorizontalOffset"));
            Assert.IsTrue(issues.Exists(i => i.Field == "Openings[2].Height"));
            Assert.IsTrue(issues.Exists(i => i.Field == "Openings[4]"));

            CreateTrackedRoomRoot(room);
            WallGenerationResult wallResult = RoomWallGenerator.GenerateWalls(room, testScene);
            Assert.IsFalse(wallResult.Success, "Invalid openings must prevent wall generation.");
        }

        [Test]
        public void GenerateWalls_RegenerateAndUndo_PreservesFloorCeilingAndManualContainers()
        {
            RoomDefinition room = CreateTestRoom("RegenRoom", width: 5.0f, length: 4.0f, wallHeight: 3.0f, wallThickness: 0.2f);
            RRSRoomRoot root = CreateTrackedRoomRoot(room);

            FloorGenerationResult floorResult = RoomFloorGenerator.GenerateFloor(room, testScene);
            CeilingGenerationResult ceilingResult = RoomCeilingGenerator.GenerateCeiling(room, testScene);
            Assert.IsTrue(floorResult.Success && ceilingResult.Success);

            var manualProp = new GameObject("ManualLamp");
            manualProp.transform.SetParent(root.ManualPropsRoot, false);

            // First generation: 0 openings.
            WallGenerationResult first = RoomWallGenerator.GenerateWalls(room, testScene);
            Assert.IsTrue(first.Success);

            // Add door & regenerate.
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f, 0f));
            WallGenerationResult second = RoomWallGenerator.GenerateWalls(room, testScene);
            Assert.IsTrue(second.Success);
            Assert.IsTrue(second.ReplacedExisting);
            Assert.AreEqual(3, second.WallsContainer.transform.Find(RoomWallGenerator.WallNorthName).childCount);
            Assert.AreSame(floorResult.FloorObject, root.GeneratedStructureRoot.Find(RoomFloorGenerator.GeneratedFloorContainerName).Find(RoomFloorGenerator.FloorObjectName).gameObject);
            Assert.AreSame(ceilingResult.CeilingObject, root.GeneratedStructureRoot.Find(RoomCeilingGenerator.GeneratedCeilingContainerName).Find(RoomCeilingGenerator.CeilingObjectName).gameObject);
            Assert.AreSame(manualProp.transform, root.ManualPropsRoot.Find("ManualLamp"));

            // Undo restores unsegmented 4-wall state.
            Undo.PerformUndo();
            Transform restoredNorth = root.GeneratedStructureRoot
                .Find(RoomWallGenerator.GeneratedWallsContainerName)
                .Find(RoomWallGenerator.WallNorthName);
            Assert.IsNotNull(restoredNorth.GetComponent<MeshFilter>());
            Assert.AreEqual(0, restoredNorth.childCount);
        }

        [Test]
        public void OpeningPresets_AllDefaultsAreValidWithinStandardRoom()
        {
            RoomDefinition room = CreateTestRoom("PresetRoom", width: 5.0f, length: 4.0f, wallHeight: 3.0f);

            foreach (RoomOpeningPreset preset in System.Enum.GetValues(typeof(RoomOpeningPreset)))
            {
                RoomOpening opening = RoomOpeningPresets.Create(preset, RoomWallSide.North, horizontalOffset: 0f);
                room.Openings.Clear();
                room.Openings.Add(opening);

                Assert.IsTrue(RoomDefinitionValidator.IsValid(room), $"Preset {preset} should be valid in a 5x4x3m room.");
            }
        }

        private static void AssertNoSegmentOverlapsOpening(
            List<WallSegmentRect> segments,
            float oUMin,
            float oUMax,
            float oVMin,
            float oVMax)
        {
            const float eps = 0.0001f;
            for (int i = 0; i < segments.Count; i++)
            {
                WallSegmentRect s = segments[i];
                Assert.Greater(s.Width, eps);
                Assert.Greater(s.Height, eps);
                float overlapU = Mathf.Min(s.UMax, oUMax) - Mathf.Max(s.UMin, oUMin);
                float overlapV = Mathf.Min(s.VMax, oVMax) - Mathf.Max(s.VMin, oVMin);
                Assert.IsFalse(overlapU > eps && overlapV > eps, $"Segment {i} overlaps opening.");
            }
        }

        private static float SumArea(List<WallSegmentRect> segments)
        {
            float sum = 0f;
            for (int i = 0; i < segments.Count; i++)
            {
                sum += segments[i].Width * segments[i].Height;
            }

            return sum;
        }
    }
}
