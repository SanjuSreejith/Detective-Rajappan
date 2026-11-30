using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    public sealed class RRSExportPreview
    {
        public int RoomCount { get; set; }
        public string ExpectedRootName { get; set; }
        public string ExpectedAssetPath { get; set; }
        public List<string> HierarchyLines { get; } = new List<string>();
        public ExportValidationReport ValidationReport { get; set; }
    }

    public readonly struct RRSExportResult
    {
        public bool Success { get; }
        public string Message { get; }
        public GameObject ExportedSceneRoot { get; }
        public GameObject ExportedPrefabAsset { get; }
        public string AssetPath { get; }
        public ExportValidationReport ValidationReport { get; }

        public RRSExportResult(
            bool success,
            string message,
            GameObject exportedSceneRoot,
            GameObject exportedPrefabAsset,
            string assetPath,
            ExportValidationReport validationReport)
        {
            Success = success;
            Message = message;
            ExportedSceneRoot = exportedSceneRoot;
            ExportedPrefabAsset = exportedPrefabAsset;
            AssetPath = assetPath;
            ValidationReport = validationReport;
        }
    }

    /// <summary>
    /// Non-destructive Phase 8B export utility for preparing rooms and houses for gameplay integration
    /// via SceneHierarchy, PrefabAsset, or DuplicateCopy modes.
    /// </summary>
    public static class RRSExportUtility
    {
        public static List<RRSRoomRoot> ResolveTargetRooms(
            RRSExportConfig config,
            RoomDefinition activeRoom,
            Scene targetScene)
        {
            var results = new List<RRSRoomRoot>();
            if (config == null || !targetScene.IsValid() || !targetScene.isLoaded)
            {
                return results;
            }

            switch (config.TargetScope)
            {
                case RRSExportTargetScope.ActiveRoom:
                    RRSRoomRoot activeRoot = RoomRootManager.FindRoomRoot(activeRoom, targetScene);
                    if (activeRoot != null)
                    {
                        results.Add(activeRoot);
                    }
                    break;

                case RRSExportTargetScope.SelectedRooms:
                    for (int i = 0; i < config.SelectedRooms.Count; i++)
                    {
                        RRSRoomRoot rr = config.SelectedRooms[i];
                        if (rr != null && !results.Contains(rr))
                        {
                            results.Add(rr);
                        }
                    }
                    break;

                case RRSExportTargetScope.ActiveHouse:
                    if (config.TargetHouse != null)
                    {
                        var allRoots = new List<RRSRoomRoot>();
                        RoomRootManager.FindAllRoomRootsInScene(targetScene, allRoots);
                        for (int i = 0; i < config.TargetHouse.Rooms.Count; i++)
                        {
                            RoomDefinition def = config.TargetHouse.Rooms[i];
                            if (def == null) continue;
                            for (int r = 0; r < allRoots.Count; r++)
                            {
                                if (allRoots[r] != null && allRoots[r].RoomDefinition == def && !results.Contains(allRoots[r]))
                                {
                                    results.Add(allRoots[r]);
                                    break;
                                }
                            }
                        }
                    }
                    break;
            }

            return results;
        }

        public static RRSExportPreview BuildPreview(
            RRSExportConfig config,
            IReadOnlyList<RRSRoomRoot> resolvedRooms)
        {
            var preview = new RRSExportPreview
            {
                RoomCount = resolvedRooms != null ? resolvedRooms.Count : 0,
                ExpectedRootName = BuildExportRootName(config),
                ExpectedAssetPath = config != null && config.ExportMode == RRSExportMode.PrefabAsset
                    ? RRSExportValidator.BuildExpectedPrefabPath(config)
                    : "(Scene Hierarchy Only)",
                ValidationReport = RRSExportValidator.ValidateForExport(config, resolvedRooms)
            };

            if (config == null)
            {
                return preview;
            }

            preview.HierarchyLines.Add(preview.ExpectedRootName);
            if (resolvedRooms == null || resolvedRooms.Count == 0)
            {
                preview.HierarchyLines.Add("  (No rooms resolved)");
                return preview;
            }

            for (int i = 0; i < resolvedRooms.Count; i++)
            {
                RRSRoomRoot root = resolvedRooms[i];
                if (root == null) continue;

                string roomNodeName = BuildExportRoomName(root);
                preview.HierarchyLines.Add($"  |- {roomNodeName}");

                if (config.IncludeGeneratedContent)
                {
                    if (HasNonEmptyContainer(root, RRSRoomRoot.GeneratedStructureName))
                        preview.HierarchyLines.Add("  |    |- Structure");
                    if (HasNonEmptyContainer(root, RRSRoomRoot.GeneratedDetailsName))
                        preview.HierarchyLines.Add("  |    |- ArchitecturalDetails");
                }

                if (config.IncludeFurnitureAndDecorations)
                {
                    if (HasNonEmptyContainer(root, RRSRoomRoot.PlacedFurnitureName))
                        preview.HierarchyLines.Add("  |    |- Furniture");
                }

                if (config.IncludeManualContent)
                {
                    if (config.IncludeFurnitureAndDecorations && HasNonEmptyContainer(root, RRSRoomRoot.ManualFurnitureName))
                        preview.HierarchyLines.Add("  |    |- ManualFurniture");
                    if (config.IncludeFurnitureAndDecorations && HasNonEmptyContainer(root, RRSRoomRoot.ManualPropsName))
                        preview.HierarchyLines.Add("  |    |- ManualProps");
                    if (HasNonEmptyContainer(root, RRSRoomRoot.ManualCluesName))
                        preview.HierarchyLines.Add("  |    |- ManualClues");
                }

                if (config.IncludeLighting)
                {
                    if (HasNonEmptyContainer(root, RRSRoomRoot.GeneratedLightingName))
                        preview.HierarchyLines.Add("  |    |- Lighting");
                    if (config.IncludeManualContent && HasNonEmptyContainer(root, RRSRoomRoot.ManualLightingName))
                        preview.HierarchyLines.Add("  |    |- ManualLighting");
                }
            }

            return preview;
        }

        public static RRSExportResult ExecuteExport(
            RRSExportConfig config,
            IReadOnlyList<RRSRoomRoot> resolvedRooms)
        {
            ExportValidationReport report = RRSExportValidator.ValidateForExport(config, resolvedRooms);
            if (!report.CanProceed)
            {
                return new RRSExportResult(
                    false,
                    $"Export blocked by {report.ErrorCount} validation error(s). Review the validation report before exporting.",
                    null,
                    null,
                    string.Empty,
                    report);
            }

            Scene targetScene = resolvedRooms[0].gameObject.scene;
            string rootName = BuildExportRootName(config);
            var exportRoot = new GameObject(rootName);

            if (config.ExportMode != RRSExportMode.PrefabAsset && targetScene.IsValid() && targetScene.isLoaded)
            {
                SceneManager.MoveGameObjectToScene(exportRoot, targetScene);
            }

            for (int i = 0; i < resolvedRooms.Count; i++)
            {
                RRSRoomRoot sourceRoot = resolvedRooms[i];
                if (sourceRoot == null) continue;

                BuildExportedRoomHierarchy(sourceRoot, exportRoot.transform, config);
            }

            if (config.ExportMode == RRSExportMode.PrefabAsset)
            {
                string folder = string.IsNullOrWhiteSpace(config.DestinationFolder)
                    ? RRSExportConfig.DefaultExportFolder
                    : config.DestinationFolder.TrimEnd('/', '\\');
                EnsureFolderExists(folder);

                string desiredPath = RRSExportValidator.BuildExpectedPrefabPath(config);
                string uniquePath = AssetDatabase.GenerateUniqueAssetPath(desiredPath);
                GameObject prefabAsset = PrefabUtility.SaveAsPrefabAsset(exportRoot, uniquePath, out bool saved);

                // Clean up temporary staging hierarchy so source scene remains completely untouched.
                UnityEngine.Object.DestroyImmediate(exportRoot);

                if (!saved || prefabAsset == null)
                {
                    return new RRSExportResult(
                        false,
                        $"Failed to save prefab export at '{uniquePath}'.",
                        null,
                        null,
                        string.Empty,
                        report);
                }

                AssetDatabase.SaveAssets();
                Selection.activeObject = prefabAsset;
                EditorGUIUtility.PingObject(prefabAsset);

                return new RRSExportResult(
                    true,
                    $"Exported {resolvedRooms.Count} room(s) as prefab '{uniquePath}'.",
                    null,
                    prefabAsset,
                    uniquePath,
                    report);
            }

            Undo.RegisterCreatedObjectUndo(exportRoot, $"Export RRS ({config.ExportMode})");
            if (targetScene.IsValid() && targetScene.isLoaded)
            {
                EditorSceneManager.MarkSceneDirty(targetScene);
            }

            Selection.activeGameObject = exportRoot;
            EditorGUIUtility.PingObject(exportRoot);

            return new RRSExportResult(
                true,
                $"Exported {resolvedRooms.Count} room(s) to scene hierarchy '{exportRoot.name}'.",
                exportRoot,
                null,
                string.Empty,
                report);
        }

        private static void BuildExportedRoomHierarchy(
            RRSRoomRoot sourceRoot,
            Transform exportParent,
            RRSExportConfig config)
        {
            var roomNode = new GameObject(BuildExportRoomName(sourceRoot));
            roomNode.transform.SetParent(exportParent, false);
            roomNode.transform.position = sourceRoot.transform.position;
            roomNode.transform.rotation = sourceRoot.transform.rotation;
            roomNode.transform.localScale = sourceRoot.transform.localScale;

            Transform genStructureOut = null;
            Transform manFurnOut = null;
            Transform manPropsOut = null;
            Transform manCluesOut = null;
            Transform manLightOut = null;
            Transform placedFurnOut = null;

            if (config.IncludeGeneratedContent)
            {
                genStructureOut = CopyContainer(sourceRoot.transform.Find(RRSRoomRoot.GeneratedStructureName), roomNode.transform, "Structure", config.SimplifyHierarchy);
                CopyContainer(sourceRoot.transform.Find(RRSRoomRoot.GeneratedDetailsName), roomNode.transform, "ArchitecturalDetails", config.SimplifyHierarchy);
            }

            if (config.IncludeFurnitureAndDecorations)
            {
                placedFurnOut = CopyContainer(sourceRoot.transform.Find(RRSRoomRoot.PlacedFurnitureName), roomNode.transform, "Furniture", config.SimplifyHierarchy);
            }

            if (config.IncludeManualContent)
            {
                if (config.IncludeFurnitureAndDecorations)
                {
                    manFurnOut = CopyContainer(sourceRoot.transform.Find(RRSRoomRoot.ManualFurnitureName), roomNode.transform, "ManualFurniture", config.SimplifyHierarchy);
                    manPropsOut = CopyContainer(sourceRoot.transform.Find(RRSRoomRoot.ManualPropsName), roomNode.transform, "ManualProps", config.SimplifyHierarchy);
                }

                manCluesOut = CopyContainer(sourceRoot.transform.Find(RRSRoomRoot.ManualCluesName), roomNode.transform, "ManualClues", config.SimplifyHierarchy);
            }

            if (config.IncludeLighting)
            {
                CopyContainer(sourceRoot.transform.Find(RRSRoomRoot.GeneratedLightingName), roomNode.transform, "Lighting", config.SimplifyHierarchy);
                if (config.IncludeManualContent)
                {
                    manLightOut = CopyContainer(sourceRoot.transform.Find(RRSRoomRoot.ManualLightingName), roomNode.transform, "ManualLighting", config.SimplifyHierarchy);
                }
            }

            if (config.PreserveRoomRoots)
            {
                RRSRoomRoot exportedRoot = roomNode.AddComponent<RRSRoomRoot>();
                exportedRoot.Initialize(
                    sourceRoot.RoomDefinition,
                    genStructureOut,
                    manFurnOut,
                    manPropsOut,
                    manCluesOut,
                    manLightOut);
                exportedRoot.SetPlacedFurnitureRoot(placedFurnOut);
            }
        }

        private static Transform CopyContainer(
            Transform sourceContainer,
            Transform targetParent,
            string categoryName,
            bool simplifyHierarchy)
        {
            if (sourceContainer == null || sourceContainer.childCount == 0)
            {
                return null;
            }

            Transform containerTarget = targetParent;
            GameObject createdCategory = null;
            if (!simplifyHierarchy)
            {
                createdCategory = new GameObject(categoryName);
                createdCategory.transform.SetParent(targetParent, false);
                containerTarget = createdCategory.transform;
            }

            int copiedCount = 0;
            for (int i = 0; i < sourceContainer.childCount; i++)
            {
                Transform child = sourceContainer.GetChild(i);
                if (child == null || IsTemporaryPreviewObject(child.gameObject))
                {
                    continue;
                }

                ClonePreservingPrefab(child.gameObject, containerTarget);
                copiedCount++;
            }

            if (createdCategory != null && copiedCount == 0)
            {
                UnityEngine.Object.DestroyImmediate(createdCategory);
                return null;
            }

            return createdCategory != null ? createdCategory.transform : null;
        }

        private static void ClonePreservingPrefab(GameObject source, Transform parent)
        {
            GameObject clone = null;
            GameObject prefabAsset = PrefabUtility.GetCorrespondingObjectFromSource(source);
            if (prefabAsset != null && PrefabUtility.IsAnyPrefabInstanceRoot(source))
            {
                clone = PrefabUtility.InstantiatePrefab(prefabAsset, parent) as GameObject;
                if (clone != null)
                {
                    clone.name = source.name;
                    clone.transform.localPosition = source.transform.localPosition;
                    clone.transform.localRotation = source.transform.localRotation;
                    clone.transform.localScale = source.transform.localScale;
                    return;
                }
            }

            clone = UnityEngine.Object.Instantiate(source, parent, false);
            clone.name = source.name;
            clone.transform.localPosition = source.transform.localPosition;
            clone.transform.localRotation = source.transform.localRotation;
            clone.transform.localScale = source.transform.localScale;
        }

        private static bool IsTemporaryPreviewObject(GameObject go)
        {
            if (go == null) return true;
            if ((go.hideFlags & HideFlags.DontSave) != 0) return true;
            return go.name.IndexOf("_RRS_Preview", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool HasNonEmptyContainer(RRSRoomRoot root, string containerName)
        {
            Transform t = root.transform.Find(containerName);
            return t != null && t.childCount > 0;
        }

        public static string BuildExportRootName(RRSExportConfig config)
        {
            string baseName = config != null && !string.IsNullOrWhiteSpace(config.ExportName)
                ? config.ExportName.Trim()
                : "RRS_Export";

            if (config != null && config.ExportMode == RRSExportMode.DuplicateCopy &&
                !baseName.EndsWith("_ExportCopy", StringComparison.OrdinalIgnoreCase))
            {
                return $"{baseName}_ExportCopy";
            }

            if (!baseName.EndsWith("_Export", StringComparison.OrdinalIgnoreCase) &&
                !baseName.EndsWith("_ExportCopy", StringComparison.OrdinalIgnoreCase))
            {
                return $"{baseName}_Export";
            }

            return baseName;
        }

        private static string BuildExportRoomName(RRSRoomRoot root)
        {
            string raw = root.RoomDefinition != null && !string.IsNullOrWhiteSpace(root.RoomDefinition.RoomName)
                ? root.RoomDefinition.RoomName.Trim()
                : root.name;
            if (raw.StartsWith(RoomRootManager.RoomPrefix, StringComparison.Ordinal))
            {
                raw = raw.Substring(RoomRootManager.RoomPrefix.Length);
            }
            return $"Room_{raw}";
        }

        private static void EnsureFolderExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
