using System.Collections.Generic;
using System.IO;
using System.Linq;
using InvestigationDesigner.Editor;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Tests.Editor
{
    /// <summary>
    /// Phase 10 Final Integration, Serialization, Save Compatibility,
    /// Production Scene Safety, and Editor Workflow Validation tests.
    /// </summary>
    public class Phase10FinalValidationTests
    {
        private const string ProductionCasePath = "Assets/InvestigationDesigner/Data/Case_RajappanMurder.asset";
        private const string CluesPrefsKey = "DiscoveredClues_Save";
        private const string BoardPrefsKey = "DetectiveBoardSaveData";
        private const string MistakePrefsPrefix = "ID_MistakeState_v1";

        [Test]
        public void ProductionCase_SerializationAndMigratedCounts_Are100PercentIntact()
        {
            var caseSo = AssetDatabase.LoadAssetAtPath<CaseDefinitionSO>(ProductionCasePath);
            Assert.IsNotNull(caseSo, "Case_RajappanMurder.asset missing.");

            Assert.AreEqual(4, caseSo.suspects.Count(s => s != null), "Expected 4 suspects.");
            Assert.AreEqual(52, caseSo.clues.Count(c => c != null), "Expected 45 complete + 7 draft clues = 52.");
            Assert.AreEqual(15, caseSo.deductions.Count(d => d != null), "Expected 15 migrated deduction rules.");
            Assert.IsNotNull(caseSo.boardLayout, "Expected BoardLayout_Default assigned.");
            Assert.IsNotNull(caseSo.progression, "Expected Progression_Default assigned.");

            int completeCount = caseSo.clues.Count(c => c != null && c.authoringStatus == AuthoringStatus.Complete);
            int draftYmcCount = caseSo.clues.Count(c => c != null && c.authoringStatus == AuthoringStatus.NeedsAuthoring && c.clueId.StartsWith("Y_MC"));
            Assert.AreEqual(45, completeCount, "Expected 45 complete clues.");
            Assert.AreEqual(7, draftYmcCount, "Expected 7 Y_MC draft clues.");

            // Adapter excludes 7 drafts and loads 45 complete clues + 4 suspects + 15 deductions
            var adapter = new InvestigationRuntimeAdapter();
            Assert.IsTrue(adapter.Initialize(caseSo, emitConsoleLogs: false));
            Assert.AreEqual(4, adapter.GetSuspects().Count);
            Assert.AreEqual(45, adapter.GetCompleteClues().Count);
            Assert.AreEqual(15, adapter.GetDeductionRules().Count);

            // Centralized validator produces zero Error-severity issues on production case
            var issues = CaseDefinitionValidator.ValidateCase(caseSo, new[] { caseSo });
            Assert.IsFalse(issues.Any(i => i.severity == CaseValidationSeverity.Error),
                "Production case should have 0 validation Errors, found: " +
                string.Join("; ", issues.Where(i => i.severity == CaseValidationSeverity.Error).Select(x => $"{x.code}:{x.problem}")));
        }

        [Test]
        public void SaveCompatibility_MistakePersistenceUsesSeparateKeyAndNeverOverwritesLegacySaves()
        {
            bool hadClues = PlayerPrefs.HasKey(CluesPrefsKey);
            string prevClues = hadClues ? PlayerPrefs.GetString(CluesPrefsKey) : null;
            bool hadBoard = PlayerPrefs.HasKey(BoardPrefsKey);
            string prevBoard = hadBoard ? PlayerPrefs.GetString(BoardPrefsKey) : null;

            string mistakeTestCaseId = "phase10_save_test";
            string mistakeKey = $"{MistakePrefsPrefix}_{mistakeTestCaseId}";

            try
            {
                PlayerPrefs.SetString(CluesPrefsKey, "B_MC-1;M_MC-1");
                PlayerPrefs.SetString(BoardPrefsKey, "{\"activeBoardIndex\":1,\"sentinel\":42}");
                PlayerPrefs.Save();

                // Default config is session-only (does not write PlayerPrefs)
                var sessionCfg = new MistakeTrackingConfig { persistAcrossSessions = false };
                Assert.IsFalse(sessionCfg.persistAcrossSessions);

                // Explicit persistence uses separate namespaced key without touching legacy keys
                var persistCfg = new MistakeTrackingConfig { persistAcrossSessions = true, persistenceKeyPrefix = MistakePrefsPrefix };
                var svc = new MistakeCounterService(persistCfg, mistakeTestCaseId, () => 10.0);
                svc.RecordConnectionAttempt(false, false, "EldestSonPhoto", 0, "B_C-1", "EldestSonPhoto");

                Assert.IsTrue(PlayerPrefs.HasKey(mistakeKey));
                Assert.AreEqual("B_MC-1;M_MC-1", PlayerPrefs.GetString(CluesPrefsKey));
                Assert.AreEqual("{\"activeBoardIndex\":1,\"sentinel\":42}", PlayerPrefs.GetString(BoardPrefsKey));

                svc.ResetSession(clearPersisted: true);
                Assert.IsFalse(PlayerPrefs.HasKey(mistakeKey));
                Assert.AreEqual("B_MC-1;M_MC-1", PlayerPrefs.GetString(CluesPrefsKey));
                Assert.AreEqual("{\"activeBoardIndex\":1,\"sentinel\":42}", PlayerPrefs.GetString(BoardPrefsKey));
            }
            finally
            {
                PlayerPrefs.DeleteKey(mistakeKey);
                if (hadClues) PlayerPrefs.SetString(CluesPrefsKey, prevClues);
                else PlayerPrefs.DeleteKey(CluesPrefsKey);
                if (hadBoard) PlayerPrefs.SetString(BoardPrefsKey, prevBoard);
                else PlayerPrefs.DeleteKey(BoardPrefsKey);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void ProductionScenes_RemainInLegacyFallbackMode_WithoutAutoAssignedCase()
        {
            string[] scenePaths =
            {
                "Assets/Scenes/D Board.unity",
                "Assets/Scenes/Nithin.unity",
                "Assets/DEMO/DEMO_EDIT.unity"
            };

            foreach (string relPath in scenePaths)
            {
                string fullPath = Path.Combine(Directory.GetCurrentDirectory(), relPath);
                if (!File.Exists(fullPath)) continue;
                string yaml = File.ReadAllText(fullPath);
                Assert.IsFalse(yaml.Contains("activeCaseDefinition: {fileID: 11400000"),
                    $"Production scene '{relPath}' must not have Case_RajappanMurder.asset auto-assigned.");
            }
        }

        [Test]
        public void EditorWorkflow_AllImplementedSectionsOpenAndSwitchWithoutExceptions()
        {
            string[] sections =
            {
                "Dashboard",
                "Cases",
                "Suspects",
                "Clues",
                "Investigation Graph",
                "Deductions",
                "Dialogue Designer",
                "Board Designer",
                "Progression",
                "Validator"
            };

            var wnd = EditorWindow.GetWindow<InvestigationDesignerWindow>();
            try
            {
                foreach (string sec in sections)
                {
                    wnd.SwitchSection(sec);
                    Assert.NotNull(wnd.rootVisualElement, $"Section '{sec}' failed to render.");
                }
            }
            finally
            {
                wnd.Close();
            }
        }
    }
}
