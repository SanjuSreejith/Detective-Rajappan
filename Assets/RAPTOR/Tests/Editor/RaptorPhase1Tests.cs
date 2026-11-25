using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEditor.Compilation;
using UnityEngine;

namespace RAPTOR.Tests
{
    public sealed class RaptorPhase1Tests
    {
        private readonly List<UnityEngine.Object> cleanupObjects = new List<UnityEngine.Object>();

        private sealed class FakeTimeProvider : IRaptorTimeProvider
        {
            public long NowTicks;
            public bool IsHighResolution => true;

            public long GetTimestamp() => NowTicks;

            public double TicksToMilliseconds(long deltaTicks)
            {
                return deltaTicks <= 0L ? 0.0 : deltaTicks / 10000.0; // 10,000 ticks = 1 ms
            }

            public void AdvanceMs(double ms)
            {
                NowTicks += (long)(ms * 10000.0);
            }
        }

        private sealed class RecordingWorkload : IRaptorWorkload
        {
            public string WorkloadName { get; }
            public int ExecutionCount;
            public float LastElapsed;
            public double SimulatedCostMs;
            public Action<RecordingWorkload> OnExecute;
            private readonly FakeTimeProvider fakeClock;
            private readonly List<string> orderLog;

            public RecordingWorkload(
                string name,
                FakeTimeProvider clock = null,
                double costMs = 0.0,
                List<string> log = null)
            {
                WorkloadName = name;
                fakeClock = clock;
                SimulatedCostMs = costMs;
                orderLog = log;
            }

            public void ExecuteWorkload(float elapsedSinceLastRun)
            {
                ExecutionCount++;
                LastElapsed = elapsedSinceLastRun;
                orderLog?.Add(WorkloadName);

                if (fakeClock != null && SimulatedCostMs > 0.0)
                    fakeClock.AdvanceMs(SimulatedCostMs);

                OnExecute?.Invoke(this);
            }
        }

        private sealed class SpyManagedSystem : IRaptorManagedSystem, IRaptorRestorable
        {
            public string SystemName { get; }
            public int EnabledCalls;
            public int DisabledCalls;
            public int RestoreCalls;

            public SpyManagedSystem(string name)
            {
                SystemName = name;
            }

            public void OnRaptorEnabled() => EnabledCalls++;
            public void OnRaptorDisabled() => DisabledCalls++;
            public void RestoreManagedState() => RestoreCalls++;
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
        public void AssemblyBoundaries_RuntimeIsIndependentAndReferencedByGameAssembly()
        {
            UnityEditor.Compilation.Assembly[] playerAssemblies =
                CompilationPipeline.GetAssemblies(AssembliesType.Player);

            UnityEditor.Compilation.Assembly raptorRuntime = null;
            UnityEditor.Compilation.Assembly gameAssembly = null;

            foreach (var asm in playerAssemblies)
            {
                if (asm.name == "RAPTOR.Runtime")
                    raptorRuntime = asm;
                else if (asm.name == "Assembly-CSharp")
                    gameAssembly = asm;
            }

            Assert.That(raptorRuntime, Is.Not.Null, "RAPTOR.Runtime assembly was not found in player compilation graph.");
            Assert.That(gameAssembly, Is.Not.Null, "Assembly-CSharp was not found in player compilation graph.");

            bool raptorDependsOnGame = false;
            foreach (var dep in raptorRuntime.assemblyReferences)
            {
                if (dep.name == "Assembly-CSharp" || dep.name == "Assembly-CSharp-Editor")
                    raptorDependsOnGame = true;
            }
            Assert.That(raptorDependsOnGame, Is.False, "RAPTOR.Runtime must not reference Assembly-CSharp.");

            bool gameReferencesRaptor = false;
            foreach (var dep in gameAssembly.assemblyReferences)
            {
                if (dep.name == "RAPTOR.Runtime")
                    gameReferencesRaptor = true;
            }
            Assert.That(gameReferencesRaptor, Is.True, "Assembly-CSharp must reference autoReferenced RAPTOR.Runtime without circular dependencies.");
        }

