using UnityEngine;

public class EnemyVision : MonoBehaviour
{
    [Header("Player Reference")]
    public Transform player;

    [Header("Detection Settings")]
    public float detectionRadius = 5f;

    [Header("Vision Settings")]
    [Range(0, 360)]
    public float fieldOfView = 90f;

    [Header("Raycast Settings")]
    public LayerMask obstacleMask;

    private EnemyPatrol enemyPatrol;

    void Start()
    {
        // Get the EnemyPatrol script attached to this enemy
        enemyPatrol = GetComponent<EnemyPatrol>();
    }

    void Update()
    {
        // Make sure the player is assigned
        if (player == null)
            return;

        // Reset detection every frame
        if (enemyPatrol != null)
        {
            enemyPatrol.playerDetected = false;

        }

        // STEP 1 - Check distance
        float distance = Vector3.Distance(transform.position, player.position);

        if (distance > detectionRadius)
            return;

        // STEP 2 - Check field of view
        Vector3 directionToPlayer = (player.position - transform.position).normalized;

        float angle = Vector3.Angle(transform.forward, directionToPlayer);

        if (angle > fieldOfView / 2f)
            return;

        // STEP 3 - Raycast (Line of Sight)
        RaycastHit hit;

        Vector3 rayOrigin = transform.position + Vector3.up * 0.5f;

        Debug.DrawRay(rayOrigin, directionToPlayer * detectionRadius, Color.green);

        if (Physics.Raycast(rayOrigin, directionToPlayer, out hit, detectionRadius))
        {
            if (hit.transform == player)
            {
                Debug.Log("PLAYER DETECTED");

                if (enemyPatrol != null)
                {
                    enemyPatrol.playerDetected = true;
                }
            }
            else
            {
                Debug.Log("Vision Blocked By: " + hit.collider.name);

                if (enemyPatrol != null)
                {
                    enemyPatrol.playerDetected = false;
                }
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        // Draw detection radius
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);

        // Draw enemy forward direction
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(transform.position, transform.forward * detectionRadius);
    }
}