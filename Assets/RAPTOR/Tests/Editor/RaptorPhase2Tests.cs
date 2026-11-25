using System;
using System.Collections.Generic;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEngine;

namespace RAPTOR.Tests
{
    public sealed class RaptorPhase2Tests
    {
        private readonly List<UnityEngine.Object> cleanupObjects = new List<UnityEngine.Object>();

        private sealed class FakeTimeProvider : IRaptorTimeProvider
        {
            private long nowTicks;
            public bool IsHighResolution => true;
            public long GetTimestamp() => nowTicks;
            public double TicksToMilliseconds(long deltaTicks) => deltaTicks <= 0L ? 0.0 : deltaTicks / 10000.0;
            public void AdvanceMs(double ms) => nowTicks += (long)(ms * 10000.0);
        }

        private sealed class CountingVisibilityQuery : IRaptorVisibilityQuery
        {
            public int CallCount;
            public bool ReturnVisible = true;
            public readonly Dictionary<Vector3, bool> VisibleByTarget = new Dictionary<Vector3, bool>();

            public bool IsLineOfSightClear(Vector3 origin, Vector3 target, Transform ignoreTargetRoot, int blockerLayerMask)
            {
                CallCount++;
                if (VisibleByTarget.TryGetValue(target, out bool overrideResult))
                    return overrideResult;
                return ReturnVisible;
            }
        }

        private sealed class StubWorkload : IRaptorWorkload
        {
            public string WorkloadName { get; }
            public int RunCount;

            public StubWorkload(string name)
            {
                WorkloadName = name;
            }

            public void ExecuteWorkload(float elapsedSinceLastRun)
            {
                RunCount++;
            }
        }

        private sealed class StubAdaptiveEntity : IRaptorAdaptiveEntity
        {
            public string EntityName { get; }
            public bool IsEntityValid { get; set; } = true;
            public Vector3 WorldPosition { get; set; }
            public Vector3 VisibilityTargetPosition => WorldPosition + Vector3.up;
            public Transform VisibilityRootTransform { get; set; }
            public bool SupportsVisibilityCheck { get; set; } = true;
            public float GameplayRelevance { get; set; } = 0.5f;
            public bool IsInActiveInteraction { get; set; }
            public bool IsInActiveEncounter { get; set; }
            public bool ForceFullSimulation { get; set; }
            public IRaptorWorkload AdaptiveWorkload { get; }
            public RaptorWorkloadPriority BasePriority { get; set; } = RaptorWorkloadPriority.Normal;

            public RaptorSimulationTier LastAssignedTier = RaptorSimulationTier.Full;
            public float LastAssignedScore = 1f;
            public int TierChangeCount;
            public Action<StubAdaptiveEntity, RaptorSimulationTier, RaptorSimulationTier> OnTierChangedCallback;

            public StubAdaptiveEntity(string name, Vector3 pos, bool withWorkload = true)
            {
                EntityName = name;
                WorldPosition = pos;
                if (withWorkload)
                    AdaptiveWorkload = new StubWorkload(name + "_Workload");
            }

            public void OnSimulationTierChanged(RaptorSimulationTier previousTier, RaptorSimulationTier newTier, float relevanceScore)
            {
                LastAssignedTier = newTier;
                LastAssignedScore = relevanceScore;
                TierChangeCount++;
                OnTierChangedCallback?.Invoke(this, previousTier, newTier);
            }
        }

        private sealed class UnityComponentAdaptiveStub : MonoBehaviour, IRaptorAdaptiveEntity
        {
            public string EntityName => gameObject.name;
            public bool IsEntityValid => this != null && gameObject != null;
            public Vector3 WorldPosition => transform.position;
            public Vector3 VisibilityTargetPosition => transform.position;
            public Transform VisibilityRootTransform => transform;
            public bool SupportsVisibilityCheck => false;
            public float GameplayRelevance => 0.5f;
            public bool IsInActiveInteraction => false;
            public bool IsInActiveEncounter => false;
            public bool ForceFullSimulation => false;
            public IRaptorWorkload AdaptiveWorkload => null;
            public RaptorWorkloadPriority BasePriority => RaptorWorkloadPriority.Normal;

