using UnityEngine;
using UnityEngine.InputSystem;

public class DialogueTester : MonoBehaviour
{
    public DialogueNode startNode;

    private void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.fKey.wasPressedThisFrame)
        {
            Debug.Log("Starting Dialogue");

            DialogueManager.Instance.StartDialogue(startNode);
        }
    }
}