using UnityEngine;

namespace RAPTOR.Integrations
{
    /// <summary>
    /// Optional non-invasive RAPTOR adapter optimizing Detective Rajappan's planar mirrors
    /// (<see cref="MirrorCamera"/> and optional <see cref="MirrorTrigger"/>) without modifying
    /// or replacing existing mirror scripts.
    ///
    /// Correctness &amp; safety design:
    /// - Runs in <c>LateUpdate</c> after <see cref="MirrorCamera"/> computes reflection pose and oblique clip projection,
    ///   so throttled manual renders never use a stale projection matrix.
    /// - Forces Full cadence when the player is close in front of the mirror (<see cref="nearMirrorFullDistance"/>).
    /// - Respects <see cref="MirrorTrigger"/>: never forces a dormant triggered mirror active while the trigger keeps it off.
    /// - Optionally scales RenderTexture resolution cleanly in Reduced/Lightweight tiers and restores exact original
    ///   camera, RenderTexture, and material bindings when disabled or ForceFull.
    /// </summary>
    [DefaultExecutionOrder(250)]
    [DisallowMultipleComponent]
    public sealed class RaptorMirrorAdapter : MonoBehaviour, IRaptorCameraWorkload, IRaptorRestorable
    {
        [Header("Existing Mirror References")]
        [SerializeField]
        private MirrorCamera mirrorCameraScript;

        [SerializeField]
        private Camera mirrorUnityCamera;

        [SerializeField]
        private Renderer mirrorRenderer;

        [SerializeField]
        private MirrorTrigger optionalMirrorTrigger;

        [SerializeField]
        private RaptorHouseholdRoomZoneAdapter assignedZone;

        [Header("Near-Mirror & Reflection Safety")]
        [Min(0.5f)]
        [SerializeField]
        private float nearMirrorFullDistance = 4.5f;

        [Min(0.1f)]
        [SerializeField]
        private float mirrorFacingCosThreshold = -0.15f;

        [SerializeField]
        private bool forceFullExecution;

        [Header("Demand-Driven Refresh & Resolution Scaling")]
        [Min(0.0005f)]
        [SerializeField]
        private float viewerMoveThreshold = 0.015f;

        [Min(0.05f)]
        [SerializeField]
        private float viewerTurnDegreesThreshold = 0.40f;

        [SerializeField]
        private Transform[] trackedReflectedSubjects;

        [SerializeField]
        private bool allowRenderTextureScaling = true;

        [SerializeField]
        private string mirrorTexturePropertyName = "_MainTex";

        [Min(64)]
        [SerializeField]
        private int minScaledWidth = 128;

        [Min(64)]
        [SerializeField]
        private int minScaledHeight = 128;

        private IRaptorZone explicitZoneOverride;
        private RaptorRuntime boundRuntime;
        private RaptorCameraHandle cameraHandle = RaptorCameraHandle.Invalid;
        private bool registered;

        private bool baselineCaptured;
        private bool originalCameraEnabled;
        private RenderTexture originalTargetTexture;
        private RenderTexture scaledRenderTexture;
        private int scaledWidth;
        private int scaledHeight;

        private bool renderPendingThisLateUpdate;
        private bool hasViewerPose;
        private Vector3 lastViewerPos;
        private Quaternion lastViewerRot;
        private Vector3[] lastSubjectPositions;
        private bool dirtyReflection = true;

        public RaptorSimulationTier CurrentTier { get; private set; } = RaptorSimulationTier.Full;
        public RaptorCameraRenderAction CurrentRenderAction { get; private set; } = RaptorCameraRenderAction.FullContinuous;
        public float CurrentResolutionScale { get; private set; } = 1f;
        public long ScheduledRenderCalls { get; private set; }
        public long SkippedDemandCalls { get; private set; }
        public RaptorCameraHandle CameraHandle => cameraHandle;

        public bool ForceFullExecution
        {
            get => forceFullExecution;
            set => forceFullExecution = value;
        }

        public string CameraWorkloadName => mirrorUnityCamera != null
            ? mirrorUnityCamera.gameObject.name + ".Mirror"
            : gameObject.name + ".Mirror";

        public bool IsCameraWorkloadValid =>
            this != null && gameObject != null && isActiveAndEnabled && mirrorUnityCamera != null;

