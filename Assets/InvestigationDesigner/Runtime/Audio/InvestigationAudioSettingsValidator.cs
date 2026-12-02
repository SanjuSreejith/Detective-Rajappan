using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    public enum AudioValidationSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    public struct AudioValidationIssue
    {
        public AudioValidationSeverity severity;
        public string code;
        public string field;
        public string message;
        public string suggestedFix;
    }

    /// <summary>
    /// Validates InvestigationAudioSettingsSO without treating optional AudioClips as fatal errors.
    /// </summary>
    public static class InvestigationAudioSettingsValidator
    {
        public static List<AudioValidationIssue> Validate(InvestigationAudioSettingsSO settings)
        {
            var issues = new List<AudioValidationIssue>();
            if (settings == null)
            {
                issues.Add(new AudioValidationIssue
                {
                    severity = AudioValidationSeverity.Error,
                    code = "MISSING_SETTINGS_DATA",
                    field = "InvestigationAudioSettingsSO",
                    message = "No InvestigationAudioSettingsSO asset is assigned or loaded.",
                    suggestedFix = "Create or assign an InvestigationAudioSettingsSO in Settings."
                });
                return issues;
            }

            if (settings.settingsVersion <= 0 || settings.settingsVersion > InvestigationAudioSettingsSO.CurrentSettingsVersion)
            {
                issues.Add(new AudioValidationIssue
                {
                    severity = AudioValidationSeverity.Warning,
                    code = "INVALID_SETTINGS_VERSION",
                    field = "settingsVersion",
                    message = $"Settings version {settings.settingsVersion} differs from expected v{InvestigationAudioSettingsSO.CurrentSettingsVersion}.",
                    suggestedFix = "Reset or upgrade settings to the current schema version."
                });
            }

            CheckVolume(issues, "masterVolume", settings.masterVolume);
            CheckVolume(issues, "voiceVolume", settings.voiceVolume);
            CheckVolume(issues, "soundEffectsVolume", settings.soundEffectsVolume);
            CheckVolume(issues, "dialogueVolume", settings.dialogueVolume);
            CheckVolume(issues, "reactionDefaultVolume", settings.reactionDefaultVolume);
            CheckVolume(issues, "idleDialogueDefaultVolume", settings.idleDialogueDefaultVolume);

            if (!settings.enableAudio)
            {
                issues.Add(new AudioValidationIssue
                {
                    severity = AudioValidationSeverity.Info,
                    code = "AUDIO_GLOBALLY_DISABLED",
                    field = "enableAudio",
                    message = "Global audio is disabled; no investigation connection or reaction audio will play.",
                    suggestedFix = "Enable 'Enable Audio' if sound playback is desired."
                });
            }
            else if (settings.muteAll)
            {
                issues.Add(new AudioValidationIssue
                {
                    severity = AudioValidationSeverity.Info,
                    code = "AUDIO_MUTED",
                    field = "muteAll",
                    message = "Mute All is active; saved volumes and clips are preserved but playback is silenced.",
                    suggestedFix = "Uncheck 'Mute All' to resume playback."
                });
            }

            ValidateCategory(issues, "correctConnection", "Correct Connection", settings.correctConnection);
            ValidateCategory(issues, "wrongConnection", "Wrong Connection", settings.wrongConnection);
            ValidateCategory(issues, "uselessConnection", "Useless Connection", settings.uselessConnection);

            if (!settings.enableReactionAudio)
            {
                issues.Add(new AudioValidationIssue
                {
                    severity = AudioValidationSeverity.Info,
                    code = "DISABLED_REACTION_AUDIO",
                    field = "enableReactionAudio",
                    message = "Dialogue reaction audio is disabled.",
                    suggestedFix = "Enable Reaction Audio in Dialogue Audio settings if voice clips should play."
                });
            }

            if (!settings.enableIdleDialogueAudio)
            {
                issues.Add(new AudioValidationIssue
                {
                    severity = AudioValidationSeverity.Info,
                    code = "DISABLED_IDLE_AUDIO",
                    field = "enableIdleDialogueAudio",
                    message = "Idle dialogue audio is disabled.",
                    suggestedFix = "Enable Idle Dialogue Audio if idle chatter clips should play."
                });
            }

            return issues;
        }

        public static bool ValidateBulkTarget(BulkAudioTarget target, out string error)
        {
            if (!System.Enum.IsDefined(typeof(BulkAudioTarget), target))
            {
                error = $"Invalid bulk assignment target ({(int)target}).";
                return false;
            }
            error = "";
            return true;
        }

        private static void CheckVolume(List<AudioValidationIssue> issues, string field, float val)
        {
            if (float.IsNaN(val) || val < 0f || val > 1f)
            {
                issues.Add(new AudioValidationIssue
                {
                    severity = AudioValidationSeverity.Warning,
                    code = "INVALID_VOLUME",
                    field = field,
                    message = $"Volume '{field}' ({val}) is outside [0, 1].",
                    suggestedFix = "Clamp volume between 0.0 and 1.0."
                });
            }
        }

        private static void ValidateCategory(
            List<AudioValidationIssue> issues,
            string field,
            string displayName,
            ConnectionAudioCategoryConfig cat)
        {
            if (cat == null)
            {
                issues.Add(new AudioValidationIssue
                {
                    severity = AudioValidationSeverity.Warning,
                    code = "MISSING_CATEGORY_CONFIG",
                    field = field,
                    message = $"{displayName} category config is null.",
                    suggestedFix = "Reset settings or reinitialize the category."
                });
                return;
            }

            CheckVolume(issues, $"{field}.volume", cat.volume);

            if (!cat.enabled)
            {
                issues.Add(new AudioValidationIssue
                {
                    severity = AudioValidationSeverity.Info,
                    code = "DISABLED_AUDIO_CATEGORY",
                    field = $"{field}.enabled",
                    message = $"{displayName} audio category is disabled.",
                    suggestedFix = $"Enable '{displayName}' if this outcome should play audio."
                });
            }
            else if (cat.clip == null)
            {
                // Missing clips are non-fatal warnings so optional audio never blocks validation
                issues.Add(new AudioValidationIssue
                {
                    severity = AudioValidationSeverity.Warning,
                    code = "MISSING_AUDIO_CLIP",
                    field = $"{field}.clip",
                    message = $"{displayName} has no AudioClip assigned (will use legacy AudioSource or stay silent).",
                    suggestedFix = $"Assign an AudioClip to '{displayName}' or use Bulk Assignment."
                });
            }
        }
    }
}
