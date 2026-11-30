using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase6GWallSurfaceTests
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
        public void StandardPainted_PreservesSingleSegmentBackwardCompatibility()
        {
            RRSRoomRoot root = CreateTestRoom("StandardWallSurfRoom", 5f, 4f);
            WallGenerationResult res = RoomWallGenerator.GenerateWalls(root);

            Assert.IsTrue(res.Success);
            Transform north = res.WallsContainer.transform.Find(RoomWallGenerator.WallNorthName);
            Assert.IsNotNull(north);
            Assert.AreEqual(0, north.childCount);
        }

        [Test]
        public void TwoToneWall_WithOpenings_SplitsSegmentsAndGeneratesTransitionTrim()
        {
            RRSRoomRoot root = CreateTestRoom("TwoToneRoom", 6f, 4f);
            root.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Window, RoomWallSide.North, 0f, 1.2f, 1.2f, 0.9f));

            Material lowerMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Material upperMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            createdAssets.Add(lowerMat);
            createdAssets.Add(upperMat);

            RoomWallSurfaceSettings s = root.RoomDefinition.GetWallConfig(RoomWallSide.North).SurfaceSettings;
            s.FinishMode = RoomWallFinishMode.TwoTone;
            s.SplitHeight = 1.2f;
            s.LowerMaterial = lowerMat;
            s.UpperMaterial = upperMat;
            s.AddTransitionTrim = true;

            WallGenerationResult res = RoomWallGenerator.GenerateWalls(root);

            Assert.IsTrue(res.Success);
            Transform north = res.WallsContainer.transform.Find(RoomWallGenerator.WallNorthName);
            Assert.IsNotNull(north);
            Assert.IsNotNull(north.Find($"{RoomWallGenerator.WallNorthName}_TransitionTrim"));

            bool hasLower = false;
            bool hasUpper = false;
            for (int i = 0; i < north.childCount; i++)
            {
                Transform c = north.GetChild(i);
                if (c.name.Contains("_Lower_"))
                {
                    hasLower = true;
                    Assert.AreSame(lowerMat, c.GetComponent<MeshRenderer>().sharedMaterial);
                }
                else if (c.name.Contains("_Upper_"))
                {
                    hasUpper = true;
                    Assert.AreSame(upperMat, c.GetComponent<MeshRenderer>().sharedMaterial);
                }
            }

            Assert.IsTrue(hasLower);
            Assert.IsTrue(hasUpper);
        }

        [Test]
        public void WallPaneling_SkipsOpeningsAndCreatesCombinedPanelMesh()
        {
            RRSRoomRoot root = CreateTestRoom("PaneledWallRoom", 6f, 4f);
            root.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.South, 0f, 1.0f, 2.1f, 0f));

            RoomWallSurfaceSettings s = root.RoomDefinition.GetWallConfig(RoomWallSide.South).SurfaceSettings;
            s.FinishMode = RoomWallFinishMode.Paneled;
            s.PanelStyle = RoomWallPanelStyle.Rectangular;
            s.PanelWidth = 0.6f;
            s.PanelHeight = 0.8f;

            WallGenerationResult res = RoomWallGenerator.GenerateWalls(root);

            Assert.IsTrue(res.Success);
            Transform south = res.WallsContainer.transform.Find(RoomWallGenerator.WallSouthName);
            Assert.IsNotNull(south);
            Transform panels = south.Find($"{RoomWallGenerator.WallSouthName}_Panels");
            Assert.IsNotNull(panels);
            Assert.IsNotNull(panels.GetComponent<MeshFilter>().sharedMesh);
        }

        [Test]
        public void TexturedWallpaper_AppliesSurfaceMaterialAndUVTiling()
        {
            RRSRoomRoot root = CreateTestRoom("WallpaperRoom", 5f, 4f);
            Material wallpaper = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            createdAssets.Add(wallpaper);

            RoomWallSurfaceSettings s = root.RoomDefinition.GetWallConfig(RoomWallSide.East).SurfaceSettings;
            s.FinishMode = RoomWallFinishMode.TexturedWallpaper;
            s.SurfaceMaterialOverride = wallpaper;
            s.TextureTiling = new Vector2(2f, 3f);

            WallGenerationResult res = RoomWallGenerator.GenerateWalls(root);

            Assert.IsTrue(res.Success);
            Transform east = res.WallsContainer.transform.Find(RoomWallGenerator.WallEastName);
            Assert.IsNotNull(east);
            Transform seg = east.GetChild(0);
            Assert.AreSame(wallpaper, seg.GetComponent<MeshRenderer>().sharedMaterial);
        }

        [Test]
        public void WallSurfaceSections_CreatesFeatureSectionOnTargetWall()
        {
            RRSRoomRoot root = CreateTestRoom("SectionWallRoom", 6f, 4f);
            Material featureMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            createdAssets.Add(featureMat);

            root.RoomDefinition.WallSurfaceSections.Add(new RoomWallSurfaceSectionConfig
            {
                SectionName = "BedHeadboard",
                WallSide = RoomWallSide.North,
                HorizontalOffset = 0f,
                Width = 2.0f,
                Height = 1.5f,
                VerticalOffset = 0.2f,
                Material = featureMat
            });

            WallGenerationResult res = RoomWallGenerator.GenerateWalls(root);

            Assert.IsTrue(res.Success);
            Transform north = res.WallsContainer.transform.Find(RoomWallGenerator.WallNorthName);
            Transform sec = north.Find($"{RoomWallGenerator.WallNorthName}_Section_BedHeadboard");
            Assert.IsNotNull(sec);
            Assert.AreSame(featureMat, sec.GetComponent<MeshRenderer>().sharedMaterial);
        }

        [Test]
        public void RotatedRoomAndUndo_PreservesManualContainers()
        {
            RRSRoomRoot root = CreateTestRoom("RotatedSurfaceRoom", 5f, 4f);
            root.transform.position = new Vector3(3f, 0f, 3f);
            root.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
            root.RoomDefinition.GetWallConfig(RoomWallSide.North).SurfaceSettings.FinishMode = RoomWallFinishMode.TwoTone;

            var prop = new GameObject("Prop");
            prop.transform.SetParent(root.ManualPropsRoot, false);

            WallGenerationResult first = RoomWallGenerator.GenerateWalls(root);
            Assert.IsTrue(first.Success);

            WallGenerationResult second = RoomWallGenerator.RegenerateSingleWall(root, RoomWallSide.North);
            Assert.IsTrue(second.Success);
            Assert.IsNotNull(root.ManualPropsRoot.Find("Prop"));

            Undo.PerformUndo();
            Assert.IsNotNull(root.ManualPropsRoot.Find("Prop"));
        }

        [Test]
        public void Validate_InvalidSplitHeightAndConflictingSection_ReportsWarnings()
        {
            RRSRoomRoot root = CreateTestRoom("ValidateWallSurfRoom", 4f, 4f);
            root.RoomDefinition.GetWallConfig(RoomWallSide.North).SurfaceSettings.FinishMode = RoomWallFinishMode.TwoTone;
            root.RoomDefinition.GetWallConfig(RoomWallSide.North).SurfaceSettings.SplitHeight = 4.0f; // exceeds 3m wall height

            root.RoomDefinition.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.South, 0f, 1.0f, 2.1f, 0f));
            root.RoomDefinition.WallSurfaceSections.Add(new RoomWallSurfaceSectionConfig
            {
                SectionName = "ConflictSec",
                WallSide = RoomWallSide.South,
                HorizontalOffset = 0f,
                Width = 1.5f,
                Height = 1.5f,
                VerticalOffset = 0.2f
            });

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(root.RoomDefinition);
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Warning && i.Message.Contains("two-tone split height")));
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Warning && i.Message.Contains("overlaps an opening")));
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
