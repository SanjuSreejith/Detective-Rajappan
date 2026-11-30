using UnityEngine;

namespace RAPTOR.Integrations
{
    /// <summary>
    /// Optional zone-adaptive adapter for world-space <see cref="FloatingThought"/> decorative bobbing
    /// and camera billboard updates without modifying <see cref="FloatingThought"/> itself.
    /// Respects NPC encounter/alert safety: forces Full whenever an optional linked
    /// <see cref="RaptorResidentSafetyAdapter"/> is in ForceFullSimulation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaptorFloatingThoughtAdapter : MonoBehaviour, IRaptorZoneWorkload, IRaptorWorkload
    {
        [Header("References")]
        [SerializeField]
        private RaptorHouseholdRoomZoneAdapter zoneAdapter;

        [SerializeField]
        private FloatingThought floatingThought;

        [SerializeField]
        private RaptorResidentSafetyAdapter residentSafety;

        [Header("Safety Override")]
        [SerializeField]
        private bool forceFullExecution;

        private IRaptorZone explicitZoneOverride;
        private RaptorRuntime boundRuntime;
        private RaptorZoneWorkloadHandle workloadHandle = RaptorZoneWorkloadHandle.Invalid;
        private bool registered;

        private bool baselineCaptured;
        private bool originalEnabled;
        private Vector3 originalLocalPosition;
        private Quaternion originalLocalRotation;
        private float scheduledPhase;

        public bool ForceFullExecution
        {
            get
            {
                if (forceFullExecution)
                    return true;

                return residentSafety != null && residentSafety.ForceFullSimulation;
            }
            set => forceFullExecution = value;
        }

        public RaptorSimulationTier LastAppliedTier { get; private set; } = RaptorSimulationTier.Full;

        public string WorkloadName => gameObject.name + ".FloatingThought";
        public bool IsWorkloadValid => this != null && gameObject != null && isActiveAndEnabled && floatingThought != null;
        public IRaptorZone TargetZone => explicitZoneOverride ?? zoneAdapter;
        public RaptorWorkloadPriority BasePriority => RaptorWorkloadPriority.Low;
        public IRaptorWorkload ScheduledWorkload => this;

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
            if (runtime.StateRegistry != null && floatingThought != null)
                runtime.StateRegistry.CaptureBehaviour(floatingThought);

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
            if (!baselineCaptured || floatingThought == null || !originalEnabled)
                return;

            // Keep native LateUpdate active in Full tier; scheduler takes over in Reduced/Lightweight;
            // pause in Dormant when unseen/distant.
            floatingThought.enabled = assignedTier == RaptorSimulationTier.Full;
        }

        public void ExecuteWorkload(float elapsedSinceLastRun)
        {
            if (!baselineCaptured || !originalEnabled || floatingThought == null)
                return;

            if (LastAppliedTier != RaptorSimulationTier.Reduced &&
                LastAppliedTier != RaptorSimulationTier.Lightweight)
                return;

            scheduledPhase += Mathf.Max(0f, elapsedSinceLastRun) * floatingThought.floatSpeed;
            Vector3 pos = originalLocalPosition;
            pos.y += Mathf.Sin(scheduledPhase) * floatingThought.floatAmount;
            Transform ftTransform = floatingThought.transform;
            ftTransform.localPosition = pos;

            Camera cam = floatingThought.targetCamera != null ? floatingThought.targetCamera : Camera.main;
            if (cam != null)
                ftTransform.rotation = Quaternion.LookRotation(ftTransform.position - cam.transform.position);
        }

        public void RestoreOriginalState()
        {
            LastAppliedTier = RaptorSimulationTier.Full;
            if (!baselineCaptured || floatingThought == null)
                return;

            floatingThought.enabled = originalEnabled;
            floatingThought.transform.localPosition = originalLocalPosition;
            floatingThought.transform.localRotation = originalLocalRotation;
        }

        private void ResolveAndCaptureBaseline()
        {
            if (zoneAdapter == null)
                zoneAdapter = GetComponentInParent<RaptorHouseholdRoomZoneAdapter>();

            if (residentSafety == null)
                residentSafety = GetComponentInParent<RaptorResidentSafetyAdapter>();

            if (floatingThought == null)
                floatingThought = GetComponent<FloatingThought>();

            if (baselineCaptured || floatingThought == null)
                return;

            originalEnabled = floatingThought.enabled;
            originalLocalPosition = floatingThought.transform.localPosition;
            originalLocalRotation = floatingThought.transform.localRotation;
            baselineCaptured = true;
        }
    }
}
