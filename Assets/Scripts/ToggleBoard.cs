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

    private void Start()
    {
        if (objectToShow != null)
            objectToShow.SetActive(false);
    }

    private void Update()
    {
        if (objectToShow == null)
            return;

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

            if (objectToShow != null)
                objectToShow.SetActive(false);

            Debug.Log("PLAYER EXITED");
        }
    }
}