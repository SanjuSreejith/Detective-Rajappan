using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace RAPTOR.Integrations.Tests
{
    public sealed class RaptorPhase3AdapterTests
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

        private static RaptorRuntime CreateRuntime(List<Object> tracker, RaptorProfilePreset preset = RaptorProfilePreset.Balanced)
        {
            GameObject go = new GameObject("RAPTOR_TestRuntime");
            tracker.Add(go);
            RaptorRuntime runtime = go.AddComponent<RaptorRuntime>();
            RaptorProfileData profile = RaptorProfileData.CreatePreset(preset);
            profile.zoneSimulation.evaluationIntervalSeconds = 0.05f;
            profile.zoneSimulation.nearbyZoneDistance = 8f;
            profile.adaptiveSimulation.dormantEventDrivenOnly = true;
            profile.adaptiveSimulation.downgradeCooldownSeconds = 0.2f;
            runtime.SetCustomProfileData(profile);
            return runtime;
        }

        [Test]
        public void HouseholdRoomZoneAdapter_WrapsZoneAndRespectsBoundsAndPuzzleLockWithoutAlteringRoom()
        {
            RaptorRuntime runtime = CreateRuntime(cleanupObjects);
            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });

            GameObject hallGo = Track(new GameObject("Hall"));
            hallGo.transform.position = Vector3.zero;
            BoxCollider hallCol = hallGo.AddComponent<BoxCollider>();
            hallCol.isTrigger = true;
            hallCol.size = new Vector3(6f, 4f, 6f);
            HouseholdRoomZone hallRoom = hallGo.AddComponent<HouseholdRoomZone>();
            hallRoom.roomName = "Hall";
            hallRoom.privacy = HouseholdRoomZone.PrivacyLevel.CommonArea;
            RaptorHouseholdRoomZoneAdapter hallAdapter = hallGo.AddComponent<RaptorHouseholdRoomZoneAdapter>();

            GameObject studyGo = Track(new GameObject("Study"));
            studyGo.transform.position = new Vector3(40f, 0f, 0f);
            BoxCollider studyCol = studyGo.AddComponent<BoxCollider>();
            studyCol.isTrigger = true;
            studyCol.size = new Vector3(6f, 4f, 6f);
            HouseholdRoomZone studyRoom = studyGo.AddComponent<HouseholdRoomZone>();
            studyRoom.roomName = "Study";
            studyRoom.privacy = HouseholdRoomZone.PrivacyLevel.Restricted;
            RaptorHouseholdRoomZoneAdapter studyAdapter = studyGo.AddComponent<RaptorHouseholdRoomZoneAdapter>();

            hallAdapter.TryBindAndRegister(runtime);
            studyAdapter.TryBindAndRegister(runtime);

            runtime.StepManual(1.0f, 0.016f);
            Assert.That(hallAdapter.CurrentState, Is.EqualTo(RaptorZoneRelevanceState.Current));
            Assert.That(hallAdapter.RecommendedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(studyAdapter.CurrentState, Is.EqualTo(RaptorZoneRelevanceState.Distant));
            Assert.That(studyAdapter.RecommendedTier, Is.EqualTo(RaptorSimulationTier.Dormant));
            Assert.That(studyCol.enabled, Is.True, "Room collider must never be disabled.");
            Assert.That(studyGo.activeSelf, Is.True, "Room GameObject must never be deactivated.");

            // Connected room pre-warming
            hallAdapter.SetConnectedZones(new[] { studyAdapter });
            runtime.StepManual(1.2f, 0.016f);
            Assert.That(studyAdapter.CurrentState, Is.EqualTo(RaptorZoneRelevanceState.Connected));
            Assert.That(studyAdapter.RecommendedTier, Is.EqualTo(RaptorSimulationTier.Reduced));

            // Disconnected + Puzzle lock forces Full safety override
            hallAdapter.SetConnectedZones(null);
            studyRoom.SetPuzzleInteractionsLocked(true);
            runtime.StepManual(1.4f, 0.016f);
            Assert.That(studyAdapter.ForceFullZone, Is.True);
            Assert.That(studyAdapter.RecommendedTier, Is.EqualTo(RaptorSimulationTier.Full));
        }

        [Test]
        public void AmbientParticleAndFlickeringLightAdapters_ScaleAndRestoreOriginalStateOnRaptorDisable()
        {
            RaptorRuntime runtime = CreateRuntime(cleanupObjects);
            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });

            // Distant room holding decorative ParticleSystem and FlickeringLight
            GameObject roomGo = Track(new GameObject("DistantRoom"));
            roomGo.transform.position = new Vector3(0f, 0f, 50f);
            BoxCollider col = roomGo.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(5f, 3f, 5f);
            roomGo.AddComponent<HouseholdRoomZone>().roomName = "Attic";
            RaptorHouseholdRoomZoneAdapter zoneAdapter = roomGo.AddComponent<RaptorHouseholdRoomZoneAdapter>();

            GameObject fxGo = Track(new GameObject("DustMotes"));
            fxGo.transform.SetParent(roomGo.transform, false);
            ParticleSystem ps = fxGo.AddComponent<ParticleSystem>();
            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTimeMultiplier = 10f;
            RaptorAmbientParticleAdapter particleAdapter = fxGo.AddComponent<RaptorAmbientParticleAdapter>();

            GameObject lampGo = Track(new GameObject("OilLamp"));
            lampGo.transform.SetParent(roomGo.transform, false);
            Light lampLight = lampGo.AddComponent<Light>();
            lampLight.enabled = true;
            lampLight.intensity = 1.25f;
            FlickeringLight flicker = lampGo.AddComponent<FlickeringLight>();
            flicker.targetLight = lampLight;
            flicker.enabled = true;
            RaptorFlickeringLightAdapter lightAdapter = lampGo.AddComponent<RaptorFlickeringLightAdapter>();

            Assert.That(zoneAdapter.TryBindAndRegister(runtime), Is.True);
            Assert.That(particleAdapter.TryBindAndRegister(runtime), Is.True);
            Assert.That(lightAdapter.TryBindAndRegister(runtime), Is.True);

            runtime.StepManual(1.0f, 0.016f);
            Assert.That(particleAdapter.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Dormant));
            Assert.That(ps.emission.enabled, Is.False);
            Assert.That(lightAdapter.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Dormant));
            Assert.That(flicker.enabled, Is.False);
            Assert.That(lampLight.enabled, Is.True, "Light.enabled must stay preserved so interactive LightSwitch is unaffected.");

            // Disabling RAPTOR restores both decorative systems cleanly
            runtime.SetEnabled(false);
            Assert.That(ps.emission.enabled, Is.True);
            Assert.That(ps.emission.rateOverTimeMultiplier, Is.EqualTo(10f).Within(0.01f));
            Assert.That(flicker.enabled, Is.True);
            Assert.That(lampLight.intensity, Is.EqualTo(1.25f).Within(0.01f));
            Assert.That(lampLight.enabled, Is.True);
        }

        [Test]
        public void ResidentSafetyAdapter_ForcesFullDuringAlertStatesAndNeverModifiesCoreAI()
        {
            RaptorRuntime runtime = CreateRuntime(cleanupObjects);
            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });

            GameObject npcGo = Track(new GameObject("HouseholdResident"));
            npcGo.transform.position = new Vector3(0f, 0f, -60f);
            npcGo.AddComponent<NavMeshAgent>();
            HouseholdResidentAI resident = npcGo.AddComponent<HouseholdResidentAI>();
            RaptorResidentSafetyAdapter safetyAdapter = npcGo.AddComponent<RaptorResidentSafetyAdapter>();

            Assert.That(safetyAdapter.TryBindAndRegister(runtime), Is.True);

            // Peaceful Routine in distant unattached spot -> adapter telemetry allows Dormant without disabling resident
            resident.state = HouseholdResidentAI.ResidentState.Routine;
            resident.suspicion = 0f;
            resident.playerDetected = false;
            Assert.That(safetyAdapter.ForceFullSimulation, Is.False);
            Assert.That(resident.enabled, Is.True);

            runtime.StepManual(1.0f, 0.016f);
            Assert.That(safetyAdapter.CurrentAssignedTier, Is.EqualTo(RaptorSimulationTier.Dormant));
            Assert.That(resident.enabled, Is.True, "Resident AI component must never be disabled.");

            // Encounter states immediately force Full simulation on the next adaptive evaluation tick
            resident.state = HouseholdResidentAI.ResidentState.Confronting;
            Assert.That(safetyAdapter.ForceFullSimulation, Is.True);
            runtime.StepManual(1.15f, 0.016f);
            Assert.That(safetyAdapter.CurrentAssignedTier, Is.EqualTo(RaptorSimulationTier.Full));

            resident.state = HouseholdResidentAI.ResidentState.CaughtPlayer;
            Assert.That(safetyAdapter.ForceFullSimulation, Is.True);
            Assert.That(safetyAdapter.IsInActiveInteraction, Is.True);

            resident.state = HouseholdResidentAI.ResidentState.Conscious;
            Assert.That(safetyAdapter.ForceFullSimulation, Is.True);
        }

        [Test]
        public void AmbientAudioAndAnimatorAdapters_ScalePauseAndRestoreOnDisable()
        {
            RaptorRuntime runtime = CreateRuntime(cleanupObjects);
            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });

            GameObject roomGo = Track(new GameObject("DistantParlor"));
            roomGo.transform.position = new Vector3(0f, 0f, -50f);
            BoxCollider col = roomGo.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(5f, 3f, 5f);
            roomGo.AddComponent<HouseholdRoomZone>().roomName = "Parlor";
            RaptorHouseholdRoomZoneAdapter zoneAdapter = roomGo.AddComponent<RaptorHouseholdRoomZoneAdapter>();

            GameObject clockGo = Track(new GameObject("GrandfatherClock"));
            clockGo.transform.SetParent(roomGo.transform, false);
            AudioSource tickAudio = clockGo.AddComponent<AudioSource>();
            tickAudio.enabled = true;
            tickAudio.volume = 0.75f;
            tickAudio.mute = false;
            RaptorAmbientAudioAdapter audioAdapter = clockGo.AddComponent<RaptorAmbientAudioAdapter>();

            Animator clockAnim = clockGo.AddComponent<Animator>();
            clockAnim.enabled = true;
            clockAnim.speed = 1.2f;
            clockAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            RaptorAmbientAnimatorAdapter animAdapter = clockGo.AddComponent<RaptorAmbientAnimatorAdapter>();

            Assert.That(zoneAdapter.TryBindAndRegister(runtime), Is.True);
            Assert.That(audioAdapter.TryBindAndRegister(runtime), Is.True);
            Assert.That(animAdapter.TryBindAndRegister(runtime), Is.True);

            runtime.StepManual(1.0f, 0.016f);
            Assert.That(audioAdapter.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Dormant));
            Assert.That(tickAudio.volume, Is.EqualTo(0f).Within(0.001f));
            Assert.That(animAdapter.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Dormant));
            Assert.That(clockAnim.enabled, Is.False);

            // Safety override forces Full immediately
            audioAdapter.ForceFullExecution = true;
            animAdapter.ForceFullExecution = true;
            runtime.StepManual(1.2f, 0.016f);
            Assert.That(audioAdapter.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(tickAudio.volume, Is.EqualTo(0.75f).Within(0.001f));
            Assert.That(animAdapter.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(clockAnim.enabled, Is.True);
            Assert.That(clockAnim.speed, Is.EqualTo(1.2f).Within(0.001f));
            Assert.That(clockAnim.cullingMode, Is.EqualTo(AnimatorCullingMode.AlwaysAnimate));

            // Return to Dormant, then verify RAPTOR disable restores everything cleanly
            audioAdapter.ForceFullExecution = false;
            animAdapter.ForceFullExecution = false;
            runtime.StepManual(1.4f, 0.016f);
            Assert.That(tickAudio.volume, Is.EqualTo(0f).Within(0.001f));
            Assert.That(clockAnim.enabled, Is.False);

            runtime.SetEnabled(false);
            Assert.That(tickAudio.volume, Is.EqualTo(0.75f).Within(0.001f));
            Assert.That(clockAnim.enabled, Is.True);
            Assert.That(clockAnim.speed, Is.EqualTo(1.2f).Within(0.001f));
            Assert.That(clockAnim.cullingMode, Is.EqualTo(AnimatorCullingMode.AlwaysAnimate));
        }

        [Test]
        public void FloatingThoughtAdapter_RespectsSafetyOverrideAndRestoresOriginalState()
        {
            RaptorRuntime runtime = CreateRuntime(cleanupObjects);
            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });

            GameObject roomGo = Track(new GameObject("Bedroom"));
            roomGo.transform.position = new Vector3(0f, 0f, -60f);
            BoxCollider col = roomGo.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(6f, 4f, 6f);
            HouseholdRoomZone room = roomGo.AddComponent<HouseholdRoomZone>();
            room.roomName = "Bedroom";
            RaptorHouseholdRoomZoneAdapter zoneAdapter = roomGo.AddComponent<RaptorHouseholdRoomZoneAdapter>();

            GameObject npcGo = Track(new GameObject("Maid"));
            npcGo.transform.SetParent(roomGo.transform, false);
            npcGo.AddComponent<NavMeshAgent>();
            HouseholdResidentAI resident = npcGo.AddComponent<HouseholdResidentAI>();
            resident.state = HouseholdResidentAI.ResidentState.Routine;
            RaptorResidentSafetyAdapter safety = npcGo.AddComponent<RaptorResidentSafetyAdapter>();

            GameObject bubbleGo = Track(new GameObject("ThoughtBubble"));
            bubbleGo.transform.SetParent(npcGo.transform, false);
            bubbleGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            FloatingThought thought = bubbleGo.AddComponent<FloatingThought>();
            thought.enabled = true;
            RaptorFloatingThoughtAdapter thoughtAdapter = bubbleGo.AddComponent<RaptorFloatingThoughtAdapter>();

            Assert.That(zoneAdapter.TryBindAndRegister(runtime), Is.True);
            Assert.That(safety.TryBindAndRegister(runtime), Is.True);
            Assert.That(thoughtAdapter.TryBindAndRegister(runtime), Is.True);

            runtime.StepManual(1.0f, 0.016f);
            Assert.That(thoughtAdapter.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Dormant));
            Assert.That(thought.enabled, Is.False);

            // Resident alert state overrides FloatingThought via linked ResidentSafetyAdapter
            resident.state = HouseholdResidentAI.ResidentState.Investigating;
            runtime.StepManual(1.2f, 0.016f);
            Assert.That(thoughtAdapter.ForceFullExecution, Is.True);
            Assert.That(thoughtAdapter.LastAppliedTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(thought.enabled, Is.True);

            // Return to Routine -> back to Dormant, then RAPTOR disable restores thought state
            resident.state = HouseholdResidentAI.ResidentState.Routine;
            resident.suspicion = 0f;
            resident.hasLastSeenPosition = false;
            runtime.StepManual(1.4f, 0.016f);
            Assert.That(thought.enabled, Is.False);

            runtime.SetEnabled(false);
            Assert.That(thought.enabled, Is.True);
            Assert.That(bubbleGo.transform.localPosition, Is.EqualTo(new Vector3(0f, 2.2f, 0f)));
        }
    }
}
