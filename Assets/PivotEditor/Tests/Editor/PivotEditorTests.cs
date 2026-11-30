using System.Collections.Generic;
using DetectiveRajappan.PivotEditor;
using DetectiveRajappan.PivotEditor.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DetectiveRajappan.PivotEditor.Tests.Editor
{
    public sealed class PivotEditorTests
    {
        private readonly List<Object> cleanupObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            Selection.objects = new Object[0];
            for (var i = cleanupObjects.Count - 1; i >= 0; i--)
            {
                if (cleanupObjects[i] != null)
                    Object.DestroyImmediate(cleanupObjects[i]);
            }
            cleanupObjects.Clear();
        }

        private GameObject CreateTrackedCube(Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetPositionAndRotation(pos, rot);
            cube.transform.localScale = scale;
            cleanupObjects.Add(cube);
            return cube;
        }

        [Test]
        public void CreateAndRestoreWrapper_PreservesTransformAndSiblingIndex()
        {
            var parent = new GameObject("Parent");
            cleanupObjects.Add(parent);
            var siblingA = new GameObject("SiblingA");
            siblingA.transform.SetParent(parent.transform);
            var target = CreateTrackedCube(new Vector3(2f, 3f, -1f), Quaternion.Euler(15f, 45f, 0f), new Vector3(2f, 1.5f, 0.5f));
            target.transform.SetParent(parent.transform, true);
            var siblingB = new GameObject("SiblingB");
            siblingB.transform.SetParent(parent.transform);

            var expectedWorldPos = target.transform.position;
            var expectedWorldRot = target.transform.rotation;
            var expectedScale = target.transform.localScale;
            var expectedSiblingIndex = target.transform.GetSiblingIndex();

            Assert.IsTrue(PivotWrapperUtility.TryCreateWrapper(target, out var marker, out var createErr), createErr);
            cleanupObjects.Add(marker.gameObject);

            Assert.AreEqual(Vector3.one, marker.transform.localScale);
            Assert.AreEqual(target.transform, marker.ContentRoot);
            Assert.AreEqual(marker.transform, target.transform.parent);
            Assert.That(Vector3.Distance(expectedWorldPos, target.transform.position), Is.LessThan(1e-4f));

            PivotWrapperUtility.ApplyWorldDelta(marker, new Vector3(1.5f, -0.5f, 2f));
            Assert.That(Vector3.Distance(expectedWorldPos, target.transform.position), Is.LessThan(1e-4f));

            Assert.IsTrue(PivotWrapperUtility.TryRestoreWrapper(marker, out var restoreErr), restoreErr);
            Assert.AreEqual(parent.transform, target.transform.parent);
            Assert.AreEqual(expectedSiblingIndex, target.transform.GetSiblingIndex());
            Assert.That(Vector3.Distance(expectedWorldPos, target.transform.position), Is.LessThan(1e-4f));
            Assert.That(Quaternion.Angle(expectedWorldRot, target.transform.rotation), Is.LessThan(1e-3f));
            Assert.That(Vector3.Distance(expectedScale, target.transform.localScale), Is.LessThan(1e-4f));
        }

        [Test]
        public void WindowPanelRegression_HingePivotMoveRotateUndoRedoAndRevert()
        {
            // Thin window panel: 1.0 wide (X), 1.5 tall (Y), 0.06 thick (Z), rotated 30 deg in scene
            var panel = CreateTrackedCube(new Vector3(4f, 1.5f, 2f), Quaternion.Euler(0f, 30f, 0f), new Vector3(1.0f, 1.5f, 0.06f));
            var originalPos = panel.transform.position;
            var originalRot = panel.transform.rotation;
            var originalScale = panel.transform.localScale;

            Undo.ClearAll();

            // 1-2. Create pivot handle
            Assert.IsTrue(PivotWrapperUtility.TryCreateWrapper(panel, out var marker, out var err), err);
            cleanupObjects.Add(marker.gameObject);
            Assert.That(Vector3.Distance(originalPos, panel.transform.position), Is.LessThan(1e-4f));

            // 3-4. Move pivot to hinge-side edge (Local Left)
            Assert.IsTrue(PivotWrapperUtility.SnapPivotToBoundsNormalized(marker, Vector3.left, PivotSpace.Local));
            var hingePos = marker.transform.position;
            Assert.That(Vector3.Distance(originalPos, panel.transform.position), Is.LessThan(1e-4f));
            Assert.That(Quaternion.Angle(originalRot, panel.transform.rotation), Is.LessThan(1e-3f));

            // 5-6. Rotate 90 deg around vertical hinge axis (Local Y) -> panel must swing around hingePos
            PivotWrapperUtility.RotateAroundPivotWithUndo(marker, new Vector3(0f, 90f, 0f), PivotSpace.Local);
            Assert.That(Vector3.Distance(hingePos, marker.transform.position), Is.LessThan(1e-4f));
            Assert.That(Quaternion.Angle(originalRot * Quaternion.Euler(0f, 90f, 0f), panel.transform.rotation), Is.LessThan(1e-2f));
            // Panel center should now be 0.5m away from hinge along the swung direction, not at originalPos
            Assert.That(Vector3.Distance(hingePos, panel.transform.position), Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(Vector3.Distance(originalPos, panel.transform.position), Is.GreaterThan(0.5f));

            // 7-8. Move pivot again (e.g. to Bottom) and rotate again
            Assert.IsTrue(PivotWrapperUtility.SnapPivotToBoundsNormalized(marker, Vector3.down, PivotSpace.Local));
            var secondPivotPos = marker.transform.position;
            PivotWrapperUtility.RotateAroundPivotWithUndo(marker, new Vector3(0f, -45f, 0f), PivotSpace.Local);
            Assert.That(Vector3.Distance(secondPivotPos, marker.transform.position), Is.LessThan(1e-4f));

            // 9. Undo and Redo
            Undo.PerformUndo(); // undoes -45 deg
            Undo.PerformUndo(); // undoes snap to bottom
            Undo.PerformUndo(); // undoes 90 deg swing
            Assert.That(Vector3.Distance(originalPos, panel.transform.position), Is.LessThan(1e-3f));
            Assert.That(Quaternion.Angle(originalRot, panel.transform.rotation), Is.LessThan(1e-2f));

            Undo.PerformRedo(); // redoes 90 deg swing
            Assert.That(Vector3.Distance(hingePos, panel.transform.position), Is.EqualTo(0.5f).Within(1e-3f));

            Undo.PerformUndo(); // back to unrotated hinge state

            // 10. Revert and verify original state
            Assert.IsTrue(PivotWrapperUtility.TryRestoreWrapper(marker, out var restoreErr), restoreErr);
            Assert.That(Vector3.Distance(originalPos, panel.transform.position), Is.LessThan(1e-3f));
            Assert.That(Quaternion.Angle(originalRot, panel.transform.rotation), Is.LessThan(1e-2f));
            Assert.That(Vector3.Distance(originalScale, panel.transform.localScale), Is.LessThan(1e-4f));
        }

        [Test]
        public void LocalVsWorldRotation_BehavesPredictablyUnderRotatedParent()
        {
            var parent = new GameObject("RotatedParent");
            parent.transform.SetPositionAndRotation(new Vector3(1f, 0f, 1f), Quaternion.Euler(0f, 45f, 0f));
            cleanupObjects.Add(parent);

            var child = CreateTrackedCube(new Vector3(2f, 1f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1f, 2f, 0.5f));
            child.transform.SetParent(parent.transform, true);

            Assert.IsTrue(PivotWrapperUtility.TryCreateWrapper(child, out var marker, out var err), err);
            cleanupObjects.Add(marker.gameObject);

            var startWorldRot = child.transform.rotation;
            PivotWrapperUtility.RotateAroundPivotWithUndo(marker, new Vector3(0f, 30f, 0f), PivotSpace.World);
            Assert.That(Quaternion.Angle(Quaternion.Euler(0f, 30f, 0f) * startWorldRot, child.transform.rotation), Is.LessThan(1e-2f));

            var midWorldRot = child.transform.rotation;
            PivotWrapperUtility.RotateAroundPivotWithUndo(marker, new Vector3(30f, 0f, 0f), PivotSpace.Local);
            Assert.That(Quaternion.Angle(midWorldRot * Quaternion.Euler(30f, 0f, 0f), child.transform.rotation), Is.LessThan(1e-2f));
        }

        [Test]
        public void ReorientPivotAxesOnly_KeepsContentWorldPoseInvariant()
        {
            var target = CreateTrackedCube(new Vector3(1f, 2f, 3f), Quaternion.Euler(10f, 20f, 30f), new Vector3(0.2f, 2f, 1.5f));
            var expectedPos = target.transform.position;
            var expectedRot = target.transform.rotation;

            Assert.IsTrue(PivotWrapperUtility.TryCreateWrapper(target, out var marker, out var err), err);
            cleanupObjects.Add(marker.gameObject);

            PivotWrapperUtility.ApplyWorldDelta(marker, new Vector3(0.5f, -1f, 0.25f));
            PivotWrapperUtility.ReorientPivotAxesOnly(marker, Quaternion.Euler(25f, -60f, 15f));

            Assert.That(Vector3.Distance(expectedPos, target.transform.position), Is.LessThan(1e-4f));
            Assert.That(Quaternion.Angle(expectedRot, target.transform.rotation), Is.LessThan(1e-3f));
        }

        [Test]
        public void RepeatedRotation_DoesNotAccumulateDrift()
        {
            var target = CreateTrackedCube(new Vector3(0f, 0f, 0f), Quaternion.identity, new Vector3(2f, 1f, 0.2f));
            Assert.IsTrue(PivotWrapperUtility.TryCreateWrapper(target, out var marker, out var err), err);
            cleanupObjects.Add(marker.gameObject);

            PivotWrapperUtility.SnapPivotToBoundsNormalized(marker, Vector3.left, PivotSpace.Local);
            var hingePos = marker.transform.position;
            var startPos = target.transform.position;
            var startRot = target.transform.rotation;

            for (var i = 0; i < 36; i++)
                PivotWrapperUtility.RotateAroundPivotWithUndo(marker, new Vector3(0f, 10f, 0f), PivotSpace.Local);

            Assert.That(Vector3.Distance(hingePos, marker.transform.position), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(startPos, target.transform.position), Is.LessThan(1e-3f));
            Assert.That(Quaternion.Angle(startRot, target.transform.rotation), Is.LessThan(1e-2f));
        }

        [Test]
        public void BoundsCalculation_ReportsSourceAndSnapsRotatedObject()
        {
            var target = CreateTrackedCube(Vector3.zero, Quaternion.Euler(0f, 45f, 0f), new Vector3(2f, 4f, 1f));
            Assert.IsTrue(PivotWrapperUtility.TryGetBoundsInfo(target, out var meshInfo));
            Assert.IsTrue(meshInfo.IsValid);
            Assert.AreEqual(PivotBoundsSource.MeshFilter, meshInfo.Source);

            Assert.IsTrue(PivotWrapperUtility.TryCreateWrapper(target, out var marker, out var err), err);
            cleanupObjects.Add(marker.gameObject);

            // Local Left (-X) of 2-wide rotated cube should be 1.0 unit from center along -right
            Assert.IsTrue(PivotWrapperUtility.SnapPivotToBoundsNormalized(marker, Vector3.left, PivotSpace.Local));
            var expectedLeft = target.transform.TransformPoint(new Vector3(-0.5f, 0f, 0f));
            Assert.That(Vector3.Distance(expectedLeft, marker.transform.position), Is.LessThan(1e-3f));

            // Collider fallback when no Renderer is present
            var colOnly = new GameObject("ColliderOnly");
            var box = colOnly.AddComponent<BoxCollider>();
            box.size = new Vector3(2f, 2f, 2f);
            cleanupObjects.Add(colOnly);
            Assert.IsTrue(PivotWrapperUtility.TryGetBoundsInfo(colOnly, out var colInfo));
            Assert.AreEqual(PivotBoundsSource.Collider, colInfo.Source);
        }

        [Test]
        public void FinalizeWrapper_RemovesMarkerAndKeepsNewPivot()
        {
            var target = CreateTrackedCube(new Vector3(5f, 0f, 0f), Quaternion.identity, Vector3.one);
            Assert.IsTrue(PivotWrapperUtility.TryCreateWrapper(target, out var marker, out var err), err);
            var wrapperGo = marker.gameObject;
            cleanupObjects.Add(wrapperGo);

            PivotWrapperUtility.ApplyWorldDelta(marker, new Vector3(0f, -0.5f, 0f));
            var expectedPivotPos = wrapperGo.transform.position;

            Assert.IsTrue(PivotWrapperUtility.TryFinalizeWrapper(marker, out var finalized, out var finErr), finErr);
            Assert.AreEqual(wrapperGo, finalized);
            Assert.IsNull(finalized.GetComponent<PivotRootMarker>());
            Assert.That(Vector3.Distance(expectedPivotPos, finalized.transform.position), Is.LessThan(1e-4f));
            Assert.IsFalse(finalized.name.StartsWith("[Pivot] "));
        }

        [Test]
        public void InvalidSelections_RejectNullAndDoubleWrap()
        {
            Assert.IsFalse(PivotWrapperUtility.TryCreateWrapper(null, out _, out var nullErr));
            Assert.IsNotEmpty(nullErr);

            var target = CreateTrackedCube(Vector3.zero, Quaternion.identity, Vector3.one);
            Assert.IsTrue(PivotWrapperUtility.TryCreateWrapper(target, out var marker, out var err), err);
            cleanupObjects.Add(marker.gameObject);

            Selection.activeGameObject = target;
            var parentMarkers = PivotWrapperUtility.GetParentMarkersOfSelection();
            Assert.AreEqual(1, parentMarkers.Count);
            Assert.AreEqual(marker, parentMarkers[0]);

            Assert.IsFalse(PivotWrapperUtility.TryCreateWrapper(target, out _, out var doubleWrapErr));
            Assert.IsNotEmpty(doubleWrapErr);
        }

        [Test]
        public void ZeroScaleWrapper_DoesNotProduceNaNOnMove()
        {
            var target = CreateTrackedCube(new Vector3(1f, 1f, 1f), Quaternion.identity, new Vector3(1f, 0f, 1f));
            Assert.IsTrue(PivotWrapperUtility.TryCreateWrapper(target, out var marker, out var err), err);
            cleanupObjects.Add(marker.gameObject);

            PivotWrapperUtility.ApplyWorldDelta(marker, new Vector3(2f, 3f, -1f));
            Assert.IsFalse(float.IsNaN(target.transform.localPosition.x));
            Assert.IsFalse(float.IsNaN(target.transform.localPosition.y));
            Assert.IsFalse(float.IsNaN(target.transform.localPosition.z));
        }

        [Test]
        public void CreateBakedMeshCopy_TransformsVerticesToNewPivot()
        {
            var target = CreateTrackedCube(Vector3.zero, Quaternion.identity, Vector3.one);
            Assert.IsTrue(PivotWrapperUtility.TryCreateWrapper(target, out var marker, out var err), err);
            cleanupObjects.Add(marker.gameObject);

            PivotWrapperUtility.ApplyWorldDelta(marker, new Vector3(0f, -0.5f, 0f));

            var baked = PivotWrapperUtility.CreateBakedMeshCopy(marker, out var bakeErr);
            Assert.IsNotNull(baked, bakeErr);
            cleanupObjects.Add(baked);

            Assert.That(baked.bounds.min.y, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(baked.bounds.max.y, Is.EqualTo(1f).Within(1e-3f));
        }
    }
}
