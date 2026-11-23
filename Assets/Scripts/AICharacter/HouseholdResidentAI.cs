
using JetBrains.Annotations;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using static UnityEngine.Rendering.DebugUI.Table;

[RequireComponent(typeof(NavMeshAgent))]
public class HouseholdResidentAI : MonoBehaviour
{
    public enum ResidentState
    {
        Routine,
        Curious,
        Investigating,
        SearchingHidingSpot,
        Confronting,
        CaughtPlayer,
        Conscious
    }

    [Header("References")]
    public NavMeshAgent agent;
    public Transform player;
    public string playerTag = "Player";
    public Animator animator;

    [Header("Routine Destinations")]
    public Transform[] routinePoints;
    public float minimumPauseAtDestination = 2f;
    public float maximumPauseAtDestination = 7f;
    public float destinationArrivalDistance = 0.65f;

    [Range(1, 5)]
    public int recentDestinationMemory = 2;

    [Header("Vision - EnemyPatrol Style")]
    [Min(0f)] public float detectionDistance = 12f;
    [Range(1f, 360f)] public float fieldOfView = 100f;
    [Min(0f)] public float timeToNotice = 0.35f;
    [Min(0f)] public float eyeHeight = 1.6f;
    [Min(0f)] public float playerAimHeight = 1f;
    public LayerMask visionBlockers = ~0;
    public bool ignorePlayerWhileHiding = true;
    public float visionCheckInterval = 0.12f;

    [Header("Room Awareness")]
    public float privateRoomSuspicion = 25f;
    public float restrictedRoomSuspicion = 45f;
    public float suspiciousActionAmount = 30f;

    [Range(0f, 100f)]
    public float suspicion;

    [Header("Investigation")]
    public float investigateDuration = 8f;
    public float curiosityLookDuration = 1.5f;
    public float closeConfrontationDistance = 2f;
    public bool caughtWhenIdentified = true;
    public float sightMemoryTime = 5f;

    [Header("Movement")]
    public float routineSpeed = 2f;
    public float investigationSpeed = 2.3f;
    public float confrontationSpeed = 3.5f;

    [Header("Hiding Spot Searches")]
    public bool canSearchHidingSpots;
    public HidingSpot[] hidingSpotsToSearch;

    [Range(0f, 100f)]
    public float searchChancePerInvestigation = 35f;

    public bool searchBeds = true;
    public bool searchWardrobes;
    public bool searchCurtains;
    public bool searchUnderTables;
    public bool searchOtherSpots;

    public float hidingSpotArrivalDistance = 1.2f;
    public float hidingSpotInspectionDuration = 3f;
    public bool catchPlayerWhenFound = true;

    [Header("Unexpected Human Behaviour")]
    [Range(0f, 1f)]
    public float unexpectedTurnChancePerMinute = 0.2f;

    public Transform[] unexpectedLookTargets;
    public float unexpectedTurnPause = 1.5f;

    [Header("Dialogue")]
    public DialogueNode caughtDialogue;
    [Tooltip("Played if the player re-enters while the resident is still conscious after the escape.")]
    public DialogueNode suspiciousReentryDialogue;
    [Tooltip("Played if the resident has returned to normal after the previous encounter.")]
    public DialogueNode normalReentryDialogue;
    [Tooltip("Optional warning dialogue if the escape timer expires while the player remains in the room.")]
    public DialogueNode escapeTimeExpiredDialogue;

    [Min(0.5f)]
    public float minimumDialogueDistance = 2.5f;

    [Header("Post-escape behaviour")]
    [Min(1f)] public float timeToLeaveAfterEscape = 30f;
    [Tooltip("Optional points the resident can walk between while conscious. Keep these inside the owner's room.")]
    public Transform[] consciousRoutinePoints;
    [Min(0f)] public float consciousMovePauseMin = 2f;
    [Min(0f)] public float consciousMovePauseMax = 5f;
    [Min(0.1f)] public float consciousArrivalDistance = 0.65f;
    [Tooltip("How long the resident stays alert after the player leaves the room before returning to normal.")]
    [Min(0f)] public float returnToNormalDelayAfterPlayerLeaves = 12f;



    [Header("Personal Item that player can interact with")]

    public SafeTrigger safeTrigger;

    [Header("Runtime")]
    public ResidentState state = ResidentState.Routine;
    public bool playerDetected;
    public Vector3 lastSeenPosition;
    public bool hasLastSeenPosition;


    public System.Action<HouseholdResidentAI> PlayerCaught;
    public System.Action<string> ResidentReaction;

    private readonly List<int> recentPoints = new List<int>();
    private HouseholdRoomZone[] rooms;

    private float noticeTimer;
    private float visibleTime;
    private float memoryTimer;
    private float investigateTimer;
    private float curiosityTimer;
    private float hidingSpotSearchTimer;
    private float stuckTimer;

    private HidingSpot currentSpotBeingSearched;

    private bool playerIdentified;
    private bool hidingSpotSearchAttempted;
    private bool isPausedForUnexpectedTurn;
    private bool routinePauseRunning;
    private bool dialogueTriggered;
    private bool dialogueStopped;
    private bool hasEscapedConfrontation;
    private bool hasEscapedBefore;
    private bool escapeTimerRunning;
    private bool escapeWarningShown;
    private bool reentryDialogueTriggered;
    private bool recoveryTimerRunning;
    private float recoveryTimer;
    private float escapeTimer;
    private HouseholdRoomZone encounterRoom;
    private int lastConsciousPoint = -1;
    private readonly HashSet<string> usedDialogueChoices = new HashSet<string>();

    // Reused vision buffer avoids allocating a new RaycastHit[] every vision tick.
    private readonly RaycastHit[] visionHitBuffer = new RaycastHit[24];
    [SerializeField, Min(0.05f)] private float destinationUpdateThreshold = 0.6f;
    [SerializeField, Min(0.05f)] private float closeRangeDetectionDistance = 1.6f;

    private Vector3 lastPosition;
    private Vector3 activeDestination;
    private bool hasActiveDestination;

    private Quaternion dialogueRotation;

