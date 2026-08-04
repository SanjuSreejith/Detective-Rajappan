using UnityEngine;

public class EnemyPatrol : MonoBehaviour
{
    [Header("Waypoints")]
    public Transform waypointA;
    public Transform waypointB;

    [Header("Patrol Settings")]
    public float patrolSpeed = 2f;

    [Header("Chase Settings")]
    public float chaseSpeed = 4f;

    [HideInInspector]
    public bool playerDetected = false;

    public Transform player;

    [HideInInspector]
    public Vector3 lastKnownPosition;

    private Transform targetWaypoint;

    void Start()
    {
        targetWaypoint = waypointB;
    }

    void Update()
    {
        if (playerDetected)
        {
            ChasePlayer();
        }
        else
        {
            Patrol();
        }
    }

    void Patrol()
    {
        transform.position = Vector3.MoveTowards(
            transform.position,
            targetWaypoint.position,
            patrolSpeed * Time.deltaTime);

        Vector3 direction = targetWaypoint.position - transform.position;

        if (direction != Vector3.zero)
        {
            transform.forward = direction;
        }

        if (Vector3.Distance(transform.position, targetWaypoint.position) < 0.1f)
        {
            if (targetWaypoint == waypointA)
                targetWaypoint = waypointB;
            else
                targetWaypoint = waypointA;
        }
    }

    void ChasePlayer()
    {
        transform.position = Vector3.MoveTowards(
            transform.position,
            player.position,
            chaseSpeed * Time.deltaTime);

        Vector3 direction = player.position - transform.position;

        if (direction != Vector3.zero)
        {
            transform.forward = direction;
        }

        Debug.Log("Chasing Player");
    }
}