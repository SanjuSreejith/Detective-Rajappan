using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace RAPTOR.Integrations.Tests
{
    public sealed class RaptorPhase4AdapterTests
    {
        private readonly List<Object> cleanupObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            // Destroy GameObjects/Cameras first so RenderTextures are never released while still bound as Camera.targetTexture.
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

        private static RaptorRuntime CreateRuntime(List<Object> tracker)
        {
            GameObject go = new GameObject("RAPTOR_Phase4AdapterRuntime");
            tracker.Add(go);
            RaptorRuntime runtime = go.AddComponent<RaptorRuntime>();
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.zoneSimulation.evaluationIntervalSeconds = 0.05f;
            profile.zoneSimulation.nearbyZoneDistance = 10f;
            profile.cameraOptimization.evaluationIntervalSeconds = 0.05f;
            profile.cameraOptimization.reducedIntervalSeconds = 0.10f;
            profile.cameraOptimization.lightweightIntervalSeconds = 0.25f;
            profile.cameraOptimization.downgradeCooldownSeconds = 0.20f;
            profile.cameraOptimization.allowRenderTextureScaling = true;
            profile.cameraOptimization.reducedResolutionScale = 0.75f;
            profile.cameraOptimization.lightweightResolutionScale = 0.50f;
            runtime.SetCustomProfileData(profile);
            return runtime;
        }

        private RenderTexture CreateTestRT(string name, int w = 512, int h = 512)
        {
            RenderTexture rt = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { name = name };
            rt.Create();
            cleanupObjects.Add(rt);
            return rt;
        }

        [Test]
        public void SecondaryCameraAdapter_ProtectsPrimaryCamera_AndRestoresScaledRTAndOriginalEnabledState()
        {
            RaptorRuntime runtime = CreateRuntime(cleanupObjects);
            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });

            // 1. Primary camera guard (MainCamera tag even if placed far away)
            GameObject primaryGo = Track(new GameObject("MainCamera"));
            primaryGo.tag = "MainCamera";
            primaryGo.transform.position = new Vector3(0f, 0f, 60f);
            Camera primaryCam = primaryGo.AddComponent<Camera>();
            primaryCam.targetTexture = CreateTestRT("UnusedRT");
            RaptorSecondaryCameraAdapter primaryAdapter = primaryGo.AddComponent<RaptorSecondaryCameraAdapter>();
            primaryAdapter.TryBindAndRegister(runtime);

            // 2. Valid distant secondary RT camera
            GameObject secGo = Track(new GameObject("SecurityFeedCam"));
            secGo.transform.position = new Vector3(0f, 0f, 15f);
            Camera secCam = secGo.AddComponent<Camera>();
            RenderTexture origRt = CreateTestRT("SecurityRT", 512, 512);
            secCam.targetTexture = origRt;
            RaptorSecondaryCameraAdapter secAdapter = secGo.AddComponent<RaptorSecondaryCameraAdapter>();
            secAdapter.TryBindAndRegister(runtime);

            // 3. Designer-disabled secondary camera must remain disabled
            GameObject disabledGo = Track(new GameObject("DisabledSecCam"));
            disabledGo.transform.position = new Vector3(0f, 0f, 2f);
            Camera disabledCam = disabledGo.AddComponent<Camera>();
            disabledCam.targetTexture = CreateTestRT("DisabledRT");
            disabledCam.enabled = false;
            RaptorSecondaryCameraAdapter disabledAdapter = disabledGo.AddComponent<RaptorSecondaryCameraAdapter>();
            disabledAdapter.TryBindAndRegister(runtime);

            runtime.StepManual(1.0f, 0.016f);

            Assert.That(primaryAdapter.CurrentTier, Is.EqualTo(RaptorSimulationTier.Full));
            Assert.That(primaryCam.enabled, Is.True, "MainCamera must never be disabled.");

            Assert.That(secAdapter.CurrentTier, Is.EqualTo(RaptorSimulationTier.Reduced));
            Assert.That(secCam.enabled, Is.False, "Reduced secondary camera delegates rendering to scheduled manual Render().");
            Assert.That(secCam.targetTexture, Is.Not.Null);
            Assert.That(secCam.targetTexture.width, Is.LessThan(512), "RT should scale down safely in Reduced tier.");
            Assert.That(origRt.width, Is.EqualTo(512), "Original RT asset dimensions must never be mutated.");

            Assert.That(disabledCam.enabled, Is.False, "Designer-disabled camera must never be enabled by RAPTOR.");

            // Tick scheduler to trigger scheduled manual Render()
            runtime.StepManual(1.15f, 0.016f);
            Assert.That(secAdapter.ScheduledRenderCalls, Is.GreaterThanOrEqualTo(1));

            // Kill switch must restore exact original camera state & original RenderTexture reference
            runtime.SetEnabled(false);
            Assert.That(secCam.enabled, Is.True);
            Assert.That(secCam.targetTexture, Is.SameAs(origRt));
            Assert.That(disabledCam.enabled, Is.False);
            Assert.That(primaryCam.enabled, Is.True);
        }

        [Test]
        public void MirrorAdapter_ProtectsCloseFrontViewer_ThrottlesDistantOrBehindMirror_AndSupportsMultipleMirrors()
        {
            RaptorRuntime runtime = CreateRuntime(cleanupObjects);

            GameObject mainCamGo = Track(new GameObject("PlayerMainCam"));
            mainCamGo.tag = "MainCamera";
            Camera viewerCam = mainCamGo.AddComponent<Camera>();

            // Mirror 1: Close & facing viewer -> must remain Full (nearMirrorFullDistance = 4.5m)
            GameObject mirrorPlane1 = Track(new GameObject("MirrorQuad1"));
            mirrorPlane1.transform.position = new Vector3(0f, 1.5f, 3f);
            mirrorPlane1.transform.rotation = Quaternion.identity; // Quad faces -forward = (0,0,-1), facing origin (0,0,0)!
            GameObject mirrorCamGo1 = Track(new GameObject("MirrorCam1"));
            mirrorCamGo1.transform.SetParent(mirrorPlane1.transform, false);
            Camera mCam1 = mirrorCamGo1.AddComponent<Camera>();
            RenderTexture mRt1 = CreateTestRT("MirrorRT1", 512, 512);
            mCam1.targetTexture = mRt1;
            MirrorCamera mirrorScript1 = mirrorCamGo1.AddComponent<MirrorCamera>();
            mirrorScript1.mirrorPlane = mirrorPlane1.transform;
            mirrorScript1.mainCamera = viewerCam;
            RaptorMirrorAdapter mirrorAdapter1 = mirrorCamGo1.AddComponent<RaptorMirrorAdapter>();
            mirrorAdapter1.SetMirrorReferences(mirrorScript1, mCam1, null, null);

            // Mirror 2: Far & facing away -> throttled or dormant
            GameObject mirrorPlane2 = Track(new GameObject("MirrorQuad2"));
            mirrorPlane2.transform.position = new Vector3(0f, 1.5f, 45f);
            mirrorPlane2.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // Facing away from origin
            GameObject mirrorCamGo2 = Track(new GameObject("MirrorCam2"));
            mirrorCamGo2.transform.SetParent(mirrorPlane2.transform, false);
            Camera mCam2 = mirrorCamGo2.AddComponent<Camera>();
            RenderTexture mRt2 = CreateTestRT("MirrorRT2", 512, 512);
            mCam2.targetTexture = mRt2;
            MirrorCamera mirrorScript2 = mirrorCamGo2.AddComponent<MirrorCamera>();
            mirrorScript2.mirrorPlane = mirrorPlane2.transform;
            mirrorScript2.mainCamera = viewerCam;
            RaptorMirrorAdapter mirrorAdapter2 = mirrorCamGo2.AddComponent<RaptorMirrorAdapter>();
            mirrorAdapter2.SetMirrorReferences(mirrorScript2, mCam2, null, null);

            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });

            mirrorAdapter1.TryBindAndRegister(runtime);
            mirrorAdapter2.TryBindAndRegister(runtime);

            runtime.StepManual(1.0f, 0.016f);
            Assert.That(mirrorAdapter1.CurrentTier, Is.EqualTo(RaptorSimulationTier.Full), "Close player mirror must remain Full for reflection correctness.");
            Assert.That(mCam1.enabled, Is.True);
            Assert.That(mCam1.targetTexture, Is.SameAs(mRt1));

            Assert.That(mirrorAdapter2.CurrentTier, Is.EqualTo(RaptorSimulationTier.Dormant), "Distant back-facing mirror should suspend safely.");
            Assert.That(mCam2.enabled, Is.False);

            // Walk viewer far away from Mirror 1 -> after cooldown Mirror 1 throttles cleanly
            viewerCam.transform.position = new Vector3(0f, 1.5f, -15f);
            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = viewerCam.transform.position,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });
            runtime.StepManual(1.4f, 0.016f);
            Assert.That(mirrorAdapter1.CurrentTier, Is.Not.EqualTo(RaptorSimulationTier.Full));

            // Kill switch restores both mirrors & RTs cleanly
            runtime.SetEnabled(false);
            Assert.That(mCam1.enabled, Is.True);
            Assert.That(mCam2.enabled, Is.True);
            Assert.That(mCam1.targetTexture, Is.SameAs(mRt1));
            Assert.That(mCam2.targetTexture, Is.SameAs(mRt2));
        }

        [Test]
        public void MirrorAdapter_RespectsMirrorTriggerBaselineWithoutForcingOffMirrorActive()
        {
            RaptorRuntime runtime = CreateRuntime(cleanupObjects);
            GameObject mainCamGo = Track(new GameObject("PlayerMainCam"));
            mainCamGo.tag = "MainCamera";
            Camera viewerCam = mainCamGo.AddComponent<Camera>();

            Material probeMat = Track(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            Material rtMat = Track(new Material(Shader.Find("Universal Render Pipeline/Lit")));

            GameObject quad = Track(new GameObject("TriggeredMirrorQuad"));
            quad.transform.position = new Vector3(0f, 1f, 3f);
            MeshRenderer mr = quad.AddComponent<MeshRenderer>();
            mr.sharedMaterial = probeMat;

            GameObject camGo = Track(new GameObject("TriggeredMirrorCam"));
            camGo.transform.SetParent(quad.transform, false);
            Camera mCam = camGo.AddComponent<Camera>();
            mCam.targetTexture = CreateTestRT("TrigRT", 256, 256);
            mCam.enabled = false; // Trigger keeps mirror disabled when player outside trigger
            MirrorCamera mc = camGo.AddComponent<MirrorCamera>();
            mc.mirrorPlane = quad.transform;
            mc.mainCamera = viewerCam;

            MirrorTrigger trig = quad.AddComponent<MirrorTrigger>();
            trig.mirrorCamera = mCam;
            trig.mirrorRenderer = mr;
            trig.reflectionProbeMaterial = probeMat;
            trig.renderTextureMaterial = rtMat;

            RaptorMirrorAdapter adapter = camGo.AddComponent<RaptorMirrorAdapter>();
            adapter.SetMirrorReferences(mc, mCam, mr, trig);

            runtime.SetManualObserver(new RaptorPerceptualObserver
            {
                position = Vector3.zero,
                forward = Vector3.forward,
                fieldOfViewDegrees = 90f,
                hasObserver = true
            });
            adapter.TryBindAndRegister(runtime);
            runtime.StepManual(1.0f, 0.016f);

            Assert.That(mCam.enabled, Is.False, "RAPTOR must never force on a MirrorTrigger-suppressed camera.");
            runtime.SetEnabled(false);
            Assert.That(mCam.enabled, Is.False);
        }
    }
}
