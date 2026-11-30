using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RoomDefinitionTests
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

        private RoomDefinition CreateRoom()
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            createdAssets.Add(room);
            return room;
        }

        [Test]
        public void CreateInstance_InitializesSensibleDefaults()
        {
            RoomDefinition room = CreateRoom();

            Assert.IsNotNull(room);
            Assert.IsFalse(string.IsNullOrWhiteSpace(room.RoomId), "RoomId should be auto-generated.");
            Assert.AreEqual("New Room", room.RoomName);
            Assert.AreEqual(RoomType.Bedroom, room.RoomType);
            Assert.AreEqual(RoomDefinition.DefaultWidth, room.Width);
            Assert.AreEqual(RoomDefinition.DefaultLength, room.Length);
            Assert.AreEqual(RoomDefinition.DefaultWallHeight, room.WallHeight);
            Assert.AreEqual(RoomDefinition.DefaultWallThickness, room.WallThickness);
            Assert.AreEqual(RoomDefinition.DefaultFloorThickness, room.FloorThickness);
            Assert.IsTrue(room.GenerateCeiling);
        }

        [Test]
        public void CreateInstance_GeneratesUniqueIds()
        {
            RoomDefinition roomA = CreateRoom();
            RoomDefinition roomB = CreateRoom();

            Assert.AreNotEqual(roomA.RoomId, roomB.RoomId);
        }

        [Test]
        public void DataFields_StoreAndReturnAssignedValues()
        {
            RoomDefinition room = CreateRoom();
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            var floorMat = new Material(shader);
            var wallMat = new Material(shader);
            var ceilingMat = new Material(shader);
            createdAssets.Add(floorMat);
            createdAssets.Add(wallMat);
            createdAssets.Add(ceilingMat);

            room.RoomId = "pooja_01";
            room.RoomName = "Pooja Room";
            room.RoomType = RoomType.PoojaRoom;
            room.Width = 3.5f;
            room.Length = 3.0f;
            room.WallHeight = 2.8f;
            room.WallThickness = 0.15f;
            room.GenerateCeiling = false;
            room.FloorMaterial = floorMat;
            room.WallMaterial = wallMat;
            room.CeilingMaterial = ceilingMat;

            Assert.AreEqual("pooja_01", room.RoomId);
            Assert.AreEqual("Pooja Room", room.RoomName);
            Assert.AreEqual(RoomType.PoojaRoom, room.RoomType);
            Assert.AreEqual(3.5f, room.Width);
            Assert.AreEqual(3.0f, room.Length);
            Assert.AreEqual(2.8f, room.WallHeight);
            Assert.AreEqual(0.15f, room.WallThickness);
            Assert.IsFalse(room.GenerateCeiling);
            Assert.AreSame(floorMat, room.FloorMaterial);
            Assert.AreSame(wallMat, room.WallMaterial);
            Assert.AreSame(ceilingMat, room.CeilingMaterial);
        }

        [Test]
        public void Validate_ValidDefaultRoom_PassesWithNoIssues()
        {
            RoomDefinition room = CreateRoom();

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(room);

            Assert.IsEmpty(issues);
            Assert.IsTrue(RoomDefinitionValidator.IsValid(room));
        }

        [Test]
        public void Validate_NullRoom_ReturnsError()
        {
            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(null);

            Assert.AreEqual(1, issues.Count);
            Assert.AreEqual(RoomValidationSeverity.Error, issues[0].Severity);
            Assert.IsFalse(RoomDefinitionValidator.IsValid(null));
        }

        [Test]
        public void Validate_EmptyRoomIdAndName_ReturnsErrors()
        {
            RoomDefinition room = CreateRoom();
            room.RoomId = "   ";
            room.RoomName = "";

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(room);

            Assert.IsFalse(RoomDefinitionValidator.IsValid(room));
            Assert.IsTrue(issues.Exists(i => i.Field == nameof(room.RoomId) && i.Severity == RoomValidationSeverity.Error));
            Assert.IsTrue(issues.Exists(i => i.Field == nameof(room.RoomName) && i.Severity == RoomValidationSeverity.Error));
        }

        [Test]
        public void Validate_NonPositiveOrNaNDimensions_ReturnsErrors()
        {
            RoomDefinition room = CreateRoom();
            room.Width = 0f;
            room.Length = -2f;
            room.WallHeight = float.NaN;
            room.WallThickness = float.PositiveInfinity;
            room.FloorThickness = -0.1f;

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(room);

            Assert.IsFalse(RoomDefinitionValidator.IsValid(room));
            Assert.IsTrue(issues.Exists(i => i.Field == nameof(room.Width) && i.Severity == RoomValidationSeverity.Error));
            Assert.IsTrue(issues.Exists(i => i.Field == nameof(room.Length) && i.Severity == RoomValidationSeverity.Error));
            Assert.IsTrue(issues.Exists(i => i.Field == nameof(room.WallHeight) && i.Severity == RoomValidationSeverity.Error));
            Assert.IsTrue(issues.Exists(i => i.Field == nameof(room.WallThickness) && i.Severity == RoomValidationSeverity.Error));
            Assert.IsTrue(issues.Exists(i => i.Field == nameof(room.FloorThickness) && i.Severity == RoomValidationSeverity.Error));
        }

        [Test]
        public void Validate_ExcessiveWallThickness_ReturnsWarning()
        {
            RoomDefinition room = CreateRoom();
            room.Width = 2.0f;
            room.Length = 2.0f;
            room.WallThickness = 1.0f;

            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(room);

            Assert.IsTrue(issues.Exists(i => i.Field == nameof(room.WallThickness) && i.Severity == RoomValidationSeverity.Warning));
            Assert.IsTrue(RoomDefinitionValidator.IsValid(room), "Warnings alone should not mark room invalid.");
        }
    }
}
