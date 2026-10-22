using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class SafeTrigger : MonoBehaviour
{
    public GameObject player;
    public Camera playerCamera;
    public Camera safeCamera;
    public GameObject safePuzzle;

    private bool inRange;
    private bool puzzleOpen;

    void Awake()
    {
        safePuzzle.SetActive(false);
        safeCamera.enabled = false;
    }

    void Update()
    {
        if (Keyboard.current == null)
            return;

        if (puzzleOpen)
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
                ExitSafe();

            return;
        }

        if (inRange && Keyboard.current.eKey.wasPressedThisFrame)
            StartCoroutine(EnterSafe());
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.transform == player.transform ||
            other.transform.IsChildOf(player.transform))
            inRange = true;
    }

    void OnTriggerExit(Collider other)
    {
        if (other.transform == player.transform ||
            other.transform.IsChildOf(player.transform))
            inRange = false;
    }

    IEnumerator EnterSafe()
    {
        puzzleOpen = true;

        playerCamera.enabled = false;
        player.SetActive(false);

        yield return null;

        safePuzzle.SetActive(true);
        safeCamera.enabled = true;
    }

    void ExitSafe()
    {
        safeCamera.enabled = false;
        safePuzzle.SetActive(false);

        player.SetActive(true);
        playerCamera.enabled = true;

        puzzleOpen = false;
        inRange = true;
    }
}