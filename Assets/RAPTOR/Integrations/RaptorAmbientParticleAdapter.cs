using UnityEngine;

namespace RAPTOR.Integrations
{
    /// <summary>
    /// Optional zone-adaptive adapter for purely decorative ambient <see cref="ParticleSystem"/> instances.
    /// Scales emission rates or pauses emission in Distant zones while capturing and guaranteeing exact
    /// pre-RAPTOR state restoration via <see cref="RaptorStateRegistry"/> and <see cref="RestoreOriginalState"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaptorAmbientParticleAdapter : MonoBehaviour, IRaptorZoneWorkload
    {
        private struct ParticleBaseline
        {
            public ParticleSystem ps;
            public bool originalEmissionEnabled;
            public float originalRateOverTimeMultiplier;
            public float originalRateOverDistanceMultiplier;
            public bool wasPlaying;
            public bool wasPaused;
            public bool captured;
        }

        [Header("Zone Binding")]
        [SerializeField]
        private RaptorHouseholdRoomZoneAdapter zoneAdapter;

        [Header("Target Decorative Particles")]
        [SerializeField]
        private ParticleSystem[] targetParticles;

        [SerializeField]
        private bool autoCollectChildParticles = true;

        [Header("Tier Scaling")]
        [Range(0f, 1f)]
        [SerializeField]
        private float reducedEmissionScale = 0.6f;

        [Range(0f, 1f)]
        [SerializeField]
        private float lightweightEmissionScale = 0.25f;

        [SerializeField]
        private bool pauseInDormant = true;

        [Header("Safety Override")]
        [SerializeField]
        private bool forceFullExecution;

        private ParticleBaseline[] baselines;
        private IRaptorZone explicitZoneOverride;
        private RaptorRuntime boundRuntime;
        private RaptorZoneWorkloadHandle workloadHandle = RaptorZoneWorkloadHandle.Invalid;
        private bool registered;

        public bool ForceFullExecution
        {
            get => forceFullExecution;
            set => forceFullExecution = value;
        }

        public RaptorSimulationTier LastAppliedTier { get; private set; } = RaptorSimulationTier.Full;

        public string WorkloadName => gameObject.name + ".AmbientParticles";
        public bool IsWorkloadValid => this != null && gameObject != null && isActiveAndEnabled;
        public IRaptorZone TargetZone => explicitZoneOverride ?? zoneAdapter;
        public RaptorWorkloadPriority BasePriority => RaptorWorkloadPriority.Low;
        public IRaptorWorkload ScheduledWorkload => null;

        private void Awake()
        {
            ResolveReferencesAndCapture();
        }

        private void OnEnable()
        {
            ResolveReferencesAndCapture();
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

        public void SetParticles(ParticleSystem[] particles)
        {
            targetParticles = particles;
            baselines = null;
            CaptureBaselines();
        }

        public bool TryBindAndRegister(RaptorRuntime runtime)
        {
            if (runtime == null)
                return false;

            ResolveReferencesAndCapture();
            if (!IsWorkloadValid)
                return false;

            if (registered && boundRuntime == runtime && runtime.Zones != null && runtime.Zones.IsWorkloadHandleValid(workloadHandle))
                return true;

            UnregisterFromRuntime();

            boundRuntime = runtime;
            if (baselines != null && runtime.StateRegistry != null)
            {
                for (int i = 0; i < baselines.Length; i++)
                {
                    if (baselines[i].ps != null)
                        runtime.StateRegistry.CaptureParticleSystem(baselines[i].ps);
                }
            }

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
            if (baselines == null || baselines.Length == 0)
                return;

            switch (assignedTier)
            {
                case RaptorSimulationTier.Full:
                    RestoreOriginalState();
                    return;

                case RaptorSimulationTier.Reduced:
                    ApplyScale(reducedEmissionScale, pauseSystem: false);
                    return;

                case RaptorSimulationTier.Lightweight:
                    ApplyScale(lightweightEmissionScale, pauseSystem: false);
                    return;

                case RaptorSimulationTier.Dormant:
                default:
                    ApplyScale(0f, pauseSystem: pauseInDormant);
                    return;
            }
        }

        public void RestoreOriginalState()
        {
            LastAppliedTier = RaptorSimulationTier.Full;
            if (baselines == null)
                return;

            for (int i = 0; i < baselines.Length; i++)
            {
                ref ParticleBaseline b = ref baselines[i];
                if (!b.captured || b.ps == null)
                    continue;

                ParticleSystem.EmissionModule emission = b.ps.emission;
                emission.enabled = b.originalEmissionEnabled;
                emission.rateOverTimeMultiplier = b.originalRateOverTimeMultiplier;
                emission.rateOverDistanceMultiplier = b.originalRateOverDistanceMultiplier;

                if (b.wasPlaying)
                {
                    if (!b.ps.isPlaying)
                        b.ps.Play(true);
                }
                else if (b.wasPaused)
                {
                    if (!b.ps.isPaused)
                        b.ps.Pause(true);
                }
                else if (b.ps.isPlaying || b.ps.isPaused)
                {
                    b.ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        private void ApplyScale(float multiplier, bool pauseSystem)
        {
            float clamped = Mathf.Clamp01(multiplier);
            for (int i = 0; i < baselines.Length; i++)
            {
                ref ParticleBaseline b = ref baselines[i];
                if (!b.captured || b.ps == null)
                    continue;

                ParticleSystem.EmissionModule emission = b.ps.emission;
                if (pauseSystem)
                {
                    emission.enabled = false;
                    if (b.ps.isPlaying)
                        b.ps.Pause(true);
                }
                else
                {
                    emission.enabled = b.originalEmissionEnabled;
                    emission.rateOverTimeMultiplier = b.originalRateOverTimeMultiplier * clamped;
                    emission.rateOverDistanceMultiplier = b.originalRateOverDistanceMultiplier * clamped;

                    if (b.wasPlaying && !b.ps.isPlaying)
                        b.ps.Play(true);
                }
            }
        }

        private void ResolveReferencesAndCapture()
        {
            if (zoneAdapter == null)
                zoneAdapter = GetComponentInParent<RaptorHouseholdRoomZoneAdapter>();

            if ((targetParticles == null || targetParticles.Length == 0) && autoCollectChildParticles)
                targetParticles = GetComponentsInChildren<ParticleSystem>(true);

            CaptureBaselines();
        }

        private void CaptureBaselines()
        {
            if (targetParticles == null || targetParticles.Length == 0)
            {
                baselines = null;
                return;
            }

            if (baselines != null && baselines.Length == targetParticles.Length)
                return;

            baselines = new ParticleBaseline[targetParticles.Length];
            for (int i = 0; i < targetParticles.Length; i++)
            {
                ParticleSystem ps = targetParticles[i];
                if (ps == null)
                    continue;

                ParticleSystem.EmissionModule emission = ps.emission;
                baselines[i] = new ParticleBaseline
                {
                    ps = ps,
                    originalEmissionEnabled = emission.enabled,
                    originalRateOverTimeMultiplier = emission.rateOverTimeMultiplier,
                    originalRateOverDistanceMultiplier = emission.rateOverDistanceMultiplier,
                    wasPlaying = ps.isPlaying,
                    wasPaused = ps.isPaused,
                    captured = true
                };
            }
        }
    }
}
