
using JetBrains.Annotations;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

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
        CaughtPlayer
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

    [Min(0.5f)]
    public float minimumDialogueDistance = 2.5f;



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

    private Vector3 lastPosition;
    private Vector3 activeDestination;
    private bool hasActiveDestination;

    private Quaternion dialogueRotation;

    // Preserve controller settings so they can be restored when the resident resets.
    private bool originalAgentUpdateRotation = true;
    private bool originalAnimatorApplyRootMotion;
    private bool originalAnimatorStateCaptured;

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

            if (dialogueStopped ||
                player == null ||
                state == ResidentState.CaughtPlayer)
                continue;

            bool canSeePlayer =
                CanSeePlayer(out float distanceToPlayer);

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

                if (state == ResidentState.Confronting &&
                    memoryTimer <= 0f)
                {
                    playerIdentified = false;
                    state = ResidentState.Investigating;
                    investigateTimer = investigateDuration;

                    if (hasLastSeenPosition)
                        MoveTo(lastSeenPosition);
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

        if (flatDirection.sqrMagnitude > 0.001f &&
            Vector3.Angle(
                transform.forward,
                flatDirection) > fieldOfView * 0.5f)
            return false;

        if (visionBlockers.value == 0)
            return true;

        if (Physics.Raycast(
            eye,
            toPlayer / distance,
            out RaycastHit hit,
            distance,
            visionBlockers,
            QueryTriggerInteraction.Ignore))
        {
            return hit.transform == player ||
                   hit.transform.IsChildOf(player);
        }

        return true;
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
        if (dialogueStopped || player == null)
            return;

        if (IsPlayerHidden())
        {
            playerIdentified = false;
            playerDetected = false;
            visibleTime = 0f;

            state = ResidentState.Investigating;
            investigateTimer = investigateDuration;
            hidingSpotSearchAttempted = false;

            if (hasLastSeenPosition)
                MoveTo(lastSeenPosition);

            return;
        }

        float distance = Vector3.Distance(
            transform.position,
            player.position);

        // Reached interaction distance: stop, face the player,
        // and start the dialogue.
        if (distance <= minimumDialogueDistance)
        {
            StopAgentForDialogue();
            FacePlayerForDialogue();
            StartCaughtDialogue();
            return;
        }

        // Approach only until the minimum distance is reached.
        agent.speed = confrontationSpeed;
        MoveTo(player.position);
    }

    private void CatchPlayer()
    {
        if (dialogueStopped ||
            state == ResidentState.CaughtPlayer)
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
        if (dialogueTriggered ||
            caughtDialogue == null ||
            DialogueManager.Instance == null)
            return;

        dialogueTriggered = true;

        // Force exit from the safe, solved or unsolved.
        if (safeTrigger != null)
        {
            Debug.Log("[AI] Player caught. Forcing exit from safe.");
            safeTrigger.ForceExitSafe();
        }
        else
        {
            Debug.LogError("[AI] SafeTrigger reference is missing!");
        }

        StopAgentForDialogue();
        FacePlayerForDialogue();

        DialogueManager.Instance.StartDialogue(caughtDialogue);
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
        if (rooms == null || rooms.Length == 0)
            rooms = FindObjectsOfType<HouseholdRoomZone>();

        foreach (HouseholdRoomZone room in rooms)
        {
            if (room != null &&
                room.PlayerInside &&
                room.PlayerTransform == player)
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

    // ==================================================
    // RESET
    // ==================================================

    public void ResetResident()
    {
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
