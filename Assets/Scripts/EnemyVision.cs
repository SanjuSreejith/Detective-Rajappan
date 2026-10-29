
using UnityEngine;
using UnityEngine.Video;

public class EnemyVision : MonoBehaviour
{
    [Header("Player Reference")]
    public Transform player;

    [Header("Detection Settings")]
    public float detectionRadius = 5f;

    [Header("Vision Settings")]
    [Range(0f, 360f)]
    public float fieldOfView = 90f;

    public Transform eyes;
    public float playerAimHeight = 1f;

    [Header("Hiding")]
    public bool ignorePlayerWhileHiding = true;

    [Header("Debug")]
    public bool showDebugRays = true;

    private EnemyPatrol enemyPatrol;

    public bool PlayerDetected { get; private set; }

    private void Awake()
    {
        enemyPatrol = GetComponent<EnemyPatrol>();
    }

    private void Start()
    {
        if (player == null)
        {
            GameObject playerObject =
                GameObject.FindGameObjectWithTag("Player");

            if (playerObject != null)
                player = playerObject.transform;
        }
    }

    private void Update()
    {
        PlayerDetected = false;

        if (enemyPatrol != null)
            enemyPatrol.playerDetected = false;

        if (player == null)
            return;

        // Do not detect Rajappan while he is hidden.
        if (ignorePlayerWhileHiding &&
            HidePlayer.Instance != null &&
            HidePlayer.Instance.IsHiding)
        {
            return;
        }

        Vector3 origin = eyes != null
            ? eyes.position
            : transform.position + Vector3.up * 1.5f;

        Vector3 target = player.position +
                         Vector3.up * playerAimHeight;

        Vector3 direction = target - origin;
        float distance = direction.magnitude;

        // 1. Distance check
        if (distance > detectionRadius)
            return;

        // 2. Field-of-view check
        float angle = Vector3.Angle(
            transform.forward, direction.normalized);

        if (angle > fieldOfView * 0.5f)
            return;

        // 3. Check what is actually blocking the line of sight.
        bool visible = HasLineOfSight(origin, direction, distance);

        if (showDebugRays)
        {
            Debug.DrawRay(
                origin,
                direction.normalized * distance,
                visible ? Color.green : Color.red);
        }

        if (!visible)
            return;

        PlayerDetected = true;

        if (enemyPatrol != null)
            enemyPatrol.playerDetected = true;
    }

    private bool HasLineOfSight(
        Vector3 origin,
        Vector3 direction,
        float distance)
    {
        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            direction.normalized,
            distance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        // Inspect hits from nearest to farthest.
        System.Array.Sort(hits,
            (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.transform;

            // Ignore this enemy and its child colliders.
            if (hitTransform == transform ||
                hitTransform.IsChildOf(transform))
            {
                continue;
            }

            // The first relevant hit determines visibility.
            if (hitTransform == player ||
                hitTransform.IsChildOf(player))
            {
                return true;
            }

            // A wall, furniture, or another object blocks vision.
            return false;
        }

        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);

        Gizmos.color = Color.blue;
        Gizmos.DrawRay(
            transform.position,
            transform.forward * detectionRadius);
    }
}