            public void OnSimulationTierChanged(RaptorSimulationTier previousTier, RaptorSimulationTier newTier, float relevanceScore)
            {
            }
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = cleanupObjects.Count - 1; i >= 0; i--)
            {
                if (cleanupObjects[i] != null)
                    UnityEngine.Object.DestroyImmediate(cleanupObjects[i]);
            }
            cleanupObjects.Clear();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            cleanupObjects.Add(obj);
            return obj;
        }

        [Test]
        public void PerceptualScorer_DistanceAndFovFactorsEvaluateAccurately()
        {
            Assert.That(RaptorPerceptualScorer.ComputeDistanceFactor(2f, 5f, 25f), Is.EqualTo(1f).Within(0.0001f));
            Assert.That(RaptorPerceptualScorer.ComputeDistanceFactor(15f, 5f, 25f), Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(RaptorPerceptualScorer.ComputeDistanceFactor(30f, 5f, 25f), Is.EqualTo(0f).Within(0.0001f));

            // Head-on in FOV -> 1.0
            Assert.That(RaptorPerceptualScorer.ComputeFovFactor(Vector3.forward, Vector3.forward * 10f, 10f, 90f, 25f, 5f),
                Is.EqualTo(1f).Within(0.0001f));

            // Half-angle 45 + half of 25 deg peripheral margin = 57.5 deg -> 0.5
            Vector3 peripheralDir = Quaternion.Euler(0f, 57.5f, 0f) * Vector3.forward * 10f;
            Assert.That(RaptorPerceptualScorer.ComputeFovFactor(Vector3.forward, peripheralDir, 10f, 90f, 25f, 5f),
                Is.EqualTo(0.5f).Within(0.01f));

            // Directly behind at far range -> 0.0
            Assert.That(RaptorPerceptualScorer.ComputeFovFactor(Vector3.forward, Vector3.back * 10f, 10f, 90f, 25f, 5f),
                Is.EqualTo(0f).Within(0.0001f));

            // Very close behind observer still receives full 360 awareness
            Assert.That(RaptorPerceptualScorer.ComputeFovFactor(Vector3.forward, Vector3.back * 1.0f, 1.0f, 90f, 25f, 5f),
                Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void PerceptualScorer_WeightsVisibilityAndEncounterBoostsComputeExpectedScore()
        {
            CountingVisibilityQuery vis = new CountingVisibilityQuery { ReturnVisible = true };
            RaptorPerceptualScorer scorer = new RaptorPerceptualScorer(vis);
            RaptorPerceptualScoringSettings cfg = RaptorPerceptualScoringSettings.CreatePreset(RaptorProfilePreset.Balanced);
            cfg.nearFullDistance = 5f;
            cfg.maxRelevantDistance = 25f;

            RaptorPerceptualObserver observer = new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            };

            StubAdaptiveEntity entity = new StubAdaptiveEntity("Suspect", Vector3.forward * 4f)
            {
                GameplayRelevance = 0.8f
            };

            bool cachedVis = true;
            float lastVisTime = -10f;
            bool hasVisSample = false;
            int visBudget = 4;

            // Close, in front, clear LOS, 0.8 gameplay relevance -> high Full score
            var resVisible = scorer.Evaluate(entity, in observer, in cfg, 1f,
                ref cachedVis, ref lastVisTime, ref hasVisSample, ref visBudget);
            Assert.That(resVisible.visibilityCheckedNow, Is.True);
            Assert.That(resVisible.finalScore, Is.GreaterThanOrEqualTo(0.90f));
            Assert.That(visBudget, Is.EqualTo(3));

            // Occlude LOS (expire cache) -> score drops by visibility weight proportion
            vis.ReturnVisible = false;
            lastVisTime = -10f;
            hasVisSample = false;
            var resOccluded = scorer.Evaluate(entity, in observer, in cfg, 2f,
                ref cachedVis, ref lastVisTime, ref hasVisSample, ref visBudget);
            Assert.That(resOccluded.lineOfSightClear, Is.False);
            Assert.That(resOccluded.finalScore, Is.LessThan(resVisible.finalScore));

            // Interaction/Encounter boost pushes distant occluded entity straight up into Full tier range
            entity.WorldPosition = Vector3.back * 18f;
            entity.IsInActiveEncounter = true;
            var resEncounter = scorer.Evaluate(entity, in observer, in cfg, 3f,
                ref cachedVis, ref lastVisTime, ref hasVisSample, ref visBudget);
            Assert.That(resEncounter.finalScore, Is.GreaterThanOrEqualTo(cfg.activeEncounterBoost));
        }

        [Test]
        public void PerceptualScorer_StaggersAndCachesVisibilityQueries()
        {
            CountingVisibilityQuery vis = new CountingVisibilityQuery { ReturnVisible = true };
            RaptorBudgetManager scheduler = new RaptorBudgetManager();
            RaptorAdaptiveManager manager = new RaptorAdaptiveManager(scheduler, vis);

            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.perceptualScoring.maxVisibilityChecksPerEvaluation = 2; // Cap of 2 raycasts per step
            profile.perceptualScoring.visibilityCacheDurationSeconds = 0.50f;
            profile.adaptiveSimulation.maxEntitiesEvaluatedPerStep = 0;

            for (int i = 0; i < 4; i++)
            {
                manager.RegisterEntity(new StubAdaptiveEntity($"NPC_{i}", Vector3.forward * 6f, false), false);
            }

            RaptorPerceptualObserver observer = new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            };

            // Step 1: only 2 raycasts allowed
            var s1 = manager.EvaluateStep(0.10f, in observer, in profile);
            Assert.That(s1.VisibilityChecksLastStep, Is.EqualTo(2));
            Assert.That(vis.CallCount, Is.EqualTo(2));

            // Step 2: next 2 entities get their first raycast (first 2 still cached < 0.5s!)
            var s2 = manager.EvaluateStep(0.20f, in observer, in profile);
            Assert.That(s2.VisibilityChecksLastStep, Is.EqualTo(2));
            Assert.That(vis.CallCount, Is.EqualTo(4));

            // Step 3 within cache TTL: 0 raycasts needed!
            var s3 = manager.EvaluateStep(0.30f, in observer, in profile);
            Assert.That(s3.VisibilityChecksLastStep, Is.EqualTo(0));
            Assert.That(vis.CallCount, Is.EqualTo(4));

            // Step 4 past cache TTL (0.70 >= 0.10 + 0.50): budget refreshes staggered pair cleanly
            var s4 = manager.EvaluateStep(0.70f, in observer, in profile);
            Assert.That(s4.VisibilityChecksLastStep, Is.EqualTo(2));
            Assert.That(vis.CallCount, Is.EqualTo(6));
        }

        [Test]
        public void AdaptiveManager_SelectsTiersAppliesIntervalsAndSupportsEventDrivenDormant()
        {
            RaptorBudgetManager scheduler = new RaptorBudgetManager();
            RaptorAdaptiveManager manager = new RaptorAdaptiveManager(scheduler);

            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.adaptiveSimulation.dormantEventDrivenOnly = true;
            profile.adaptiveSimulation.fullIntervalSeconds = 0f;
            profile.adaptiveSimulation.reducedIntervalSeconds = 0.10f;
            profile.adaptiveSimulation.lightweightIntervalSeconds = 0.40f;
            profile.adaptiveSimulation.dormantIntervalSeconds = 2.0f;

            RaptorPerceptualObserver observer = new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            };

            // Near (2m ahead, high relevance) -> score 1.00 -> Full
            // Mid (20m ahead, 0.2 relevance) -> score 0.61 -> Reduced (< 0.70 - 0.06 hysteresis)
            // Low (20m to the side, outside FOV, 0.2 relevance) -> score 0.21 -> Lightweight (< 0.40 - 0.06)
            // Far (60m behind, 0 relevance) -> score 0.00 -> Dormant
            var near = new StubAdaptiveEntity("Near", Vector3.forward * 2f) { GameplayRelevance = 1f, SupportsVisibilityCheck = false };
            var mid = new StubAdaptiveEntity("Mid", Vector3.forward * 20f) { GameplayRelevance = 0.2f, SupportsVisibilityCheck = false };
            var low = new StubAdaptiveEntity("Low", Vector3.right * 20f) { GameplayRelevance = 0.2f, SupportsVisibilityCheck = false };
            var far = new StubAdaptiveEntity("Far", Vector3.back * 60f) { GameplayRelevance = 0f, SupportsVisibilityCheck = false };

            manager.RegisterEntity(near);
            manager.RegisterEntity(mid);
            manager.RegisterEntity(low);
            var farHandle = manager.RegisterEntity(far);

            var stats = manager.EvaluateStep(1.0f, in observer, in profile);
            Assert.That(near.LastAssignedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(mid.LastAssignedTier, Is.EqualTo(RaptorSimulationTier.Reduced));
            Assert.That(low.LastAssignedTier, Is.EqualTo(RaptorSimulationTier.Lightweight));
            Assert.That(far.LastAssignedTier, Is.EqualTo(RaptorSimulationTier.Dormant));

            Assert.That(stats.FullCount, Is.EqualTo(1));
            Assert.That(stats.ReducedCount, Is.EqualTo(1));
            Assert.That(stats.LightweightCount, Is.EqualTo(1));
            Assert.That(stats.DormantCount, Is.EqualTo(1));

            // Tick scheduler once: Full/Reduced/Lightweight execute; Dormant (event-driven only) does NOT run
            scheduler.Tick(1.016f, 0.016f, in profile);
            Assert.That(((StubWorkload)near.AdaptiveWorkload).RunCount, Is.EqualTo(1));
            Assert.That(((StubWorkload)far.AdaptiveWorkload).RunCount, Is.EqualTo(0));

            // Event wakeup triggers Dormant entity exactly once
            Assert.That(manager.RequestEntityWakeup(farHandle), Is.True);
            scheduler.Tick(1.032f, 0.016f, in profile);
            Assert.That(((StubWorkload)far.AdaptiveWorkload).RunCount, Is.EqualTo(1));
        }

        [Test]
        public void AdaptiveManager_HysteresisAndCooldownPreventTierOscillation()
        {
            var settings = RaptorAdaptiveSimulationSettings.CreatePreset(RaptorProfilePreset.Balanced);
            settings.fullThreshold = 0.70f;
            settings.reducedThreshold = 0.40f;
            settings.lightweightThreshold = 0.15f;
            settings.scoreHysteresisMargin = 0.06f;
            settings.downgradeCooldownSeconds = 1.0f;
            settings.upgradeCooldownSeconds = 0.1f;

            // Score drops slightly below 0.70 into hysteresis band [0.64, 0.70) -> stay Full even after cooldown
            Assert.That(
                RaptorAdaptiveManager.DetermineNextTier(RaptorSimulationTier.Full, 0.66f, false, 5.0f, in settings),
                Is.EqualTo(RaptorSimulationTier.Full));

            // Score drops cleanly below 0.64, but inside downgrade cooldown (< 1.0s) -> stay Full
            Assert.That(
                RaptorAdaptiveManager.DetermineNextTier(RaptorSimulationTier.Full, 0.55f, false, 0.4f, in settings),
                Is.EqualTo(RaptorSimulationTier.Full));

            // Score drops cleanly below 0.64 after cooldown (>= 1.0s) -> transition to Reduced
            Assert.That(
                RaptorAdaptiveManager.DetermineNextTier(RaptorSimulationTier.Full, 0.55f, false, 1.1f, in settings),
                Is.EqualTo(RaptorSimulationTier.Reduced));

            // In Reduced, score jittering slightly above 0.34 (inside hysteresis band) stays Reduced
            Assert.That(
                RaptorAdaptiveManager.DetermineNextTier(RaptorSimulationTier.Reduced, 0.36f, false, 3.0f, in settings),
                Is.EqualTo(RaptorSimulationTier.Reduced));

            // Score rises above 0.70 after upgrade cooldown -> upgrades to Full
            Assert.That(
                RaptorAdaptiveManager.DetermineNextTier(RaptorSimulationTier.Reduced, 0.72f, false, 0.2f, in settings),
                Is.EqualTo(RaptorSimulationTier.Full));
        }

        [Test]
        public void AdaptiveManager_ForceFullOverridesDistanceAndCooldownImmediately()
        {
            RaptorBudgetManager scheduler = new RaptorBudgetManager();
            RaptorAdaptiveManager manager = new RaptorAdaptiveManager(scheduler);
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.LowEnd);
            profile.adaptiveSimulation.upgradeCooldownSeconds = 5.0f;
            profile.adaptiveSimulation.downgradeCooldownSeconds = 1.0f;

            RaptorPerceptualObserver observer = new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            };

