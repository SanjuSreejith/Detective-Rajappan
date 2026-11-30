using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace RAPTOR.Integrations.Tests
{
    public sealed class RaptorPhase5AdapterTests
    {
        private readonly List<Object> cleanupObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = cleanupObjects.Count - 1; i >= 0; i--)
            {
                if (cleanupObjects[i] is GameObject go && go != null)
                    Object.DestroyImmediate(go);
            }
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

        private RaptorRuntime CreateRuntime()
        {
            GameObject go = Track(new GameObject("RAPTOR_Phase5AdapterRuntime"));
            RaptorRuntime runtime = go.AddComponent<RaptorRuntime>();
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.zoneSimulation.evaluationIntervalSeconds = 0.05f;
            profile.zoneSimulation.nearbyZoneDistance = 8f;
            profile.zoneSimulation.maxRelevantZoneDistance = 20f;
            profile.zoneSimulation.zoneDowngradeCooldownSeconds = 0.10f;
            profile.cameraOptimization.evaluationIntervalSeconds = 0.05f;
            profile.cameraOptimization.reducedIntervalSeconds = 0.10f;
            profile.cameraOptimization.lightweightIntervalSeconds = 0.25f;
            profile.cameraOptimization.downgradeCooldownSeconds = 0.10f;
            profile.cameraOptimization.allowRenderTextureScaling = true;
            profile.cameraOptimization.reducedResolutionScale = 0.75f;
            profile.cameraOptimization.lightweightResolutionScale = 0.50f;
            runtime.SetCustomProfileData(profile);
            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                hasObserver = true,
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 60f
            });
            return runtime;
        }

        private static void Step(RaptorRuntime runtime, ref float simTime, float dt)
        {
            simTime += dt;
            runtime.StepManual(simTime, dt);
        }

        private RenderTexture CreateTestRT(string name, int w = 512, int h = 512)
        {
            RenderTexture rt = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { name = name };
            rt.Create();
            cleanupObjects.Add(rt);
            return rt;
        }

        [Test]
        public void AllAdapters_MissingTargetsReturnFalse_AndDuplicateRegistrationIsIdempotent()
        {
            RaptorRuntime runtime = CreateRuntime();

            // Missing-target checks must handle missing components cleanly without throwing.
            GameObject emptyGo = Track(new GameObject("EmptyAdapterTargets"));
            Assert.DoesNotThrow(() => emptyGo.AddComponent<RaptorAmbientParticleAdapter>().TryBindAndRegister(runtime));
            Assert.IsFalse(emptyGo.AddComponent<RaptorAmbientAudioAdapter>().TryBindAndRegister(runtime));
            Assert.IsFalse(emptyGo.AddComponent<RaptorAmbientAnimatorAdapter>().TryBindAndRegister(runtime));
            Assert.IsFalse(emptyGo.AddComponent<RaptorFlickeringLightAdapter>().TryBindAndRegister(runtime));
            Assert.IsFalse(emptyGo.AddComponent<RaptorFloatingThoughtAdapter>().TryBindAndRegister(runtime));
            Assert.IsFalse(emptyGo.AddComponent<RaptorHouseholdRoomZoneAdapter>().TryBindAndRegister(runtime));
            Assert.IsFalse(emptyGo.AddComponent<RaptorResidentSafetyAdapter>().TryBindAndRegister(runtime));
            Assert.IsFalse(emptyGo.AddComponent<RaptorSecondaryCameraAdapter>().TryBindAndRegister(runtime));
            Assert.IsFalse(emptyGo.AddComponent<RaptorMirrorAdapter>().TryBindAndRegister(runtime));

            // Valid targets: duplicate TryBindAndRegister must not duplicate entries.
            GameObject zoneGo = Track(new GameObject("DupZone"));
            zoneGo.AddComponent<BoxCollider>();
            zoneGo.AddComponent<HouseholdRoomZone>();
            var zoneAdapter = zoneGo.AddComponent<RaptorHouseholdRoomZoneAdapter>();
            Assert.IsTrue(zoneAdapter.TryBindAndRegister(runtime));
            Assert.IsTrue(zoneAdapter.TryBindAndRegister(runtime));
            Assert.AreEqual(1, runtime.GetDiagnosticsSnapshot().RegisteredZones);

            GameObject audioGo = Track(new GameObject("DupAudio"));
            audioGo.AddComponent<AudioSource>();
            var audioAdapter = audioGo.AddComponent<RaptorAmbientAudioAdapter>();
            Assert.IsTrue(audioAdapter.TryBindAndRegister(runtime));
            Assert.IsTrue(audioAdapter.TryBindAndRegister(runtime));

            GameObject camGo = Track(new GameObject("DupSecCam"));
            Camera cam = camGo.AddComponent<Camera>();
            cam.targetTexture = CreateTestRT("DupCamRT");
            var camAdapter = camGo.AddComponent<RaptorSecondaryCameraAdapter>();
            Assert.IsTrue(camAdapter.TryBindAndRegister(runtime));
            Assert.IsTrue(camAdapter.TryBindAndRegister(runtime));
            Assert.AreEqual(1, runtime.GetDiagnosticsSnapshot().RegisteredCameras);
        }

        [Test]
        public void ParticleAudioAnimator_RepeatedEnableDisableToggle_NeverReCapturesModifiedState()
        {
            RaptorRuntime runtime = CreateRuntime();
            float simTime = 0f;

            GameObject zoneGo = Track(new GameObject("DistantRoomZone"));
            zoneGo.transform.position = new Vector3(60f, 0f, 0f);
            BoxCollider box = zoneGo.AddComponent<BoxCollider>();
            box.size = new Vector3(6f, 4f, 6f);
            zoneGo.AddComponent<HouseholdRoomZone>();
            var zoneAdapter = zoneGo.AddComponent<RaptorHouseholdRoomZoneAdapter>();
            Assert.IsTrue(zoneAdapter.TryBindAndRegister(runtime));

            // ParticleSystem
            GameObject psGo = Track(new GameObject("AmbientPS"));
            psGo.transform.SetParent(zoneGo.transform, false);
            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTimeMultiplier = 40f;
            var psAdapter = psGo.AddComponent<RaptorAmbientParticleAdapter>();
            Assert.IsTrue(psAdapter.TryBindAndRegister(runtime));

            // AudioSource
            GameObject audioGo = Track(new GameObject("AmbientAudio"));
            audioGo.transform.SetParent(zoneGo.transform, false);
            AudioSource audio = audioGo.AddComponent<AudioSource>();
            audio.volume = 0.72f;
            audio.mute = false;
            var audioAdapter = audioGo.AddComponent<RaptorAmbientAudioAdapter>();
            Assert.IsTrue(audioAdapter.TryBindAndRegister(runtime));

            // Animator
            GameObject animGo = Track(new GameObject("AmbientAnimator"));
            animGo.transform.SetParent(zoneGo.transform, false);
            Animator animator = animGo.AddComponent<Animator>();
            animator.enabled = true;
            animator.speed = 1.25f;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var animAdapter = animGo.AddComponent<RaptorAmbientAnimatorAdapter>();
            Assert.IsTrue(animAdapter.TryBindAndRegister(runtime));

            for (int cycle = 0; cycle < 3; cycle++)
            {
                runtime.SetEnabled(true);
                for (int i = 0; i < 12; i++)
                    Step(runtime, ref simTime, 0.05f);

                Assert.IsFalse(ps.emission.enabled, $"Cycle {cycle}: particle emission should disable in Dormant distant zone.");
                Assert.Less(audio.volume, 0.72f, $"Cycle {cycle}: audio volume should scale down in distant zone.");
                Assert.IsFalse(animator.enabled, $"Cycle {cycle}: animator should disable in Dormant distant zone.");
                Assert.AreEqual(AnimatorCullingMode.CullCompletely, animator.cullingMode);

                runtime.SetEnabled(false);
                Assert.IsTrue(ps.emission.enabled);
                Assert.AreEqual(40f, ps.emission.rateOverTimeMultiplier, 0.01f);
                Assert.AreEqual(0.72f, audio.volume, 0.001f);
                Assert.IsFalse(audio.mute);
                Assert.IsTrue(animator.enabled);
                Assert.AreEqual(1.25f, animator.speed, 0.001f);
                Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, animator.cullingMode);
            }
        }

        [Test]
        public void SecondaryCameraAndMirrorAdapters_SwappedOrDestroyedTargets_RestoreAndPruneSafely()
        {
            RaptorRuntime runtime = CreateRuntime();
            float simTime = 0f;

            GameObject camAGo = Track(new GameObject("SecCamA"));
            camAGo.transform.position = new Vector3(0f, 0f, 35f);
            Camera camA = camAGo.AddComponent<Camera>();
            RenderTexture rtA = CreateTestRT("RtA", 512, 512);
            camA.targetTexture = rtA;
            camA.enabled = true;

            GameObject camBGo = Track(new GameObject("SecCamB"));
            camBGo.transform.position = new Vector3(0f, 0f, 40f);
            Camera camB = camBGo.AddComponent<Camera>();
            RenderTexture rtB = CreateTestRT("RtB", 512, 512);
            camB.targetTexture = rtB;
            camB.enabled = true;

            GameObject hostGo = Track(new GameObject("SecCamAdapterHost"));
            var adapter = hostGo.AddComponent<RaptorSecondaryCameraAdapter>();
            adapter.SetCamera(camA);
            Assert.IsTrue(adapter.TryBindAndRegister(runtime));

            for (int i = 0; i < 12; i++)
                Step(runtime, ref simTime, 0.05f);

            // Switching to camB must restore camA cleanly first.
            adapter.SetCamera(camB);
            Assert.IsTrue(camA.enabled);
            Assert.AreSame(rtA, camA.targetTexture);

            for (int i = 0; i < 12; i++)
                Step(runtime, ref simTime, 0.05f);

            // Destroying camB while registered must not throw during runtime step.
            Object.DestroyImmediate(camBGo);
            Assert.DoesNotThrow(() =>
            {
                Step(runtime, ref simTime, 0.05f);
                Step(runtime, ref simTime, 0.05f);
            });

            // Multiple mirror workloads with ForceFull on one of them.
            GameObject mirror1Go = Track(new GameObject("Mirror1"));
            mirror1Go.transform.position = new Vector3(0f, 0f, 45f);
            Camera mCam1 = mirror1Go.AddComponent<Camera>();
            RenderTexture mRt1 = CreateTestRT("MirrorRT1", 512, 512);
            mCam1.targetTexture = mRt1;
            MirrorCamera mc1 = mirror1Go.AddComponent<MirrorCamera>();
            var mAdapter1 = mirror1Go.AddComponent<RaptorMirrorAdapter>();
            mAdapter1.SetMirrorReferences(mc1, mCam1);
            Assert.IsTrue(mAdapter1.TryBindAndRegister(runtime));

            GameObject mirror2Go = Track(new GameObject("Mirror2_ForceFull"));
            mirror2Go.transform.position = new Vector3(0f, 0f, 45f);
            Camera mCam2 = mirror2Go.AddComponent<Camera>();
            RenderTexture mRt2 = CreateTestRT("MirrorRT2", 512, 512);
            mCam2.targetTexture = mRt2;
            MirrorCamera mc2 = mirror2Go.AddComponent<MirrorCamera>();
            var mAdapter2 = mirror2Go.AddComponent<RaptorMirrorAdapter>();
            mAdapter2.SetMirrorReferences(mc2, mCam2);
            mAdapter2.ForceFullExecution = true;
            Assert.IsTrue(mAdapter2.TryBindAndRegister(runtime));

            for (int i = 0; i < 12; i++)
                Step(runtime, ref simTime, 0.05f);

            // ForceFull mirror keeps original RT, throttled mirror restores on disable.
            Assert.AreSame(mRt2, mCam2.targetTexture);
            runtime.SetEnabled(false);
            Assert.AreSame(mRt1, mCam1.targetTexture);
            Assert.AreSame(mRt2, mCam2.targetTexture);
            Assert.IsTrue(mCam1.enabled);
            Assert.IsTrue(mCam2.enabled);
        }

        [Test]
        public void DestroyedZoneAdapter_PrunesCleanlyWithoutErrors()
        {
            RaptorRuntime runtime = CreateRuntime();
            float simTime = 0f;

            GameObject zone1Go = Track(new GameObject("Zone1"));
            zone1Go.transform.position = new Vector3(30f, 0f, 0f);
            zone1Go.AddComponent<BoxCollider>();
            zone1Go.AddComponent<HouseholdRoomZone>();
            var z1 = zone1Go.AddComponent<RaptorHouseholdRoomZoneAdapter>();
            Assert.IsTrue(z1.TryBindAndRegister(runtime));

            GameObject zone2Go = Track(new GameObject("Zone2"));
            zone2Go.transform.position = new Vector3(50f, 0f, 0f);
            zone2Go.AddComponent<BoxCollider>();
            zone2Go.AddComponent<HouseholdRoomZone>();
            var z2 = zone2Go.AddComponent<RaptorHouseholdRoomZoneAdapter>();
            Assert.IsTrue(z2.TryBindAndRegister(runtime));

            Step(runtime, ref simTime, 0.05f);
            Assert.AreEqual(2, runtime.GetDiagnosticsSnapshot().RegisteredZones);

            Object.DestroyImmediate(zone1Go);
            Assert.DoesNotThrow(() => Step(runtime, ref simTime, 0.05f));
            Assert.AreEqual(1, runtime.GetDiagnosticsSnapshot().RegisteredZones);
        }
    }
}
