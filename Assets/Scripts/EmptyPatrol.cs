using UnityEngine;

public class EnemyPatrol : MonoBehaviour
{
    [Header("Patrol Points")]
    public Transform[] patrolPoints;

    [Header("Patrol")]
    public float patrolSpeed = 2f;
    public float pointReachDistance = 0.3f;
    public float waitAtPoint = 1.5f;

    [Tooltip("Maximum distance the enemy can go from its patrol route before returning")]
    public float maxPatrolRadius = 10f;

    [Tooltip("How strictly the enemy stays near patrol points (0 = loose, 1 = strict)")]
    [Range(0f, 1f)]
    public float patrolStrictness = 0.7f;

    [Header("Player Detection")]
    public Transform player;
    [Tooltip("How far the suspect can see.")]
    public float detectionDistance = 8f;
    [Range(1f, 360f)]
    [Tooltip("Field of view of the suspect.")]
    public float fieldOfView = 100f;
    [Tooltip("Layers that block vision, such as walls.")]
    public LayerMask obstacleLayer;

    [Header("Chase")]
    public float chaseSpeed = 4f;
    [Tooltip("Distance at which the detective is caught.")]
    public float catchDistance = 1.5f;
    [Tooltip("Maximum distance the enemy will chase before giving up")]
    public float maxChaseDistance = 15f;
    [Tooltip("How long the enemy will chase before giving up.")]
    public float maxChaseTime = 10f;

    [Header("Lost Player")]
    public float searchTime = 3f;
    [Tooltip("Search radius around last known position.")]
    public float searchRadius = 5f;

    [Header("Caught Dialogue")]
    public DialogueNode caughtDialogue;

    [Header("Obstacle Avoidance")]
    [Tooltip("Distance to check for obstacles ahead")]
    public float obstacleCheckDistance = 1.5f;
    [Tooltip("Layers that are considered obstacles for movement")]
    public LayerMask obstacleAvoidanceLayer;

    [HideInInspector]
    public bool playerDetected;
    [HideInInspector]
    public Vector3 lastKnownPosition;

    private Transform currentPatrolPoint;
    private int currentPatrolIndex = -1;
    private float waitTimer;
    private float searchTimer;
    private float chaseTimer;
    private bool waitingAtPoint;
    private bool playerCaught;
    private EnemyState currentState = EnemyState.Patrol;
    private Vector3 patrolCenter;
    private float currentPatrolRadius;

    private enum EnemyState
    {
        Patrol,
        Chase,
        Search,
        ReturnToPatrol,
        Caught
    }

    private void Start()
    {
        CalculatePatrolCenter();
        ChooseRandomPatrolPoint();

        if (player == null)
        {
            GameObject foundPlayer = GameObject.FindGameObjectWithTag("Player");
            if (foundPlayer != null)
                player = foundPlayer.transform;
        }
    }

    private void Update()
    {
        if (player == null)
            return;

        // ==========================================
        // CATCH PLAYER REGARDLESS OF DETECTION/FOV
        // ==========================================
        float distanceToPlayer = FlatDistance(transform.position, player.position);

        if (!playerCaught && distanceToPlayer <= catchDistance)
        {
            CatchPlayer();
            return;
        }

        // ==========================================
        // CHECK PATROL AREA LIMITS
        // ==========================================
        float distanceFromPatrolCenter = FlatDistance(transform.position, patrolCenter);

        // If enemy is too far from patrol area, force return
        if (currentState != EnemyState.Caught &&
            distanceFromPatrolCenter > maxPatrolRadius)
        {
            if (currentState == EnemyState.Chase && distanceFromPatrolCenter > maxChaseDistance)
            {
                // Give up chase if too far from patrol area
                Debug.Log("Enemy gave up chase - too far from patrol area!");
                playerDetected = false;
                currentState = EnemyState.ReturnToPatrol;
                searchTimer = 0;
            }
            else if (currentState != EnemyState.ReturnToPatrol && currentState != EnemyState.Chase)
            {
                currentState = EnemyState.ReturnToPatrol;
            }
        }

        // ==========================================
        // VISION DETECTION
        // ==========================================
        bool canSeePlayer = CheckPlayerDetection();

        if (canSeePlayer && distanceFromPatrolCenter <= maxChaseDistance)
        {
            playerDetected = true;
            lastKnownPosition = player.position;
            chaseTimer = maxChaseTime;

            if (!playerCaught && currentState != EnemyState.ReturnToPatrol)
                currentState = EnemyState.Chase;
        }
        else if (playerDetected && currentState == EnemyState.Chase)
        {
            playerDetected = false;

            // Only search if within patrol area
            if (distanceFromPatrolCenter <= maxPatrolRadius * patrolStrictness)
            {
                currentState = EnemyState.Search;
                searchTimer = searchTime;
                Debug.Log("Lost sight of detective!");
            }
            else
            {
                currentState = EnemyState.ReturnToPatrol;
            }
        }

        // ==========================================
        // AI STATE
        // ==========================================
        switch (currentState)
        {
            case EnemyState.Patrol:
                Patrol();
                break;

            case EnemyState.Chase:
                ChasePlayer();
                break;

            case EnemyState.Search:
                SearchLastKnownPosition();
                break;

            case EnemyState.ReturnToPatrol:
                ReturnToPatrolArea();
                break;

            case EnemyState.Caught:
                break;
        }
    }

