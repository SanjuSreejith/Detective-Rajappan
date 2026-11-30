using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase7ALightingTests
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
        public void GenerateLights_CreatesPointAndSpotUnderRRSLighting_AndPreservesManualLighting()
        {
            RRSRoomRoot root = CreateTestRoom("LightingRoom", 6f, 5f);
            var manualLight = new GameObject("ManualTorch");
            manualLight.transform.SetParent(root.ManualLightingRoot, false);

            root.RoomDefinition.Lighting.Lights.Add(new RoomLightEntry
            {
                LightName = "CenterPoint",
                LightType = RRSLightType.Point,
                Intensity = 3.0f,
                Range = 8.0f
            });
            root.RoomDefinition.Lighting.Lights.Add(new RoomLightEntry
            {
                LightName = "DeskSpot",
                LightType = RRSLightType.Spot,
                Intensity = 4.5f,
                Range = 5.0f,
                SpotAngle = 45f
            });

            LightingGenerationResult res = RRSLightingGenerator.GenerateLights(root);

            Assert.IsTrue(res.Success);
            Assert.AreEqual(2, res.LightCount);
            Assert.IsNotNull(res.LightingRoot);
            Assert.AreEqual(RRSRoomRoot.GeneratedLightingName, res.LightingRoot.name);
            Assert.IsNotNull(root.ManualLightingRoot.Find("ManualTorch"));

            Light point = res.LightingRoot.transform.Find("CenterPoint").GetComponent<Light>();
            Light spot = res.LightingRoot.transform.Find("DeskSpot").GetComponent<Light>();
            Assert.AreEqual(LightType.Point, point.type);
            Assert.AreEqual(LightType.Spot, spot.type);
            Assert.AreEqual(45f, spot.spotAngle);
        }

        [Test]
        public void GenerateLights_WithFixturePrefab_InstantiatesFixtureChild()
        {
            RRSRoomRoot root = CreateTestRoom("FixtureRoom", 5f, 4f);
            GameObject fixturePrefab = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fixturePrefab.name = "BrassLamp";
            createdSceneObjects.Add(fixturePrefab);

            root.RoomDefinition.Lighting.Lights.Add(new RoomLightEntry
            {
                LightName = "HangingLamp",
                FixturePrefab = fixturePrefab,
                FixtureScale = new Vector3(0.5f, 0.5f, 0.5f)
            });

            LightingGenerationResult res = RRSLightingGenerator.GenerateLights(root);
            Assert.IsTrue(res.Success);
            Transform lightTf = res.LightingRoot.transform.Find("HangingLamp");
            Assert.IsNotNull(lightTf);
            Transform fixTf = lightTf.Find("HangingLamp_Fixture");
            Assert.IsNotNull(fixTf);
            Assert.AreEqual(new Vector3(0.5f, 0.5f, 0.5f), fixTf.localScale);
        }

        [Test]
        public void GenerateLights_RotatedRoomRoot_PreservesLocalCoordinates()
        {
            RRSRoomRoot root = CreateTestRoom("RotatedLightRoom", 5f, 4f);
            root.transform.position = new Vector3(10f, 0f, -5f);
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            root.RoomDefinition.Lighting.Lights.Add(new RoomLightEntry
            {
                LightName = "LocalLight",
                LocalPosition = new Vector3(1f, 2f, 0f)
            });

            LightingGenerationResult res = RRSLightingGenerator.GenerateLights(root);
            Assert.IsTrue(res.Success);
            Transform lightTf = res.LightingRoot.transform.Find("LocalLight");
            Assert.AreEqual(new Vector3(1f, 2f, 0f), lightTf.localPosition);
        }

        [Test]
        public void ApplyBuiltInPreset_Investigation_PreservesDimensionsAndOpenings()
        {
            RRSRoomRoot root = CreateTestRoom("PresetLightRoom", 6.5f, 4.5f);
            root.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f));

            RRSLightingGenerator.ApplyBuiltInPreset(root.RoomDefinition, RRSLightingPresetType.InvestigationLighting);

            Assert.AreEqual(2, root.RoomDefinition.Lighting.Lights.Count);
            Assert.AreEqual(6.5f, root.RoomDefinition.Width);
            Assert.AreEqual(4.5f, root.RoomDefinition.Length);
            Assert.AreEqual(1, root.RoomDefinition.Openings.Count);
        }

        [Test]
        public void ClearLights_AndUndo_RemovesAndRestoresSafely()
        {
            RRSRoomRoot root = CreateTestRoom("ClearLightRoom", 5f, 4f);
            root.RoomDefinition.Lighting.Lights.Add(new RoomLightEntry { LightName = "MainLight" });

            RRSLightingGenerator.GenerateLights(root);
            Assert.IsNotNull(root.transform.Find(RRSRoomRoot.GeneratedLightingName));

            RRSLightingGenerator.ClearLights(root);
            Assert.IsNull(root.transform.Find(RRSRoomRoot.GeneratedLightingName));

            Undo.PerformUndo();
            Assert.IsNotNull(root.transform.Find(RRSRoomRoot.GeneratedLightingName));
        }

        [Test]
        public void ValidateLighting_InvalidIntensityRangeSpotAngleAndOutOfBounds_ReportsIssues()
        {
            RRSRoomRoot root = CreateTestRoom("ValidateLightRoom", 4f, 4f);
            root.RoomDefinition.Lighting.Lights.Add(new RoomLightEntry
            {
                LightName = "BadSpot",
                LightType = RRSLightType.Spot,
                LocalPosition = new Vector3(10f, 2f, 0f),
                Intensity = -1f,
                Range = 0f,
                SpotAngle = 220f
            });

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(root.RoomDefinition);
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Error && i.Message.Contains("intensity")));
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Error && i.Message.Contains("range")));
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Error && i.Message.Contains("angle")));
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Warning && i.Message.Contains("outside the room bounds")));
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
