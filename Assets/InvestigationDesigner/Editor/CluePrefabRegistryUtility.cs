using System;
using System.Collections.Generic;
using System.IO;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Editor
{
    public struct PrefabRegistrationResult
    {
        public ClueDefinitionSO asset;
        public bool createdNew;
        public bool markedNeedsAuthoring;
        public string prefabPath;
    }

    /// <summary>
    /// Registers existing clue prefabs into ClueDefinitionSO assets without
    /// modifying or renaming any existing prefab assets.
    /// </summary>
    public static class CluePrefabRegistryUtility
    {
        public static Dictionary<string, GameObject> FindAllCluePrefabs(string rootFolder = "Assets/Clues")
        {
            var result = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            if (!AssetDatabase.IsValidFolder(rootFolder))
                return result;

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { rootFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;

                string id = prefab.name;
                if (!result.ContainsKey(id))
                {
                    result[id] = prefab;
                }
            }

            return result;
        }

        public static PrefabRegistrationResult RegisterPrefabAsDraft(
            GameObject prefab,
            string outputFolder,
            ClueDefinitionSO existingAsset = null)
        {
            if (prefab == null)
                throw new ArgumentNullException(nameof(prefab));

            EnsureFolderExists(outputFolder);

            string clueId = prefab.name;
            string assetPath = existingAsset != null
                ? AssetDatabase.GetAssetPath(existingAsset)
                : $"{outputFolder}/Clue_{SanitizeFileName(clueId)}.asset";

            bool createdNew = false;
            ClueDefinitionSO so = existingAsset;
            if (so == null)
            {
                so = AssetDatabase.LoadAssetAtPath<ClueDefinitionSO>(assetPath);
            }

            if (so == null)
            {
                so = ScriptableObject.CreateInstance<ClueDefinitionSO>();
                so.clueId = clueId;
                createdNew = true;
            }

            // Populate only from available prefab data; do not invent missing narrative fields.
            so.worldPrefab = prefab;
            if (string.IsNullOrEmpty(so.clueId))
                so.clueId = clueId;

            if (string.IsNullOrEmpty(so.clueTag))
            {
                string tag = prefab.tag;
                if (!string.IsNullOrEmpty(tag) && tag != "Untagged")
                    so.clueTag = tag;
            }

            InferOwnershipAndCategoryFromId(so);

            bool isIncomplete = IsIncomplete(so);
            so.authoringStatus = isIncomplete ? AuthoringStatus.NeedsAuthoring : AuthoringStatus.Complete;
            if (isIncomplete && string.IsNullOrEmpty(so.authoringNotes))
            {
                so.authoringNotes = "Needs Authoring: Created from prefab metadata only. Missing displayName, descriptions, location, notes, or artwork.";
            }

            if (createdNew)
            {
                AssetDatabase.CreateAsset(so, assetPath);
            }
            else
            {
                EditorUtility.SetDirty(so);
            }

            return new PrefabRegistrationResult
            {
                asset = so,
                createdNew = createdNew,
                markedNeedsAuthoring = isIncomplete,
                prefabPath = AssetDatabase.GetAssetPath(prefab)
            };
        }

        public static void InferOwnershipAndCategoryFromId(ClueDefinitionSO so)
        {
            if (so == null || string.IsNullOrEmpty(so.clueId))
                return;

            string id = so.clueId;
            if (id.StartsWith("B_", StringComparison.Ordinal))
            {
                if (string.IsNullOrEmpty(so.assignedSuspectId)) so.assignedSuspectId = "EldestSonPhoto";
                if (so.assignedBoardIndex < 0) so.assignedBoardIndex = 0;
            }
            else if (id.StartsWith("MM_", StringComparison.Ordinal))
            {
                if (string.IsNullOrEmpty(so.assignedSuspectId)) so.assignedSuspectId = "ManagerPhoto";
                if (so.assignedBoardIndex < 0) so.assignedBoardIndex = 2;
            }
            else if (id.StartsWith("M_", StringComparison.Ordinal))
            {
                if (string.IsNullOrEmpty(so.assignedSuspectId)) so.assignedSuspectId = "MaidPhoto";
                if (so.assignedBoardIndex < 0) so.assignedBoardIndex = 1;
            }
            else if (id.StartsWith("Y_", StringComparison.Ordinal))
            {
                if (string.IsNullOrEmpty(so.assignedSuspectId)) so.assignedSuspectId = "YoungestSonPhoto";
                if (so.assignedBoardIndex < 0) so.assignedBoardIndex = 3;
            }

            if (id.Contains("_MC"))
            {
                so.category = ClueCategory.MainClue;
                so.isMainClue = true;
                so.isUseless = false;
            }
            else if (id.Contains("_UC"))
            {
                so.category = ClueCategory.Useless;
                so.isUseless = true;
                so.isMainClue = false;
            }
            else if (id.Contains("_C"))
            {
                so.category = ClueCategory.Clue;
                so.isMainClue = false;
                so.isUseless = false;
            }
        }

        public static bool IsIncomplete(ClueDefinitionSO so)
        {
            if (so == null) return true;
            if (so.isSuspect) return false;
            return string.IsNullOrWhiteSpace(so.displayName)
                || string.IsNullOrWhiteSpace(so.shortDescription)
                || string.IsNullOrWhiteSpace(so.detailedTranscript)
                || so.artwork == null;
        }

        public static void EnsureFolderExists(string assetFolderPath)
        {
            string normalized = assetFolderPath.Replace("\\", "/").TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized))
                return;

            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        public static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Unnamed";
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                raw = raw.Replace(c, '_');
            }
            return raw;
        }
    }
}
