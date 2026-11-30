using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Collapsible UI section inside RRSFurniturePanel for Phase 7B Placement Modes
    /// (Wall, Ceiling, Surface, Floor, Free) and Decoration Grouping.
    /// </summary>
    public sealed class RRSDecorationView
    {
        private readonly Func<RRSRoomRoot> getRoomRoot;
        private readonly Func<GameObject> getSelectedPrefab;
        private readonly Action<FurnitureActionResult> onActionFeedback;

        private RRSDecorationPlacementMode placementMode = RRSDecorationPlacementMode.Floor;
        private RoomWallSide wallSide = RoomWallSide.North;
        private float wallHOffset;
        private float wallVOffset = 1.4f;
        private Vector3 localPos;
        private float yawDegrees;
        private GameObject surfaceTarget;
        private string groupName = "Desk Arrangement";

        private VisualElement modeControlsContainer;
        private TextField groupNameField;

        public RRSDecorationView(
            Func<RRSRoomRoot> getRoomRoot,
            Func<GameObject> getSelectedPrefab,
            Action<FurnitureActionResult> onActionFeedback)
        {
            this.getRoomRoot = getRoomRoot;
            this.getSelectedPrefab = getSelectedPrefab;
            this.onActionFeedback = onActionFeedback;
        }

        public VisualElement Build()
        {
            var foldout = new Foldout
            {
                text = "Interior Decoration & Grouping (Phase 7B)",
                value = false
            };
            foldout.style.marginTop = 6f;

            var card = RRSUIStyles.CreateSubCard();

            var modeField = new EnumField("Placement Mode", placementMode);
            modeField.RegisterValueChangedCallback(evt =>
            {
                placementMode = (RRSDecorationPlacementMode)evt.newValue;
                RebuildModeControls();
            });
            card.Add(modeField);

            modeControlsContainer = new VisualElement();
            card.Add(modeControlsContainer);

            var placeBtn = RRSUIStyles.CreatePrimaryButton("Place Selected Prefab (Mode)", () =>
            {
                RRSRoomRoot root = getRoomRoot?.Invoke();
                GameObject prefab = getSelectedPrefab?.Invoke();
                FurnitureActionResult res = RRSDecorationPlacementUtility.PlaceDecoration(
                    root,
                    prefab,
                    placementMode,
                    wallSide,
                    wallHOffset,
                    wallVOffset,
                    localPos,
                    yawDegrees,
                    Vector3.one,
                    surfaceTarget);
                onActionFeedback?.Invoke(res);
            });
            placeBtn.style.marginTop = 4f;
            placeBtn.style.marginBottom = 6f;
            card.Add(placeBtn);

            card.Add(RRSUIStyles.CreateSeparator());

            var grpHeader = new Label("Decoration Grouping");
            grpHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            grpHeader.style.fontSize = 11f;
            grpHeader.style.marginBottom = 4f;
            card.Add(grpHeader);

            groupNameField = new TextField("Group Name") { value = groupName };
            groupNameField.RegisterValueChangedCallback(evt => groupName = evt.newValue);
            card.Add(groupNameField);

            var presetRow = new VisualElement();
            presetRow.style.flexDirection = FlexDirection.Row;
            presetRow.style.flexWrap = Wrap.Wrap;
            presetRow.style.marginTop = 3f;
            presetRow.style.marginBottom = 4f;

            string[] presets = { "Bed Setup", "Living Arrangement", "Dining Arrangement", "Desk Arrangement" };
            for (int i = 0; i < presets.Length; i++)
            {
                string p = presets[i];
                var chip = RRSUIStyles.CreateSecondaryButton(p, () =>
                {
                    groupName = p;
                    groupNameField.SetValueWithoutNotify(p);
                });
                chip.style.height = 18f;
                chip.style.fontSize = 9f;
                chip.style.marginRight = 3f;
                chip.style.marginBottom = 2f;
                presetRow.Add(chip);
            }

            card.Add(presetRow);

            var groupRow = new VisualElement();
            groupRow.style.flexDirection = FlexDirection.Row;

            var groupBtn = RRSUIStyles.CreateSecondaryButton("Group Selected", () =>
            {
                RRSRoomRoot root = getRoomRoot?.Invoke();
                FurnitureActionResult res = RRSDecorationPlacementUtility.GroupSelectedDecorations(root, groupName);
                onActionFeedback?.Invoke(res);
            });
            groupBtn.style.flexGrow = 1f;
            groupBtn.style.marginRight = 4f;
            groupRow.Add(groupBtn);

            var ungroupBtn = RRSUIStyles.CreateSecondaryButton("Ungroup Selected", () =>
            {
                RRSRoomRoot root = getRoomRoot?.Invoke();
                FurnitureActionResult res = RRSDecorationPlacementUtility.UngroupSelectedDecorationGroup(root);
                onActionFeedback?.Invoke(res);
            });
            ungroupBtn.style.flexGrow = 1f;
            groupRow.Add(ungroupBtn);

            card.Add(groupRow);
            foldout.Add(card);

            RebuildModeControls();
            return foldout;
        }

        private void RebuildModeControls()
        {
            if (modeControlsContainer == null) return;
            modeControlsContainer.Clear();

            switch (placementMode)
            {
                case RRSDecorationPlacementMode.Wall:
                {
                    var wallField = new EnumField("Target Wall", wallSide);
                    wallField.RegisterValueChangedCallback(evt => wallSide = (RoomWallSide)evt.newValue);
                    modeControlsContainer.Add(wallField);

                    var hField = new FloatField("Horizontal Offset (m)") { value = wallHOffset };
                    hField.RegisterValueChangedCallback(evt => wallHOffset = evt.newValue);
                    modeControlsContainer.Add(hField);

                    var vField = new FloatField("Vertical Height (m)") { value = wallVOffset };
                    vField.RegisterValueChangedCallback(evt => wallVOffset = evt.newValue);
                    modeControlsContainer.Add(vField);
                    break;
                }

                case RRSDecorationPlacementMode.Surface:
                {
                    var surfRow = new VisualElement();
                    surfRow.style.flexDirection = FlexDirection.Row;

                    var surfField = new ObjectField("Target Surface")
                    {
                        objectType = typeof(GameObject),
                        allowSceneObjects = true,
                        value = surfaceTarget
                    };
                    surfField.style.flexGrow = 1f;
                    surfField.style.marginRight = 4f;
                    surfField.RegisterValueChangedCallback(evt => surfaceTarget = evt.newValue as GameObject);
                    surfRow.Add(surfField);

                    var useSelBtn = RRSUIStyles.CreateSecondaryButton("Use Selected", () =>
                    {
                        surfaceTarget = Selection.activeGameObject;
                        surfField.SetValueWithoutNotify(surfaceTarget);
                    });
                    useSelBtn.style.width = 86f;
                    surfRow.Add(useSelBtn);
                    modeControlsContainer.Add(surfRow);

                    var offField = new Vector3Field("Surface Local Offset") { value = localPos };
                    offField.RegisterValueChangedCallback(evt => localPos = evt.newValue);
                    modeControlsContainer.Add(offField);
                    break;
                }

                case RRSDecorationPlacementMode.Ceiling:
                case RRSDecorationPlacementMode.Floor:
                case RRSDecorationPlacementMode.Free:
                default:
                {
                    var posField = new Vector3Field("Local Position") { value = localPos };
                    posField.RegisterValueChangedCallback(evt => localPos = evt.newValue);
                    modeControlsContainer.Add(posField);

                    var yawField = new FloatField("Yaw (°)") { value = yawDegrees };
                    yawField.RegisterValueChangedCallback(evt => yawDegrees = evt.newValue);
                    modeControlsContainer.Add(yawField);
                    break;
                }
            }
        }
    }
}
