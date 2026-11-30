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
        /// Optionally attaches <c>MeshCraftShape</c> to a generated room object
        /// when <see cref="RoomDefinition.GenerateAsMeshCraftObjects"/> is enabled,
        /// making it directly editable in all MeshCraft tabs.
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

            var shape = target.GetComponent<MeshCraftShape>();
            if (shape == null)
            {
                shape = target.AddComponent<MeshCraftShape>();
            }

            Vector3 size = sourceMesh.bounds.size;
            MeshCraftShapeParameters parameters = MeshCraftShapeParameters.Create(MeshCraftShapeType.Cube);
            parameters.Width = Mathf.Max(0.01f, size.x);
            parameters.Height = Mathf.Max(0.01f, size.y);
            parameters.Depth = Mathf.Max(0.01f, size.z);
            shape.SetParameters(parameters);

            MeshCraftUVProjection projection = MeshCraftUVProjection.Box;
            if (surface == RRSMeshCraftSurface.Floor) projection = MeshCraftUVProjection.Floor;
            else if (surface == RRSMeshCraftSurface.Wall) projection = MeshCraftUVProjection.Wall;
            shape.SetUVSettings(projection, 1f);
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
