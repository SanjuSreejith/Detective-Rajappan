using System.Collections.Generic;
using System.Linq;
using InvestigationDesigner.Editor;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Tests.Editor
{
    /// <summary>
    /// Phase 11 EditMode tests for InvestigationAudioSettingsSO, General Audio,
    /// non-linked Bulk Audio Assignment, Individual Category Independence,
    /// InvestigationAudioSettingsService, Validator, Persistence, and SettingsView UI.
    /// </summary>
    public class Phase11AudioSettingsTests
    {
        private const string TempFolder = "Assets/InvestigationDesigner/Tests/_TempPhase11";
        private readonly List<Object> tempObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            InvestigationAudioSettingsService.ActiveSettings = null;
            foreach (var obj in tempObjects)
            {
                if (obj != null) Object.DestroyImmediate(obj);
            }
            tempObjects.Clear();

            if (AssetDatabase.IsValidFolder(TempFolder))
            {
                AssetDatabase.DeleteAsset(TempFolder);
                AssetDatabase.Refresh();
            }
        }

        private T Track<T>(T obj) where T : Object
        {
            tempObjects.Add(obj);
            return obj;
        }

        private AudioClip MakeSilentClip(string name)
        {
            var clip = AudioClip.Create(name, 4410, 1, 44100, false);
            return Track(clip);
        }

        private InvestigationAudioSettingsSO MakeSettings()
        {
            var s = Track(ScriptableObject.CreateInstance<InvestigationAudioSettingsSO>());
            s.ResetToDefaults();
            return s;
        }

        // 1. Default settings initialization
        [Test]
        public void DefaultSettings_InitializeWithSafeValues()
        {
            var s = MakeSettings();
            Assert.AreEqual(InvestigationAudioSettingsSO.CurrentSettingsVersion, s.settingsVersion);
            Assert.IsTrue(s.enableAudio);
            Assert.IsFalse(s.muteAll);
            Assert.AreEqual(1f, s.masterVolume, 0.001f);
            Assert.AreEqual(1f, s.soundEffectsVolume, 0.001f);
            Assert.IsTrue(s.correctConnection.enabled);
            Assert.IsTrue(s.wrongConnection.enabled);
            Assert.IsTrue(s.uselessConnection.enabled);
        }

        // 2 & 4. Master volume & category volume independence
        [Test]
        public void GeneralSettings_MasterAndCategoryVolumesScaleIndependently()
        {
            var s = MakeSettings();
            var clipCorrect = MakeSilentClip("Correct");
            var clipDialogue = MakeSilentClip("Dialogue");
            s.correctConnection.clip = clipCorrect;
            s.correctConnection.volume = 0.5f;
            s.masterVolume = 0.5f;
            s.soundEffectsVolume = 0.8f;
            s.dialogueVolume = 0.4f;
            s.voiceVolume = 0.5f;
            s.reactionDefaultVolume = 1f;

            var sfxRes = InvestigationAudioSettingsService.ResolveConnectionAudio(s, ConnectionOutcomeType.Correct);
            Assert.IsTrue(sfxRes.shouldPlay);
            Assert.AreEqual(0.5f * 0.8f * 0.5f, sfxRes.volume, 0.001f);

            var dlgRes = InvestigationAudioSettingsService.ResolveDialogueAudio(s, clipDialogue, isIdleDialogue: false);
            Assert.IsTrue(dlgRes.shouldPlay);
            Assert.AreEqual(0.5f * 0.4f * 0.5f * 1f, dlgRes.volume, 0.001f);
        }

        // 3. Global mute preserves saved configuration
        [Test]
        public void MuteAll_PreventsPlaybackWithoutDestroyingSavedVolumesOrClips()
        {
            var s = MakeSettings();
            var clip = MakeSilentClip("ClipA");
            s.correctConnection.clip = clip;
            s.masterVolume = 0.75f;
            s.muteAll = true;

            var res = InvestigationAudioSettingsService.ResolveConnectionAudio(s, ConnectionOutcomeType.Correct);
            Assert.IsFalse(res.shouldPlay);
            Assert.AreEqual("MutedAll", res.reason);
            Assert.AreSame(clip, s.correctConnection.clip);
            Assert.AreEqual(0.75f, s.masterVolume, 0.001f);
        }

        // 5. Volume clamping [0, 1]
        [Test]
        public void ClampAllVolumes_ClampsOutOfRangeValuesToZeroOne()
        {
            var s = MakeSettings();
            s.masterVolume = 2.5f;
            s.voiceVolume = -1f;
            s.wrongConnection.volume = 3f;
            s.ClampAllVolumes();

            Assert.AreEqual(1f, s.masterVolume, 0.001f);
            Assert.AreEqual(0f, s.voiceVolume, 0.001f);
            Assert.AreEqual(1f, s.wrongConnection.volume, 0.001f);
        }

        // 6, 7, 8, 9. Bulk assignment targets
        [Test]
        public void BulkAssignment_TargetsAllAndPairedSubsetsAccurately()
        {
            var clipA = MakeSilentClip("ClipA");
            var clipB = MakeSilentClip("ClipB");

            var s = MakeSettings();
            s.ApplyBulkConnectionAudio(clipA, BulkAudioTarget.AllConnectionOutcomes);
            Assert.AreSame(clipA, s.correctConnection.clip);
            Assert.AreSame(clipA, s.wrongConnection.clip);
            Assert.AreSame(clipA, s.uselessConnection.clip);

            s.ResetToDefaults();
            s.ApplyBulkConnectionAudio(clipB, BulkAudioTarget.CorrectAndWrong);
            Assert.AreSame(clipB, s.correctConnection.clip);
            Assert.AreSame(clipB, s.wrongConnection.clip);
            Assert.IsNull(s.uselessConnection.clip);

            s.ResetToDefaults();
            s.ApplyBulkConnectionAudio(clipB, BulkAudioTarget.CorrectAndUseless);
            Assert.AreSame(clipB, s.correctConnection.clip);
            Assert.IsNull(s.wrongConnection.clip);
            Assert.AreSame(clipB, s.uselessConnection.clip);

            s.ResetToDefaults();
            s.ApplyBulkConnectionAudio(clipB, BulkAudioTarget.WrongAndUseless);
            Assert.IsNull(s.correctConnection.clip);
            Assert.AreSame(clipB, s.wrongConnection.clip);
            Assert.AreSame(clipB, s.uselessConnection.clip);
        }

        // 10, 11, 12. Individual edits & clearing after bulk assignment stay independent
        [Test]
        public void IndividualEditsAndClearAfterBulkAssignment_DoNotAffectOtherCategories()
        {
            var clipA = MakeSilentClip("AudioA");
            var clipB = MakeSilentClip("AudioB");
            var s = MakeSettings();

            s.ApplyBulkConnectionAudio(clipA, BulkAudioTarget.AllConnectionOutcomes);

            // Replace Wrong with Audio B -> Correct & Useless stay Audio A
            s.wrongConnection.clip = clipB;
            Assert.AreSame(clipA, s.correctConnection.clip);
            Assert.AreSame(clipB, s.wrongConnection.clip);
            Assert.AreSame(clipA, s.uselessConnection.clip);

            // Clear Correct -> Wrong & Useless remain intact
            s.correctConnection.clip = null;
            Assert.IsNull(s.correctConnection.clip);
            Assert.AreSame(clipB, s.wrongConnection.clip);
            Assert.AreSame(clipA, s.uselessConnection.clip);
        }

        // 16 & 17. Disabled category & missing clip handling
        [Test]
        public void DisabledCategoryAndMissingClip_FailGracefullyAndStaySilent()
        {
            var s = MakeSettings();
            var fallback = MakeSilentClip("LegacyFallback");
            s.correctConnection.clip = MakeSilentClip("CorrectClip");
            s.correctConnection.enabled = false;

            var disabledRes = InvestigationAudioSettingsService.ResolveConnectionAudio(s, ConnectionOutcomeType.Correct, fallback);
            Assert.IsFalse(disabledRes.shouldPlay);
            Assert.AreEqual("CategoryDisabled:Correct", disabledRes.reason);

            s.wrongConnection.enabled = true;
            s.wrongConnection.clip = null;
            var missingRes = InvestigationAudioSettingsService.ResolveConnectionAudio(s, ConnectionOutcomeType.Wrong, null);
            Assert.IsFalse(missingRes.shouldPlay);
            Assert.AreEqual("MissingClip:Wrong", missingRes.reason);
        }

        // 20, 21, 22. Persistence (save/reload, reset to defaults) & Validator
        [Test]
        public void Persistence_SaveReloadAndResetToDefaults_WorkWithoutCorruptingData()
        {
            CluePrefabRegistryUtility.EnsureFolderExists(TempFolder);
            string path = $"{TempFolder}/AudioSettings_Test.asset";

            var clip = MakeSilentClip("SavedClip");
            var s = ScriptableObject.CreateInstance<InvestigationAudioSettingsSO>();
            s.ResetToDefaults();
            s.masterVolume = 0.42f;
            s.uselessConnection.clip = clip;
            AssetDatabase.CreateAsset(s, path);
            AssetDatabase.SaveAssets();

            var reloaded = AssetDatabase.LoadAssetAtPath<InvestigationAudioSettingsSO>(path);
            Assert.IsNotNull(reloaded);
            Assert.AreEqual(0.42f, reloaded.masterVolume, 0.001f);

            reloaded.ResetToDefaults();
            Assert.AreEqual(1f, reloaded.masterVolume, 0.001f);
            Assert.IsNull(reloaded.uselessConnection.clip);
        }

        [Test]
        public void Validator_TreatsMissingClipsAsWarningsNotFatalErrors()
        {
            var s = MakeSettings();
            var issues = InvestigationAudioSettingsValidator.Validate(s);
            Assert.IsFalse(issues.Any(i => i.severity == AudioValidationSeverity.Error));
            Assert.IsTrue(issues.Any(i => i.code == "MISSING_AUDIO_CLIP" && i.severity == AudioValidationSeverity.Warning));

            var nullIssues = InvestigationAudioSettingsValidator.Validate(null);
            Assert.IsTrue(nullIssues.Any(i => i.code == "MISSING_SETTINGS_DATA" && i.severity == AudioValidationSeverity.Error));
        }

        [Test]
        public void Window_SwitchesToSettingsSection_WithoutErrors()
        {
            var wnd = EditorWindow.GetWindow<InvestigationDesignerWindow>();
            try
            {
                wnd.SwitchSection("Settings");
                Assert.NotNull(wnd.rootVisualElement);
            }
            finally
            {
                wnd.Close();
            }
        }
    }
}