    // Preserve controller settings so they can be restored when the resident resets.
    private bool originalAgentUpdateRotation = true;
    private bool originalAnimatorApplyRootMotion;
    private bool originalAnimatorStateCaptured;
    private bool originalSafeTriggerEnabled = true;
    private bool safeTriggerStateCaptured;

    private Coroutine unexpectedRoutine;
    private Coroutine pauseRoutine;

    private void Reset()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    private void Awake()
    {
        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (agent != null)
            originalAgentUpdateRotation = agent.updateRotation;

        if (animator != null)
        {
            originalAnimatorApplyRootMotion = animator.applyRootMotion;
            originalAnimatorStateCaptured = true;
        }

        if (safeTrigger != null)
        {
            originalSafeTriggerEnabled = safeTrigger.enabled;
            safeTriggerStateCaptured = true;
        }

        rooms = FindObjectsOfType<HouseholdRoomZone>();
    }

    private void Start()
    {
        if (player == null)
        {
            GameObject playerObject =
                GameObject.FindGameObjectWithTag(playerTag);

            if (playerObject != null)
                player = playerObject.transform;
        }

        if (agent == null || !agent.isOnNavMesh)
        {
            Debug.LogError(
                "HouseholdResidentAI requires a NavMeshAgent on a baked NavMesh.",
                this);

            enabled = false;
            return;
        }

        agent.autoRepath = true;
        agent.isStopped = false;
        agent.speed = routineSpeed;

        lastPosition = transform.position;

        ApplyDifficultySettings();
        ChooseNextRoutinePoint();

        StartCoroutine(VisionLoop());
    }

    private void Update()
    {
        // Freeze movement and rotation during dialogue.
        if (dialogueStopped)
        {
            transform.rotation = dialogueRotation;

            if (agent != null && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
                agent.updateRotation = false;
            }

            // Prevent root-motion rotation from turning the resident away
            // from the player while the dialogue is active.
            if (animator != null)
                animator.applyRootMotion = false;

            UpdateAnimator();
            return;
        }

        if (agent == null ||
            !agent.isOnNavMesh ||
            state == ResidentState.CaughtPlayer)
            return;

        switch (state)
        {
            case ResidentState.Routine:
                TickRoutine();
                break;

            case ResidentState.Curious:
                TickCurious();
                break;

            case ResidentState.Investigating:
                TickInvestigation();
                break;

            case ResidentState.SearchingHidingSpot:
                TickHidingSpotSearch();
                break;

            case ResidentState.Confronting:
                TickConfrontation();
                break;

            case ResidentState.Conscious:
                TickConscious();
                break;
        }

        UpdateSuspicionDecay();
        UpdateAnimator();
        CheckStuckAgent();
    }

    // ==================================================
    // VISION
    // ==================================================

    private IEnumerator VisionLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(
                Mathf.Max(0.05f, visionCheckInterval));

            if (dialogueStopped || player == null ||
                state == ResidentState.CaughtPlayer)
                continue;

            // This resident only visually detects/interacts with the player
            // while the player is inside this resident's assigned room zone.
            HouseholdRoomZone playerRoom = GetRoomPlayerIsIn();
            bool playerInOwnedRoom = playerRoom != null && playerRoom.owner == this;

            if (!playerInOwnedRoom)
            {
                playerDetected = false;
                visibleTime = 0f;
                noticeTimer = 0f;
                continue;
            }

            bool canSeePlayer = CanSeePlayer(out float distanceToPlayer);

            // After a successful escape, wait until the resident actually sees
            // the player again inside the room before showing the no-choice warning.
            if (state == ResidentState.Conscious)
            {
                if (canSeePlayer && !reentryDialogueTriggered && suspiciousReentryDialogue != null)
                {
                    reentryDialogueTriggered = true;
                    lastSeenPosition = player.position;
                    hasLastSeenPosition = true;
                    StartRoomDialogue(suspiciousReentryDialogue, true);
                }
                continue;
            }

            // A returning player is greeted only when seen, not merely on trigger entry.
            if (canSeePlayer && hasEscapedBefore && state == ResidentState.Routine &&
                !reentryDialogueTriggered && normalReentryDialogue != null)
            {
                reentryDialogueTriggered = true;
                lastSeenPosition = player.position;
                hasLastSeenPosition = true;
                StartRoomDialogue(normalReentryDialogue, true);
                continue;
            }

