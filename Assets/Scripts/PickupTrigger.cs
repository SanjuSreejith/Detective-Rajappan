using UnityEngine;

public class PickupTrigger : MonoBehaviour
{
    private PickupableItem item;

    private void Awake()
    {
        item = GetComponentInParent<PickupableItem>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            item.SetPlayerInside(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            item.SetPlayerInside(false);
        }
    }
}