using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PickupableItem : MonoBehaviour
{
    [Header("Item Info")]
    public string itemName = "Evidence Clue";
    public string clueId = "";
    public bool canStore = true;

    [Header("Outline Visuals")]
    public Color highlightColor = new Color(1f, 0.84f, 0.25f, 1f);
    public float highlightWidth = 4f;

    [HideInInspector]
    public bool playerInsideTrigger;

    private Rigidbody rb;
    private Collider[] colliders;
    private Outline outline;
    private Vector3 originalScale;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>(true);
        originalScale = transform.localScale;

        EnsureOutlineComponent();
    }

    private void EnsureOutlineComponent()
    {
        outline = GetComponentInChildren<Outline>(true);
        if (outline == null)
        {
            outline = gameObject.AddComponent<Outline>();
            outline.OutlineMode = Outline.Mode.OutlineVisible;
            outline.OutlineColor = highlightColor;
            outline.OutlineWidth = highlightWidth;
        }

        if (outline != null)
        {
            outline.OutlineColor = highlightColor;
            outline.OutlineWidth = highlightWidth;
            outline.enabled = false;
        }
    }

    public void SetHighlighted(bool highlighted)
    {
        if (outline == null)
        {
            EnsureOutlineComponent();
        }

        if (outline != null)
        {
            outline.enabled = highlighted;
        }
    }

    public void SetPlayerInside(bool inside)
    {
        playerInsideTrigger = inside;
        SetHighlighted(inside);
    }

    public float DistanceToPlayer(Transform player)
    {
        return Vector3.Distance(transform.position, player.position);
    }

    public void PickUp(Transform holdPoint)
    {
        SetHighlighted(false);

        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        if (colliders != null)
        {
            foreach (Collider col in colliders)
            {
                if (col != null && !col.isTrigger)
                    col.enabled = false;
            }
        }

        Vector3 worldScale = transform.lossyScale;
        transform.SetParent(holdPoint, true);

        if (holdPoint != null && holdPoint.lossyScale.x != 0 && holdPoint.lossyScale.y != 0 && holdPoint.lossyScale.z != 0)
        {
            transform.localScale = new Vector3(
                worldScale.x / holdPoint.lossyScale.x,
                worldScale.y / holdPoint.lossyScale.y,
                worldScale.z / holdPoint.lossyScale.z
            );
        }

        transform.localPosition = new Vector3(0.12f, -0.12f, 0.45f);
        transform.localRotation = Quaternion.Euler(5f, 20f, -5f);
    }

    public void Drop(Vector3 forwardThrow)
    {
        transform.SetParent(null);

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.AddForce(forwardThrow, ForceMode.VelocityChange);
        }

        if (colliders != null)
        {
            foreach (Collider col in colliders)
            {
                if (col != null)
                    col.enabled = true;
            }
        }

        transform.localScale = originalScale;
        SetHighlighted(false);
    }

    public void Drop()
    {
        Drop(Vector3.down * 0.2f);
    }

    public void Store()
    {
        SetHighlighted(false);
        gameObject.SetActive(false);
    }
}
