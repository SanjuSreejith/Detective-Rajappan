using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase6DArchitecturalDetailsTests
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
        public void GenerateDetails_SkirtingSkipsDoorOpeningsAndDisabledWalls()
        {
            RRSRoomRoot root = CreateTestRoom("SkirtingRoom", 6f, 4f);
            root.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f, 0f));
            root.RoomDefinition.GetWallConfig(RoomWallSide.East).Enabled = false;

            RoomSkirtingConfig skirting = root.RoomDefinition.ArchitecturalDetails.Skirting;
            skirting.Enabled = true;
            skirting.Height = 0.15f;
            skirting.Thickness = 0.03f;
            skirting.Walls = RoomWallMask.All;

            ArchitecturalDetailsResult res = RRSArchitecturalDetailsGenerator.GenerateDetails(root);

            Assert.IsTrue(res.Success);
            Transform skirtingRoot = res.DetailsRoot.transform.Find(RRSArchitecturalDetailsGenerator.SkirtingContainerName);
            Assert.IsNotNull(skirtingRoot);

            // North wall split into 2 segments around door; South & West = 1 each; East disabled = 0 -> total 4.
            Assert.AreEqual(4, skirtingRoot.childCount);
            Assert.IsNotNull(skirtingRoot.Find("Skirting_North_0"));
            Assert.IsNotNull(skirtingRoot.Find("Skirting_North_1"));
            Assert.IsNull(skirtingRoot.Find("Skirting_East_0"));
        }

        [Test]
        public void GenerateDetails_CornicesStepped_RespectsWallHeightOverride()
        {
            RRSRoomRoot root = CreateTestRoom("CorniceRoom", 5f, 4f);
            RoomWallConfig north = root.RoomDefinition.GetWallConfig(RoomWallSide.North);
            north.OverrideHeight = true;
            north.HeightOverride = 4.0f;

            RoomCorniceConfig cornice = root.RoomDefinition.ArchitecturalDetails.Cornice;
            cornice.Enabled = true;
            cornice.Profile = RoomTrimProfileType.Stepped;
            cornice.Height = 0.2f;
            cornice.Depth = 0.1f;
            cornice.Walls = RoomWallMask.North;

            ArchitecturalDetailsResult res = RRSArchitecturalDetailsGenerator.GenerateDetails(root);

            Assert.IsTrue(res.Success);
            Transform corniceRoot = res.DetailsRoot.transform.Find(RRSArchitecturalDetailsGenerator.CornicesContainerName);
            Assert.IsNotNull(corniceRoot);
            Assert.AreEqual(2, corniceRoot.childCount);
            Transform lower = corniceRoot.Find("Cornice_North_Lower");
            Assert.IsNotNull(lower);
            Assert.That(lower.localPosition.y, Is.EqualTo(3.8f).Within(0.01f));
        }

        [Test]
        public void GenerateDetails_WallTrimSkipsIntersectingOpenings()
        {
            RRSRoomRoot root = CreateTestRoom("WallTrimRoom", 6f, 4f);
            root.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.South, 0f, 1.2f, 1.2f, 0.9f));

            RoomWallTrimConfig trim = root.RoomDefinition.ArchitecturalDetails.WallTrim;
            trim.Enabled = true;
            trim.HeightFromFloor = 1.0f; // intersects window [0.9, 2.1]
            trim.BandHeight = 0.08f;
            trim.Walls = RoomWallMask.South;

            ArchitecturalDetailsResult res = RRSArchitecturalDetailsGenerator.GenerateDetails(root);

            Assert.IsTrue(res.Success);
            Transform trimRoot = res.DetailsRoot.transform.Find(RRSArchitecturalDetailsGenerator.WallTrimContainerName);
            Assert.IsNotNull(trimRoot);
            Assert.AreEqual(2, trimRoot.childCount);
        }

        [Test]
        public void GenerateDetails_PillarsSquareRectangularCylindrical_CreatesExpectedMeshes()
        {
            RRSRoomRoot root = CreateTestRoom("PillarRoom", 6f, 6f);
            List<RoomPillarConfig> pillars = root.RoomDefinition.ArchitecturalDetails.Pillars;
            pillars.Add(new RoomPillarConfig { PillarName = "Sq", Shape = RoomPillarShape.Square, Width = 0.4f, Height = 3f });
            pillars.Add(new RoomPillarConfig { PillarName = "Rect", Shape = RoomPillarShape.Rectangular, Width = 0.3f, Depth = 0.6f, Height = 3f });
            pillars.Add(new RoomPillarConfig { PillarName = "Cyl", Shape = RoomPillarShape.Cylindrical, Width = 0.4f, Depth = 0.4f, Height = 3f });

            ArchitecturalDetailsResult res = RRSArchitecturalDetailsGenerator.GenerateDetails(root);

            Assert.IsTrue(res.Success);
            Transform pillarRoot = res.DetailsRoot.transform.Find(RRSArchitecturalDetailsGenerator.PillarsContainerName);
            Assert.IsNotNull(pillarRoot);
            Assert.AreEqual(3, pillarRoot.childCount);
            Assert.IsNotNull(pillarRoot.Find("Cyl").GetComponent<MeshFilter>().sharedMesh);
        }

        [Test]
        public void GenerateDetails_Beams_CreatesExpectedHierarchyAndDimensions()
        {
            RRSRoomRoot root = CreateTestRoom("BeamRoom", 6f, 4f);
            root.RoomDefinition.ArchitecturalDetails.Beams.Add(new RoomBeamConfig
            {
                BeamName = "MainBeam",
                LocalPosition = new Vector3(0f, 2.7f, 0f),
                Length = 4.0f,
                Width = 0.25f,
                Height = 0.30f,
                YawDegrees = 90f
            });

            ArchitecturalDetailsResult res = RRSArchitecturalDetailsGenerator.GenerateDetails(root);

            Assert.IsTrue(res.Success);
            Transform beamRoot = res.DetailsRoot.transform.Find(RRSArchitecturalDetailsGenerator.BeamsContainerName);
            Assert.IsNotNull(beamRoot);
            Transform beam = beamRoot.Find("MainBeam");
            Assert.IsNotNull(beam);
            Assert.That(beam.GetComponent<BoxCollider>().size.z, Is.EqualTo(4.0f).Within(0.01f));
        }

        [Test]
        public void GenerateDetails_RotatedRoomAndMaterial_PreservesStructureAndManualContainers()
        {
            RRSRoomRoot root = CreateTestRoom("RotatedDetailRoom", 5f, 4f);
            root.transform.position = new Vector3(10f, 0f, -5f);
            root.transform.rotation = Quaternion.Euler(0f, 45f, 0f);

            var manualProp = new GameObject("ManualProp");
            manualProp.transform.SetParent(root.ManualPropsRoot, false);

            Material customMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            createdAssets.Add(customMat);

            root.RoomDefinition.ArchitecturalDetails.Skirting.Enabled = true;
            root.RoomDefinition.ArchitecturalDetails.Skirting.Material = customMat;

            ArchitecturalDetailsResult first = RRSArchitecturalDetailsGenerator.GenerateDetails(root);
            Assert.IsTrue(first.Success);
            Transform skirting = first.DetailsRoot.transform.Find(RRSArchitecturalDetailsGenerator.SkirtingContainerName);
            Assert.AreSame(customMat, skirting.GetChild(0).GetComponent<MeshRenderer>().sharedMaterial);

            // Regenerate and clear safely
            ArchitecturalDetailsResult second = RRSArchitecturalDetailsGenerator.GenerateDetails(root);
            Assert.IsTrue(second.Success);
            Assert.IsNotNull(root.ManualPropsRoot.Find("ManualProp"));

            ArchitecturalDetailsResult cleared = RRSArchitecturalDetailsGenerator.ClearDetails(root);
            Assert.IsTrue(cleared.Success);
            Assert.IsNull(root.transform.Find(RRSRoomRoot.GeneratedDetailsName));
        }

        [Test]
        public void Validate_InvalidDetailDimensionsAndOutOfBoundsPillars_ReportsIssues()
        {
            RRSRoomRoot root = CreateTestRoom("InvalidDetailsRoom", 4f, 4f);
            root.RoomDefinition.ArchitecturalDetails.Skirting.Enabled = true;
            root.RoomDefinition.ArchitecturalDetails.Skirting.Height = -0.1f;
            root.RoomDefinition.ArchitecturalDetails.Pillars.Add(new RoomPillarConfig
            {
                PillarName = "OutsidePillar",
                LocalPosition = new Vector3(5f, 0f, 0f)
            });

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(root.RoomDefinition);
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Error && i.Message.Contains("Skirting height")));
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Warning && i.Message.Contains("OutsidePillar")));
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