    // =========================================================
    // PLAYER DETECTION (FIXED)
    // =========================================================
    private bool CheckPlayerDetection()
    {
        if (player == null)
            return false;

        Vector3 enemyEyePosition = transform.position + Vector3.up * 1.5f;
        Vector3 playerTargetPosition = player.position + Vector3.up * 1f;
        Vector3 directionToPlayer = playerTargetPosition - enemyEyePosition;
        float distanceToPlayer = directionToPlayer.magnitude;

        // Too far away
        if (distanceToPlayer > detectionDistance)
            return false;

        Vector3 flatDirection = player.position - transform.position;
        flatDirection.y = 0f;

        // Check FOV
        float angle = Vector3.Angle(transform.forward, flatDirection.normalized);
        if (angle > fieldOfView / 2f)
            return false;

        // Check if wall/obstacle is blocking vision
        if (Physics.Raycast(
            enemyEyePosition,
            directionToPlayer.normalized,
            out RaycastHit hit,
            distanceToPlayer,
            obstacleLayer))
        {
            return false;
        }

        return true;
    }

    // =========================================================
    // PATROL
    // =========================================================
    private void Patrol()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
            return;

        if (currentPatrolPoint == null)
        {
            ChooseRandomPatrolPoint();
            return;
        }

        if (waitingAtPoint)
        {
            waitTimer -= Time.deltaTime;

            if (waitTimer <= 0f)
            {
                waitingAtPoint = false;
                ChooseRandomPatrolPoint();
            }

            return;
        }

        // Check for obstacles before moving
        if (HasObstacleInFront())
        {
            waitTimer = waitAtPoint * 0.5f;
            waitingAtPoint = true;
            return;
        }

        MoveTowards(currentPatrolPoint.position, patrolSpeed);

        float distance = FlatDistance(
            transform.position,
            currentPatrolPoint.position
        );

