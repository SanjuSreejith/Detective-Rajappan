using UnityEngine;

public class CanvasDestroyDebug : MonoBehaviour
{
    private void OnDestroy()
    {
        Debug.LogError(
            "!!! ENEMY CANVAS WAS DESTROYED !!!"
        );
    }
}