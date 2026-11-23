using UnityEngine;

public class MirrorTrigger : MonoBehaviour
{
    [Header("Mirror")]
    public Camera mirrorCamera;

    [Header("Mirror Materials")]
    public Renderer mirrorRenderer;
    public Material reflectionProbeMaterial;
    public Material renderTextureMaterial;

    [Header("Player Body")]
    public GameObject detectiveBody;

    private void Start()
    {
        SetMirrorState(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player"))
            return;

        SetMirrorState(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player"))
            return;

        SetMirrorState(false);
    }

    private void SetMirrorState(bool active)
    {
        if (mirrorCamera != null)
            mirrorCamera.enabled = active;

        if (detectiveBody != null)
            detectiveBody.SetActive(active);

        if (mirrorRenderer != null)
        {
            mirrorRenderer.material =
                active
                ? renderTextureMaterial
                : reflectionProbeMaterial;
        }
    }
}