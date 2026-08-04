using UnityEngine;

public class MiniMapFollow : MonoBehaviour
{
    [Header("Player")]
    public Transform player;

    [Header("Height Above Player")]
    public float height = 20f;

    void LateUpdate()
    {
        if (player == null)
            return;

        transform.position = new Vector3(
            player.position.x,
            height,
            player.position.z
        );
    }
}