using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RAPTOR.Tests
{
    public sealed class RaptorPhase5Tests
    {
        private readonly List<Object> cleanupObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = cleanupObjects.Count - 1; i >= 0; i--)
            {
                if (cleanupObjects[i] != null)
                    Object.DestroyImmediate(cleanupObjects[i]);
            }
            cleanupObjects.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            cleanupObjects.Add(obj);
            return obj;
        }

        private RaptorRuntime CreateRuntime(RaptorProfileData profile, bool enabled = true)
        {
            GameObject go = Track(new GameObject("RAPTOR_Phase5Runtime"));
            RaptorRuntime runtime = go.AddComponent<RaptorRuntime>();
            runtime.SetCustomProfileData(profile);
            runtime.SetEnabled(enabled);
            if (enabled)
                runtime.StepManual(0f, 0.01f);
            return runtime;
        }

        private static void Step(RaptorRuntime runtime, ref float simTime, float dt)
        {
            simTime += dt;
            runtime.StepManual(simTime, dt);
        }

        private sealed class FakeTimeProvider : IRaptorTimeProvider
        {
            private long nowTicks;
            public bool IsHighResolution => true;
            public long GetTimestamp() => nowTicks;
            public double TicksToMilliseconds(long deltaTicks) => deltaTicks <= 0L ? 0.0 : deltaTicks / 10000.0;
        }

        private sealed class StressWorkload : IRaptorWorkload
        {
            public string WorkloadName { get; }
            public int RunCount { get; private set; }
            public Action<StressWorkload> OnExecute;

            public StressWorkload(string name)
            {
                WorkloadName = name;
            }

            public void ExecuteWorkload(float elapsedSinceLastRun)
            {
                RunCount++;
                OnExecute?.Invoke(this);
            }
        }

        private sealed class DestroyableWorkloadBehaviour : MonoBehaviour, IRaptorWorkload
        {
            public string WorkloadName => name;
            public int RunCount { get; private set; }

            public void ExecuteWorkload(float elapsedSinceLastRun)
            {
                RunCount++;
            }
        }

        private sealed class StressZone : IRaptorZone
        {
            public string ZoneName { get; }
            public bool IsZoneValid { get; set; } = true;
            public Vector3 ZoneCenter { get; set; }
            public Bounds ZoneBounds { get; set; }
            public bool ContainsPlayer { get; set; }
            public float ImportanceWeight { get; set; } = 0.5f;
            public bool ForceFullZone { get; set; }
            public readonly List<IRaptorZone> Connected = new List<IRaptorZone>();
            public int StateChangedCount { get; private set; }
            public RaptorZoneRelevanceState LastState { get; private set; } = RaptorZoneRelevanceState.Distant;
            public RaptorSimulationTier LastTier { get; private set; } = RaptorSimulationTier.Full;

            public StressZone(string name, Vector3 center, Vector3 size)
            {
                ZoneName = name;
                ZoneCenter = center;
                ZoneBounds = new Bounds(center, size);
            }

            public bool CheckContainsPosition(Vector3 worldPosition)
            {
                return ZoneBounds.size.sqrMagnitude > 0.0001f && ZoneBounds.Contains(worldPosition);
            }

            public int ConnectedZoneCount => Connected.Count;
            public IRaptorZone GetConnectedZone(int index) => index >= 0 && index < Connected.Count ? Connected[index] : null;

            public void OnZoneStateChanged(RaptorZoneRelevanceState prev, RaptorZoneRelevanceState next, RaptorSimulationTier tier, float score)
            {
                LastState = next;
                LastTier = tier;
                StateChangedCount++;
            }
        }

        private sealed class StressAdaptiveEntity : IRaptorAdaptiveEntity, IRaptorZoneMember
        {
            public string EntityName { get; }
            public bool IsEntityValid { get; set; } = true;
            public Vector3 WorldPosition { get; set; }
            public Vector3 VisibilityTargetPosition => WorldPosition + Vector3.up;
            public Transform VisibilityRootTransform => null;
            public bool SupportsVisibilityCheck => false;
            public float GameplayRelevance { get; set; } = 0.2f;
            public bool IsInActiveInteraction { get; set; }
            public bool IsInActiveEncounter { get; set; }
            public bool ForceFullSimulation { get; set; }
            public IRaptorWorkload AdaptiveWorkload => null;
            public RaptorWorkloadPriority BasePriority => RaptorWorkloadPriority.Normal;
            public IRaptorZone AssignedZone { get; set; }

            public RaptorSimulationTier LastTier { get; private set; } = RaptorSimulationTier.Full;
            public int TierChangedCount { get; private set; }

            public StressAdaptiveEntity(string name, Vector3 pos, IRaptorZone zone)
            {
                EntityName = name;
                WorldPosition = pos;
                AssignedZone = zone;
            }

            public void OnSimulationTierChanged(RaptorSimulationTier previousTier, RaptorSimulationTier newTier, float relevanceScore)
            {
                LastTier = newTier;
                TierChangedCount++;
            }
        }

        private sealed class StressCameraWorkload : IRaptorCameraWorkload
        {
            public string CameraWorkloadName { get; }
            public bool IsCameraWorkloadValid { get; set; } = true;
            public Camera TargetCamera { get; set; }
            public RaptorCameraWorkloadKind WorkloadKind { get; set; } = RaptorCameraWorkloadKind.SecondaryRenderTexture;
            public Vector3 WorldPosition { get; set; }
            public float GameplayRelevance { get; set; } = 0.2f;
            public bool IsVisibleToObserver { get; set; } = true;
            public bool HasDynamicActivity { get; set; } = true;
            public IRaptorZone AssignedZone { get; set; }
            public bool ForceFullExecution { get; set; }
            public RaptorWorkloadPriority BasePriority { get; set; } = RaptorWorkloadPriority.Normal;

            public RaptorSimulationTier LastAppliedTier = RaptorSimulationTier.Full;
            public float LastResolutionScale = 1f;
            public int ExecuteRenderCount;
            public int RestoreCount;

            public StressCameraWorkload(string name, Vector3 pos)
            {
                CameraWorkloadName = name;
                WorldPosition = pos;
            }

            public void ApplyCameraSchedule(
                RaptorSimulationTier tier,
                RaptorCameraRenderAction renderAction,
                float targetIntervalSeconds,
                float resolutionScale,
                float relevanceScore)
            {
                LastAppliedTier = tier;
                LastResolutionScale = resolutionScale;
            }

            public bool ExecuteScheduledRender(float elapsedSinceLastRender)
            {
                ExecuteRenderCount++;
                return true;
            }

            public void RestoreCameraState()
            {
                LastAppliedTier = RaptorSimulationTier.Full;
                LastResolutionScale = 1f;
                RestoreCount++;
            }
        }

        private static RaptorProfileData CreateStressProfile()
        {
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.maxWorkloadsPerFrame = 16;
            profile.softExecutionBudgetMs = 0f;
            profile.enforceMaxDeferralDeadlines = true;
            profile.bypassBudgetForCriticalWorkloads = true;

            profile.zoneSimulation.evaluationIntervalSeconds = 0.05f;
            profile.zoneSimulation.nearbyZoneDistance = 10f;
            profile.zoneSimulation.maxRelevantZoneDistance = 28f;
            profile.zoneSimulation.zoneDowngradeCooldownSeconds = 0.25f;

            profile.perceptualScoring.nearFullDistance = 4f;
            profile.perceptualScoring.maxRelevantDistance = 28f;

            profile.adaptiveSimulation.evaluationIntervalSeconds = 0.05f;
            profile.adaptiveSimulation.downgradeCooldownSeconds = 0.25f;
            profile.adaptiveSimulation.upgradeCooldownSeconds = 0.05f;

            profile.cameraOptimization.evaluationIntervalSeconds = 0.05f;
            profile.cameraOptimization.reducedIntervalSeconds = 0.10f;
            profile.cameraOptimization.lightweightIntervalSeconds = 0.25f;
            profile.cameraOptimization.dormantIntervalSeconds = 0.80f;
            profile.cameraOptimization.downgradeCooldownSeconds = 0.20f;
            profile.cameraOptimization.upgradeCooldownSeconds = 0f;
            return profile;
        }

        [Test]
        public void SchedulerStress_HundredsOfWorkloads_ThousandsOfTicks_DynamicMutationsAndInvalidInputs()
        {
            RaptorBudgetManager scheduler = new RaptorBudgetManager(64, new FakeTimeProvider());
            RaptorProfileData profile = CreateStressProfile();

            var workloads = new List<StressWorkload>(320);
            var handles = new List<RaptorWorkloadHandle>(320);
            var dynamicExtras = new List<RaptorWorkloadHandle>();

            for (int i = 0; i < 320; i++)
            {
                RaptorWorkloadPriority priority = (RaptorWorkloadPriority)(i % 5);
                float interval = i % 10 == 0 ? float.NaN : (i % 7 == 0 ? -0.5f : 0.02f * (1 + (i % 4)));
                float maxDeferral = priority == RaptorWorkloadPriority.Critical ? 0f : 0.25f;

                var wl = new StressWorkload("StressWL_" + i);
                int capturedIndex = i;
                wl.OnExecute = _ =>
                {
                    if (capturedIndex % 40 == 0 && dynamicExtras.Count < 16)
                    {
                        var extra = new StressWorkload("DynamicExtra_" + dynamicExtras.Count);
                        dynamicExtras.Add(scheduler.Register(extra, RaptorWorkloadPriority.Low, 0.05f, 0.2f));
                    }
                    else if (capturedIndex % 41 == 0 && dynamicExtras.Count > 4)
                    {
                        int last = dynamicExtras.Count - 1;
                        scheduler.Unregister(dynamicExtras[last]);
                        dynamicExtras.RemoveAt(last);
                    }
                };

                RaptorWorkloadHandle handle = scheduler.Register(wl, priority, interval, maxDeferral);
                Assert.IsTrue(scheduler.IsHandleValid(handle));
                workloads.Add(wl);
                handles.Add(handle);
            }

            Assert.AreEqual(320, scheduler.RegisteredCount);

            for (int tick = 0; tick < 2200; tick++)
            {
                if (tick == 500)
                {
                    for (int i = 0; i < 50; i++)
                        scheduler.SetPriority(handles[i], RaptorWorkloadPriority.High);
                }
                else if (tick == 1000)
                {
                    for (int i = 50; i < 100; i++)
                        scheduler.SetEnabled(handles[i], false);
                }
                else if (tick == 1500)
                {
                    for (int i = 50; i < 100; i++)
                        scheduler.SetEnabled(handles[i], true);
                }

                scheduler.Tick(tick * 0.016f, 0.016f, in profile);
            }

            // Every active non-critical workload with maxDeferral=0.25s over 35.2s of simulated time must execute many times (no starvation).
            for (int i = 0; i < 320; i++)
                Assert.Greater(workloads[i].RunCount, 10, $"Workload {i} was starved under budget pressure.");

            for (int i = 0; i < handles.Count; i++)
                scheduler.Unregister(handles[i]);
            for (int i = 0; i < dynamicExtras.Count; i++)
                scheduler.Unregister(dynamicExtras[i]);

            Assert.AreEqual(0, scheduler.RegisteredCount);
        }

        [Test]
        public void SchedulerLifecycle_DestroyedUnityObjectWorkload_IsAutoPrunedDuringTick()
        {
            RaptorProfileData profile = CreateStressProfile();
            RaptorRuntime runtime = CreateRuntime(profile, enabled: true);
            float simTime = 0f;

            GameObject go = Track(new GameObject("DestroyableWorkloadGO"));
            DestroyableWorkloadBehaviour behaviour = go.AddComponent<DestroyableWorkloadBehaviour>();

            int baseRegisteredCount = runtime.Scheduler.RegisteredCount;
            RaptorWorkloadHandle handle = runtime.RegisterWorkload(behaviour, RaptorWorkloadPriority.Normal, 0.01f);
            Assert.IsTrue(runtime.Scheduler.IsHandleValid(handle));
            Assert.AreEqual(baseRegisteredCount + 1, runtime.Scheduler.RegisteredCount);

            Step(runtime, ref simTime, 0.02f);
            Assert.AreEqual(1, behaviour.RunCount);

            // Destroy without explicit Unregister: scheduler must not crash or keep orphaned slot.
            Object.DestroyImmediate(go);
            Step(runtime, ref simTime, 0.02f);
            Step(runtime, ref simTime, 0.02f);

            Assert.AreEqual(baseRegisteredCount, runtime.Scheduler.RegisteredCount);
            Assert.IsFalse(runtime.Scheduler.IsHandleValid(handle));
        }

        [Test]
        public void SchedulerKillSwitch_HaltsDispatches_AndRestoresCleanly()
        {
            RaptorProfileData profile = CreateStressProfile();
            RaptorRuntime runtime = CreateRuntime(profile, enabled: true);
            float simTime = 0f;

            var workloads = new List<StressWorkload>(40);
            for (int i = 0; i < 40; i++)
            {
                var wl = new StressWorkload("KillSwitchWL_" + i);
                workloads.Add(wl);
                runtime.RegisterWorkload(wl, RaptorWorkloadPriority.Normal, 0.01f);
            }

            for (int i = 0; i < 10; i++)
                Step(runtime, ref simTime, 0.02f);

            int countBeforeDisable = workloads[0].RunCount;
            Assert.Greater(countBeforeDisable, 0);

            runtime.SetEnabled(false);
            for (int i = 0; i < 20; i++)
                Step(runtime, ref simTime, 0.02f);

            Assert.AreEqual(countBeforeDisable, workloads[0].RunCount, "No workload ticks may run while kill switch is active.");

            runtime.SetEnabled(true);
            for (int i = 0; i < 10; i++)
                Step(runtime, ref simTime, 0.02f);

            Assert.Greater(workloads[0].RunCount, countBeforeDisable, "Workloads must resume cleanly after re-enabling RAPTOR.");
        }

        [Test]
        public void ZoneAndAdaptiveStress_ManyZones_RapidBoundaryOscillation_DestroyedZone_AndForceFull()
        {
            RaptorProfileData profile = CreateStressProfile();
            RaptorRuntime runtime = CreateRuntime(profile, enabled: true);
            float simTime = 0f;

            var zones = new List<StressZone>(36);
            for (int i = 0; i < 36; i++)
            {
                var zone = new StressZone($"Zone_{i}", new Vector3(i * 6f, 0f, 0f), new Vector3(6f, 4f, 6f));
                zones.Add(zone);
                if (i > 0)
                {
                    zones[i - 1].Connected.Add(zone);
                    zone.Connected.Add(zones[i - 1]);
                }
            }

            for (int i = 0; i < zones.Count; i++)
                runtime.RegisterZone(zones[i]);

            var entity = new StressAdaptiveEntity("OscillatingEntity", new Vector3(3f, 0f, 0f), zones[0]);
            runtime.RegisterAdaptiveEntity(entity);

            // Rapidly oscillate across the boundary between Zone_0 (center x=0, max x=3) and Zone_1 (center x=6, min x=3).
            for (int frame = 0; frame < 180; frame++)
            {
                float x = (frame % 2 == 0) ? 2.95f : 3.05f;
                runtime.SetManualObserver(new RaptorPerceptualObserver
                {
                    hasObserver = true,
                    position = new Vector3(x, 1.6f, 0f),
                    forward = Vector3.forward,
                    fieldOfViewDegrees = 60f
                });
                Step(runtime, ref simTime, 0.016f);
            }

            RaptorDiagnosticsSnapshot snap = runtime.GetDiagnosticsSnapshot();
            // Cooldown/hysteresis must prevent per-frame tier oscillation (180 frames -> far fewer than 30 tier transitions).
            Assert.Less(entity.TierChangedCount, 30, "Tier transitions should be damped by cooldown/hysteresis during rapid boundary crossing.");
            Assert.AreEqual(36, snap.RegisteredZones);

            // Destroy / invalidate Zone_0 and move entity to Zone_10 while testing multiple ForceFull sources.
            zones[0].IsZoneValid = false;
            entity.AssignedZone = zones[10];
            entity.WorldPosition = new Vector3(60f, 0f, 0f); // far from observer at x~3
            zones[10].ForceFullZone = true;
            entity.ForceFullSimulation = true;

            for (int i = 0; i < 10; i++)
                Step(runtime, ref simTime, 0.05f);

            Assert.AreEqual(RaptorSimulationTier.Full, entity.LastTier);

            // Releasing one ForceFull source while the other remains must preserve Full.
            zones[10].ForceFullZone = false;
            for (int i = 0; i < 10; i++)
                Step(runtime, ref simTime, 0.05f);

            Assert.AreEqual(RaptorSimulationTier.Full, entity.LastTier);
            Assert.AreEqual(35, runtime.GetDiagnosticsSnapshot().RegisteredZones);
        }

        [Test]
        public void CameraStress_TwentySecondaryCameras_PrimaryProtected_AndKillSwitchRestoresAll()
        {
            RaptorProfileData profile = CreateStressProfile();
            RaptorRuntime runtime = CreateRuntime(profile, enabled: true);
            float simTime = 0f;

            GameObject mainCamGo = Track(new GameObject("MainCamera"));
            mainCamGo.tag = "MainCamera";
            Camera mainCam = mainCamGo.AddComponent<Camera>();

            var primaryCandidate = new StressCameraWorkload("PrimaryCamProtectTest", new Vector3(0f, 0f, 60f))
            {
                TargetCamera = mainCam,
                WorkloadKind = RaptorCameraWorkloadKind.Mirror,
                IsVisibleToObserver = false,
                GameplayRelevance = 0f
            };
            RaptorCameraHandle protectedHandle = runtime.RegisterCameraWorkload(primaryCandidate);
            Assert.IsTrue(protectedHandle.IsValid);

            var cameras = new List<StressCameraWorkload>(20);
            for (int i = 0; i < 20; i++)
            {
                var cam = new StressCameraWorkload($"SecondaryCam_{i}", new Vector3(i * 4f, 0f, 0f))
                {
                    GameplayRelevance = 0.25f,
                    IsVisibleToObserver = i < 10
                };
                cameras.Add(cam);
                RaptorCameraHandle h = runtime.RegisterCameraWorkload(cam);
                Assert.IsTrue(h.IsValid);
            }

            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                hasObserver = true,
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 60f
            });

            for (int frame = 0; frame < 300; frame++)
                Step(runtime, ref simTime, 0.02f);

            // Far secondary cameras should have downgraded and throttled, while primary MainCamera stays Full.
            Assert.AreEqual(RaptorSimulationTier.Full, primaryCandidate.LastAppliedTier, "Primary MainCamera must remain ForceFull.");
            Assert.AreEqual(1f, primaryCandidate.LastResolutionScale);
            Assert.AreNotEqual(RaptorSimulationTier.Full, cameras[19].LastAppliedTier);

            // Kill switch must restore every registered camera workload.
            runtime.SetEnabled(false);
            for (int i = 0; i < cameras.Count; i++)
            {
                Assert.GreaterOrEqual(cameras[i].RestoreCount, 1);
                Assert.AreEqual(RaptorSimulationTier.Full, cameras[i].LastAppliedTier);
                Assert.AreEqual(1f, cameras[i].LastResolutionScale);
            }
        }

        [Test]
        public void ValidationBenchmark_PreservesInitialDisabledState_AndReportsEnvironmentSkippedAndTransitions()
        {
            RaptorProfileData profile = CreateStressProfile();
            RaptorRuntime runtime = CreateRuntime(profile, enabled: false);
            float simTime = 0f;
            Assert.IsFalse(runtime.IsEnabled);

            var wl = new StressWorkload("BenchmarkWL");
            runtime.RegisterWorkload(wl, RaptorWorkloadPriority.Normal, 0.01f);

            var zone = new StressZone("BenchmarkZone", Vector3.zero, new Vector3(10f, 4f, 10f));
            runtime.RegisterZone(zone);

            var cam = new StressCameraWorkload("BenchmarkCam", new Vector3(0f, 0f, 40f))
            {
                IsVisibleToObserver = false,
                GameplayRelevance = 0.05f
            };
            runtime.RegisterCameraWorkload(cam);

            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                hasObserver = true,
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 60f
            });

            var session = new RaptorBenchmarkSession();
            session.BeginComparison(runtime, sampleFramesPerPhase: 20, warmupOrSettleFrames: 2);
            Assert.IsTrue(runtime.IsEnabled, "Benchmark must temporarily enable RAPTOR for ON phase.");

            bool completed = false;
            for (int i = 0; i < 60 && !completed; i++)
            {
                if (runtime.IsEnabled)
                    Step(runtime, ref simTime, 0.02f);
                completed = session.RecordFrame(0.02f);
            }

            Assert.IsTrue(completed);
            Assert.IsFalse(runtime.IsEnabled, "Benchmark must restore initial disabled state upon completion.");

            RaptorComparisonReport report = session.LastReport;
            Assert.IsTrue(report.IsComplete);
            Assert.AreEqual(Application.isEditor, report.OnPhase.IsEditor);
            Assert.AreEqual(Debug.isDebugBuild, report.OnPhase.IsDevelopmentBuild);
            Assert.Greater(report.OnPhase.TotalWorkloadExecutions, 0L);

            string formatted = RaptorBenchmarkSession.FormatReport(in report);
            StringAssert.Contains(Application.isEditor ? "Unity Editor" : "Build", formatted);
            StringAssert.Contains("deferred", formatted);
            StringAssert.Contains("skipped", formatted);
            StringAssert.Contains("Transitions(T/Z/C)", formatted);

            // Also verify CancelAndRestore preserves initial disabled state.
            session.BeginComparison(runtime, sampleFramesPerPhase: 20, warmupOrSettleFrames: 2);
            Assert.IsTrue(runtime.IsEnabled);
            session.CancelAndRestore();
            Assert.IsFalse(runtime.IsEnabled);
        }
    }
}
