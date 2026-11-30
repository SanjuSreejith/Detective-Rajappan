using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

/// <summary>
/// Trigger-aware and raycast-aware openable controller for room doors, wardrobe doors (WarDoor),
/// and sliding drawers. Room doors can start shut and auto-open for patrolling NPCs while
/// responding cleanly to E / Left Click for the player.
/// </summary>
public class OpenableFurniture : MonoBehaviour
{
    public enum MotionType
    {
        Rotate,
        Slide
    }

    [Header("Motion Settings")]
    [SerializeField] private MotionType motionType = MotionType.Rotate;
    [SerializeField] private Vector3 localRotateAxis = Vector3.up;
    [SerializeField] private float openAngle = 90f;
    [SerializeField] private Vector3 localSlideOffset = new Vector3(0f, 0f, 0.38f);
    [SerializeField] private float duration = 0.35f;
    [SerializeField] private bool startsOpen = false;

    [Header("Interaction")]
    [SerializeField] private string promptLabel = "Drawer";
    [SerializeField] private float interactDistance = 3.0f;
    [SerializeField] private bool useTriggerZone = true;
    [SerializeField] private bool autoOpenForNPC = false;
    [SerializeField] private bool isLocked = false;
    [SerializeField] private string lockedMessage = "Locked";
    [SerializeField] private bool allowLeftClick = true;

    private bool isOpen;
    private bool playerInTrigger;
    private int npcCountInTrigger;
    private readonly HashSet<Collider> playerCollidersInside = new HashSet<Collider>();

    private Quaternion closedRot;
    private Quaternion openRot;
    private Vector3 closedPos;
    private Vector3 openPos;
    private Coroutine moveCoroutine;

    // Shared per-frame arbitration so only the best active target prompts and toggles.
    private static int s_lastSelectFrame = -1;
    private static OpenableFurniture s_activeTarget;
    private static float s_statusToastTimer;
    private static string s_statusToastText;
    private static readonly List<OpenableFurniture> s_instances = new List<OpenableFurniture>();

    public bool IsOpen => isOpen;
    public bool IsLocked => isLocked;

    private void OnEnable()
    {
        if (!s_instances.Contains(this))
            s_instances.Add(this);
    }

    private void OnDisable()
    {
        s_instances.Remove(this);
        playerCollidersInside.Clear();
        playerInTrigger = false;
        npcCountInTrigger = 0;
        if (s_activeTarget == this)
            s_activeTarget = null;
    }

