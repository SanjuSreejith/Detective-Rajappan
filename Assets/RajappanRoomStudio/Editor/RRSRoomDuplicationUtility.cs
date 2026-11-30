using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    public readonly struct DuplicateRoomResult
    {
        public bool Success { get; }
        public RRSRoomRoot DuplicatedRoot { get; }
        public RoomDefinition DuplicatedDefinition { get; }
        public string AssetPath { get; }
        public string Message { get; }

        public DuplicateRoomResult(
            bool success,
            RRSRoomRoot duplicatedRoot,
            RoomDefinition duplicatedDefinition,
            string assetPath,
            string message)
        {
            Success = success;
            DuplicatedRoot = duplicatedRoot;
            DuplicatedDefinition = duplicatedDefinition;
            AssetPath = assetPath;
            Message = message;
        }
    }

    /// <summary>
    /// Safe, non-destructive duplication workflow for RRSRoomRoot hierarchies and their RoomDefinition assets.
    /// </summary>
    public static class RRSRoomDuplicationUtility
    {
        public const string DefaultDataFolder = "Assets/RajappanRoomStudio/Data";

        public static Vector3 GetDefaultDuplicateOffset(RRSRoomRoot sourceRoot)
        {
            if (sourceRoot != null && sourceRoot.RoomDefinition != null)
            {
                float width = Mathf.Max(1f, sourceRoot.RoomDefinition.Width);
                return new Vector3(width + 2f, 0f, 0f);
            }

            return new Vector3(6f, 0f, 0f);
        }

        public static string BuildUniqueRoomName(string requestedName, RRSRoomRoot sourceRoot, Scene targetScene)
        {
            string baseName = requestedName;
            if (string.IsNullOrWhiteSpace(baseName))
            {
                string sourceName = sourceRoot != null && sourceRoot.RoomDefinition != null
                    ? sourceRoot.RoomDefinition.RoomName
                    : (sourceRoot != null ? StripRoomPrefix(sourceRoot.name) : "Room");
                baseName = string.IsNullOrWhiteSpace(sourceName) ? "Room Copy" : $"{sourceName.Trim()} Copy";
            }
            else
            {
                baseName = baseName.Trim();
            }

            if (!targetScene.IsValid() || !targetScene.isLoaded)
            {
                return baseName;
            }

            var existingRoots = new List<RRSRoomRoot>();
            RoomRootManager.FindAllRoomRootsInScene(targetScene, existingRoots);

            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < existingRoots.Count; i++)
            {
                RRSRoomRoot r = existingRoots[i];
                if (r == null) continue;
                usedNames.Add(StripRoomPrefix(r.name));
                if (r.RoomDefinition != null && !string.IsNullOrWhiteSpace(r.RoomDefinition.RoomName))
                {
                    usedNames.Add(r.RoomDefinition.RoomName.Trim());
                }
            }

            if (!usedNames.Contains(baseName))
            {
                return baseName;
            }

            int suffix = 2;
            while (usedNames.Contains($"{baseName} {suffix}"))
            {
                suffix++;
            }

            return $"{baseName} {suffix}";
        }

        public static RoomDefinition CloneRoomDefinition(RoomDefinition source, string newRoomName)
        {
            if (source == null)
            {
                return null;
            }

            RoomDefinition clone = UnityEngine.Object.Instantiate(source);
            clone.name = string.IsNullOrWhiteSpace(newRoomName) ? $"{source.RoomName} Copy" : newRoomName.Trim();
            clone.RoomId = Guid.NewGuid().ToString("N");
            clone.RoomName = clone.name;

            // Deep-copy openings with fresh OpeningIds so the clone is fully independent.
            var copiedOpenings = new List<RoomOpening>(source.Openings != null ? source.Openings.Count : 0);
            if (source.Openings != null)
            {
                for (int i = 0; i < source.Openings.Count; i++)
                {
                    RoomOpening srcOpening = source.Openings[i];
                    if (srcOpening == null) continue;

                    copiedOpenings.Add(new RoomOpening(
                        srcOpening.OpeningType,
                        srcOpening.Wall,
                        srcOpening.HorizontalOffset,
                        srcOpening.Width,
                        srcOpening.Height,
                        srcOpening.VerticalOffset)
                    {
                        Prefab = srcOpening.Prefab,
                        FlipFacing = srcOpening.FlipFacing,
                        Notes = srcOpening.Notes,
                        FrameConfig = srcOpening.FrameConfig.Clone(),
                        TrimConfig = srcOpening.TrimConfig.Clone(),
                        ThresholdConfig = srcOpening.ThresholdConfig.Clone()
                    });
                }
            }

            clone.Openings.Clear();
            clone.Openings.AddRange(copiedOpenings);
            return clone;
        }

        public static DuplicateRoomResult DuplicateRoom(
            RRSRoomRoot sourceRoot,
            string requestedRoomName = null,
            Vector3? worldOffset = null,
            bool persistDefinitionAsset = true,
            string targetAssetFolder = null,
            bool selectInEditor = true)
        {
            if (sourceRoot == null)
            {
                return new DuplicateRoomResult(false, null, null, null, "No source RRSRoomRoot selected to duplicate.");
            }

            Scene targetScene = sourceRoot.gameObject.scene;
            if (!targetScene.IsValid() || !targetScene.isLoaded)
            {
                return new DuplicateRoomResult(false, null, null, null, "Source room belongs to an invalid or unloaded scene.");
            }

            string uniqueRoomName = BuildUniqueRoomName(requestedRoomName, sourceRoot, targetScene);
            RoomDefinition clonedDefinition = null;
            string createdAssetPath = null;

            if (sourceRoot.RoomDefinition != null)
            {
                clonedDefinition = CloneRoomDefinition(sourceRoot.RoomDefinition, uniqueRoomName);

                if (persistDefinitionAsset)
                {
                    if (!TrySaveClonedDefinitionAsset(
                            sourceRoot.RoomDefinition,
                            clonedDefinition,
                            uniqueRoomName,
                            targetAssetFolder,
                            out createdAssetPath,
                            out string assetError))
                    {
                        UnityEngine.Object.DestroyImmediate(clonedDefinition);
                        return new DuplicateRoomResult(false, null, null, null, assetError);
                    }
                }
            }

            GameObject duplicateGo = UnityEngine.Object.Instantiate(sourceRoot.gameObject);
            if (duplicateGo.scene != targetScene)
            {
                SceneManager.MoveGameObjectToScene(duplicateGo, targetScene);
            }

            duplicateGo.name = clonedDefinition != null
                ? RoomRootManager.BuildRootName(clonedDefinition)
                : $"{RoomRootManager.RoomPrefix}{uniqueRoomName}";

            Vector3 appliedOffset = worldOffset ?? GetDefaultDuplicateOffset(sourceRoot);
            duplicateGo.transform.position = sourceRoot.transform.position + appliedOffset;
            duplicateGo.transform.rotation = sourceRoot.transform.rotation;

            RRSRoomRoot dupRoot = duplicateGo.GetComponent<RRSRoomRoot>();
            if (dupRoot == null)
            {
                dupRoot = duplicateGo.AddComponent<RRSRoomRoot>();
            }

            RebindDuplicateContainers(dupRoot, clonedDefinition);

            Undo.IncrementCurrentGroup();
            Undo.RegisterCreatedObjectUndo(duplicateGo, $"Duplicate RRS Room ({uniqueRoomName})");
            EditorSceneManager.MarkSceneDirty(targetScene);

            if (selectInEditor)
            {
                Selection.activeGameObject = duplicateGo;
                EditorGUIUtility.PingObject(duplicateGo);
            }

            string message = clonedDefinition != null
                ? $"Duplicated room '{uniqueRoomName}' with independent RoomDefinition{(string.IsNullOrEmpty(createdAssetPath) ? string.Empty : $" at '{createdAssetPath}'") }."
                : $"Duplicated room '{uniqueRoomName}' (warning: source room had no RoomDefinition assigned).";

            return new DuplicateRoomResult(true, dupRoot, clonedDefinition, createdAssetPath, message);
        }

        private static bool TrySaveClonedDefinitionAsset(
            RoomDefinition sourceDefinition,
            RoomDefinition clonedDefinition,
            string uniqueRoomName,
            string targetAssetFolder,
            out string assetPath,
            out string errorMessage)
        {
            assetPath = null;
            errorMessage = null;

            try
            {
                string folder = targetAssetFolder;
                if (string.IsNullOrWhiteSpace(folder))
                {
                    string sourcePath = AssetDatabase.GetAssetPath(sourceDefinition);
                    folder = !string.IsNullOrWhiteSpace(sourcePath)
                        ? Path.GetDirectoryName(sourcePath)?.Replace('\\', '/')
                        : DefaultDataFolder;
                }

                if (string.IsNullOrWhiteSpace(folder) || !folder.StartsWith("Assets", StringComparison.OrdinalIgnoreCase))
                {
                    folder = DefaultDataFolder;
                }

                EnsureFolderExists(folder);

                string safeFileName = SanitizeFileName(uniqueRoomName);
                string desiredPath = $"{folder}/{safeFileName}.asset";
                assetPath = AssetDatabase.GenerateUniqueAssetPath(desiredPath);

                AssetDatabase.CreateAsset(clonedDefinition, assetPath);
                EditorUtility.SetDirty(clonedDefinition);
                AssetDatabase.SaveAssets();
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = $"Failed to create independent RoomDefinition asset: {ex.Message}";
                return false;
            }
        }

        private static void RebindDuplicateContainers(RRSRoomRoot dupRoot, RoomDefinition clonedDefinition)
        {
            Transform t = dupRoot.transform;
            Transform generatedStructure = t.Find(RRSRoomRoot.GeneratedStructureName);
            Transform manualFurniture = t.Find(RRSRoomRoot.ManualFurnitureName);
            Transform manualProps = t.Find(RRSRoomRoot.ManualPropsName);
            Transform manualClues = t.Find(RRSRoomRoot.ManualCluesName);
            Transform manualLighting = t.Find(RRSRoomRoot.ManualLightingName);
            Transform placedFurniture = t.Find(RRSRoomRoot.PlacedFurnitureName);

            dupRoot.Initialize(
                clonedDefinition,
                generatedStructure,
                manualFurniture,
                manualProps,
                manualClues,
                manualLighting);
            dupRoot.SetPlacedFurnitureRoot(placedFurniture);
        }

        private static string StripRoomPrefix(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return string.Empty;
            }

            return name.StartsWith(RoomRootManager.RoomPrefix, StringComparison.Ordinal)
                ? name.Substring(RoomRootManager.RoomPrefix.Length).Trim()
                : name.Trim();
        }

        private static string SanitizeFileName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return "RoomDefinition_Copy";
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = rawName.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (Array.IndexOf(invalid, chars[i]) >= 0)
                {
                    chars[i] = '_';
                }
            }

            return new string(chars);
        }

        private static void EnsureFolderExists(string assetFolderPath)
        {
            string normalized = assetFolderPath.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized))
            {
                return;
            }

            string[] parts = normalized.Split('/');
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
