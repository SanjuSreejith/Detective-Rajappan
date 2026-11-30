using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase6COpeningConstructionTests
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
        public void OpeningPresets_ApplyPreset_UpdatesTargetWithoutModifyingUnrelatedOpenings()
        {
            RoomOpening target = new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0.5f, 0.9f, 2.1f, 0f);
            RoomOpening unrelated = new RoomOpening(RoomOpeningType.Window, RoomWallSide.East, -0.4f, 1.0f, 1.0f, 0.9f);
            string targetId = target.OpeningId;

            RoomOpeningPresets.ApplyPreset(target, RoomOpeningPreset.MainEntryDoor);

            Assert.AreEqual(targetId, target.OpeningId);
            Assert.AreEqual(RoomWallSide.North, target.Wall);
            Assert.AreEqual(0.5f, target.HorizontalOffset);
            Assert.AreEqual(1.10f, target.Width);
            Assert.AreEqual(2.20f, target.Height);

            Assert.AreEqual(1.0f, unrelated.Width);
            Assert.AreEqual(RoomWallSide.East, unrelated.Wall);
        }

        [Test]
        public void OpeningPresets_KeralaTraditionalWindowAndGuestRoomDoor_HaveExpectedDimensions()
        {
            RoomOpening keralaWin = RoomOpeningPresets.Create(RoomOpeningPreset.KeralaTraditionalWindow, RoomWallSide.South, 0f);
            Assert.AreEqual(RoomOpeningType.Window, keralaWin.OpeningType);
            Assert.AreEqual(1.40f, keralaWin.Width);
            Assert.AreEqual(1.40f, keralaWin.Height);
            Assert.AreEqual(0.75f, keralaWin.VerticalOffset);

            RoomOpening guestDoor = RoomOpeningPresets.Create(RoomOpeningPreset.GuestRoomDoor, RoomWallSide.West, 0.2f);
            Assert.AreEqual(RoomOpeningType.Door, guestDoor.OpeningType);
            Assert.AreEqual(0.95f, guestDoor.Width);
            Assert.AreEqual(2.10f, guestDoor.Height);
            Assert.AreEqual(0f, guestDoor.VerticalOffset);
        }

        [Test]
        public void OpeningConstruction_FrameTrimThreshold_CloneAndResetIndependently()
        {
            var opening = new RoomOpening();
            opening.FrameConfig.Enabled = true;
            opening.FrameConfig.FrameThickness = 0.09f;
            opening.FrameConfig.FrameDepthOffset = 0.02f;
            opening.TrimConfig.Enabled = true;
            opening.TrimConfig.TrimWidth = 0.12f;
            opening.ThresholdConfig.Enabled = true;
            opening.ThresholdConfig.ThresholdHeight = 0.03f;

            RoomOpeningFrameConfig clonedFrame = opening.FrameConfig.Clone();
            clonedFrame.FrameThickness = 0.25f;
            Assert.AreEqual(0.09f, opening.FrameConfig.FrameThickness);

            opening.FrameConfig.Reset();
            opening.TrimConfig.Reset();
            opening.ThresholdConfig.Reset();

            Assert.IsFalse(opening.FrameConfig.Enabled);
            Assert.IsFalse(opening.TrimConfig.Enabled);
            Assert.IsFalse(opening.ThresholdConfig.Enabled);
        }

        [Test]
        public void GenerateDoors_WithFrameTrimThresholdPrefabs_InstantiatesChildrenSafely()
        {
            RRSRoomRoot root = CreateTestRoom("DoorConstructionRoom", 5f, 4f);

            GameObject doorPrefab = CreateDummyPrefab("DummyDoor");
            GameObject framePrefab = CreateDummyPrefab("DummyFrame");
            GameObject trimPrefab = CreateDummyPrefab("DummyTrim");
            GameObject threshPrefab = CreateDummyPrefab("DummyThreshold");

            var door = new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f, 0f)
            {
                Prefab = doorPrefab
            };
            door.FrameConfig.Enabled = true;
            door.FrameConfig.FramePrefab = framePrefab;
            door.FrameConfig.FrameDepthOffset = 0.05f;
            door.TrimConfig.Enabled = true;
            door.TrimConfig.TrimPrefab = trimPrefab;
            door.ThresholdConfig.Enabled = true;
            door.ThresholdConfig.ThresholdPrefab = threshPrefab;

            root.RoomDefinition.Openings.Add(door);

            DoorGenerationResult result = RoomDoorGenerator.GenerateDoors(root);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(1, result.PlacedCount);
            Transform doorTransform = result.DoorsContainer.transform.GetChild(0);
            Assert.IsNotNull(doorTransform.Find($"{doorTransform.name}_Frame"));
            Assert.IsNotNull(doorTransform.Find($"{doorTransform.name}_Trim"));
            Assert.IsNotNull(doorTransform.Find($"{doorTransform.name}_Threshold"));
            Assert.That(doorTransform.Find($"{doorTransform.name}_Frame").localPosition.z, Is.EqualTo(0.05f).Within(0.001f));
        }

        [Test]
        public void GenerateDoors_WithMissingFrameTrimThresholdPrefabs_SkipsGracefullyWithWarnings()
        {
            RRSRoomRoot root = CreateTestRoom("MissingSubPrefabsRoom", 5f, 4f);
            var door = new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f, 0f)
            {
                Prefab = CreateDummyPrefab("DoorOnly")
            };
            door.FrameConfig.Enabled = true;
            door.TrimConfig.Enabled = true;
            door.ThresholdConfig.Enabled = true;
            root.RoomDefinition.Openings.Add(door);

            DoorGenerationResult result = RoomDoorGenerator.GenerateDoors(root);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(1, result.PlacedCount);
            Assert.IsTrue(result.Warnings.Any(w => w.Contains("Frame Prefab")));
            Assert.IsTrue(result.Warnings.Any(w => w.Contains("Trim Prefab")));
            Assert.IsTrue(result.Warnings.Any(w => w.Contains("Threshold Prefab")));
        }

        [Test]
        public void Validate_ConstructionInvalidDimensionsAndMissingPrefabs_ReportsIssues()
        {
            RRSRoomRoot root = CreateTestRoom("ValidateConstructionRoom", 5f, 4f);
            var win = new RoomOpening(RoomOpeningType.Window, RoomWallSide.East, 0f, 1.2f, 1.2f, 0.9f);
            win.FrameConfig.Enabled = true;
            win.FrameConfig.FrameThickness = -0.05f;
            win.TrimConfig.Enabled = true;
            win.TrimConfig.TrimWidth = 0f;
            win.ThresholdConfig.Enabled = true; // Threshold on Window -> Warning

            root.RoomDefinition.Openings.Add(win);

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(root.RoomDefinition);
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Error && i.Message.Contains("frame thickness")));
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Error && i.Message.Contains("trim width")));
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Warning && i.Message.Contains("thresholds only apply to Doors")));
        }

        [Test]
        public void ComputeOpeningLocalPosition_RespectsPerWallThicknessOverride()
        {
            RRSRoomRoot root = CreateTestRoom("PerWallThickOpeningRoom", 6f, 4f);
            RoomWallConfig north = root.RoomDefinition.GetWallConfig(RoomWallSide.North);
            north.OverrideThickness = true;
            north.ThicknessOverride = 0.6f;

            var door = new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f, 0f);
            Vector3 localPos = RRSOpeningPlacementUtility.ComputeOpeningLocalPosition(root.RoomDefinition, door);

            // halfL (2.0) + halfThickness (0.3) = 2.3
            Assert.That(localPos.z, Is.EqualTo(2.3f).Within(0.001f));
        }

        private GameObject CreateDummyPrefab(string name)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            createdSceneObjects.Add(go);
            return go;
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
