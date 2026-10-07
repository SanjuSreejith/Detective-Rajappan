using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerPickup : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform holdPoint;
    [SerializeField] private Camera playerCamera;

    [Header("Pickup Settings")]
    public float pickupRange = 2.5f;
    public LayerMask pickupLayers = ~0;

    private PickupableItem heldItem;
    private readonly List<PickupableItem> inventory = new List<PickupableItem>();

    private void Start()
    {
        if (playerCamera == null)
            playerCamera = GetComponent<Camera>();
        if (playerCamera == null)
            playerCamera = Camera.main;
    }

    private void Update()
    {
        Debug.DrawRay(playerCamera.transform.position, playerCamera.transform.forward * pickupRange, Color.red);
        // ---- PICKUP (E) ----
        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (heldItem == null)
            {
                TryPickupWithRaycast();
            }
        }

        // ---- DROP (Q) ----
        if (Keyboard.current.qKey.wasPressedThisFrame)
        {
            if (heldItem != null)
            {
                heldItem.Drop();
                heldItem = null;
            }
        }

        // ---- STORE (F) ----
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
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        RaycastHit hit;

        if (!Physics.Raycast(ray, out hit, pickupRange, pickupLayers))
        {
            Debug.Log("Nothing in range.");
            return;
        }

        GameObject hitObj = hit.collider.gameObject;
        Debug.Log("Raycast hit: " + hitObj.name + " (tag: " + hitObj.tag + ")");

        // ----- EVIDENCE CLUE (handled by tag) -----
        if (IsEvidenceTag(hitObj.tag))
        {
            Debug.Log("This is an evidence clue – storing immediately.");
            StoreEvidenceItem(hitObj);
            return;
        }

        // ----- NON‑EVIDENCE ITEM (needs PickupableItem) -----
        PickupableItem item = hitObj.GetComponent<PickupableItem>();
        if (item != null)
        {
            heldItem = item;
            heldItem.PickUp(holdPoint);
            Debug.Log("Picked Up: " + heldItem.itemName);
        }
        else
        {
            Debug.Log("Not a pickable item or missing PickupableItem script.");
        }
    }

    private bool IsEvidenceTag(string tag)
    {
        EvidenceMeter meter = FindObjectOfType<EvidenceMeter>();
        if (meter == null)
        {
            Debug.LogWarning("EvidenceMeter not found in scene – tags won't be recognised.");
            return false;
        }
        return tag == meter.tagMainClue || tag == meter.tagFillerClue;
    }

    private void StoreEvidenceItem(GameObject obj)
    {
        string tag = obj.tag;

        InventoryManager.AddItem(tag);

        EvidenceMeter meter = FindObjectOfType<EvidenceMeter>();
        if (meter != null)
        {
            int mainCount = InventoryManager.GetCount(meter.tagMainClue);
            int fillerCount = InventoryManager.GetCount(meter.tagFillerClue);
            meter.SetCounts(mainCount, fillerCount);
            Debug.Log($"Meter updated: Main={mainCount}, Filler={fillerCount}, Percent={meter.IsAccusable}");
        }

        obj.SetActive(false);   // or Destroy(obj)
        Debug.Log($"Stored evidence: {tag}");
    }
}