using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase6EFloorSurfaceTests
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
        public void StandardFloorMode_PreservesSingleMaterialSlabCompatibility()
        {
            RRSRoomRoot root = CreateTestRoom("StandardFloorRoom", 5f, 4f);
            FloorGenerationResult res = RoomFloorGenerator.GenerateFloor(root);

            Assert.IsTrue(res.Success);
            Assert.IsNotNull(res.FloorObject);
            Assert.AreEqual(1, res.FloorObject.GetComponent<MeshFilter>().sharedMesh.subMeshCount);
            Assert.AreEqual(1, res.FloorObject.GetComponent<MeshRenderer>().sharedMaterials.Length);
        }

        [Test]
        public void TiledAndPatternedModes_BuildDualSubmeshMeshWithinRoomBounds()
        {
            var settings = new RoomFloorSurfaceSettings
            {
                SurfaceMode = RoomFloorSurfaceMode.Patterned,
                PatternType = RoomFloorPatternType.Diagonal,
                TileWidth = 0.5f,
                TileLength = 0.5f,
                GroutWidth = 0.02f,
                PatternRotationDegrees = 15f
            };

            Mesh mesh = RoomFloorSurfaceMeshBuilder.BuildSurfaceMesh(
                4f,
                3f,
                0.1f,
                settings,
                "TestPatternMesh",
                out int tileCount,
                out bool hitCap);
            createdAssets.Add(mesh);

            Assert.IsNotNull(mesh);
            Assert.IsFalse(hitCap);
            Assert.Greater(tileCount, 0);
            Assert.AreEqual(2, mesh.subMeshCount);
            Assert.That(mesh.bounds.size.x, Is.EqualTo(4f).Within(0.01f));
            Assert.That(mesh.bounds.size.z, Is.EqualTo(3f).Within(0.01f));
        }

        [Test]
        public void GenerateFloor_WithTiledModeAndZones_CreatesDualMaterialsAndZoneChildren()
        {
            RRSRoomRoot root = CreateTestRoom("ZoneFloorRoom", 6f, 6f);
            Material tileMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Material groutMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            createdAssets.Add(tileMat);
            createdAssets.Add(groutMat);

            RoomFloorSurfaceSettings primary = root.RoomDefinition.FloorSurface.PrimarySurface;
            primary.SurfaceMode = RoomFloorSurfaceMode.Tiled;
            primary.PatternType = RoomFloorPatternType.OffsetBrick;
            primary.TileWidth = 0.6f;
            primary.TileLength = 0.3f;
            primary.GroutWidth = 0.02f;
            primary.TileMaterial = tileMat;
            primary.GroutMaterial = groutMat;

            var zone = new RoomFloorZoneConfig
            {
                ZoneName = "RugArea",
                LocalCenter = new Vector2(0f, 0f),
                Size = new Vector2(2f, 2f),
                YawDegrees = 0f
            };
            root.RoomDefinition.FloorSurface.Zones.Add(zone);

            FloorGenerationResult res = RoomFloorGenerator.GenerateFloor(root);
            Assert.IsTrue(res.Success);
            Material[] mats = res.FloorObject.GetComponent<MeshRenderer>().sharedMaterials;
            Assert.AreEqual(2, mats.Length);
            Assert.AreSame(groutMat, mats[0]);
            Assert.AreSame(tileMat, mats[1]);

            Transform floorContainer = res.FloorObject.transform.parent;
            Assert.IsNotNull(floorContainer.Find("Zone_RugArea"));
        }

        [Test]
        public void GenerateFloor_RotatedRoomRoot_PreservesSafeRegeneration()
        {
            RRSRoomRoot root = CreateTestRoom("RotatedFloorRoom", 5f, 4f);
            root.transform.position = new Vector3(4f, 0f, -2f);
            root.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
            root.RoomDefinition.FloorSurface.PrimarySurface.SurfaceMode = RoomFloorSurfaceMode.Tiled;

            FloorGenerationResult first = RoomFloorGenerator.GenerateFloor(root);
            FloorGenerationResult second = RoomFloorGenerator.GenerateFloor(root);

            Assert.IsTrue(first.Success);
            Assert.IsTrue(second.Success);
            Assert.IsTrue(second.ReplacedExisting);
        }

        [Test]
        public void Validate_InvalidTileDimensionsAndOverlappingOutOfBoundsZones_ReportsIssues()
        {
            RRSRoomRoot root = CreateTestRoom("ValidateFloorRoom", 4f, 4f);
            RoomFloorSurfaceSettings primary = root.RoomDefinition.FloorSurface.PrimarySurface;
            primary.SurfaceMode = RoomFloorSurfaceMode.Tiled;
            primary.TileWidth = -0.2f;
            primary.GroutWidth = 0.8f;

            root.RoomDefinition.FloorSurface.Zones.Add(new RoomFloorZoneConfig
            {
                ZoneName = "ZoneA",
                LocalCenter = new Vector2(0f, 0f),
                Size = new Vector2(2f, 2f)
            });
            root.RoomDefinition.FloorSurface.Zones.Add(new RoomFloorZoneConfig
            {
                ZoneName = "ZoneB",
                LocalCenter = new Vector2(2f, 0f), // overlaps ZoneA and extends outside 4x4 room
                Size = new Vector2(3f, 2f)
            });

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(root.RoomDefinition);
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Error && i.Message.Contains("tile width")));
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Warning && i.Message.Contains("extends outside")));
            Assert.IsTrue(issues.Any(i => i.Severity == RoomValidationSeverity.Warning && i.Message.Contains("overlaps")));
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
