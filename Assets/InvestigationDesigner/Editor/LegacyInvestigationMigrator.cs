using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Editor
{
    public class LegacyMigrationReport
    {
        public readonly List<string> importedSuspects = new List<string>();
        public readonly List<string> importedClues = new List<string>();
        public readonly List<string> importedDeductions = new List<string>();
        public readonly List<string> incompleteClues = new List<string>();
        public readonly List<string> duplicateIds = new List<string>();
        public readonly List<string> missingPrefabRefs = new List<string>();
        public readonly List<string> missingSpriteRefs = new List<string>();
        public string reportFilePath = "";
    }

    /// <summary>
    /// One-time / idempotent migrator that imports the 4 suspects and 45 ClueData
    /// entries from DetectiveGameManager.cs verbatim, scans YoungestBroClues (Y_MC-1..7)
    /// as NeedsAuthoring drafts, and outputs MigrationReport.md.
    /// </summary>
    public static class LegacyInvestigationMigrator
    {
        public const string DefaultDataRoot = "Assets/InvestigationDesigner/Data";
        private const string DetectiveGameManagerPath = "Assets/Scripts/DetectiveBoard/DetectiveGameManager.cs";

        public struct ParsedLegacyClue
        {
            public string id;
            public string displayName;
            public string shortDescription;
            public string detailedTranscript;
            public string discoveryLocation;
            public string detectiveNotes;
            public string clueTag;
            public bool isUseless;
            public bool isMainClue;
            public string artworkResourceName;
            public bool isSuspect;
        }

        [MenuItem("Tools/Investigation Designer/Migrate Legacy Data && Scan Prefabs", false, 20)]
        public static void RunMigrationMenu()
        {
            LegacyMigrationReport report = RunMigration(DefaultDataRoot);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[InvestigationDesigner] Migration complete. Suspects: {report.importedSuspects.Count}, " +
                      $"Clues: {report.importedClues.Count}, Incomplete: {report.incompleteClues.Count}, " +
                      $"Report: {report.reportFilePath}");
        }

        public static LegacyMigrationReport RunMigration(string dataRoot = DefaultDataRoot)
        {
            var report = new LegacyMigrationReport();

            string suspectsFolder = $"{dataRoot}/Suspects";
            string cluesFolder = $"{dataRoot}/Clues";
            string deductionsFolder = $"{dataRoot}/Deductions";
            CluePrefabRegistryUtility.EnsureFolderExists(dataRoot);
            CluePrefabRegistryUtility.EnsureFolderExists(suspectsFolder);
            CluePrefabRegistryUtility.EnsureFolderExists(cluesFolder);
            CluePrefabRegistryUtility.EnsureFolderExists(deductionsFolder);

            var prefabsById = CluePrefabRegistryUtility.FindAllCluePrefabs("Assets/Clues");
            var seenIds = new HashSet<string>(StringComparer.Ordinal);

            List<ParsedLegacyClue> parsedEntries = ParseLegacyClueDatabase(DetectiveGameManagerPath);
            var suspectAssets = new List<SuspectDefinitionSO>();
            var clueAssets = new List<ClueDefinitionSO>();

            foreach (ParsedLegacyClue entry in parsedEntries)
            {
                if (!seenIds.Add(entry.id))
                {
                    report.duplicateIds.Add(entry.id);
                    continue;
                }

                if (entry.isSuspect)
                {
                    SuspectDefinitionSO suspectSo = CreateOrUpdateSuspect(entry, suspectsFolder, report);
                    suspectAssets.Add(suspectSo);
                    report.importedSuspects.Add($"{suspectSo.suspectId} (Board {suspectSo.boardIndex})");
                }
                else
                {
                    ClueDefinitionSO clueSo = CreateOrUpdateLegacyClue(entry, cluesFolder, prefabsById, report);
                    clueAssets.Add(clueSo);
                    report.importedClues.Add($"{clueSo.clueId} ({clueSo.clueTag})");
                }
            }

            // Scan Assets/Clues for any unregistered prefabs (notably YoungestBroClues: Y_MC-1..7)
            var sortedPrefabIds = new List<string>(prefabsById.Keys);
            sortedPrefabIds.Sort(StringComparer.Ordinal);
            foreach (string prefabId in sortedPrefabIds)
            {
                if (seenIds.Contains(prefabId))
                    continue;

                seenIds.Add(prefabId);
                GameObject prefab = prefabsById[prefabId];
                PrefabRegistrationResult reg = CluePrefabRegistryUtility.RegisterPrefabAsDraft(prefab, cluesFolder);
                clueAssets.Add(reg.asset);

                if (reg.markedNeedsAuthoring)
                {
                    report.incompleteClues.Add($"{reg.asset.clueId} (Needs Authoring - Prefab: {reg.prefabPath})");
                }
                else
                {
                    report.importedClues.Add($"{reg.asset.clueId} ({reg.asset.clueTag})");
                }
            }

            // Create primary deduction rules (15 existing *_MC deductions on Boards 0..2)
            List<DeductionRuleSO> deductionAssets = CreateOrUpdatePrimaryDeductions(deductionsFolder, report);

            // Create default BoardLayoutConfigSO, InvestigationProgressionSO, and CaseDefinitionSO
            BoardLayoutConfigSO boardLayout = CreateOrUpdateBoardLayout(dataRoot);
            InvestigationProgressionSO progression = CreateOrUpdateProgression(dataRoot);
            CreateOrUpdateCase(dataRoot, suspectAssets, clueAssets, deductionAssets, boardLayout, progression);

            // Write MigrationReport.md
            report.reportFilePath = $"{dataRoot}/MigrationReport.md";
            WriteMigrationReport(report);

            return report;
        }

        public static List<ParsedLegacyClue> ParseLegacyClueDatabase(string scriptPath)
        {
            var list = new List<ParsedLegacyClue>();
            if (!File.Exists(scriptPath))
            {
                Debug.LogError($"[LegacyInvestigationMigrator] File not found: {scriptPath}");
                return list;
            }

            string source = File.ReadAllText(scriptPath, Encoding.UTF8);
            int startIdx = source.IndexOf("private void InitializeClueDatabase()", StringComparison.Ordinal);
            if (startIdx < 0) return list;
            int endIdx = source.IndexOf("foreach (var clue in clueDatabase)", startIdx, StringComparison.Ordinal);
            if (endIdx < 0) endIdx = source.Length;

            string block = source.Substring(startIdx, endIdx - startIdx);
            var blockRegex = new Regex(@"clueDatabase\.Add\(new ClueData\s*\{(?<body>[\s\S]*?)\}\s*\)\s*;", RegexOptions.Multiline);

            foreach (Match m in blockRegex.Matches(block))
            {
                string body = m.Groups["body"].Value;
                var entry = new ParsedLegacyClue
                {
                    id = ExtractStringField(body, "id"),
                    displayName = ExtractStringField(body, "displayName"),
                    shortDescription = ExtractStringField(body, "shortDescription"),
                    detailedTranscript = ExtractStringField(body, "detailedTranscript"),
                    discoveryLocation = ExtractStringField(body, "discoveryLocation"),
                    detectiveNotes = ExtractStringField(body, "detectiveNotes"),
                    clueTag = ExtractStringField(body, "clueTag"),
                    isUseless = ExtractBoolField(body, "isUseless"),
                    isMainClue = ExtractBoolField(body, "isMainClue"),
                    artworkResourceName = ExtractSpriteCallField(body, "artwork"),
                    isSuspect = ExtractBoolField(body, "isSuspect")
                };

                if (!string.IsNullOrEmpty(entry.id))
                    list.Add(entry);
            }

            return list;
        }

        private static string ExtractStringField(string body, string fieldName)
        {
            var rx = new Regex($@"\b{fieldName}\s*=\s*""(?<val>(?:\\.|[^""])*)""");
            Match m = rx.Match(body);
            if (!m.Success) return "";
            return Regex.Unescape(m.Groups["val"].Value);
        }

        private static bool ExtractBoolField(string body, string fieldName)
        {
            var rx = new Regex($@"\b{fieldName}\s*=\s*(?<val>true|false)\b");
            Match m = rx.Match(body);
            return m.Success && m.Groups["val"].Value == "true";
        }

        private static string ExtractSpriteCallField(string body, string fieldName)
        {
            var rx = new Regex($@"\b{fieldName}\s*=\s*LoadSpriteSecure\(""(?<val>[^""]+)""\)");
            Match m = rx.Match(body);
            return m.Success ? m.Groups["val"].Value : "";
        }

        private static SuspectDefinitionSO CreateOrUpdateSuspect(
            ParsedLegacyClue entry,
            string folder,
            LegacyMigrationReport report)
        {
            string assetPath = $"{folder}/Suspect_{CluePrefabRegistryUtility.SanitizeFileName(entry.id)}.asset";
            SuspectDefinitionSO so = AssetDatabase.LoadAssetAtPath<SuspectDefinitionSO>(assetPath);
            bool isNew = so == null;
            if (isNew) so = ScriptableObject.CreateInstance<SuspectDefinitionSO>();

            so.suspectId = entry.id;
            so.displayName = entry.displayName;
            so.shortDescription = entry.shortDescription;
            so.detailedBio = entry.detailedTranscript;
            so.discoveryLocation = entry.discoveryLocation;
            so.detectiveNotes = entry.detectiveNotes;
            so.portraitResourceName = entry.artworkResourceName;
            so.portrait = LoadSpriteAsset(entry.artworkResourceName);
            if (so.portrait == null && !string.IsNullOrEmpty(entry.artworkResourceName))
                report.missingSpriteRefs.Add($"{entry.id} -> {entry.artworkResourceName}");

            switch (entry.id)
            {
                case "EldestSonPhoto":
                    so.boardIndex = 0;
                    so.shortLabel = "VIKRAM\n(ELDEST)";
                    so.boardTitle = "CASE FILE: VIKRAM RAJAPPAN (ELDEST SON)";
                    so.startsUnlocked = true;
                    break;
                case "MaidPhoto":
                    so.boardIndex = 1;
                    so.shortLabel = "SREEJA\n(MAID)";
                    so.boardTitle = "CASE FILE: SREEJA (HOUSE MAID)";
                    so.startsUnlocked = true;
                    break;
                case "ManagerPhoto":
                    so.boardIndex = 2;
                    so.shortLabel = "MR. PILLAI\n(MANAGER)";
                    so.boardTitle = "CASE FILE: MR. PILLAI (ESTATE MANAGER)";
                    so.startsUnlocked = true;
                    break;
                case "YoungestSonPhoto":
                    so.boardIndex = 3;
                    so.shortLabel = "AKHIL\n(YOUNGEST)";
                    so.boardTitle = "CASE FILE: AKHIL RAJAPPAN (YOUNGEST SON)";
                    so.startsUnlocked = false;
                    so.unlockThresholdPercent = 60f;
                    so.prerequisiteBoardIndices = new List<int> { 0, 1, 2 };
                    break;
            }

            so.authoringStatus = AuthoringStatus.Complete;

            if (isNew) AssetDatabase.CreateAsset(so, assetPath);
            else EditorUtility.SetDirty(so);

            return so;
        }

        private static ClueDefinitionSO CreateOrUpdateLegacyClue(
            ParsedLegacyClue entry,
            string folder,
            Dictionary<string, GameObject> prefabsById,
            LegacyMigrationReport report)
        {
            string assetPath = $"{folder}/Clue_{CluePrefabRegistryUtility.SanitizeFileName(entry.id)}.asset";
            ClueDefinitionSO so = AssetDatabase.LoadAssetAtPath<ClueDefinitionSO>(assetPath);
            bool isNew = so == null;
            if (isNew) so = ScriptableObject.CreateInstance<ClueDefinitionSO>();

            // Preserve exact legacy values
            so.clueId = entry.id;
            so.displayName = entry.displayName;
            so.shortDescription = entry.shortDescription;
            so.detailedTranscript = entry.detailedTranscript;
            so.discoveryLocation = entry.discoveryLocation;
            so.detectiveNotes = entry.detectiveNotes;
            so.clueTag = entry.clueTag;
            so.isUseless = entry.isUseless;
            so.isMainClue = entry.isMainClue;
            so.isSuspect = entry.isSuspect;
            so.category = entry.isMainClue ? ClueCategory.MainClue :
                          entry.isUseless ? ClueCategory.Useless : ClueCategory.Clue;

            so.artworkResourceName = entry.artworkResourceName;
            so.artwork = LoadSpriteAsset(entry.artworkResourceName);
            if (so.artwork == null && !string.IsNullOrEmpty(entry.artworkResourceName))
                report.missingSpriteRefs.Add($"{entry.id} -> {entry.artworkResourceName}");

            so.assignedSuspectId = "";
            so.assignedBoardIndex = -1;
            CluePrefabRegistryUtility.InferOwnershipAndCategoryFromId(so);
            so.visibilityOverride = ClueVisibilityOverride.UseCaseDefault;
            so.showOnAllSuspectBoards = false;

            if (prefabsById.TryGetValue(entry.id, out GameObject prefab))
            {
                so.worldPrefab = prefab;
            }
            else
            {
                report.missingPrefabRefs.Add(entry.id);
            }

            so.authoringStatus = AuthoringStatus.Complete;
            so.authoringNotes = "";

            if (isNew) AssetDatabase.CreateAsset(so, assetPath);
            else EditorUtility.SetDirty(so);

            return so;
        }

        private static List<DeductionRuleSO> CreateOrUpdatePrimaryDeductions(string folder, LegacyMigrationReport report)
        {
            var result = new List<DeductionRuleSO>();
            (string id, string clueA, string suspect, int boardIdx, string title, string diaryEntry)[] rules =
            {
                ("b_mc_1", "B_MC-1", "EldestSonPhoto", 0, "Vikram: Adoption Papers",
                    "<color=#7EC8A0>VIKRAM'S BOARD:</color> The secret adoption papers in Rajappan's locker confirm that <b>Akhil is not a biological son</b>. Vikram held the legal proof to disinherit his brother."),
                ("b_mc_2", "B_MC-2", "EldestSonPhoto", 0, "Vikram: Diary of Hatred",
                    "<color=#7EC8A0>VIKRAM'S BOARD:</color> Vikram's diary reveals boiling hatred: 'I despise him... I will make sure he is left with nothing.' Sibling rivalry fueled cold malice."),
                ("b_mc_3", "B_MC-3", "EldestSonPhoto", 0, "Vikram: Biological Father Photo",
                    "<color=#7EC8A0>VIKRAM'S BOARD:</color> The old photograph reveals that Rajappan's close associate was the <b>biological father of Akhil</b>. The family legacy was built on a stolen child."),
                ("b_mc_4", "B_MC-4", "EldestSonPhoto", 0, "Vikram: Shop Bankruptcy",
                    "<color=#7EC8A0>VIKRAM'S BOARD:</color> The bankruptcy notice proves Vikram's shop collapsed with ₹45 Lakhs in debt. He was facing imminent criminal insolvency unless he got his hands on the estate money."),
                ("b_mc_5", "B_MC-5", "EldestSonPhoto", 0, "Vikram: Torn Lawyer Letter",
                    "<color=#7EC8A0>VIKRAM'S BOARD:</color> The lawyer's letter regarding the 50-50 inheritance split has its distribution clause torn away. Vikram wanted to prevent anyone from reading the true terms."),
                ("m_mc_1", "M_MC-1", "MaidPhoto", 1, "Sreeja: Mother's Signed Letter",
                    "<color=#C89EFF>SREEJA'S BOARD:</color> The letter from Sreeja's mother proves her father was Rajappan's cheated partner. Sreeja entered the mansion not as a simple maid, but to reclaim the stolen gold!"),
                ("m_mc_2", "M_MC-2", "MaidPhoto", 1, "Sreeja: Father's Love Letter",
                    "<color=#C89EFF>SREEJA'S BOARD:</color> The letter detailing her father's love confirms he was framed and destroyed by Rajappan. Generational grievance burned within her."),
                ("m_mc_3", "M_MC-3", "MaidPhoto", 1, "Sreeja: 200g Gold Heist",
                    "<color=#C89EFF>SREEJA'S BOARD:</color> The 1982 news clipping about 200 grams of looted gold reveals the true source of the Rajappan fortune — stolen alongside Sreeja's father."),
                ("m_mc_4", "M_MC-4", "MaidPhoto", 1, "Sreeja: Family Photo Without Father",
                    "<color=#C89EFF>SREEJA'S BOARD:</color> The family photograph with the father cut out demonstrates the bitter shame and poverty Sreeja endured because of Rajappan's betrayal."),
                ("m_mc_5", "M_MC-5", "MaidPhoto", 1, "Sreeja: Mother's Diary",
                    "<color=#C89EFF>SREEJA'S BOARD:</color> Mother's diary proves Rajappan took the gold, the land, and the partner's infant son. Sreeja knew the darkest secrets of this household."),
                ("mm_mc_1", "MM_MC-1", "ManagerPhoto", 2, "Pillai: Hidden Knife & Poison",
                    "<color=#FFA07A>PILLAI'S BOARD:</color> A knife and poison bottle hidden in his bag show Pillai was armed and ready to kill! Though the forensic poison in the tea differs, his deadly intent is unmasked."),
                ("mm_mc_2", "MM_MC-2", "ManagerPhoto", 2, "Pillai: Land Fraud Clipping",
                    "<color=#FFA07A>PILLAI'S BOARD:</color> The investigative clipping on Rajappan's historical land fraud shows Pillai had assembled a dossier to bring his master down."),
                ("mm_mc_3", "MM_MC-3", "ManagerPhoto", 2, "Pillai: Father's Suicide Note",
                    "<color=#FFA07A>PILLAI'S BOARD:</color> Pillai's father's suicide note: 'Rajappan took our land with forged papers. Live to avenge us.' A son carrying out a father's dying wish."),
                ("mm_mc_4", "MM_MC-4", "ManagerPhoto", 2, "Pillai: Research Journal",
                    "<color=#FFA07A>PILLAI'S BOARD:</color> Pillai's research notes uncover that Rajappan took in the son of his co-conspirator. Pillai realized Akhil was living a lie."),
                ("mm_mc_5", "MM_MC-5", "ManagerPhoto", 2, "Pillai: Red-Crossed Victim Note",
                    "<color=#FFA07A>PILLAI'S BOARD:</color> Rajappan's name struck out in thick red ink! A hit-list note marking the victim for death.")
            };

            foreach (var r in rules)
            {
                string path = $"{folder}/Deduction_{r.id}.asset";
                DeductionRuleSO so = AssetDatabase.LoadAssetAtPath<DeductionRuleSO>(path);
                bool isNew = so == null;
                if (isNew) so = ScriptableObject.CreateInstance<DeductionRuleSO>();

                so.deductionId = r.id;
                so.title = r.title;
                so.clueAId = r.clueA;
                so.clueBId = r.suspect;
                so.targetSuspectId = r.suspect;
                so.boardIndex = r.boardIdx;
                so.diaryEntry = r.diaryEntry;
                so.requiredForVictory = true;

                if (isNew) AssetDatabase.CreateAsset(so, path);
                else EditorUtility.SetDirty(so);

                result.Add(so);
                report.importedDeductions.Add($"{r.id} ({r.clueA} <-> {r.suspect})");
            }

            return result;
        }

        private static BoardLayoutConfigSO CreateOrUpdateBoardLayout(string dataRoot)
        {
            string path = $"{dataRoot}/BoardLayout_Default.asset";
            BoardLayoutConfigSO so = AssetDatabase.LoadAssetAtPath<BoardLayoutConfigSO>(path);
            bool isNew = so == null;
            if (isNew) so = ScriptableObject.CreateInstance<BoardLayoutConfigSO>();

            so.defaultBoardTitle = "CASE FILE: ARJUNAN'S MURDER";
            so.stickyNotes = new List<StickyNoteConfig>
            {
                new StickyNoteConfig { noteName = "StickyNote1", text = "ADOPTED?", anchoredPosition = new Vector2(-270f, 155f), zRotation = 3f },
                new StickyNoteConfig { noteName = "StickyNote2", text = "LAND\nDISPUTE", anchoredPosition = new Vector2(-90f, 160f), zRotation = -4f },
                new StickyNoteConfig { noteName = "StickyNote3", text = "MOTIVE?", anchoredPosition = new Vector2(90f, 155f), zRotation = 3f },
                new StickyNoteConfig { noteName = "StickyNote4", text = "REVENGE", anchoredPosition = new Vector2(270f, 155f), zRotation = -4f }
            };

            if (isNew) AssetDatabase.CreateAsset(so, path);
            else EditorUtility.SetDirty(so);
            return so;
        }

        private static InvestigationProgressionSO CreateOrUpdateProgression(string dataRoot)
        {
            string path = $"{dataRoot}/Progression_Default.asset";
            InvestigationProgressionSO so = AssetDatabase.LoadAssetAtPath<InvestigationProgressionSO>(path);
            bool isNew = so == null;
            if (isNew) so = ScriptableObject.CreateInstance<InvestigationProgressionSO>();

            so.fourthBoardUnlockThresholdPercent = 60f;
            so.primaryBoardIndicesForUnlock = new List<int> { 0, 1, 2 };
            so.culpritSuspectId = "YoungestSonPhoto";
            so.requiredDeductionsForVictory = 10;
            so.useMinimumDeductionCount = true;

            if (isNew) AssetDatabase.CreateAsset(so, path);
            else EditorUtility.SetDirty(so);
            return so;
        }

        private static CaseDefinitionSO CreateOrUpdateCase(
            string dataRoot,
            List<SuspectDefinitionSO> suspects,
            List<ClueDefinitionSO> clues,
            List<DeductionRuleSO> deductions,
            BoardLayoutConfigSO boardLayout,
            InvestigationProgressionSO progression)
        {
            string path = $"{dataRoot}/Case_RajappanMurder.asset";
            CaseDefinitionSO so = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(path);
            bool isNew = so == null;
            if (isNew) so = ScriptableObject.CreateInstance<CaseDefinitionSO>();

            so.caseId = "rajappan_murder";
            so.caseTitle = "CASE FILE: ARJUNAN'S MURDER";
            so.defaultVisibilityPolicy = CaseVisibilityPolicy.AssignedSuspectOnly;
            so.suspects = suspects;
            so.clues = clues;
            so.deductions = deductions;
            so.boardLayout = boardLayout;
            so.progression = progression;

            if (isNew) AssetDatabase.CreateAsset(so, path);
            else EditorUtility.SetDirty(so);
            return so;
        }

        private static Sprite LoadSpriteAsset(string resourceName)
        {
            if (string.IsNullOrEmpty(resourceName)) return null;
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Resources/{resourceName}.png");
            if (s == null) s = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Images/{resourceName}.png");
            return s;
        }

        private static void WriteMigrationReport(LegacyMigrationReport report)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Investigation Designer — Phase 1 Migration Report");
            sb.AppendLine();
            sb.AppendLine($"- **Suspects Imported:** {report.importedSuspects.Count}");
            sb.AppendLine($"- **Complete Clues Imported:** {report.importedClues.Count}");
            sb.AppendLine($"- **Primary Deductions Imported:** {report.importedDeductions.Count}");
            sb.AppendLine($"- **Incomplete Clues (Needs Authoring):** {report.incompleteClues.Count}");
            sb.AppendLine($"- **Duplicate IDs:** {report.duplicateIds.Count}");
            sb.AppendLine($"- **Missing Prefab References:** {report.missingPrefabRefs.Count}");
            sb.AppendLine($"- **Missing Sprite References:** {report.missingSpriteRefs.Count}");
            sb.AppendLine();

            AppendListSection(sb, "Imported Suspects", report.importedSuspects);
            AppendListSection(sb, "Imported Clues", report.importedClues);
            AppendListSection(sb, "Incomplete Records (Needs Authoring)", report.incompleteClues);
            AppendListSection(sb, "Imported Deductions", report.importedDeductions);
            AppendListSection(sb, "Duplicate IDs", report.duplicateIds);
            AppendListSection(sb, "Missing Prefab References", report.missingPrefabRefs);
            AppendListSection(sb, "Missing Sprite References", report.missingSpriteRefs);

            File.WriteAllText(report.reportFilePath, sb.ToString(), Encoding.UTF8);
        }

        private static void AppendListSection(StringBuilder sb, string title, List<string> items)
        {
            sb.AppendLine($"## {title} ({items.Count})");
            if (items.Count == 0)
            {
                sb.AppendLine("- None");
            }
            else
            {
                foreach (string item in items)
                    sb.AppendLine($"- {item}");
            }
            sb.AppendLine();
        }
    }
}
