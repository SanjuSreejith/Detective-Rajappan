using UnityEngine;
using UnityEngine.InputSystem;

public class TriggerKeyObject : MonoBehaviour
{
    [Header("Object")]
    [SerializeField] private GameObject objectToShow;

    [Header("Input")]
    [SerializeField] private Key showKey = Key.E;

    [Header("Player")]
    [SerializeField] private string playerTag = "Player";

    private bool playerInside = false;

    private bool IsTextCanvas(GameObject obj)
    {
        if (obj == null) return false;
        string n = obj.name.ToLower().Replace(" ", "");
        return n == "textcanvas";
    }

    private void Start()
    {
        if (objectToShow != null && !IsTextCanvas(objectToShow))
            objectToShow.SetActive(false);
        else if (objectToShow != null && IsTextCanvas(objectToShow))
            objectToShow.SetActive(true);
    }

    private void Update()
    {
        if (objectToShow == null)
            return;

        if (IsTextCanvas(objectToShow))
        {
            if (!objectToShow.activeSelf)
                objectToShow.SetActive(true);
            return;
        }

        if (!playerInside)
        {
            objectToShow.SetActive(false);
            return;
        }

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        // Show while holding the key
        bool keyHeld = keyboard[showKey].isPressed;

        objectToShow.SetActive(keyHeld);
    }

    private void OnTriggerEnter(Collider other)
    {
        Debug.Log("Something entered trigger: " + other.name);

        if (other.CompareTag(playerTag))
        {
            playerInside = true;
            Debug.Log("PLAYER ENTERED - Key can now show object");
        }
    }

    private void OnTriggerExit(Collider other)
    {
        Debug.Log("Something exited trigger: " + other.name);

        if (other.CompareTag(playerTag))
        {
            playerInside = false;

            if (objectToShow != null && !IsTextCanvas(objectToShow))
                objectToShow.SetActive(false);

            Debug.Log("PLAYER EXITED");
        }
    }
}