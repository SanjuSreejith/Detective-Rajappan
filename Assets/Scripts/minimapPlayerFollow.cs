using UnityEngine;

public class MinimapPlayerIcon : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private bool rotateWithPlayer = true;

    private void LateUpdate()
    {
        if (player == null)
            return;

        transform.position = player.position + Vector3.up * 2f;

        if (rotateWithPlayer)
        {
            transform.rotation = Quaternion.Euler(
                90f,
                player.eulerAngles.y,
                0f
            );
        }
        else
        {
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }
    }
}