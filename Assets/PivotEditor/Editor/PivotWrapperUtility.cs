using System;
using System.Collections.Generic;
using System.Linq;
using DetectiveRajappan.PivotEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DetectiveRajappan.PivotEditor.Editor
{
    public enum PivotSpace
    {
        Local = 0,
        World = 1
    }

    public enum PivotBoundsSource
    {
        None = 0,
        MeshFilter = 1,
        SkinnedMeshRenderer = 2,
        Renderer = 3,
        Collider = 4
    }

    internal readonly struct PivotBoundsInfo
    {
        public readonly Bounds LocalBounds;
        public readonly Bounds WorldBounds;
        public readonly PivotBoundsSource Source;
        public readonly bool IsValid;

        public PivotBoundsInfo(Bounds localBounds, Bounds worldBounds, PivotBoundsSource source, bool isValid)
        {
            LocalBounds = localBounds;
            WorldBounds = worldBounds;
            Source = source;
            IsValid = isValid;
        }
    }

    internal static class PivotWrapperUtility
    {
        private const string WrapperPrefix = "[Pivot] ";
        private const string CreateUndoName = "Create Pivot Handle";
        private const string RestoreUndoName = "Remove Pivot Handle";
        private const string FinalizeUndoName = "Keep Pivot Handle";
        private const string MoveUndoName = "Move Pivot";
        private const string RotateUndoName = "Rotate Around Pivot";
        private const string ReorientUndoName = "Reorient Pivot Axes";
        private const string BakeUndoName = "Bake Pivot to Mesh";
        private const float ScaleEpsilon = 1e-6f;

        internal static bool TryCreateWrapper(GameObject original, out PivotRootMarker marker, out string error)
        {
            marker = null;
            error = null;

            if (!CanEdit(original, out error))
                return false;

            if (original.TryGetComponent(out PivotRootMarker existing))
            {
                marker = existing;
                return true;
            }

            var parentMarker = original.GetComponentInParent<PivotRootMarker>(true);
            if (parentMarker != null)
            {
                error = $"'{original.name}' is already inside pivot handle '{parentMarker.name}'. Select the pivot handle instead.";
                return false;
            }

            var originalTransform = original.transform;
            var oldParent = originalTransform.parent;
            var oldSiblingIndex = originalTransform.GetSiblingIndex();
            var oldLocalPosition = originalTransform.localPosition;
            var oldLocalRotation = originalTransform.localRotation;
            var oldLocalScale = originalTransform.localScale;

            Undo.IncrementCurrentGroup();
            var undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(CreateUndoName);

            var wrapper = new GameObject($"{WrapperPrefix}{original.name}");
            Undo.RegisterCreatedObjectUndo(wrapper, CreateUndoName);

            if (oldParent != null)
            {
                Undo.SetTransformParent(wrapper.transform, oldParent, CreateUndoName);
            }
            else if (wrapper.scene != original.scene)
            {
                Undo.MoveGameObjectToScene(wrapper, original.scene, CreateUndoName);
            }

            // Keep wrapper at unit localScale so non-uniform scale on the content never causes
            // shear/skew or scale distortion when rotating around the pivot.
            Undo.RecordObject(wrapper.transform, CreateUndoName);
            wrapper.transform.localPosition = oldLocalPosition;
            wrapper.transform.localRotation = oldLocalRotation;
            wrapper.transform.localScale = Vector3.one;
            Undo.SetSiblingIndex(wrapper.transform, oldSiblingIndex, CreateUndoName);

            var newMarker = Undo.AddComponent<PivotRootMarker>(wrapper);
            Undo.RecordObject(newMarker, CreateUndoName);
            newMarker.Initialize(originalTransform);

            Undo.SetTransformParent(originalTransform, wrapper.transform, CreateUndoName);
            Undo.RecordObject(originalTransform, CreateUndoName);
            originalTransform.localPosition = Vector3.zero;
            originalTransform.localRotation = Quaternion.identity;
            originalTransform.localScale = oldLocalScale;

            RecordPrefabOverrides(wrapper.transform, originalTransform, newMarker);

            Undo.CollapseUndoOperations(undoGroup);
            marker = newMarker;
            return true;
        }

        internal static bool TryRestoreWrapper(PivotRootMarker marker, out string error)
        {
            error = null;
            if (marker == null || marker.ContentRoot == null)
            {
                error = "The selected pivot handle has no content object. It may have been edited or damaged.";
                return false;
            }

            var wrapper = marker.transform;
            var content = marker.ContentRoot;
            if (content.parent != wrapper)
            {
                error = "The pivot handle's content must remain its direct child to restore it safely.";
                return false;
            }

            if (!CanEdit(wrapper.gameObject, out error))
                return false;

            var parent = wrapper.parent;
            var siblingIndex = wrapper.GetSiblingIndex();
            var restoredLocalPosition = wrapper.localPosition +
                                        wrapper.localRotation * Vector3.Scale(wrapper.localScale, content.localPosition);
            var restoredLocalRotation = Quaternion.Normalize(wrapper.localRotation * content.localRotation);
            var restoredLocalScale = Vector3.Scale(wrapper.localScale, content.localScale);

            Undo.IncrementCurrentGroup();
            var undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(RestoreUndoName);

            for (var childIndex = wrapper.childCount - 1; childIndex >= 0; childIndex--)
            {
                var wrapperChild = wrapper.GetChild(childIndex);
                if (wrapperChild == content)
                    continue;

                Undo.SetTransformParent(wrapperChild, content, RestoreUndoName);
                RecordPrefabOverrides(wrapperChild);
            }

            Undo.SetTransformParent(content, parent, RestoreUndoName);
            Undo.RecordObject(content, RestoreUndoName);
            content.localPosition = restoredLocalPosition;
            content.localRotation = restoredLocalRotation;
            content.localScale = restoredLocalScale;
            Undo.SetSiblingIndex(content, siblingIndex, RestoreUndoName);
            RecordPrefabOverrides(content);
            Undo.DestroyObjectImmediate(wrapper.gameObject);

            Undo.CollapseUndoOperations(undoGroup);
            return true;
        }

        internal static bool TryFinalizeWrapper(PivotRootMarker marker, out GameObject finalizedObject, out string error)
        {
            finalizedObject = null;
            error = null;

            if (marker == null || marker.ContentRoot == null)
            {
                error = "The selected pivot handle has no content object.";
                return false;
            }

            var wrapperGo = marker.gameObject;
            if (!CanEdit(wrapperGo, out error))
                return false;

            Undo.IncrementCurrentGroup();
            var undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(FinalizeUndoName);

            Undo.RecordObject(wrapperGo, FinalizeUndoName);
            if (wrapperGo.name.StartsWith(WrapperPrefix, StringComparison.Ordinal))
            {
                var stripped = wrapperGo.name.Substring(WrapperPrefix.Length);
                if (!string.IsNullOrWhiteSpace(stripped))
                    wrapperGo.name = stripped;
            }

            Undo.DestroyObjectImmediate(marker);
            RecordPrefabOverrides(wrapperGo);
            Undo.CollapseUndoOperations(undoGroup);

            finalizedObject = wrapperGo;
            return true;
        }

        internal static void ApplyWorldDelta(PivotRootMarker marker, Vector3 worldDelta)
        {
            if (marker == null || marker.ContentRoot == null || worldDelta.sqrMagnitude == 0f)
                return;

            var wrapper = marker.transform;
            if (HasNearZeroScale(wrapper.lossyScale))
            {
                var childTransforms = CaptureChildWorldTransforms(wrapper);
                wrapper.position += worldDelta;
                RestoreChildWorldTransforms(childTransforms);
                RecordPrefabOverrides(wrapper, marker.ContentRoot, marker);
                return;
            }

            var localDelta = wrapper.InverseTransformVector(worldDelta);
            if (IsInvalidVector(localDelta))
                return;

            wrapper.position += worldDelta;
            for (var childIndex = 0; childIndex < wrapper.childCount; childIndex++)
            {
                var wrapperChild = wrapper.GetChild(childIndex);
                wrapperChild.localPosition -= localDelta;
                RecordPrefabOverrides(wrapperChild);
            }

            RecordPrefabOverrides(wrapper, marker.ContentRoot, marker);
        }

        /// <summary>
        /// Rotates the wrapper (and its content/children) around the edited pivot position.
        /// This is the primary rotation behaviour (e.g. swinging a door/window around its hinge).
        /// </summary>
        internal static void RotateAroundPivot(PivotRootMarker marker, Quaternion worldRotationDelta)
        {
            if (marker == null || marker.ContentRoot == null)
                return;

            var wrapper = marker.transform;
            wrapper.rotation = Quaternion.Normalize(worldRotationDelta * wrapper.rotation);
            RecordPrefabOverrides(wrapper, marker);
        }

        internal static void RotateAroundPivotWithUndo(PivotRootMarker marker, Vector3 eulerDelta, PivotSpace space, string undoName = RotateUndoName)
        {
            if (marker == null || marker.ContentRoot == null)
                return;

            var wrapper = marker.transform;
            Undo.RecordObject(wrapper, undoName);

            if (space == PivotSpace.Local)
                wrapper.localRotation = Quaternion.Normalize(wrapper.localRotation * Quaternion.Euler(eulerDelta));
            else
                wrapper.rotation = Quaternion.Normalize(Quaternion.Euler(eulerDelta) * wrapper.rotation);

            RecordPrefabOverrides(wrapper, marker);
        }

        internal static void SetPivotRotationWithUndo(PivotRootMarker marker, Quaternion targetRotation, PivotSpace space, string undoName = RotateUndoName)
        {
            if (marker == null || marker.ContentRoot == null)
                return;

            var wrapper = marker.transform;
            Undo.RecordObject(wrapper, undoName);

            if (space == PivotSpace.Local)
                wrapper.localRotation = Quaternion.Normalize(targetRotation);
            else
                wrapper.rotation = Quaternion.Normalize(targetRotation);

            RecordPrefabOverrides(wrapper, marker);
        }

        /// <summary>
        /// Rotates the wrapper's local coordinate frame around the pivot while keeping the content's
        /// world position and world rotation unchanged.
        /// </summary>
        internal static void ReorientPivotAxesOnly(PivotRootMarker marker, Quaternion worldRotationDelta)
        {
            if (marker == null || marker.ContentRoot == null)
                return;

            var wrapper = marker.transform;
            var childTransforms = CaptureChildWorldTransforms(wrapper);
            wrapper.rotation = Quaternion.Normalize(worldRotationDelta * wrapper.rotation);
            RestoreChildWorldTransforms(childTransforms);
            RecordPrefabOverrides(wrapper, marker.ContentRoot, marker);
        }

        internal static void ReorientPivotAxesWithUndo(PivotRootMarker marker, Quaternion targetRotation, PivotSpace space, string undoName = ReorientUndoName)
        {
            if (marker == null || marker.ContentRoot == null)
                return;

            var wrapper = marker.transform;
            var currentWorldRot = wrapper.rotation;
            var targetWorldRot = space == PivotSpace.World
                ? Quaternion.Normalize(targetRotation)
                : (wrapper.parent != null ? wrapper.parent.rotation * Quaternion.Normalize(targetRotation) : Quaternion.Normalize(targetRotation));

            var delta = targetWorldRot * Quaternion.Inverse(currentWorldRot);
            RecordHierarchyUndo(marker, undoName);
            ReorientPivotAxesOnly(marker, delta);
        }

        internal static void SetPivotWorldPositionWithUndo(PivotRootMarker marker, Vector3 targetWorldPosition, string undoName = MoveUndoName)
        {
            if (marker == null || marker.ContentRoot == null)
                return;

            var delta = targetWorldPosition - marker.transform.position;
            if (delta.sqrMagnitude <= 1e-10f)
                return;

            RecordHierarchyUndo(marker, undoName);
            ApplyWorldDelta(marker, delta);
        }

        internal static void SetPivotOffsetFromContentWithUndo(PivotRootMarker marker, Vector3 offset, PivotSpace space, string undoName = MoveUndoName)
        {
            if (marker == null || marker.ContentRoot == null)
                return;

            Vector3 desiredPivotWorldPos;
            if (space == PivotSpace.Local)
                desiredPivotWorldPos = marker.ContentRoot.position + marker.transform.TransformVector(offset);
            else
                desiredPivotWorldPos = marker.ContentRoot.position + offset;

            SetPivotWorldPositionWithUndo(marker, desiredPivotWorldPos, undoName);
        }

        internal static void ResetPivotPositionWithUndo(PivotRootMarker marker)
        {
            if (marker == null || marker.ContentRoot == null)
                return;

            var deltaPos = marker.ContentRoot.position - marker.transform.position;
            if (deltaPos.sqrMagnitude <= 1e-10f)
                return;

            RecordHierarchyUndo(marker, "Reset Pivot Position");
            ApplyWorldDelta(marker, deltaPos);
        }

        internal static void ResetPivotAxesToContentWithUndo(PivotRootMarker marker)
        {
            if (marker == null || marker.ContentRoot == null)
                return;

            var deltaRot = marker.ContentRoot.rotation * Quaternion.Inverse(marker.transform.rotation);
            if (Quaternion.Angle(Quaternion.identity, deltaRot) <= 1e-4f)
                return;

            RecordHierarchyUndo(marker, "Reset Pivot Axes");
            ReorientPivotAxesOnly(marker, deltaRot);
        }

        internal static void ResetPivotWithUndo(PivotRootMarker marker, bool resetAxes = true)
        {
            if (marker == null || marker.ContentRoot == null)
                return;

            RecordHierarchyUndo(marker, "Reset Pivot");
            var deltaPos = marker.ContentRoot.position - marker.transform.position;
            if (deltaPos.sqrMagnitude > 1e-10f)
                ApplyWorldDelta(marker, deltaPos);

            if (resetAxes)
            {
                var deltaRot = marker.ContentRoot.rotation * Quaternion.Inverse(marker.transform.rotation);
                ReorientPivotAxesOnly(marker, deltaRot);
            }
        }

        internal static bool SnapPivotToBoundsNormalized(
            PivotRootMarker marker,
            Vector3 normalizedOffset,
            PivotSpace space = PivotSpace.Local,
            string undoName = "Snap Pivot to Bounds")
        {
            if (marker == null || marker.ContentRoot == null)
                return false;

            if (!TryGetBoundsInfo(marker.ContentRoot.gameObject, out var info) || !info.IsValid)
                return false;

            Vector3 targetWorldPos;
            if (space == PivotSpace.Local)
            {
                var localPt = info.LocalBounds.center + Vector3.Scale(info.LocalBounds.extents, normalizedOffset);
                targetWorldPos = marker.ContentRoot.TransformPoint(localPt);
            }
            else
            {
                targetWorldPos = info.WorldBounds.center + Vector3.Scale(info.WorldBounds.extents, normalizedOffset);
            }

            SetPivotWorldPositionWithUndo(marker, targetWorldPos, undoName);
            return true;
        }

        internal static bool TryGetWorldBounds(GameObject root, out Bounds bounds)
        {
            var ok = TryGetBoundsInfo(root, out var info);
            bounds = info.WorldBounds;
            return ok;
        }

        internal static bool TryGetBoundsInfo(GameObject root, out PivotBoundsInfo info)
        {
            info = default;
            if (root == null)
                return false;

            var rootTransform = root.transform;
            var hasLocal = false;
            var hasWorld = false;
            Bounds localBounds = default;
            Bounds worldBounds = default;
            var source = PivotBoundsSource.None;

            void EncapsulateLocalFromTransform(Transform srcTransform, Bounds srcLocalBounds)
            {
                var min = srcLocalBounds.min;
                var max = srcLocalBounds.max;
                for (var i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        (i & 1) == 0 ? min.x : max.x,
                        (i & 2) == 0 ? min.y : max.y,
                        (i & 4) == 0 ? min.z : max.z);
                    var worldCorner = srcTransform.TransformPoint(corner);
                    var rootLocalCorner = rootTransform.InverseTransformPoint(worldCorner);

                    if (!hasLocal)
                    {
                        localBounds = new Bounds(rootLocalCorner, Vector3.zero);
                        hasLocal = true;
                    }
                    else
                    {
                        localBounds.Encapsulate(rootLocalCorner);
                    }
                }
            }

            void EncapsulateWorldBounds(Bounds wb)
            {
                if (!hasWorld)
                {
                    worldBounds = wb;
                    hasWorld = true;
                }
                else
                {
                    worldBounds.Encapsulate(wb);
                }
            }

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var enabledRenderers = renderers.Where(r => r != null && r.enabled).ToArray();
            var targetRenderers = enabledRenderers.Length > 0 ? enabledRenderers : renderers.Where(r => r != null).ToArray();

            foreach (var renderer in targetRenderers)
            {
                EncapsulateWorldBounds(renderer.bounds);

                if (renderer is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    EncapsulateLocalFromTransform(smr.transform, smr.localBounds);
                    if (source == PivotBoundsSource.None)
                        source = PivotBoundsSource.SkinnedMeshRenderer;
                }
                else if (renderer is MeshRenderer mr && mr.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                {
                    EncapsulateLocalFromTransform(mf.transform, mf.sharedMesh.bounds);
                    if (source == PivotBoundsSource.None)
                        source = PivotBoundsSource.MeshFilter;
                }
                else
                {
                    EncapsulateLocalFromTransform(renderer.transform, renderer.localBounds);
                    if (source == PivotBoundsSource.None)
                        source = PivotBoundsSource.Renderer;
                }
            }

            if (!hasWorld)
            {
                var colliders = root.GetComponentsInChildren<Collider>(true);
                foreach (var col in colliders)
                {
                    if (col == null)
                        continue;

                    EncapsulateWorldBounds(col.bounds);
                    source = PivotBoundsSource.Collider;

                    if (col is BoxCollider box)
                    {
                        EncapsulateLocalFromTransform(box.transform, new Bounds(box.center, box.size));
                    }
                    else if (col is SphereCollider sphere)
                    {
                        EncapsulateLocalFromTransform(sphere.transform, new Bounds(sphere.center, Vector3.one * (sphere.radius * 2f)));
                    }
                    else if (col is CapsuleCollider capsule)
                    {
                        var d = capsule.radius * 2f;
                        var size = capsule.direction switch
                        {
                            0 => new Vector3(capsule.height, d, d),
                            1 => new Vector3(d, capsule.height, d),
                            _ => new Vector3(d, d, capsule.height)
                        };
                        EncapsulateLocalFromTransform(capsule.transform, new Bounds(capsule.center, size));
                    }
                    else if (col is MeshCollider mc && mc.sharedMesh != null)
                    {
                        EncapsulateLocalFromTransform(mc.transform, mc.sharedMesh.bounds);
                    }
                    else
                    {
                        // Fallback: project world AABB corners into root space
                        var wb = col.bounds;
                        var min = wb.min;
                        var max = wb.max;
                        for (var i = 0; i < 8; i++)
                        {
                            var wc = new Vector3(
                                (i & 1) == 0 ? min.x : max.x,
                                (i & 2) == 0 ? min.y : max.y,
                                (i & 4) == 0 ? min.z : max.z);
                            var lc = rootTransform.InverseTransformPoint(wc);
                            if (!hasLocal)
                            {
                                localBounds = new Bounds(lc, Vector3.zero);
                                hasLocal = true;
                            }
                            else
                            {
                                localBounds.Encapsulate(lc);
                            }
                        }
                    }
                }
            }

            if (!hasWorld || !hasLocal)
                return false;

            info = new PivotBoundsInfo(localBounds, worldBounds, source, true);
            return true;
        }

        internal static Mesh CreateBakedMeshCopy(PivotRootMarker marker, out string error)
        {
            error = null;
            if (marker == null || marker.ContentRoot == null)
            {
                error = "Pivot handle has no content object.";
                return null;
            }

            var content = marker.ContentRoot;
            var meshFilter = content.GetComponent<MeshFilter>();
            if (meshFilter == null || meshFilter.sharedMesh == null)
            {
                error = "The content object needs a MeshFilter with a valid mesh to bake.";
                return null;
            }

            var sourceMesh = meshFilter.sharedMesh;
            if (!sourceMesh.isReadable)
            {
                error = $"Mesh '{sourceMesh.name}' is not Read/Write enabled in its import settings.";
                return null;
            }

            var bakedMesh = Object.Instantiate(sourceMesh);
            bakedMesh.name = $"{sourceMesh.name}_PivotBaked";

            var matrix = Matrix4x4.TRS(content.localPosition, content.localRotation, content.localScale);
            var vertices = bakedMesh.vertices;
            for (var i = 0; i < vertices.Length; i++)
                vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
            bakedMesh.vertices = vertices;

            var normals = bakedMesh.normals;
            if (normals != null && normals.Length == vertices.Length)
            {
                var normalMatrix = matrix.inverse.transpose;
                for (var i = 0; i < normals.Length; i++)
                {
                    var n = normalMatrix.MultiplyVector(normals[i]);
                    normals[i] = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
                }
                bakedMesh.normals = normals;
            }

            var tangents = bakedMesh.tangents;
            if (tangents != null && tangents.Length == vertices.Length)
            {
                for (var i = 0; i < tangents.Length; i++)
                {
                    var t = matrix.MultiplyVector(new Vector3(tangents[i].x, tangents[i].y, tangents[i].z));
                    if (t.sqrMagnitude > 1e-12f)
                        t.Normalize();
                    tangents[i] = new Vector4(t.x, t.y, t.z, tangents[i].w);
                }
                bakedMesh.tangents = tangents;
            }

            bakedMesh.RecalculateBounds();
            return bakedMesh;
        }

        internal static bool ApplyBakedMeshAndRestore(PivotRootMarker marker, Mesh bakedMesh, out string error)
        {
            error = null;
            if (marker == null || marker.ContentRoot == null || bakedMesh == null)
            {
                error = "Invalid pivot handle or baked mesh.";
                return false;
            }

            var content = marker.ContentRoot;
            var meshFilter = content.GetComponent<MeshFilter>();
            if (meshFilter == null)
            {
                error = "Content object does not have a MeshFilter.";
                return false;
            }

            Undo.IncrementCurrentGroup();
            var undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(BakeUndoName);

            var oldMesh = meshFilter.sharedMesh;
            Undo.RecordObject(meshFilter, BakeUndoName);
            meshFilter.sharedMesh = bakedMesh;

            var meshCollider = content.GetComponent<MeshCollider>();
            if (meshCollider != null && meshCollider.sharedMesh == oldMesh)
            {
                Undo.RecordObject(meshCollider, BakeUndoName);
                meshCollider.sharedMesh = bakedMesh;
            }

            Undo.RecordObject(content, BakeUndoName);
            content.localPosition = Vector3.zero;
            content.localRotation = Quaternion.identity;
            content.localScale = Vector3.one;

            RecordPrefabOverrides(meshFilter, meshCollider, content);

            if (!TryRestoreWrapper(marker, out error))
            {
                Undo.CollapseUndoOperations(undoGroup);
                return false;
            }

            Undo.CollapseUndoOperations(undoGroup);
            return true;
        }

        internal static List<PivotRootMarker> GetSelectedTopLevelMarkers()
        {
            return GetTopLevelTransforms(Selection.transforms)
                .Select(transform => transform.GetComponent<PivotRootMarker>())
                .Where(marker => marker != null)
                .ToList();
        }

        internal static List<PivotRootMarker> GetParentMarkersOfSelection()
        {
            var result = new List<PivotRootMarker>();
            var seen = new HashSet<PivotRootMarker>();

            foreach (var transform in GetTopLevelTransforms(Selection.transforms))
            {
                if (transform.GetComponent<PivotRootMarker>() != null)
                    continue;

                var parentMarker = transform.GetComponentInParent<PivotRootMarker>(true);
                if (parentMarker != null && seen.Add(parentMarker))
                    result.Add(parentMarker);
            }

            return result;
        }

        internal static List<GameObject> GetTopLevelSelectedObjects()
        {
            return GetTopLevelTransforms(Selection.transforms)
                .Select(transform => transform.gameObject)
                .ToList();
        }

        internal static List<PivotRootMarker> FindAllMarkersInLoadedScenes()
        {
            var results = new List<PivotRootMarker>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded)
                    continue;

                foreach (var root in scene.GetRootGameObjects())
                {
                    results.AddRange(root.GetComponentsInChildren<PivotRootMarker>(true));
                }
            }
            return results;
        }

        internal static bool HasNonUniformParentScale(Transform transform)
        {
            for (var p = transform != null ? transform.parent : null; p != null; p = p.parent)
            {
                var s = p.localScale;
                if (Mathf.Abs(s.x - s.y) > 1e-4f || Mathf.Abs(s.y - s.z) > 1e-4f)
                    return true;
            }
            return false;
        }

        internal static bool CanEdit(GameObject gameObject, out string error)
        {
            if (gameObject == null)
            {
                error = "Select a GameObject in the Hierarchy first.";
                return false;
            }

            if (EditorUtility.IsPersistent(gameObject) || PrefabUtility.IsPartOfPrefabAsset(gameObject))
            {
                error = "Pivot handles can be added to scene objects and prefab instances, not prefab assets.";
                return false;
            }

            if (PrefabStageUtility.GetPrefabStage(gameObject) != null)
            {
                error = "Open prefab assets are kept unchanged. Add a pivot handle to a prefab instance in a scene instead.";
                return false;
            }

            var prefabRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(gameObject);
            if (prefabRoot != null && prefabRoot != gameObject)
            {
                error = "To preserve the prefab connection safely, select the prefab instance root. Objects inside a prefab instance cannot be wrapped directly.";
                return false;
            }

            if (!gameObject.scene.IsValid() || !gameObject.scene.isLoaded)
            {
                error = "Select an object in a loaded scene.";
                return false;
            }

            error = null;
            return true;
        }

        internal static void RecordHierarchyUndo(PivotRootMarker marker, string undoName)
        {
            if (marker == null)
                return;

            var objectsToRecord = new List<Object> { marker.transform };
            for (var childIndex = 0; childIndex < marker.transform.childCount; childIndex++)
                objectsToRecord.Add(marker.transform.GetChild(childIndex));

            Undo.RecordObjects(objectsToRecord.ToArray(), undoName);
        }

        private static IEnumerable<Transform> GetTopLevelTransforms(IEnumerable<Transform> source)
        {
            var selected = source.Where(transform => transform != null).Distinct().ToList();
            var selectedSet = new HashSet<Transform>(selected);

            foreach (var transform in selected)
            {
                var hasSelectedAncestor = false;
                for (var ancestor = transform.parent; ancestor != null; ancestor = ancestor.parent)
                {
                    if (!selectedSet.Contains(ancestor))
                        continue;
                    hasSelectedAncestor = true;
                    break;
                }

                if (!hasSelectedAncestor)
                    yield return transform;
            }
        }

        private static bool HasNearZeroScale(Vector3 scale)
        {
            return Mathf.Abs(scale.x) < ScaleEpsilon ||
                   Mathf.Abs(scale.y) < ScaleEpsilon ||
                   Mathf.Abs(scale.z) < ScaleEpsilon;
        }

        private static bool IsInvalidVector(Vector3 v)
        {
            return float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
                   float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z);
        }

        private static (Transform child, Vector3 worldPos, Quaternion worldRot)[] CaptureChildWorldTransforms(Transform wrapper)
        {
            var captured = new (Transform, Vector3, Quaternion)[wrapper.childCount];
            for (var i = 0; i < wrapper.childCount; i++)
            {
                var child = wrapper.GetChild(i);
                captured[i] = (child, child.position, child.rotation);
            }
            return captured;
        }

        private static void RestoreChildWorldTransforms((Transform child, Vector3 worldPos, Quaternion worldRot)[] captured)
        {
            for (var i = 0; i < captured.Length; i++)
            {
                var (child, worldPos, worldRot) = captured[i];
                if (child == null)
                    continue;
                child.SetPositionAndRotation(worldPos, worldRot);
                RecordPrefabOverrides(child);
            }
        }

        private static void RecordPrefabOverrides(params Object[] objects)
        {
            foreach (var target in objects)
            {
                if (target != null && PrefabUtility.IsPartOfPrefabInstance(target))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            }
        }
    }
}
