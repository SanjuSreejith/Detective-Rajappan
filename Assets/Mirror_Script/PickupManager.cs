
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerPickup : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform holdPoint;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private EvidenceMeter evidenceMeter;

    [Header("Pickup Settings")]
    [SerializeField] private float pickupRange = 2.5f;
    [SerializeField] private LayerMask pickupLayers = ~0;

    private PickupableItem heldItem;

    private readonly List<PickupableItem> inventory =
        new List<PickupableItem>();

    private void Awake()
    {
        if (playerCamera == null)
            playerCamera = Camera.main;

        if (evidenceMeter == null)
            evidenceMeter = FindFirstObjectByType<EvidenceMeter>();
    }

    private void Update()
    {
        if (playerCamera == null)
            return;

        if (Keyboard.current == null)
            return;

        HandlePickupInput();
        HandleDropInput();
        HandleStoreInput();
    }

    private void HandlePickupInput()
    {
        if (!Keyboard.current.eKey.wasPressedThisFrame)
            return;

        if (heldItem != null)
            return;

        TryPickupWithRaycast();
    }

    private void HandleDropInput()
    {
        if (!Keyboard.current.qKey.wasPressedThisFrame)
            return;

        if (heldItem == null)
            return;

        heldItem.Drop();
        heldItem = null;
    }

    private void HandleStoreInput()
    {
        if (!Keyboard.current.fKey.wasPressedThisFrame)
            return;

        if (heldItem == null)
            return;

        if (IsEvidenceTag(heldItem.tag))
        {
            StoreEvidenceItem(heldItem.gameObject);
            heldItem.Store();
            heldItem = null;
            return;
        }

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

    private void TryPickupWithRaycast()
    {
        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        Debug.DrawRay(
            ray.origin,
            ray.direction * pickupRange,
            Color.red,
            1f
        );

        if (!Physics.Raycast(
            ray,
            out RaycastHit hit,
            pickupRange,
            pickupLayers,
            QueryTriggerInteraction.Ignore))
        {
            Debug.Log("Nothing in range.");
            return;
        }

        Debug.Log("Raycast hit: " + hit.collider.name);

        // Check evidence first.
        if (IsEvidenceTag(hit.collider.tag))
        {
            StoreEvidenceItem(hit.collider.gameObject);
            return;
        }

        // Find PickupableItem on the collider or its parent.
        PickupableItem item =
            hit.collider.GetComponentInParent<PickupableItem>();

        if (item == null)
        {
            Debug.Log("This object cannot be picked up.");
            return;
        }

        heldItem = item;
        heldItem.PickUp(holdPoint);

        Debug.Log("Picked Up: " + heldItem.itemName);
    }

    private bool IsEvidenceTag(string objectTag)
    {
        if (evidenceMeter == null)
            return false;

        return objectTag == evidenceMeter.tagMainClue ||
               objectTag == evidenceMeter.tagFillerClue;
    }

    private void StoreEvidenceItem(GameObject obj)
    {
        if (obj == null)
            return;

        string evidenceTag = obj.tag;

        InventoryManager.AddItem(evidenceTag);

        if (evidenceMeter != null)
        {
            int mainCount = InventoryManager.GetCount(
                evidenceMeter.tagMainClue
            );

            int fillerCount = InventoryManager.GetCount(
                evidenceMeter.tagFillerClue
            );

            evidenceMeter.SetCounts(mainCount, fillerCount);

            Debug.Log(
                $"Meter updated: Main={mainCount}, " +
                $"Filler={fillerCount}, " +
                $"Percent={evidenceMeter.IsAccusable}"
            );
        }

        obj.SetActive(false);

        Debug.Log("Stored evidence: " + evidenceTag);
    }
}