        public Camera TargetCamera => mirrorUnityCamera;
        public RaptorCameraWorkloadKind WorkloadKind => RaptorCameraWorkloadKind.Mirror;
        public Vector3 WorldPosition => ResolveMirrorSurfacePosition();

        public float GameplayRelevance
        {
            get
            {
                if (IsForcedFullInternal())
                    return 1f;

                return IsViewerInFrontOfMirror() ? 0.72f : 0.15f;
            }
        }

        public bool IsVisibleToObserver
        {
            get
            {
                if (mirrorRenderer != null && Application.isPlaying && !mirrorRenderer.isVisible)
                    return false;

                return IsViewerInFrontOfMirror();
            }
        }

        public bool HasDynamicActivity => EvaluateMovementDirty();

        public IRaptorZone AssignedZone => explicitZoneOverride ?? assignedZone;
        bool IRaptorCameraWorkload.ForceFullExecution => IsForcedFullInternal();
        public RaptorWorkloadPriority BasePriority => RaptorWorkloadPriority.Normal;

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

        private void LateUpdate()
        {
            if (!renderPendingThisLateUpdate)
                return;

            renderPendingThisLateUpdate = false;
            RenderMirrorNow();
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

        public void SetZone(IRaptorZone zone)
        {
            explicitZoneOverride = zone;
        }

        public void SetMirrorReferences(
            MirrorCamera script,
            Camera cam,
            Renderer rendererComponent = null,
            MirrorTrigger trigger = null)
        {
            RestoreCameraState();
            mirrorCameraScript = script;
            mirrorUnityCamera = cam;
            mirrorRenderer = rendererComponent;
            optionalMirrorTrigger = trigger;
            baselineCaptured = false;
            ResolveAndCaptureBaseline();
        }

        public void MarkReflectionDirty()
        {
            dirtyReflection = true;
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
                if (mirrorUnityCamera != null && !IsPrimaryCameraRef(mirrorUnityCamera))
                    runtime.StateRegistry.CaptureBehaviour(mirrorUnityCamera);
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
            renderPendingThisLateUpdate = false;

            if (!baselineCaptured || mirrorUnityCamera == null)
                return;

            if (IsPrimaryCameraRef(mirrorUnityCamera))
                return;

            // If an existing MirrorTrigger is currently suppressing the mirror, do not turn it on behind its back.
            if (IsSuppressedByMirrorTrigger())
            {
                mirrorUnityCamera.enabled = false;
                RestoreRenderTextureOnly();
                return;
            }

            if (tier == RaptorSimulationTier.Full || renderAction == RaptorCameraRenderAction.FullContinuous)
            {
                RestoreRenderTextureOnly();
                mirrorUnityCamera.enabled = originalCameraEnabled;
                dirtyReflection = true;
                return;
            }

            mirrorUnityCamera.enabled = false;

            if (allowRenderTextureScaling && CurrentResolutionScale < 0.99f && originalTargetTexture != null)
                EnsureScaledRenderTexture(CurrentResolutionScale);
            else
                RestoreRenderTextureOnly();
        }

        public bool ExecuteScheduledRender(float elapsedSinceLastRender)
        {
            if (!baselineCaptured || mirrorUnityCamera == null)
                return false;

            if (CurrentTier == RaptorSimulationTier.Dormant ||
                CurrentRenderAction == RaptorCameraRenderAction.Suspended)
            {
                return false;
            }

            if (IsPrimaryCameraRef(mirrorUnityCamera) || IsSuppressedByMirrorTrigger())
                return false;

            if (!originalCameraEnabled && optionalMirrorTrigger == null)
                return false;

            if (CurrentTier == RaptorSimulationTier.Lightweight && !EvaluateMovementDirty())
            {
                SkippedDemandCalls++;
                return false;
            }

            // Defer actual GPU Render() to LateUpdate when playing so MirrorCamera.LateUpdate()
            // finishes computing the reflected pose and oblique projection matrix first.
            if (Application.isPlaying)
            {
                renderPendingThisLateUpdate = true;
                return true;
            }

            return RenderMirrorNow();
        }

        /// <summary>
        /// Immediately executes any queued mirror render using current reflection matrices.
        /// Also invoked automatically in <c>LateUpdate</c> after <see cref="MirrorCamera.LateUpdate"/>.
        /// </summary>
        public bool RenderMirrorNow()
        {
            if (!baselineCaptured || mirrorUnityCamera == null)
                return false;

            if (IsPrimaryCameraRef(mirrorUnityCamera) || IsSuppressedByMirrorTrigger())
                return false;

            bool prevEnabled = mirrorUnityCamera.enabled;
            mirrorUnityCamera.enabled = false;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                mirrorUnityCamera.Render();
            mirrorUnityCamera.enabled = prevEnabled;

            ScheduledRenderCalls++;
            dirtyReflection = false;
            return true;
        }

        public void RestoreManagedState()
        {
            RestoreCameraState();
        }

        public void RestoreCameraState()
        {
            renderPendingThisLateUpdate = false;
            CurrentTier = RaptorSimulationTier.Full;
            CurrentRenderAction = RaptorCameraRenderAction.FullContinuous;
            CurrentResolutionScale = 1f;

            if (!baselineCaptured)
                return;

            RestoreRenderTextureOnly();
            ReleaseScaledRenderTexture();

            if (mirrorUnityCamera != null && !IsSuppressedByMirrorTrigger())
                mirrorUnityCamera.enabled = originalCameraEnabled;
        }

        private bool IsForcedFullInternal()
        {
            if (forceFullExecution)
                return true;

            if (IsPrimaryCameraRef(mirrorUnityCamera))
                return true;

            Camera viewer = ResolveViewerCamera();
            if (viewer != null)
            {
                Vector3 surfacePos = ResolveMirrorSurfacePosition();
                float dist = Vector3.Distance(viewer.transform.position, surfacePos);
                if (dist <= nearMirrorFullDistance && IsViewerInFrontOfMirror())
                    return true;
            }

            if (DialogueManager.Instance != null && DialogueManager.Instance.IsInDialogueOrMindSpace)
                return true;

            return false;
        }

        private bool IsViewerInFrontOfMirror()
        {
            Camera viewer = ResolveViewerCamera();
            if (viewer == null)
                return true;

            Transform plane = mirrorCameraScript != null && mirrorCameraScript.mirrorPlane != null
                ? mirrorCameraScript.mirrorPlane
                : (mirrorRenderer != null ? mirrorRenderer.transform : transform);

            Vector3 toViewer = viewer.transform.position - plane.position;
            if (toViewer.sqrMagnitude < 0.0001f)
                return true;

            // In Detective Rajappan's MirrorCamera, mirror Quad front normal is -mirrorPlane.forward.
            Vector3 normal = -plane.forward;
            float facingDot = Vector3.Dot(normal.normalized, toViewer.normalized);
            return facingDot >= mirrorFacingCosThreshold;
        }

        private bool EvaluateMovementDirty()
        {
            Camera viewer = ResolveViewerCamera();
            if (viewer != null)
            {
                Vector3 vPos = viewer.transform.position;
                Quaternion vRot = viewer.transform.rotation;
                if (!hasViewerPose ||
                    Vector3.SqrMagnitude(vPos - lastViewerPos) > viewerMoveThreshold * viewerMoveThreshold ||
                    Quaternion.Angle(vRot, lastViewerRot) > viewerTurnDegreesThreshold)
                {
                    hasViewerPose = true;
                    lastViewerPos = vPos;
                    lastViewerRot = vRot;
                    dirtyReflection = true;
                }
            }

            if (trackedReflectedSubjects != null && trackedReflectedSubjects.Length > 0)
            {
                if (lastSubjectPositions == null || lastSubjectPositions.Length != trackedReflectedSubjects.Length)
                {
                    lastSubjectPositions = new Vector3[trackedReflectedSubjects.Length];
                    dirtyReflection = true;
                }

                float sqrThresh = viewerMoveThreshold * viewerMoveThreshold;
                for (int i = 0; i < trackedReflectedSubjects.Length; i++)
                {
                    Transform subj = trackedReflectedSubjects[i];
                    if (subj == null)
                        continue;

                    if (Vector3.SqrMagnitude(subj.position - lastSubjectPositions[i]) > sqrThresh)
                    {
                        lastSubjectPositions[i] = subj.position;
                        dirtyReflection = true;
                    }
                }
            }

            return dirtyReflection;
        }

        private bool IsSuppressedByMirrorTrigger()
        {
            if (optionalMirrorTrigger == null)
                return false;

            if (mirrorRenderer != null && optionalMirrorTrigger.renderTextureMaterial != null)
                return mirrorRenderer.sharedMaterial != optionalMirrorTrigger.renderTextureMaterial;

            return false;
        }

        private Camera ResolveViewerCamera()
        {
            if (mirrorCameraScript != null && mirrorCameraScript.mainCamera != null)
                return mirrorCameraScript.mainCamera;

            return Camera.main;
        }

        private Vector3 ResolveMirrorSurfacePosition()
        {
            if (mirrorCameraScript != null && mirrorCameraScript.mirrorPlane != null)
                return mirrorCameraScript.mirrorPlane.position;

            if (mirrorRenderer != null)
                return mirrorRenderer.transform.position;

            return mirrorUnityCamera != null ? mirrorUnityCamera.transform.position : transform.position;
        }

        private static bool IsPrimaryCameraRef(Camera cam)
        {
            if (cam == null)
                return false;

            if (Camera.main != null && cam == Camera.main)
                return true;

            if (cam.CompareTag("MainCamera"))
                return true;

            return cam.GetComponent("CinemachineBrain") != null;
        }

        private void ResolveAndCaptureBaseline()
        {
            if (mirrorCameraScript == null)
                mirrorCameraScript = GetComponent<MirrorCamera>();

            if (mirrorUnityCamera == null)
                mirrorUnityCamera = mirrorCameraScript != null ? mirrorCameraScript.GetComponent<Camera>() : GetComponent<Camera>();

            if (mirrorRenderer == null && mirrorCameraScript != null && mirrorCameraScript.mirrorPlane != null)
                mirrorRenderer = mirrorCameraScript.mirrorPlane.GetComponent<Renderer>();

            if (mirrorRenderer == null && transform.parent != null)
                mirrorRenderer = transform.parent.GetComponent<Renderer>();

            if (optionalMirrorTrigger == null)
                optionalMirrorTrigger = GetComponentInParent<MirrorTrigger>();

            if (assignedZone == null)
                assignedZone = GetComponentInParent<RaptorHouseholdRoomZoneAdapter>();

            if (baselineCaptured || mirrorUnityCamera == null)
                return;

            originalCameraEnabled = mirrorUnityCamera.enabled;
            originalTargetTexture = mirrorUnityCamera.targetTexture;
            baselineCaptured = true;
        }

        private void EnsureScaledRenderTexture(float scale)
        {
            if (originalTargetTexture == null || mirrorUnityCamera == null)
                return;

            int w = Mathf.Max(minScaledWidth, Mathf.RoundToInt(originalTargetTexture.width * scale));
            int h = Mathf.Max(minScaledHeight, Mathf.RoundToInt(originalTargetTexture.height * scale));
            if (w >= originalTargetTexture.width && h >= originalTargetTexture.height)
            {
                RestoreRenderTextureOnly();
                return;
            }

            if (scaledRenderTexture == null || scaledWidth != w || scaledHeight != h)
            {
                ReleaseScaledRenderTexture();
                scaledRenderTexture = new RenderTexture(w, h, originalTargetTexture.depth, originalTargetTexture.format)
                {
                    name = originalTargetTexture.name + "_RAPTOR_MirrorScaled",
                    antiAliasing = 1,
                    filterMode = originalTargetTexture.filterMode
                };
                scaledWidth = w;
                scaledHeight = h;
            }

            mirrorUnityCamera.targetTexture = scaledRenderTexture;
            ApplyMirrorMaterialTexture(scaledRenderTexture);
        }

        private void RestoreRenderTextureOnly()
        {
            if (mirrorUnityCamera != null && originalTargetTexture != null && mirrorUnityCamera.targetTexture != originalTargetTexture)
                mirrorUnityCamera.targetTexture = originalTargetTexture;

            if (originalTargetTexture != null)
                ApplyMirrorMaterialTexture(originalTargetTexture);
        }

        private void ApplyMirrorMaterialTexture(RenderTexture rt)
        {
            if (mirrorRenderer == null || rt == null || !Application.isPlaying)
                return;

            Material mat = mirrorRenderer.material;
            if (mat != null && mat.HasProperty(mirrorTexturePropertyName))
                mat.SetTexture(mirrorTexturePropertyName, rt);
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
            scaledWidth = 0;
            scaledHeight = 0;
        }
    }
}
