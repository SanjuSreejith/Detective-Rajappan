
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerPickup : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform holdPoint;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private SafeTrigger safeTrigger;

    [Header("Pickup Settings")]
    public float pickupRange = 2.5f;
    public LayerMask pickupLayers = ~0;

    private PickupableItem heldItem;
    private readonly List<PickupableItem> inventory =
        new List<PickupableItem>();

    private void Start()
    {
        if (playerCamera == null)
            playerCamera = GetComponent<Camera>();

        if (playerCamera == null)
            playerCamera = Camera.main;

        if (safeTrigger == null)
            safeTrigger = FindObjectOfType<SafeTrigger>();
    }

    private void Update()
    {
        if (playerCamera == null || Keyboard.current == null)
            return;

        // Do not process normal pickup/drop/store input
        // while the safe puzzle is being used.
        if (safeTrigger != null && safeTrigger.IsPuzzleOpen)
            return;

        Debug.DrawRay(
            playerCamera.transform.position,
            playerCamera.transform.forward * pickupRange,
            Color.red
        );

        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (heldItem == null)
                TryPickupWithRaycast();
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
                if (IsEvidenceTag(heldItem.tag))
                {
                    StoreEvidenceItem(heldItem.gameObject);
                    heldItem.Store();
                    heldItem = null;
                }
                else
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
        }
    }

    private void TryPickupWithRaycast()
    {
        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        if (!Physics.Raycast(
            ray,
            out RaycastHit hit,
            pickupRange,
            pickupLayers,
            QueryTriggerInteraction.Ignore))
        {
            Debug.Log("Nothing in pickup range.");
            return;
        }

        Debug.Log("Raycast hit: " + hit.collider.name);

        // Look on the hit object and its parents.
        PickupableItem item =
            hit.collider.GetComponentInParent<PickupableItem>();

        if (item != null)
        {
            heldItem = item;
            heldItem.PickUp(holdPoint);

            Debug.Log("Picked Up: " + heldItem.itemName);
            return;
        }

        GameObject hitObj = hit.collider.gameObject;

        if (IsEvidenceTag(hitObj.tag))
        {
            StoreEvidenceItem(hitObj);
            return;
        }

        Debug.Log("Hit object is not a pickable item.");
    }

    private bool IsEvidenceTag(string tag)
    {
        EvidenceMeter meter = FindObjectOfType<EvidenceMeter>();

        if (meter == null)
            return false;

        return tag == meter.tagMainClue ||
               tag == meter.tagFillerClue;
    }

    private void StoreEvidenceItem(GameObject obj)
    {
        string itemTag = obj.tag;

        InventoryManager.AddItem(itemTag);

        EvidenceMeter meter = FindObjectOfType<EvidenceMeter>();

        if (meter != null)
        {
            int mainCount =
                InventoryManager.GetCount(meter.tagMainClue);

            int fillerCount =
                InventoryManager.GetCount(meter.tagFillerClue);

            meter.SetCounts(mainCount, fillerCount);
        }

        obj.SetActive(false);

        Debug.Log("Stored evidence: " + itemTag);
    }
}
