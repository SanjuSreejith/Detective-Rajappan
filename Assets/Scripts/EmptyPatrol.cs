using UnityEngine;

public class EnemyPatrol : MonoBehaviour
{
    [Header("Patrol Points")]
    public Transform[] patrolPoints;

    [Header("Patrol")]
    public float patrolSpeed = 2f;
    public float pointReachDistance = 0.3f;
    public float waitAtPoint = 1.5f;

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

    [Header("Lost Player")]
    public float searchTime = 3f;

    [Header("Caught Dialogue")]
    public DialogueNode caughtDialogue;

    [HideInInspector]
    public bool playerDetected;

    [HideInInspector]
    public Vector3 lastKnownPosition;

    private Transform currentPatrolPoint;
    private int currentPatrolIndex = -1;

    private float waitTimer;
    private float searchTimer;

    private bool waitingAtPoint;
    private bool playerCaught;

    private EnemyState currentState = EnemyState.Patrol;

    private enum EnemyState
    {
        Patrol,
        Chase,
        Search,
        Caught
    }

    private void Start()
    {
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

        float distanceToPlayer = FlatDistance(
            transform.position,
            player.position
        );

        if (!playerCaught && distanceToPlayer <= catchDistance)
        {
            CatchPlayer();
            return;
        }

        // ==========================================
        // VISION DETECTION
        // ==========================================

        bool canSeePlayer = CheckPlayerDetection();

        if (canSeePlayer)
        {
            playerDetected = true;
            lastKnownPosition = player.position;

            if (!playerCaught)
                currentState = EnemyState.Chase;
        }
        else
        {
            if (playerDetected && currentState == EnemyState.Chase)
            {
                playerDetected = false;
                currentState = EnemyState.Search;
                searchTimer = searchTime;

                Debug.Log("Lost sight of detective!");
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

            case EnemyState.Caught:
                break;
        }
    }
    // =========================================================
    // PLAYER DETECTION
    // =========================================================

    private bool CheckPlayerDetection()
    {
        if (player == null)
            return false;

        Vector3 enemyEyePosition =
            transform.position + Vector3.up * 1.5f;

        Vector3 playerTargetPosition =
            player.position + Vector3.up * 1f;

        Vector3 directionToPlayer =
            playerTargetPosition - enemyEyePosition;

        float distanceToPlayer = directionToPlayer.magnitude;

        // Too far away
        if (distanceToPlayer > detectionDistance)
            return false;

        Vector3 flatDirection = player.position - transform.position;
        flatDirection.y = 0f;

        // Check FOV
        float angle = Vector3.Angle(
            transform.forward,
            flatDirection.normalized
        );

        if (angle > fieldOfView / 2f)
            return false;

        // Check if wall/obstacle is blocking vision
        if (Physics.Raycast(
            enemyEyePosition,
            directionToPlayer.normalized,
            out RaycastHit hit,
            distanceToPlayer))
        {
            // If the first thing we hit belongs to the player
            if (hit.transform == player ||
                hit.transform.IsChildOf(player))
            {
                return true;
            }

            // Something else is blocking the view
            return false;
        }

        return false;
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

        MoveTowards(
            currentPatrolPoint.position,
            patrolSpeed
        );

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
    // CHASE
    // =========================================================

    private void ChasePlayer()
    {
        if (player == null)
            return;

        float distance = FlatDistance(
            transform.position,
            player.position
        );

        if (distance <= catchDistance)
        {
            CatchPlayer();
            return;
        }

        MoveTowards(
            player.position,
            chaseSpeed
        );
    }

    // =========================================================
    // SEARCH
    // =========================================================

    private void SearchLastKnownPosition()
    {
        float distance = FlatDistance(
            transform.position,
            lastKnownPosition
        );

        if (distance > pointReachDistance)
        {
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

        if (DialogueManager.Instance != null &&
            caughtDialogue != null)
        {
            DialogueManager.Instance.StartDialogue(caughtDialogue);
        }
        else
        {
            Debug.LogWarning(
                "DialogueManager or caughtDialogue is missing."
            );
        }
    }

    // =========================================================
    // MOVEMENT
    // =========================================================

    private void MoveTowards(Vector3 destination, float speed)
    {
        Vector3 targetPosition = destination;

        // Keep enemy on same height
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
        Vector3 direction =
            target - transform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f)
        {
            transform.rotation =
                Quaternion.LookRotation(direction);
        }
    }

    private float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;

        return Vector3.Distance(a, b);
    }

    // =========================================================
    // RESET
    // =========================================================

    public void ResetEnemy()
    {
        playerCaught = false;
        playerDetected = false;

        currentState = EnemyState.Patrol;

        ChooseRandomPatrolPoint();
    }

    // =========================================================
    // DEBUG GIZMOS
    // =========================================================

    private void OnDrawGizmosSelected()
    {
        // Detection range
        Gizmos.DrawWireSphere(
            transform.position,
            detectionDistance
        );

        // Catch range
        Gizmos.DrawWireSphere(
            transform.position,
            catchDistance
        );

        // FOV lines
        Vector3 leftDirection =
            Quaternion.Euler(0f, -fieldOfView / 2f, 0f)
            * transform.forward;

        Vector3 rightDirection =
            Quaternion.Euler(0f, fieldOfView / 2f, 0f)
            * transform.forward;

        Gizmos.DrawLine(
            transform.position,
            transform.position +
            leftDirection * detectionDistance
        );

        Gizmos.DrawLine(
            transform.position,
            transform.position +
            rightDirection * detectionDistance
        );

        // Patrol points
        if (patrolPoints != null)
        {
            foreach (Transform point in patrolPoints)
            {
                if (point != null)
                    Gizmos.DrawSphere(point.position, 0.2f);
            }
        }

        // Show line to player
        if (player != null)
        {
            Gizmos.DrawLine(
                transform.position + Vector3.up * 1.5f,
                player.position + Vector3.up
            );
        }
    }
}