    private void Awake()
    {
        closedRot = transform.localRotation;
        Vector3 axis = localRotateAxis.sqrMagnitude > 0.0001f ? localRotateAxis.normalized : Vector3.up;
        openRot = closedRot * Quaternion.AngleAxis(openAngle, axis);

        closedPos = transform.localPosition;
        openPos = closedPos + localSlideOffset;

        isOpen = startsOpen;
        if (isOpen)
        {
            if (motionType == MotionType.Rotate)
                transform.localRotation = openRot;
            else
                transform.localPosition = openPos;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null)
            return;

        if (IsPlayerCollider(other))
        {
            playerCollidersInside.Add(other);
            playerInTrigger = true;
            return;
        }

        if (autoOpenForNPC && !isLocked && IsNpcCollider(other))
        {
            npcCountInTrigger++;
            if (!isOpen)
                SetOpen(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other == null)
            return;

        if (IsPlayerCollider(other))
        {
            playerCollidersInside.Remove(other);
            playerInTrigger = playerCollidersInside.Count > 0;
            return;
        }

        if (autoOpenForNPC && IsNpcCollider(other))
        {
            npcCountInTrigger = Mathf.Max(0, npcCountInTrigger - 1);
        }
    }

    private static bool IsPlayerCollider(Collider other)
    {
        Transform t = other.transform;
        while (t != null)
        {
            if (t.CompareTag("Player"))
                return true;
            t = t.parent;
        }
        return false;
    }

    private static bool IsNpcCollider(Collider other)
    {
        if (other.CompareTag("Enemy"))
            return true;
        return other.GetComponentInParent<NavMeshAgent>() != null;
    }

    private void Update()
    {
        if (SceneToggleQ.Instance != null && SceneToggleQ.Instance.IsBoardOpen())
        {
            s_activeTarget = null;
            return;
        }

        if (HidePlayer.Instance != null && HidePlayer.Instance.IsHiding)
        {
            s_activeTarget = null;
            return;
        }

        UpdateSharedTargetSelection();

        if (s_activeTarget != this)
            return;

        bool ePressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        bool clickPressed = allowLeftClick && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        if (Cursor.lockState != CursorLockMode.Locked && Cursor.visible)
            return;

        if (ePressed || clickPressed)
        {
            Interact();
        }
    }

    private static void UpdateSharedTargetSelection()
    {
        if (s_lastSelectFrame == Time.frameCount)
            return;

        s_lastSelectFrame = Time.frameCount;
        s_activeTarget = null;

        if (s_statusToastTimer > 0f)
            s_statusToastTimer -= Time.deltaTime;

        Camera cam = FindActiveGameplayCamera();
        if (cam != null)
        {
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, 3.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                // Yield to PickupableItem directly under crosshair so clues inside drawers can be picked up cleanly.
                if (hit.collider.GetComponentInParent<PickupableItem>() != null)
                    return;

                OpenableFurniture direct = hit.collider.GetComponentInParent<OpenableFurniture>();
                if (direct != null && hit.distance <= direct.interactDistance)
                {
                    s_activeTarget = direct;
                    return;
                }
            }
        }

        // Fallback to trigger proximity selection ("using trigger") picking the closest trigger target to camera/player.
        Vector3 refPos = cam != null ? cam.transform.position : Vector3.zero;
        float bestDist = float.MaxValue;
        for (int i = 0; i < s_instances.Count; i++)
        {
            OpenableFurniture item = s_instances[i];
            if (item == null || !item.useTriggerZone || !item.playerInTrigger)
                continue;

            float d = Vector3.SqrMagnitude(item.transform.position - refPos);
            if (d < bestDist)
            {
                bestDist = d;
                s_activeTarget = item;
            }
        }
    }

    private static Camera FindActiveGameplayCamera()
    {
        Camera cam = Camera.main;
        if (cam != null && cam.isActiveAndEnabled)
            return cam;

        Camera[] cams = FindObjectsByType<Camera>(FindObjectsSortMode.None);
        for (int i = 0; i < cams.Length; i++)
        {
            Camera c = cams[i];
            if (c != null && c.isActiveAndEnabled && c.name != "MINiMapCamera" && c.name != "MirrorCamera")
                return c;
        }
        return null;
    }

    public void Interact()
    {
        if (isLocked)
        {
            s_statusToastText = lockedMessage;
            s_statusToastTimer = 1.6f;
            return;
        }

        SetOpen(!isOpen);
    }

    public void SetOpen(bool open)
    {
        if (isLocked || isOpen == open)
            return;

        isOpen = open;
        if (moveCoroutine != null)
            StopCoroutine(moveCoroutine);

        moveCoroutine = StartCoroutine(AnimateState(isOpen));
    }

    private IEnumerator AnimateState(bool targetOpen)
    {
        Quaternion startR = transform.localRotation;
        Quaternion endR = targetOpen ? openRot : closedRot;

        Vector3 startP = transform.localPosition;
        Vector3 endP = targetOpen ? openPos : closedPos;

        float dur = Mathf.Max(0.05f, duration);
        float elapsed = 0f;

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
            if (motionType == MotionType.Rotate)
                transform.localRotation = Quaternion.Slerp(startR, endR, t);
            else
                transform.localPosition = Vector3.Lerp(startP, endP, t);
            yield return null;
        }

        if (motionType == MotionType.Rotate)
            transform.localRotation = endR;
        else
            transform.localPosition = endP;

        moveCoroutine = null;
    }

    private void OnGUI()
    {
        if (s_activeTarget != this)
            return;

        string msg;
        if (s_statusToastTimer > 0f && !string.IsNullOrEmpty(s_statusToastText))
            msg = s_statusToastText;
        else if (isLocked)
            msg = $"[E / Click] {lockedMessage}";
        else
            msg = isOpen ? $"[E / Click] Close {promptLabel}" : $"[E / Click] Open {promptLabel}";

        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter
        };
        style.normal.textColor = isLocked ? new Color(1f, 0.72f, 0.55f) : Color.white;

        float w = 260f;
        float h = 34f;
        GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.58f, w, h), msg, style);
    }
}