            var distantNpc = new StubAdaptiveEntity("DistantEncounterNPC", Vector3.back * 100f)
            {
                GameplayRelevance = 0f,
                SupportsVisibilityCheck = false
            };

            manager.RegisterEntity(distantNpc);
            manager.EvaluateStep(1.0f, in observer, in profile);
            Assert.That(distantNpc.LastAssignedTier, Is.EqualTo(RaptorSimulationTier.Dormant));

            // Immediately force Full simulation (even only 0.05s later while cooldown is 5s!)
            distantNpc.ForceFullSimulation = true;
            var stats = manager.EvaluateStep(1.05f, in observer, in profile);
            Assert.That(distantNpc.LastAssignedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(stats.ForcedFullCount, Is.EqualTo(1));

            // Release override: respects downgrade cooldown, then returns to Dormant cleanly
            distantNpc.ForceFullSimulation = false;
            manager.EvaluateStep(1.30f, in observer, in profile);
            Assert.That(distantNpc.LastAssignedTier, Is.EqualTo(RaptorSimulationTier.Full));

            manager.EvaluateStep(2.50f, in observer, in profile);
            Assert.That(distantNpc.LastAssignedTier, Is.EqualTo(RaptorSimulationTier.Dormant));
        }

        [Test]
        public void AdaptiveManager_HandlesRegistrationUnregistrationAndDestroyedEntitiesSafely()
        {
            RaptorBudgetManager scheduler = new RaptorBudgetManager();
            RaptorAdaptiveManager manager = new RaptorAdaptiveManager(scheduler);
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);