        [Test]
        public void ProfilePresets_ValidateAndClampInvalidSettings()
        {
            RaptorProfile profile = Track(ScriptableObject.CreateInstance<RaptorProfile>());

            RaptorProfileData badData = new RaptorProfileData
            {
                preset = RaptorProfilePreset.Custom,
                targetFrameTimeMs = -5f,
                softExecutionBudgetMs = float.NaN,
                maxWorkloadsPerFrame = -10,
                diagnosticsWindowSize = 2
            };

            profile.SetData(badData);
            RaptorProfileData sanitized = profile.Settings;

            Assert.That(sanitized.targetFrameTimeMs, Is.EqualTo(16.667f).Within(0.01f));
            Assert.That(sanitized.softExecutionBudgetMs, Is.EqualTo(0f));
            Assert.That(sanitized.maxWorkloadsPerFrame, Is.EqualTo(0));
            Assert.That(sanitized.diagnosticsWindowSize, Is.EqualTo(16));

            RaptorProfileData low = RaptorProfileData.CreatePreset(RaptorProfilePreset.LowEnd);
            RaptorProfileData high = RaptorProfileData.CreatePreset(RaptorProfilePreset.HighEnd);
            Assert.That(low.softExecutionBudgetMs, Is.LessThan(high.softExecutionBudgetMs));
            Assert.That(low.maxWorkloadsPerFrame, Is.LessThan(high.maxWorkloadsPerFrame));
        }

        [Test]
        public void Scheduler_RespectsPriorityOrderAndIntervals()
        {
            FakeTimeProvider clock = new FakeTimeProvider();
            RaptorBudgetManager scheduler = new RaptorBudgetManager(16, clock);
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.HighEnd);

            List<string> order = new List<string>();
            var low = new RecordingWorkload("Low", clock, 0.1, order);
            var normal = new RecordingWorkload("Normal", clock, 0.1, order);
            var high = new RecordingWorkload("High", clock, 0.1, order);
            var critical = new RecordingWorkload("Critical", clock, 0.1, order);

            scheduler.Register(low, RaptorWorkloadPriority.Low, intervalSeconds: 0.5f, currentUnscaledTime: 0f);
            scheduler.Register(normal, RaptorWorkloadPriority.Normal, intervalSeconds: 0.25f, currentUnscaledTime: 0f);
            scheduler.Register(high, RaptorWorkloadPriority.High, intervalSeconds: 0f, currentUnscaledTime: 0f);
            scheduler.Register(critical, RaptorWorkloadPriority.Critical, intervalSeconds: 0f, currentUnscaledTime: 0f);

            scheduler.Tick(0.016f, 0.016f, in profile);
            Assert.That(order, Is.EqualTo(new[] { "Critical", "High", "Normal", "Low" }));

            order.Clear();
            scheduler.Tick(0.10f, 0.084f, in profile);
            Assert.That(order, Is.EqualTo(new[] { "Critical", "High" }), "Interval-gated Normal and Low workloads must not run early.");

            order.Clear();
            scheduler.Tick(0.30f, 0.20f, in profile);
            Assert.That(order, Is.EqualTo(new[] { "Critical", "High", "Normal" }));

            order.Clear();
            scheduler.Tick(0.55f, 0.25f, in profile);
            Assert.That(order, Is.EqualTo(new[] { "Critical", "High", "Normal", "Low" }));
        }

        [Test]
        public void Scheduler_SoftBudgetDefersLowPriorityAndFairlyRotatesWithinBucket()
        {
            FakeTimeProvider clock = new FakeTimeProvider();
            RaptorBudgetManager scheduler = new RaptorBudgetManager(16, clock);
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.softExecutionBudgetMs = 1.5f;
            profile.maxWorkloadsPerFrame = 0;

            List<string> order = new List<string>();
            var a = new RecordingWorkload("A", clock, 1.0, order);
            var b = new RecordingWorkload("B", clock, 1.0, order);
            var c = new RecordingWorkload("C", clock, 1.0, order);

            scheduler.Register(a, RaptorWorkloadPriority.Normal, 0f, 0f);
            scheduler.Register(b, RaptorWorkloadPriority.Normal, 0f, 0f);
            scheduler.Register(c, RaptorWorkloadPriority.Normal, 0f, 0f);

            // Frame 1: A runs (1.0ms < 1.5ms), B runs (2.0ms >= 1.5ms), C is deferred
            var stats1 = scheduler.Tick(0.016f, 0.016f, in profile);
            Assert.That(stats1.ExecutedCount, Is.EqualTo(2));
            Assert.That(stats1.DeferredCount, Is.EqualTo(1));
            Assert.That(stats1.SoftBudgetReached, Is.True);
            Assert.That(order, Is.EqualTo(new[] { "A", "B" }));

            // Frame 2: Round-robin cursor starts at C!
            order.Clear();
            var stats2 = scheduler.Tick(0.032f, 0.016f, in profile);
            Assert.That(stats2.ExecutedCount, Is.EqualTo(2));
            Assert.That(stats2.DeferredCount, Is.EqualTo(1));
            Assert.That(order, Is.EqualTo(new[] { "C", "A" }));
        }

