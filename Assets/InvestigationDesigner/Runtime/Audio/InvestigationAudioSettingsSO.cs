using System;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    public enum ConnectionOutcomeType
    {
        Correct = 0,
        Wrong = 1,
        Useless = 2
    }

    public enum BulkAudioTarget
    {
        AllConnectionOutcomes = 0,
        CorrectAndWrong = 1,
        CorrectAndUseless = 2,
        WrongAndUseless = 3
    }

    [Serializable]
    public class ConnectionAudioCategoryConfig
    {
        public bool enabled = true;
        public AudioClip clip;
        [Range(0f, 1f)]
        public float volume = 1f;
    }

    /// <summary>
    /// Centralized persistent audio &amp; investigation settings asset.
    /// Stores independent connection audio categories (Correct, Wrong, Useless),
    /// general master/category volumes, and dialogue/idle audio preferences.
    /// </summary>
    [CreateAssetMenu(fileName = "InvestigationAudioSettings", menuName = "Investigation Designer/Audio Settings")]
    public class InvestigationAudioSettingsSO : ScriptableObject
    {
        public const int CurrentSettingsVersion = 1;

        [Header("Versioning")]
        public int settingsVersion = CurrentSettingsVersion;

        [Header("General Audio Settings")]
        public bool enableAudio = true;
        public bool muteAll = false;
        [Range(0f, 1f)] public float masterVolume = 1f;
        [Range(0f, 1f)] public float voiceVolume = 1f;
        [Range(0f, 1f)] public float soundEffectsVolume = 1f;
        [Range(0f, 1f)] public float dialogueVolume = 1f;

        [Header("Connection Audio Settings (Independent Categories)")]
        public ConnectionAudioCategoryConfig correctConnection = new ConnectionAudioCategoryConfig();
        public ConnectionAudioCategoryConfig wrongConnection = new ConnectionAudioCategoryConfig();
        public ConnectionAudioCategoryConfig uselessConnection = new ConnectionAudioCategoryConfig();

        [Header("Dialogue Audio Settings")]
        public bool enableReactionAudio = true;
        [Range(0f, 1f)] public float reactionDefaultVolume = 1f;
        public AudioClip defaultReactionClip;

        public bool enableIdleDialogueAudio = true;
        [Range(0f, 1f)] public float idleDialogueDefaultVolume = 0.85f;
        public AudioClip defaultIdleClip;

        /// <summary>
        /// Copies the selected AudioClip reference independently into each targeted category.
        /// Never creates shared references or permanent links between categories.
        /// </summary>
        public void ApplyBulkConnectionAudio(AudioClip clip, BulkAudioTarget target)
        {
            EnsureCategoryObjects();
            switch (target)
            {
                case BulkAudioTarget.AllConnectionOutcomes:
                    correctConnection.clip = clip;
                    wrongConnection.clip = clip;
                    uselessConnection.clip = clip;
                    break;
                case BulkAudioTarget.CorrectAndWrong:
                    correctConnection.clip = clip;
                    wrongConnection.clip = clip;
                    break;
                case BulkAudioTarget.CorrectAndUseless:
                    correctConnection.clip = clip;
                    uselessConnection.clip = clip;
                    break;
                case BulkAudioTarget.WrongAndUseless:
                    wrongConnection.clip = clip;
                    uselessConnection.clip = clip;
                    break;
            }
        }

        public ConnectionAudioCategoryConfig GetConnectionCategory(ConnectionOutcomeType outcome)
        {
            EnsureCategoryObjects();
            switch (outcome)
            {
                case ConnectionOutcomeType.Correct: return correctConnection;
                case ConnectionOutcomeType.Useless: return uselessConnection;
                case ConnectionOutcomeType.Wrong:
                default:
                    return wrongConnection;
            }
        }

        public void ClampAllVolumes()
        {
            masterVolume = Mathf.Clamp01(masterVolume);
            voiceVolume = Mathf.Clamp01(voiceVolume);
            soundEffectsVolume = Mathf.Clamp01(soundEffectsVolume);
            dialogueVolume = Mathf.Clamp01(dialogueVolume);
            reactionDefaultVolume = Mathf.Clamp01(reactionDefaultVolume);
            idleDialogueDefaultVolume = Mathf.Clamp01(idleDialogueDefaultVolume);

            EnsureCategoryObjects();
            correctConnection.volume = Mathf.Clamp01(correctConnection.volume);
            wrongConnection.volume = Mathf.Clamp01(wrongConnection.volume);
            uselessConnection.volume = Mathf.Clamp01(uselessConnection.volume);
        }

        public void ResetToDefaults()
        {
            settingsVersion = CurrentSettingsVersion;
            enableAudio = true;
            muteAll = false;
            masterVolume = 1f;
            voiceVolume = 1f;
            soundEffectsVolume = 1f;
            dialogueVolume = 1f;

            correctConnection = new ConnectionAudioCategoryConfig { enabled = true, clip = null, volume = 1f };
            wrongConnection = new ConnectionAudioCategoryConfig { enabled = true, clip = null, volume = 1f };
            uselessConnection = new ConnectionAudioCategoryConfig { enabled = true, clip = null, volume = 1f };

            enableReactionAudio = true;
            reactionDefaultVolume = 1f;
            defaultReactionClip = null;

            enableIdleDialogueAudio = true;
            idleDialogueDefaultVolume = 0.85f;
            defaultIdleClip = null;
        }

        private void OnValidate()
        {
            EnsureCategoryObjects();
            ClampAllVolumes();
        }

        private void EnsureCategoryObjects()
        {
            if (correctConnection == null) correctConnection = new ConnectionAudioCategoryConfig();
            if (wrongConnection == null) wrongConnection = new ConnectionAudioCategoryConfig();
            if (uselessConnection == null) uselessConnection = new ConnectionAudioCategoryConfig();
        }
    }
}
