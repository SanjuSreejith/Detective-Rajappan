using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace RAPTOR
{
    /// <summary>
    /// Central runtime coordinator for RAPTOR (Rajappan Adaptive Performance &amp; Task Optimization Runtime).
    /// Completely optional and self-contained; safe to toggle off at runtime with guaranteed restoration
    /// of managed Unity component states, adaptive tiers, and subsystems.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaptorRuntime : MonoBehaviour
    {
        private static readonly ProfilerMarker FrameTickMarker = new ProfilerMarker("RAPTOR.Runtime.FrameTick");

        public static RaptorRuntime Instance { get; private set; }

        [Header("Master Control")]
        [SerializeField]
        [Tooltip("Master kill-switch. Disabling restores all managed Unity component states and adaptive entities immediately.")]
        private bool raptorEnabled = true;

        [Header("Configuration Profile")]
        [SerializeField]
        [Tooltip("Optional ScriptableObject profile asset. If unassigned, Fallback Preset is used.")]
        private RaptorProfile profileAsset;

        [SerializeField]
        [Tooltip("Preset used automatically when no RaptorProfile asset is assigned.")]
        private RaptorProfilePreset fallbackPreset = RaptorProfilePreset.Balanced;

        [Header("Observer (Phase 2 Perceptual Scoring)")]
        [SerializeField]
        [Tooltip("Optional player/camera used to score adaptive entities. Falls back to cached Camera.main when unassigned.")]
        private Camera observerCamera;

        [SerializeField]
        [Tooltip("Optional explicit transform fallback if scoring relative to a non-camera object.")]
        private Transform observerTransform;

        private readonly List<IRaptorManagedSystem> managedSystems = new List<IRaptorManagedSystem>(8);

        private RaptorProfileData activeProfileData;
        private bool profileInitialized;
        private bool systemsActiveState;
        private bool runtimeInitialized;
        private bool hasClockTime;
        private float currentClockTime;

        private Camera cachedFallbackCamera;
        private float nextMainCameraLookupTime;
        private bool hasManualObserverOverride;
        private RaptorPerceptualObserver manualObserverOverride;
        private float observerTransformFov = -1f;

        public event Action<bool> OnEnabledChanged;

        public bool IsEnabled => raptorEnabled && isActiveAndEnabled;
        public RaptorProfile ProfileAsset => profileAsset;
        public RaptorProfileData ActiveProfileData
        {
            get
            {
                EnsureInitialized();
                return activeProfileData;
            }
        }

        public RaptorBudgetManager Scheduler { get; private set; }
        public RaptorMonitor Monitor { get; private set; }
        public RaptorStateRegistry StateRegistry { get; private set; }
        public RaptorAdaptiveManager Adaptive { get; private set; }
        public RaptorZoneManager Zones { get; private set; }
        public RaptorCameraManager Cameras { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[RAPTOR] Duplicate RaptorRuntime detected; disabling duplicate component.", this);
                enabled = false;
                return;
            }

            Instance = this;
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            SyncManagedState();
        }

        private void OnDisable()
        {
            if (runtimeInitialized)
                DeactivateSystemsAndRestoreStates();
        }

        private void OnValidate()
        {
            if (!Application.isPlaying || !runtimeInitialized)
                return;

            RefreshProfileData();
            SyncManagedState();
        }

        private void OnDestroy()
        {
            if (runtimeInitialized)
                DeactivateSystemsAndRestoreStates();

            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (!raptorEnabled)
                return;

            using (FrameTickMarker.Auto())
            {
                EnsureInitialized();
                if (!systemsActiveState)
                    ActivateManagedSystems();

                float unscaledNow = Time.unscaledTime;
                currentClockTime = unscaledNow;
                hasClockTime = true;

                bool needObserver = Adaptive.RegisteredEntityCount > 0 ||
                                    Zones.RegisteredZoneCount > 0 ||
                                    Zones.RegisteredWorkloadCount > 0 ||
                                    Cameras.RegisteredCameraCount > 0;
                if (needObserver)
                {
                    RaptorPerceptualObserver observer = ResolveObserver(unscaledNow);
                    if (Adaptive.RegisteredEntityCount > 0)
                        Adaptive.SetObserver(observer);
                    if (Zones.RegisteredZoneCount > 0 || Zones.RegisteredWorkloadCount > 0)
                        Zones.SetObserverPosition(observer.position, observer.hasObserver);
                    if (Cameras.RegisteredCameraCount > 0)
                    {
                        Cameras.SetProtectedPrimaryCamera(observerCamera != null ? observerCamera : cachedFallbackCamera);
                        Cameras.SetObserver(observer);
                    }
                }

                RaptorSchedulerStats stats = Scheduler.Tick(unscaledNow, Time.unscaledDeltaTime, in activeProfileData);
                RaptorAdaptiveStats adaptiveStats = Adaptive.LastStats;
                RaptorZoneStats zoneStats = Zones.LastStats;
                RaptorCameraStats cameraStats = Cameras.LastStats;
                Monitor.RecordFrame(Time.unscaledDeltaTime * 1000f, in stats, in adaptiveStats, in zoneStats, in cameraStats, in activeProfileData);
            }
        }

        /// <summary>
        /// Ensures internal core, Phase 2, and Phase 3 services are constructed regardless of Unity execution order.
        /// </summary>
        public void EnsureInitialized()
        {
            if (!profileInitialized)
                RefreshProfileData();

            if (!runtimeInitialized)
            {
                RaptorStopwatchTimeProvider timeProvider = new RaptorStopwatchTimeProvider();
                Scheduler = new RaptorBudgetManager(64, timeProvider);
                Monitor = new RaptorMonitor(timeProvider);
                StateRegistry = new RaptorStateRegistry();

                Zones = new RaptorZoneManager(Scheduler, timeProvider);
                managedSystems.Add(Zones);
                Zones.BindToScheduler(in activeProfileData);

                Adaptive = new RaptorAdaptiveManager(Scheduler, null, timeProvider);
                Adaptive.BindZoneManager(Zones);
                managedSystems.Add(Adaptive);
                Adaptive.BindToScheduler(in activeProfileData);

                Cameras = new RaptorCameraManager(Scheduler, timeProvider);
                Cameras.BindZoneManager(Zones);
                managedSystems.Add(Cameras);
                Cameras.BindToScheduler(in activeProfileData);

                runtimeInitialized = true;
            }
        }

        public void SetEnabled(bool shouldEnable)
        {
            if (raptorEnabled == shouldEnable)
                return;

            raptorEnabled = shouldEnable;
            EnsureInitialized();
            SyncManagedState();
            OnEnabledChanged?.Invoke(raptorEnabled);
        }

        public void ApplyProfile(RaptorProfile profile)
        {
            profileAsset = profile;
            RefreshProfileData();
            Zones?.UpdateProfile(in activeProfileData);
            Adaptive?.UpdateProfile(in activeProfileData);
            Cameras?.UpdateProfile(in activeProfileData);
        }

        public void ApplyPreset(RaptorProfilePreset preset)
        {
            fallbackPreset = preset;
            profileAsset = null;
            RefreshProfileData();
            Zones?.UpdateProfile(in activeProfileData);
            Adaptive?.UpdateProfile(in activeProfileData);
            Cameras?.UpdateProfile(in activeProfileData);
        }

        public void SetCustomProfileData(RaptorProfileData customData)
        {
            customData.preset = RaptorProfilePreset.Custom;
            customData.Validate();
            profileAsset = null;
            fallbackPreset = RaptorProfilePreset.Custom;
            activeProfileData = customData;
            profileInitialized = true;
            Zones?.UpdateProfile(in activeProfileData);
            Adaptive?.UpdateProfile(in activeProfileData);
            Cameras?.UpdateProfile(in activeProfileData);
        }

        public void SetObserver(Camera cam)
        {
            observerCamera = cam;
            hasManualObserverOverride = false;
        }

        public void SetObserver(Transform target, float fieldOfViewDegrees = -1f)
        {
            observerTransform = target;
            hasManualObserverOverride = false;
            observerTransformFov = fieldOfViewDegrees > 1f ? fieldOfViewDegrees : -1f;
        }

        public void SetManualObserver(RaptorPerceptualObserver observer)
        {
            manualObserverOverride = observer;
            hasManualObserverOverride = true;
            Adaptive?.SetObserver(observer);
            Zones?.SetObserverPosition(observer.position, observer.hasObserver);
            Cameras?.SetObserver(observer);
        }

        public void ClearManualObserver()
        {
            hasManualObserverOverride = false;
        }

        public RaptorWorkloadHandle RegisterWorkload(
            IRaptorWorkload workload,
            RaptorWorkloadPriority priority = RaptorWorkloadPriority.Normal,
            float intervalSeconds = 0f,
            float maxDeferralSeconds = 0f,
            bool startEnabled = true,
            bool runOnFirstDueTick = true)
        {
            EnsureInitialized();
            float referenceTime = hasClockTime
                ? currentClockTime
                : (Application.isPlaying ? Time.unscaledTime : 0f);

            return Scheduler.Register(
                workload,
                priority,
                intervalSeconds,
                maxDeferralSeconds,
                startEnabled,
                runOnFirstDueTick,
                referenceTime);
        }

        public bool UnregisterWorkload(RaptorWorkloadHandle handle)
        {
            if (!runtimeInitialized || Scheduler == null)
                return false;

            return Scheduler.Unregister(handle);
        }

        public RaptorAdaptiveHandle RegisterAdaptiveEntity(IRaptorAdaptiveEntity entity, bool registerAdaptiveWorkload = true)
        {
            EnsureInitialized();
            return Adaptive.RegisterEntity(entity, registerAdaptiveWorkload);
        }

        public bool UnregisterAdaptiveEntity(RaptorAdaptiveHandle handle)
        {
            if (!runtimeInitialized || Adaptive == null)
                return false;

            return Adaptive.UnregisterEntity(handle);
        }

        public bool UnregisterAdaptiveEntity(IRaptorAdaptiveEntity entity)
        {
            if (!runtimeInitialized || Adaptive == null)
                return false;

            return Adaptive.UnregisterEntity(entity);
        }

        public RaptorZoneHandle RegisterZone(IRaptorZone zone)
        {
            EnsureInitialized();
            return Zones.RegisterZone(zone);
        }

        public bool UnregisterZone(RaptorZoneHandle handle)
        {
            if (!runtimeInitialized || Zones == null)
                return false;

            return Zones.UnregisterZone(handle);
        }

        public bool UnregisterZone(IRaptorZone zone)
        {
            if (!runtimeInitialized || Zones == null)
                return false;

            return Zones.UnregisterZone(zone);
        }

        public RaptorZoneWorkloadHandle RegisterZoneWorkload(IRaptorZoneWorkload workload, IRaptorZone explicitZone = null)
        {
            EnsureInitialized();
            return Zones.RegisterZoneWorkload(workload, explicitZone);
        }

        public bool UnregisterZoneWorkload(RaptorZoneWorkloadHandle handle)
        {
            if (!runtimeInitialized || Zones == null)
                return false;

            return Zones.UnregisterZoneWorkload(handle);
        }

        public bool UnregisterZoneWorkload(IRaptorZoneWorkload workload)
        {
            if (!runtimeInitialized || Zones == null)
                return false;

            return Zones.UnregisterZoneWorkload(workload);
        }

        public RaptorCameraHandle RegisterCameraWorkload(IRaptorCameraWorkload cameraWorkload)
        {
            EnsureInitialized();
            return Cameras.RegisterCamera(cameraWorkload);
        }

        public bool UnregisterCameraWorkload(RaptorCameraHandle handle)
        {
            if (!runtimeInitialized || Cameras == null)
                return false;

            return Cameras.UnregisterCamera(handle);
        }

        public bool UnregisterCameraWorkload(IRaptorCameraWorkload cameraWorkload)
        {
            if (!runtimeInitialized || Cameras == null)
                return false;

            return Cameras.UnregisterCamera(cameraWorkload);
        }

        public void RegisterSystem(IRaptorManagedSystem system)
        {
            if (system == null)
                return;

            EnsureInitialized();
            if (managedSystems.Contains(system))
                return;

            managedSystems.Add(system);
            if (systemsActiveState && IsEnabled)
                system.OnRaptorEnabled();
        }

        public void UnregisterSystem(IRaptorManagedSystem system)
        {
            if (system == null)
                return;

            if (managedSystems.Remove(system) && systemsActiveState)
                system.OnRaptorDisabled();
        }

        public RaptorDiagnosticsSnapshot GetDiagnosticsSnapshot()
        {
            EnsureInitialized();
            RaptorSchedulerStats stats = Scheduler.LastStats;
            RaptorAdaptiveStats adaptiveStats = Adaptive.LastStats;
            RaptorZoneStats zoneStats = Zones.LastStats;
            RaptorCameraStats cameraStats = Cameras.LastStats;
            return Monitor.CreateSnapshot(
                IsEnabled,
                in activeProfileData,
                in stats,
                in adaptiveStats,
                true,
                in zoneStats,
                true,
                in cameraStats,
                true,
                StateRegistry.ManagedCount);
        }

        /// <summary>
        /// Steps one tick manually using explicit time values (useful for headless/EditMode tests).
        /// </summary>
        public void StepManual(float unscaledTime, float deltaTime)
        {
            EnsureInitialized();
            currentClockTime = unscaledTime;
            hasClockTime = true;

            if (!raptorEnabled)
                return;

            if (!systemsActiveState)
                ActivateManagedSystems();

            bool needObserver = Adaptive.RegisteredEntityCount > 0 ||
                                Zones.RegisteredZoneCount > 0 ||
                                Zones.RegisteredWorkloadCount > 0 ||
                                Cameras.RegisteredCameraCount > 0;
            if (needObserver)
            {
                RaptorPerceptualObserver observer = ResolveObserver(unscaledTime);
                if (Adaptive.RegisteredEntityCount > 0)
                    Adaptive.SetObserver(observer);
                if (Zones.RegisteredZoneCount > 0 || Zones.RegisteredWorkloadCount > 0)
                    Zones.SetObserverPosition(observer.position, observer.hasObserver);
                if (Cameras.RegisteredCameraCount > 0)
                {
                    Cameras.SetProtectedPrimaryCamera(observerCamera != null ? observerCamera : cachedFallbackCamera);
                    Cameras.SetObserver(observer);
                }
            }

            RaptorSchedulerStats stats = Scheduler.Tick(unscaledTime, deltaTime, in activeProfileData);
            RaptorAdaptiveStats adaptiveStats = Adaptive.LastStats;
            RaptorZoneStats zoneStats = Zones.LastStats;
            RaptorCameraStats cameraStats = Cameras.LastStats;
            Monitor.RecordFrame(deltaTime * 1000f, in stats, in adaptiveStats, in zoneStats, in cameraStats, in activeProfileData);
        }

        private RaptorPerceptualObserver ResolveObserver(float unscaledNow)
        {
            if (hasManualObserverOverride)
                return manualObserverOverride;

            if (observerCamera != null)
            {
                Transform t = observerCamera.transform;
                return new RaptorPerceptualObserver
                {
                    position = t.position,
                    forward = t.forward,
                    fieldOfViewDegrees = observerCamera.fieldOfView,
                    hasObserver = true
                };
            }

            if (observerTransform != null)
            {
                return new RaptorPerceptualObserver
                {
                    position = observerTransform.position,
                    forward = observerTransform.forward,
                    fieldOfViewDegrees = observerTransformFov > 1f
                        ? observerTransformFov
                        : activeProfileData.perceptualScoring.fallbackFovDegrees,
                    hasObserver = true
                };
            }

            // Lazy fallback camera lookup throttled to at most 1 Hz when no observer is explicitly set.
            if (cachedFallbackCamera == null || !cachedFallbackCamera.isActiveAndEnabled)
            {
                if (unscaledNow >= nextMainCameraLookupTime)
                {
                    nextMainCameraLookupTime = unscaledNow + 1.0f;
                    cachedFallbackCamera = Camera.main;
                }
            }

            if (cachedFallbackCamera != null)
            {
                Transform t = cachedFallbackCamera.transform;
                return new RaptorPerceptualObserver
                {
                    position = t.position,
                    forward = t.forward,
                    fieldOfViewDegrees = cachedFallbackCamera.fieldOfView,
                    hasObserver = true
                };
            }

            return default;
        }

        private void RefreshProfileData()
        {
            activeProfileData = profileAsset != null
                ? profileAsset.Settings
                : RaptorProfileData.CreatePreset(fallbackPreset);
            activeProfileData.Validate();
            profileInitialized = true;
        }

        private void SyncManagedState()
        {
            if (raptorEnabled && isActiveAndEnabled)
                ActivateManagedSystems();
            else
                DeactivateSystemsAndRestoreStates();
        }

        private void ActivateManagedSystems()
        {
            if (systemsActiveState)
                return;

            systemsActiveState = true;
            for (int i = 0; i < managedSystems.Count; i++)
            {
                IRaptorManagedSystem sys = managedSystems[i];
                if (sys is UnityEngine.Object unityObj && unityObj == null)
                    continue;

                sys?.OnRaptorEnabled();
            }
        }

        private void DeactivateSystemsAndRestoreStates()
        {
            if (systemsActiveState)
            {
                systemsActiveState = false;
                for (int i = managedSystems.Count - 1; i >= 0; i--)
                {
                    IRaptorManagedSystem sys = managedSystems[i];
                    if (sys is UnityEngine.Object unityObj && unityObj == null)
                    {
                        managedSystems.RemoveAt(i);
                        continue;
                    }

                    sys?.OnRaptorDisabled();
                }
            }

            StateRegistry?.RestoreAll();
        }
    }
}
