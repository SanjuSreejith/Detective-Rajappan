using System;
#if RRS_HAS_MESHCRAFT
using MeshCraft;
#endif
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Collapsible UI Toolkit section inside <see cref="RRSFurniturePanel"/> for adding
    /// MeshCraft procedural shapes directly into the active RRS room or adopting existing
    /// scene MeshCraft objects.
    /// </summary>
    public sealed class RRSMeshCraftSection
    {
        private readonly Func<RRSRoomRoot> getRoomRoot;
        private readonly RRSFurniturePlacementSettings settings;
        private readonly Action<FurnitureActionResult> onActionCompleted;

#if RRS_HAS_MESHCRAFT
        private EnumField shapeTypeField;
        private FloatField widthField;
        private FloatField heightField;
        private FloatField depthField;
        private Button addShapeButton;
        private Button adoptSelectedButton;
        private Button prepareWallButton;
        private Button restoreOriginalButton;
#endif
        private Button openMeshCraftButton;

        public RRSMeshCraftSection(
            Func<RRSRoomRoot> getRoomRoot,
            RRSFurniturePlacementSettings settings,
            Action<FurnitureActionResult> onActionCompleted)
        {
            this.getRoomRoot = getRoomRoot;
            this.settings = settings;
            this.onActionCompleted = onActionCompleted;
        }

        public VisualElement Build()
        {
            var foldout = new Foldout
            {
                text = "MeshCraft Procedural Shapes",
                value = false
            };
            foldout.style.marginTop = 6f;

#if RRS_HAS_MESHCRAFT
            shapeTypeField = new EnumField("Shape", MeshCraftShapeType.Cube);
            foldout.Add(shapeTypeField);

            var dimsRow = new VisualElement();
            dimsRow.style.flexDirection = FlexDirection.Row;
            dimsRow.style.marginTop = 3f;
            dimsRow.style.marginBottom = 4f;

            widthField = CreateCompactDimField("W", 1.0f);
            heightField = CreateCompactDimField("H", 1.0f);
            depthField = CreateCompactDimField("D", 1.0f, last: true);
            dimsRow.Add(widthField);
            dimsRow.Add(heightField);
            dimsRow.Add(depthField);
            foldout.Add(dimsRow);

            addShapeButton = new Button(HandleAddShape)
            {
                text = "Add MeshCraft Shape to Room"
            };
            addShapeButton.style.height = 24f;
            addShapeButton.style.marginBottom = 3f;
            foldout.Add(addShapeButton);

            adoptSelectedButton = new Button(HandleAdoptSelected)
            {
                text = "Adopt Selected MeshCraft Object"
            };
            adoptSelectedButton.style.height = 22f;
            adoptSelectedButton.style.marginBottom = 3f;
            foldout.Add(adoptSelectedButton);

            prepareWallButton = new Button(HandlePrepareForMeshCraft)
            {
                text = "Send Selected RRS Mesh to MeshCraft"
            };
            prepareWallButton.style.height = 22f;
            prepareWallButton.style.marginBottom = 3f;
            foldout.Add(prepareWallButton);

            restoreOriginalButton = new Button(HandleRestoreOriginal)
            {
                text = "Restore RRS Original Mesh"
            };
            restoreOriginalButton.style.height = 22f;
            restoreOriginalButton.style.marginBottom = 3f;
            foldout.Add(restoreOriginalButton);
#else
            var missingNote = new HelpBox(
                "MeshCraft package (com.meshcraft.procedural-modeling) is not installed.",
                HelpBoxMessageType.Info);
            foldout.Add(missingNote);
#endif

            openMeshCraftButton = new Button(RRSMeshCraftIntegration.OpenMeshCraftWindow)
            {
                text = "Open MeshCraft Window"
            };
            openMeshCraftButton.style.height = 22f;
            foldout.Add(openMeshCraftButton);

            RefreshState();
            return foldout;
        }

        public void RefreshState()
        {
#if RRS_HAS_MESHCRAFT
            RRSRoomRoot roomRoot = getRoomRoot?.Invoke();
            bool hasRoom = roomRoot != null;
            addShapeButton?.SetEnabled(hasRoom);
            bool canAdopt = hasRoom && RRSMeshCraftIntegration.CanAdoptSelectedObject(roomRoot, out _);
            adoptSelectedButton?.SetEnabled(canAdopt);
            bool canPrepare = RRSMeshCraftIntegration.CanPrepareForMeshCraft(UnityEditor.Selection.activeGameObject, out _);
            prepareWallButton?.SetEnabled(canPrepare);
            restoreOriginalButton?.SetEnabled(UnityEditor.Selection.activeGameObject != null);
#endif
        }

#if RRS_HAS_MESHCRAFT
        private void HandleAddShape()
        {
            RRSRoomRoot roomRoot = getRoomRoot?.Invoke();
            FurnitureActionResult result = RRSMeshCraftIntegration.CreateAndPlaceShape(
                roomRoot,
                (MeshCraftShapeType)shapeTypeField.value,
                widthField.value,
                heightField.value,
                depthField.value,
                settings,
                selectInEditor: true);
            onActionCompleted?.Invoke(result);
            RefreshState();
        }

        private void HandleAdoptSelected()
        {
            RRSRoomRoot roomRoot = getRoomRoot?.Invoke();
            FurnitureActionResult result = RRSMeshCraftIntegration.AdoptSelectedIntoRoom(roomRoot);
            onActionCompleted?.Invoke(result);
            RefreshState();
        }

        private void HandlePrepareForMeshCraft()
        {
            GameObject selected = UnityEditor.Selection.activeGameObject;
            bool ok = RRSMeshCraftIntegration.PrepareSelectedForMeshCraft(selected, out string msg);
            onActionCompleted?.Invoke(new FurnitureActionResult(ok, selected, msg));
            RefreshState();
        }

        private void HandleRestoreOriginal()
        {
            GameObject selected = UnityEditor.Selection.activeGameObject;
            bool ok = RRSMeshCraftIntegration.RestoreRRSOriginalMesh(selected, out string msg);
            onActionCompleted?.Invoke(new FurnitureActionResult(ok, selected, msg));
            RefreshState();
        }

        private static FloatField CreateCompactDimField(string label, float initialValue, bool last = false)
        {
            var field = new FloatField(label) { value = initialValue };
            field.labelElement.style.minWidth = 18f;
            field.style.flexGrow = 1f;
            if (!last) field.style.marginRight = 4f;
            return field;
        }
#endif
    }
}
