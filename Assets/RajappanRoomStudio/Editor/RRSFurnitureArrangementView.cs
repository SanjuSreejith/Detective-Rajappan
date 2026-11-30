using System;
using System.Collections.Generic;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Compact collapsible UI Toolkit view for Phase 4D Furniture Arrangement Tools
    /// (multi-selection alignment, distribution, spacing, rotation, and wall arrangement).
    /// </summary>
    public sealed class RRSFurnitureArrangementView
    {
        private readonly Func<RRSRoomRoot> getRoomRoot;
        private readonly Action<FurnitureActionResult> onActionCompleted;

        private Label selectionCountLabel;
        private Label selectionHintLabel;

        private Button alignLeftBtn;
        private Button alignRightBtn;
        private Button alignFrontBtn;
        private Button alignBackBtn;
        private Button alignCenterXBtn;
        private Button alignCenterZBtn;
        private Button alignRoomCenterBtn;

        private Button distributeXBtn;
        private Button distributeZBtn;
        private FloatField spacingField;
        private Button spaceXBtn;
        private Button spaceZBtn;

        private Button rotCCWBtn;
        private Button rotCWBtn;
        private Button rot0Btn;
        private Button rot90Btn;
        private Button rot180Btn;
        private Button rot270Btn;

        private EnumField targetWallField;
        private FloatField wallOffsetField;
        private Toggle orientInwardToggle;
        private Button placeWallBtn;
        private Button nearestWallBtn;

        public RRSFurnitureArrangementView(
            Func<RRSRoomRoot> getRoomRoot,
            Action<FurnitureActionResult> onActionCompleted)
        {
            this.getRoomRoot = getRoomRoot;
            this.onActionCompleted = onActionCompleted;
        }

        public VisualElement Build()
        {
            var foldout = new Foldout
            {
                text = "Furniture Arrangement Tools",
                value = false
            };
            foldout.style.marginTop = 6f;

            selectionCountLabel = new Label("Selected in Room: 0");
            selectionCountLabel.style.fontSize = 11f;
            selectionCountLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            selectionCountLabel.style.marginBottom = 2f;
            foldout.Add(selectionCountLabel);

            selectionHintLabel = new Label("Select 1+ objects in _RRS_Placed_Furniture (2+ to align/space, 3+ to distribute).");
            selectionHintLabel.style.fontSize = 10f;
            selectionHintLabel.style.color = new Color(0.65f, 0.67f, 0.70f, 1f);
            selectionHintLabel.style.marginBottom = 6f;
            foldout.Add(selectionHintLabel);

            foldout.Add(CreateSubHeader("Align"));
            var alignRow1 = CreateRow();
            alignLeftBtn = CreateCompactButton("Left", () => Run(r => RRSFurnitureArrangementUtility.AlignSelected(r, FurnitureAlignMode.Left)));
            alignRightBtn = CreateCompactButton("Right", () => Run(r => RRSFurnitureArrangementUtility.AlignSelected(r, FurnitureAlignMode.Right)));
            alignFrontBtn = CreateCompactButton("Front", () => Run(r => RRSFurnitureArrangementUtility.AlignSelected(r, FurnitureAlignMode.Front)));
            alignBackBtn = CreateCompactButton("Back", () => Run(r => RRSFurnitureArrangementUtility.AlignSelected(r, FurnitureAlignMode.Back)), last: true);
            alignRow1.Add(alignLeftBtn);
            alignRow1.Add(alignRightBtn);
            alignRow1.Add(alignFrontBtn);
            alignRow1.Add(alignBackBtn);
            foldout.Add(alignRow1);

            var alignRow2 = CreateRow();
            alignCenterXBtn = CreateCompactButton("Center X", () => Run(r => RRSFurnitureArrangementUtility.AlignSelected(r, FurnitureAlignMode.CenterX)));
            alignCenterZBtn = CreateCompactButton("Center Z", () => Run(r => RRSFurnitureArrangementUtility.AlignSelected(r, FurnitureAlignMode.CenterZ)));
            alignRoomCenterBtn = CreateCompactButton("Room Center", () => Run(r => RRSFurnitureArrangementUtility.AlignSelected(r, FurnitureAlignMode.RoomCenter)), last: true);
            alignRow2.Add(alignCenterXBtn);
            alignRow2.Add(alignCenterZBtn);
            alignRow2.Add(alignRoomCenterBtn);
            foldout.Add(alignRow2);

            foldout.Add(CreateSubHeader("Distribute & Spacing"));
            var distRow = CreateRow();
            distributeXBtn = CreateCompactButton("Distribute X", () => Run(r => RRSFurnitureArrangementUtility.DistributeSelected(r, alongX: true)));
            distributeZBtn = CreateCompactButton("Distribute Z", () => Run(r => RRSFurnitureArrangementUtility.DistributeSelected(r, alongX: false)), last: true);
            distRow.Add(distributeXBtn);
            distRow.Add(distributeZBtn);
            foldout.Add(distRow);

            var spaceRow = CreateRow();
            spacingField = new FloatField("Step (m)") { value = 1.0f };
            spacingField.labelElement.style.minWidth = 52f;
            spacingField.style.flexGrow = 1f;
            spacingField.style.marginRight = 4f;
            spaceXBtn = CreateCompactButton("Space X", () => Run(r => RRSFurnitureArrangementUtility.SpaceSelected(r, true, spacingField.value)));
            spaceZBtn = CreateCompactButton("Space Z", () => Run(r => RRSFurnitureArrangementUtility.SpaceSelected(r, false, spacingField.value)), last: true);
            spaceRow.Add(spacingField);
            spaceRow.Add(spaceXBtn);
            spaceRow.Add(spaceZBtn);
            foldout.Add(spaceRow);

            foldout.Add(CreateSubHeader("Rotation (Room-Local)"));
            var rotRow = CreateRow();
            rotCCWBtn = CreateCompactButton("-90°", () => Run(r => RRSFurnitureArrangementUtility.RotateSelectedRelative(r, -90f)));
            rotCWBtn = CreateCompactButton("+90°", () => Run(r => RRSFurnitureArrangementUtility.RotateSelectedRelative(r, 90f)));
            rot0Btn = CreateCompactButton("0°", () => Run(r => RRSFurnitureArrangementUtility.SetSelectedRoomYaw(r, 0f)));
            rot90Btn = CreateCompactButton("90°", () => Run(r => RRSFurnitureArrangementUtility.SetSelectedRoomYaw(r, 90f)));
            rot180Btn = CreateCompactButton("180°", () => Run(r => RRSFurnitureArrangementUtility.SetSelectedRoomYaw(r, 180f)));
            rot270Btn = CreateCompactButton("270°", () => Run(r => RRSFurnitureArrangementUtility.SetSelectedRoomYaw(r, 270f)), last: true);
            rotRow.Add(rotCCWBtn);
            rotRow.Add(rotCWBtn);
            rotRow.Add(rot0Btn);
            rotRow.Add(rot90Btn);
            rotRow.Add(rot180Btn);
            rotRow.Add(rot270Btn);
            foldout.Add(rotRow);

            foldout.Add(CreateSubHeader("Wall Arrangement"));
            var wallConfigRow = CreateRow();
            targetWallField = new EnumField(RoomWallSide.North);
            targetWallField.style.width = 92f;
            targetWallField.style.marginRight = 4f;

            wallOffsetField = new FloatField("Offset (m)") { value = 0.05f };
            wallOffsetField.labelElement.style.minWidth = 56f;
            wallOffsetField.style.flexGrow = 1f;
            wallOffsetField.style.marginRight = 4f;

            orientInwardToggle = new Toggle("Inward") { value = true };
            orientInwardToggle.labelElement.style.minWidth = 44f;

            wallConfigRow.Add(targetWallField);
            wallConfigRow.Add(wallOffsetField);
            wallConfigRow.Add(orientInwardToggle);
            foldout.Add(wallConfigRow);

            var wallBtnRow = CreateRow();
            placeWallBtn = CreateCompactButton("Place Near Wall", () =>
                Run(r => RRSFurnitureArrangementUtility.ArrangeSelectedAgainstWall(
                    r,
                    (RoomWallSide)targetWallField.value,
                    wallOffsetField.value,
                    orientInwardToggle.value)));
            nearestWallBtn = CreateCompactButton("Nearest Wall", () =>
                Run(r => RRSFurnitureArrangementUtility.ArrangeSelectedToNearestWall(
                    r,
                    wallOffsetField.value,
                    orientInwardToggle.value)), last: true);
            wallBtnRow.Add(placeWallBtn);
            wallBtnRow.Add(nearestWallBtn);
            foldout.Add(wallBtnRow);

            RefreshState();
            return foldout;
        }

        public void RefreshState()
        {
            if (selectionCountLabel == null)
            {
                return;
            }

            RRSRoomRoot roomRoot = getRoomRoot?.Invoke();
            List<GameObject> selected = RRSFurnitureArrangementUtility.GetSelectedFurnitureInRoom(roomRoot, out GameObject reference);
            int count = selected.Count;

            selectionCountLabel.text = count > 1 && reference != null
                ? $"Selected in Room: {count} (Ref: {reference.name})"
                : $"Selected in Room: {count}";

            bool hasOne = roomRoot != null && count >= 1;
            bool hasTwo = roomRoot != null && count >= 2;
            bool hasThree = roomRoot != null && count >= 3;

            alignLeftBtn?.SetEnabled(hasTwo);
            alignRightBtn?.SetEnabled(hasTwo);
            alignFrontBtn?.SetEnabled(hasTwo);
            alignBackBtn?.SetEnabled(hasTwo);
            alignCenterXBtn?.SetEnabled(hasTwo);
            alignCenterZBtn?.SetEnabled(hasTwo);
            alignRoomCenterBtn?.SetEnabled(hasOne);

            distributeXBtn?.SetEnabled(hasThree);
            distributeZBtn?.SetEnabled(hasThree);
            spaceXBtn?.SetEnabled(hasTwo);
            spaceZBtn?.SetEnabled(hasTwo);

            rotCCWBtn?.SetEnabled(hasOne);
            rotCWBtn?.SetEnabled(hasOne);
            rot0Btn?.SetEnabled(hasOne);
            rot90Btn?.SetEnabled(hasOne);
            rot180Btn?.SetEnabled(hasOne);
            rot270Btn?.SetEnabled(hasOne);

            placeWallBtn?.SetEnabled(hasOne);
            nearestWallBtn?.SetEnabled(hasOne);
        }

        private void Run(Func<RRSRoomRoot, FurnitureActionResult> action)
        {
            RRSRoomRoot roomRoot = getRoomRoot?.Invoke();
            FurnitureActionResult result = action(roomRoot);
            onActionCompleted?.Invoke(result);
            RefreshState();
        }

        private static Label CreateSubHeader(string text)
        {
            var label = new Label(text);
            label.style.fontSize = 10.5f;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.color = new Color(0.82f, 0.84f, 0.88f, 1f);
            label.style.marginTop = 4f;
            label.style.marginBottom = 2f;
            return label;
        }

        private static VisualElement CreateRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 3f;
            return row;
        }

        private static Button CreateCompactButton(string text, Action onClick, bool last = false)
        {
            var btn = new Button(onClick) { text = text };
            btn.style.flexGrow = 1f;
            btn.style.height = 20f;
            if (!last) btn.style.marginRight = 3f;
            return btn;
        }
    }
}
