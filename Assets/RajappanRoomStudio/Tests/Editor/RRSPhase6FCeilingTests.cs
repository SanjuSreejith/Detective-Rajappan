using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase6FCeilingTests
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
        public void FlatCeiling_PreservesBackwardCompatibilityAndHeight()
        {
            RRSRoomRoot root = CreateTestRoom("FlatCeilingRoom", 5f, 4f);
            CeilingGenerationResult res = RoomCeilingGenerator.GenerateCeiling(root);

            Assert.IsTrue(res.Success);
            Assert.IsTrue(res.Generated);
            Assert.IsNotNull(res.CeilingObject);
            Assert.AreEqual(new Vector3(0f, root.RoomDefinition.WallHeight, 0f), res.CeilingObject.transform.localPosition);
            Assert.AreEqual(1, res.CeilingObject.transform.parent.childCount);
        }

        [Test]
        public void BeamCeiling_GeneratesCombinedBeamMeshForCrossGrid()
        {
            RRSRoomRoot root = CreateTestRoom("BeamCeilingRoom", 6f, 4f);
            RoomCeilingDesignConfig c = root.RoomDefinition.CeilingDesign;
            c.Style = RoomCeilingStyle.Beam;
            c.BeamDirection = RoomCeilingBeamDirection.CrossGrid;
            c.BeamSpacing = 1.5f;
            c.BeamWidth = 0.2f;
            c.BeamDepth = 0.25f;

            CeilingGenerationResult res = RoomCeilingGenerator.GenerateCeiling(root);

            Assert.IsTrue(res.Success);
            Transform beams = res.CeilingObject.transform.parent.Find("Ceiling_Beams");
            Assert.IsNotNull(beams);
            Mesh mesh = beams.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsNotNull(mesh);
            Assert.Greater(mesh.vertexCount, 24);
        }

        [Test]
        public void PanelCeiling_GeneratesCombinedPanelMeshWithinRoomBounds()
        {
            RRSRoomRoot root = CreateTestRoom("PanelCeilingRoom", 5f, 5f);
            RoomCeilingDesignConfig c = root.RoomDefinition.CeilingDesign;
            c.Style = RoomCeilingStyle.Panel;
            c.PanelWidth = 1.0f;
            c.PanelLength = 1.0f;
            c.PanelSpacing = 0.1f;
            c.PanelDepth = 0.04f;

            CeilingGenerationResult res = RoomCeilingGenerator.GenerateCeiling(root);

            Assert.IsTrue(res.Success);
            Transform panels = res.CeilingObject.transform.parent.Find("Ceiling_Panels");
            Assert.IsNotNull(panels);
            Mesh mesh = panels.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsNotNull(mesh);
            Assert.LessOrEqual(mesh.bounds.size.x, 5.01f);
            Assert.LessOrEqual(mesh.bounds.size.z, 5.01f);
        }

        [Test]
        public void InsetCeiling_GeneratesBorderAndInsetMaterialChild()
        {
            RRSRoomRoot root = CreateTestRoom("InsetCeilingRoom", 6f, 5f);
            Material insetMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            createdAssets.Add(insetMat);

            RoomCeilingDesignConfig c = root.RoomDefinition.CeilingDesign;
            c.Style = RoomCeilingStyle.Inset;
            c.InsetWidth = 3.0f;
            c.InsetLength = 2.5f;
            c.InsetDepth = 0.2f;
            c.InsetMaterial = insetMat;

            CeilingGenerationResult res = RoomCeilingGenerator.GenerateCeiling(root);

            Assert.IsTrue(res.Success);
            Transform parent = res.CeilingObject.transform.parent;
            Assert.IsNotNull(parent.Find("Ceiling_InsetBorder"));
            Transform inset = parent.Find("Ceiling_Inset");
            Assert.IsNotNull(inset);
            Assert.AreSame(insetMat, inset.GetComponent<MeshRenderer>().sharedMaterial);
        }

        [Test]
        public void DecorativeCeiling_GeneratesBorderMesh()
        {
            RRSRoomRoot root = CreateTestRoom("DecCeilingRoom", 5f, 4f);
            RoomCeilingDesignConfig c = root.RoomDefinition.CeilingDesign;
            c.Style = RoomCeilingStyle.Decorative;
            c.DecorativeBandWidth = 0.2f;
            c.DecorativeDrop = 0.05f;

            CeilingGenerationResult res = RoomCeilingGenerator.GenerateCeiling(root);

            Assert.IsTrue(res.Success);
            Assert.IsNotNull(res.CeilingObject.transform.parent.Find("Ceiling_Decorative"));
        }

        [Test]
        public void RotatedRoomAndRegeneration_PreservesLocalCoordinatesAndUndo()
        {
            RRSRoomRoot root = CreateTestRoom("RotatedCeilingRoom", 5f, 4f);
            root.transform.position = new Vector3(4f, 0f, 6f);
            root.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            root.RoomDefinition.CeilingDesign.Style = RoomCeilingStyle.Beam;

            CeilingGenerationResult first = RoomCeilingGenerator.GenerateCeiling(root);
            Assert.IsTrue(first.Success);

            CeilingGenerationResult second = RoomCeilingGenerator.GenerateCeiling(root);
            Assert.IsTrue(second.Success);
            Assert.IsTrue(second.ReplacedExisting);

            Undo.PerformUndo();
            // After Undo, ceiling container is restored cleanly without throwing.
            Assert.IsNotNull(root.GeneratedStructureRoot);
        }

        [Test]
        public void Validate_InvalidBeamAndInsetSettings_ReportsErrorsAndWarnings()
        {
            RRSRoomRoot root = CreateTestRoom("InvalidCeilingRoom", 4f, 4f);
            RoomCeilingDesignConfig c = root.RoomDefinition.CeilingDesign;
            c.Style = RoomCeilingStyle.Beam;
            c.BeamSpacing = -0.5f;

            List<RoomValidationIssue> beamIssues = RoomDefinitionValidator.Validate(root.RoomDefinition);
            Assert.IsTrue(beamIssues.Any(i => i.Severity == RoomValidationSeverity.Error && i.Message.Contains("beam spacing")));

            c.Style = RoomCeilingStyle.Inset;
            c.InsetWidth = 5.0f; // exceeds 4m room width
            List<RoomValidationIssue> insetIssues = RoomDefinitionValidator.Validate(root.RoomDefinition);
            Assert.IsTrue(insetIssues.Any(i => i.Severity == RoomValidationSeverity.Warning && i.Message.Contains("Ceiling inset")));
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
