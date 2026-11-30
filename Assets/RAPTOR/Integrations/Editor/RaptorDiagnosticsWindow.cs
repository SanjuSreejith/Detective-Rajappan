using System.Text;
using UnityEditor;
using UnityEngine;

namespace RAPTOR.Integrations.Editor
{
    /// <summary>
    /// Live Unity Editor diagnostics and ON/OFF validation window for RAPTOR.
    /// Open via Tools -> RAPTOR -> Diagnostics &amp; Validation Window.
    /// </summary>
    public sealed class RaptorDiagnosticsWindow : EditorWindow
    {
        private readonly RaptorBenchmarkSession editorBenchmark = new RaptorBenchmarkSession();
        private readonly RaptorZoneDiagnostics[] zoneBuffer = new RaptorZoneDiagnostics[32];
        private readonly RaptorZoneWorkloadDiagnostics[] zoneWorkloadBuffer = new RaptorZoneWorkloadDiagnostics[64];
        private readonly RaptorEntityDiagnostics[] entityBuffer = new RaptorEntityDiagnostics[32];
        private readonly RaptorCameraDiagnostics[] cameraBuffer = new RaptorCameraDiagnostics[32];
        private readonly RaptorWorkloadDiagnostics[] schedulerBuffer = new RaptorWorkloadDiagnostics[64];
        private readonly StringBuilder reportBuilder = new StringBuilder(512);

        private Vector2 scrollPos;
        private string lastBenchmarkReport = string.Empty;
        private int framesPerPhase = 120;
        private double lastRepaintTime;

        [MenuItem("Tools/RAPTOR/Diagnostics & Validation Window")]
        public static void ShowWindow()
        {
            RaptorDiagnosticsWindow window = GetWindow<RaptorDiagnosticsWindow>("RAPTOR Validation");
            window.minSize = new Vector2(540f, 480f);
            window.Show();
        }

        private void OnEnable()
        {
            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            if (editorBenchmark.IsRunning)
                editorBenchmark.CancelAndRestore();
        }

        private void OnEditorUpdate()
        {
            if (!Application.isPlaying)
            {
                if (editorBenchmark.IsRunning)
                    editorBenchmark.CancelAndRestore();
                return;
            }

            if (editorBenchmark.IsRunning && editorBenchmark.RecordFrame(Time.unscaledDeltaTime))
            {
                RaptorComparisonReport report = editorBenchmark.LastReport;
                lastBenchmarkReport = RaptorBenchmarkSession.FormatReport(in report, reportBuilder);
                Debug.Log(lastBenchmarkReport);
                Repaint();
                return;
            }

            if (EditorApplication.timeSinceStartup - lastRepaintTime >= 0.25)
            {
                lastRepaintTime = EditorApplication.timeSinceStartup;
                Repaint();
            }
        }

        private void OnGUI()
        {
            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

            EditorGUILayout.LabelField("RAPTOR Runtime Diagnostics & Validation (Phase 4)", EditorStyles.boldLabel);

            RaptorRuntime runtime = RaptorRuntime.Instance != null
                ? RaptorRuntime.Instance
                : FindFirstObjectByType<RaptorRuntime>();

            if (runtime == null)
            {
                EditorGUILayout.HelpBox(
                    "No RaptorRuntime found in the active scene. Use Tools -> RAPTOR -> Integrate Representative DEMO Scene or add a RaptorRuntime component.",
                    MessageType.Info);
                if (GUILayout.Button("Verify / Setup Representative Scene Integration"))
                    RaptorDemoIntegrationTool.VerifyOrSetupActiveScene();
                EditorGUILayout.EndScrollView();
                return;
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    $"Found RaptorRuntime on '{runtime.gameObject.name}'. Enter Play Mode to inspect live execution tiers, frequencies, zone relevance, and ON/OFF comparisons.",
                    MessageType.Info);
                DrawEditModeSceneSummary(runtime);
                EditorGUILayout.EndScrollView();
                return;
            }

