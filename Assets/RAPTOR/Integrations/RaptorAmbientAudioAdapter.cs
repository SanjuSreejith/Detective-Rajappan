using UnityEngine;

namespace RAPTOR.Integrations
{
    /// <summary>
    /// Optional zone-adaptive adapter for localized ambient <see cref="AudioSource"/> emitters
    /// (e.g., room ambience, ticking props, machinery hum). Never attach to global BGM, player footsteps,
    /// or dialogue/puzzle SFX. Restores exact pre-RAPTOR volume and playback state when disabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaptorAmbientAudioAdapter : MonoBehaviour, IRaptorZoneWorkload
    {
        [Header("Zone & Audio Reference")]
        [SerializeField]
        private RaptorHouseholdRoomZoneAdapter zoneAdapter;

        [SerializeField]
        private AudioSource targetAudioSource;

        [Header("Tier Scaling")]
        [Range(0f, 1f)]
        [SerializeField]
        private float reducedVolumeScale = 0.85f;

        [Range(0f, 1f)]
        [SerializeField]
        private float lightweightVolumeScale = 0.45f;

        [SerializeField]
        private bool pauseWhenDormant = true;

        [Header("Safety Override")]
        [SerializeField]
        private bool forceFullExecution;

        private IRaptorZone explicitZoneOverride;
        private RaptorRuntime boundRuntime;
        private RaptorZoneWorkloadHandle workloadHandle = RaptorZoneWorkloadHandle.Invalid;
        private bool registered;

        private bool baselineCaptured;
        private float originalVolume;
        private bool originalMute;
        private bool originalEnabled;
        private bool wasPlayingOnCapture;

        public bool ForceFullExecution
        {
            get => forceFullExecution;
            set => forceFullExecution = value;
        }

        public RaptorSimulationTier LastAppliedTier { get; private set; } = RaptorSimulationTier.Full;

        public string WorkloadName => gameObject.name + ".AmbientAudio";
        public bool IsWorkloadValid => this != null && gameObject != null && isActiveAndEnabled && targetAudioSource != null;
        public IRaptorZone TargetZone => explicitZoneOverride ?? zoneAdapter;
        public RaptorWorkloadPriority BasePriority => RaptorWorkloadPriority.Low;
        public IRaptorWorkload ScheduledWorkload => null;

        private void Awake()
        {
            ResolveAndCaptureBaseline();
        }

        private void OnEnable()
        {
            ResolveAndCaptureBaseline();
            TryBindAndRegister(RaptorRuntime.Instance);
        }

        private void Start()
        {
            if (!registered && RaptorRuntime.Instance != null)
                TryBindAndRegister(RaptorRuntime.Instance);
        }

        private void OnDisable()
        {
            UnregisterFromRuntime();
        }

        private void OnDestroy()
        {
            UnregisterFromRuntime();
        }

        public void SetZone(IRaptorZone zone)
        {
            explicitZoneOverride = zone;
        }

        public bool TryBindAndRegister(RaptorRuntime runtime)
        {
            if (runtime == null)
                return false;

            ResolveAndCaptureBaseline();
            if (!IsWorkloadValid)
                return false;

            if (registered && boundRuntime == runtime && runtime.Zones != null && runtime.Zones.IsWorkloadHandleValid(workloadHandle))
                return true;

            UnregisterFromRuntime();

            boundRuntime = runtime;
            if (runtime.StateRegistry != null && targetAudioSource != null)
                runtime.StateRegistry.CaptureBehaviour(targetAudioSource);

            workloadHandle = runtime.RegisterZoneWorkload(this, explicitZoneOverride);
            registered = workloadHandle.IsValid;
            return registered;
        }

        public void UnregisterFromRuntime()
        {
            if (registered && boundRuntime != null && workloadHandle.IsValid)
                boundRuntime.UnregisterZoneWorkload(workloadHandle);
            else
                RestoreOriginalState();

            registered = false;
            workloadHandle = RaptorZoneWorkloadHandle.Invalid;
            boundRuntime = null;
        }

        public void ApplyZoneSimulationState(
            RaptorZoneRelevanceState zoneState,
            RaptorSimulationTier assignedTier,
            float relevanceScore)
        {
            LastAppliedTier = assignedTier;
            if (!baselineCaptured || targetAudioSource == null || !originalEnabled)
                return;

            switch (assignedTier)
            {
                case RaptorSimulationTier.Full:
                    RestoreOriginalState();
                    return;

                case RaptorSimulationTier.Reduced:
                    ApplyScaledVolume(reducedVolumeScale, pauseAudio: false);
                    return;

                case RaptorSimulationTier.Lightweight:
                    ApplyScaledVolume(lightweightVolumeScale, pauseAudio: false);
                    return;

                case RaptorSimulationTier.Dormant:
                default:
                    ApplyScaledVolume(0f, pauseAudio: pauseWhenDormant);
                    return;
            }
        }

        public void RestoreOriginalState()
        {
            LastAppliedTier = RaptorSimulationTier.Full;
            if (!baselineCaptured || targetAudioSource == null)
                return;

            targetAudioSource.enabled = originalEnabled;
            targetAudioSource.mute = originalMute;
            targetAudioSource.volume = originalVolume;

            if (originalEnabled && wasPlayingOnCapture && !targetAudioSource.isPlaying)
                targetAudioSource.UnPause();
        }

        private void ApplyScaledVolume(float multiplier, bool pauseAudio)
        {
            if (pauseAudio)
            {
                targetAudioSource.volume = 0f;
                if (targetAudioSource.isPlaying)
                    targetAudioSource.Pause();
            }
            else
            {
                if (wasPlayingOnCapture && !targetAudioSource.isPlaying)
                    targetAudioSource.UnPause();

                targetAudioSource.mute = originalMute;
                targetAudioSource.volume = originalVolume * Mathf.Clamp01(multiplier);
            }
        }

        private void ResolveAndCaptureBaseline()
        {
            if (zoneAdapter == null)
                zoneAdapter = GetComponentInParent<RaptorHouseholdRoomZoneAdapter>();

            if (targetAudioSource == null)
                targetAudioSource = GetComponent<AudioSource>();

            if (baselineCaptured || targetAudioSource == null)
                return;

            originalEnabled = targetAudioSource.enabled;
            originalVolume = targetAudioSource.volume;
            originalMute = targetAudioSource.mute;
            wasPlayingOnCapture = targetAudioSource.isPlaying || targetAudioSource.playOnAwake;
            baselineCaptured = true;
        }
    }
}
