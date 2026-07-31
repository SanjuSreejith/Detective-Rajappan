using UnityEngine;

[RequireComponent(typeof(Camera))]
public class MirrorCamera : MonoBehaviour
{
    public Transform mirrorPlane;
    public Camera mainCamera;
    private Camera mirrorCam;

    void Start()
    {
        mirrorCam = GetComponent<Camera>();
        if (mainCamera == null) mainCamera = Camera.main;
    }

    void LateUpdate()
    {
        if (mirrorPlane == null || mainCamera == null) return;

        // Calculate reflected position
        Vector3 localPos = mirrorPlane.InverseTransformPoint(mainCamera.transform.position);
        localPos.z = -localPos.z; // Reflect across Z axis
        transform.position = mirrorPlane.TransformPoint(localPos);

        // Calculate reflected rotation
        Vector3 forward = mainCamera.transform.forward;
        Vector3 up = mainCamera.transform.up;

        Vector3 localForward = mirrorPlane.InverseTransformDirection(forward);
        localForward.z = -localForward.z;
        Vector3 newForward = mirrorPlane.TransformDirection(localForward);

        Vector3 localUp = mirrorPlane.InverseTransformDirection(up);
        localUp.z = -localUp.z;
        Vector3 newUp = mirrorPlane.TransformDirection(localUp);

        transform.rotation = Quaternion.LookRotation(newForward, newUp);

        // Oblique Projection to prevent looking through walls behind the mirror
        // A Unity Quad faces negative Z direction.
        Vector3 normal = -mirrorPlane.forward;
        Vector4 clipPlane = CameraSpacePlane(mirrorCam, mirrorPlane.position, normal, 1.0f);
        mirrorCam.projectionMatrix = mainCamera.CalculateObliqueMatrix(clipPlane);
    }

    private Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float sideSign)
    {
        Vector3 offsetPos = pos + normal * 0.05f; // small offset to avoid z-fighting
        Matrix4x4 m = cam.worldToCameraMatrix;
        Vector3 cpos = m.MultiplyPoint(offsetPos);
        Vector3 cnormal = m.MultiplyVector(normal).normalized * sideSign;
        return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
    }
}
