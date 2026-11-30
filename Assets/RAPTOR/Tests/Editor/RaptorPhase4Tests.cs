using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace RAPTOR.Tests
{
    public sealed class RaptorPhase4Tests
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

        private sealed class FakeTimeProvider : IRaptorTimeProvider
        {
            private long nowTicks;
            public bool IsHighResolution => true;
            public long GetTimestamp() => nowTicks;
            public double TicksToMilliseconds(long deltaTicks) => deltaTicks <= 0L ? 0.0 : deltaTicks / 10000.0;
        }

        private sealed class StubZone : IRaptorZone
        {
            public string ZoneName { get; }
            public bool IsZoneValid { get; set; } = true;
            public Vector3 ZoneCenter { get; set; }
            public Bounds ZoneBounds { get; set; }
            public bool ContainsPlayer { get; set; }
            public float ImportanceWeight { get; set; } = 0.5f;
            public bool ForceFullZone { get; set; }
            public readonly List<IRaptorZone> Connected = new List<IRaptorZone>();

            public StubZone(string name, Vector3 center, Vector3 size)
            {
                ZoneName = name;
                ZoneCenter = center;
                ZoneBounds = new Bounds(center, size);
            }

            public bool CheckContainsPosition(Vector3 worldPosition) => ZoneBounds.Contains(worldPosition);
            public int ConnectedZoneCount => Connected.Count;
            public IRaptorZone GetConnectedZone(int index) => index >= 0 && index < Connected.Count ? Connected[index] : null;
            public void OnZoneStateChanged(RaptorZoneRelevanceState prev, RaptorZoneRelevanceState next, RaptorSimulationTier tier, float score) { }
        }

        private sealed class StubCameraWorkload : IRaptorCameraWorkload
        {
            public string CameraWorkloadName { get; }
            public bool IsCameraWorkloadValid { get; set; } = true;
            public Camera TargetCamera { get; set; }
            public RaptorCameraWorkloadKind WorkloadKind { get; set; } = RaptorCameraWorkloadKind.SecondaryRenderTexture;
            public Vector3 WorldPosition { get; set; }
            public float GameplayRelevance { get; set; } = 0.25f;
            public bool IsVisibleToObserver { get; set; } = true;
            public bool HasDynamicActivity { get; set; } = true;
            public IRaptorZone AssignedZone { get; set; }
            public bool ForceFullExecution { get; set; }
            public RaptorWorkloadPriority BasePriority { get; set; } = RaptorWorkloadPriority.Normal;

            public RaptorSimulationTier LastAppliedTier = RaptorSimulationTier.Full;
            public RaptorCameraRenderAction LastRenderAction = RaptorCameraRenderAction.FullContinuous;
            public float LastIntervalSeconds;
            public float LastResolutionScale = 1f;
            public int ApplyCount;
            public int ExecuteRenderCount;
            public int RestoreCount;
            public bool SkipRenderExecution;

            public StubCameraWorkload(string name, Vector3 pos)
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
                LastRenderAction = renderAction;
                LastIntervalSeconds = targetIntervalSeconds;
                LastResolutionScale = resolutionScale;
                ApplyCount++;
            }

            public bool ExecuteScheduledRender(float elapsedSinceLastRender)
            {
                if (SkipRenderExecution)
                    return false;

                ExecuteRenderCount++;
                return true;
            }

            public void RestoreCameraState()
            {
                LastAppliedTier = RaptorSimulationTier.Full;
                LastRenderAction = RaptorCameraRenderAction.FullContinuous;
                LastResolutionScale = 1f;
                RestoreCount++;
            }
        }

        private static RaptorProfileData CreateTestProfile()
        {
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.zoneSimulation.evaluationIntervalSeconds = 0.05f;
            profile.zoneSimulation.nearbyZoneDistance = 10f;
            profile.zoneSimulation.maxRelevantZoneDistance = 25f;
            profile.cameraOptimization.evaluationIntervalSeconds = 0.05f;
            profile.cameraOptimization.reducedIntervalSeconds = 0.10f;
            profile.cameraOptimization.lightweightIntervalSeconds = 0.30f;
            profile.cameraOptimization.dormantIntervalSeconds = 1.00f;
            profile.cameraOptimization.downgradeCooldownSeconds = 0.20f;
            profile.cameraOptimization.upgradeCooldownSeconds = 0f;
            profile.cameraOptimization.allowDormantSuspension = true;
            profile.cameraOptimization.updateOnMovementOnlyInLightweight = true;
            profile.perceptualScoring.nearFullDistance = 5f;
            profile.perceptualScoring.maxRelevantDistance = 30f;
            return profile;
        }

        [Test]
        public void CameraManager_SelectsTiersWithDistanceAndHysteresis_AndUpdatesDiagnostics()
        {
            RaptorBudgetManager scheduler = new RaptorBudgetManager(32, new FakeTimeProvider());
            RaptorCameraManager camMgr = new RaptorCameraManager(scheduler, new FakeTimeProvider());
            RaptorProfileData profile = CreateTestProfile();
            camMgr.BindToScheduler(in profile);

            StubCameraWorkload closeCam = new StubCameraWorkload("CloseCam", new Vector3(0f, 0f, 3f))
            {
                GameplayRelevance = 0.8f,
                IsVisibleToObserver = true
            };
            StubCameraWorkload midCam = new StubCameraWorkload("MidCam", new Vector3(0f, 0f, 14f))
            {
                GameplayRelevance = 0.3f,
                IsVisibleToObserver = true
            };
            StubCameraWorkload farCam = new StubCameraWorkload("FarCam", new Vector3(0f, 0f, 50f))
            {
                GameplayRelevance = 0.05f,
                IsVisibleToObserver = false
            };

            RaptorCameraHandle hClose = camMgr.RegisterCamera(closeCam);
            RaptorCameraHandle hMid = camMgr.RegisterCamera(midCam);
            RaptorCameraHandle hFar = camMgr.RegisterCamera(farCam);

            RaptorPerceptualObserver obs = new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            };

            camMgr.EvaluateStep(1.0f, in obs, in profile);

            Assert.That(closeCam.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(closeCam.LastRenderAction, Is.EqualTo(RaptorCameraRenderAction.FullContinuous));

            Assert.That(midCam.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Reduced));
            Assert.That(midCam.LastRenderAction, Is.EqualTo(RaptorCameraRenderAction.ThrottledManualRender));
            Assert.That(midCam.LastResolutionScale, Is.LessThan(1.0f));

            Assert.That(farCam.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Dormant));
            Assert.That(farCam.LastRenderAction, Is.EqualTo(RaptorCameraRenderAction.Suspended));

            // Moving close cam far away must wait out downgrade cooldown before dropping
            closeCam.WorldPosition = new Vector3(0f, 0f, 60f);
            closeCam.IsVisibleToObserver = false;
            closeCam.GameplayRelevance = 0f;
            camMgr.EvaluateStep(1.05f, in obs, in profile);
            Assert.That(closeCam.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full), "Cooldown should block immediate downgrade jitter.");

            camMgr.EvaluateStep(1.40f, in obs, in profile);
            Assert.That(closeCam.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Dormant));

            RaptorCameraDiagnostics[] buffer = new RaptorCameraDiagnostics[4];
            int count = camMgr.GetCameraDiagnosticsBatch(buffer);
            Assert.That(count, Is.EqualTo(3));
            Assert.That(camMgr.TryGetCameraDiagnostics(hFar, out RaptorCameraDiagnostics diag), Is.True);
            Assert.That(diag.SkippedUpdates, Is.GreaterThanOrEqualTo(1));
            Assert.That(camMgr.LastStats.RegisteredCameras, Is.EqualTo(3));
            Assert.That(camMgr.LastStats.TotalCameraTransitions, Is.GreaterThanOrEqualTo(3));
        }

        [Test]
        public void CameraManager_SchedulerDrivesThrottledCadence_AndRespectsMovementDemandInLightweight()
        {
            RaptorBudgetManager scheduler = new RaptorBudgetManager(32, new FakeTimeProvider());
            RaptorCameraManager camMgr = new RaptorCameraManager(scheduler, new FakeTimeProvider());
            RaptorProfileData profile = CreateTestProfile();
            camMgr.BindToScheduler(in profile);

            StubCameraWorkload cam = new StubCameraWorkload("SecFeed", new Vector3(0f, 0f, 21f))
            {
                GameplayRelevance = 0.40f,
                IsVisibleToObserver = false,
                HasDynamicActivity = false
            };

            camMgr.SetObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });
            camMgr.RegisterCamera(cam);

            // Advance scheduler ticks with no dynamic activity in Lightweight tier -> should skip
            for (int i = 0; i < 8; i++)
                scheduler.Tick(i * 0.15f, 0.016f, in profile);

            Assert.That(cam.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Lightweight));
            Assert.That(cam.ExecuteRenderCount, Is.EqualTo(0));
            Assert.That(camMgr.LastStats.SkippedUpdatesTotal, Is.GreaterThan(0));

            // Now mark camera subject active -> scheduled renders begin!
            cam.HasDynamicActivity = true;
            for (int i = 8; i < 18; i++)
                scheduler.Tick(i * 0.15f, 0.016f, in profile);

            Assert.That(cam.ExecuteRenderCount, Is.GreaterThan(0));
        }

        [Test]
        public void CameraManager_EnforcesForceFull_ZoneForceFull_AndPrimaryCameraSafety()
        {
            GameObject mainCamGo = Track(new GameObject("MainCamera"));
            mainCamGo.tag = "MainCamera";
            Camera mainCam = mainCamGo.AddComponent<Camera>();

            RaptorBudgetManager scheduler = new RaptorBudgetManager(32, new FakeTimeProvider());
            RaptorZoneManager zoneMgr = new RaptorZoneManager(scheduler, new FakeTimeProvider());
            RaptorCameraManager camMgr = new RaptorCameraManager(scheduler, new FakeTimeProvider());
            camMgr.BindZoneManager(zoneMgr);
            camMgr.SetProtectedPrimaryCamera(mainCam);

            RaptorProfileData profile = CreateTestProfile();
            zoneMgr.BindToScheduler(in profile);
            camMgr.BindToScheduler(in profile);

            StubZone farZone = new StubZone("FarVault", new Vector3(50f, 0f, 0f), new Vector3(8f, 4f, 8f));
            zoneMgr.RegisterZone(farZone);

            // Far camera marked ForceFullExecution AND far camera mistakenly wrapping mainCam
            StubCameraWorkload forcedStub = new StubCameraWorkload("PuzzleCam", new Vector3(50f, 0f, 0f))
            {
                AssignedZone = farZone,
                ForceFullExecution = true,
                IsVisibleToObserver = false,
                GameplayRelevance = 0f
            };
            StubCameraWorkload primaryStub = new StubCameraWorkload("AccidentalMain", new Vector3(50f, 0f, 0f))
            {
                TargetCamera = mainCam,
                IsVisibleToObserver = false,
                GameplayRelevance = 0f
            };
            StubCameraWorkload zoneCam = new StubCameraWorkload("VaultMirror", new Vector3(50f, 0f, 0f))
            {
                AssignedZone = farZone,
                IsVisibleToObserver = false,
                GameplayRelevance = 0f
            };

            camMgr.RegisterCamera(forcedStub);
            camMgr.RegisterCamera(primaryStub);
            camMgr.RegisterCamera(zoneCam);

            RaptorPerceptualObserver obs = new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            };

            zoneMgr.SetObserverPosition(obs.position, true);
            zoneMgr.EvaluateStep(1.0f, obs.position, true, in profile);
            camMgr.EvaluateStep(1.0f, in obs, in profile);

            Assert.That(forcedStub.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(primaryStub.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full), "Primary gameplay camera must NEVER be downgraded.");
            Assert.That(zoneCam.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Dormant));

            // Enabling ForceFullZone immediately promotes zoneCam to Full ignoring cooldown
            farZone.ForceFullZone = true;
            zoneMgr.EvaluateStep(1.1f, obs.position, true, in profile);
            camMgr.EvaluateStep(1.1f, in obs, in profile);
            Assert.That(zoneCam.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full));
        }

        [Test]
        public void CameraManager_RemovalKillSwitchAndDiagnosticsSnapshot_WorkCleanly()
        {
            GameObject runtimeGo = Track(new GameObject("RAPTOR_Phase4Runtime"));
            RaptorRuntime runtime = runtimeGo.AddComponent<RaptorRuntime>();
            RaptorProfileData profile = CreateTestProfile();
            runtime.SetCustomProfileData(profile);
            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });

            StubCameraWorkload cam1 = new StubCameraWorkload("Sec1", new Vector3(0f, 0f, 45f)) { IsVisibleToObserver = false, GameplayRelevance = 0f };
            StubCameraWorkload cam2 = new StubCameraWorkload("Sec2", new Vector3(0f, 0f, 14f)) { IsVisibleToObserver = true, GameplayRelevance = 0.3f };

            RaptorCameraHandle h1 = runtime.RegisterCameraWorkload(cam1);
            RaptorCameraHandle h2 = runtime.RegisterCameraWorkload(cam2);

            runtime.StepManual(1.0f, 0.016f);
            runtime.StepManual(1.5f, 0.016f);

            Assert.That(cam1.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Dormant));
            RaptorDiagnosticsSnapshot snap = runtime.GetDiagnosticsSnapshot();
            Assert.That(snap.HasCameraOptimization, Is.True);
            Assert.That(snap.RegisteredCameras, Is.EqualTo(2));
            Assert.That(snap.DormantTierCameras, Is.GreaterThanOrEqualTo(1));

            // Remove cam1 -> state restored, handle invalidated
            Assert.That(runtime.UnregisterCameraWorkload(h1), Is.True);
            Assert.That(cam1.RestoreCount, Is.EqualTo(1));
            Assert.That(runtime.Cameras.IsHandleValid(h1), Is.False);
            Assert.That(runtime.UnregisterCameraWorkload(h1), Is.False);

            // Kill switch restores cam2 cleanly
            runtime.SetEnabled(false);
            Assert.That(cam2.RestoreCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(cam2.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(cam2.LastRenderAction, Is.EqualTo(RaptorCameraRenderAction.FullContinuous));

            // Re-enable resumes throttling cleanly
            runtime.SetEnabled(true);
            runtime.StepManual(2.0f, 0.016f);
            Assert.That(cam2.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Reduced));
        }
    }
}
