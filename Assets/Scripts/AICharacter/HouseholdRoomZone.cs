using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class HouseholdRoomZone : MonoBehaviour
{
    public enum PrivacyLevel { CommonArea, SemiPrivate, Private, Restricted }

    [Header("Room identity")]
    public string roomName = "Bedroom";
    public PrivacyLevel privacy = PrivacyLevel.Private;
    [Tooltip("Resident who owns this room.")]
    public HouseholdResidentAI owner;

    [Header("Player")]
    public string playerTag = "Player";

    [Header("Puzzle interaction locking")]
    [Tooltip("Assign only the puzzle interaction scripts here, not the visual objects. Their enabled states are restored after the resident leaves the room.")]
    public Behaviour[] puzzleInteractionBehaviours;

    public bool PlayerInside { get; private set; }
    public Transform PlayerTransform { get; private set; }
    public bool PuzzlesLocked { get; private set; }

    private bool[] originalBehaviourStates;
    private readonly HashSet<Collider> ownerCollidersInside = new HashSet<Collider>();
    private readonly HashSet<Collider> playerCollidersInside = new HashSet<Collider>();

    private void Awake()
    {
        Collider roomCollider = GetComponent<Collider>();
        if (roomCollider != null && !roomCollider.isTrigger)
            Debug.LogWarning($"HouseholdRoomZone '{roomName}': Collider should have Is Trigger enabled.", this);

        CachePuzzleStates();
    }

    private void CachePuzzleStates()
    {
        if (puzzleInteractionBehaviours == null) return;
        originalBehaviourStates = new bool[puzzleInteractionBehaviours.Length];
        for (int i = 0; i < puzzleInteractionBehaviours.Length; i++)
            originalBehaviourStates[i] = puzzleInteractionBehaviours[i] != null && puzzleInteractionBehaviours[i].enabled;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsPlayerCollider(other))
        {
            bool wasOutside = playerCollidersInside.Count == 0;
            playerCollidersInside.Add(other);
            PlayerInside = true;
            PlayerTransform = FindTaggedPlayerTransform(other.transform);
            if (wasOutside && owner != null) owner.OnPlayerEnteredRoom(this);
            return;
        }

        if (IsOwnerCollider(other))
            ownerCollidersInside.Add(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsPlayerCollider(other))
        {
            playerCollidersInside.Remove(other);
            if (playerCollidersInside.Count == 0)
            {
                PlayerInside = false;
                PlayerTransform = null;
                if (owner != null) owner.OnPlayerExitedRoom(this);
            }
            return;
        }

        if (IsOwnerCollider(other))
        {
            ownerCollidersInside.Remove(other);
            if (ownerCollidersInside.Count == 0 && owner != null)
                owner.OnOwnerLeftRoom(this);
        }
    }

    private bool IsPlayerCollider(Collider other)
    {
        return other != null && FindTaggedPlayerTransform(other.transform) != null;
    }

    private Transform FindTaggedPlayerTransform(Transform current)
    {
        // Search this collider and every parent. This supports player setups
        // where the Player tag is on a parent, root, or collider child.
        while (current != null)
        {
            if (current.CompareTag(playerTag))
                return current;

            current = current.parent;
        }

        return null;
    }

    /// <summary>
    /// Reliable room membership check for the resident AI. Uses trigger tracking
    /// first, then the room collider bounds as a fallback if a trigger callback
    /// was missed (for example, during scene startup or teleportation).
    /// </summary>
    public bool IsPlayerInsideRoom(Transform candidate)
    {
        if (candidate == null) return false;

        if (PlayerInside && PlayerTransform != null)
        {
            bool samePlayer = PlayerTransform == candidate ||
                              PlayerTransform.IsChildOf(candidate) ||
                              candidate.IsChildOf(PlayerTransform);
            if (samePlayer) return true;
        }

        Collider roomCollider = GetComponent<Collider>();
        if (roomCollider == null) return false;

        // Bounds is a fallback only; normal room membership is still tracked
        // by the trigger. A small tolerance avoids edge flicker.
        Bounds bounds = roomCollider.bounds;
        bounds.Expand(0.1f);
        return bounds.Contains(candidate.position);
    }

    private bool IsOwnerCollider(Collider other)
    {
        return owner != null && other != null &&
               (other.transform == owner.transform || other.transform.IsChildOf(owner.transform));
    }

    public void SetPuzzleInteractionsLocked(bool locked)
    {
        if (PuzzlesLocked == locked) return;
        PuzzlesLocked = locked;

        if (puzzleInteractionBehaviours == null) return;
        if (originalBehaviourStates == null || originalBehaviourStates.Length != puzzleInteractionBehaviours.Length)
            CachePuzzleStates();

        for (int i = 0; i < puzzleInteractionBehaviours.Length; i++)
        {
            Behaviour behaviour = puzzleInteractionBehaviours[i];
            if (behaviour == null) continue;

            if (locked)
                behaviour.enabled = false;
            else if (originalBehaviourStates != null && i < originalBehaviourStates.Length)
                behaviour.enabled = originalBehaviourStates[i];
        }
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
        if (c == null) return;

        Gizmos.color = privacy == PrivacyLevel.Restricted ? Color.red :
                       privacy == PrivacyLevel.Private ? new Color(1f, 0.5f, 0f) : Color.cyan;
        Gizmos.matrix = transform.localToWorldMatrix;
        if (c is BoxCollider box) Gizmos.DrawWireCube(box.center, box.size);
        else Gizmos.DrawWireSphere(transform.InverseTransformPoint(c.bounds.center), c.bounds.extents.magnitude * 0.5f);
    }
}
