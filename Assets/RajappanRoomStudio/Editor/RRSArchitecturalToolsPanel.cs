using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Phase 10F: Optional Architectural Tools panel hosting Mesh Cutting, Opening Placement,
    /// Mesh Merge, UV Tools, Mesh Optimization, and Performance Analysis.
    /// </summary>
    public sealed class RRSArchitecturalToolsPanel
    {
        private readonly Func<RoomDefinition> getActiveRoom;
        private readonly RRSSceneViewMeshCutOverlay cutOverlay;

        private readonly RRSMeshCutSpec cutSpec = new RRSMeshCutSpec();
        private readonly RRSUVTransformConfig uvConfig = new RRSUVTransformConfig();

        private MeshFilter targetMeshFilter;
        private RRSConstructionAnalysisReport baselineReport;

        // UI Fields - Section 1: Mesh Cutting
        private ObjectField cutTargetField;
        private Label cutSupportLabel;
        private EnumField cutKindField;
        private EnumField cutAxisField;
        private FloatField cutWidthField;
        private FloatField cutHeightField;
        private FloatField cutOffsetXField;
        private FloatField cutOffsetYField;
        private FloatField cutDepthField;
        private Toggle cutPreviewToggle;
        private Button cutExecuteBtn;
        private Button cutRestoreBtn;

        // Section 2: Opening Placement
        private ObjectField openingPrefabField;
        private Button placeOpeningPrefabBtn;

        // Section 3: Mesh Merge
        private TextField mergeNameField;
        private Toggle mergeDeactivateToggle;
        private Label mergePreviewLabel;
        private Button mergeExecuteBtn;

        // Section 4: UV Tools
        private EnumField uvModeField;
        private Vector2Field uvScaleField;
        private Vector2Field uvOffsetField;
        private FloatField uvRotField;
        private FloatField uvDensityField;
        private VisualElement uvDiagContainer;

        // Section 5 & 6: Optimization & Analysis
        private EnumField optCategoryField;
        private Label analysisLabel;
        private VisualElement auditContainer;
        private HelpBox feedbackBox;

        public RRSArchitecturalToolsPanel(Func<RoomDefinition> getActiveRoom, RRSSceneViewMeshCutOverlay cutOverlay)
        {
            this.getActiveRoom = getActiveRoom;
            this.cutOverlay = cutOverlay;
        }

        public VisualElement Build(VisualElement panel)
        {
            BuildMeshCuttingSection(panel);
            BuildOpeningPlacementSection(panel);
            BuildMeshMergeSection(panel);
            BuildUVToolsSection(panel);
            BuildOptimizationSection(panel);
            BuildPerformanceAnalysisSection(panel);

            feedbackBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            feedbackBox.style.marginTop = 4f;
            feedbackBox.style.display = DisplayStyle.None;
            panel.Add(feedbackBox);

            RefreshFromSelection();
            return panel;
        }

        public void RefreshFromSelection()
        {
            if (cutTargetField == null) return;

            if (Selection.activeGameObject != null &&
                Selection.activeGameObject.TryGetComponent<MeshFilter>(out MeshFilter selMf))
            {
                targetMeshFilter = selMf;
                cutTargetField.SetValueWithoutNotify(selMf);
            }

            UpdateCutControlsState();
            cutOverlay?.SetTarget(targetMeshFilter, cutSpec);
            RefreshMergePreview();
        }

        private void BuildMeshCuttingSection(VisualElement parent)
        {
            var card = RRSUIStyles.CreateCard(
                "1. Architectural Mesh Cutting",
                "Non-destructively cut real rectangular door/window openings into supported wall meshes.");

            var targetRow = new VisualElement();
            targetRow.style.flexDirection = FlexDirection.Row;
            targetRow.style.alignItems = Align.Center;

            cutTargetField = new ObjectField("Target MeshFilter")
            {
                objectType = typeof(MeshFilter),
                allowSceneObjects = true,
                value = targetMeshFilter
            };
            cutTargetField.style.flexGrow = 1f;
            cutTargetField.style.marginRight = 4f;
            cutTargetField.RegisterValueChangedCallback(evt =>
            {
                targetMeshFilter = evt.newValue as MeshFilter;
                UpdateCutControlsState();
                cutOverlay?.SetTarget(targetMeshFilter, cutSpec);
            });
            targetRow.Add(cutTargetField);

            var useSelBtn = RRSUIStyles.CreateSecondaryButton("Use Selection", () =>
            {
                if (Selection.activeGameObject != null && Selection.activeGameObject.TryGetComponent<MeshFilter>(out MeshFilter mf))
                {
                    targetMeshFilter = mf;
                    cutTargetField.SetValueWithoutNotify(mf);
                    UpdateCutControlsState();
                    cutOverlay?.SetTarget(targetMeshFilter, cutSpec);
                }
            });
            useSelBtn.style.width = 96f;
            targetRow.Add(useSelBtn);
            card.Add(targetRow);

            cutSupportLabel = new Label("Select a wall MeshFilter.");
            cutSupportLabel.style.fontSize = 10f;
            cutSupportLabel.style.color = RRSUIStyles.MutedText;
            cutSupportLabel.style.marginTop = 2f;
            cutSupportLabel.style.marginBottom = 4f;
            card.Add(cutSupportLabel);

            cutKindField = new EnumField("Opening Type", cutSpec.OpeningKind);
            cutKindField.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue == null) return;
                cutSpec.OpeningKind = (RRSMeshCutOpeningKind)evt.newValue;
                if (cutSpec.OpeningKind == RRSMeshCutOpeningKind.Door)
                {
                    cutSpec.Width = 1.0f;
                    cutSpec.Height = 2.1f;
                    cutSpec.VerticalOffset = 0f;
                }
                else if (cutSpec.OpeningKind == RRSMeshCutOpeningKind.Window)
                {
                    cutSpec.Width = 1.2f;
                    cutSpec.Height = 1.1f;
                    cutSpec.VerticalOffset = 0.9f;
                }
                SyncCutFieldsToUI();
                cutOverlay?.SetTarget(targetMeshFilter, cutSpec);
            });
            card.Add(cutKindField);

            cutAxisField = new EnumField("Cut Axis", cutSpec.AxisMode);
            cutAxisField.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue == null) return;
                cutSpec.AxisMode = (RRSMeshCutAxisMode)evt.newValue;
                cutOverlay?.SetTarget(targetMeshFilter, cutSpec);
            });
            card.Add(cutAxisField);

            cutWidthField = new FloatField("Width (m)") { value = cutSpec.Width };
            cutWidthField.RegisterValueChangedCallback(evt => { cutSpec.Width = Mathf.Max(0.1f, evt.newValue); cutOverlay?.SetTarget(targetMeshFilter, cutSpec); });
            card.Add(cutWidthField);

            cutHeightField = new FloatField("Height (m)") { value = cutSpec.Height };
            cutHeightField.RegisterValueChangedCallback(evt => { cutSpec.Height = Mathf.Max(0.1f, evt.newValue); cutOverlay?.SetTarget(targetMeshFilter, cutSpec); });
            card.Add(cutHeightField);

            cutOffsetXField = new FloatField("Horizontal Offset (m)") { value = cutSpec.HorizontalOffset };
            cutOffsetXField.RegisterValueChangedCallback(evt => { cutSpec.HorizontalOffset = evt.newValue; cutOverlay?.SetTarget(targetMeshFilter, cutSpec); });
            card.Add(cutOffsetXField);

            cutOffsetYField = new FloatField("Y / Sill Height (m)") { value = cutSpec.VerticalOffset };
            cutOffsetYField.RegisterValueChangedCallback(evt => { cutSpec.VerticalOffset = Mathf.Max(0f, evt.newValue); cutOverlay?.SetTarget(targetMeshFilter, cutSpec); });
            card.Add(cutOffsetYField);

            cutDepthField = new FloatField("Cut Depth (0 = Through)") { value = cutSpec.CutDepth };
            cutDepthField.RegisterValueChangedCallback(evt => { cutSpec.CutDepth = Mathf.Max(0f, evt.newValue); });
            card.Add(cutDepthField);

            cutPreviewToggle = new Toggle("Preview Cut Bounds in SceneView") { value = true };
            cutPreviewToggle.RegisterValueChangedCallback(evt =>
            {
                if (cutOverlay != null) cutOverlay.ShowPreview = evt.newValue;
            });
            card.Add(cutPreviewToggle);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.marginTop = 4f;

            cutExecuteBtn = RRSUIStyles.CreatePrimaryButton("Cut Opening", ExecuteCut);
            cutExecuteBtn.style.flexGrow = 1f;
            cutExecuteBtn.style.marginRight = 4f;
            btnRow.Add(cutExecuteBtn);

            cutRestoreBtn = RRSUIStyles.CreateSecondaryButton("Restore Original", RestoreCut);
            cutRestoreBtn.style.width = 115f;
            btnRow.Add(cutRestoreBtn);
            card.Add(btnRow);

            parent.Add(card);
        }

        private void BuildOpeningPlacementSection(VisualElement parent)
        {
            var card = RRSUIStyles.CreateCard(
                "2. Opening Prefab Placement",
                "Optionally instantiate a door/window prefab centered at the current cut opening.");

            openingPrefabField = new ObjectField("Opening Prefab")
            {
                objectType = typeof(GameObject),
                allowSceneObjects = false
            };
            card.Add(openingPrefabField);

            placeOpeningPrefabBtn = RRSUIStyles.CreateSecondaryButton("Place Prefab at Cut", PlacePrefabAtCut);
            placeOpeningPrefabBtn.style.marginTop = 4f;
            card.Add(placeOpeningPrefabBtn);

            parent.Add(card);
        }

        private void BuildMeshMergeSection(VisualElement parent)
        {
            var card = RRSUIStyles.CreateCard(
                "3. Optional Mesh Merge",
                "Combine selected architectural meshes while excluding manual containers, props, clues, and lights.");

            mergeNameField = new TextField("Merged Output Name") { value = "RRS_Merged_Walls" };
            card.Add(mergeNameField);

            mergeDeactivateToggle = new Toggle("Deactivate Source Objects After Merge") { value = false };
            card.Add(mergeDeactivateToggle);

            mergePreviewLabel = new Label("Select 2+ architectural meshes in Hierarchy.");
            mergePreviewLabel.style.fontSize = 10f;
            mergePreviewLabel.style.color = RRSUIStyles.MutedText;
            mergePreviewLabel.style.whiteSpace = WhiteSpace.Normal;
            mergePreviewLabel.style.marginTop = 3f;
            mergePreviewLabel.style.marginBottom = 4f;
            card.Add(mergePreviewLabel);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.Add(CreateFlexBtn("Preview Merge", RefreshMergePreview, 4f));
            mergeExecuteBtn = RRSUIStyles.CreatePrimaryButton("Merge Selected", ExecuteMerge);
            mergeExecuteBtn.style.flexGrow = 1f;
            row.Add(mergeExecuteBtn);
            card.Add(row);

            parent.Add(card);
        }

        private void BuildUVToolsSection(VisualElement parent)
        {
            var card = RRSUIStyles.CreateCard(
                "4. UV Toolkit & Diagnostics",
                "Adjust UV scale/offset/rotation, apply Continuous Wall UVs across segments, or diagnose UV issues.");

            uvModeField = new EnumField("UV Mode", RRSUVMode.ContinuousWallUV);
            card.Add(uvModeField);

            uvScaleField = new Vector2Field("UV Scale") { value = uvConfig.Scale };
            uvScaleField.RegisterValueChangedCallback(evt => uvConfig.Scale = evt.newValue);
            card.Add(uvScaleField);

            uvOffsetField = new Vector2Field("UV Offset") { value = uvConfig.Offset };
            uvOffsetField.RegisterValueChangedCallback(evt => uvConfig.Offset = evt.newValue);
            card.Add(uvOffsetField);

            uvRotField = new FloatField("UV Rotation (Deg)") { value = uvConfig.RotationDegrees };
            uvRotField.RegisterValueChangedCallback(evt => uvConfig.RotationDegrees = evt.newValue);
            card.Add(uvRotField);

            uvDensityField = new FloatField("Texture Density (u/m)") { value = uvConfig.TextureDensity };
            uvDensityField.RegisterValueChangedCallback(evt => uvConfig.TextureDensity = Mathf.Max(0.01f, evt.newValue));
            card.Add(uvDensityField);

            var row1 = new VisualElement();
            row1.style.flexDirection = FlexDirection.Row;
            row1.style.marginTop = 4f;
            row1.Add(CreateFlexBtn("Apply UV Transform", ApplyUVTransform, 4f));
            row1.Add(CreateFlexBtn("Continuous Wall UVs", ApplyContinuousRoomUVs, 0f));
            card.Add(row1);

            var row2 = new VisualElement();
            row2.style.flexDirection = FlexDirection.Row;
            row2.style.marginTop = 4f;
            row2.Add(CreateFlexBtn("Diagnose UVs", RunUVDiagnostics, 4f));
            row2.Add(CreateFlexBtn("Restore UVs", RestoreUVs, 0f));
            card.Add(row2);

            uvDiagContainer = new VisualElement();
            uvDiagContainer.style.marginTop = 4f;
            card.Add(uvDiagContainer);

            parent.Add(card);
        }

        private void BuildOptimizationSection(VisualElement parent)
        {
            var card = RRSUIStyles.CreateCard(
                "5. Selective Construction Optimization",
                "Generate an optimized copy by category without touching manual containers.");

            optCategoryField = new EnumField("Category", RRSOptimizeCategory.Walls);
            card.Add(optCategoryField);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 4f;
            row.Add(CreateFlexBtn("Generate Optimized Copy", GenerateOptimizedCopy, 4f));
            row.Add(CreateFlexBtn("Restore Original", RestoreOptimizedRoom, 0f));
            card.Add(row);

            parent.Add(card);
        }

        private void BuildPerformanceAnalysisSection(VisualElement parent)
        {
            var card = RRSUIStyles.CreateCard(
                "6. Construction Performance Analysis",
                "Measured room geometry metrics plus estimated batching/collider opportunities.");

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.marginBottom = 4f;
            btnRow.Add(CreateFlexBtn("Capture Baseline", () => RunAnalysis(captureBaseline: true), 4f));
            btnRow.Add(CreateFlexBtn("Analyze / Compare", () => RunAnalysis(captureBaseline: false), 0f));
            card.Add(btnRow);

            analysisLabel = new Label("Click Analyze to inspect the active room.");
            analysisLabel.style.fontSize = 10f;
            analysisLabel.style.color = RRSUIStyles.PrimaryText;
            analysisLabel.style.whiteSpace = WhiteSpace.Normal;
            card.Add(analysisLabel);

            auditContainer = new VisualElement();
            auditContainer.style.marginTop = 4f;
            card.Add(auditContainer);

            parent.Add(card);
        }

        public void SyncCutFieldsToUI()
        {
            cutWidthField?.SetValueWithoutNotify(cutSpec.Width);
            cutHeightField?.SetValueWithoutNotify(cutSpec.Height);
            cutOffsetXField?.SetValueWithoutNotify(cutSpec.HorizontalOffset);
            cutOffsetYField?.SetValueWithoutNotify(cutSpec.VerticalOffset);
        }

        private void UpdateCutControlsState()
        {
            bool supported = RRSMeshCuttingUtility.IsSupportedMeshFilter(targetMeshFilter, out string reason);
            if (cutSupportLabel != null)
            {
                cutSupportLabel.text = supported
                    ? $"Ready: '{targetMeshFilter.name}' ({targetMeshFilter.sharedMesh.vertexCount} verts)"
                    : reason;
                cutSupportLabel.style.color = supported ? RRSUIStyles.SuccessGreen : RRSUIStyles.WarningAmber;
            }
            cutExecuteBtn?.SetEnabled(supported);
            cutRestoreBtn?.SetEnabled(RRSMeshCuttingUtility.HasBackup(targetMeshFilter));
            placeOpeningPrefabBtn?.SetEnabled(targetMeshFilter != null);
        }

        private void ExecuteCut()
        {
            RRSMeshCutResult res = RRSMeshCuttingUtility.CutRectangularOpening(targetMeshFilter, cutSpec);
            ShowFeedback(res.Message, res.Success ? HelpBoxMessageType.Info : HelpBoxMessageType.Error);
            UpdateCutControlsState();
            cutOverlay?.SetTarget(targetMeshFilter, cutSpec);
        }

        private void RestoreCut()
        {
            if (RRSMeshCuttingUtility.RestoreOriginalMesh(targetMeshFilter))
            {
                ShowFeedback($"Restored original mesh on '{targetMeshFilter.name}'.", HelpBoxMessageType.Info);
            }
            else
            {
                ShowFeedback("No original mesh backup recorded for this object.", HelpBoxMessageType.Warning);
            }
            UpdateCutControlsState();
        }

        private void PlacePrefabAtCut()
        {
            if (targetMeshFilter == null || targetMeshFilter.sharedMesh == null) return;
            var prefab = openingPrefabField?.value as GameObject;
            if (prefab == null)
            {
                ShowFeedback("Assign an Opening Prefab first.", HelpBoxMessageType.Warning);
                return;
            }

            Bounds b = targetMeshFilter.sharedMesh.bounds;
            RRSMeshCuttingUtility.ResolveWallAxes(b, cutSpec.AxisMode, out Vector3 uAxis, out Vector3 vAxis, out Vector3 dAxis);
            float u = Vector3.Dot(b.center, uAxis) + cutSpec.HorizontalOffset;
            float v = Vector3.Dot(b.min, vAxis) + Mathf.Max(0f, cutSpec.VerticalOffset);
            float d = Vector3.Dot(b.center, dAxis);
            Vector3 worldPos = targetMeshFilter.transform.TransformPoint(uAxis * u + vAxis * v + dAxis * d);

            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, targetMeshFilter.transform.parent) as GameObject;
            if (instance != null)
            {
                instance.transform.position = worldPos;
                instance.transform.rotation = targetMeshFilter.transform.rotation;
                Undo.RegisterCreatedObjectUndo(instance, "Place Opening Prefab at Cut");
                Selection.activeGameObject = instance;
                ShowFeedback($"Placed '{prefab.name}' at cut opening.", HelpBoxMessageType.Info);
            }
        }

        private void RefreshMergePreview()
        {
            if (mergePreviewLabel == null) return;
            RRSMergePreview preview = RRSMeshMergeUtility.BuildMergePreview(Selection.gameObjects);
            mergePreviewLabel.text =
                $"Mergeable: {preview.ValidObjectCount} (Excluded: {preview.ExcludedObjectCount}) | " +
                $"{preview.TotalVertices} verts, {preview.TotalTriangles} tris, {preview.UniqueMaterialCount} mat(s), {preview.OutputChunkCount} chunk(s)";
            mergeExecuteBtn?.SetEnabled(preview.ValidObjectCount >= 2);
        }

        private void ExecuteMerge()
        {
            string outName = mergeNameField != null ? mergeNameField.value : "RRS_Merged_Walls";
            bool deact = mergeDeactivateToggle != null && mergeDeactivateToggle.value;
            RRSMergeResult res = RRSMeshMergeUtility.MergeMeshes(Selection.gameObjects, outName, null, deact);
            ShowFeedback(res.Message, res.Success ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning);
            RefreshMergePreview();
        }

        private void ApplyUVTransform()
        {
            if (RRSUVToolkitUtility.ApplyUVTransform(targetMeshFilter, uvConfig))
            {
                ShowFeedback($"Applied UV transform to '{targetMeshFilter.name}'.", HelpBoxMessageType.Info);
            }
            else
            {
                ShowFeedback("Select a readable, non-manual MeshFilter first.", HelpBoxMessageType.Warning);
            }
        }

        private void ApplyContinuousRoomUVs()
        {
            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(getActiveRoom?.Invoke());
            if (roomRoot == null)
            {
                ShowFeedback("No active RRSRoomRoot found in scene.", HelpBoxMessageType.Warning);
                return;
            }

            Transform walls = roomRoot.transform.Find(RRSRoomRoot.GeneratedStructureName + "/" + RoomWallGenerator.GeneratedWallsContainerName);
            if (walls == null)
            {
                ShowFeedback("No generated walls found on active room.", HelpBoxMessageType.Warning);
                return;
            }

            MeshFilter[] mfs = walls.GetComponentsInChildren<MeshFilter>(false);
            int count = RRSUVToolkitUtility.ApplyContinuousWallUVs(mfs, roomRoot.transform, uvConfig.TextureDensity);
            ShowFeedback($"Applied Continuous Wall UVs to {count} wall segment(s).", HelpBoxMessageType.Info);
        }

        private void RunUVDiagnostics()
        {
            if (uvDiagContainer == null) return;
            uvDiagContainer.Clear();

            var targets = new List<MeshFilter>();
            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(getActiveRoom?.Invoke());
            if (roomRoot != null)
            {
                Transform gen = roomRoot.transform.Find(RRSRoomRoot.GeneratedStructureName);
                if (gen != null) targets.AddRange(gen.GetComponentsInChildren<MeshFilter>(false));
            }
            else if (targetMeshFilter != null)
            {
                targets.Add(targetMeshFilter);
            }

            RRSUVDiagnosticReport diag = RRSUVToolkitUtility.DiagnoseUVs(targets);
            if (diag.Issues.Count == 0)
            {
                uvDiagContainer.Add(new HelpBox($"Inspected {diag.InspectedMeshCount} mesh(es): no UV issues detected.", HelpBoxMessageType.Info));
                return;
            }

            for (int i = 0; i < diag.Issues.Count; i++)
            {
                uvDiagContainer.Add(new HelpBox(diag.Issues[i].Message, HelpBoxMessageType.Warning));
            }
        }

        private void RestoreUVs()
        {
            if (RRSUVToolkitUtility.RestoreOriginalUVs(targetMeshFilter))
            {
                ShowFeedback($"Restored original UVs on '{targetMeshFilter.name}'.", HelpBoxMessageType.Info);
            }
            else
            {
                ShowFeedback("No UV backup recorded for the selected MeshFilter.", HelpBoxMessageType.Warning);
            }
        }

        private void GenerateOptimizedCopy()
        {
            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(getActiveRoom?.Invoke());
            var cat = optCategoryField != null && optCategoryField.value != null
                ? (RRSOptimizeCategory)optCategoryField.value
                : RRSOptimizeCategory.Walls;

            RRSOptimizationResult res = RRSMeshOptimizationUtility.GenerateOptimizedCopy(roomRoot, cat);
            ShowFeedback(res.Message, res.Success ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning);
        }

        private void RestoreOptimizedRoom()
        {
            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(getActiveRoom?.Invoke());
            if (roomRoot == null) return;
            RRSMeshOptimizationUtility.RestoreOriginalStructure(roomRoot);
            ShowFeedback("Restored original generated room structure.", HelpBoxMessageType.Info);
        }

        private void RunAnalysis(bool captureBaseline)
        {
            RRSRoomRoot roomRoot = RoomRootManager.FindRoomRoot(getActiveRoom?.Invoke());
            if (roomRoot == null)
            {
                ShowFeedback("No active RRSRoomRoot found in scene.", HelpBoxMessageType.Warning);
                return;
            }

            RRSConstructionAnalysisReport report = RRSMeshOptimizationUtility.AnalyzeRoomConstruction(roomRoot);
            if (captureBaseline || baselineReport == null)
            {
                baselineReport = report;
            }

            string deltaInfo = !captureBaseline && baselineReport != null && baselineReport != report
                ? $"\nDelta vs Baseline: {report.RendererCount - baselineReport.RendererCount:+#;-#;0} renderers, {report.TriangleCount - baselineReport.TriangleCount:+#;-#;0} tris"
                : string.Empty;

            analysisLabel.text =
                $"[Measured] Objects: {report.GameObjectCount} (Arch: {report.GeneratedArchitecturalObjectCount}) | " +
                $"Meshes: {report.MeshCount} | Renderers: {report.RendererCount}\n" +
                $"Materials: {report.MaterialAssignmentCount} slots ({report.UniqueMaterialCount} unique) | " +
                $"Colliders: {report.ColliderCount} | Verts: {report.VertexCount} | Tris: {report.TriangleCount}\n" +
                $"[Estimated] Combinable Draw Calls: ~{report.EstimatedCombinableDrawCalls} | " +
                $"Shareable Materials: ~{report.EstimatedShareableMaterialPairs} | Collider Candidates: {report.EstimatedColliderSimplificationCandidates}" +
                deltaInfo;

            auditContainer.Clear();
            for (int i = 0; i < report.MaterialAuditFindings.Count; i++)
            {
                auditContainer.Add(new HelpBox($"[Material Audit] {report.MaterialAuditFindings[i]}", HelpBoxMessageType.Info));
            }
            for (int i = 0; i < report.ColliderAuditFindings.Count; i++)
            {
                auditContainer.Add(new HelpBox($"[Collider Audit] {report.ColliderAuditFindings[i]}", HelpBoxMessageType.Warning));
            }
        }

        private void ShowFeedback(string msg, HelpBoxMessageType type)
        {
            if (feedbackBox == null) return;
            feedbackBox.text = msg;
            feedbackBox.messageType = type;
            feedbackBox.style.display = string.IsNullOrEmpty(msg) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static Button CreateFlexBtn(string text, Action onClick, float marginRight)
        {
            var b = RRSUIStyles.CreateSecondaryButton(text, onClick);
            b.style.flexGrow = 1f;
            b.style.marginRight = marginRight;
            return b;
        }
    }
}
