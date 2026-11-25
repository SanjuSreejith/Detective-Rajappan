using UnityEngine;

namespace RAPTOR.Integrations
{
    /// <summary>
    /// Optional zone-adaptive adapter for decorative <see cref="FlickeringLight"/> components.
    /// Moves decorative flicker off per-frame <c>Update()</c> onto RAPTOR's budgeted scheduler
    /// in Reduced/Lightweight rooms and pauses cosmetic jitter in Dormant rooms, while leaving
    /// <see cref="Light.enabled"/> untouched so interactive <see cref="LightSwitch"/> controls remain intact.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaptorFlickeringLightAdapter : MonoBehaviour, IRaptorZoneWorkload, IRaptorWorkload
    {
        [Header("Zone & Light References")]
        [SerializeField]
        private RaptorHouseholdRoomZoneAdapter zoneAdapter;

        [SerializeField]
        private FlickeringLight flickeringLight;

        [Header("Safety Override")]
        [SerializeField]
        private bool forceFullExecution;

        private IRaptorZone explicitZoneOverride;
        private RaptorRuntime boundRuntime;
        private RaptorZoneWorkloadHandle workloadHandle = RaptorZoneWorkloadHandle.Invalid;
        private bool registered;

        private bool baselineCaptured;
        private bool originalScriptEnabled;
        private Light cachedTargetLight;
        private float originalIntensity;

        public bool ForceFullExecution
        {
            get => forceFullExecution;
            set => forceFullExecution = value;
        }

        public RaptorSimulationTier LastAppliedTier { get; private set; } = RaptorSimulationTier.Full;

        public string WorkloadName => gameObject.name + ".FlickeringLight";
        public bool IsWorkloadValid => this != null && gameObject != null && isActiveAndEnabled && flickeringLight != null;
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

        public void SetFlickeringLight(FlickeringLight lightScript)
        {
            flickeringLight = lightScript;
            baselineCaptured = false;
            ResolveAndCaptureBaseline();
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
            if (runtime.StateRegistry != null && flickeringLight != null)
                runtime.StateRegistry.CaptureBehaviour(flickeringLight);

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
            if (!baselineCaptured || flickeringLight == null)
                return;

            // Respect designer-disabled flickering scripts; never forcibly enable them.
            if (!originalScriptEnabled)
                return;

            if (assignedTier == RaptorSimulationTier.Full)
            {
                flickeringLight.enabled = true;
                return;
            }

            // In Reduced/Lightweight, scheduler drives decorative flicker cadence via ExecuteWorkload;
            // in Dormant, settle intensity cleanly at midpoint without disabling Light.enabled.
            flickeringLight.enabled = false;
            if (assignedTier == RaptorSimulationTier.Dormant)
            {
                Light targetLight = ResolveLight();
                if (targetLight != null)
                    targetLight.intensity = (flickeringLight.minIntensity + flickeringLight.maxIntensity) * 0.5f;
            }
        }

        public void ExecuteWorkload(float elapsedSinceLastRun)
        {
            if (!baselineCaptured || !originalScriptEnabled || flickeringLight == null)
                return;

            if (LastAppliedTier != RaptorSimulationTier.Reduced &&
                LastAppliedTier != RaptorSimulationTier.Lightweight)
                return;

            Light targetLight = ResolveLight();
            if (targetLight == null || !targetLight.enabled)
                return;

            targetLight.intensity = Random.Range(flickeringLight.minIntensity, flickeringLight.maxIntensity);
        }

        public void RestoreOriginalState()
        {
            LastAppliedTier = RaptorSimulationTier.Full;
            if (!baselineCaptured)
                return;

            if (flickeringLight != null)
                flickeringLight.enabled = originalScriptEnabled;

            Light targetLight = ResolveLight();
            if (targetLight != null)
                targetLight.intensity = originalIntensity;
        }

        private void ResolveAndCaptureBaseline()
        {
            if (zoneAdapter == null)
                zoneAdapter = GetComponentInParent<RaptorHouseholdRoomZoneAdapter>();

            if (flickeringLight == null)
                flickeringLight = GetComponent<FlickeringLight>();

            if (baselineCaptured || flickeringLight == null)
                return;

            originalScriptEnabled = flickeringLight.enabled;
            Light targetLight = ResolveLight();
            originalIntensity = targetLight != null ? targetLight.intensity : 1f;
            baselineCaptured = true;
        }

        private Light ResolveLight()
        {
            if (cachedTargetLight == null && flickeringLight != null)
            {
                cachedTargetLight = flickeringLight.targetLight != null
                    ? flickeringLight.targetLight
                    : flickeringLight.GetComponent<Light>();
            }
            return cachedTargetLight;
        }
    }
}
