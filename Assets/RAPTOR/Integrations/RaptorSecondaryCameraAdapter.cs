using UnityEngine;

namespace RAPTOR.Integrations
{
    /// <summary>
    /// Optional non-invasive RAPTOR adapter for non-primary RenderTexture cameras
    /// (security feeds, auxiliary displays, static offscreen cameras).
    ///
    /// Safety guarantees:
    /// - Refuses to throttle primary display cameras (<c>Camera.main</c>, <c>"MainCamera"</c> tag,
    ///   cameras lacking a RenderTexture target, active AudioListeners, or CinemachineBrains).
    /// - Automatically forces Full cadence when <see cref="ForceFullExecution"/> is active or
    ///   while dialogue/puzzle/cutscene overrides are asserted.
    /// - Restores exact original camera enabled state and RenderTexture binding on disable or RAPTOR kill switch.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaptorSecondaryCameraAdapter : MonoBehaviour, IRaptorCameraWorkload, IRaptorRestorable
    {
        [Header("Target Secondary Camera")]
        [SerializeField]
        private Camera targetCamera;

        [SerializeField]
        private RaptorCameraWorkloadKind workloadKind = RaptorCameraWorkloadKind.SecondaryRenderTexture;

        [SerializeField]
        private bool requireRenderTextureTarget = true;

        [Header("Relevance & Zone Association")]
        [SerializeField]
        private RaptorHouseholdRoomZoneAdapter assignedZone;

        [SerializeField]
        private Renderer optionalDisplayRenderer;

        [SerializeField]
        private string displayTexturePropertyName = "_MainTex";

        [Range(0f, 1f)]
        [SerializeField]
        private float baselineGameplayRelevance = 0.25f;

        [Header("Optional RenderTexture Resolution Scaling")]
        [SerializeField]
        private bool allowRenderTextureScaling = true;

        [Min(64)]
        [SerializeField]
        private int minimumScaledWidth = 128;

        [Min(64)]
        [SerializeField]
        private int minimumScaledHeight = 128;

        [Header("Movement Refresh Sensitivity")]
        [SerializeField]
        private Transform trackedActivityTransform;

        [Min(0.001f)]
        [SerializeField]
        private float movementThreshold = 0.02f;

        [Header("Safety Overrides")]
        [SerializeField]
        private bool forceFullExecution;

        [SerializeField]
        private bool forceFullWhenDisplayVisible = true;

        private IRaptorZone explicitZoneOverride;
        private RaptorRuntime boundRuntime;
        private RaptorCameraHandle cameraHandle = RaptorCameraHandle.Invalid;
        private bool registered;

        private bool baselineCaptured;
        private bool originalCameraEnabled;
        private RenderTexture originalTargetTexture;
        private RenderTexture scaledRenderTexture;
        private int currentScaledWidth;
        private int currentScaledHeight;

        private bool hasLastTransformPose;
        private Vector3 lastTrackedPos;
        private Quaternion lastTrackedRot;
        private bool dirtyNeedsRender = true;

        public RaptorSimulationTier CurrentTier { get; private set; } = RaptorSimulationTier.Full;
        public RaptorCameraRenderAction CurrentRenderAction { get; private set; } = RaptorCameraRenderAction.FullContinuous;
        public float CurrentResolutionScale { get; private set; } = 1f;
        public long ScheduledRenderCalls { get; private set; }
        public RaptorCameraHandle CameraHandle => cameraHandle;

        public bool ForceFullExecution
        {
            get => forceFullExecution;
            set => forceFullExecution = value;
        }

        public string CameraWorkloadName => targetCamera != null
            ? targetCamera.gameObject.name + ".SecondaryCamera"
            : gameObject.name + ".SecondaryCamera";

        public bool IsCameraWorkloadValid => this != null && gameObject != null && isActiveAndEnabled && targetCamera != null;
        public Camera TargetCamera => targetCamera;
        public RaptorCameraWorkloadKind WorkloadKind => workloadKind;
        public Vector3 WorldPosition => targetCamera != null ? targetCamera.transform.position : transform.position;
        public float GameplayRelevance => ForceFullInternal ? 1f : baselineGameplayRelevance;

        public bool IsVisibleToObserver
        {
            get
            {
                if (optionalDisplayRenderer != null)
                    return optionalDisplayRenderer.isVisible;

                return true;
            }
        }

        public bool HasDynamicActivity
        {
            get
            {
                Transform subject = trackedActivityTransform != null
                    ? trackedActivityTransform
                    : (targetCamera != null ? targetCamera.transform : transform);

                if (subject == null)
                    return true;

                if (!hasLastTransformPose)
                {
                    lastTrackedPos = subject.position;
                    lastTrackedRot = subject.rotation;
                    hasLastTransformPose = true;
                    return true;
                }

                bool moved = Vector3.SqrMagnitude(subject.position - lastTrackedPos) > (movementThreshold * movementThreshold) ||
                             Quaternion.Angle(subject.rotation, lastTrackedRot) > 0.5f;

                if (moved)
                {
                    dirtyNeedsRender = true;
                    lastTrackedPos = subject.position;
                    lastTrackedRot = subject.rotation;
                }

                return dirtyNeedsRender;
            }
        }

        public IRaptorZone AssignedZone => explicitZoneOverride ?? assignedZone;
        bool IRaptorCameraWorkload.ForceFullExecution => ForceFullInternal;
        public RaptorWorkloadPriority BasePriority => RaptorWorkloadPriority.Low;

        private bool ForceFullInternal
        {
            get
            {
                if (forceFullExecution)
                    return true;

                if (IsUnsafePrimaryOrGameplayCamera(targetCamera, requireRenderTextureTarget))
                    return true;

                if (forceFullWhenDisplayVisible && optionalDisplayRenderer != null && optionalDisplayRenderer.isVisible)
                {
                    IRaptorZone zone = AssignedZone;
                    if (zone != null && zone.ContainsPlayer)
                        return true;
                }

                if (DialogueManager.Instance != null && DialogueManager.Instance.IsInDialogueOrMindSpace)
                    return true;

                return false;
            }
        }

        private void Awake()
        {
            ResolveAndCaptureBaseline();
        }

        private void OnEnable()
        {
            ResolveAndCaptureBaseline();
            TryBindAndRegister(RaptorRuntime.Instance);
        }

        private void Start()
        {
            if (!registered && RaptorRuntime.Instance != null)
                TryBindAndRegister(RaptorRuntime.Instance);
        }

        private void OnDisable()
        {
            UnregisterFromRuntime();
        }

        private void OnDestroy()
        {
            UnregisterFromRuntime();
            ReleaseScaledRenderTexture();
        }

        public void SetCamera(Camera cam)
        {
            if (targetCamera == cam)
                return;

            RestoreCameraState();
            targetCamera = cam;
            baselineCaptured = false;
            ResolveAndCaptureBaseline();
        }

        public void SetZone(IRaptorZone zone)
        {
            explicitZoneOverride = zone;
        }

        public void MarkDirty()
        {
            dirtyNeedsRender = true;
        }

        public bool TryBindAndRegister(RaptorRuntime runtime)
        {
            if (runtime == null)
                return false;

            ResolveAndCaptureBaseline();
            if (!IsCameraWorkloadValid)
                return false;

            if (registered && boundRuntime == runtime && runtime.Cameras != null && runtime.Cameras.IsHandleValid(cameraHandle))
                return true;

            UnregisterFromRuntime();

            boundRuntime = runtime;
            if (runtime.StateRegistry != null)
            {
                if (targetCamera != null && !IsUnsafePrimaryOrGameplayCamera(targetCamera, false))
                    runtime.StateRegistry.CaptureBehaviour(targetCamera);
                runtime.StateRegistry.RegisterRestorable(this);
            }

            cameraHandle = runtime.RegisterCameraWorkload(this);
            registered = cameraHandle.IsValid;
            return registered;
        }

        public void UnregisterFromRuntime()
        {
            if (registered && boundRuntime != null && cameraHandle.IsValid)
                boundRuntime.UnregisterCameraWorkload(cameraHandle);
            else
                RestoreCameraState();

            if (boundRuntime != null && boundRuntime.StateRegistry != null)
                boundRuntime.StateRegistry.UnregisterRestorable(this);

            registered = false;
            cameraHandle = RaptorCameraHandle.Invalid;
            boundRuntime = null;
        }

        public void ApplyCameraSchedule(
            RaptorSimulationTier tier,
            RaptorCameraRenderAction renderAction,
            float targetIntervalSeconds,
            float resolutionScale,
            float relevanceScore)
        {
            CurrentTier = tier;
            CurrentRenderAction = renderAction;
            CurrentResolutionScale = Mathf.Clamp(resolutionScale, 0.25f, 1f);

            if (!baselineCaptured || targetCamera == null)
                return;

            // Never touch an unsafe primary camera or force-enable a camera that started disabled.
            if (IsUnsafePrimaryOrGameplayCamera(targetCamera, requireRenderTextureTarget) || !originalCameraEnabled)
                return;

            if (tier == RaptorSimulationTier.Full || renderAction == RaptorCameraRenderAction.FullContinuous)
            {
                RestoreRenderTextureOnly();
                targetCamera.enabled = originalCameraEnabled;
                dirtyNeedsRender = true;
                return;
            }

            // Suppress Unity's automatic every-frame render pass; ExecuteScheduledRender drives manual cadence safely.
            targetCamera.enabled = false;

            if (allowRenderTextureScaling && CurrentResolutionScale < 0.99f && originalTargetTexture != null)
                EnsureScaledRenderTexture(CurrentResolutionScale);
            else
                RestoreRenderTextureOnly();
        }

        public bool ExecuteScheduledRender(float elapsedSinceLastRender)
        {
            if (!baselineCaptured || targetCamera == null || !originalCameraEnabled)
                return false;

            if (CurrentRenderAction == RaptorCameraRenderAction.Suspended || CurrentTier == RaptorSimulationTier.Dormant)
                return false;

            if (IsUnsafePrimaryOrGameplayCamera(targetCamera, requireRenderTextureTarget))
                return false;

            bool prevEnabled = targetCamera.enabled;
            targetCamera.enabled = false;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                targetCamera.Render();
            ScheduledRenderCalls++;
            dirtyNeedsRender = false;
            targetCamera.enabled = prevEnabled;
            return true;
        }

        public void RestoreManagedState()
        {
            RestoreCameraState();
        }

        public void RestoreCameraState()
        {
            CurrentTier = RaptorSimulationTier.Full;
            CurrentRenderAction = RaptorCameraRenderAction.FullContinuous;
            CurrentResolutionScale = 1f;

            if (!baselineCaptured)
                return;

            RestoreRenderTextureOnly();
            ReleaseScaledRenderTexture();

            if (targetCamera != null)
                targetCamera.enabled = originalCameraEnabled;
        }

        public static bool IsUnsafePrimaryOrGameplayCamera(Camera cam, bool requireRenderTexture)
        {
            if (cam == null)
                return true;

            if (Camera.main != null && cam == Camera.main)
                return true;

            if (cam.CompareTag("MainCamera"))
                return true;

            if (requireRenderTexture && cam.targetTexture == null)
                return true;

            if (cam.GetComponent("CinemachineBrain") != null || cam.GetComponent("CinemachineCamera") != null)
                return true;

            AudioListener listener = cam.GetComponent<AudioListener>();
            if (listener != null && listener.enabled)
                return true;

            return false;
        }

        private void ResolveAndCaptureBaseline()
        {
            if (targetCamera == null)
                targetCamera = GetComponent<Camera>();

            if (assignedZone == null)
                assignedZone = GetComponentInParent<RaptorHouseholdRoomZoneAdapter>();

            if (baselineCaptured || targetCamera == null)
                return;

            originalCameraEnabled = targetCamera.enabled;
            originalTargetTexture = targetCamera.targetTexture;
            baselineCaptured = true;
        }

        private void EnsureScaledRenderTexture(float scale)
        {
            if (originalTargetTexture == null || targetCamera == null)
                return;

            int targetW = Mathf.Max(minimumScaledWidth, Mathf.RoundToInt(originalTargetTexture.width * scale));
            int targetH = Mathf.Max(minimumScaledHeight, Mathf.RoundToInt(originalTargetTexture.height * scale));
            if (targetW >= originalTargetTexture.width && targetH >= originalTargetTexture.height)
            {
                RestoreRenderTextureOnly();
                return;
            }

            if (scaledRenderTexture == null || currentScaledWidth != targetW || currentScaledHeight != targetH)
            {
                ReleaseScaledRenderTexture();
                scaledRenderTexture = new RenderTexture(targetW, targetH, originalTargetTexture.depth, originalTargetTexture.format)
                {
                    name = originalTargetTexture.name + "_RAPTOR_Scaled",
                    antiAliasing = 1,
                    filterMode = originalTargetTexture.filterMode
                };
                currentScaledWidth = targetW;
                currentScaledHeight = targetH;
            }

            targetCamera.targetTexture = scaledRenderTexture;
            ApplyDisplayRendererTexture(scaledRenderTexture);
        }

        private void RestoreRenderTextureOnly()
        {
            if (targetCamera != null && originalTargetTexture != null && targetCamera.targetTexture != originalTargetTexture)
                targetCamera.targetTexture = originalTargetTexture;

            if (originalTargetTexture != null)
                ApplyDisplayRendererTexture(originalTargetTexture);
        }

        private void ApplyDisplayRendererTexture(RenderTexture rt)
        {
            if (optionalDisplayRenderer == null || rt == null || !Application.isPlaying)
                return;

            Material mat = optionalDisplayRenderer.material;
            if (mat != null && mat.HasProperty(displayTexturePropertyName))
                mat.SetTexture(displayTexturePropertyName, rt);
        }

        private void ReleaseScaledRenderTexture()
        {
            if (scaledRenderTexture != null)
            {
                if (Application.isPlaying)
                    Destroy(scaledRenderTexture);
                else
                    DestroyImmediate(scaledRenderTexture);
                scaledRenderTexture = null;
            }
            currentScaledWidth = 0;
            currentScaledHeight = 0;
        }
    }
}
