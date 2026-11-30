using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSOpeningManagementTests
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

        private RoomDefinition CreateRoom(float width = 6f, float length = 4f, float height = 3f)
        {
            var room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.Width = width;
            room.Length = length;
            room.WallHeight = height;
            createdAssets.Add(room);
            return room;
        }

        [Test]
        public void AddOpening_DoorAndWindow_AssignsUniqueIdsAndNonOverlappingOffsets()
        {
            RoomDefinition room = CreateRoom();

            RoomOpening door = RRSOpeningEditorUtility.AddOpening(room, RoomOpeningType.Door, RoomWallSide.North);
            RoomOpening window = RRSOpeningEditorUtility.AddOpening(room, RoomOpeningType.Window, RoomWallSide.North);

            Assert.IsNotNull(door);
            Assert.IsNotNull(window);
            Assert.AreEqual(2, room.Openings.Count);
            Assert.AreEqual(RoomOpeningType.Door, door.OpeningType);
            Assert.AreEqual(RoomOpeningType.Window, window.OpeningType);
            Assert.IsFalse(string.IsNullOrWhiteSpace(door.OpeningId));
            Assert.IsFalse(string.IsNullOrWhiteSpace(window.OpeningId));
            Assert.AreNotEqual(door.OpeningId, window.OpeningId);
            Assert.IsTrue(RoomDefinitionValidator.IsValid(room), "Smart offset placement should avoid overlap.");
        }

        [Test]
        public void EditOpeningProperties_PreservesOpeningIdAndMarksDirty()
        {
            RoomDefinition room = CreateRoom();
            RoomOpening door = RRSOpeningEditorUtility.AddOpening(room, RoomOpeningType.Door, RoomWallSide.East);
            string originalId = door.OpeningId;

            door.Wall = RoomWallSide.West;
            door.HorizontalOffset = 0.5f;
            door.Width = 1.1f;
            door.Height = 2.2f;
            door.VerticalOffset = 0f;

            Assert.AreEqual(originalId, door.OpeningId);
            Assert.AreEqual(RoomWallSide.West, door.Wall);
            Assert.AreEqual(0.5f, door.HorizontalOffset);
            Assert.AreEqual(1.1f, door.Width);
            Assert.AreEqual(2.2f, door.Height);
            Assert.IsTrue(RoomDefinitionValidator.IsValid(room));
        }

        [Test]
        public void RemoveOpeningAt_RemovesOnlyTargetOpeningAndSupportsUndo()
        {
            RoomDefinition room = CreateRoom();
            RoomOpening door = RRSOpeningEditorUtility.AddOpening(room, RoomOpeningType.Door, RoomWallSide.North);
            RoomOpening window = RRSOpeningEditorUtility.AddOpening(room, RoomOpeningType.Window, RoomWallSide.South);
            string windowId = window.OpeningId;

            Undo.IncrementCurrentGroup();
            bool removed = RRSOpeningEditorUtility.RemoveOpeningAt(room, 0);

            Assert.IsTrue(removed);
            Assert.AreEqual(1, room.Openings.Count);
            Assert.AreEqual(windowId, room.Openings[0].OpeningId);

            Undo.PerformUndo();
            Assert.AreEqual(2, room.Openings.Count);
            Assert.AreEqual(door.OpeningId, room.Openings[0].OpeningId);
        }

        [Test]
        public void AddOpening_Undo_RemovesAddedOpening()
        {
            RoomDefinition room = CreateRoom();
            Undo.IncrementCurrentGroup();

            RoomOpening added = RRSOpeningEditorUtility.AddOpening(room, RoomOpeningType.Window, RoomWallSide.East);
            Assert.IsNotNull(added);
            Assert.AreEqual(1, room.Openings.Count);

            Undo.PerformUndo();
            Assert.AreEqual(0, room.Openings.Count);
        }

        [Test]
        public void GetOpeningValidationIssues_ReturnsFilteredIssuesPerOpeningIndex()
        {
            RoomDefinition room = CreateRoom(width: 4f, length: 4f, height: 3f);
            RoomOpening validDoor = RRSOpeningEditorUtility.AddOpening(room, RoomOpeningType.Door, RoomWallSide.North);
            RoomOpening badWindow = RRSOpeningEditorUtility.AddOpening(room, RoomOpeningType.Window, RoomWallSide.East);
            badWindow.HorizontalOffset = 5.0f; // Out of East wall bounds.

            List<RoomValidationIssue> openingIssues = RRSOpeningEditorUtility.GetOpeningValidationIssues(room);
            Assert.IsNotEmpty(openingIssues);

            List<RoomValidationIssue> doorIssues = RRSOpeningEditorUtility.GetIssuesForOpeningIndex(openingIssues, 0);
            List<RoomValidationIssue> windowIssues = RRSOpeningEditorUtility.GetIssuesForOpeningIndex(openingIssues, 1);

            Assert.IsEmpty(doorIssues);
            Assert.IsNotEmpty(windowIssues);
            Assert.AreEqual(validDoor.OpeningId, room.Openings[0].OpeningId);
        }

        [Test]
        public void TryAddOpening_WhenRoomTooSmallForDefault_DoesNotCreateInvalidOpening()
        {
            RoomDefinition tinyRoom = CreateRoom(width: 0.5f, length: 0.5f, height: 1.5f);

            bool doorAdded = RRSOpeningEditorUtility.TryAddOpening(tinyRoom, RoomOpeningType.Door, RoomWallSide.North, out RoomOpening door, out string doorError);
            bool windowAdded = RRSOpeningEditorUtility.TryAddOpening(tinyRoom, RoomOpeningType.Window, RoomWallSide.East, out RoomOpening window, out string windowError);

            Assert.IsFalse(doorAdded);
            Assert.IsNull(door);
            Assert.IsFalse(string.IsNullOrEmpty(doorError));
            Assert.IsFalse(windowAdded);
            Assert.IsNull(window);
            Assert.IsFalse(string.IsNullOrEmpty(windowError));
            Assert.AreEqual(0, tinyRoom.Openings.Count);
        }
    }
}
