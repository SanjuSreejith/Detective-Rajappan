using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase6BWallEditingTests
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
        public void PerWallDefaults_InheritGlobalRoomSettings()
        {
            RoomDefinition def = CreateRoomAsset("InheritRoom", 5f, 4f, 3.2f, 0.25f);

            Assert.IsTrue(def.GetResolvedWallEnabled(RoomWallSide.North));
            Assert.AreEqual(3.2f, def.GetResolvedWallHeight(RoomWallSide.North));
            Assert.AreEqual(0.25f, def.GetResolvedWallThickness(RoomWallSide.East));
            Assert.IsNull(def.GetResolvedWallMaterial(RoomWallSide.West));
        }

        [Test]
        public void PerWallOverrides_HeightThicknessMaterial_AndResetToInherited()
        {
            RoomDefinition def = CreateRoomAsset("OverrideRoom", 5f, 4f, 3.0f, 0.2f);
            Material customMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            createdAssets.Add(customMat);

            RoomWallConfig north = def.GetWallConfig(RoomWallSide.North);
            north.OverrideHeight = true;
            north.HeightOverride = 4.5f;
            north.OverrideThickness = true;
            north.ThicknessOverride = 0.4f;
            north.OverrideMaterial = true;
            north.MaterialOverride = customMat;

            Assert.IsTrue(north.HasAnyOverride);
            Assert.AreEqual(4.5f, def.GetResolvedWallHeight(RoomWallSide.North));
            Assert.AreEqual(0.4f, def.GetResolvedWallThickness(RoomWallSide.North));
            Assert.AreSame(customMat, def.GetResolvedWallMaterial(RoomWallSide.North));

            // Other walls still inherit globals.
            Assert.AreEqual(3.0f, def.GetResolvedWallHeight(RoomWallSide.South));

            north.ResetToDefaults(def);
            Assert.IsFalse(north.HasAnyOverride);
            Assert.AreEqual(3.0f, def.GetResolvedWallHeight(RoomWallSide.North));
            Assert.AreEqual(0.2f, def.GetResolvedWallThickness(RoomWallSide.North));
            Assert.IsNull(def.GetResolvedWallMaterial(RoomWallSide.North));
        }

        [Test]
        public void DisabledWall_SkipsGeneration_PreservesOpeningsAndEmitsWarning()
        {
            RRSRoomRoot root = CreateRoomInScene("DisabledWallRoom", 5f, 4f, 3.0f, 0.2f);
            root.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.East, 0f, 1.0f, 2.1f));
            root.RoomDefinition.GetWallConfig(RoomWallSide.East).Enabled = false;

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(root.RoomDefinition);
            Assert.IsTrue(issues.Any(i =>
                i.Severity == RoomValidationSeverity.Warning &&
                i.Message.Contains("East wall is disabled")));

            WallGenerationResult result = RoomWallGenerator.GenerateWalls(root);
            Assert.IsTrue(result.Success);
            Assert.IsNull(result.WallsContainer.transform.Find(RoomWallGenerator.WallEastName));
            Assert.IsNotNull(result.WallsContainer.transform.Find(RoomWallGenerator.WallNorthName));
            Assert.AreEqual(1, root.RoomDefinition.Openings.Count);
        }

        [Test]
        public void GenerateWalls_WithPerWallHeightThicknessMaterialOverrides_AppliesPerWallValues()
        {
            RRSRoomRoot root = CreateRoomInScene("CustomWallRoom", 5f, 4f, 3.0f, 0.2f);
            Material customMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            createdAssets.Add(customMat);

            RoomWallConfig west = root.RoomDefinition.GetWallConfig(RoomWallSide.West);
            west.OverrideHeight = true;
            west.HeightOverride = 4.2f;
            west.OverrideThickness = true;
            west.ThicknessOverride = 0.35f;
            west.OverrideMaterial = true;
            west.MaterialOverride = customMat;

            WallGenerationResult result = RoomWallGenerator.GenerateWalls(root);
            Assert.IsTrue(result.Success);

            Transform westTf = result.WallsContainer.transform.Find(RoomWallGenerator.WallWestName);
            Assert.IsNotNull(westTf);
            BoxCollider westCol = westTf.GetComponent<BoxCollider>();
            Assert.IsNotNull(westCol);
            Assert.That(westCol.size.y, Is.EqualTo(4.2f).Within(0.01f));
            Assert.That(westCol.size.x, Is.EqualTo(0.35f).Within(0.01f));
            Assert.AreSame(customMat, westTf.GetComponent<MeshRenderer>().sharedMaterial);
        }

        [Test]
        public void RegenerateSingleWall_UpdatesTargetWallAndPreservesSiblingsAndManualContainers()
        {
            RRSRoomRoot root = CreateRoomInScene("SingleRegenRoom", 5f, 4f, 3.0f, 0.2f);
            var manualProp = new GameObject("Table");
            manualProp.transform.SetParent(root.ManualFurnitureRoot, false);

            WallGenerationResult initial = RoomWallGenerator.GenerateWalls(root);
            Assert.IsTrue(initial.Success);
            Transform northBefore = initial.WallsContainer.transform.Find(RoomWallGenerator.WallNorthName);

            RoomWallConfig south = root.RoomDefinition.GetWallConfig(RoomWallSide.South);
            south.OverrideHeight = true;
            south.HeightOverride = 2.0f;

            WallGenerationResult singleResult = RoomWallGenerator.RegenerateSingleWall(root, RoomWallSide.South);
            Assert.IsTrue(singleResult.Success);

            // North wall preserved untouched, South wall updated, manual prop preserved.
            Assert.AreSame(northBefore, initial.WallsContainer.transform.Find(RoomWallGenerator.WallNorthName));
            Transform southAfter = initial.WallsContainer.transform.Find(RoomWallGenerator.WallSouthName);
            Assert.IsNotNull(southAfter);
            Assert.That(southAfter.GetComponent<BoxCollider>().size.y, Is.EqualTo(2.0f).Within(0.01f));
            Assert.IsNotNull(root.ManualFurnitureRoot.Find("Table"));
        }

        [Test]
        public void Validate_InvalidWallOverridesAndOpeningExceedingOverrideHeight_ReportsErrors()
        {
            RoomDefinition def = CreateRoomAsset("InvalidWallRoom", 5f, 4f, 3.0f, 0.2f);
            RoomWallConfig north = def.GetWallConfig(RoomWallSide.North);
            north.OverrideHeight = true;
            north.HeightOverride = 1.5f;
            def.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f));

            RoomWallConfig south = def.GetWallConfig(RoomWallSide.South);
            south.OverrideThickness = true;
            south.ThicknessOverride = -0.1f;

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(def);
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Error && i.Message.Contains("North wall height")));
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Error && i.Message.Contains("South wall thickness")));
        }

        [Test]
        public void GenerateWalls_RotatedRoomRoot_PreservesLocalOverrides()
        {
            RRSRoomRoot root = CreateRoomInScene("RotatedWallRoom", 5f, 4f, 3.0f, 0.2f);
            root.transform.position = new Vector3(5f, 0f, 5f);
            root.transform.rotation = Quaternion.Euler(0f, 45f, 0f);

            RoomWallConfig east = root.RoomDefinition.GetWallConfig(RoomWallSide.East);
            east.OverrideHeight = true;
            east.HeightOverride = 3.8f;

            WallGenerationResult result = RoomWallGenerator.GenerateWalls(root);
            Assert.IsTrue(result.Success);
            Transform eastTf = result.WallsContainer.transform.Find(RoomWallGenerator.WallEastName);
            Assert.IsNotNull(eastTf);
            Assert.That(eastTf.GetComponent<BoxCollider>().size.y, Is.EqualTo(3.8f).Within(0.01f));
        }

        private RoomDefinition CreateRoomAsset(string name, float width, float length, float height, float thickness)
        {
            RoomDefinition def = ScriptableObject.CreateInstance<RoomDefinition>();
            def.name = name;
            def.RoomName = name;
            def.Width = width;
            def.Length = length;
            def.WallHeight = height;
            def.WallThickness = thickness;
            def.EnsureRoomId();
            createdAssets.Add(def);
            return def;
        }

        private RRSRoomRoot CreateRoomInScene(string name, float width, float length, float height, float thickness)
        {
            RoomDefinition def = CreateRoomAsset(name, width, length, height, thickness);
            RoomRootResult result = RoomRootManager.CreateRoomInScene(def, SceneManager.GetActiveScene(), selectInEditor: false);
            Assert.IsTrue(result.Success);
            createdSceneObjects.Add(result.RoomRoot.gameObject);
            return result.RoomRoot;
        }
    }
}