        [Test]
        public void Scheduler_SoftBudgetDoesNotCrashOnSingleSlowCallbackAndDeadlinePreventsStarvation()
        {
            FakeTimeProvider clock = new FakeTimeProvider();
            RaptorBudgetManager scheduler = new RaptorBudgetManager(16, clock);
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.LowEnd);
            profile.softExecutionBudgetMs = 0.5f; // Tight soft budget
            profile.maxWorkloadsPerFrame = 1;

            var crit = new RecordingWorkload("Crit", clock, 0.2);
            var heavyHigh = new RecordingWorkload("HeavyHigh", clock, 3.0); // Exceeds 0.5ms soft budget by itself
            var starvedBg = new RecordingWorkload("BgDeadline", clock, 0.1);

            scheduler.Register(crit, RaptorWorkloadPriority.Critical, 0f, 0f);
            scheduler.Register(heavyHigh, RaptorWorkloadPriority.High, 0f, 0f);
            scheduler.Register(starvedBg, RaptorWorkloadPriority.Background, intervalSeconds: 0.05f, maxDeferralSeconds: 0.10f, currentUnscaledTime: 0f);

            // Frame 1 at t=0.06: Crit runs (bypass soft limit), HeavyHigh runs & overruns 0.5ms, BgDeadline deferred (deadline is 0.10)
            var s1 = scheduler.Tick(0.06f, 0.06f, in profile);
            Assert.That(crit.ExecutionCount, Is.EqualTo(1));
            Assert.That(heavyHigh.ExecutionCount, Is.EqualTo(1));
            Assert.That(starvedBg.ExecutionCount, Is.EqualTo(0));
            Assert.That(s1.DeferredCount, Is.EqualTo(1));

            // Frame 2 at t=0.12 (>= 0.10 deadline): BgDeadline must escalate and run despite tight budget!
            var s2 = scheduler.Tick(0.12f, 0.06f, in profile);
            Assert.That(starvedBg.ExecutionCount, Is.EqualTo(1));
            Assert.That(s2.DeadlineEscalatedCount, Is.EqualTo(1));
        }

        [Test]
        public void Scheduler_HandlesReentrantUnregisterAndStaleHandlesSafely()
        {
            FakeTimeProvider clock = new FakeTimeProvider();
            RaptorBudgetManager scheduler = new RaptorBudgetManager(8, clock);
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);

            RaptorWorkloadHandle handleA = RaptorWorkloadHandle.Invalid;
            RaptorWorkloadHandle handleC = RaptorWorkloadHandle.Invalid;

            var a = new RecordingWorkload("A");
            var b = new RecordingWorkload("B");
            var c = new RecordingWorkload("C");

            a.OnExecute = _ =>
            {
                Assert.That(scheduler.Unregister(handleA), Is.True);
                Assert.That(scheduler.Unregister(handleA), Is.False, "Double unregister must return false.");
            };

            handleA = scheduler.Register(a, RaptorWorkloadPriority.Normal);
            scheduler.Register(b, RaptorWorkloadPriority.Normal);
            handleC = scheduler.Register(c, RaptorWorkloadPriority.Normal);

            var s1 = scheduler.Tick(0.016f, 0.016f, in profile);
            Assert.That(s1.RegisteredWorkloads, Is.EqualTo(2));
            Assert.That(scheduler.IsHandleValid(handleA), Is.False);
            Assert.That(a.ExecutionCount, Is.EqualTo(1));
            Assert.That(b.ExecutionCount, Is.EqualTo(1));
            Assert.That(c.ExecutionCount, Is.EqualTo(1));

