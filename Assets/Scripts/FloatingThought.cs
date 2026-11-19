using UnityEngine;

public class FloatingThought : MonoBehaviour
{
    [Header("Floating")]
    public float floatAmount = 0.05f;
    public float floatSpeed = 2f;

    [Header("Look At")]
    public Camera targetCamera;

    private Vector3 startLocalPos;
    private float randomOffset;

    private void Start()
    {
        startLocalPos = transform.localPosition;
        randomOffset = Random.Range(0f, 10f);

        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }
    }

    private void LateUpdate()
    {
        // Floating
        Vector3 pos = startLocalPos;

        pos.y += Mathf.Sin(
            (Time.unscaledTime + randomOffset)
            * floatSpeed)
            * floatAmount;

        transform.localPosition = pos;

        // Face camera
        if (targetCamera != null)
        {
            transform.rotation =
                Quaternion.LookRotation(
                    transform.position -
                    targetCamera.transform.position);
        }
    }
}