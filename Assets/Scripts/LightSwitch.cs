using UnityEngine;
using UnityEngine.InputSystem;

public class LightSwitch : MonoBehaviour
{
    public Light targetLight;
    public float interactionDistance = 3f;
    private Transform player;

    void Start()
    {
        GameObject p = GameObject.Find("Player");
        if (p != null)
        {
            player = p.transform;
        }
    }

    void Update()
    {
        if (player == null || targetLight == null) return;

        if (Vector3.Distance(transform.position, player.position) <= interactionDistance)
        {
            bool interactPressed = false;
            
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                interactPressed = true;
            }
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                interactPressed = true;
            }

            if (interactPressed)
            {
                targetLight.enabled = !targetLight.enabled;
                Debug.Log("Light toggled: " + targetLight.enabled);
            }
        }
    }

    void OnGUI()
    {
        if (player != null && targetLight != null)
        {
            if (Vector3.Distance(transform.position, player.position) <= interactionDistance)
            {
                GUI.Label(new Rect(Screen.width / 2 - 50, Screen.height / 2 + 50, 200, 20), "Press E or Click to Toggle Light");
            }
        }
    }
}
