using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSLayoutValidationTests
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
        public void ValidateRoomLayout_EmptyRoom_ReturnsZeroIssues()
        {
            RRSRoomRoot root = CreateTestRoomRoot("EmptyRoom", 6f, 6f);

            LayoutValidationReport report = RRSLayoutValidator.ValidateRoomLayout(root);

            Assert.IsNotNull(report);
            Assert.AreEqual(0, report.InspectedObjectCount);
            Assert.IsFalse(report.HasIssues);
            Assert.AreEqual(0, report.ErrorCount);
            Assert.AreEqual(0, report.WarningCount);
            Assert.AreEqual(0, report.InfoCount);
        }

        [Test]
        public void ValidateRoomLayout_FurnitureInsideRoom_ReturnsNoIssues()
        {
            RRSRoomRoot root = CreateTestRoomRoot("CleanRoom", 6f, 6f);
            CreateBoxFurniture(root, "Table", new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 1f));

            LayoutValidationReport report = RRSLayoutValidator.ValidateRoomLayout(root);

            Assert.AreEqual(1, report.InspectedObjectCount);
            Assert.IsFalse(report.HasIssues);
        }

        [Test]
        public void ValidateRoomLayout_FurnitureOutsideRoom_ReportsBoundaryError()
        {
            RRSRoomRoot root = CreateTestRoomRoot("BoundaryRoom", 4f, 4f);
            CreateBoxFurniture(root, "OutsideChair", new Vector3(3.0f, 0.5f, 0f), new Vector3(0.8f, 1f, 0.8f));

            LayoutValidationReport report = RRSLayoutValidator.ValidateRoomLayout(root);

            Assert.GreaterOrEqual(report.ErrorCount, 1);
            Assert.IsTrue(report.Issues.Any(i =>
                i.Severity == LayoutIssueSeverity.Error &&
                i.Category == LayoutIssueCategory.Boundary &&
                i.AffectedObjectName == "OutsideChair"));
        }

        [Test]
        public void ValidateRoomLayout_RotatedRoomRoot_RespectsRoomLocalCoordinates()
        {
            RRSRoomRoot root = CreateTestRoomRoot("RotatedRoom", 6f, 4f);
            root.transform.position = new Vector3(12f, 0f, -8f);
            root.transform.rotation = Quaternion.Euler(0f, 45f, 0f);

            // Place inside room-local coordinates near center.
            GameObject inside = CreateBoxFurniture(root, "RotatedTable", Vector3.zero, new Vector3(1f, 1f, 1f));
            inside.transform.localPosition = new Vector3(1f, 0.5f, 0.5f);

            LayoutValidationReport report = RRSLayoutValidator.ValidateRoomLayout(root);

            Assert.AreEqual(0, report.ErrorCount);
            Assert.AreEqual(0, report.WarningCount);
        }

        [Test]
        public void ValidateRoomLayout_OverlappingFurniture_ReportsOverlapWarning()
        {
            RRSRoomRoot root = CreateTestRoomRoot("OverlapRoom", 6f, 6f);
            CreateBoxFurniture(root, "DeskA", new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 1f, 1.2f));
            CreateBoxFurniture(root, "DeskB", new Vector3(0.5f, 0.5f, 0f), new Vector3(1.2f, 1f, 1.2f));

            LayoutValidationReport report = RRSLayoutValidator.ValidateRoomLayout(root);

            Assert.IsTrue(report.Issues.Any(i =>
                i.Severity == LayoutIssueSeverity.Warning &&
                i.Category == LayoutIssueCategory.Overlap));
        }

        [Test]
        public void ValidateRoomLayout_SingleItemWithMultipleChildColliders_DoesNotSelfOverlap()
        {
            RRSRoomRoot root = CreateTestRoomRoot("CompoundRoom", 6f, 6f);
            GameObject compound = CreateBoxFurniture(root, "CompoundCabinet", new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 1f));

            GameObject childPart = new GameObject("Drawer");
            childPart.transform.SetParent(compound.transform, false);
            childPart.transform.localPosition = new Vector3(0.1f, 0f, 0f);
            BoxCollider childCol = childPart.AddComponent<BoxCollider>();
            childCol.size = new Vector3(0.9f, 0.4f, 0.9f);

            LayoutValidationReport report = RRSLayoutValidator.ValidateRoomLayout(root);

            Assert.AreEqual(1, report.InspectedObjectCount);
            Assert.IsFalse(report.Issues.Any(i => i.Category == LayoutIssueCategory.Overlap));
        }

        [Test]
        public void ValidateRoomLayout_DoorObstruction_ReportsOpeningClearanceWarning()
        {
            RRSRoomRoot root = CreateTestRoomRoot("DoorRoom", 6f, 6f);
            root.RoomDefinition.Openings.Add(new RoomOpening
            {
                OpeningId = "door-north",
                OpeningType = RoomOpeningType.Door,
                Wall = RoomWallSide.North,
                HorizontalOffset = 0f,
                Width = 1.0f,
                Height = 2.1f,
                VerticalOffset = 0f
            });

            // Place directly in front of North door (z = +3.0f inner face, within 0.8m clearance zone).
            CreateBoxFurniture(root, "BlockingCrate", new Vector3(0f, 0.5f, 2.5f), new Vector3(0.8f, 1f, 0.6f));

            LayoutValidationReport report = RRSLayoutValidator.ValidateRoomLayout(root);

            Assert.IsTrue(report.Issues.Any(i =>
                i.Severity == LayoutIssueSeverity.Warning &&
                i.Category == LayoutIssueCategory.OpeningClearance &&
                i.Message.Contains("doorway")));
        }

        [Test]
        public void ValidateRoomLayout_WindowObstructionAndBelowSill_DifferentiatesHeight()
        {
            RRSRoomRoot root = CreateTestRoomRoot("WindowRoom", 6f, 6f);
            root.RoomDefinition.Openings.Add(new RoomOpening
            {
                OpeningId = "win-east",
                OpeningType = RoomOpeningType.Window,
                Wall = RoomWallSide.East,
                HorizontalOffset = 0f,
                Width = 1.4f,
                Height = 1.2f,
                VerticalOffset = 1.0f
            });

            // Low bench below 1.0m sill (max Y = 0.6m) should NOT obstruct the window.
            CreateBoxFurniture(root, "LowBench", new Vector3(2.85f, 0.3f, 0f), new Vector3(0.25f, 0.6f, 1.0f));
            // Tall bookshelf reaching Y = 2.0m right in front of the East window SHOULD warn.
            CreateBoxFurniture(root, "TallShelf", new Vector3(2.85f, 1.0f, 0.2f), new Vector3(0.25f, 2.0f, 0.5f));

            LayoutValidationReport report = RRSLayoutValidator.ValidateRoomLayout(root);

            Assert.IsFalse(report.Issues.Any(i =>
                i.Category == LayoutIssueCategory.OpeningClearance &&
                i.AffectedObjectName == "LowBench"));
            Assert.IsTrue(report.Issues.Any(i =>
                i.Severity == LayoutIssueSeverity.Warning &&
                i.Category == LayoutIssueCategory.OpeningClearance &&
                i.AffectedObjectName == "TallShelf"));
        }

        [Test]
        public void ValidateRoomLayout_WallIntersection_ReportsWallClearanceWarning()
        {
            RRSRoomRoot root = CreateTestRoomRoot("WallRoom", 6f, 6f);
            // West wall inner face is at x = -3.0f. Place sofa intersecting it.
            CreateBoxFurniture(root, "WallSofa", new Vector3(-2.75f, 0.5f, 0f), new Vector3(0.8f, 1f, 1.5f));

            LayoutValidationReport report = RRSLayoutValidator.ValidateRoomLayout(root);

            Assert.IsTrue(report.Issues.Any(i =>
                i.Severity == LayoutIssueSeverity.Warning &&
                i.Category == LayoutIssueCategory.WallClearance &&
                i.AffectedObjectName == "WallSofa"));
        }

        [Test]
        public void ValidateRoomLayout_NoColliderUsesMeshFallback_AndNoBoundsReportsInfo()
        {
            RRSRoomRoot root = CreateTestRoomRoot("FallbackRoom", 6f, 6f);

            // Item with MeshFilter only (no Collider).
            GameObject meshOnly = GameObject.CreatePrimitive(PrimitiveType.Cube);
            meshOnly.name = "MeshOnlyLamp";
            Object.DestroyImmediate(meshOnly.GetComponent<Collider>());
            Transform container = EnsureContainer(root);
            meshOnly.transform.SetParent(container, false);
            meshOnly.transform.localPosition = new Vector3(2.8f, 0.5f, 0f); // overlaps East wall

            // Empty GameObject with no Collider or MeshFilter.
            GameObject emptyItem = new GameObject("EmptyMarker");
            emptyItem.transform.SetParent(container, false);
            emptyItem.transform.localPosition = Vector3.zero;

            LayoutValidationReport report = RRSLayoutValidator.ValidateRoomLayout(root);

            Assert.AreEqual(2, report.InspectedObjectCount);
            Assert.IsTrue(report.Issues.Any(i =>
                i.Severity == LayoutIssueSeverity.Warning &&
                i.Category == LayoutIssueCategory.WallClearance &&
                i.AffectedObjectName == "MeshOnlyLamp"));
            Assert.IsTrue(report.Issues.Any(i =>
                i.Severity == LayoutIssueSeverity.Info &&
                i.Category == LayoutIssueCategory.Bounds &&
                i.AffectedObjectName == "EmptyMarker"));
        }

        [Test]
        public void ValidateRoomLayout_IsNonDestructive_DoesNotModifyTransformsOrCreateContainer()
        {
            RRSRoomRoot root = CreateTestRoomRoot("NonDestructiveRoom", 4f, 4f);
            // Do NOT create _RRS_Placed_Furniture container yet.
            LayoutValidationReport emptyReport = RRSLayoutValidator.ValidateRoomLayout(root);
            Assert.AreEqual(0, emptyReport.InspectedObjectCount);
            Assert.IsNull(root.transform.Find(RRSRoomRoot.PlacedFurnitureName),
                "Validation must not create _RRS_Placed_Furniture when missing.");

            GameObject item = CreateBoxFurniture(root, "StaticChair", new Vector3(5f, 0.5f, 0f), Vector3.one);
            Vector3 initialPos = item.transform.localPosition;
            Quaternion initialRot = item.transform.localRotation;

            LayoutValidationReport report = RRSLayoutValidator.ValidateRoomLayout(root);
            Assert.GreaterOrEqual(report.ErrorCount, 1);
            Assert.AreEqual(initialPos, item.transform.localPosition);
            Assert.AreEqual(initialRot, item.transform.localRotation);
        }

        private RRSRoomRoot CreateTestRoomRoot(string roomName, float width, float length)
        {
            RoomDefinition def = ScriptableObject.CreateInstance<RoomDefinition>();
            def.name = roomName;
            def.RoomName = roomName;
            def.Width = width;
            def.Length = length;
            def.WallHeight = 3.0f;
            def.WallThickness = 0.2f;
            createdAssets.Add(def);

            RoomRootResult result = RoomRootManager.CreateRoomInScene(def, SceneManager.GetActiveScene(), selectInEditor: false);
            Assert.IsTrue(result.Success);
            createdSceneObjects.Add(result.RoomRoot.gameObject);
            return result.RoomRoot;
        }

        private static Transform EnsureContainer(RRSRoomRoot root)
        {
            Transform existing = root.transform.Find(RRSRoomRoot.PlacedFurnitureName);
            if (existing != null)
            {
                return existing;
            }

            GameObject container = new GameObject(RRSRoomRoot.PlacedFurnitureName);
            container.transform.SetParent(root.transform, false);
            return container.transform;
        }

        private static GameObject CreateBoxFurniture(RRSRoomRoot root, string name, Vector3 localPos, Vector3 size)
        {
            Transform container = EnsureContainer(root);
            GameObject go = new GameObject(name);
            go.transform.SetParent(container, false);
            go.transform.localPosition = localPos;
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.size = size;
            return go;
        }
    }
}
