using UnityEngine;

namespace RAPTOR.Integrations
{
    /// <summary>
    /// Optional non-invasive adapter wrapping an existing <see cref="HouseholdRoomZone"/>.
    /// Reads room membership, collider bounds, privacy weight, and puzzle/encounter lock
    /// state without replacing triggers or modifying <see cref="HouseholdRoomZone"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaptorHouseholdRoomZoneAdapter : MonoBehaviour, IRaptorZone
    {
        [Header("Target Room Zone")]
        [SerializeField]
        private HouseholdRoomZone roomZone;

        [Header("Connectivity & Safety")]
        [Tooltip("Optional adjacent or hallway-connected rooms to pre-warm when the player is in this room.")]
        [SerializeField]
        private RaptorHouseholdRoomZoneAdapter[] connectedZones;

        [Tooltip("Forces this zone to Full simulation while its room puzzles are locked during an encounter.")]
        [SerializeField]
        private bool forceFullWhenPuzzlesLocked = true;

        [Tooltip("Forces this zone to Full simulation while its resident owner is alert, investigating, confronting, or in dialogue.")]
        [SerializeField]
        private bool forceFullWhenOwnerAlert = true;

        [Tooltip("Uses room collider bounds as a fallback containment check if trigger callbacks haven't fired yet.")]
        [SerializeField]
        private bool useColliderBoundsFallback = true;

        private Collider cachedCollider;
        private RaptorRuntime boundRuntime;
        private RaptorZoneHandle zoneHandle = RaptorZoneHandle.Invalid;
        private bool registered;

        public HouseholdRoomZone RoomZone => roomZone;
        public RaptorZoneHandle ZoneHandle => zoneHandle;
        public RaptorZoneRelevanceState CurrentState { get; private set; } = RaptorZoneRelevanceState.Distant;
        public RaptorSimulationTier RecommendedTier { get; private set; } = RaptorSimulationTier.Full;
        public float CurrentRelevanceScore { get; private set; } = 1f;

        public string ZoneName
        {
            get
            {
                if (roomZone != null && !string.IsNullOrEmpty(roomZone.roomName))
                    return roomZone.roomName;

                return gameObject.name;
            }
        }

        public bool IsZoneValid => this != null && gameObject != null && roomZone != null && isActiveAndEnabled;

        public Vector3 ZoneCenter
        {
            get
            {
                if (cachedCollider != null && cachedCollider.enabled)
                    return cachedCollider.bounds.center;

                return transform.position;
            }
        }

        public Bounds ZoneBounds
        {
            get
            {
                if (cachedCollider != null && cachedCollider.enabled)
                    return cachedCollider.bounds;

                return new Bounds(transform.position, Vector3.one);
            }
        }

        public bool ContainsPlayer => roomZone != null && roomZone.PlayerInside;

        public int ConnectedZoneCount => connectedZones != null ? connectedZones.Length : 0;

        public float ImportanceWeight
        {
            get
            {
                if (roomZone == null)
                    return 0.5f;

                switch (roomZone.privacy)
                {
                    case HouseholdRoomZone.PrivacyLevel.Restricted: return 1.0f;
                    case HouseholdRoomZone.PrivacyLevel.Private: return 0.85f;
                    case HouseholdRoomZone.PrivacyLevel.SemiPrivate: return 0.60f;
                    case HouseholdRoomZone.PrivacyLevel.CommonArea:
                    default:
                        return 0.40f;
                }
            }
        }

        public bool ForceFullZone
        {
            get
            {
                if (roomZone == null)
                    return false;

                if (forceFullWhenPuzzlesLocked && roomZone.PuzzlesLocked)
                    return true;

                if (forceFullWhenOwnerAlert && roomZone.owner != null)
                {
                    HouseholdResidentAI owner = roomZone.owner;
                    if (owner.state != HouseholdResidentAI.ResidentState.Routine ||
                        owner.playerDetected ||
                        owner.suspicion > 0.01f)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        private void Reset()
        {
            RefreshCachedReferences();
        }

        private void Awake()
        {
            RefreshCachedReferences();
        }

        private void OnEnable()
        {
            RefreshCachedReferences();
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

        public void RefreshCachedReferences()
        {
            if (roomZone == null)
                roomZone = GetComponent<HouseholdRoomZone>();

            if (cachedCollider == null)
                cachedCollider = roomZone != null ? roomZone.GetComponent<Collider>() : GetComponent<Collider>();
        }

        public void SetConnectedZones(RaptorHouseholdRoomZoneAdapter[] neighbors)
        {
            connectedZones = neighbors;
        }

        /// <summary>
        /// Explicitly binds this adapter to a <see cref="RaptorRuntime"/> instance
        /// (useful for deterministic EditMode tests or late-initialized runtimes).
        /// </summary>
        public bool TryBindAndRegister(RaptorRuntime runtime)
        {
            if (runtime == null)
                return false;

            RefreshCachedReferences();
            if (!IsZoneValid)
                return false;

            if (registered && boundRuntime == runtime && runtime.Zones != null && runtime.Zones.IsZoneHandleValid(zoneHandle))
                return true;

            UnregisterFromRuntime();

            boundRuntime = runtime;
            zoneHandle = runtime.RegisterZone(this);
            registered = zoneHandle.IsValid;
            return registered;
        }

        public void UnregisterFromRuntime()
        {
            if (registered && boundRuntime != null && zoneHandle.IsValid)
                boundRuntime.UnregisterZone(zoneHandle);

            registered = false;
            zoneHandle = RaptorZoneHandle.Invalid;
            boundRuntime = null;
            CurrentState = RaptorZoneRelevanceState.Distant;
            RecommendedTier = RaptorSimulationTier.Full;
            CurrentRelevanceScore = 1f;
        }

        public bool CheckContainsPosition(Vector3 worldPosition)
        {
            if (!useColliderBoundsFallback || cachedCollider == null || !cachedCollider.enabled)
                return false;

            Bounds b = cachedCollider.bounds;
            b.Expand(0.1f);
            return b.Contains(worldPosition);
        }

        public IRaptorZone GetConnectedZone(int index)
        {
            if (connectedZones == null || index < 0 || index >= connectedZones.Length)
                return null;

            RaptorHouseholdRoomZoneAdapter neighbor = connectedZones[index];
            return neighbor != null && neighbor.IsZoneValid ? neighbor : null;
        }

        public void OnZoneStateChanged(
            RaptorZoneRelevanceState previousState,
            RaptorZoneRelevanceState newState,
            RaptorSimulationTier recommendedTier,
            float relevanceScore)
        {
            CurrentState = newState;
            RecommendedTier = recommendedTier;
            CurrentRelevanceScore = relevanceScore;
        }
    }
}
