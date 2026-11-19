using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PickupManager : MonoBehaviour
{
    public static PickupManager Instance { get; private set; }

    [Header("References")]
    [SerializeField] private Transform holdPoint;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private EvidenceMeter evidenceMeter;

    [Header("Pickup Settings")]
    [SerializeField] private float pickupRange = 4.0f;
    [SerializeField] private LayerMask pickupLayers = ~0;
    [SerializeField] private float throwForce = 2.5f;

    [Header("HUD Styling")]
    [SerializeField] private bool showBuiltInHUD = true;

    private PickupableItem heldItem;
    private PickupableItem hoveredItem;

    private readonly List<PickupableItem> inventory = new List<PickupableItem>();

    // Notification toast state
    private string notificationMessage = "";
    private string notificationSubtext = "";
    private float notificationTimer = 0f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        // Sensible pickup range
        if (pickupRange > 10f) pickupRange = 4.0f;

        SetupCameraAndHoldPoint();

        if (evidenceMeter == null)
            evidenceMeter = FindFirstObjectByType<EvidenceMeter>();

        // Ensure pickupLayers allows Default, PropsH (layer 10), and PickUp (layer 13)
        // while ignoring Player (layer 11) and Ignore Raycast (layer 2)
        int playerLayer = LayerMask.NameToLayer("Player");
        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
        int mask = ~0;
        if (playerLayer != -1) mask &= ~(1 << playerLayer);
        if (ignoreLayer != -1) mask &= ~(1 << ignoreLayer);

        if (pickupLayers.value == 0 || pickupLayers.value == 8192)
        {
            pickupLayers = mask;
        }
    }

    private void Start()
    {
        SetupCameraAndHoldPoint();
    }

    private void SetupCameraAndHoldPoint()
    {
        if (playerCamera == null)
        {
            playerCamera = GetComponentInChildren<Camera>(true);
            if (playerCamera == null) playerCamera = Camera.main;
        }

        if (playerCamera != null)
        {
            if (holdPoint == null)
            {
                Transform existing = playerCamera.transform.Find("HoldPoint");
                if (existing != null)
                {
                    holdPoint = existing;
                }
                else
                {
                    GameObject hpObj = new GameObject("HoldPoint");
                    hpObj.transform.SetParent(playerCamera.transform, false);
                    hpObj.transform.localPosition = new Vector3(0.32f, -0.22f, 0.65f);
                    holdPoint = hpObj.transform;
                }
            }
            else
            {
                // If holdPoint is parented to Player root instead of camera, reparent to camera for pitch tracking
                if (holdPoint.parent != playerCamera.transform)
                {
                    holdPoint.SetParent(playerCamera.transform, false);
                    holdPoint.localPosition = new Vector3(0.32f, -0.22f, 0.65f);
                    holdPoint.localRotation = Quaternion.identity;
                }

                // Hide any visible mesh attached to holdPoint (e.g. debug Cube)
                MeshRenderer mr = holdPoint.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
                Collider col = holdPoint.GetComponent<Collider>();
                if (col != null) col.enabled = false;
            }
        }
    }

    private void Update()
    {
        if (playerCamera == null)
            return;

        // If detective board is open, do not process pickup input
        if (SceneToggleQ.Instance != null && SceneToggleQ.Instance.IsBoardOpen())
        {
            ClearHover();
            return;
        }

        UpdateHoverTarget();
        HandlePickupInput();
        HandleDropInput();
        HandleStoreInput();

        // Testing hotkey: F1 toggles between strictly found clues vs all clues for testing
        if ((Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) || Input.GetKeyDown(KeyCode.F1))
        {
            DetectiveGameManager.TestModeUnlockAllClues = !DetectiveGameManager.TestModeUnlockAllClues;
            bool isAll = DetectiveGameManager.TestModeUnlockAllClues;
            TriggerNotification(
                isAll ? "[TEST MODE] All Clues UNLOCKED" : "[NORMAL MODE] Only Found Clues Shown",
                "Press [Tab] or [Q] to inspect on Detective Board"
            );
        }

        if (notificationTimer > 0f)
        {
            notificationTimer -= Time.deltaTime;
        }
    }

    // ==================================================
    // HOVER / RAYCAST
    // ==================================================

    private void UpdateHoverTarget()
    {
        if (heldItem != null)
        {
            ClearHover();
            return;
        }

        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        if (Physics.Raycast(ray, out RaycastHit hit, pickupRange, pickupLayers, QueryTriggerInteraction.Ignore))
        {
            PickupableItem item = hit.collider.GetComponentInParent<PickupableItem>();
            if (item == null)
            {
                item = hit.collider.GetComponentInChildren<PickupableItem>();
            }

            // Auto-detect clue/evidence props that may not have component attached in inspector
            if (item == null && IsPotentialClueOrEvidence(hit.collider.gameObject))
            {
                item = SetupClueItem(hit.collider.gameObject);
            }

            if (item != null)
            {
                if (hoveredItem != item)
                {
                    ClearHover();
                    hoveredItem = item;
                    hoveredItem.SetHighlighted(true);
                }
                return;
            }
        }

        ClearHover();
    }

    private void ClearHover()
    {
        if (hoveredItem != null)
        {
            hoveredItem.SetHighlighted(false);
            hoveredItem = null;
        }
    }

    private bool IsPotentialClueOrEvidence(GameObject obj)
    {
        if (obj == null) return false;
        if (obj.layer == 13) return true; // PickUp layer

        string tag = obj.tag;
        if (tag == "M_MC" || tag == "M_C" || tag == "M_UC" ||
            tag == "B_MC" || tag == "B_C" || tag == "B_UC" ||
            tag == "MM_MC" || tag == "MM_C" || tag == "MM_UC" ||
            tag == "Y_MC" || tag == "Clue" || tag == "Evidence")
            return true;

        string n = obj.name.ToLower();
        return n.Contains("clue") || n.Contains("diary") || n.Contains("poison") ||
               n.Contains("letter") || n.Contains("teacup") || n.StartsWith("m_") ||
               n.StartsWith("b_") || n.StartsWith("y_") || n.StartsWith("mm_");
    }

    private PickupableItem SetupClueItem(GameObject obj)
    {
        PickupableItem item = obj.GetComponent<PickupableItem>();
        if (item == null) item = obj.AddComponent<PickupableItem>();

        Rigidbody rb = obj.GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = obj.AddComponent<Rigidbody>();
            rb.isKinematic = true;
        }

        if (string.IsNullOrEmpty(item.itemName) || item.itemName == "Evidence Clue")
        {
            item.itemName = CleanItemDisplayName(obj.name);
        }

        if (string.IsNullOrEmpty(item.clueId))
        {
            item.clueId = MapNameToClueId(obj.name, obj.tag);
        }

        return item;
    }

    private string CleanItemDisplayName(string objName)
    {
        string baseName = objName.Replace("(Clone)", "").Trim();

        if (DetectiveGameManager.Instance != null && DetectiveGameManager.Instance.clueLookup.TryGetValue(baseName, out var clue))
        {
            return clue.displayName;
        }

        string n = baseName.ToLower();
        if (n.Contains("diary")) return "Victim's Personal Diary";
        if (n.Contains("poison") || n.Contains("vial")) return "Cyanide Poison Vial";
        if (n.Contains("letter")) return "Confidential Adoption Letter";
        if (n.Contains("cup") || n.Contains("tea")) return "Porcelain Tea Cup";
        if (n.Contains("apron") || n.Contains("stain")) return "Cyanide Stained Apron";
        if (n.Contains("deed") || n.Contains("land")) return "Estate Title Deed";
        if (n.Contains("registry") || n.Contains("log")) return "Unauthorized Registry Log";
        if (n.Contains("photo")) return "Forensic Safe Photograph";
        if (n.Contains("will")) return "Will Alteration Draft";
        if (n.Contains("bribe") || n.Contains("envelope")) return "Bribe Cash Envelope";
        if (baseName.StartsWith("B_MC")) return "Vikram's Important Evidence";
        if (baseName.StartsWith("B_C")) return "Vikram's Personal Document";
        if (baseName.StartsWith("B_UC")) return "Shop Miscellaneous Paper";
        if (baseName.StartsWith("MM_MC")) return "Mill Manager Critical Clue";
        if (baseName.StartsWith("MM_C")) return "Pillai's Personal Record";
        if (baseName.StartsWith("MM_UC")) return "Mill Operational Paper";
        if (baseName.StartsWith("M_MC")) return "Maid's Vital Secret";
        if (baseName.StartsWith("M_C")) return "Sreeja's Personal Belonging";
        if (baseName.StartsWith("M_UC")) return "Household Routine Item";
        return baseName;
    }

    private string MapNameToClueId(string objName, string objTag)
    {
        string baseName = objName.Replace("(Clone)", "").Trim();

        // Direct match with defined clue IDs
        if (DetectiveGameManager.Instance != null && DetectiveGameManager.Instance.clueLookup.ContainsKey(baseName))
        {
            return baseName;
        }

        // Prefab pattern match: e.g. B_MC-1, M_C-2, MM_UC-3
        if (System.Text.RegularExpressions.Regex.IsMatch(baseName, @"^[B|M|MM|Y]_[A-Z]{1,2}-\d+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            return baseName;
        }

        string n = baseName.ToLower();
        if (n.Contains("diary")) return "Diary";
        if (n.Contains("poison") || n.Contains("vial")) return "PoisonVial";
        if (n.Contains("letter")) return "Letter";
        if (n.Contains("cup") || n.Contains("tea")) return "TeaCup";
        if (n.Contains("apron") || n.Contains("stain")) return "StainedApron";
        if (n.Contains("deed") || n.Contains("land")) return "LandRecord";
        if (n.Contains("registry") || n.Contains("log")) return "RegistryLog";
        if (n.Contains("photo")) return "PhotoEvidence";
        if (n.Contains("will")) return "WillDraft";
        if (n.Contains("bribe") || n.Contains("envelope")) return "BribeEnvelope";
        if (objName == "M_MC-4") return "M_MC-4";
        if (objTag == "M_MC") return "M_MC-1";
        if (objTag == "Y_MC") return "PoisonVial";
        if (objTag == "B_MC") return "B_MC-1";
        if (objTag == "MM_MC") return "MM_MC-1";

        return baseName;
    }

    // ==================================================
    // INPUT HANDLING
    // ==================================================

    private bool WasKeyPressed(Key newKey, KeyCode legacyKey)
    {
        if (Keyboard.current != null)
        {
            var keyControl = Keyboard.current[newKey];
            if (keyControl != null && keyControl.wasPressedThisFrame)
                return true;
        }
        return Input.GetKeyDown(legacyKey);
    }

    private void HandlePickupInput()
    {
        if (!WasKeyPressed(Key.E, KeyCode.E))
            return;

        if (heldItem != null)
        {
            DropHeldItem();
            return;
        }

        TryPickupTarget();
    }

    private void HandleDropInput()
    {
        if (heldItem == null)
            return;

        if (WasKeyPressed(Key.G, KeyCode.G))
        {
            DropHeldItem();
        }
    }

    private void HandleStoreInput()
    {
        if (!WasKeyPressed(Key.F, KeyCode.F))
            return;

        if (heldItem != null)
        {
            StoreItem(heldItem);
            heldItem = null;
            return;
        }

        if (hoveredItem != null && hoveredItem.canStore)
        {
            StoreItem(hoveredItem);
            ClearHover();
        }
    }

    // ==================================================
    // ACTIONS
    // ==================================================

    private void TryPickupTarget()
    {
        if (hoveredItem != null)
        {
            heldItem = hoveredItem;
            ClearHover();
            heldItem.PickUp(holdPoint);
            Debug.Log($"[PickupManager] Picked up: {heldItem.itemName}");
            return;
        }

        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (Physics.Raycast(ray, out RaycastHit hit, pickupRange, pickupLayers, QueryTriggerInteraction.Ignore))
        {
            PickupableItem item = hit.collider.GetComponentInParent<PickupableItem>();
            if (item == null && IsPotentialClueOrEvidence(hit.collider.gameObject))
            {
                item = SetupClueItem(hit.collider.gameObject);
            }

            if (item != null)
            {
                heldItem = item;
                heldItem.PickUp(holdPoint);
                Debug.Log($"[PickupManager] Picked up: {heldItem.itemName}");
            }
        }
    }

    private void DropHeldItem()
    {
        if (heldItem == null) return;

        Vector3 dropForce = (playerCamera.transform.forward * throwForce) + (Vector3.up * 0.5f);
        heldItem.Drop(dropForce);
        Debug.Log($"[PickupManager] Dropped: {heldItem.itemName}");
        heldItem = null;
    }

    private void StoreItem(PickupableItem item)
    {
        if (item == null) return;

        string itemName = !string.IsNullOrEmpty(item.itemName) ? item.itemName : item.name;
        string clueId = item.clueId;

        if (!string.IsNullOrEmpty(clueId))
        {
            ClueManager.RecordClueDiscovered(clueId);
            TriggerNotification($"[✓] Clue Discovered: {itemName}", "Recorded in Book of Detective & Detective Board");
        }
        else
        {
            TriggerNotification($"[✓] Collected: {itemName}", "Stored safely in inventory");
        }

        if (IsEvidenceTag(item.tag))
        {
            StoreEvidenceTag(item.tag);
        }

        inventory.Add(item);
        item.Store();
        Debug.Log($"[PickupManager] Stored evidence item: {itemName} (Clue ID: {clueId})");
    }

    private bool IsEvidenceTag(string objectTag)
    {
        if (evidenceMeter == null)
            return false;

        return objectTag == evidenceMeter.tagMainClue ||
               objectTag == evidenceMeter.tagFillerClue;
    }

    private void StoreEvidenceTag(string evidenceTag)
    {
        InventoryManager.AddItem(evidenceTag);

        if (evidenceMeter != null)
        {
            int mainCount = InventoryManager.GetCount(evidenceMeter.tagMainClue);
            int fillerCount = InventoryManager.GetCount(evidenceMeter.tagFillerClue);
            evidenceMeter.SetCounts(mainCount, fillerCount);
        }
    }

    public void TriggerNotification(string title, string subtitle)
    {
        notificationMessage = title;
        notificationSubtext = subtitle;
        notificationTimer = 4.0f;
    }

    // ==================================================
    // ON-GUI HUD (RETICLE, PROMPTS & NOTIFICATIONS)
    // ==================================================

    private void OnGUI()
    {
        if (!showBuiltInHUD) return;
        if (SceneToggleQ.Instance != null && SceneToggleQ.Instance.IsBoardOpen()) return;

        float screenW = Screen.width;
        float screenH = Screen.height;

        // 1. Center Reticle
        float dotSize = (hoveredItem != null) ? 8f : 5f;
        Color reticleColor = (hoveredItem != null) ? new Color(1f, 0.85f, 0.2f, 0.95f) : new Color(1f, 1f, 1f, 0.75f);
        Rect reticleRect = new Rect((screenW - dotSize) * 0.5f, (screenH - dotSize) * 0.5f, dotSize, dotSize);
        DrawSolidRect(reticleRect, reticleColor);

        // 2. Action Pill
        if (heldItem != null)
        {
            string prompt = $"<b>[E / G]</b> Drop   •   <b>[F]</b> Store Evidence   •   <b>[Tab / Q]</b> Detective Board";
            DrawPromptBox(prompt, new Color(0.1f, 0.08f, 0.05f, 0.85f), new Color(1f, 0.84f, 0.25f, 0.9f));
        }
        else if (hoveredItem != null)
        {
            string clueSuffix = !string.IsNullOrEmpty(hoveredItem.clueId) ? " [CLUE]" : "";
            string prompt = $"<b>[E]</b> Pick Up {hoveredItem.itemName}{clueSuffix}   •   <b>[F]</b> Quick Store";
            DrawPromptBox(prompt, new Color(0.08f, 0.12f, 0.08f, 0.85f), new Color(0.4f, 0.9f, 0.4f, 0.9f));
        }

        // 3. Notification Toast
        if (notificationTimer > 0f)
        {
            float alpha = Mathf.Clamp01(notificationTimer);
            float toastW = 480f;
            float toastH = 65f;
            Rect toastRect = new Rect((screenW - toastW) * 0.5f, 50f, toastW, toastH);

            DrawSolidRect(toastRect, new Color(0.12f, 0.09f, 0.05f, 0.92f * alpha));
            DrawSolidBorder(toastRect, 2f, new Color(1f, 0.84f, 0.2f, 0.95f * alpha));

            GUIStyle titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                richText = true
            };
            titleStyle.normal.textColor = new Color(1f, 0.9f, 0.4f, alpha);

            GUIStyle subStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                fontStyle = FontStyle.Normal,
                richText = true
            };
            subStyle.normal.textColor = new Color(0.9f, 0.9f, 0.9f, alpha * 0.9f);

            GUI.Label(new Rect(toastRect.x, toastRect.y + 6f, toastRect.width, 26f), notificationMessage, titleStyle);
            GUI.Label(new Rect(toastRect.x, toastRect.y + 32f, toastRect.width, 24f), notificationSubtext, subStyle);
        }

        // 4. Subtle Corner Hint
        GUIStyle hintStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            richText = true
        };
        hintStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f, 0.65f);
        string modeText = DetectiveGameManager.TestModeUnlockAllClues ? "<color=#FFD700>ALL</color>" : "FOUND";
        GUI.Label(new Rect(screenW - 360f, 15f, 345f, 25f), $"<b>[Tab / Q]</b> Detective Board   •   <b>[F1]</b> Test Clues: ({modeText})", hintStyle);
    }

    private void DrawPromptBox(string text, Color bgColor, Color borderColor)
    {
        float boxW = 520f;
        float boxH = 42f;
        float boxX = (Screen.width - boxW) * 0.5f;
        float boxY = Screen.height - 110f;

        Rect boxRect = new Rect(boxX, boxY, boxW, boxH);
        DrawSolidRect(boxRect, bgColor);
        DrawSolidBorder(boxRect, 1.5f, borderColor);

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 14,
            richText = true
        };
        style.normal.textColor = Color.white;

        GUI.Label(boxRect, text, style);
    }

    private static Texture2D solidTexture;
    private static void DrawSolidRect(Rect rect, Color color)
    {
        if (solidTexture == null)
        {
            solidTexture = new Texture2D(1, 1);
            solidTexture.SetPixel(0, 0, Color.white);
            solidTexture.Apply();
        }
        Color prev = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, solidTexture);
        GUI.color = prev;
    }

    private static void DrawSolidBorder(Rect rect, float thickness, Color color)
    {
        DrawSolidRect(new Rect(rect.x, rect.y, rect.width, thickness), color);
        DrawSolidRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
        DrawSolidRect(new Rect(rect.x, rect.y, thickness, rect.height), color);
        DrawSolidRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
    }

    public PickupableItem GetHeldItem() => heldItem;
}

// Backward compatibility alias
public class PlayerPickup : PickupManager
{
}