            // Re-registering fills freed slot cleanly with new version; stale handleA remains invalid
            var d = new RecordingWorkload("D");
            RaptorWorkloadHandle handleD = scheduler.Register(d, RaptorWorkloadPriority.Normal);
            Assert.That(scheduler.IsHandleValid(handleA), Is.False);
            Assert.That(scheduler.IsHandleValid(handleD), Is.True);
            Assert.That(scheduler.SetEnabled(handleA, false), Is.False);
            Assert.That(scheduler.Unregister(handleC), Is.True);

            scheduler.Tick(0.032f, 0.016f, in profile);
            Assert.That(a.ExecutionCount, Is.EqualTo(1));
            Assert.That(c.ExecutionCount, Is.EqualTo(1));
            Assert.That(d.ExecutionCount, Is.EqualTo(1));
        }

        [Test]
        public void SchedulerAndMonitor_ZeroManagedAllocationsInSteadyState()
        {
            RaptorBudgetManager scheduler = new RaptorBudgetManager(32);
            RaptorMonitor monitor = new RaptorMonitor();
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);
            profile.captureUnityFrameTiming = false; // Isolate RAPTOR managed allocations

            for (int i = 0; i < 16; i++)
            {
                scheduler.Register(new RecordingWorkload("W_" + i), (RaptorWorkloadPriority)(i % 5), 0f, 0f);
            }

            // Warmup JIT & internal static buffers
            for (int i = 0; i < 10; i++)
            {
                var warmupStats = scheduler.Tick((i + 1) * 0.016f, 0.016f, in profile);
                monitor.RecordFrame(16.6f, in warmupStats, in profile);
            }

            // Capture a preallocated snapshot struct outside the measured scope, then verify
            // 200 steady-state ticks + monitor samples + snapshot reads produce 0 GC allocations.
            RaptorSchedulerStats st = default;
            Assert.That(() =>
            {
                for (int i = 10; i < 210; i++)
                {
                    st = scheduler.Tick((i + 1) * 0.016f, 0.016f, in profile);
                    monitor.RecordFrame(16.6f, in st, in profile);
                    _ = monitor.CreateSnapshot(true, in profile, in st, 0);
                }
            }, new NotConstraint(new UnityEngine.TestTools.Constraints.AllocatingGCMemoryConstraint()));
        }

        [Test]
        public void Scheduler_ImmediateExecution_WakesIntervalGatedWorkloadOnceAndDeduplicates()
        {
            FakeTimeProvider clock = new FakeTimeProvider();
            RaptorBudgetManager scheduler = new RaptorBudgetManager(8, clock);
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);

            var w = new RecordingWorkload("EventTarget");
            var handle = scheduler.Register(w, RaptorWorkloadPriority.Low, intervalSeconds: 10f, runOnFirstDueTick: false, currentUnscaledTime: 0f);

            scheduler.Tick(0.1f, 0.1f, in profile);
            Assert.That(w.ExecutionCount, Is.EqualTo(0));

            Assert.That(scheduler.RequestImmediateExecution(handle), Is.True);
            Assert.That(scheduler.RequestImmediateExecution(handle), Is.True);

            scheduler.Tick(0.2f, 0.1f, in profile);
            Assert.That(w.ExecutionCount, Is.EqualTo(1), "Deduplicated immediate request should execute exactly once.");

            scheduler.Tick(0.3f, 0.1f, in profile);
            Assert.That(w.ExecutionCount, Is.EqualTo(1));
        }

        [Test]
        public void Monitor_ComputesRollingAveragesPeaksAndPressureAccurately()
        {
            GameObject root = Track(new GameObject("RAPTOR_MonitorHost"));
            RaptorRuntime runtime = root.AddComponent<RaptorRuntime>();
            runtime.EnsureInitialized();

            RaptorProfileData custom = RaptorProfileData.CreatePreset(RaptorProfilePreset.Custom);
            custom.captureUnityFrameTiming = false;
            custom.diagnosticsWindowSize = 16;
            runtime.SetCustomProfileData(custom);

            runtime.StepManual(0.016f, 0.010f);
            runtime.StepManual(0.046f, 0.030f);

            RaptorDiagnosticsSnapshot snap = runtime.GetDiagnosticsSnapshot();
            Assert.That(snap.IsEnabled, Is.True);
            Assert.That(snap.ActivePreset, Is.EqualTo(RaptorProfilePreset.Custom));
            Assert.That(snap.SampleCount, Is.EqualTo(2));
            Assert.That(snap.AverageFrameTimeMs, Is.EqualTo(20.0).Within(0.01));
            Assert.That(snap.PeakFrameTimeMs, Is.EqualTo(30.0).Within(0.01));
        }

        [Test]
        public void Scheduler_EmpiricalOverheadBenchmark_MeasuresOwnBookkeepingCost()
        {
            RaptorStopwatchTimeProvider realClock = new RaptorStopwatchTimeProvider();
            RaptorBudgetManager scheduler = new RaptorBudgetManager(256, realClock);
            RaptorProfileData profile = RaptorProfileData.CreatePreset(RaptorProfilePreset.HighEnd);
            profile.maxWorkloadsPerFrame = 0;
            profile.softExecutionBudgetMs = 0f; // Allow all due workloads so we benchmark full scheduling sweep

            const int workloadCount = 200;
            const int iterations = 200;

            for (int i = 0; i < workloadCount; i++)
            {
                scheduler.Register(new RecordingWorkload("Bench_" + i), (RaptorWorkloadPriority)(i % 5), 0f, 0f);
            }

            // Warmup
            for (int i = 0; i < 10; i++)
                scheduler.Tick((i + 1) * 0.016f, 0.016f, in profile);

            double sumTotalMs = 0.0;
            double sumOverheadMs = 0.0;
            double sumWorkloadsMs = 0.0;

            for (int i = 10; i < 10 + iterations; i++)
            {
                var stats = scheduler.Tick((i + 1) * 0.016f, 0.016f, in profile);
                sumTotalMs += stats.TotalTickMs;
                sumOverheadMs += stats.SchedulerOverheadMs;
                sumWorkloadsMs += stats.WorkloadsMs;
            }

            double avgTotalMs = sumTotalMs / iterations;
            double avgOverheadMs = sumOverheadMs / iterations;
            double avgWorkloadsMs = sumWorkloadsMs / iterations;

            Debug.Log($"[RAPTOR Phase 1 Benchmark] {workloadCount} workloads x {iterations} ticks | " +
                      $"AvgTotalTick={avgTotalMs:F4} ms | AvgWorkloads={avgWorkloadsMs:F4} ms | " +
                      $"AvgSchedulerOverhead={avgOverheadMs:F4} ms | HighResTimer={realClock.IsHighResolution}");

            Assert.That(avgTotalMs, Is.GreaterThanOrEqualTo(0.0));
            Assert.That(avgOverheadMs, Is.LessThan(5.0), "Scheduler bookkeeping overhead per frame should remain well below frame budget.");
        }

        [Test]
        public void DisablingRuntime_RestoresAllManagedCamerasLightsParticlesAndBehaviours()
        {
            GameObject root = Track(new GameObject("RAPTOR_TestHost"));
            RaptorRuntime runtime = root.AddComponent<RaptorRuntime>();
            runtime.EnsureInitialized();

            // Create components with mixed initial ON / OFF baseline states
            GameObject camGo = Track(new GameObject("TestCamera"));
            Camera camOn = camGo.AddComponent<Camera>();
            camOn.enabled = true;

            GameObject lightGoOn = Track(new GameObject("TestLightOn"));
            Light lightOn = lightGoOn.AddComponent<Light>();
            lightOn.enabled = true;

            GameObject lightGoOff = Track(new GameObject("TestLightOriginallyOff"));
            Light lightOff = lightGoOff.AddComponent<Light>();
            lightOff.enabled = false;

            GameObject psGo = Track(new GameObject("TestParticles"));
            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            var emission = ps.emission;
            emission.enabled = true;

            GameObject auxGo = Track(new GameObject("TestAuxObject"));
            auxGo.SetActive(true);

            SpyManagedSystem spy = new SpyManagedSystem("TestAdapter");
            runtime.RegisterSystem(spy);
            runtime.StateRegistry.RegisterRestorable(spy);

            // Simulate RAPTOR active frame then RAPTOR capturing & modifying states
            runtime.StepManual(0.016f, 0.016f);
            Assert.That(spy.EnabledCalls, Is.EqualTo(1));

            runtime.StateRegistry.CaptureBehaviour(camOn);
            runtime.StateRegistry.CaptureBehaviour(lightOn);
            runtime.StateRegistry.CaptureBehaviour(lightOff);
            runtime.StateRegistry.CaptureParticleSystem(ps);
            runtime.StateRegistry.CaptureGameObject(auxGo);

            // Simulate RAPTOR throttling/disabling those components
            camOn.enabled = false;
            lightOn.enabled = false;
            lightOff.enabled = true; // Even inverted state must revert cleanly
            emission.enabled = false;
            auxGo.SetActive(false);

            // Second capture attempt must preserve original pre-RAPTOR baseline ("first capture wins")
            runtime.StateRegistry.CaptureBehaviour(camOn);
            Assert.That(runtime.StateRegistry.ManagedCount, Is.EqualTo(6));

            // Disable RAPTOR via master kill-switch
            runtime.SetEnabled(false);

            Assert.That(camOn.enabled, Is.True, "Camera must be restored enabled when RAPTOR is disabled.");
            Assert.That(lightOn.enabled, Is.True, "Originally enabled Light must be restored enabled.");
            Assert.That(lightOff.enabled, Is.False, "Originally disabled Light must remain disabled after restore.");
            Assert.That(ps.emission.enabled, Is.True, "ParticleSystem emission must be restored.");
            Assert.That(auxGo.activeSelf, Is.True, "Managed GameObject active state must be restored.");
            Assert.That(spy.DisabledCalls, Is.EqualTo(1));
            Assert.That(spy.RestoreCalls, Is.EqualTo(1));
            Assert.That(runtime.StateRegistry.ManagedCount, Is.EqualTo(1), "Snapshots clear after restore; custom restorable stays registered.");
        }

        private static void InvokeLifecycle(RaptorRuntime target, string methodName)
        {
            MethodInfo method = typeof(RaptorRuntime).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, $"Expected private lifecycle method {methodName} on RaptorRuntime.");
            method.Invoke(target, null);
        }

        [Test]
        public void DisablingComponentOrDestroyCallback_AlsoRestoresManagedStates()
        {
            GameObject root = Track(new GameObject("RAPTOR_DisableHost"));
            RaptorRuntime runtime = root.AddComponent<RaptorRuntime>();
            InvokeLifecycle(runtime, "Awake");
            Assert.That(RaptorRuntime.Instance, Is.EqualTo(runtime));

            GameObject camGo = Track(new GameObject("SecondaryCam"));
            Camera cam = camGo.AddComponent<Camera>();
            cam.enabled = true;

            runtime.StepManual(0.016f, 0.016f);
            runtime.StateRegistry.CaptureBehaviour(cam);
            cam.enabled = false;

            // In EditMode Unity does not automatically invoke OnDisable/OnDestroy on runtime-only MonoBehaviours,
            // so invoke the lifecycle callbacks directly to verify their restoration path matches PlayMode behavior.
            InvokeLifecycle(runtime, "OnDisable");
            Assert.That(cam.enabled, Is.True, "OnDisable must restore managed Camera.");

            runtime.StateRegistry.CaptureBehaviour(cam);
            cam.enabled = false;
            InvokeLifecycle(runtime, "OnDestroy");
            Assert.That(cam.enabled, Is.True, "OnDestroy must restore managed Camera.");
            Assert.That(RaptorRuntime.Instance, Is.Null, "OnDestroy must clear RaptorRuntime.Instance.");
        }

        [Test]
        public void StateRegistry_HandlesDestroyedUnityObjectsGracefully()
        {
            RaptorStateRegistry registry = new RaptorStateRegistry();
            GameObject tempGo = new GameObject("TempDestroyedTarget");
            Light tempLight = tempGo.AddComponent<Light>();

            registry.CaptureBehaviour(tempLight);
            registry.CaptureGameObject(tempGo);
            UnityEngine.Object.DestroyImmediate(tempGo);

            Assert.DoesNotThrow(() => registry.RestoreAll());
            Assert.That(registry.ManagedCount, Is.EqualTo(0));
        }
    }
}
