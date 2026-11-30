using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase6HMaterialLibraryTests
    {
        private readonly List<Object> createdAssets = new List<Object>();

        [TearDown]
        public void TearDown()
        {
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
        public void MaterialLibrary_FilterEntries_FiltersByCategoryAndSearchQuery()
        {
            RRSMaterialLibrary lib = CreateLibrary();
            Material woodMat = CreateMat("TeakWood");
            Material stoneMat = CreateMat("GraniteTile");

            lib.Entries.Add(new RRSMaterialEntry { Material = woodMat, DisplayName = "Kerala Teak", Category = "Wood", Tags = "traditional" });
            lib.Entries.Add(new RRSMaterialEntry { Material = stoneMat, DisplayName = "Black Granite", Category = "Stone", Tags = "floor" });

            var results = new List<RRSMaterialEntry>();
            lib.FilterEntries(string.Empty, "Wood", results);
            Assert.AreEqual(1, results.Count);
            Assert.AreSame(woodMat, results[0].Material);

            lib.FilterEntries("Granite", "All", results);
            Assert.AreEqual(1, results.Count);
            Assert.AreSame(stoneMat, results[0].Material);
        }

        [Test]
        public void AssignMaterial_UpdatesTargetWithoutOverwritingUnrelatedSettingsAndSupportsUndo()
        {
            RoomDefinition room = CreateRoom();
            Material wallMat = CreateMat("LimePlaster");
            Material skirtingMat = CreateMat("DarkTeak");

            room.Width = 7.5f;
            room.GetWallConfig(RoomWallSide.North).HeightOverride = 4.0f;
            room.GetWallConfig(RoomWallSide.North).OverrideHeight = true;

            Assert.IsTrue(RRSMaterialLibraryUtility.AssignMaterial(
                room,
                RRSMaterialAssignmentTarget.WallOverride,
                RoomWallSide.North,
                wallMat,
                out _));

            Assert.IsTrue(room.GetWallConfig(RoomWallSide.North).OverrideMaterial);
            Assert.AreSame(wallMat, room.GetWallConfig(RoomWallSide.North).MaterialOverride);
            Assert.AreEqual(4.0f, room.GetResolvedWallHeight(RoomWallSide.North));

            Assert.IsTrue(RRSMaterialLibraryUtility.AssignMaterial(
                room,
                RRSMaterialAssignmentTarget.Skirting,
                RoomWallSide.North,
                skirtingMat,
                out _));
            Assert.AreSame(skirtingMat, room.ArchitecturalDetails.Skirting.Material);
            Assert.AreEqual(7.5f, room.Width);

            Undo.PerformUndo();
            Assert.IsNull(room.ArchitecturalDetails.Skirting.Material);
        }

        [Test]
        public void ApplyMaterialPreset_UpdatesScopedMaterialsAndPreservesDimensionsAndOpenings()
        {
            RoomDefinition room = CreateRoom();
            room.Width = 6.2f;
            room.Length = 4.8f;
            room.Openings.Add(new RoomOpening(RoomOpeningType.Door, RoomWallSide.North, 0f, 1.0f, 2.1f));

            Material floorMat = CreateMat("TileFloor");
            Material wallMat = CreateMat("WallPaint");
            Material ceilMat = CreateMat("CeilingPlaster");

            var preset = new RRSMaterialPreset
            {
                PresetName = "Kerala Living",
                Scope = RRSMaterialPresetScope.EntireRoom,
                FloorMaterial = floorMat,
                WallMaterial = wallMat,
                CeilingMaterial = ceilMat
            };

            Assert.IsTrue(RRSMaterialLibraryUtility.ApplyMaterialPreset(room, preset, out _));
            Assert.AreSame(floorMat, room.FloorMaterial);
            Assert.AreSame(wallMat, room.WallMaterial);
            Assert.AreSame(ceilMat, room.CeilingMaterial);
            Assert.AreEqual(6.2f, room.Width);
            Assert.AreEqual(4.8f, room.Length);
            Assert.AreEqual(1, room.Openings.Count);
        }

        [Test]
        public void ValidateMaterialLibrary_MissingMaterialsAndEmptyPresets_ReportsWarnings()
        {
            RRSMaterialLibrary lib = CreateLibrary();
            lib.Entries.Add(new RRSMaterialEntry { DisplayName = "BrokenEntry", Category = "Wall", Material = null });
            lib.Presets.Add(new RRSMaterialPreset { PresetName = "EmptyPreset" });

            List<RoomValidationIssue> issues = RRSMaterialLibraryUtility.ValidateMaterialLibrary(lib);
            Assert.AreEqual(2, issues.Count);
            Assert.IsTrue(issues.All(i => i.Severity == RoomValidationSeverity.Warning));
        }

        [Test]
        public void InferCategory_CategorizesKnownMaterialNames()
        {
            Assert.AreEqual("Floor", RRSMaterialLibraryUtility.InferCategory("RM_Floor", "Assets/Materials/RM_Floor.mat"));
            Assert.AreEqual("Wood", RRSMaterialLibraryUtility.InferCategory("RM_Wood", "Assets/Materials/RM_Wood.mat"));
            Assert.AreEqual("Metal", RRSMaterialLibraryUtility.InferCategory("RM_Brass", "Assets/Materials/RM_Brass.mat"));
            Assert.AreEqual("Glass", RRSMaterialLibraryUtility.InferCategory("RM_Glass", "Assets/Materials/RM_Glass.mat"));
        }

        private RRSMaterialLibrary CreateLibrary()
        {
            var lib = ScriptableObject.CreateInstance<RRSMaterialLibrary>();
            createdAssets.Add(lib);
            return lib;
        }

        private RoomDefinition CreateRoom()
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.RoomName = "TestMatRoom";
            room.EnsureRoomId();
            createdAssets.Add(room);
            return room;
        }

        private Material CreateMat(string name)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
            {
                name = name
            };
            createdAssets.Add(mat);
            return mat;
        }
    }
}
