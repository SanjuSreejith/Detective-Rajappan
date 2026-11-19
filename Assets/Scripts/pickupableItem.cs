using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PickupableItem : MonoBehaviour
{
    [Header("Item")]
    public string itemName;
    public bool canStore = true;

    [HideInInspector]
    public bool playerInsideTrigger;

    private Rigidbody rb;
    private Collider[] colliders;
    private Outline outline;

    private Vector3 originalScale;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>();

        outline = GetComponentInChildren<Outline>(true);

        originalScale = transform.localScale;

        if (outline != null)
            outline.enabled = false;
    }

    public void SetPlayerInside(bool inside)
    {
        playerInsideTrigger = inside;

        if (outline != null)
            outline.enabled = inside;
    }

    public float DistanceToPlayer(Transform player)
    {
        return Vector3.Distance(
            transform.position,
            player.position);
    }

    public void PickUp(Transform holdPoint)
    {
        SetPlayerInside(false);

        rb.isKinematic = true;
        rb.useGravity = false;

        foreach (Collider col in colliders)
        {
            if (!col.isTrigger)
                col.enabled = false;
        }

        Vector3 worldScale = transform.lossyScale;

        transform.SetParent(holdPoint, true);

        transform.localScale = new Vector3(
            worldScale.x / holdPoint.lossyScale.x,
            worldScale.y / holdPoint.lossyScale.y,
            worldScale.z / holdPoint.lossyScale.z);

        transform.localPosition =
            new Vector3(0.15f, -0.15f, 0.4f);

        transform.localRotation =
            Quaternion.Euler(0f, 25f, 0f);
    }

    public void Drop()
    {
        transform.SetParent(null);

        rb.isKinematic = false;
        rb.useGravity = true;

        foreach (Collider col in colliders)
        {
            col.enabled = true;
        }

        transform.localScale = originalScale;
    }

    public void Store()
    {
        gameObject.SetActive(false);
    }
}