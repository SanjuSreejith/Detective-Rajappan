using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    public struct ResolvedAudioPlayback
    {
        public bool shouldPlay;
        public AudioClip clip;
        public float volume;
        public string reason;
    }

    /// <summary>
    /// Centralized runtime audio resolver reading InvestigationAudioSettingsSO.
    /// Does not create competing AudioManagers; instead resolves clip + effective volume
    /// for DetectiveGameManager and DialoguePlaybackAdapter.
    /// </summary>
    public static class InvestigationAudioSettingsService
    {
        private static InvestigationAudioSettingsSO activeSettings;

        public static InvestigationAudioSettingsSO ActiveSettings
        {
            get => activeSettings;
            set => activeSettings = value;
        }

        public static ResolvedAudioPlayback ResolveConnectionAudio(
            InvestigationAudioSettingsSO settings,
            ConnectionOutcomeType outcome,
            AudioClip legacyFallbackClip = null)
        {
            // Legacy fallback when no settings asset is configured
            if (settings == null)
            {
                return new ResolvedAudioPlayback
                {
                    shouldPlay = legacyFallbackClip != null,
                    clip = legacyFallbackClip,
                    volume = 1f,
                    reason = legacyFallbackClip != null ? "LegacyFallbackClip" : "NoClip"
                };
            }

            if (!settings.enableAudio || settings.muteAll)
            {
                return new ResolvedAudioPlayback
                {
                    shouldPlay = false,
                    clip = null,
                    volume = 0f,
                    reason = settings.muteAll ? "MutedAll" : "AudioDisabled"
                };
            }

            var cat = settings.GetConnectionCategory(outcome);
            if (cat == null || !cat.enabled)
            {
                return new ResolvedAudioPlayback
                {
                    shouldPlay = false,
                    clip = null,
                    volume = 0f,
                    reason = $"CategoryDisabled:{outcome}"
                };
            }

            AudioClip chosenClip = cat.clip != null ? cat.clip : legacyFallbackClip;
            if (chosenClip == null)
            {
                return new ResolvedAudioPlayback
                {
                    shouldPlay = false,
                    clip = null,
                    volume = 0f,
                    reason = $"MissingClip:{outcome}"
                };
            }

            float effVol = Mathf.Clamp01(settings.masterVolume)
                         * Mathf.Clamp01(settings.soundEffectsVolume)
                         * Mathf.Clamp01(cat.volume);

            return new ResolvedAudioPlayback
            {
                shouldPlay = effVol > 0f,
                clip = chosenClip,
                volume = effVol,
                reason = effVol > 0f ? "Resolved" : "ZeroVolume"
            };
        }

        public static ResolvedAudioPlayback ResolveDialogueAudio(
            InvestigationAudioSettingsSO settings,
            AudioClip entryClip,
            bool isIdleDialogue)
        {
            if (settings == null)
            {
                return new ResolvedAudioPlayback
                {
                    shouldPlay = entryClip != null,
                    clip = entryClip,
                    volume = 1f,
                    reason = entryClip != null ? "LegacyEntryClip" : "NoClip"
                };
            }

            if (!settings.enableAudio || settings.muteAll)
            {
                return new ResolvedAudioPlayback
                {
                    shouldPlay = false,
                    clip = null,
                    volume = 0f,
                    reason = settings.muteAll ? "MutedAll" : "AudioDisabled"
                };
            }

            if (isIdleDialogue && !settings.enableIdleDialogueAudio)
            {
                return new ResolvedAudioPlayback { shouldPlay = false, reason = "IdleAudioDisabled" };
            }

            if (!isIdleDialogue && !settings.enableReactionAudio)
            {
                return new ResolvedAudioPlayback { shouldPlay = false, reason = "ReactionAudioDisabled" };
            }

            AudioClip chosenClip = entryClip != null
                ? entryClip
                : (isIdleDialogue ? settings.defaultIdleClip : settings.defaultReactionClip);

            if (chosenClip == null)
            {
                return new ResolvedAudioPlayback { shouldPlay = false, reason = "NoClip" };
            }

            float categoryVol = isIdleDialogue
                ? Mathf.Clamp01(settings.idleDialogueDefaultVolume)
                : Mathf.Clamp01(settings.reactionDefaultVolume);

            // Both Voice and Dialogue category sliders govern spoken/reaction lines
            float effVol = Mathf.Clamp01(settings.masterVolume)
                         * Mathf.Clamp01(settings.dialogueVolume)
                         * Mathf.Clamp01(settings.voiceVolume)
                         * categoryVol;

            return new ResolvedAudioPlayback
            {
                shouldPlay = effVol > 0f,
                clip = chosenClip,
                volume = effVol,
                reason = effVol > 0f ? "Resolved" : "ZeroVolume"
            };
        }
    }
}