            if (canSeePlayer)
            {
                lastSeenPosition = player.position;
                hasLastSeenPosition = true;
                memoryTimer = GetMemorySeconds();

                if (state == ResidentState.Routine)
                    CheckRoomSuspicion();

                if (state == ResidentState.Investigating ||
                    state == ResidentState.Curious)
                {
                    suspicion = Mathf.Clamp(
                        suspicion + 5f, 0f, 100f);
                }

                if (state == ResidentState.Confronting)
                {
                    playerDetected = true;
                    visibleTime += visionCheckInterval;
                    continue;
                }

                if (state == ResidentState.Investigating ||
                    state == ResidentState.Curious ||
                    state == ResidentState.SearchingHidingSpot)
                {
                    visibleTime += visionCheckInterval;

                    if (visibleTime >= GetIdentifySeconds())
                    {
                        playerIdentified = true;
                        suspicion = Mathf.Max(suspicion, 75f);
                        EnterConfrontation();
                    }
                    else
                    {
                        playerDetected = true;
                    }

                    continue;
                }

                float closeness = detectionDistance > 0f
                    ? 1f - Mathf.Clamp01(
                        distanceToPlayer / detectionDistance)
                    : 1f;

                noticeTimer += visionCheckInterval *
                    Mathf.Lerp(0.7f, 1.5f, closeness);

                visibleTime += visionCheckInterval;

                playerDetected =
                    noticeTimer >= timeToNotice;

                if (visibleTime >= GetIdentifySeconds())
                {
                    playerIdentified = true;
                    suspicion = Mathf.Max(suspicion, 75f);
                    EnterConfrontation();
                }
            }
            else
            {
                playerDetected = false;
                visibleTime = 0f;

                noticeTimer = Mathf.Max(
                    0f,
                    noticeTimer - visionCheckInterval * 2f);

                if (memoryTimer > 0f)
                    memoryTimer -= visionCheckInterval;

                // Once confrontation begins, briefly losing line of sight must
                // not downgrade the resident to Investigating or Routine.
                // TickConfrontation continues toward the last known position.
                // The encounter ends only when the player is caught or enters
                // a valid hiding state handled by TickConfrontation().
                if (state == ResidentState.Confronting && hasLastSeenPosition)
                {
                    playerIdentified = true;
                    playerDetected = true;
                }
            }
        }
    }

    private bool CanSeePlayer(out float distance)
    {
        distance = 0f;

        if (player == null)
            return false;

        if (ignorePlayerWhileHiding && IsPlayerHidden())
            return false;

        Vector3 eye =
            transform.position + Vector3.up * eyeHeight;

        Vector3 target =
            player.position + Vector3.up * playerAimHeight;

        Vector3 toPlayer = target - eye;
        distance = toPlayer.magnitude;

        if (distance > detectionDistance ||
            distance <= 0.001f)
            return false;

        Vector3 flatDirection =
            player.position - transform.position;

        flatDirection.y = 0f;

        bool inCloseRange = distance <= Mathf.Max(0.1f, closeRangeDetectionDistance);
        if (!inCloseRange && flatDirection.sqrMagnitude > 0.001f &&
            Vector3.Angle(transform.forward, flatDirection) > fieldOfView * 0.5f)
            return false;

        if (visionBlockers.value == 0)
            return true;

        // Check all hits so the resident's own colliders cannot block its
        // vision ray. The first non-self hit must belong to the player; any
        // other collider between the resident and player blocks vision.
        int hitCount = Physics.RaycastNonAlloc(
            eye,
            toPlayer / distance,
            visionHitBuffer,
            distance,
            visionBlockers,
            QueryTriggerInteraction.Ignore);

        if (hitCount == 0)
            return true;

        // Find the nearest non-self hit without allocating or sorting.
        int nearestIndex = -1;
        float nearestDistance = float.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = visionHitBuffer[i].collider;
            if (hitCollider == null) continue;
            Transform hitTransform = hitCollider.transform;
            if (hitTransform == transform || hitTransform.IsChildOf(transform)) continue;
            if (visionHitBuffer[i].distance < nearestDistance)
            {
                nearestDistance = visionHitBuffer[i].distance;
                nearestIndex = i;
            }
        }

        if (nearestIndex < 0) return true;
        Transform nearest = visionHitBuffer[nearestIndex].transform;
        return nearest == player || nearest.IsChildOf(player) || player.IsChildOf(nearest);
    }

    // ==================================================
    // ROUTINE MOVEMENT
    // ==================================================

    private void TickRoutine()
    {
        if (dialogueStopped ||
            isPausedForUnexpectedTurn ||
            routinePauseRunning)
            return;

        TryUnexpectedTurn();

        if (isPausedForUnexpectedTurn)
            return;

        agent.speed = routineSpeed;
        agent.isStopped = false;

        if (!agent.pathPending &&
            hasActiveDestination &&
            agent.remainingDistance <= destinationArrivalDistance)
        {
            agent.isStopped = true;
            pauseRoutine = StartCoroutine(PauseAtDestination());
        }
    }

    private IEnumerator PauseAtDestination()
    {
        routinePauseRunning = true;

        if (!dialogueStopped && agent != null && agent.isOnNavMesh)
            agent.isStopped = true;

        float minimum = Mathf.Min(
            minimumPauseAtDestination,
            maximumPauseAtDestination);

        float maximum = Mathf.Max(
            minimumPauseAtDestination,
            maximumPauseAtDestination);

        yield return new WaitForSeconds(
            Random.Range(minimum, maximum));

        routinePauseRunning = false;
        pauseRoutine = null;

        if (!dialogueStopped &&
            state == ResidentState.Routine &&
            !isPausedForUnexpectedTurn &&
            agent != null &&
            agent.isOnNavMesh)
        {
            agent.isStopped = false;
            ChooseNextRoutinePoint();
        }
    }

    private void ChooseNextRoutinePoint()
    {
        if (dialogueStopped ||
            routinePoints == null ||
            routinePoints.Length == 0 ||
            agent == null ||
            !agent.isOnNavMesh)
            return;

        List<int> candidates = new List<int>();

        for (int i = 0; i < routinePoints.Length; i++)
        {
            if (routinePoints[i] != null &&
                !recentPoints.Contains(i))
                candidates.Add(i);
        }

        if (candidates.Count == 0)
        {
            for (int i = 0; i < routinePoints.Length; i++)
            {
                if (routinePoints[i] != null)
                    candidates.Add(i);
            }
        }

        if (candidates.Count == 0)
            return;

        float totalWeight = 0f;
        List<float> weights = new List<float>();

        foreach (int index in candidates)
        {
            float distance = Vector3.Distance(
                transform.position,
                routinePoints[index].position);

            float weight = 1f / (1f + distance * 0.12f);

            weights.Add(weight);
            totalWeight += weight;
        }

        float roll = Random.value * totalWeight;
        int selected = candidates[candidates.Count - 1];

        for (int i = 0; i < candidates.Count; i++)
        {
            roll -= weights[i];

            if (roll <= 0f)
            {
                selected = candidates[i];
                break;
            }
        }

        recentPoints.Add(selected);

        while (recentPoints.Count >
               Mathf.Max(1, recentDestinationMemory))
        {
            recentPoints.RemoveAt(0);
        }

        MoveTo(routinePoints[selected].position);
    }

    // ==================================================
    // INVESTIGATION
    // ==================================================

    private void TickCurious()
    {
        curiosityTimer -= Time.deltaTime;

        if (hasLastSeenPosition)
            TurnToward(lastSeenPosition);

        if (curiosityTimer <= 0f)
        {
            state = ResidentState.Investigating;
            investigateTimer = investigateDuration;

            if (hasLastSeenPosition)
                MoveTo(lastSeenPosition);

            ResidentReaction?.Invoke(
                "I heard or saw something. I'll check.");
        }
    }

    private void TickInvestigation()
    {
        agent.speed = investigationSpeed;
        investigateTimer -= Time.deltaTime;

        if (hasLastSeenPosition)
            TurnToward(lastSeenPosition);

        if (!hidingSpotSearchAttempted &&
            canSearchHidingSpots)
        {
            TryBeginHidingSpotSearch();
        }

        if (state != ResidentState.Investigating)
            return;

        if (hasLastSeenPosition &&
            !agent.pathPending &&
            HasArrived(0.5f))
        {
            agent.isStopped = true;
        }

        if (investigateTimer <= 0f)
        {
            state = ResidentState.Routine;
            suspicion = Mathf.Max(0f, suspicion - 20f);

            hidingSpotSearchAttempted = false;
            agent.isStopped = false;

            ChooseNextRoutinePoint();
        }
    }

    private void EnterConfrontation()
    {
        if (dialogueStopped ||
            state == ResidentState.Confronting)
            return;

        state = ResidentState.Confronting;
        playerIdentified = true;
        playerDetected = true;

        agent.speed = confrontationSpeed;
        agent.isStopped = false;

        ResidentReaction?.Invoke(
            "Hey! What are you doing in there!");

        // The dialogue starts after the NPC reaches
        // minimumDialogueDistance in TickConfrontation().
    }

    private void TickConfrontation()
    {
        if (dialogueStopped || player == null || agent == null || !agent.isOnNavMesh)
            return;

        // Hiding is the deliberate way to break a confrontation. Do not let
        // ordinary FOV loss, a pillar, or the resident turning away reset it.
        if (ignorePlayerWhileHiding && IsPlayerHidden())
        {
            playerIdentified = false;
            playerDetected = false;
            visibleTime = 0f;
            noticeTimer = 0f;

            state = ResidentState.Investigating;
            investigateTimer = investigateDuration;
            hidingSpotSearchAttempted = false;

            if (hasLastSeenPosition)
                MoveTo(lastSeenPosition);
            return;
        }

        // Refresh the chase target whenever the player is currently visible.
        // Otherwise keep pursuing the last position instead of abandoning the
        // encounter and selecting a routine waypoint.
        bool currentlyVisible = CanSeePlayer(out float visibleDistance);
        Vector3 chaseTarget = currentlyVisible
            ? player.position
            : (hasLastSeenPosition ? lastSeenPosition : player.position);

        if (currentlyVisible)
        {
            lastSeenPosition = player.position;
            hasLastSeenPosition = true;
            memoryTimer = GetMemorySeconds();
            playerDetected = true;
            playerIdentified = true;
        }
        else
        {
            playerDetected = true; // Keep the encounter state active.
            playerIdentified = true;
        }

        float distance = Vector3.Distance(transform.position, player.position);

        // Only initiate the catch dialogue when the resident is close enough
        // to the actual player, not merely close to an old remembered position.
        if (currentlyVisible && distance <= minimumDialogueDistance)
        {
            StopAgentForDialogue();
            FacePlayerForDialogue();
            StartCaughtDialogue();
            return;
        }

        agent.speed = confrontationSpeed;
        agent.isStopped = false;

        // MoveTo has a destination threshold, so this does not recalculate the
        // path every frame. Repath toward the player when visible, otherwise
        // continue toward the last seen location.
        MoveTo(chaseTarget);

        // If the resident reaches the remembered position without seeing the
        // player, remain in confrontation and scan there. Do not auto-return to
        // routine; the player may be just around a corner.
        if (!currentlyVisible && hasLastSeenPosition &&
            !agent.pathPending &&
            (!agent.hasPath || agent.remainingDistance <= 0.7f))
        {
            agent.isStopped = true;
            TurnToward(lastSeenPosition);
        }
    }

    private void CatchPlayer()
    {
        if (dialogueStopped ||
            state == ResidentState.CaughtPlayer ||
            state == ResidentState.Conscious)
            return;

        state = ResidentState.CaughtPlayer;
        playerDetected = false;

        StopAgentForDialogue();
        FacePlayerForDialogue();

        ResidentReaction?.Invoke(
            "The resident caught Rajappan inside the house.");

        PlayerCaught?.Invoke(this);

        StartCaughtDialogue();
    }

    // ==================================================
    // DIALOGUE STOP AND ROTATION LOCK
    // ==================================================

    private void StopAgentForDialogue()
    {
        dialogueStopped = true;

        if (agent != null && agent.isOnNavMesh)
        {
            // Stop navigation and prevent the NavMeshAgent from restoring
            // the previous path-facing rotation during dialogue.
            agent.isStopped = true;
            agent.ResetPath();
            agent.velocity = Vector3.zero;
            agent.updateRotation = false;
        }

        if (animator != null)
            animator.applyRootMotion = false;

        hasActiveDestination = false;
        stuckTimer = 0f;

        if (pauseRoutine != null)
        {
            StopCoroutine(pauseRoutine);
            pauseRoutine = null;
        }

        if (unexpectedRoutine != null)
        {
            StopCoroutine(unexpectedRoutine);
            unexpectedRoutine = null;
        }

        routinePauseRunning = false;
        isPausedForUnexpectedTurn = false;
    }

    private void FacePlayerForDialogue()
    {
        if (player != null)
        {
            Vector3 direction =
                player.position - transform.position;

            direction.y = 0f;

            if (direction.sqrMagnitude > 0.001f)
            {
                dialogueRotation =
                    Quaternion.LookRotation(direction);
            }
            else
            {
                dialogueRotation = transform.rotation;
            }
        }
        else
        {
            dialogueRotation = transform.rotation;
        }

        transform.rotation = dialogueRotation;
    }

    private void StartCaughtDialogue()
    {
        if (dialogueTriggered)
            return;

        dialogueTriggered = true;
        state = ResidentState.CaughtPlayer;
        encounterRoom = GetRoomPlayerIsIn() ?? encounterRoom;

        // Exit the safe before locking its controls. Lock the entire room's
        // puzzle interactions immediately when the player is caught.
        if (safeTrigger != null)
        {
            safeTrigger.ForceExitSafe();
            safeTrigger.enabled = false;
        }

        LockEncounterRoomInteractions();

        StopAgentForDialogue();
        FacePlayerForDialogue();

        if (caughtDialogue != null && DialogueManager.Instance != null)
            DialogueManager.Instance.StartDialogue(caughtDialogue, this);
        else
            Debug.LogWarning("HouseholdResidentAI: caughtDialogue or DialogueManager.Instance is missing. Room interactions remain locked until ResetResident().", this);
    }

    // ==================================================
    // POST-ESCAPE / ROOM RE-ENTRY
    // ==================================================

    public bool HasEscapedConfrontation => hasEscapedConfrontation;
    public bool IsConscious => state == ResidentState.Conscious;
    public float EscapeTimeRemaining => escapeTimerRunning ? Mathf.Max(0f, escapeTimer) : 0f;

    /// <summary>
    /// Called by DialogueManager after a choice marked Successful Escape has
    /// completed. The resident enters Conscious, never Routine directly.
    /// </summary>
    public void OnSuccessfulEscapeDialogue()
    {
        if (hasEscapedConfrontation && state == ResidentState.Conscious)
            return;

        hasEscapedBefore = true;
        EnterConsciousState();
    }

    public void OnDialogueFinished()
    {
        OnDialogueFinished(false);
    }

    /// <summary>
    /// Finishing the caught conversation moves the resident into Conscious.
    /// Do not return to Routine here; Routine is reached only when the
    /// conscious recovery timer expires after the player leaves the room.
    /// </summary>
    public void OnDialogueFinished(bool successfulEscape)
    {
        dialogueStopped = false;

        if (agent != null && agent.isOnNavMesh)
        {
            agent.updateRotation = originalAgentUpdateRotation;
            agent.velocity = Vector3.zero;
            agent.isStopped = false;
        }

        if (animator != null && originalAnimatorStateCaptured)
            animator.applyRootMotion = originalAnimatorApplyRootMotion;

        if (state == ResidentState.CaughtPlayer)
        {
            // The successful-escape callback may follow this call. Entering
            // Conscious here is safe because EnterConsciousState is guarded
            // against duplicate transitions.
            EnterConsciousState();
        }
    }

    private void EnterConsciousState()
    {
        if (state == ResidentState.Conscious && hasEscapedConfrontation)
            return;

        hasEscapedConfrontation = true;
        hasEscapedBefore = true;
        encounterRoom = GetRoomPlayerIsIn() ?? encounterRoom;

        if (safeTrigger != null)
            safeTrigger.enabled = false;

        LockEncounterRoomInteractions();

        dialogueStopped = false;
        dialogueTriggered = true;
        state = ResidentState.Conscious;
        playerDetected = false;
        playerIdentified = false;
        visibleTime = 0f;
        noticeTimer = 0f;
        memoryTimer = 0f;
        escapeTimer = Mathf.Max(1f, timeToLeaveAfterEscape);
        escapeTimerRunning = encounterRoom != null && encounterRoom.PlayerInside;
        escapeWarningShown = false;
        reentryDialogueTriggered = false;
        hidingSpotSearchAttempted = true;
        hasActiveDestination = false;

        // If the player already left while the caught dialogue was playing,
        // start the recovery delay now. Otherwise OnPlayerExitedRoom starts it.
        bool playerStillInside = encounterRoom != null && encounterRoom.PlayerInside;
        recoveryTimerRunning = !playerStillInside;
        recoveryTimer = recoveryTimerRunning
            ? Mathf.Max(0f, returnToNormalDelayAfterPlayerLeaves)
            : 0f;

        if (agent != null && agent.isOnNavMesh)
        {
            agent.ResetPath();
            agent.velocity = Vector3.zero;
            agent.isStopped = false;
            agent.speed = routineSpeed;
            agent.updateRotation = originalAgentUpdateRotation;
        }

        if (animator != null && originalAnimatorStateCaptured)
            animator.applyRootMotion = originalAnimatorApplyRootMotion;

        ChooseConsciousPoint();
        ResidentReaction?.Invoke("I have my eye on you. Leave this room.");
    }

    public void OnPlayerEnteredRoom(HouseholdRoomZone room)
    {
        if (room == null || room.owner != this) return;
        if (player == null && room.PlayerTransform != null)
            player = room.PlayerTransform;

        // Entering the trigger alone must never start dialogue or detection.
        // VisionLoop handles both re-entry dialogues after this resident sees the player.
        if (state == ResidentState.Conscious)
        {
            escapeTimerRunning = false;
            recoveryTimerRunning = false;
            recoveryTimer = 0f;
        }

        reentryDialogueTriggered = false;
    }

    public void OnPlayerExitedRoom(HouseholdRoomZone room)
    {
        if (room == null || room != encounterRoom || state != ResidentState.Conscious) return;
        // Player leaving starts a short alert period. The resident stays conscious
        // for a while, then returns to normal even if they are still inside the room.
        escapeTimerRunning = false;
        recoveryTimer = Mathf.Max(0f, returnToNormalDelayAfterPlayerLeaves);
        recoveryTimerRunning = true;
        reentryDialogueTriggered = false;
    }

    public void OnOwnerLeftRoom(HouseholdRoomZone room)
    {
        // Deliberately do not unlock or reset here. The player's exit starts
        // the configured recovery timer; the resident returns to Routine only
        // when that timer expires, even if the resident is still in this room.
    }

    private void StartRoomDialogue(DialogueNode node, bool dialogueOnly = false)
    {
        if (node == null || DialogueManager.Instance == null || dialogueStopped) return;
        StopAgentForDialogue();
        FacePlayerForDialogue();
        if (dialogueOnly)
            DialogueManager.Instance.StartDialogueOnly(node, this);
        else
            DialogueManager.Instance.StartDialogue(node, this);
    }

    private string GetChoiceKey(DialogueNode node, int index)
    {
        return node.GetInstanceID() + ":" + index;
    }

    public bool IsDialogueChoiceUsed(DialogueNode node, int index)
    {
        return node != null && usedDialogueChoices.Contains(GetChoiceKey(node, index));
    }

    public void MarkDialogueChoiceUsed(DialogueNode node, int index)
    {
        if (node != null && index >= 0)
            usedDialogueChoices.Add(GetChoiceKey(node, index));
    }

    private void TickConscious()
    {
        // If the player has left, keep the resident alert for a short period.
        // Re-entering during this period cancels recovery in OnPlayerEnteredRoom.
        if (recoveryTimerRunning)
        {
            recoveryTimer -= Time.deltaTime;
            if (recoveryTimer <= 0f)
            {
                recoveryTimerRunning = false;
                ReturnToNormalAfterEscape();
                return;
            }
        }

        if (escapeTimerRunning)
        {
            escapeTimer -= Time.deltaTime;
            if (escapeTimer <= 0f)
            {
                escapeTimer = 0f;
                escapeTimerRunning = false;
                if (!escapeWarningShown && escapeTimeExpiredDialogue != null &&
                    encounterRoom != null && encounterRoom.PlayerInside)
                {
                    escapeWarningShown = true;
                    StartRoomDialogue(escapeTimeExpiredDialogue);
                }
                else if (!escapeWarningShown)
                {
                    escapeWarningShown = true;
                    ResidentReaction?.Invoke("You should leave now.");
                }
            }
        }

        if (consciousRoutinePoints == null || consciousRoutinePoints.Length == 0 ||
            agent == null || !agent.isOnNavMesh || dialogueStopped) return;

        agent.speed = routineSpeed;
        agent.isStopped = false;
        if (!agent.pathPending && hasActiveDestination &&
            agent.remainingDistance <= consciousArrivalDistance)
        {
            agent.isStopped = true;
            if (!routinePauseRunning)
                pauseRoutine = StartCoroutine(PauseAtConsciousDestination());
        }
    }

    private IEnumerator PauseAtConsciousDestination()
    {
        routinePauseRunning = true;
        if (agent != null && agent.isOnNavMesh) agent.isStopped = true;
        float min = Mathf.Min(consciousMovePauseMin, consciousMovePauseMax);
        float max = Mathf.Max(consciousMovePauseMin, consciousMovePauseMax);
        yield return new WaitForSeconds(Random.Range(min, max));
        routinePauseRunning = false;
        pauseRoutine = null;
        if (state == ResidentState.Conscious && !dialogueStopped)
            ChooseConsciousPoint();
    }


    private void ReturnToNormalAfterEscape()
    {
        UnlockEncounterRoomInteractions();
        RestoreSafeTrigger();

        escapeTimerRunning = false;
        recoveryTimerRunning = false;
        recoveryTimer = 0f;
        encounterRoom = null;
        state = ResidentState.Routine;
        hasEscapedConfrontation = false;
        dialogueStopped = false;
        dialogueTriggered = false;
        playerDetected = false;
        playerIdentified = false;
        suspicion = 0f;
        noticeTimer = 0f;
        visibleTime = 0f;
        memoryTimer = 0f;
        investigateTimer = 0f;
        curiosityTimer = 0f;
        hasLastSeenPosition = false;
        hidingSpotSearchAttempted = false;
        currentSpotBeingSearched = null;
        reentryDialogueTriggered = false;

        if (pauseRoutine != null)
        {
            StopCoroutine(pauseRoutine);
            pauseRoutine = null;
        }
        routinePauseRunning = false;

        if (agent != null && agent.isOnNavMesh)
        {
            agent.ResetPath();
            agent.velocity = Vector3.zero;
            agent.isStopped = false;
            agent.updateRotation = originalAgentUpdateRotation;
            agent.speed = routineSpeed;
        }

        if (animator != null && originalAnimatorStateCaptured)
            animator.applyRootMotion = originalAnimatorApplyRootMotion;

        ChooseNextRoutinePoint();
        ResidentReaction?.Invoke("Seems everything is back to normal.");
    }

    private void ChooseConsciousPoint()
    {
        if (consciousRoutinePoints == null || consciousRoutinePoints.Length == 0 ||
            agent == null || !agent.isOnNavMesh) return;

        List<int> candidates = new List<int>();
        for (int i = 0; i < consciousRoutinePoints.Length; i++)
            if (consciousRoutinePoints[i] != null && i != lastConsciousPoint) candidates.Add(i);
        if (candidates.Count == 0)
            for (int i = 0; i < consciousRoutinePoints.Length; i++)
                if (consciousRoutinePoints[i] != null) candidates.Add(i);
        if (candidates.Count == 0) return;

        int selected = candidates[Random.Range(0, candidates.Count)];
        lastConsciousPoint = selected;
        MoveTo(consciousRoutinePoints[selected].position);
    }

    // ==================================================
    // HIDING SPOT SEARCHES
    // ==================================================

    private bool IsPlayerHidden()
    {
        return HidePlayer.Instance != null &&
               HidePlayer.Instance.IsHiding;
    }

    private bool CanSearchSpotType(HidingSpotType type)
    {
        switch (type)
        {
            case HidingSpotType.Bed:
                return searchBeds;

            case HidingSpotType.Wardrobe:
                return searchWardrobes;

            case HidingSpotType.Curtain:
                return searchCurtains;

            case HidingSpotType.UnderTable:
                return searchUnderTables;

            case HidingSpotType.Other:
                return searchOtherSpots;

            default:
                return false;
        }
    }

    private void TryBeginHidingSpotSearch()
    {
        if (dialogueStopped)
            return;

        hidingSpotSearchAttempted = true;

        if (hidingSpotsToSearch == null ||
            hidingSpotsToSearch.Length == 0)
            return;

        if (Random.Range(0f, 100f) >
            searchChancePerInvestigation)
            return;

        List<HidingSpot> candidates = new List<HidingSpot>();

        foreach (HidingSpot spot in hidingSpotsToSearch)
        {
            if (spot != null &&
                CanSearchSpotType(spot.spotType))
                candidates.Add(spot);
        }

        if (candidates.Count == 0)
            return;

        candidates.Sort((a, b) =>
            Vector3.Distance(
                transform.position, a.transform.position)
            .CompareTo(
                Vector3.Distance(
                    transform.position, b.transform.position)));

        int poolSize = Mathf.Min(3, candidates.Count);

        currentSpotBeingSearched =
            candidates[Random.Range(0, poolSize)];

        state = ResidentState.SearchingHidingSpot;
        hidingSpotSearchTimer = hidingSpotInspectionDuration;

        MoveTo(currentSpotBeingSearched.transform.position);

        ResidentReaction?.Invoke("I should check around here.");
    }

    private void TickHidingSpotSearch()
    {
        if (dialogueStopped)
            return;

        if (currentSpotBeingSearched == null)
        {
            FinishHidingSpotSearch(false);
            return;
        }

        float distance = Vector3.Distance(
            transform.position,
            currentSpotBeingSearched.transform.position);

        if (agent.pathPending ||
            distance > hidingSpotArrivalDistance)
            return;

        agent.isStopped = true;

        TurnToward(currentSpotBeingSearched.transform.position);

        hidingSpotSearchTimer -= Time.deltaTime;

        if (hidingSpotSearchTimer > 0f)
            return;

        bool foundPlayer =
            currentSpotBeingSearched.ContainsHiddenPlayer();

        if (foundPlayer)
        {
            ResidentReaction?.Invoke("Someone is hiding here!");

            if (HidePlayer.Instance != null)
                HidePlayer.Instance.RevealFromSearch();

            if (catchPlayerWhenFound)
            {
                playerIdentified = true;
                suspicion = 100f;
                visibleTime = GetIdentifySeconds();
                memoryTimer = GetMemorySeconds();

                state = ResidentState.Confronting;

                if (player != null)
                    MoveTo(player.position);
            }
            else
            {
                state = ResidentState.Curious;
                curiosityTimer = curiosityLookDuration;

                if (player != null)
                {
                    lastSeenPosition = player.position;
                    hasLastSeenPosition = true;
                }
            }
        }
        else
        {
            ResidentReaction?.Invoke(
                "Nothing here. I should keep looking.");

            FinishHidingSpotSearch(true);
        }
    }

    private void FinishHidingSpotSearch(bool continueInvestigation)
    {
        if (dialogueStopped)
            return;

        currentSpotBeingSearched = null;

        if (agent != null && agent.isOnNavMesh)
            agent.isStopped = false;

        if (continueInvestigation)
        {
            state = ResidentState.Investigating;

            if (hasLastSeenPosition)
                MoveTo(lastSeenPosition);
        }
        else
        {
            state = ResidentState.Routine;
            ChooseNextRoutinePoint();
        }
    }

    // ==================================================
    // ROOM AWARENESS AND SUSPICIOUS ACTIONS
    // ==================================================

    private void CheckRoomSuspicion()
    {
        HouseholdRoomZone room = GetRoomPlayerIsIn();

        if (room == null ||
            room.privacy ==
            HouseholdRoomZone.PrivacyLevel.CommonArea)
            return;

        float amount = room.SuspicionWeight >= 1.5f
            ? restrictedRoomSuspicion
            : privateRoomSuspicion;

        suspicion = Mathf.Clamp(
            suspicion + amount * visionCheckInterval,
            0f, 100f);
    }

    private HouseholdRoomZone GetRoomPlayerIsIn()
    {
        if (player == null)
            return null;

        if (rooms == null || rooms.Length == 0)
            rooms = FindObjectsOfType<HouseholdRoomZone>();

        foreach (HouseholdRoomZone room in rooms)
        {
            if (room == null)
                continue;

            // Trigger tracking is preferred; collider bounds provide a fallback
            // so a missed OnTriggerEnter cannot disable all detection.
            if (room.IsPlayerInsideRoom(player))
                return room;
        }

        return null;
    }

    public void ReportSuspiciousAction(
        float amount = -1f,
        string reaction = "What was that?")
    {
        if (dialogueStopped ||
            player == null ||
            state == ResidentState.CaughtPlayer)
            return;

        suspicion = Mathf.Clamp(
            suspicion +
            (amount < 0f ? suspiciousActionAmount : amount),
            0f, 100f);

        ResidentReaction?.Invoke(reaction);
        hidingSpotSearchAttempted = false;

        if (CanSeePlayer(out _))
        {
            lastSeenPosition = player.position;
            hasLastSeenPosition = true;

            state = ResidentState.Curious;
            curiosityTimer = curiosityLookDuration;

            MoveTo(player.position);
        }
        else
        {
            state = ResidentState.Investigating;
            investigateTimer = investigateDuration;

            if (hasLastSeenPosition)
                MoveTo(lastSeenPosition);
        }
    }

    public void HearSound(
        Vector3 soundPosition,
        float suspicionAmount = 12f)
    {
        if (dialogueStopped ||
            state == ResidentState.CaughtPlayer)
            return;

        hidingSpotSearchAttempted = false;

        suspicion = Mathf.Clamp(
            suspicion + suspicionAmount,
            0f, 100f);

        lastSeenPosition = soundPosition;
        hasLastSeenPosition = true;

        state = ResidentState.Investigating;
        investigateTimer = investigateDuration;

        MoveTo(soundPosition);

        ResidentReaction?.Invoke("Who made that noise?");
    }

    // ==================================================
    // UNEXPECTED HUMAN BEHAVIOUR
    // ==================================================

    private void TryUnexpectedTurn()
    {
        if (dialogueStopped ||
            isPausedForUnexpectedTurn ||
            unexpectedTurnChancePerMinute <= 0f)
            return;

        float chancePerSecond =
            unexpectedTurnChancePerMinute / 60f;

        if (Random.value <
            chancePerSecond * Time.deltaTime)
        {
            if (unexpectedRoutine != null)
                StopCoroutine(unexpectedRoutine);

            unexpectedRoutine =
                StartCoroutine(UnexpectedTurn());
        }
    }

    private IEnumerator UnexpectedTurn()
    {
        isPausedForUnexpectedTurn = true;
        agent.isStopped = true;

        if (unexpectedLookTargets != null &&
            unexpectedLookTargets.Length > 0)
        {
            Transform target = unexpectedLookTargets[
                Random.Range(0, unexpectedLookTargets.Length)];

            if (target != null)
                TurnToward(target.position);
        }

        yield return new WaitForSeconds(
            Random.Range(
                0.7f,
                Mathf.Max(0.8f, unexpectedTurnPause)));

        if (dialogueStopped)
            yield break;

        isPausedForUnexpectedTurn = false;

        if (state == ResidentState.Routine)
        {
            agent.isStopped = false;
            ChooseNextRoutinePoint();
        }
    }

    // ==================================================
    // NAVIGATION
    // ==================================================

    private void MoveTo(Vector3 position)
    {
        if (dialogueStopped ||
            agent == null ||
            !agent.isOnNavMesh)
            return;

        if (!NavMesh.SamplePosition(
            position,
            out NavMeshHit hit,
            2f,
            agent.areaMask))
            return;

        if (hasActiveDestination &&
            (hit.position - activeDestination).sqrMagnitude <= destinationUpdateThreshold * destinationUpdateThreshold &&
            (agent.pathPending || agent.hasPath))
        {
            if (agent.isStopped) agent.isStopped = false;
            return;
        }

        agent.isStopped = false;
        if (agent.SetDestination(hit.position))
        {
            activeDestination = hit.position;
            hasActiveDestination = true;
            stuckTimer = 0f;
        }
    }

    private bool HasArrived(float tolerance)
    {
        if (agent.pathPending)
            return false;

        if (!agent.hasPath)
        {
            return hasActiveDestination &&
                Vector3.Distance(
                    transform.position, activeDestination)
                <= tolerance;
        }

        return agent.remainingDistance <=
            Mathf.Max(agent.stoppingDistance, tolerance);
    }

    private void TurnToward(Vector3 position)
    {
        if (dialogueStopped)
            return;

        Vector3 direction = position - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.01f)
            return;

        Quaternion targetRotation =
            Quaternion.LookRotation(direction);

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            Time.deltaTime * 4f);
    }

    private void CheckStuckAgent()
    {
        if (dialogueStopped ||
            agent.isStopped ||
            agent.pathPending ||
            !hasActiveDestination)
        {
            stuckTimer = 0f;
            lastPosition = transform.position;
            return;
        }

        float moved = Vector3.Distance(
            transform.position, lastPosition);

        lastPosition = transform.position;

        if (moved > 0.08f)
        {
            stuckTimer = 0f;
            return;
        }

        stuckTimer += Time.deltaTime;

        if (stuckTimer < 2.5f)
            return;

        stuckTimer = 0f;
        agent.ResetPath();
        hasActiveDestination = false;

        if (state == ResidentState.Routine)
            ChooseNextRoutinePoint();
        else if (hasLastSeenPosition)
            MoveTo(lastSeenPosition);
    }

    // ==================================================
    // DIFFICULTY
    // ==================================================

    private void ApplyDifficultySettings()
    {
        if (StealthDifficultyManager.Instance == null)
            return;

        StealthDifficultyManager.Settings settings =
            StealthDifficultyManager.Instance.Current;

        detectionDistance = settings.visionRange;
        fieldOfView = settings.visionAngle;
        timeToNotice = settings.clearViewSecondsToIdentify;

        investigateDuration = settings.searchSeconds;
        closeConfrontationDistance =
            settings.confrontationDistance;

        sightMemoryTime = settings.memorySeconds;

        unexpectedTurnChancePerMinute =
            settings.unexpectedTurnChancePerMinute;
    }

    private float GetIdentifySeconds()
    {
        return StealthDifficultyManager.Instance != null
            ? StealthDifficultyManager.Instance.Current
                .clearViewSecondsToIdentify
            : 1.8f;
    }

    private float GetMemorySeconds()
    {
        return StealthDifficultyManager.Instance != null
            ? StealthDifficultyManager.Instance.Current.memorySeconds
            : sightMemoryTime;
    }

    private void UpdateSuspicionDecay()
    {
        if (dialogueStopped)
            return;

        if (state != ResidentState.Routine &&
            state != ResidentState.Curious)
            return;

        if (CanSeePlayer(out _))
            return;

        float decay =
            StealthDifficultyManager.Instance != null
            ? StealthDifficultyManager.Instance.Current
                .suspicionDecayPerSecond
            : 8f;

        suspicion = Mathf.Max(
            0f, suspicion - decay * Time.deltaTime);
    }

    private void UpdateAnimator()
    {
        if (animator == null)
            return;

        float speed = agent != null
            ? agent.velocity.magnitude
            : 0f;

        if (dialogueStopped)
            speed = 0f;

        animator.SetFloat("Speed", speed);

        animator.SetBool(
            "IsChasing",
            !dialogueStopped &&
            state == ResidentState.Confronting);
    }

    private void LockEncounterRoomInteractions()
    {
        if (encounterRoom == null)
            encounterRoom = GetRoomPlayerIsIn();

        if (encounterRoom != null)
            encounterRoom.SetPuzzleInteractionsLocked(true);
    }

    private void UnlockEncounterRoomInteractions()
    {
        if (encounterRoom != null)
            encounterRoom.SetPuzzleInteractionsLocked(false);
    }

    private void RestoreSafeTrigger()
    {
        if (safeTrigger != null && safeTriggerStateCaptured)
            safeTrigger.enabled = originalSafeTriggerEnabled;
    }

    // ==================================================
    // RESET
    // ==================================================

    public void ResetResident()
    {
        UnlockEncounterRoomInteractions();
        RestoreSafeTrigger();
        encounterRoom = null;
        hasEscapedConfrontation = false;
        hasEscapedBefore = false;
        escapeTimerRunning = false;
        escapeWarningShown = false;
        recoveryTimerRunning = false;
        recoveryTimer = 0f;
        reentryDialogueTriggered = false;

        if (agent == null || !agent.isOnNavMesh)
            return;

        if (pauseRoutine != null)
        {
            StopCoroutine(pauseRoutine);
            pauseRoutine = null;
        }

        if (unexpectedRoutine != null)
        {
            StopCoroutine(unexpectedRoutine);
            unexpectedRoutine = null;
        }

        dialogueStopped = false;
        dialogueTriggered = false;

        agent.ResetPath();
        agent.velocity = Vector3.zero;
        agent.updateRotation = originalAgentUpdateRotation;
        agent.isStopped = false;

        if (animator != null && originalAnimatorStateCaptured)
            animator.applyRootMotion = originalAnimatorApplyRootMotion;

        state = ResidentState.Routine;

        playerDetected = false;
        playerIdentified = false;

        noticeTimer = 0f;
        visibleTime = 0f;
        memoryTimer = 0f;
        investigateTimer = 0f;
        curiosityTimer = 0f;
        suspicion = 0f;
        stuckTimer = 0f;

        hidingSpotSearchAttempted = false;
        currentSpotBeingSearched = null;
        hasActiveDestination = false;
        hasLastSeenPosition = false;

        routinePauseRunning = false;
        isPausedForUnexpectedTurn = false;

        ChooseNextRoutinePoint();
    }
}