            RaptorPerceptualObserver observer = new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            };

            // Create two real GameObjects; one will be destroyed before evaluation
            GameObject aliveGo = Track(new GameObject("AliveEntity"));
            UnityComponentAdaptiveStub aliveStub = aliveGo.AddComponent<UnityComponentAdaptiveStub>();

            GameObject doomedGo = new GameObject("DestroyedEntity");
            UnityComponentAdaptiveStub doomedStub = doomedGo.AddComponent<UnityComponentAdaptiveStub>();

            var reentrantEntity = new StubAdaptiveEntity("Reentrant", Vector3.back * 80f) { GameplayRelevance = 0f, SupportsVisibilityCheck = false };
            RaptorAdaptiveHandle reentrantHandle = RaptorAdaptiveHandle.Invalid;
            reentrantEntity.OnTierChangedCallback = (_, __, ___) =>
            {
                Assert.That(manager.UnregisterEntity(reentrantHandle), Is.True);
                Assert.That(manager.UnregisterEntity(reentrantHandle), Is.False);
            };

            var aliveHandle = manager.RegisterEntity(aliveStub);
            var doomedHandle = manager.RegisterEntity(doomedStub);
            reentrantHandle = manager.RegisterEntity(reentrantEntity);

            // Idempotent re-registration returns same handle
            Assert.That(manager.RegisterEntity(aliveStub), Is.EqualTo(aliveHandle));
            Assert.That(manager.RegisteredEntityCount, Is.EqualTo(3));

            UnityEngine.Object.DestroyImmediate(doomedGo);

            Assert.DoesNotThrow(() => manager.EvaluateStep(1.0f, in observer, in profile));
            Assert.That(manager.IsHandleValid(doomedHandle), Is.False);
            Assert.That(manager.IsHandleValid(reentrantHandle), Is.False);
            Assert.That(manager.IsHandleValid(aliveHandle), Is.True);
            Assert.That(manager.RegisteredEntityCount, Is.EqualTo(1));
            Assert.That(scheduler.RegisteredCount, Is.EqualTo(0), "Destroyed/unregistered bound workloads must also be removed.");
        }

        [Test]
        public void AdaptiveProfileValidation_SanitizesThresholdsCooldownsAndWeights()
        {
            RaptorProfile profile = Track(ScriptableObject.CreateInstance<RaptorProfile>());
            RaptorProfileData bad = RaptorProfileData.CreatePreset(RaptorProfilePreset.Custom);

            bad.perceptualScoring.distanceWeight = -1f;
            bad.perceptualScoring.fovWeight = float.NaN;
            bad.perceptualScoring.nearFullDistance = 20f;
            bad.perceptualScoring.maxRelevantDistance = 5f; // Inverted max < near
            bad.perceptualScoring.maxVisibilityChecksPerEvaluation = -3;

            bad.adaptiveSimulation.evaluationIntervalSeconds = -2f;
            bad.adaptiveSimulation.lightweightThreshold = 0.8f;
            bad.adaptiveSimulation.reducedThreshold = 0.2f; // Inverted reduced < lightweight
            bad.adaptiveSimulation.fullThreshold = 0.1f;    // Inverted full < reduced
            bad.adaptiveSimulation.scoreHysteresisMargin = 2f;

            profile.SetData(bad);
            RaptorProfileData clean = profile.Settings;

            Assert.That(clean.perceptualScoring.distanceWeight, Is.EqualTo(0f));
            Assert.That(clean.perceptualScoring.fovWeight, Is.EqualTo(0.25f));
            Assert.That(clean.perceptualScoring.maxRelevantDistance, Is.GreaterThan(clean.perceptualScoring.nearFullDistance));
            Assert.That(clean.perceptualScoring.maxVisibilityChecksPerEvaluation, Is.EqualTo(0));

            Assert.That(clean.adaptiveSimulation.evaluationIntervalSeconds, Is.GreaterThanOrEqualTo(0.01f));
            Assert.That(clean.adaptiveSimulation.reducedThreshold, Is.GreaterThanOrEqualTo(clean.adaptiveSimulation.lightweightThreshold));
            Assert.That(clean.adaptiveSimulation.fullThreshold, Is.GreaterThanOrEqualTo(clean.adaptiveSimulation.reducedThreshold));
            Assert.That(clean.adaptiveSimulation.scoreHysteresisMargin, Is.LessThanOrEqualTo(0.25f));
        }

        [Test]
        public void AdaptiveManager_RecordsEvaluationOverheadWithInjectedClock()
        {
            FakeTimeProvider clock = new FakeTimeProvider();
            RaptorBudgetManager scheduler = new RaptorBudgetManager(16, clock);
            RaptorAdaptiveManager manager = new RaptorAdaptiveManager(scheduler, null, clock);
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);

            RaptorPerceptualObserver observer = new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            };

            var npc = new StubAdaptiveEntity("TimedNPC", Vector3.back * 80f) { GameplayRelevance = 0f, SupportsVisibilityCheck = false };
            npc.OnTierChangedCallback = (_, __, ___) => clock.AdvanceMs(0.75);
            manager.RegisterEntity(npc);

            var stats = manager.EvaluateStep(1.0f, in observer, in profile);
            Assert.That(stats.LastEvaluationMs, Is.EqualTo(0.75).Within(0.001));
        }

        [Test]
        public void RuntimeIntegrationAndKillSwitch_RestoresAdaptiveEntitiesToFullAndExposesDiagnostics()
        {
            GameObject host = Track(new GameObject("RAPTOR_Phase2Host"));
            RaptorRuntime runtime = host.AddComponent<RaptorRuntime>();
            runtime.EnsureInitialized();

            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.captureUnityFrameTiming = false;
            profile.adaptiveSimulation.evaluationIntervalSeconds = 0.05f;
            profile.adaptiveSimulation.dormantEventDrivenOnly = true;
            runtime.SetCustomProfileData(profile);

            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });

            var farNpc = new StubAdaptiveEntity("FarGuard", Vector3.back * 90f)
            {
                GameplayRelevance = 0f,
                SupportsVisibilityCheck = false
            };

            var handle = runtime.RegisterAdaptiveEntity(farNpc);
            Assert.That(handle.IsValid, Is.True);

            runtime.StepManual(0.10f, 0.016f);
            Assert.That(farNpc.LastAssignedTier, Is.EqualTo(RaptorSimulationTier.Dormant));

            RaptorDiagnosticsSnapshot snap = runtime.GetDiagnosticsSnapshot();
            Assert.That(snap.HasAdaptiveSimulation, Is.True);
            Assert.That(snap.AdaptiveRegisteredEntities, Is.EqualTo(1));
            Assert.That(snap.DormantTierEntities, Is.EqualTo(1));
            Assert.That(snap.TotalTierTransitions, Is.EqualTo(1));

            // Disabling RAPTOR must restore Dormant entity & its workload back to Full immediately
            runtime.SetEnabled(false);
            Assert.That(farNpc.LastAssignedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(runtime.Adaptive.TryGetEntityDiagnostics(handle, out var diag), Is.True);
            Assert.That(diag.CurrentTier, Is.EqualTo(RaptorSimulationTier.Full));
        }

        [Test]
        public void AdaptiveEvaluation_ZeroManagedAllocationsAndBenchmarksOverhead()
        {
            CountingVisibilityQuery vis = new CountingVisibilityQuery { ReturnVisible = true };
            RaptorBudgetManager scheduler = new RaptorBudgetManager(128);
            RaptorAdaptiveManager manager = new RaptorAdaptiveManager(scheduler, vis, null, 64);

            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.HighEnd);
            profile.maxWorkloadsPerFrame = 0;
            profile.softExecutionBudgetMs = 0f;
            profile.adaptiveSimulation.evaluationIntervalSeconds = 0.01f;
            profile.adaptiveSimulation.maxEntitiesEvaluatedPerStep = 0;
            profile.perceptualScoring.maxVisibilityChecksPerEvaluation = 8;

            for (int i = 0; i < 50; i++)
            {
                Vector3 pos = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * (2f + (i % 35));
                manager.RegisterEntity(new StubAdaptiveEntity("Entity_" + i, pos), true);
            }

            RaptorPerceptualObserver observer = new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            };

            // Warmup JIT
            for (int i = 0; i < 10; i++)
            {
                manager.EvaluateStep((i + 1) * 0.05f, in observer, in profile);
            }

            // 1. Assert 0 GC allocations during steady-state adaptive evaluation
            Assert.That(() =>
            {
                for (int i = 10; i < 110; i++)
                {
                    manager.EvaluateStep((i + 1) * 0.05f, in observer, in profile);
                }
            }, new NotConstraint(new UnityEngine.TestTools.Constraints.AllocatingGCMemoryConstraint()));

            // 2. Measure actual CPU cost across 200 steps of 50 entities
            double totalEvalMs = 0.0;
            const int benchSteps = 200;
            for (int i = 0; i < benchSteps; i++)
            {
                var st = manager.EvaluateStep(10f + i * 0.1f, in observer, in profile);
                totalEvalMs += st.LastEvaluationMs;
            }

            double avgMs = totalEvalMs / benchSteps;
            Debug.Log($"[RAPTOR Phase 2 Benchmark] 50 adaptive entities x {benchSteps} eval steps | AvgEvaluationMs={avgMs:F4} ms");
            Assert.That(avgMs, Is.LessThan(5.0));
        }
    }
}