        if (distance <= pointReachDistance)
        {
            waitingAtPoint = true;
            waitTimer = waitAtPoint;
        }
    }

    private void ChooseRandomPatrolPoint()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
            return;

        if (patrolPoints.Length == 1)
        {
            currentPatrolIndex = 0;
            currentPatrolPoint = patrolPoints[0];
            return;
        }

        int newIndex;
        do
        {
            newIndex = Random.Range(0, patrolPoints.Length);
        }
        while (newIndex == currentPatrolIndex);

        currentPatrolIndex = newIndex;
        currentPatrolPoint = patrolPoints[newIndex];
    }

    // =========================================================
    // CHASE (LIMITED)
    // =========================================================
    private void ChasePlayer()
    {
        if (player == null)
            return;

        chaseTimer -= Time.deltaTime;
        float distanceFromPatrolCenter = FlatDistance(transform.position, patrolCenter);

        // Give up chase if timeout or too far from patrol area
        if (chaseTimer <= 0f || distanceFromPatrolCenter > maxChaseDistance)
        {
            Debug.Log("Enemy gave up chase - returning to patrol!");
            playerDetected = false;
            currentState = EnemyState.ReturnToPatrol;
            return;
        }

        float distance = FlatDistance(transform.position, player.position);

        if (distance <= catchDistance)
        {
            CatchPlayer();
            return;
        }

        // Check for obstacles before chasing
        if (HasObstacleInFront())
        {
            TryNavigateObstacle();
            return;
        }

        MoveTowards(player.position, chaseSpeed);
    }

    // =========================================================
    // SEARCH (LIMITED)
    // =========================================================
    private void SearchLastKnownPosition()
    {
        float distance = FlatDistance(
            transform.position,
            lastKnownPosition
        );

        if (distance > pointReachDistance)
        {
            // Check for obstacles during search
            if (HasObstacleInFront())
            {
                TryNavigateObstacle();
                return;
            }

            MoveTowards(
                lastKnownPosition,
                patrolSpeed
            );

            return;
        }

        searchTimer -= Time.deltaTime;

        if (searchTimer <= 0f)
        {
            Debug.Log("Detective escaped. Returning to patrol.");
            currentState = EnemyState.Patrol;
            waitingAtPoint = false;
            ChooseRandomPatrolPoint();
        }
    }

    // =========================================================
    // RETURN TO PATROL (NEW)
    // =========================================================
    private void ReturnToPatrolArea()
    {
        // Find nearest patrol point
        Transform nearestPoint = GetNearestPatrolPoint();

        if (nearestPoint == null)
        {
            currentState = EnemyState.Patrol;
            return;
        }

        float distanceToPoint = FlatDistance(transform.position, nearestPoint.position);

        // Check if we've reached the patrol area
        if (distanceToPoint <= pointReachDistance)
        {
            currentState = EnemyState.Patrol;
            currentPatrolPoint = nearestPoint;
            ChooseRandomPatrolPoint();
            waitingAtPoint = false;
            return;
        }

        // Move towards nearest patrol point
        if (HasObstacleInFront())
        {
            TryNavigateObstacle();
            return;
        }

        MoveTowards(nearestPoint.position, patrolSpeed * 1.3f); // Move a bit faster when returning
    }

    private Transform GetNearestPatrolPoint()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
            return null;

        Transform nearest = patrolPoints[0];
        float nearestDistance = FlatDistance(transform.position, nearest.position);

        foreach (Transform point in patrolPoints)
        {
            if (point == null) continue;

            float distance = FlatDistance(transform.position, point.position);
            if (distance < nearestDistance)
            {
                nearest = point;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    // =========================================================
    // OBSTACLE AVOIDANCE
    // =========================================================
    private bool HasObstacleInFront()
    {
        Vector3 checkPosition = transform.position + Vector3.up * 0.5f;
        Vector3 direction = transform.forward;

        // Check for obstacles in front
        if (Physics.Raycast(
            checkPosition,
            direction,
            out RaycastHit hit,
            obstacleCheckDistance,
            obstacleAvoidanceLayer))
        {
            return true;
        }

        // Check slightly to the sides as well
        float sideAngle = 15f;
        Vector3 leftDirection = Quaternion.Euler(0, -sideAngle, 0) * direction;
        Vector3 rightDirection = Quaternion.Euler(0, sideAngle, 0) * direction;

        if (Physics.Raycast(checkPosition, leftDirection, obstacleCheckDistance, obstacleAvoidanceLayer) ||
            Physics.Raycast(checkPosition, rightDirection, obstacleCheckDistance, obstacleAvoidanceLayer))
        {
            return true;
        }

        return false;
    }

    private void TryNavigateObstacle()
    {
        float[] angles = { 30f, -30f, 60f, -60f };

        foreach (float angle in angles)
        {
            Vector3 newDirection = Quaternion.Euler(0, angle, 0) * transform.forward;

            if (!Physics.Raycast(
                transform.position + Vector3.up * 0.5f,
                newDirection,
                obstacleCheckDistance * 0.8f,
                obstacleAvoidanceLayer))
            {
                Vector3 targetPosition = transform.position + newDirection * 0.5f;
                MoveTowards(targetPosition, patrolSpeed);
                return;
            }
        }

        Debug.Log("Enemy stuck - waiting");
    }

    // =========================================================
    // CAUGHT
    // =========================================================
    private void CatchPlayer()
    {
        if (playerCaught)
            return;

        playerCaught = true;
        playerDetected = false;
        currentState = EnemyState.Caught;

        LookAtTarget(player.position);

        Debug.Log("DETECTIVE CAUGHT!");

        if (DialogueManager.Instance != null && caughtDialogue != null)
        {
            DialogueManager.Instance.StartDialogue(caughtDialogue);
        }
        else
        {
            Debug.LogWarning("DialogueManager or caughtDialogue is missing.");
        }
    }

    // =========================================================
    // MOVEMENT
    // =========================================================
    private void MoveTowards(Vector3 destination, float speed)
    {
        Vector3 targetPosition = destination;
        targetPosition.y = transform.position.y;

        transform.position = Vector3.MoveTowards(
            transform.position,
            targetPosition,
            speed * Time.deltaTime
        );

        LookAtTarget(targetPosition);
    }

    private void LookAtTarget(Vector3 target)
    {
        Vector3 direction = target - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    private float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // =========================================================
    // PATROL AREA CALCULATION
    // =========================================================
    private void CalculatePatrolCenter()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
        {
            patrolCenter = transform.position;
            currentPatrolRadius = maxPatrolRadius;
            return;
        }

        // Calculate center of all patrol points
        Vector3 sum = Vector3.zero;
        int validPoints = 0;

        foreach (Transform point in patrolPoints)
        {
            if (point != null)
            {
                sum += point.position;
                validPoints++;
            }
        }

        if (validPoints > 0)
        {
            patrolCenter = sum / validPoints;
        }
        else
        {
            patrolCenter = transform.position;
        }

        // Calculate max radius from center to furthest patrol point
        float maxRadius = 0f;
        foreach (Transform point in patrolPoints)
        {
            if (point != null)
            {
                float distance = FlatDistance(patrolCenter, point.position);
                if (distance > maxRadius)
                {
                    maxRadius = distance;
                }
            }
        }

        // Set patrol radius based on actual patrol points plus some buffer
        currentPatrolRadius = maxRadius + (maxPatrolRadius * patrolStrictness);
        currentPatrolRadius = Mathf.Clamp(currentPatrolRadius, maxRadius, maxPatrolRadius);
    }

    // =========================================================
    // RESET
    // =========================================================
    public void ResetEnemy()
    {
        playerCaught = false;
        playerDetected = false;
        currentState = EnemyState.Patrol;
        chaseTimer = 0f;
        searchTimer = 0f;
        waitTimer = 0f;
        waitingAtPoint = false;
        ChooseRandomPatrolPoint();
    }

    // =========================================================
    // DEBUG GIZMOS
    // =========================================================
    private void OnDrawGizmosSelected()
    {
        // Detection range
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionDistance);

        // Catch range
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, catchDistance);

        // Patrol area
        if (patrolPoints != null && patrolPoints.Length > 0)
        {
            // Calculate patrol center for visualization
            Vector3 center = Vector3.zero;
            foreach (Transform point in patrolPoints)
            {
                if (point != null)
                    center += point.position;
            }
            center /= patrolPoints.Length;

            // Draw patrol area radius
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(center, maxPatrolRadius);

            // Draw max chase radius
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(center, maxChaseDistance);
        }

        // FOV lines
        Gizmos.color = Color.blue;
        Vector3 leftDirection = Quaternion.Euler(0f, -fieldOfView / 2f, 0f) * transform.forward;
        Vector3 rightDirection = Quaternion.Euler(0f, fieldOfView / 2f, 0f) * transform.forward;
        Gizmos.DrawLine(transform.position, transform.position + leftDirection * detectionDistance);
        Gizmos.DrawLine(transform.position, transform.position + rightDirection * detectionDistance);

        // Patrol points
        if (patrolPoints != null)
        {
            Gizmos.color = Color.green;
            foreach (Transform point in patrolPoints)
            {
                if (point != null)
                {
                    Gizmos.DrawSphere(point.position, 0.2f);
                    Gizmos.DrawLine(transform.position, point.position);
                }
            }
        }

        // Obstacle check distance
        Gizmos.color = Color.magenta;
        Vector3 checkPos = transform.position + Vector3.up * 0.5f;
        Gizmos.DrawLine(checkPos, checkPos + transform.forward * obstacleCheckDistance);

        // Show line to player
        if (player != null)
        {
            Gizmos.color = playerDetected ? Color.red : Color.green;
            Gizmos.DrawLine(
                transform.position + Vector3.up * 1.5f,
                player.position + Vector3.up
            );
        }

        // Show current state
#if UNITY_EDITOR
        UnityEditor.Handles.Label(transform.position + Vector3.up * 2.5f, $"State: {currentState}");
#endif
    }
}