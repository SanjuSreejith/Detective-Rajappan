#if RRS_HAS_MESHCRAFT
using MeshCraft;
#endif
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    public enum RRSMeshCraftSurface
    {
        Floor = 0,
        Wall = 1,
        Box = 2
    }

    /// <summary>
    /// Bridges MeshCraft procedural modeling shapes with Rajappan Room Studio's
    /// <c>_RRS_Placed_Furniture</c> container, snapping, footprint bounds, and arrangement tools.
    /// </summary>
    public static class RRSMeshCraftIntegration
    {
        public static bool IsMeshCraftAvailable
        {
            get
            {
#if RRS_HAS_MESHCRAFT
                return true;
#else
                return false;
#endif
            }
        }

        public static void OpenMeshCraftWindow()
        {
            EditorApplication.ExecuteMenuItem("Tools/MeshCraft/Procedural Modeling");
        }

        /// <summary>
        /// Optionally attaches <c>MeshCraftEditableMesh</c> to a generated room object
        /// when <see cref="RoomDefinition.GenerateAsMeshCraftObjects"/> is enabled,
        /// preserving the exact RRS-generated mesh as <c>SourceMesh</c> for non-destructive editing.
        /// </summary>
        public static void AttachEditableMeshIfEnabled(
            GameObject target,
            RoomDefinition definition,
            Mesh sourceMesh,
            RRSMeshCraftSurface surface)
        {
#if RRS_HAS_MESHCRAFT
            if (target == null || definition == null || !definition.GenerateAsMeshCraftObjects || sourceMesh == null)
            {
                return;
            }

            var editable = target.GetComponent<MeshCraftEditableMesh>();
            if (editable == null)
            {
                editable = target.AddComponent<MeshCraftEditableMesh>();
            }

            editable.SetSourceMesh(sourceMesh);

            MeshCraftUVProjection projection = MeshCraftUVProjection.Box;
            if (surface == RRSMeshCraftSurface.Floor) projection = MeshCraftUVProjection.Floor;
            else if (surface == RRSMeshCraftSurface.Wall) projection = MeshCraftUVProjection.Wall;
            editable.SetUVSettings(projection, Vector2.one);
#endif
        }

        public const string CustomizedMeshCraftContainerName = "_RRS_MeshCraft_Customized";

        public static bool CanPrepareForMeshCraft(GameObject candidate, out string reason)
        {
            if (candidate == null)
            {
                reason = "Select an RRS-generated architectural object (wall, floor, ceiling) first.";
                return false;
            }

            if (RRSMeshCuttingUtility.IsInsideManualContainer(candidate.transform))
            {
                reason = "Manual objects (_Manual_*, _RRS_Placed_Furniture) are protected from architectural MeshCraft handoff.";
                return false;
            }

            if (!candidate.TryGetComponent<MeshFilter>(out MeshFilter mf) || mf.sharedMesh == null)
            {
                reason = $"'{candidate.name}' has no MeshFilter or Mesh assigned.";
                return false;
            }

            if (!mf.sharedMesh.isReadable)
            {
                reason = $"Mesh '{mf.sharedMesh.name}' is not CPU-readable.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        public static bool PrepareSelectedForMeshCraft(GameObject target, out string message)
        {
#if RRS_HAS_MESHCRAFT
            if (!CanPrepareForMeshCraft(target, out message))
            {
                return false;
            }

            MeshFilter mf = target.GetComponent<MeshFilter>();
            var editable = target.GetComponent<MeshCraftEditableMesh>();
            if (editable == null)
            {
                editable = Undo.AddComponent<MeshCraftEditableMesh>(target);
                editable.SetSourceMesh(mf.sharedMesh);

                MeshCraftUVProjection projection = MeshCraftUVProjection.Box;
                if (target.name.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    projection = MeshCraftUVProjection.Floor;
                else if (target.name.IndexOf("Wall", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    projection = MeshCraftUVProjection.Wall;

                editable.SetUVSettings(projection, Vector2.one);
                EditorUtility.SetDirty(target);
            }
            else if (editable.SourceMesh == null)
            {
                Undo.RecordObject(editable, "Assign SourceMesh for MeshCraft");
                editable.SetSourceMesh(mf.sharedMesh);
                EditorUtility.SetDirty(editable);
            }

            Selection.activeGameObject = target;
            OpenMeshCraftWindow();
            message = $"Prepared '{target.name}' with MeshCraftEditableMesh (source mesh preserved).";
            return true;
#else
            message = "MeshCraft package is not installed.";
            return false;
#endif
        }

        public static bool RestoreRRSOriginalMesh(GameObject target, out string message)
        {
#if RRS_HAS_MESHCRAFT
            if (target == null)
            {
                message = "No object selected.";
                return false;
            }

            var editable = target.GetComponent<MeshCraftEditableMesh>();
            var mf = target.GetComponent<MeshFilter>();
            if (editable == null || editable.SourceMesh == null || mf == null)
            {
                message = $"'{target.name}' has no MeshCraftEditableMesh source backup to restore.";
                return false;
            }

            Undo.RecordObject(editable, "Restore RRS Original Mesh");
            Undo.RecordObject(mf, "Restore RRS Original Mesh");
            editable.Modifiers.Clear();
            mf.sharedMesh = editable.SourceMesh;

            if (target.TryGetComponent<MeshCollider>(out MeshCollider mc))
            {
                Undo.RecordObject(mc, "Restore RRS Original MeshCollider");
                mc.sharedMesh = editable.SourceMesh;
            }

            EditorUtility.SetDirty(target);
            message = $"Restored original RRS mesh on '{target.name}'.";
            return true;
#else
            message = "MeshCraft package is not installed.";
            return false;
#endif
        }

        /// <summary>
        /// Moves any child objects under <paramref name="generatedContainer"/> that have been
        /// customized with MeshCraft modifiers or modified meshes into <c>_RRS_MeshCraft_Customized</c>
        /// before RRS regeneration destroys the old generated container.
        /// </summary>
        public static int PreserveCustomizedMeshCraftObjects(Transform generatedContainer, RRSRoomRoot roomRoot)
        {
#if RRS_HAS_MESHCRAFT
            if (generatedContainer == null || roomRoot == null) return 0;

            var toPreserve = new System.Collections.Generic.List<Transform>();
            MeshCraftEditableMesh[] editables = generatedContainer.GetComponentsInChildren<MeshCraftEditableMesh>(true);
            for (int i = 0; i < editables.Length; i++)
            {
                MeshCraftEditableMesh em = editables[i];
                if (em == null) continue;
                MeshFilter mf = em.GetComponent<MeshFilter>();
                bool hasModifiers = em.Modifiers != null && em.Modifiers.Count > 0;
                bool meshChanged = mf != null && em.SourceMesh != null && mf.sharedMesh != em.SourceMesh;
                if (hasModifiers || meshChanged)
                {
                    toPreserve.Add(em.transform);
                }
            }

            if (toPreserve.Count == 0) return 0;

            Transform safeContainer = roomRoot.transform.Find(CustomizedMeshCraftContainerName);
            if (safeContainer == null)
            {
                var go = new GameObject(CustomizedMeshCraftContainerName);
                go.transform.SetParent(roomRoot.transform, false);
                Undo.RegisterCreatedObjectUndo(go, "Create MeshCraft Customized Container");
                safeContainer = go.transform;
            }

            for (int i = 0; i < toPreserve.Count; i++)
            {
                Undo.SetTransformParent(toPreserve[i], safeContainer, true, "Preserve MeshCraft-Edited Object");
            }

            Debug.LogWarning($"[RRS] Preserved {toPreserve.Count} MeshCraft-edited object(s) under '{CustomizedMeshCraftContainerName}' during regeneration.");
            return toPreserve.Count;
#else
            return 0;
#endif
        }

#if RRS_HAS_MESHCRAFT
        public static FurnitureActionResult CreateAndPlaceShape(
            RRSRoomRoot roomRoot,
            MeshCraftShapeType shapeType,
            float width,
            float height,
            float depth,
            RRSFurniturePlacementSettings settings = null,
            bool selectInEditor = true)
        {
            if (roomRoot == null || roomRoot.RoomDefinition == null)
            {
                return new FurnitureActionResult(false, null, "Create or select a room root in the active scene first.");
            }

            MeshCraftShapeParameters parameters = MeshCraftShapeParameters.Create(shapeType);
            parameters.Width = width;
            parameters.Height = height;
            parameters.Depth = depth;

            if (!MeshCraftMeshGenerator.TryGenerate(parameters, out Mesh mesh, out string genError) || mesh == null)
            {
                if (mesh != null) Object.DestroyImmediate(mesh);
                return new FurnitureActionResult(false, null, genError ?? "MeshCraft failed to generate mesh.");
            }

            Vector3 localPos = settings != null
                ? RRSFurniturePlacementUtility.SnapLocalPosition(Vector3.zero, settings.EnableGridSnap, settings.GridSize)
                : Vector3.zero;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Add MeshCraft {shapeType} to Room");

            Transform container = RRSFurniturePlacementUtility.EnsurePlacedFurnitureContainer(roomRoot, registerUndo: true);
            var go = new GameObject($"MeshCraft_{shapeType}");
            go.transform.SetParent(container, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = RRSFallbackMaterials.GetFloorFallbackMaterial();

            var shape = go.AddComponent<MeshCraftShape>();
            shape.SetParameters(parameters);
            shape.SetUVSettings(MeshCraftUVGenerator.DefaultForShape(shapeType), 1f);

            var boxCollider = go.AddComponent<BoxCollider>();
            boxCollider.center = mesh.bounds.center;
            boxCollider.size = mesh.bounds.size;

            // Validate footprint bounds after mesh is attached.
            FurnitureFootprint footprint = RRSFurniturePlacementUtility.ComputePrefabLocalFootprint(go);
            if (!RRSFurniturePlacementUtility.IsFootprintWithinRoom(roomRoot.RoomDefinition, localPos, Quaternion.identity, footprint))
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(mesh);
                Undo.CollapseUndoOperations(undoGroup);
                return new FurnitureActionResult(
                    false,
                    null,
                    $"MeshCraft {shapeType} ({width:0.##}m x {depth:0.##}m) exceeds room footprint ({roomRoot.RoomDefinition.Width:0.##}m x {roomRoot.RoomDefinition.Length:0.##}m).");
            }

            Undo.RegisterCreatedObjectUndo(mesh, $"Create MeshCraft {shapeType} Mesh");
            Undo.RegisterCreatedObjectUndo(go, $"Add MeshCraft {shapeType} to Room");
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);

            if (selectInEditor)
            {
                Selection.activeGameObject = go;
                EditorGUIUtility.PingObject(go);
            }

            return new FurnitureActionResult(true, go, $"Added MeshCraft {shapeType} ({width:0.##}m x {height:0.##}m x {depth:0.##}m) to '{roomRoot.name}'.");
        }

        public static bool CanAdoptSelectedObject(RRSRoomRoot roomRoot, out GameObject candidate)
        {
            candidate = null;
            GameObject selected = Selection.activeGameObject;
            if (roomRoot == null || selected == null)
            {
                return false;
            }

            if (RRSFurniturePlacementUtility.IsPlacedFurnitureInRoom(selected, roomRoot))
            {
                return false;
            }

            bool isMeshCraft = selected.GetComponent<MeshCraftShape>() != null
                || selected.GetComponent<MeshCraftEditableMesh>() != null;
            if (!isMeshCraft)
            {
                return false;
            }

            candidate = selected;
            return true;
        }

        public static FurnitureActionResult AdoptSelectedIntoRoom(RRSRoomRoot roomRoot)
        {
            if (!CanAdoptSelectedObject(roomRoot, out GameObject candidate))
            {
                return new FurnitureActionResult(
                    false,
                    null,
                    "Select a scene GameObject with a MeshCraftShape or MeshCraftEditableMesh component outside this room's furniture container.");
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Adopt '{candidate.name}' into RRS Room");

            Transform container = RRSFurniturePlacementUtility.EnsurePlacedFurnitureContainer(roomRoot, registerUndo: true);
            Undo.SetTransformParent(candidate.transform, container, $"Adopt '{candidate.name}' into RRS Room");
            Undo.CollapseUndoOperations(undoGroup);

            EditorSceneManager.MarkSceneDirty(roomRoot.gameObject.scene);
            return new FurnitureActionResult(true, candidate, $"Adopted '{candidate.name}' into '{roomRoot.name}/{RRSRoomRoot.PlacedFurnitureName}'.");
        }
#endif
    }
}
