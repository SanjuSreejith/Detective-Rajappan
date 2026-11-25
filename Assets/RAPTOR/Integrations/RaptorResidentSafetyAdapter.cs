using UnityEngine;

namespace RAPTOR.Integrations
{
    /// <summary>
    /// Optional, strictly non-invasive resident awareness adapter linking a <see cref="HouseholdResidentAI"/>
    /// to RAPTOR's adaptive and room/zone systems.
    ///
    /// Safety contract:
    /// - Never modifies or disables <see cref="HouseholdResidentAI"/>, NavMeshAgent, VisionLoop, hiding,
    ///   confrontation, caught transitions, or dialogue.
    /// - Automatically asserts <see cref="ForceFullSimulation"/> = true during any non-Routine state,
    ///   suspicion/detection, escape awareness, dialogue/Mind Space, or Current/Connected player rooms.
    /// - Only drives explicitly attached optional decorative/noncritical sub-workloads.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaptorResidentSafetyAdapter : MonoBehaviour, IRaptorAdaptiveEntity, IRaptorZoneMember
    {
        [Header("Resident & Optional Room Binding")]
        [SerializeField]
        private HouseholdResidentAI resident;

        [SerializeField]
        private RaptorHouseholdRoomZoneAdapter assignedZone;

        [Header("Optional Decorative Sub-Workloads (Never Core AI)")]
        [SerializeField]
        private MonoBehaviour[] optionalNonCriticalBehaviours;

        [Tooltip("Baseline relevance hint when the resident is peacefully patrolling a non-adjacent room.")]
        [Range(0f, 1f)]
        [SerializeField]
        private float routineBaselineRelevance = 0.45f;

        [SerializeField]
        private bool throttleOptionalBehavioursInDormant;

        private bool[] originalOptionalStates;
        private RaptorRuntime boundRuntime;
        private RaptorAdaptiveHandle adaptiveHandle = RaptorAdaptiveHandle.Invalid;
        private bool registered;

        public HouseholdResidentAI Resident => resident;
        public IRaptorZone AssignedZone => explicitZoneOverride ?? assignedZone;
        public RaptorSimulationTier CurrentAssignedTier { get; private set; } = RaptorSimulationTier.Full;
        public RaptorAdaptiveHandle AdaptiveHandle => adaptiveHandle;

        private IRaptorZone explicitZoneOverride;

        public string EntityName => resident != null ? resident.gameObject.name + ".ResidentSafety" : gameObject.name;
        public bool IsEntityValid => this != null && gameObject != null && resident != null && isActiveAndEnabled;
        public Vector3 WorldPosition => resident != null ? resident.transform.position : transform.position;
        public Vector3 VisibilityTargetPosition => WorldPosition + Vector3.up * (resident != null ? resident.playerAimHeight : 1f);
        public Transform VisibilityRootTransform => resident != null ? resident.transform : transform;
        public bool SupportsVisibilityCheck => false; // Non-invasive: do not cast extra physics rays on behalf of AI.

        public float GameplayRelevance => ForceFullSimulation ? 1f : routineBaselineRelevance;

        public bool IsInActiveInteraction
        {
            get
            {
                if (DialogueManager.Instance != null && DialogueManager.Instance.IsInDialogueOrMindSpace)
                    return true;

                return resident != null && resident.state == HouseholdResidentAI.ResidentState.CaughtPlayer;
            }
        }

        public bool IsInActiveEncounter
        {
            get
            {
                if (resident == null)
                    return false;

                return resident.state == HouseholdResidentAI.ResidentState.Confronting ||
                       resident.state == HouseholdResidentAI.ResidentState.CaughtPlayer ||
                       resident.state == HouseholdResidentAI.ResidentState.SearchingHidingSpot ||
                       resident.state == HouseholdResidentAI.ResidentState.Investigating ||
                       resident.state == HouseholdResidentAI.ResidentState.Curious ||
                       resident.state == HouseholdResidentAI.ResidentState.Conscious;
            }
        }

        public bool ForceFullSimulation
        {
            get
            {
                if (resident == null)
                    return false;

                if (resident.state != HouseholdResidentAI.ResidentState.Routine)
                    return true;

                if (resident.playerDetected ||
                    resident.suspicion > 0.01f ||
                    resident.hasLastSeenPosition ||
                    resident.HasEscapedConfrontation)
                {
                    return true;
                }

                if (DialogueManager.Instance != null && DialogueManager.Instance.IsInDialogueOrMindSpace)
                    return true;

                IRaptorZone zone = AssignedZone;
                if (zone != null)
                {
                    if (zone.ContainsPlayer || zone.ForceFullZone)
                        return true;

                    if (boundRuntime != null && boundRuntime.Zones != null &&
                        boundRuntime.Zones.TryGetZoneState(zone, out RaptorZoneRelevanceState zState, out _, out _))
                    {
                        if (zState == RaptorZoneRelevanceState.Current ||
                            zState == RaptorZoneRelevanceState.Connected)
                        {
                            return true;
                        }
                    }
                }

                return false;
            }
        }

        public IRaptorWorkload AdaptiveWorkload => null;
        public RaptorWorkloadPriority BasePriority => RaptorWorkloadPriority.High;

        private void Awake()
        {
            ResolveReferences();
            CaptureOptionalStates();
        }

        private void OnEnable()
        {
            ResolveReferences();
            CaptureOptionalStates();
            TryBindAndRegister(RaptorRuntime.Instance);
        }

        private void Start()
        {
            if (!registered && RaptorRuntime.Instance != null)
                TryBindAndRegister(RaptorRuntime.Instance);
        }

        private void OnDisable()
        {
            RestoreOptionalBehaviours();
            UnregisterFromRuntime();
        }

        private void OnDestroy()
        {
            RestoreOptionalBehaviours();
            UnregisterFromRuntime();
        }

        public void SetAssignedZone(IRaptorZone zone)
        {
            explicitZoneOverride = zone;
        }

        public bool TryBindAndRegister(RaptorRuntime runtime)
        {
            if (runtime == null)
                return false;

            ResolveReferences();
            if (!IsEntityValid)
                return false;

            if (registered && boundRuntime == runtime && runtime.Adaptive != null && runtime.Adaptive.IsHandleValid(adaptiveHandle))
                return true;

            UnregisterFromRuntime();
            CaptureOptionalStates();

            boundRuntime = runtime;
            if (runtime.StateRegistry != null && optionalNonCriticalBehaviours != null)
            {
                for (int i = 0; i < optionalNonCriticalBehaviours.Length; i++)
                {
                    if (optionalNonCriticalBehaviours[i] != null)
                        runtime.StateRegistry.CaptureBehaviour(optionalNonCriticalBehaviours[i]);
                }
            }

            adaptiveHandle = runtime.RegisterAdaptiveEntity(this, registerAdaptiveWorkload: false);
            registered = adaptiveHandle.IsValid;
            return registered;
        }

        public void UnregisterFromRuntime()
        {
            if (registered && boundRuntime != null && adaptiveHandle.IsValid)
                boundRuntime.UnregisterAdaptiveEntity(adaptiveHandle);

            registered = false;
            adaptiveHandle = RaptorAdaptiveHandle.Invalid;
            boundRuntime = null;
            CurrentAssignedTier = RaptorSimulationTier.Full;
        }

        public void OnSimulationTierChanged(RaptorSimulationTier previousTier, RaptorSimulationTier newTier, float relevanceScore)
        {
            CurrentAssignedTier = newTier;

            if (!throttleOptionalBehavioursInDormant || optionalNonCriticalBehaviours == null)
                return;

            if (newTier == RaptorSimulationTier.Dormant && !ForceFullSimulation)
            {
                for (int i = 0; i < optionalNonCriticalBehaviours.Length; i++)
                {
                    if (optionalNonCriticalBehaviours[i] != null)
                        optionalNonCriticalBehaviours[i].enabled = false;
                }
            }
            else
            {
                RestoreOptionalBehaviours();
            }
        }

        private void ResolveReferences()
        {
            if (resident == null)
                resident = GetComponent<HouseholdResidentAI>();

            if (assignedZone == null)
                assignedZone = GetComponentInParent<RaptorHouseholdRoomZoneAdapter>();
        }

        private void CaptureOptionalStates()
        {
            if (optionalNonCriticalBehaviours == null || optionalNonCriticalBehaviours.Length == 0)
            {
                originalOptionalStates = null;
                return;
            }

            if (originalOptionalStates != null && originalOptionalStates.Length == optionalNonCriticalBehaviours.Length)
                return;

            originalOptionalStates = new bool[optionalNonCriticalBehaviours.Length];
            for (int i = 0; i < optionalNonCriticalBehaviours.Length; i++)
            {
                originalOptionalStates[i] = optionalNonCriticalBehaviours[i] != null &&
                                            optionalNonCriticalBehaviours[i].enabled;
            }
        }

        private void RestoreOptionalBehaviours()
        {
            if (optionalNonCriticalBehaviours == null || originalOptionalStates == null)
                return;

            int count = Mathf.Min(optionalNonCriticalBehaviours.Length, originalOptionalStates.Length);
            for (int i = 0; i < count; i++)
            {
                if (optionalNonCriticalBehaviours[i] != null)
                    optionalNonCriticalBehaviours[i].enabled = originalOptionalStates[i];
            }
        }
    }
}
