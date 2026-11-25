using System.Diagnostics;

namespace RAPTOR
{
    /// <summary>
    /// Scheduling priority tiers used by the RAPTOR performance budget manager.
    /// Lower numeric values execute earlier within each frame tick.
    /// </summary>
    public enum RaptorWorkloadPriority
    {
        Critical = 0,
        High = 1,
        Normal = 2,
        Low = 3,
        Background = 4
    }

    /// <summary>
    /// Hardware scaling presets supported out of the box by RAPTOR profiles.
    /// </summary>
    public enum RaptorProfilePreset
    {
        LowEnd = 0,
        Balanced = 1,
        HighEnd = 2,
        Custom = 3
    }

    /// <summary>
    /// Interface implemented by systems or adapters that want budgeted periodic
    /// execution without delegating per-frame allocations.
    /// </summary>
    public interface IRaptorWorkload
    {
        string WorkloadName { get; }
        void ExecuteWorkload(float elapsedSinceLastRun);
    }

    /// <summary>
    /// Interface for optional RAPTOR subsystems or game integration adapters
    /// that respond to RAPTOR's global enable/disable lifecycle.
    /// </summary>
    public interface IRaptorManagedSystem
    {
        string SystemName { get; }
        void OnRaptorEnabled();
        void OnRaptorDisabled();
    }

    /// <summary>
    /// Explicit restoration contract for systems or wrappers that alter scene
    /// component state while RAPTOR is active.
    /// </summary>
    public interface IRaptorRestorable
    {
        void RestoreManagedState();
    }

    /// <summary>
    /// Abstraction over high-resolution monotonic timestamps to keep scheduling
    /// deterministic in tests and resilient against timer edge cases.
    /// </summary>
    public interface IRaptorTimeProvider
    {
        bool IsHighResolution { get; }
        long GetTimestamp();
        double TicksToMilliseconds(long deltaTicks);
    }

    /// <summary>
    /// Default monotonic time provider backed by <see cref="Stopwatch.GetTimestamp"/>.
    /// Converts ticks to milliseconds without allocating <see cref="System.TimeSpan"/> objects
    /// and guards against non-positive clock deltas.
    /// </summary>
    public sealed class RaptorStopwatchTimeProvider : IRaptorTimeProvider
    {
        private static readonly double TicksToMsFactor =
            Stopwatch.Frequency > 0 ? 1000.0 / Stopwatch.Frequency : 0.0;

        public bool IsHighResolution => Stopwatch.IsHighResolution;

        public long GetTimestamp()
        {
            return Stopwatch.GetTimestamp();
        }

        public double TicksToMilliseconds(long deltaTicks)
        {
            if (deltaTicks <= 0L || TicksToMsFactor <= 0.0)
                return 0.0;

            return deltaTicks * TicksToMsFactor;
        }
    }
}
