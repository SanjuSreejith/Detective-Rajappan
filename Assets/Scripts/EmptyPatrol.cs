using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyPatrol : MonoBehaviour
{
    private enum AIState { Patrol, Chase, Investigate, Search, ReturnToPatrol, Caught }

    [Header("References")]
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private Transform player;
    [SerializeField] private Animator animator;
    [SerializeField, Tooltip("Starts once when the enemy detects the player or catches them.")] private DialogueNode caughtDialogue;

    [Header("Patrol")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField, Min(0f)] private float patrolSpeed = 2f;
    [SerializeField, Min(0f)] private float waitAtPatrolPoint = 1f;
    [SerializeField, Min(0.05f)] private float patrolArrivalDistance = 0.4f;

    [Header("Vision")]
    [SerializeField, Min(0f)] private float detectionDistance = 10f;
    [SerializeField, Range(1f, 360f)] private float fieldOfView = 110f;
    [SerializeField, Min(0f)] private float timeToNotice = 0.35f;
    [SerializeField, Min(0f)] private float eyeHeight = 1.6f;
    [SerializeField, Min(0f)] private float playerAimHeight = 1.0f;
    [SerializeField] private LayerMask visionBlockers = ~0;

    [Header("Chase")]
    [SerializeField, Min(0f)] private float chaseSpeed = 4.5f;
    [SerializeField, Min(0.1f)] private float maximumChaseTime = 12f;
    [SerializeField, Min(0f)] private float catchDistance = 1.3f;
    [SerializeField, Min(0.1f)] private float sightMemoryTime = 4f;

    [Header("Search")]
    [SerializeField, Min(0f)] private float searchDuration = 5f;
    [SerializeField, Min(0f)] private float searchRadius = 4f;
    [SerializeField, Min(0.1f)] private float searchPause = 0.8f;

    [Header("Navigation")]
    [SerializeField, Min(0.1f)] private float destinationSampleRadius = 2f;
    [SerializeField, Min(0.1f)] private float stuckCheckInterval = 1f;
    [SerializeField, Min(0f)] private float minimumProgress = 0.08f;
    [SerializeField, Min(0.1f)] private float stuckRecoveryTime = 2.5f;

    [Header("Runtime (read only)")]
    [SerializeField] public bool playerDetected;
    [SerializeField] private Vector3 lastKnownPosition;
    [SerializeField] private string currentStateName;

    private AIState state = AIState.Patrol;
    private int currentPatrolIndex = -1;
    private float patrolWaitTimer;
    private float noticeTimer;
    private float chaseTimer;
    private float lostSightTimer;
    private float searchTimer;
    private float searchPauseTimer;
    private float stuckCheckTimer;
    private float stuckTimer;
    private float previousRemainingDistance;
    private int searchAttempts;
    private int stuckRecoveries;
    private Vector3 lastPosition;
    private Vector3 activeDestination;
    private bool hasActiveDestination;
    private bool dialogueTriggered;

    public bool PlayerDetected => playerDetected;
    public Vector3 LastKnownPosition => lastKnownPosition;

    private void Reset()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    private void Awake()
    {
        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
                player = playerObject.transform;
        }
    }

    private void Start()
    {
        if (agent == null)
        {
            Debug.LogError("EnemyPatrol requires a NavMeshAgent.", this);
            enabled = false;
            return;
        }

        if (!agent.isOnNavMesh)
        {
            Debug.LogError("EnemyPatrol's NavMeshAgent is not on a baked NavMesh.", this);
            enabled = false;
            return;
        }

        agent.autoRepath = true;
        agent.isStopped = false;
        lastPosition = transform.position;
        lastKnownPosition = transform.position;
        currentStateName = state.ToString();
        agent.speed = patrolSpeed;
        ChooseNextPatrolPoint();
    }

    private void Update()
    {
        if (agent == null || !agent.isOnNavMesh || state == AIState.Caught)
            return;

        bool canSeePlayer = CanSeePlayer(out float distanceToPlayer);
        UpdatePerception(canSeePlayer, distanceToPlayer);

        if (state == AIState.Chase && player != null &&
            FlatDistance(transform.position, player.position) <= catchDistance)
        {
            CatchPlayer();
            return;
        }

        switch (state)
        {
            case AIState.Patrol:
                TickPatrol();
                break;
            case AIState.Chase:
                TickChase(canSeePlayer);
                break;
            case AIState.Investigate:
                TickInvestigate();
                break;
            case AIState.Search:
                TickSearch();
                break;
            case AIState.ReturnToPatrol:
                TickReturnToPatrol();
                break;
        }

        CheckForStuckAgent();
        UpdateAnimator();
    }

    private void UpdatePerception(bool canSeePlayer, float distanceToPlayer)
    {
        if (canSeePlayer && player != null)
        {
            lastKnownPosition = player.position;
            lostSightTimer = 0f;

            if (state == AIState.Chase)
            {
                playerDetected = true;
                return;
            }

            // A target found while investigating/searching is recognized immediately.
            if (state == AIState.Investigate || state == AIState.Search)
            {
                playerDetected = true;
                EnterState(AIState.Chase);
                return;
            }

            float closeness = detectionDistance > 0f
                ? 1f - Mathf.Clamp01(distanceToPlayer / detectionDistance)
                : 1f;
            noticeTimer += Time.deltaTime * Mathf.Lerp(0.7f, 1.5f, closeness);
            playerDetected = noticeTimer >= timeToNotice;
            if (playerDetected)
                EnterState(AIState.Chase);
        }
        else
        {
            playerDetected = false;
            noticeTimer = Mathf.Max(0f, noticeTimer - Time.deltaTime * 2f);

            if (state == AIState.Chase)
            {
                lostSightTimer += Time.deltaTime;
                if (lostSightTimer >= sightMemoryTime)
                    EnterState(AIState.Investigate);
            }
        }
    }

    private bool CanSeePlayer(out float distance)
    {
        distance = 0f;
        if (player == null)
            return false;

        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = player.position + Vector3.up * playerAimHeight;
        Vector3 toPlayer = target - eye;
        distance = toPlayer.magnitude;
        if (distance > detectionDistance || distance <= 0.001f)
            return false;

        Vector3 flatDirection = player.position - transform.position;
        flatDirection.y = 0f;
        if (flatDirection.sqrMagnitude < 0.001f ||
            Vector3.Angle(transform.forward, flatDirection) > fieldOfView * 0.5f)
            return false;

        if (visionBlockers.value == 0)
            return true;

        if (Physics.Raycast(eye, toPlayer / distance, out RaycastHit hit, distance,
            visionBlockers, QueryTriggerInteraction.Ignore))
        {
            return hit.transform == player || hit.transform.IsChildOf(player);
        }

        return true;
    }

    private void TickPatrol()
    {
        agent.speed = patrolSpeed;
        if (!HasValidPatrolPoints())
        {
            agent.isStopped = true;
            return;
        }

        if (patrolWaitTimer > 0f)
        {
            patrolWaitTimer -= Time.deltaTime;
            agent.isStopped = true;
            if (patrolWaitTimer <= 0f)
                ChooseNextPatrolPoint();
            return;
        }

        agent.isStopped = false;
        if (HasArrived(patrolArrivalDistance))
        {
            agent.isStopped = true;
            patrolWaitTimer = waitAtPatrolPoint;
            if (patrolWaitTimer <= 0f)
                ChooseNextPatrolPoint();
        }
    }

    private void TickChase(bool canSeePlayer)
    {
        agent.speed = chaseSpeed;
        agent.isStopped = false;
        chaseTimer += Time.deltaTime;

        if (chaseTimer >= maximumChaseTime)
        {
            EnterState(AIState.ReturnToPatrol);
            return;
        }

        if (canSeePlayer && player != null)
        {
            SetDestinationWhenChanged(player.position, 0.5f);
            return;
        }

        // Keep moving toward the last sighting while the perception timer runs.
        SetDestinationWhenChanged(lastKnownPosition, 0.25f);
        if (HasArrived(0.5f))
            EnterState(AIState.Investigate);
    }

    private void TickInvestigate()
    {
        agent.speed = patrolSpeed * 1.15f;
        agent.isStopped = false;
        SetDestinationWhenChanged(lastKnownPosition, 0.25f);
        if (HasArrived(0.5f))
            EnterState(AIState.Search);
    }

    private void TickSearch()
    {
        agent.speed = patrolSpeed;
        searchTimer += Time.deltaTime;
        if (searchTimer >= searchDuration)
        {
            EnterState(AIState.ReturnToPatrol);
            return;
        }

        if (searchPauseTimer > 0f)
        {
            searchPauseTimer -= Time.deltaTime;
            agent.isStopped = true;
            return;
        }

        if (!hasActiveDestination || HasArrived(0.4f))
        {
            if (searchAttempts >= 5 || !ChooseSearchPoint())
            {
                EnterState(AIState.ReturnToPatrol);
                return;
            }
            searchAttempts++;
            searchPauseTimer = searchPause;
        }
        else
        {
            agent.isStopped = false;
        }
    }

    private void TickReturnToPatrol()
    {
        agent.speed = patrolSpeed * 1.2f;
        if (!HasValidPatrolPoints())
        {
            EnterState(AIState.Patrol);
            return;
        }

        if (!hasActiveDestination || HasArrived(patrolArrivalDistance))
        {
            Transform nearest = GetNearestPatrolPoint();
            if (nearest == null)
            {
                EnterState(AIState.Patrol);
                return;
            }
            currentPatrolIndex = System.Array.IndexOf(patrolPoints, nearest);
            SetDestinationWhenChanged(nearest.position, 0f);
        }

        agent.isStopped = false;
        if (HasArrived(patrolArrivalDistance))
        {
            EnterState(AIState.Patrol);
            ChooseNextPatrolPoint();
        }
    }

    private void EnterState(AIState nextState)
    {
        if (state == nextState)
            return;

        state = nextState;
        currentStateName = state.ToString();
        stuckTimer = 0f;
        stuckCheckTimer = 0f;
        stuckRecoveries = 0;
        hasActiveDestination = false;
        agent.isStopped = false;

        switch (state)
        {
            case AIState.Chase:
                chaseTimer = 0f;
                lostSightTimer = 0f;
                StartDialogueOnce();
                break;
            case AIState.Investigate:
                playerDetected = false;
                break;
            case AIState.Search:
                searchTimer = 0f;
                searchPauseTimer = 0f;
                searchAttempts = 0;
                hasActiveDestination = false;
                break;
            case AIState.ReturnToPatrol:
                playerDetected = false;
                hasActiveDestination = false;
                break;
        }
    }

    private void ChooseNextPatrolPoint()
    {
        if (!HasValidPatrolPoints())
        {
            hasActiveDestination = false;
            return;
        }

        int validCount = 0;
        for (int i = 0; i < patrolPoints.Length; i++)
            if (patrolPoints[i] != null) validCount++;

        bool canAvoidPrevious = validCount > 1 && currentPatrolIndex >= 0 &&
            currentPatrolIndex < patrolPoints.Length && patrolPoints[currentPatrolIndex] != null;
        int choice = Random.Range(0, canAvoidPrevious ? validCount - 1 : validCount);
        int selectedIndex = -1;

        for (int i = 0; i < patrolPoints.Length; i++)
        {
            if (patrolPoints[i] == null || (canAvoidPrevious && i == currentPatrolIndex))
                continue;
            if (choice-- == 0)
            {
                selectedIndex = i;
                break;
            }
        }

        if (selectedIndex < 0)
            return;

        currentPatrolIndex = selectedIndex;
        SetDestinationWhenChanged(patrolPoints[selectedIndex].position, 0f);
    }

    private bool ChooseSearchPoint()
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector2 offset = Random.insideUnitCircle * searchRadius;
            Vector3 candidate = lastKnownPosition + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit,
                destinationSampleRadius, agent.areaMask))
            {
                SetDestinationWhenChanged(hit.position, 0f);
                agent.isStopped = false;
                return true;
            }
        }
        return false;
    }

    private void SetDestinationWhenChanged(Vector3 destination, float changeThreshold)
    {
        if (hasActiveDestination && FlatDistance(activeDestination, destination) <= changeThreshold)
            return;

        if (!NavMesh.SamplePosition(destination, out NavMeshHit hit,
            destinationSampleRadius, agent.areaMask))
        {
            hasActiveDestination = false;
            return;
        }

        if (agent.SetDestination(hit.position))
        {
            activeDestination = hit.position;
            hasActiveDestination = true;
            stuckTimer = 0f;
            stuckCheckTimer = 0f;
            previousRemainingDistance = float.PositiveInfinity;
        }
    }

    private bool HasArrived(float tolerance)
    {
        if (agent.pathPending)
            return false;
        if (!agent.hasPath)
            return hasActiveDestination && FlatDistance(transform.position, activeDestination) <= tolerance;
        return agent.remainingDistance <= Mathf.Max(agent.stoppingDistance, tolerance);
    }

    private void CheckForStuckAgent()
    {
        if (agent.isStopped || agent.pathPending || !hasActiveDestination)
        {
            stuckTimer = 0f;
            return;
        }

        stuckCheckTimer += Time.deltaTime;
        if (stuckCheckTimer < Mathf.Max(0.1f, stuckCheckInterval))
            return;
        stuckCheckTimer = 0f;

        bool invalidPath = agent.pathStatus == NavMeshPathStatus.PathInvalid;
        float moved = FlatDistance(transform.position, lastPosition);
        bool madeProgress = agent.remainingDistance < previousRemainingDistance - minimumProgress;
        lastPosition = transform.position;
        previousRemainingDistance = agent.remainingDistance;

        if (!invalidPath && (moved >= minimumProgress || madeProgress))
        {
            stuckTimer = 0f;
            stuckRecoveries = 0;
            return;
        }

        stuckTimer += Mathf.Max(0.1f, stuckCheckInterval);
        if (stuckTimer < stuckRecoveryTime)
            return;

        stuckTimer = 0f;
        stuckRecoveries++;
        agent.ResetPath();
        hasActiveDestination = false;

        if (state == AIState.Patrol)
        {
            ChooseNextPatrolPoint();
        }
        else if (state == AIState.Search)
        {
            if (!ChooseSearchPoint())
                EnterState(AIState.ReturnToPatrol);
        }
        else if (stuckRecoveries >= 2)
        {
            EnterState(AIState.ReturnToPatrol);
        }
        else if (state == AIState.Chase && player != null && playerDetected)
        {
            SetDestinationWhenChanged(player.position, 0f);
        }
        else
        {
            SetDestinationWhenChanged(lastKnownPosition, 0f);
        }
    }

    private bool HasValidPatrolPoints()
    {
        if (patrolPoints == null)
            return false;
        for (int i = 0; i < patrolPoints.Length; i++)
            if (patrolPoints[i] != null) return true;
        return false;
    }

    private Transform GetNearestPatrolPoint()
    {
        Transform nearest = null;
        float nearestDistance = float.PositiveInfinity;
        if (patrolPoints == null)
            return null;

        foreach (Transform point in patrolPoints)
        {
            if (point == null)
                continue;
            float distance = FlatDistance(transform.position, point.position);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = point;
            }
        }
        return nearest;
    }

    private void CatchPlayer()
    {
        if (state == AIState.Caught)
            return;

        EnterState(AIState.Caught);
        playerDetected = false;
        agent.isStopped = true;
        agent.ResetPath();
        FaceTowards(player.position);

        StartDialogueOnce();
    }

    private void StartDialogueOnce()
    {
        if (dialogueTriggered) return;
        if (caughtDialogue == null)
        {
            Debug.LogWarning("Assign a DialogueNode to Caught Dialogue in the EnemyPatrol Inspector.", this);
            return;
        }
        if (DialogueManager.Instance == null)
        {
            Debug.LogWarning("DialogueManager.Instance is missing, so the enemy dialogue cannot start.", this);
            return;
        }
        dialogueTriggered = true;
        DialogueManager.Instance.StartDialogue(caughtDialogue);
    }

    private void FaceTowards(Vector3 target)
    {
        Vector3 direction = target - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(direction);
    }

    private float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private void UpdateAnimator()
    {
        if (animator == null)
            return;

        animator.SetFloat("Speed", agent.velocity.magnitude);
        animator.SetBool("IsChasing", state == AIState.Chase);
    }

    public void ResetEnemy()
    {
        if (agent == null || !agent.isOnNavMesh)
            return;

        agent.isStopped = false;
        agent.ResetPath();
        state = AIState.Patrol;
        currentStateName = state.ToString();
        dialogueTriggered = false;
        playerDetected = false;
        noticeTimer = 0f;
        chaseTimer = 0f;
        lostSightTimer = 0f;
        searchTimer = 0f;
        searchPauseTimer = 0f;
        patrolWaitTimer = 0f;
        stuckTimer = 0f;
        stuckRecoveries = 0;
        hasActiveDestination = false;
        lastKnownPosition = transform.position;
        ChooseNextPatrolPoint();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionDistance);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, catchDistance);

        Gizmos.color = Color.cyan;
        if (patrolPoints != null)
        {
            foreach (Transform point in patrolPoints)
            {
                if (point == null)
                    continue;
                Gizmos.DrawSphere(point.position, 0.18f);
                Gizmos.DrawLine(transform.position, point.position);
            }
        }

        Vector3 left = Quaternion.Euler(0f, -fieldOfView * 0.5f, 0f) * transform.forward;
        Vector3 right = Quaternion.Euler(0f, fieldOfView * 0.5f, 0f) * transform.forward;
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(transform.position + Vector3.up * eyeHeight,
            transform.position + Vector3.up * eyeHeight + left * detectionDistance);
        Gizmos.DrawLine(transform.position + Vector3.up * eyeHeight,
            transform.position + Vector3.up * eyeHeight + right * detectionDistance);

        if (player != null)
        {
            Gizmos.color = playerDetected ? Color.red : Color.green;
            Gizmos.DrawLine(transform.position + Vector3.up * eyeHeight,
                player.position + Vector3.up * playerAimHeight);
        }

        Gizmos.color = Color.magenta;
        Gizmos.DrawSphere(lastKnownPosition, 0.2f);
    }
}








