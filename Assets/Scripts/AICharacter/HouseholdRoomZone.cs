using UnityEngine;

public class HouseholdRoomZone : MonoBehaviour
{
    public enum PrivacyLevel { CommonArea, SemiPrivate, Private, Restricted }

    [Header("Room identity")]
    public string roomName = "Bedroom";
    public PrivacyLevel privacy = PrivacyLevel.Private;
    [Tooltip("Optional resident who owns this room. Informational for now; use it to tune resident reactions.")]
    public HouseholdResidentAI owner;

    [Header("Player")]
    public string playerTag = "Player";

    public bool PlayerInside { get; private set; }
    public Transform PlayerTransform { get; private set; }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;
        PlayerInside = true;
        PlayerTransform = other.transform;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;
        PlayerInside = false;
        if (PlayerTransform == other.transform) PlayerTransform = null;
    }

    public float SuspicionWeight
    {
        get
        {
            switch (privacy)
            {
                case PrivacyLevel.SemiPrivate: return 0.45f;
                case PrivacyLevel.Private: return 0.8f;
                case PrivacyLevel.Restricted: return 1f;
                default: return 0.15f;
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Collider c = GetComponent<Collider>();
        if (c != null)
        {
            Gizmos.color = privacy == PrivacyLevel.Restricted ? Color.red :
                           privacy == PrivacyLevel.Private ? new Color(1f, 0.5f, 0f) : Color.cyan;
            Gizmos.matrix = transform.localToWorldMatrix;
            if (c is BoxCollider box) Gizmos.DrawWireCube(box.center, box.size);
            else Gizmos.DrawWireSphere(c.bounds.center, c.bounds.extents.magnitude * 0.5f);
        }
    }
}
