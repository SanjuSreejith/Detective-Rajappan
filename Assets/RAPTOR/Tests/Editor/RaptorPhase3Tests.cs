using System;
using System.Collections.Generic;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEngine;

namespace RAPTOR.Tests
{
    public sealed class RaptorPhase3Tests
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
            public RaptorZoneRelevanceState LastState = RaptorZoneRelevanceState.Distant;
            public RaptorSimulationTier LastTier = RaptorSimulationTier.Full;
            public float LastScore = 1f;
            public int StateChangedCount;
            public Action<StubZone> OnStateChangedCallback;

            public StubZone(string name, Vector3 center, Vector3 size)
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

            public void OnZoneStateChanged(
                RaptorZoneRelevanceState previousState,
                RaptorZoneRelevanceState newState,
                RaptorSimulationTier recommendedTier,
                float relevanceScore)
            {
                LastState = newState;
                LastTier = recommendedTier;
                LastScore = relevanceScore;
                StateChangedCount++;
                OnStateChangedCallback?.Invoke(this);
            }
        }

        private sealed class StubZoneWorkload : IRaptorZoneWorkload
        {
            public string WorkloadName { get; }
            public bool IsWorkloadValid { get; set; } = true;
            public IRaptorZone TargetZone { get; set; }
            public bool ForceFullExecution { get; set; }
            public RaptorWorkloadPriority BasePriority { get; set; } = RaptorWorkloadPriority.Normal;
            public IRaptorWorkload ScheduledWorkload { get; }

            public RaptorZoneRelevanceState LastAppliedState = RaptorZoneRelevanceState.Current;
            public RaptorSimulationTier LastAppliedTier = RaptorSimulationTier.Full;
            public float LastAppliedScore = 1f;
            public int ApplyCount;
            public int RestoreCount;
            public bool IsCurrentlyThrottled;

            public StubZoneWorkload(string name, IRaptorZone zone, bool withScheduledWorkload = false)
            {
                WorkloadName = name;
                TargetZone = zone;
                if (withScheduledWorkload)
                    ScheduledWorkload = new StubWorkload(name + "_Scheduled");
            }

            public void ApplyZoneSimulationState(
                RaptorZoneRelevanceState zoneState,
                RaptorSimulationTier assignedTier,
                float relevanceScore)
            {
                LastAppliedState = zoneState;
                LastAppliedTier = assignedTier;
                LastAppliedScore = relevanceScore;
                IsCurrentlyThrottled = assignedTier != RaptorSimulationTier.Full;
                ApplyCount++;
            }

            public void RestoreOriginalState()
            {
                LastAppliedState = RaptorZoneRelevanceState.Current;
                LastAppliedTier = RaptorSimulationTier.Full;
                LastAppliedScore = 1f;
                IsCurrentlyThrottled = false;
                RestoreCount++;
            }
        }

        private sealed class StubZoneAdaptiveEntity : IRaptorAdaptiveEntity, IRaptorZoneMember
        {
            public string EntityName { get; }
            public bool IsEntityValid { get; set; } = true;
            public Vector3 WorldPosition { get; set; }
            public Vector3 VisibilityTargetPosition => WorldPosition + Vector3.up;
            public Transform VisibilityRootTransform => null;
            public bool SupportsVisibilityCheck => false;
            public float GameplayRelevance { get; set; } = 0.25f;
            public bool IsInActiveInteraction { get; set; }
            public bool IsInActiveEncounter { get; set; }
            public bool ForceFullSimulation { get; set; }
            public IRaptorWorkload AdaptiveWorkload => null;
            public RaptorWorkloadPriority BasePriority => RaptorWorkloadPriority.Normal;
            public IRaptorZone AssignedZone { get; set; }

            public RaptorSimulationTier LastTier = RaptorSimulationTier.Full;
            public float LastScore = 1f;

            public StubZoneAdaptiveEntity(string name, Vector3 pos, IRaptorZone zone)
            {
                EntityName = name;
                WorldPosition = pos;
                AssignedZone = zone;
            }

            public void OnSimulationTierChanged(RaptorSimulationTier previousTier, RaptorSimulationTier newTier, float relevanceScore)
            {
                LastTier = newTier;
                LastScore = relevanceScore;
            }
        }

        private sealed class DestroyableZoneStub : MonoBehaviour, IRaptorZone
        {
            public string ZoneName => gameObject.name;
            public bool IsZoneValid => this != null && gameObject != null;
            public Vector3 ZoneCenter => transform.position;
            public Bounds ZoneBounds => new Bounds(transform.position, new Vector3(4f, 3f, 4f));
            public bool ContainsPlayer => false;
            public int ConnectedZoneCount => 0;
            public float ImportanceWeight => 0.5f;
            public bool ForceFullZone => false;

            public bool CheckContainsPosition(Vector3 worldPosition) => ZoneBounds.Contains(worldPosition);
            public IRaptorZone GetConnectedZone(int index) => null;

            public void OnZoneStateChanged(
                RaptorZoneRelevanceState previousState,
                RaptorZoneRelevanceState newState,
                RaptorSimulationTier recommendedTier,
                float relevanceScore)
            {
            }
        }

        private sealed class DestroyableZoneWorkloadStub : MonoBehaviour, IRaptorZoneWorkload
        {
            public IRaptorZone ZoneRef;
            public int RestoreCalls;

            public string WorkloadName => gameObject.name;
            public bool IsWorkloadValid => this != null && gameObject != null;
            public IRaptorZone TargetZone => ZoneRef;
            public bool ForceFullExecution => false;
            public RaptorWorkloadPriority BasePriority => RaptorWorkloadPriority.Low;
            public IRaptorWorkload ScheduledWorkload => null;

            public void ApplyZoneSimulationState(
                RaptorZoneRelevanceState zoneState,
                RaptorSimulationTier assignedTier,
                float relevanceScore)
            {
            }

            public void RestoreOriginalState()
            {
                RestoreCalls++;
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
        public void ProfileZoneSettings_ValidateClampsInvalidValuesAndPresetsDifferentiate()
        {
            RaptorProfile profile = Track(ScriptableObject.CreateInstance<RaptorProfile>());
            RaptorProfileData data = RaptorProfileData.CreatePreset(RaptorProfilePreset.Custom);

            data.zoneSimulation = new RaptorZoneSettings
            {
                evaluationIntervalSeconds = -1f,
                maxDeferralSeconds = 0.01f,
                nearbyZoneDistance = float.NaN,
                maxRelevantZoneDistance = 2f,
                nearbyHysteresisMargin = -3f,
                zoneDowngradeCooldownSeconds = float.PositiveInfinity,
                nearbyZoneTier = (RaptorSimulationTier)99,
                distantZoneTier = RaptorSimulationTier.Full,
                currentZoneScoreBoost = 2.5f,
                connectedZoneScoreBoost = -0.5f,
                nearbyZoneScoreBoost = float.NaN
            };

            profile.SetData(data);
            RaptorZoneSettings sanitized = profile.Settings.zoneSimulation;

            Assert.That(sanitized.evaluationIntervalSeconds, Is.EqualTo(0.15f).Within(0.001f));
            Assert.That(sanitized.maxDeferralSeconds, Is.GreaterThanOrEqualTo(sanitized.evaluationIntervalSeconds));
            Assert.That(sanitized.nearbyZoneDistance, Is.EqualTo(12f).Within(0.01f));
            Assert.That(sanitized.maxRelevantZoneDistance, Is.GreaterThan(sanitized.nearbyZoneDistance));
            Assert.That(sanitized.nearbyHysteresisMargin, Is.EqualTo(0f));
            Assert.That(sanitized.zoneDowngradeCooldownSeconds, Is.EqualTo(0.75f).Within(0.01f));
            Assert.That(sanitized.nearbyZoneTier, Is.EqualTo(RaptorSimulationTier.Lightweight));
            Assert.That(sanitized.distantZoneTier, Is.EqualTo(RaptorSimulationTier.Dormant));
            Assert.That(sanitized.currentZoneScoreBoost, Is.EqualTo(1f));
            Assert.That(sanitized.connectedZoneScoreBoost, Is.EqualTo(0f));
            Assert.That(sanitized.nearbyZoneScoreBoost, Is.EqualTo(0.05f).Within(0.001f));

            RaptorZoneSettings low = RaptorZoneSettings.CreatePreset(RaptorProfilePreset.LowEnd);
            RaptorZoneSettings high = RaptorZoneSettings.CreatePreset(RaptorProfilePreset.HighEnd);
            Assert.That(low.nearbyZoneDistance, Is.LessThan(high.nearbyZoneDistance));
            Assert.That(low.prewarmConnectedZonesAtFull, Is.False);
            Assert.That(high.prewarmConnectedZonesAtFull, Is.True);
        }

        [Test]
        public void ZoneManager_RegistrationUnregistrationAndHandlesAreSafe()
        {
            RaptorBudgetManager scheduler = new RaptorBudgetManager();
            RaptorZoneManager zones = new RaptorZoneManager(scheduler);

            StubZone roomA = new StubZone("Kitchen", Vector3.zero, new Vector3(6f, 3f, 6f));
            RaptorZoneHandle h1 = zones.RegisterZone(roomA);
            RaptorZoneHandle h2 = zones.RegisterZone(roomA);

            Assert.That(h1.IsValid, Is.True);
            Assert.That(h2, Is.EqualTo(h1));
            Assert.That(zones.RegisteredZoneCount, Is.EqualTo(1));
            Assert.That(zones.IsZoneHandleValid(h1), Is.True);

            Assert.That(zones.UnregisterZone(h1), Is.True);
            Assert.That(zones.UnregisterZone(h1), Is.False);
            Assert.That(zones.IsZoneHandleValid(h1), Is.False);
            Assert.That(zones.RegisteredZoneCount, Is.EqualTo(0));
        }

        [Test]
        public void ZoneManager_TracksPlayerTransitionsAndConnectedPrewarming()
        {
            RaptorBudgetManager scheduler = new RaptorBudgetManager();
            RaptorZoneManager zones = new RaptorZoneManager(scheduler);
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.zoneSimulation.nearbyZoneDistance = 8f;
            profile.zoneSimulation.prewarmConnectedZonesAtFull = false;

            StubZone foyer = new StubZone("Foyer", new Vector3(0f, 0f, 0f), new Vector3(6f, 3f, 6f));
            StubZone hallway = new StubZone("Hallway", new Vector3(12f, 0f, 0f), new Vector3(6f, 3f, 6f));
            StubZone study = new StubZone("Study", new Vector3(26f, 0f, 0f), new Vector3(6f, 3f, 6f));
            StubZone cellar = new StubZone("Cellar", new Vector3(60f, 0f, 0f), new Vector3(6f, 3f, 6f));

            foyer.Connected.Add(hallway);
            hallway.Connected.Add(foyer);
            hallway.Connected.Add(study);
            study.Connected.Add(hallway);

            zones.RegisterZone(foyer);
            zones.RegisterZone(hallway);
            zones.RegisterZone(study);
            zones.RegisterZone(cellar);

            int primaryEvents = 0;
            IRaptorZone lastEntered = null;
            zones.OnPrimaryZoneChanged += (_, next) =>
            {
                primaryEvents++;
                lastEntered = next;
            };

            // Player inside Foyer (0,0,0) -> Foyer Current (Full), Hallway Connected (Reduced), Study Nearby/Distant, Cellar Distant
            foyer.ContainsPlayer = true;
            var stats1 = zones.EvaluateStep(1.0f, Vector3.zero, true, in profile);

            Assert.That(stats1.CurrentPrimaryZoneName, Is.EqualTo("Foyer"));
            Assert.That(stats1.TransitionsLastStep, Is.EqualTo(1));
            Assert.That(primaryEvents, Is.EqualTo(1));
            Assert.That(lastEntered, Is.SameAs(foyer));

            Assert.That(foyer.LastState, Is.EqualTo(RaptorZoneRelevanceState.Current));
            Assert.That(foyer.LastTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(hallway.LastState, Is.EqualTo(RaptorZoneRelevanceState.Connected));
            Assert.That(hallway.LastTier, Is.EqualTo(RaptorSimulationTier.Reduced));
            Assert.That(cellar.LastState, Is.EqualTo(RaptorZoneRelevanceState.Distant));
            Assert.That(cellar.LastTier, Is.EqualTo(RaptorSimulationTier.Dormant));

            // Player moves to Hallway (12,0,0) -> Hallway Current, Foyer & Study pre-warmed as Connected!
            foyer.ContainsPlayer = false;
            hallway.ContainsPlayer = true;
            var stats2 = zones.EvaluateStep(1.2f, new Vector3(12f, 0f, 0f), true, in profile);

            Assert.That(stats2.CurrentPrimaryZoneName, Is.EqualTo("Hallway"));
            Assert.That(stats2.TotalZoneTransitions, Is.EqualTo(2));
            Assert.That(hallway.LastState, Is.EqualTo(RaptorZoneRelevanceState.Current));
            Assert.That(foyer.LastState, Is.EqualTo(RaptorZoneRelevanceState.Connected));
            Assert.That(study.LastState, Is.EqualTo(RaptorZoneRelevanceState.Connected));
            Assert.That(study.LastTier, Is.EqualTo(RaptorSimulationTier.Reduced));

            // Switching to HighEnd profile pre-warms Connected zones at Full tier
            RaptorProfileData highProfile = RaptorProfileData.CreatePreset(RaptorProfilePreset.HighEnd);
            var stats3 = zones.EvaluateStep(1.4f, new Vector3(12f, 0f, 0f), true, in highProfile);
            Assert.That(study.LastState, Is.EqualTo(RaptorZoneRelevanceState.Connected));
            Assert.That(study.LastTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(stats3.ActiveRelevantZones, Is.GreaterThanOrEqualTo(3));
        }

        [Test]
        public void ZoneManager_NearbyDistanceAndHysteresisPreventEdgeOscillation()
        {
            var settings = RaptorZoneSettings.CreatePreset(RaptorProfilePreset.Balanced);
            settings.nearbyZoneDistance = 10f;
            settings.nearbyHysteresisMargin = 2f;
            settings.zoneDowngradeCooldownSeconds = 1.0f;

            // Inside 10m -> upgrades immediately to Nearby
            Assert.That(
                RaptorZoneManager.DetermineNextZoneState(false, false, 9.5f, true, RaptorZoneRelevanceState.Distant, 5f, in settings),
                Is.EqualTo(RaptorZoneRelevanceState.Nearby));

            // Steps out to 11m (inside hysteresis band <= 12m) even after cooldown -> stays Nearby
            Assert.That(
                RaptorZoneManager.DetermineNextZoneState(false, false, 11.0f, true, RaptorZoneRelevanceState.Nearby, 5f, in settings),
                Is.EqualTo(RaptorZoneRelevanceState.Nearby));

            // Steps beyond 12m (13m), but inside downgrade cooldown (< 1.0s) -> stays Nearby
            Assert.That(
                RaptorZoneManager.DetermineNextZoneState(false, false, 13.0f, true, RaptorZoneRelevanceState.Nearby, 0.4f, in settings),
                Is.EqualTo(RaptorZoneRelevanceState.Nearby));

            // Beyond 12m after cooldown -> settles cleanly to Distant
            Assert.That(
                RaptorZoneManager.DetermineNextZoneState(false, false, 13.0f, true, RaptorZoneRelevanceState.Nearby, 1.1f, in settings),
                Is.EqualTo(RaptorZoneRelevanceState.Distant));
        }

        [Test]
        public void ZoneManager_HandlesDestroyedZonesWorkloadsAndMissingTargetZonesSafely()
        {
            RaptorBudgetManager scheduler = new RaptorBudgetManager();
            RaptorZoneManager zones = new RaptorZoneManager(scheduler);
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);

            GameObject doomedZoneGo = new GameObject("DoomedZone");
            DestroyableZoneStub doomedZone = doomedZoneGo.AddComponent<DestroyableZoneStub>();
            RaptorZoneHandle doomedHandle = zones.RegisterZone(doomedZone);

            GameObject aliveZoneGo = Track(new GameObject("AliveZone"));
            DestroyableZoneStub aliveZone = aliveZoneGo.AddComponent<DestroyableZoneStub>();
            zones.RegisterZone(aliveZone);

            var orphanWorkload = new StubZoneWorkload("OrphanWorkload", doomedZone);
            zones.RegisterZoneWorkload(orphanWorkload);

            // Re-entrant unregistration during OnZoneStateChanged
            StubZone reentrantZone = new StubZone("ReentrantZone", new Vector3(100f, 0f, 0f), new Vector3(4f, 4f, 4f));
            RaptorZoneHandle reentrantHandle = RaptorZoneHandle.Invalid;
            reentrantZone.OnStateChangedCallback = _ =>
            {
                Assert.That(zones.UnregisterZone(reentrantHandle), Is.True);
                Assert.That(zones.UnregisterZone(reentrantHandle), Is.False);
            };
            reentrantHandle = zones.RegisterZone(reentrantZone);

            // Trigger state change so reentrantZone unregisters itself inside EvaluateStep
            reentrantZone.ContainsPlayer = true;
            zones.EvaluateStep(1.0f, new Vector3(100f, 0f, 0f), true, in profile);
            Assert.That(zones.IsZoneHandleValid(reentrantHandle), Is.False);

            // Destroy doomedZone directly, then evaluate again -> no exception, orphan workload falls back safely to Full!
            UnityEngine.Object.DestroyImmediate(doomedZoneGo);
            Assert.That(() => zones.EvaluateStep(2.0f, new Vector3(50f, 0f, 0f), true, in profile), Throws.Nothing);
            Assert.That(zones.IsZoneHandleValid(doomedHandle), Is.False);
            Assert.That(zones.RegisteredZoneCount, Is.EqualTo(1));
            Assert.That(orphanWorkload.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full));

            // Destroyed workload GameObject also cleans up cleanly without throwing
            GameObject doomedWorkloadGo = new GameObject("DoomedWorkload");
            DestroyableZoneWorkloadStub doomedWorkload = doomedWorkloadGo.AddComponent<DestroyableZoneWorkloadStub>();
            doomedWorkload.ZoneRef = aliveZone;
            RaptorZoneWorkloadHandle doomedWlHandle = zones.RegisterZoneWorkload(doomedWorkload);

            UnityEngine.Object.DestroyImmediate(doomedWorkloadGo);
            Assert.That(() => zones.EvaluateStep(3.0f, Vector3.zero, true, in profile), Throws.Nothing);
            Assert.That(zones.IsWorkloadHandleValid(doomedWlHandle), Is.False);
            Assert.That(zones.RegisteredWorkloadCount, Is.EqualTo(1));
        }

        [Test]
        public void AdaptiveManager_IntegratesZoneRelevanceBoostsAndPreservesForceFull()
        {
            RaptorBudgetManager scheduler = new RaptorBudgetManager();
            RaptorZoneManager zones = new RaptorZoneManager(scheduler);
            RaptorAdaptiveManager adaptive = new RaptorAdaptiveManager(scheduler);
            adaptive.BindZoneManager(zones);

            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.perceptualScoring.enableVisibilityChecks = false;

            StubZone roomCurrent = new StubZone("Bedroom", Vector3.zero, new Vector3(10f, 4f, 10f)) { ContainsPlayer = true };
            StubZone roomDistant = new StubZone("Attic", new Vector3(0f, 0f, -80f), new Vector3(10f, 4f, 10f)) { ContainsPlayer = false };
            zones.RegisterZone(roomCurrent);
            zones.RegisterZone(roomDistant);
            zones.EvaluateStep(0.5f, Vector3.zero, true, in profile);

            // Boosted entity is behind camera at 18m in Current room; distant entity is behind camera at 80m in Distant room
            var boostedEntity = new StubZoneAdaptiveEntity("BehindInCurrentRoom", new Vector3(0f, 0f, -18f), roomCurrent)
            {
                GameplayRelevance = 0.5f
            };
            var distantEntity = new StubZoneAdaptiveEntity("InDistantRoom", new Vector3(0f, 0f, -80f), roomDistant)
            {
                GameplayRelevance = 0f
            };

            adaptive.RegisterEntity(boostedEntity);
            adaptive.RegisterEntity(distantEntity);

            RaptorPerceptualObserver observer = new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            };

            adaptive.EvaluateStep(1.0f, in observer, in profile);
            Assert.That(boostedEntity.LastScore, Is.GreaterThan(0.55f));
            Assert.That(boostedEntity.LastTier, Is.LessThanOrEqualTo(RaptorSimulationTier.Reduced));
            Assert.That(distantEntity.LastTier, Is.EqualTo(RaptorSimulationTier.Dormant));

            // Safety rule: ForceFullSimulation forces Full immediately regardless of zone state
            distantEntity.ForceFullSimulation = true;
            adaptive.EvaluateStep(1.1f, in observer, in profile);
            Assert.That(distantEntity.LastTier, Is.EqualTo(RaptorSimulationTier.Full));
        }

        [Test]
        public void ZoneWorkloads_ScaleSchedulerCadenceRespectForceFullAndRestoreOnRaptorDisable()
        {
            GameObject go = Track(new GameObject("RAPTOR_Phase3_Runtime"));
            RaptorRuntime runtime = go.AddComponent<RaptorRuntime>();

            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.zoneSimulation.evaluationIntervalSeconds = 0.05f;
            profile.zoneSimulation.nearbyZoneDistance = 8f;
            profile.adaptiveSimulation.dormantEventDrivenOnly = true;
            runtime.SetCustomProfileData(profile);
            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });

            StubZone currentRoom = new StubZone("LivingRoom", Vector3.zero, new Vector3(6f, 4f, 6f)) { ContainsPlayer = true };
            StubZone distantRoom = new StubZone("Basement", new Vector3(0f, 0f, 50f), new Vector3(6f, 4f, 6f)) { ContainsPlayer = false };
            runtime.RegisterZone(currentRoom);
            runtime.RegisterZone(distantRoom);

            var localFx = new StubZoneWorkload("LivingRoomFX", currentRoom, withScheduledWorkload: true);
            var distantFx = new StubZoneWorkload("BasementFX", distantRoom, withScheduledWorkload: true);
            runtime.RegisterZoneWorkload(localFx);
            runtime.RegisterZoneWorkload(distantFx);

            // Run manual ticks so ZoneManager and scheduled workloads execute
            runtime.StepManual(1.0f, 0.016f);
            runtime.StepManual(1.1f, 0.016f);

            Assert.That(localFx.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(distantFx.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Dormant));
            Assert.That(distantFx.IsCurrentlyThrottled, Is.True);
            Assert.That(((StubWorkload)localFx.ScheduledWorkload).RunCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(((StubWorkload)distantFx.ScheduledWorkload).RunCount, Is.EqualTo(0), "Dormant event-driven workload must stay paused.");

            // Safety override Forces Full immediately in Distant room
            distantFx.ForceFullExecution = true;
            runtime.StepManual(1.25f, 0.016f);
            Assert.That(distantFx.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(distantFx.IsCurrentlyThrottled, Is.False);

            // Release override -> back to Dormant
            distantFx.ForceFullExecution = false;
            runtime.StepManual(1.45f, 0.016f);
            Assert.That(distantFx.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Dormant));
            Assert.That(distantFx.IsCurrentlyThrottled, Is.True);

            // Verify Monitor diagnostics expose Phase 3 fields
            RaptorDiagnosticsSnapshot snap = runtime.GetDiagnosticsSnapshot();
            Assert.That(snap.HasZoneSimulation, Is.True);
            Assert.That(snap.RegisteredZones, Is.EqualTo(2));
            Assert.That(snap.CurrentZones, Is.EqualTo(1));
            Assert.That(snap.DistantZones, Is.EqualTo(1));
            Assert.That(snap.ActiveRelevantZones, Is.EqualTo(1));
            Assert.That(snap.CurrentPlayerZoneName, Is.EqualTo("LivingRoom"));
            Assert.That(snap.RegisteredZoneWorkloads, Is.EqualTo(2));
            Assert.That(snap.TotalZoneTransitions, Is.EqualTo(1));
            Assert.That(snap.LastZoneEvaluationMs, Is.GreaterThanOrEqualTo(0.0));

            // Disabling RAPTOR restores every zone workload cleanly back to Full
            int restoreBefore = distantFx.RestoreCount;
            runtime.SetEnabled(false);
            Assert.That(distantFx.RestoreCount, Is.GreaterThan(restoreBefore));
            Assert.That(distantFx.IsCurrentlyThrottled, Is.False);
            Assert.That(distantFx.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full));
        }

        [Test]
        public void ZoneManager_SteadyStateEvaluationAndMonitorAllocatesZeroBytes()
        {
            FakeTimeProvider clock = new FakeTimeProvider();
            RaptorBudgetManager scheduler = new RaptorBudgetManager(32, clock);
            RaptorZoneManager zones = new RaptorZoneManager(scheduler, clock);
            RaptorMonitor monitor = new RaptorMonitor(clock);
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);

            StubZone z1 = new StubZone("Z1", Vector3.zero, new Vector3(8f, 4f, 8f)) { ContainsPlayer = true };
            StubZone z2 = new StubZone("Z2", new Vector3(12f, 0f, 0f), new Vector3(8f, 4f, 8f));
            StubZone z3 = new StubZone("Z3", new Vector3(50f, 0f, 0f), new Vector3(8f, 4f, 8f));
            z1.Connected.Add(z2);
            z2.Connected.Add(z1);

            zones.RegisterZone(z1);
            zones.RegisterZone(z2);
            zones.RegisterZone(z3);

            var wl1 = new StubZoneWorkload("WL1", z1, withScheduledWorkload: true);
            var wl2 = new StubZoneWorkload("WL2", z3, withScheduledWorkload: true);
            zones.RegisterZoneWorkload(wl1);
            zones.RegisterZoneWorkload(wl2);

            zones.BindToScheduler(in profile);

            // Warm up all internal buffers, delegates, and caches
            for (int i = 0; i < 5; i++)
            {
                float t = 1f + i * 0.2f;
                zones.SetObserverPosition(Vector3.zero, true);
                var sStats = scheduler.Tick(t, 0.016f, in profile);
                var zStats = zones.LastStats;
                RaptorAdaptiveStats aStats = default;
                monitor.RecordFrame(16.6f, in sStats, in aStats, in zStats, in profile);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
            {
                float t = 3f + i * 0.2f;
                zones.SetObserverPosition(Vector3.zero, true);
                var sStats = scheduler.Tick(t, 0.016f, in profile);
                var zStats = zones.LastStats;
                RaptorAdaptiveStats aStats = default;
                monitor.RecordFrame(16.6f, in sStats, in aStats, in zStats, in profile);
            }
            long after = GC.GetAllocatedBytesForCurrentThread();

            Assert.That(after - before, Is.EqualTo(0L), "Steady-state RAPTOR ZoneManager evaluation + Monitor must allocate 0 managed bytes.");
        }

        [Test]
        public void BenchmarkSession_AndBatchDiagnostics_MeasureFrequencyAndRestoreOriginalState()
        {
            GameObject go = Track(new GameObject("RAPTOR_BenchmarkRuntime"));
            RaptorRuntime runtime = go.AddComponent<RaptorRuntime>();
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.zoneSimulation.evaluationIntervalSeconds = 0.05f;
            profile.adaptiveSimulation.fullIntervalSeconds = 0f;
            runtime.SetCustomProfileData(profile);
            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });

            StubZone zActive = new StubZone("Bedroom", Vector3.zero, new Vector3(8f, 4f, 8f)) { ContainsPlayer = true };
            runtime.RegisterZone(zActive);
            var wl = new StubZoneWorkload("BedroomParticle", zActive, withScheduledWorkload: true);
            runtime.RegisterZoneWorkload(wl);

            RaptorBenchmarkSession session = new RaptorBenchmarkSession();
            session.BeginComparison(runtime, sampleFramesPerPhase: 20, warmupOrSettleFrames: 3);

            float t = 0.016f;
            bool finished = false;
            for (int i = 0; i < 60 && !finished; i++)
            {
                runtime.StepManual(t, 0.016f);
                finished = session.RecordFrame(0.016f);
                t += 0.016f;
            }

            Assert.That(finished, Is.True);
            Assert.That(runtime.IsEnabled, Is.True, "Benchmark must restore original runtime enabled state.");
            Assert.That(session.LastReport.IsComplete, Is.True);
            Assert.That(session.LastReport.OnPhase.FrameCount, Is.EqualTo(20));
            Assert.That(session.LastReport.OffPhase.FrameCount, Is.EqualTo(20));
            Assert.That(session.LastReport.OnPhase.TotalWorkloadExecutions, Is.GreaterThan(0));

            // Verify zero-alloc batch queries expose execution counts and frequency
            RaptorZoneDiagnostics[] zBuf = new RaptorZoneDiagnostics[8];
            RaptorZoneWorkloadDiagnostics[] wBuf = new RaptorZoneWorkloadDiagnostics[8];
            RaptorWorkloadDiagnostics[] sBuf = new RaptorWorkloadDiagnostics[8];

            Assert.That(runtime.Zones.GetZoneDiagnosticsBatch(zBuf), Is.EqualTo(1));
            Assert.That(runtime.Zones.GetZoneWorkloadDiagnosticsBatch(wBuf), Is.EqualTo(1));
            Assert.That(wBuf[0].AssignedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(wBuf[0].ExecutionCount, Is.GreaterThan(0));
            Assert.That(runtime.Scheduler.GetActiveWorkloadDiagnosticsBatch(sBuf), Is.GreaterThanOrEqualTo(3));

            RaptorComparisonReport report = session.LastReport;
            string summary = RaptorBenchmarkSession.FormatReport(in report);
            Assert.That(summary, Does.Contain("RAPTOR ON"));
            Assert.That(summary, Does.Contain("RAPTOR OFF"));

            // Cancellation mid-benchmark restores original disabled state too
            runtime.SetEnabled(false);
            session.BeginComparison(runtime, 20, 3);
            Assert.That(runtime.IsEnabled, Is.True);
            session.CancelAndRestore();
            Assert.That(runtime.IsEnabled, Is.False);
        }
    }
}