            RaptorDiagnosticsSnapshot snap = runtime.GetDiagnosticsSnapshot();

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"Master Status: {(snap.IsEnabled ? "ENABLED" : "DISABLED (Restored)")}", EditorStyles.boldLabel);
                if (GUILayout.Button(snap.IsEnabled ? "Disable RAPTOR (Test Restore)" : "Enable RAPTOR", GUILayout.Width(210f)))
                    runtime.SetEnabled(!snap.IsEnabled);
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.LabelField("Active Preset", snap.ActivePreset.ToString());
                double fps = snap.AverageFrameTimeMs > 0.01 ? 1000.0 / snap.AverageFrameTimeMs : 0.0;
                EditorGUILayout.LabelField("CPU Frame Time (Window Avg / Peak)", $"{snap.AverageFrameTimeMs:F2} ms ({fps:F1} FPS) / {snap.PeakFrameTimeMs:F2} ms");
                if (snap.HasUnityFrameTiming)
                    EditorGUILayout.LabelField("FrameTimingManager (Main / GPU)", $"{snap.LastUnityCpuMainThreadMs:F2} ms / {snap.LastUnityGpuMs:F2} ms");

                EditorGUILayout.LabelField("RAPTOR Scheduler + Monitor Overhead", $"Last {snap.LastRaptorOverheadMs:F4} ms | Avg {snap.AverageRaptorOverheadMs:F4} ms");
                EditorGUILayout.LabelField("Adaptive Manager Overhead", $"Last {snap.LastAdaptiveOverheadMs:F4} ms | Avg {snap.AverageAdaptiveOverheadMs:F4} ms");
                EditorGUILayout.LabelField("Zone Manager Overhead", $"Last {snap.LastZoneEvaluationMs:F4} ms | Avg {snap.AverageZoneEvaluationMs:F4} ms");
                EditorGUILayout.LabelField("Camera Optimization Overhead", $"Last {snap.LastCameraEvaluationMs:F4} ms | Avg {snap.AverageCameraEvaluationMs:F4} ms");
                EditorGUILayout.LabelField("Managed Restorables / Components", snap.ManagedResources.ToString());
            }

            EditorGUILayout.Space(4f);
            DrawCamerasSection(runtime, in snap);
            EditorGUILayout.Space(4f);
            DrawZonesSection(runtime, in snap);
            EditorGUILayout.Space(4f);
            DrawZoneWorkloadsSection(runtime);
            EditorGUILayout.Space(4f);
            DrawAdaptiveEntitiesSection(runtime, in snap);
            EditorGUILayout.Space(4f);
            DrawSchedulerWorkloadsSection(runtime, in snap);
            EditorGUILayout.Space(6f);
            DrawBenchmarkSection(runtime);

            EditorGUILayout.EndScrollView();
        }

        private void DrawEditModeSceneSummary(RaptorRuntime runtime)
        {
            var zoneAdapters = FindObjectsByType<RaptorHouseholdRoomZoneAdapter>(FindObjectsSortMode.None);
            var residentAdapters = FindObjectsByType<RaptorResidentSafetyAdapter>(FindObjectsSortMode.None);
            var particleAdapters = FindObjectsByType<RaptorAmbientParticleAdapter>(FindObjectsSortMode.None);
            var lightAdapters = FindObjectsByType<RaptorFlickeringLightAdapter>(FindObjectsSortMode.None);
            var audioAdapters = FindObjectsByType<RaptorAmbientAudioAdapter>(FindObjectsSortMode.None);
            var animAdapters = FindObjectsByType<RaptorAmbientAnimatorAdapter>(FindObjectsSortMode.None);
            var thoughtAdapters = FindObjectsByType<RaptorFloatingThoughtAdapter>(FindObjectsSortMode.None);
            var secCamAdapters = FindObjectsByType<RaptorSecondaryCameraAdapter>(FindObjectsSortMode.None);
            var mirrorAdapters = FindObjectsByType<RaptorMirrorAdapter>(FindObjectsSortMode.None);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("EditMode Scene Inventory", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("RaptorRuntime", runtime.gameObject.name);
                EditorGUILayout.LabelField("Room Zone Adapters", zoneAdapters.Length.ToString());
                EditorGUILayout.LabelField("Resident Safety Adapters", residentAdapters.Length.ToString());
                EditorGUILayout.LabelField("Ambient Particle Adapters", particleAdapters.Length.ToString());
                EditorGUILayout.LabelField("Flickering Light Adapters", lightAdapters.Length.ToString());
                EditorGUILayout.LabelField("Ambient Audio / Animator / Thought", $"{audioAdapters.Length} / {animAdapters.Length} / {thoughtAdapters.Length}");
                EditorGUILayout.LabelField("Camera / Mirror Adapters (Phase 4)", $"{secCamAdapters.Length} / {mirrorAdapters.Length}");
            }
        }

        private void DrawCamerasSection(RaptorRuntime runtime, in RaptorDiagnosticsSnapshot snap)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    $"Secondary Cameras & Mirrors ({snap.RegisteredCameras}) | F={snap.FullTierCameras} R={snap.ReducedTierCameras} L={snap.LightweightTierCameras} D={snap.DormantTierCameras} | Sched={snap.CameraScheduledUpdates} Skip={snap.CameraSkippedUpdates} Trans={snap.TotalCameraTransitions}",
                    EditorStyles.boldLabel);

                if (runtime.Cameras == null)
                    return;

                int count = runtime.Cameras.GetCameraDiagnosticsBatch(cameraBuffer);
                if (count == 0)
                {
                    EditorGUILayout.LabelField("No secondary cameras or mirrors registered.");
                    return;
                }

                for (int i = 0; i < count; i++)
                {
                    RaptorCameraDiagnostics c = cameraBuffer[i];
                    string cadence = c.CurrentTier == RaptorSimulationTier.Full
                        ? "Native/Continuous"
                        : (c.CurrentTier == RaptorSimulationTier.Dormant
                            ? "Suspended"
                            : $"{c.EffectiveHz:F1} Hz (int={c.UpdateIntervalSeconds:F2}s, RT={c.ResolutionScale:P0})");
                    EditorGUILayout.LabelField(
                        $"{c.CameraWorkloadName} [{c.ZoneName}]",
                        $"Tier={c.CurrentTier} ({c.RenderAction}) | Rel={c.RelevanceScore:F2} | Dist={c.DistanceToObserver:F1}m | {cadence} | Run={c.ScheduledUpdates} Skip={c.SkippedUpdates} Tr={c.Transitions}{(c.ForcedFull ? " | FORCED FULL" : "")}");
                }
            }
        }

        private void DrawZonesSection(RaptorRuntime runtime, in RaptorDiagnosticsSnapshot snap)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    $"Zones ({snap.RegisteredZones}) | Current: '{snap.CurrentPlayerZoneName}' | Relevant: {snap.ActiveRelevantZones} | Transitions: {snap.TotalZoneTransitions}",
                    EditorStyles.boldLabel);

                if (runtime.Zones == null)
                    return;

                int count = runtime.Zones.GetZoneDiagnosticsBatch(zoneBuffer);
                for (int i = 0; i < count; i++)
                {
                    RaptorZoneDiagnostics z = zoneBuffer[i];
                    EditorGUILayout.LabelField(
                        z.ZoneName,
                        $"{z.State} -> {z.RecommendedTier} | Score={z.RelevanceScore:F2} | Dist={z.DistanceToObserver:F1}m | In={z.ContainsPlayer}{(z.ForcedFull ? " | FORCED FULL" : "")}");
                }
            }
        }

        private void DrawZoneWorkloadsSection(RaptorRuntime runtime)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Registered Zone Workloads", EditorStyles.boldLabel);
                if (runtime.Zones == null)
                    return;

                int count = runtime.Zones.GetZoneWorkloadDiagnosticsBatch(zoneWorkloadBuffer);
                if (count == 0)
                {
                    EditorGUILayout.LabelField("None registered.");
                    return;
                }

                for (int i = 0; i < count; i++)
                {
                    RaptorZoneWorkloadDiagnostics w = zoneWorkloadBuffer[i];
                    string cadence = w.HasScheduledWorkload
                        ? $"{w.MeasuredHz:F1} Hz ({w.ExecutionCount} runs, int={w.IntervalSeconds:F2}s)"
                        : "Event/State-driven";
                    EditorGUILayout.LabelField(
                        $"{w.WorkloadName} [{w.ZoneName}]",
                        $"Tier={w.AssignedTier} | Zone={w.ZoneState} | {cadence}{(w.ForcedFull ? " | FORCED FULL" : "")}");
                }
            }
        }

        private void DrawAdaptiveEntitiesSection(RaptorRuntime runtime, in RaptorDiagnosticsSnapshot snap)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    $"Adaptive Entities ({snap.AdaptiveRegisteredEntities}) | F={snap.FullTierEntities} R={snap.ReducedTierEntities} L={snap.LightweightTierEntities} D={snap.DormantTierEntities} | Transitions={snap.TotalTierTransitions}",
                    EditorStyles.boldLabel);

                if (runtime.Adaptive == null)
                    return;

                int count = runtime.Adaptive.GetEntityDiagnosticsBatch(entityBuffer);
                for (int i = 0; i < count; i++)
                {
                    RaptorEntityDiagnostics e = entityBuffer[i];
                    EditorGUILayout.LabelField(
                        e.EntityName,
                        $"Tier={e.CurrentTier} | Score={e.LastScore:F2} | Dist={e.LastDistance:F1}m{(e.ForcedFull ? " | FORCED FULL" : "")}");
                }
            }
        }

        private void DrawSchedulerWorkloadsSection(RaptorRuntime runtime, in RaptorDiagnosticsSnapshot snap)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    $"Scheduler Workloads ({snap.ActiveWorkloads}/{snap.RegisteredWorkloads} active | Executed={snap.TotalExecutedCount} | Deferred={snap.TotalDeferredCount})",
                    EditorStyles.boldLabel);

                if (runtime.Scheduler == null)
                    return;

                int count = runtime.Scheduler.GetActiveWorkloadDiagnosticsBatch(schedulerBuffer);
                for (int i = 0; i < count; i++)
                {
                    RaptorWorkloadDiagnostics w = schedulerBuffer[i];
                    EditorGUILayout.LabelField(
                        w.WorkloadName,
                        $"Prio={w.Priority} | Enabled={w.IsEnabled} | {w.MeasuredHz:F1} Hz ({w.ExecutionCount} runs, int={w.IntervalSeconds:F2}s)");
                }
            }
        }

        private void DrawBenchmarkSection(RaptorRuntime runtime)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("RAPTOR ON vs OFF Validation Comparison", EditorStyles.boldLabel);
                framesPerPhase = EditorGUILayout.IntSlider("Frames Per Phase", framesPerPhase, 30, 360);

                EditorGUILayout.BeginHorizontal();
                GUI.enabled = !editorBenchmark.IsRunning;
                if (GUILayout.Button("Start ON vs OFF Comparison"))
                {
                    lastBenchmarkReport = "Sampling RAPTOR ON vs OFF... Keep camera steady for fair comparison.";
                    editorBenchmark.BeginComparison(runtime, framesPerPhase, 8);
                }
                GUI.enabled = true;

                if (editorBenchmark.IsRunning && GUILayout.Button("Cancel", GUILayout.Width(90f)))
                {
                    editorBenchmark.CancelAndRestore();
                    lastBenchmarkReport = "Comparison cancelled; RAPTOR state restored.";
                }
                EditorGUILayout.EndHorizontal();

                if (editorBenchmark.IsRunning)
                    EditorGUILayout.LabelField("Status", editorBenchmark.CurrentPhase.ToString());

                if (!string.IsNullOrEmpty(lastBenchmarkReport))
                    EditorGUILayout.HelpBox(lastBenchmarkReport, MessageType.None);
            }
        }
    }
}
