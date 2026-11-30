using UnityEngine;

namespace RAPTOR.Integrations
{
    /// <summary>
    /// Optional zone-adaptive adapter for purely decorative environmental <see cref="Animator"/> props
    /// (e.g., ceiling fans, swaying curtains, ticking pendulum clocks). Never attach to NPCs or Player.
    /// Restores exact original enabled, speed, and cullingMode values on restore or RAPTOR disable.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaptorAmbientAnimatorAdapter : MonoBehaviour, IRaptorZoneWorkload
    {
        [Header("Zone & Animator Reference")]
        [SerializeField]
        private RaptorHouseholdRoomZoneAdapter zoneAdapter;

        [SerializeField]
        private Animator targetAnimator;

        [Header("Tier Scaling")]
        [Range(0f, 1f)]
        [SerializeField]
        private float reducedSpeedScale = 0.75f;

        [Range(0f, 1f)]
        [SerializeField]
        private float lightweightSpeedScale = 0.4f;

        [SerializeField]
        private bool disableAnimatorInDormant = true;

        [Header("Safety Override")]
        [SerializeField]
        private bool forceFullExecution;

        private IRaptorZone explicitZoneOverride;
        private RaptorRuntime boundRuntime;
        private RaptorZoneWorkloadHandle workloadHandle = RaptorZoneWorkloadHandle.Invalid;
        private bool registered;

        private bool baselineCaptured;
        private bool originalEnabled;
        private float originalSpeed;
        private AnimatorCullingMode originalCullingMode;

        public bool ForceFullExecution
        {
            get => forceFullExecution;
            set => forceFullExecution = value;
        }

        public RaptorSimulationTier LastAppliedTier { get; private set; } = RaptorSimulationTier.Full;

        public string WorkloadName => gameObject.name + ".AmbientAnimator";
        public bool IsWorkloadValid => this != null && gameObject != null && isActiveAndEnabled && targetAnimator != null;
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
            if (runtime.StateRegistry != null && targetAnimator != null)
                runtime.StateRegistry.CaptureBehaviour(targetAnimator);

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
            if (!baselineCaptured || targetAnimator == null || !originalEnabled)
                return;

            switch (assignedTier)
            {
                case RaptorSimulationTier.Full:
                    RestoreOriginalState();
                    return;

                case RaptorSimulationTier.Reduced:
                    targetAnimator.enabled = true;
                    targetAnimator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    targetAnimator.speed = originalSpeed * Mathf.Clamp01(reducedSpeedScale);
                    return;

                case RaptorSimulationTier.Lightweight:
                    targetAnimator.enabled = true;
                    targetAnimator.cullingMode = AnimatorCullingMode.CullCompletely;
                    targetAnimator.speed = originalSpeed * Mathf.Clamp01(lightweightSpeedScale);
                    return;

                case RaptorSimulationTier.Dormant:
                default:
                    targetAnimator.cullingMode = AnimatorCullingMode.CullCompletely;
                    targetAnimator.enabled = !disableAnimatorInDormant;
                    if (!disableAnimatorInDormant)
                        targetAnimator.speed = 0f;
                    return;
            }
        }

        public void RestoreOriginalState()
        {
            LastAppliedTier = RaptorSimulationTier.Full;
            if (!baselineCaptured || targetAnimator == null)
                return;

            targetAnimator.enabled = originalEnabled;
            targetAnimator.speed = originalSpeed;
            targetAnimator.cullingMode = originalCullingMode;
        }

        private void ResolveAndCaptureBaseline()
        {
            if (zoneAdapter == null)
                zoneAdapter = GetComponentInParent<RaptorHouseholdRoomZoneAdapter>();

            if (targetAnimator == null)
                targetAnimator = GetComponent<Animator>();

            if (baselineCaptured || targetAnimator == null)
                return;

            originalEnabled = targetAnimator.enabled;
            originalSpeed = targetAnimator.speed;
            originalCullingMode = targetAnimator.cullingMode;
            baselineCaptured = true;
        }
    }
}
