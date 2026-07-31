using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerPickup : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform holdPoint;

    private PickupableItem heldItem;

    private readonly List<PickupableItem> inventory =
        new List<PickupableItem>();

    private void Update()
    {
        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (heldItem == null)
            {
                TryPickup();
            }
        }

        if (Keyboard.current.qKey.wasPressedThisFrame)
        {
            if (heldItem != null)
            {
                heldItem.Drop();
                heldItem = null;
            }
        }

        if (Keyboard.current.fKey.wasPressedThisFrame)
        {
            if (heldItem != null)
            {
                TryStore();
            }
        }
    }

    private void TryPickup()
    {
        PickupableItem[] items =
            FindObjectsByType<PickupableItem>(
                FindObjectsSortMode.None);

        PickupableItem closestItem = null;
        float closestDistance = Mathf.Infinity;

        foreach (PickupableItem item in items)
        {
            if (!item.playerInsideTrigger)
                continue;

            float distance =
                item.DistanceToPlayer(transform);

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestItem = item;
            }
        }

        if (closestItem != null)
        {
            heldItem = closestItem;
            heldItem.PickUp(holdPoint);

            Debug.Log("Picked Up: " + heldItem.itemName);
        }
    }

    private void TryStore()
    {
        if (!heldItem.canStore)
        {
            Debug.Log("Cannot Store: " + heldItem.itemName);
            return;
        }

        inventory.Add(heldItem);

        Debug.Log("Stored: " + heldItem.itemName);

        heldItem.Store();
        heldItem = null;
    }
}