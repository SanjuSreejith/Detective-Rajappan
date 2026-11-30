using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RAPTOR.Integrations
{
    /// <summary>
    /// Optional, lightweight Play Mode validation overlay and ON/OFF benchmark runner.
    /// Does zero work and allocates nothing while <see cref="showOverlay"/> is false.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaptorValidationHud : MonoBehaviour
    {
        [Header("Target Runtime (auto-resolves RaptorRuntime.Instance)")]
        [SerializeField]
        private RaptorRuntime targetRuntime;

        [Header("Display & Hotkeys")]
        [SerializeField]
        private bool showOverlay;

        [SerializeField]
        private Key toggleOverlayKey = Key.F9;

        [SerializeField]
        private Key toggleRaptorKey = Key.F10;

        [SerializeField]
        private Key runComparisonKey = Key.F8;

        [Header("ON vs OFF Benchmark Settings")]
        [Range(30, 600)]
        [SerializeField]
        private int benchmarkFramesPerPhase = 120;

        [Range(2, 30)]
        [SerializeField]
        private int benchmarkSettleFrames = 8;

        private readonly RaptorBenchmarkSession benchmarkSession = new RaptorBenchmarkSession();
        private readonly RaptorZoneDiagnostics[] zoneBuffer = new RaptorZoneDiagnostics[16];
        private readonly RaptorZoneWorkloadDiagnostics[] zoneWorkloadBuffer = new RaptorZoneWorkloadDiagnostics[32];
        private readonly RaptorEntityDiagnostics[] entityBuffer = new RaptorEntityDiagnostics[16];
        private readonly RaptorCameraDiagnostics[] cameraBuffer = new RaptorCameraDiagnostics[16];
        private readonly StringBuilder reportBuilder = new StringBuilder(512);

        private string lastComparisonText = string.Empty;
        private Rect windowRect = new Rect(16f, 16f, 520f, 440f);

        public RaptorBenchmarkSession BenchmarkSession => benchmarkSession;
        public string LastComparisonText => lastComparisonText;

        private void Awake()
        {
            ResolveRuntime();
        }

        private void Update()
        {
            ResolveRuntime();
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (toggleOverlayKey != Key.None && kb[toggleOverlayKey].wasPressedThisFrame)
                    showOverlay = !showOverlay;

                if (toggleRaptorKey != Key.None && kb[toggleRaptorKey].wasPressedThisFrame && targetRuntime != null)
                    targetRuntime.SetEnabled(!targetRuntime.IsEnabled);

                if (runComparisonKey != Key.None && kb[runComparisonKey].wasPressedThisFrame)
                    StartOnOffComparison();
            }

            if (benchmarkSession.IsRunning && benchmarkSession.RecordFrame(Time.unscaledDeltaTime))
            {
                RaptorComparisonReport report = benchmarkSession.LastReport;
                lastComparisonText = RaptorBenchmarkSession.FormatReport(in report, reportBuilder);
                Debug.Log(lastComparisonText, this);
            }
        }

        [ContextMenu("Run ON vs OFF Comparison")]
        public void StartOnOffComparison()
        {
            ResolveRuntime();
            if (targetRuntime == null)
            {
                Debug.LogWarning("[RAPTOR Validation] No RaptorRuntime found in scene.", this);
                return;
            }

            lastComparisonText = "Sampling RAPTOR ON vs OFF...";
            benchmarkSession.BeginComparison(targetRuntime, benchmarkFramesPerPhase, benchmarkSettleFrames);
        }

        private void OnGUI()
        {
            if (!showOverlay)
                return;

            windowRect = GUILayout.Window(GetInstanceID(), windowRect, DrawOverlayWindow, "RAPTOR Validation HUD (F9 Hide | F10 Toggle | F8 Benchmark)");
        }

        private void DrawOverlayWindow(int id)
        {
            ResolveRuntime();
            if (targetRuntime == null)
            {
                GUILayout.Label("No RaptorRuntime active in scene.");
                GUI.DragWindow();
                return;
            }

            RaptorDiagnosticsSnapshot snap = targetRuntime.GetDiagnosticsSnapshot();
            GUILayout.BeginHorizontal();
            GUILayout.Label($"State: {(snap.IsEnabled ? "ENABLED" : "DISABLED (Restored)")} | Preset: {snap.ActivePreset}");
            if (GUILayout.Button(snap.IsEnabled ? "Disable RAPTOR" : "Enable RAPTOR", GUILayout.Width(130f)))
                targetRuntime.SetEnabled(!snap.IsEnabled);
            GUILayout.EndHorizontal();

            float estFps = snap.AverageFrameTimeMs > 0.01 ? (float)(1000.0 / snap.AverageFrameTimeMs) : 0f;
            GUILayout.Label($"Frame: Avg {snap.AverageFrameTimeMs:F2}ms ({estFps:F1} FPS) | Peak {snap.PeakFrameTimeMs:F2}ms");
            GUILayout.Label($"Overheads (ms): Sched+Mon={snap.LastRaptorOverheadMs:F4} | Adaptive={snap.LastAdaptiveOverheadMs:F4} | Zones={snap.LastZoneEvaluationMs:F4} | Cam={snap.LastCameraEvaluationMs:F4}");
            GUILayout.Label($"Zones: {snap.RegisteredZones} total (Current: '{snap.CurrentPlayerZoneName}', Active: {snap.ActiveRelevantZones}, Transitions: {snap.TotalZoneTransitions})");
            GUILayout.Label($"Adaptive Entities: {snap.AdaptiveRegisteredEntities} (F={snap.FullTierEntities} R={snap.ReducedTierEntities} L={snap.LightweightTierEntities} D={snap.DormantTierEntities} | Transitions={snap.TotalTierTransitions})");
            GUILayout.Label($"Cameras: {snap.RegisteredCameras} (F={snap.FullTierCameras} R={snap.ReducedTierCameras} L={snap.LightweightTierCameras} D={snap.DormantTierCameras} | Run={snap.CameraScheduledUpdates} Skip={snap.CameraSkippedUpdates})");

            if (targetRuntime.Cameras != null)
            {
                int cCount = targetRuntime.Cameras.GetCameraDiagnosticsBatch(cameraBuffer);
                if (cCount > 0)
                {
                    GUILayout.Space(4f);
                    GUILayout.Label("--- Cameras & Mirrors ---");
                    for (int i = 0; i < cCount; i++)
                    {
                        var c = cameraBuffer[i];
                        GUILayout.Label($"  {c.CameraWorkloadName} [{c.ZoneName}]: {c.CurrentTier} ({c.RenderAction}) rel={c.RelevanceScore:F2} rt={c.ResolutionScale:P0} run={c.ScheduledUpdates} skip={c.SkippedUpdates}{(c.ForcedFull ? " | FORCED" : "")}");
                    }
                }
            }

            if (targetRuntime.Zones != null)
            {
                int zCount = targetRuntime.Zones.GetZoneDiagnosticsBatch(zoneBuffer);
                if (zCount > 0)
                {
                    GUILayout.Space(4f);
                    GUILayout.Label("--- Zones ---");
                    for (int i = 0; i < zCount; i++)
                    {
                        var z = zoneBuffer[i];
                        GUILayout.Label($"  {z.ZoneName}: {z.State} -> {z.RecommendedTier} (score {z.RelevanceScore:F2}, dist {z.DistanceToObserver:F1}m{(z.ForcedFull ? ", FORCED" : "")})");
                    }
                }

                int wCount = targetRuntime.Zones.GetZoneWorkloadDiagnosticsBatch(zoneWorkloadBuffer);
                if (wCount > 0)
                {
                    GUILayout.Space(4f);
                    GUILayout.Label("--- Zone Workloads ---");
                    for (int i = 0; i < wCount; i++)
                    {
                        var w = zoneWorkloadBuffer[i];
                        string hzText = w.HasScheduledWorkload ? $"{w.MeasuredHz:F1} Hz" : "event-driven";
                        GUILayout.Label($"  {w.WorkloadName} [{w.ZoneName}]: Tier={w.AssignedTier} | {hzText}{(w.ForcedFull ? " | FORCED" : "")}");
                    }
                }
            }

            if (targetRuntime.Adaptive != null)
            {
                int eCount = targetRuntime.Adaptive.GetEntityDiagnosticsBatch(entityBuffer);
                if (eCount > 0)
                {
                    GUILayout.Space(4f);
                    GUILayout.Label("--- Adaptive Entities ---");
                    for (int i = 0; i < eCount; i++)
                    {
                        var e = entityBuffer[i];
                        GUILayout.Label($"  {e.EntityName}: Tier={e.CurrentTier} (score {e.LastScore:F2}{(e.ForcedFull ? ", FORCED" : "")})");
                    }
                }
            }

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            GUI.enabled = !benchmarkSession.IsRunning;
            if (GUILayout.Button($"Run ON vs OFF Benchmark ({benchmarkFramesPerPhase}f/phase)"))
                StartOnOffComparison();
            GUI.enabled = true;
            if (benchmarkSession.IsRunning && GUILayout.Button("Cancel", GUILayout.Width(80f)))
            {
                benchmarkSession.CancelAndRestore();
                lastComparisonText = "Benchmark cancelled; baseline restored.";
            }
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(lastComparisonText))
                GUILayout.Label(lastComparisonText);

            GUI.DragWindow();
        }

        private void ResolveRuntime()
        {
            if (targetRuntime == null)
                targetRuntime = RaptorRuntime.Instance;
        }
    }
}
