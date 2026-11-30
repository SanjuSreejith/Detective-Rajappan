using System;
using Unity.Profiling;

namespace RAPTOR
{
    /// <summary>
    /// Generational handle identifying a registered workload inside <see cref="RaptorBudgetManager"/>.
    /// Safe against slot reuse: stale handles become invalid automatically after unregistration.
    /// </summary>
    public readonly struct RaptorWorkloadHandle : IEquatable<RaptorWorkloadHandle>
    {
        internal readonly int Index;
        internal readonly int Version;

        public static readonly RaptorWorkloadHandle Invalid = new RaptorWorkloadHandle(-1, 0);

        public bool IsValid => Index >= 0 && Version > 0;

        internal RaptorWorkloadHandle(int index, int version)
        {
            Index = index;
            Version = version;
        }

        public bool Equals(RaptorWorkloadHandle other)
        {
            return Index == other.Index && Version == other.Version;
        }

        public override bool Equals(object obj)
        {
            return obj is RaptorWorkloadHandle other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Index * 397) ^ Version;
            }
        }

        public static bool operator ==(RaptorWorkloadHandle left, RaptorWorkloadHandle right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(RaptorWorkloadHandle left, RaptorWorkloadHandle right)
        {
            return !left.Equals(right);
        }
    }

    /// <summary>
    /// Per-tick snapshot emitted by <see cref="RaptorBudgetManager"/> without heap allocation.
    /// </summary>
    public struct RaptorSchedulerStats
    {
        public int RegisteredWorkloads;
        public int ActiveWorkloads;
        public int ExecutedCount;
        public int CriticalExecutedCount;
        public int DeadlineEscalatedCount;
        public int DeferredCount;
        public double TotalTickMs;
        public double WorkloadsMs;
        public double SchedulerOverheadMs;
        public bool HasIsolatedWorkloadTiming;
        public bool SoftBudgetReached;
        public bool IsHighResolutionTimer;
    }

    /// <summary>
    /// Non-allocating per-workload diagnostics queried by the validation window or HUD.
    /// </summary>
    public struct RaptorWorkloadDiagnostics
    {
        public RaptorWorkloadHandle Handle;
        public string WorkloadName;
        public RaptorWorkloadPriority Priority;
        public float IntervalSeconds;
        public bool IsEnabled;
        public long ExecutionCount;
        public float MeasuredHz;
    }

    /// <summary>
    /// Cooperative, allocation-free workload scheduler that distributes non-critical CPU tasks
    /// across frames according to priority tiers, intervals, max-deferral deadlines, and a
    /// configurable soft execution budget.
    ///
    /// Note: The frame budget is strictly a cooperative soft execution budget; it stops dispatching
    /// subsequent non-critical, non-overdue tasks once exceeded, and cannot preempt a running callback.
    /// </summary>
    public sealed class RaptorBudgetManager
    {
        private const int PriorityCount = 5;
        private const int DefaultCapacity = 64;

        private static readonly ProfilerMarker SchedulerTickMarker = new ProfilerMarker("RAPTOR.Scheduler.Tick");
        private static readonly ProfilerMarker WorkloadExecuteMarker = new ProfilerMarker("RAPTOR.Scheduler.Workload");

        private struct WorkloadSlot
        {
            public IRaptorWorkload workload;
            public RaptorWorkloadPriority priority;
            public float intervalSeconds;
            public float maxDeferralSeconds;
            public float nextDueTime;
            public float deadlineTime;
            public float lastExecutionTime;
            public long executionCount;
            public float hzWindowStartTime;
            public int hzWindowExecutions;
            public float measuredHz;
            public int version;
            public int bucketPosition;
            public int lastEvaluatedTickId;
            public bool inUse;
            public bool enabled;
            public bool pendingRemoval;
            public bool immediateRequested;
            public bool hasRunOnce;
        }

        private struct PriorityBucket
        {
            public int[] indices;
            public int count;
            public int cursor;
        }

        private struct PendingPriorityMove
        {
            public int slotIndex;
            public int version;
            public RaptorWorkloadPriority newPriority;
        }

        private readonly IRaptorTimeProvider timeProvider;
        private readonly PriorityBucket[] buckets;

        private WorkloadSlot[] slots;
        private int[] freeSlots;
        private int freeCount;
        private int slotCount;
        private int registeredCount;

        private int[] immediateQueue;
        private int immediateCount;
        private int[] immediateScratch;

        private int[] pendingRemovalSlots;
        private int pendingRemovalCount;

        private PendingPriorityMove[] pendingMoves;
        private int pendingMoveCount;

        private int currentTickId;
        private bool isTicking;
        private float lastTickTime;
        private RaptorSchedulerStats lastStats;

        public int RegisteredCount => registeredCount;
        public float LastTickTime => lastTickTime;
        public RaptorSchedulerStats LastStats => lastStats;
        public IRaptorTimeProvider TimeProvider => timeProvider;

        public RaptorBudgetManager(int initialCapacity = DefaultCapacity, IRaptorTimeProvider customTimeProvider = null)
        {
            int cap = initialCapacity > 8 ? initialCapacity : DefaultCapacity;
            timeProvider = customTimeProvider ?? new RaptorStopwatchTimeProvider();

            slots = new WorkloadSlot[cap];
            freeSlots = new int[cap];
            freeCount = 0;
            slotCount = 0;
            registeredCount = 0;

            buckets = new PriorityBucket[PriorityCount];
            int bucketInitCap = Math.Max(8, cap / 2);
            for (int p = 0; p < PriorityCount; p++)
            {
                buckets[p] = new PriorityBucket
                {
                    indices = new int[bucketInitCap],
                    count = 0,
                    cursor = 0
                };
            }

            immediateQueue = new int[cap];
            immediateScratch = new int[cap];
            pendingRemovalSlots = new int[32];
            pendingMoves = new PendingPriorityMove[16];
        }

        /// <summary>
        /// Registers a workload with the scheduler. Registration may occur before or during ticks.
        /// Allocation may occur only if internal arrays exceed current capacity.
        /// </summary>
        public RaptorWorkloadHandle Register(
            IRaptorWorkload workload,
            RaptorWorkloadPriority priority = RaptorWorkloadPriority.Normal,
            float intervalSeconds = 0f,
            float maxDeferralSeconds = 0f,
            bool startEnabled = true,
            bool runOnFirstDueTick = true,
            float currentUnscaledTime = 0f)
        {
            if (workload == null)
                throw new ArgumentNullException(nameof(workload));

            float clampedInterval = intervalSeconds > 0f && !float.IsNaN(intervalSeconds) ? intervalSeconds : 0f;
            float clampedDeferral = maxDeferralSeconds > 0f && !float.IsNaN(maxDeferralSeconds) ? maxDeferralSeconds : 0f;
            float referenceTime = currentUnscaledTime > 0f ? currentUnscaledTime : lastTickTime;

            int slotIndex = AcquireSlotIndex();
            ref WorkloadSlot slot = ref slots[slotIndex];

            int nextVersion = slot.version + 1;
            if (nextVersion <= 0)
                nextVersion = 1;

            float initialDue = runOnFirstDueTick ? referenceTime : referenceTime + clampedInterval;
            float initialDeadline = clampedDeferral > 0f ? initialDue + clampedDeferral : float.MaxValue;

            slot.workload = workload;
            slot.priority = priority;
            slot.intervalSeconds = clampedInterval;
            slot.maxDeferralSeconds = clampedDeferral;
            slot.nextDueTime = initialDue;
            slot.deadlineTime = initialDeadline;
            slot.lastExecutionTime = referenceTime;
            slot.executionCount = 0L;
            slot.hzWindowStartTime = referenceTime;
            slot.hzWindowExecutions = 0;
            slot.measuredHz = 0f;
            slot.version = nextVersion;
            slot.lastEvaluatedTickId = isTicking ? currentTickId : 0;
            slot.inUse = true;
            slot.enabled = startEnabled;
            slot.pendingRemoval = false;
            slot.immediateRequested = false;
            slot.hasRunOnce = false;

            InsertIntoBucket(slotIndex, (int)priority);
            registeredCount++;

            return new RaptorWorkloadHandle(slotIndex, nextVersion);
        }

        /// <summary>
        /// Unregisters a workload handle safely. Safe to call with stale handles or re-entrantly
        /// inside <see cref="IRaptorWorkload.ExecuteWorkload"/>.
        /// </summary>
        public bool Unregister(RaptorWorkloadHandle handle)
        {
            if (!IsValidInternal(handle))
                return false;

            int idx = handle.Index;
            ref WorkloadSlot slot = ref slots[idx];

            slot.enabled = false;
            slot.immediateRequested = false;
            slot.version++;
            if (slot.version <= 0)
                slot.version = 1;

            if (isTicking)
            {
                if (!slot.pendingRemoval)
                {
                    slot.pendingRemoval = true;
                    QueuePendingRemoval(idx);
                }
                return true;
            }

            FinalizeRemoval(idx);
            return true;
        }

        public bool IsHandleValid(RaptorWorkloadHandle handle)
        {
            return IsValidInternal(handle);
        }

        public bool SetEnabled(RaptorWorkloadHandle handle, bool enabled)
        {
            if (!IsValidInternal(handle))
                return false;

            slots[handle.Index].enabled = enabled;
            return true;
        }

        public bool SetInterval(RaptorWorkloadHandle handle, float intervalSeconds, float maxDeferralSeconds = -1f)
        {
            if (!IsValidInternal(handle))
                return false;

            ref WorkloadSlot slot = ref slots[handle.Index];
            slot.intervalSeconds = intervalSeconds > 0f && !float.IsNaN(intervalSeconds) ? intervalSeconds : 0f;
            if (maxDeferralSeconds >= 0f && !float.IsNaN(maxDeferralSeconds))
            {
                slot.maxDeferralSeconds = maxDeferralSeconds;
                slot.deadlineTime = slot.maxDeferralSeconds > 0f
                    ? slot.nextDueTime + slot.maxDeferralSeconds
                    : float.MaxValue;
            }

            return true;
        }

        public bool SetPriority(RaptorWorkloadHandle handle, RaptorWorkloadPriority newPriority)
        {
            if (!IsValidInternal(handle))
                return false;

            ref WorkloadSlot slot = ref slots[handle.Index];
            if (slot.priority == newPriority)
                return true;

            if (isTicking)
            {
                QueuePendingMove(handle.Index, handle.Version, newPriority);
                return true;
            }

            MoveSlotPriority(handle.Index, newPriority);
            return true;
        }

        /// <summary>
        /// Queues the workload for immediate execution on the next <see cref="Tick"/> regardless
        /// of interval wait. Deduplicated per slot.
        /// </summary>
        public bool RequestImmediateExecution(RaptorWorkloadHandle handle)
        {
            if (!IsValidInternal(handle))
                return false;

            int idx = handle.Index;
            ref WorkloadSlot slot = ref slots[idx];
            if (!slot.enabled || slot.immediateRequested)
                return true;

            slot.immediateRequested = true;
            if (immediateCount >= immediateQueue.Length)
                Array.Resize(ref immediateQueue, immediateQueue.Length * 2);

            immediateQueue[immediateCount++] = idx;
            return true;
        }

        /// <summary>
        /// Counts currently enabled workloads without allocating.
        /// </summary>
        public int CountActiveWorkloads()
        {
            int active = 0;
            for (int i = 0; i < slotCount; i++)
            {
                if (slots[i].inUse && !slots[i].pendingRemoval && slots[i].enabled)
                    active++;
            }
            return active;
        }

        public bool TryGetWorkloadDiagnostics(RaptorWorkloadHandle handle, out RaptorWorkloadDiagnostics diagnostics)
        {
            if (!IsValidInternal(handle))
            {
                diagnostics = default;
                return false;
            }

            ref WorkloadSlot slot = ref slots[handle.Index];
            string wName = slot.workload == null || (slot.workload is UnityEngine.Object uo && uo == null)
                ? "<DestroyedOrNull>"
                : slot.workload.WorkloadName;

            diagnostics = new RaptorWorkloadDiagnostics
            {
                Handle = handle,
                WorkloadName = wName,
                Priority = slot.priority,
                IntervalSeconds = slot.intervalSeconds,
                IsEnabled = slot.enabled,
                ExecutionCount = slot.executionCount,
                MeasuredHz = ComputeEffectiveHz(in slot)
            };
            return true;
        }

        public int GetActiveWorkloadDiagnosticsBatch(RaptorWorkloadDiagnostics[] buffer)
        {
            if (buffer == null || buffer.Length == 0)
                return 0;

            int written = 0;
            for (int i = 0; i < slotCount && written < buffer.Length; i++)
            {
                ref WorkloadSlot slot = ref slots[i];
                if (!slot.inUse || slot.pendingRemoval)
                    continue;

                string wName = slot.workload == null || (slot.workload is UnityEngine.Object uo && uo == null)
                    ? "<DestroyedOrNull>"
                    : slot.workload.WorkloadName;

                buffer[written++] = new RaptorWorkloadDiagnostics
                {
                    Handle = new RaptorWorkloadHandle(i, slot.version),
                    WorkloadName = wName,
                    Priority = slot.priority,
                    IntervalSeconds = slot.intervalSeconds,
                    IsEnabled = slot.enabled,
                    ExecutionCount = slot.executionCount,
                    MeasuredHz = ComputeEffectiveHz(in slot)
                };
            }
            return written;
        }

        private float ComputeEffectiveHz(in WorkloadSlot slot)
        {
            if (!slot.enabled)
                return 0f;

            float age = lastTickTime - slot.hzWindowStartTime;
            if (age > 2.0f && slot.hzWindowExecutions == 0)
                return 0f;

            if (slot.measuredHz > 0f)
                return slot.measuredHz;

            if (age > 0.05f && slot.hzWindowExecutions > 0)
                return slot.hzWindowExecutions / age;

            return 0f;
        }

        /// <summary>
        /// Executes scheduled workloads for the current frame cleanly without GC allocations.
        /// </summary>
        public RaptorSchedulerStats Tick(float unscaledTime, float deltaTime, in RaptorProfileData profile)
        {
            using (SchedulerTickMarker.Auto())
            {
                long tickStart = timeProvider.GetTimestamp();
                lastTickTime = unscaledTime;
                currentTickId++;
                if (currentTickId == int.MaxValue)
                    ResetTickStamps();

                float dt = deltaTime > 0f && !float.IsNaN(deltaTime) ? deltaTime : 0f;
                bool measureCallbacks = profile.measureIndividualWorkloads;
                double budgetMs = profile.softExecutionBudgetMs > 0f ? profile.softExecutionBudgetMs : double.MaxValue;
                int maxCount = profile.maxWorkloadsPerFrame;

                long accumulatedWorkloadTicks = 0L;
                int executed = 0;
                int criticalExecuted = 0;
                int deadlineEscalated = 0;
                int deferred = 0;
                int nonCriticalExecuted = 0;
                bool budgetReached = false;

                isTicking = true;
                try
                {
                    // Pass 0: Event-driven immediate execution requests.
                    if (immediateCount > 0)
                    {
                        int queued = immediateCount;
                        if (immediateScratch.Length < queued)
                            Array.Resize(ref immediateScratch, immediateQueue.Length);

                        Array.Copy(immediateQueue, 0, immediateScratch, 0, queued);
                        immediateCount = 0;

                        for (int i = 0; i < queued; i++)
                        {
                            int idx = immediateScratch[i];
                            if (idx < 0 || idx >= slotCount)
                                continue;

                            ref WorkloadSlot slot = ref slots[idx];
                            if (!slot.inUse || slot.pendingRemoval || !slot.enabled || slot.lastEvaluatedTickId == currentTickId)
                            {
                                slot.immediateRequested = false;
                                continue;
                            }

                            slot.immediateRequested = false;
                            slot.lastEvaluatedTickId = currentTickId;

                            long cbTicks = ExecuteSlot(ref slot, unscaledTime, dt, measureCallbacks);
                            accumulatedWorkloadTicks += cbTicks;
                            executed++;
                            if (slot.priority == RaptorWorkloadPriority.Critical)
                                criticalExecuted++;
                            else
                                nonCriticalExecuted++;
                        }
                    }

                    // Pass 1: Critical workloads. Bypass soft limits when configured.
                    {
                        ref PriorityBucket critBucket = ref buckets[(int)RaptorWorkloadPriority.Critical];
                        int count = critBucket.count;
                        int nextCursor = critBucket.cursor;
                        for (int i = 0; i < count; i++)
                        {
                            int pos = (critBucket.cursor + i) % count;
                            int idx = critBucket.indices[pos];
                            ref WorkloadSlot slot = ref slots[idx];

                            if (!slot.inUse || slot.pendingRemoval || !slot.enabled || slot.lastEvaluatedTickId == currentTickId)
                                continue;

                            if (!IsWorkloadAlive(slot.workload))
                            {
                                slot.pendingRemoval = true;
                                QueuePendingRemoval(idx);
                                continue;
                            }

                            if (unscaledTime < slot.nextDueTime)
                            {
                                slot.lastEvaluatedTickId = currentTickId;
                                continue;
                            }

                            if (!profile.bypassBudgetForCriticalWorkloads)
                            {
                                if (maxCount > 0 && nonCriticalExecuted + criticalExecuted >= maxCount)
                                    budgetReached = true;
                                else if (budgetMs < double.MaxValue &&
                                         timeProvider.TicksToMilliseconds(timeProvider.GetTimestamp() - tickStart) >= budgetMs)
                                    budgetReached = true;

                                if (budgetReached)
                                {
                                    slot.lastEvaluatedTickId = currentTickId;
                                    deferred++;
                                    continue;
                                }
                            }

                            slot.lastEvaluatedTickId = currentTickId;
                            long cbTicks = ExecuteSlot(ref slot, unscaledTime, dt, measureCallbacks);
                            accumulatedWorkloadTicks += cbTicks;
                            executed++;
                            criticalExecuted++;
                            nextCursor = (pos + 1) % count;
                        }
                        if (critBucket.count > 0)
                            critBucket.cursor = nextCursor % critBucket.count;
                    }

                    // Pass 2: Overdue deadline escalation across non-critical buckets to prevent starvation.
                    if (profile.enforceMaxDeferralDeadlines)
                    {
                        for (int p = 1; p < PriorityCount; p++)
                        {
                            ref PriorityBucket bucket = ref buckets[p];
                            int count = bucket.count;
                            for (int i = 0; i < count; i++)
                            {
                                int pos = (bucket.cursor + i) % count;
                                int idx = bucket.indices[pos];
                                ref WorkloadSlot slot = ref slots[idx];

                                if (!slot.inUse || slot.pendingRemoval || !slot.enabled || slot.lastEvaluatedTickId == currentTickId)
                                    continue;

                                if (!IsWorkloadAlive(slot.workload))
                                {
                                    slot.pendingRemoval = true;
                                    QueuePendingRemoval(idx);
                                    continue;
                                }

                                if (slot.maxDeferralSeconds > 0f && unscaledTime >= slot.deadlineTime)
                                {
                                    slot.lastEvaluatedTickId = currentTickId;
                                    long cbTicks = ExecuteSlot(ref slot, unscaledTime, dt, measureCallbacks);
                                    accumulatedWorkloadTicks += cbTicks;
                                    executed++;
                                    nonCriticalExecuted++;
                                    deadlineEscalated++;
                                }
                            }
                        }
                    }

                    // Pass 3: Normal non-critical budgeted dispatch in priority order with round-robin cursors.
                    for (int p = 1; p < PriorityCount; p++)
                    {
                        ref PriorityBucket bucket = ref buckets[p];
                        int count = bucket.count;
                        if (count == 0)
                            continue;

                        int startCursor = bucket.cursor % count;
                        int nextCursor = startCursor;
                        bool recordedFirstDeferralCursor = false;

                        for (int i = 0; i < count; i++)
                        {
                            int pos = (startCursor + i) % count;
                            int idx = bucket.indices[pos];
                            ref WorkloadSlot slot = ref slots[idx];

                            if (!slot.inUse || slot.pendingRemoval || !slot.enabled || slot.lastEvaluatedTickId == currentTickId)
                                continue;

                            if (!IsWorkloadAlive(slot.workload))
                            {
                                slot.pendingRemoval = true;
                                QueuePendingRemoval(idx);
                                continue;
                            }

                            if (unscaledTime < slot.nextDueTime)
                            {
                                slot.lastEvaluatedTickId = currentTickId;
                                continue;
                            }

                            if (!budgetReached)
                            {
                                if (maxCount > 0 && nonCriticalExecuted >= maxCount)
                                {
                                    budgetReached = true;
                                }
                                else if (budgetMs < double.MaxValue)
                                {
                                    double elapsedSoFar = timeProvider.TicksToMilliseconds(timeProvider.GetTimestamp() - tickStart);
                                    if (elapsedSoFar >= budgetMs)
                                        budgetReached = true;
                                }
                            }

                            slot.lastEvaluatedTickId = currentTickId;

                            if (budgetReached)
                            {
                                deferred++;
                                if (!recordedFirstDeferralCursor)
                                {
                                    nextCursor = pos;
                                    recordedFirstDeferralCursor = true;
                                }
                                continue;
                            }

                            long cbTicks = ExecuteSlot(ref slot, unscaledTime, dt, measureCallbacks);
                            accumulatedWorkloadTicks += cbTicks;
                            executed++;
                            nonCriticalExecuted++;

                            if (!recordedFirstDeferralCursor)
                                nextCursor = (pos + 1) % count;
                        }

                        if (bucket.count > 0)
                            bucket.cursor = nextCursor % bucket.count;
                    }
                }
                finally
                {
                    isTicking = false;
                    FlushPendingMutations();
                }

                long tickEnd = timeProvider.GetTimestamp();
                double totalMs = timeProvider.TicksToMilliseconds(tickEnd - tickStart);
                double workloadsMs = measureCallbacks ? timeProvider.TicksToMilliseconds(accumulatedWorkloadTicks) : 0.0;
                double overheadMs = measureCallbacks ? Math.Max(0.0, totalMs - workloadsMs) : totalMs;

                lastStats = new RaptorSchedulerStats
                {
                    RegisteredWorkloads = registeredCount,
                    ActiveWorkloads = CountActiveWorkloads(),
                    ExecutedCount = executed,
                    CriticalExecutedCount = criticalExecuted,
                    DeadlineEscalatedCount = deadlineEscalated,
                    DeferredCount = deferred,
                    TotalTickMs = totalMs,
                    WorkloadsMs = workloadsMs,
                    SchedulerOverheadMs = overheadMs,
                    HasIsolatedWorkloadTiming = measureCallbacks,
                    SoftBudgetReached = budgetReached,
                    IsHighResolutionTimer = timeProvider.IsHighResolution
                };

                return lastStats;
            }
        }

        private long ExecuteSlot(ref WorkloadSlot slot, float unscaledTime, float deltaTime, bool measureCallback)
        {
            float elapsedSinceLast = slot.hasRunOnce
                ? (unscaledTime - slot.lastExecutionTime > 0f ? unscaledTime - slot.lastExecutionTime : 0f)
                : deltaTime;

            slot.lastExecutionTime = unscaledTime;
            slot.hasRunOnce = true;
            slot.executionCount++;
            slot.hzWindowExecutions++;

            float hzElapsed = unscaledTime - slot.hzWindowStartTime;
            if (hzElapsed >= 0.5f)
            {
                slot.measuredHz = slot.hzWindowExecutions / hzElapsed;
                slot.hzWindowStartTime = unscaledTime;
                slot.hzWindowExecutions = 0;
            }
            else if (slot.measuredHz <= 0f && elapsedSinceLast > 0.0001f)
            {
                slot.measuredHz = 1f / elapsedSinceLast;
            }

            if (slot.intervalSeconds > 0f)
            {
                float candidateNext = slot.nextDueTime + slot.intervalSeconds;
                slot.nextDueTime = candidateNext > unscaledTime ? candidateNext : unscaledTime + slot.intervalSeconds;
            }
            else
            {
                slot.nextDueTime = unscaledTime;
            }

            slot.deadlineTime = slot.maxDeferralSeconds > 0f
                ? slot.nextDueTime + slot.maxDeferralSeconds
                : float.MaxValue;

            IRaptorWorkload target = slot.workload;
            if (!IsWorkloadAlive(target))
                return 0L;

            long cbStart = measureCallback ? timeProvider.GetTimestamp() : 0L;
            using (WorkloadExecuteMarker.Auto())
            {
                target.ExecuteWorkload(elapsedSinceLast);
            }
            return measureCallback ? Math.Max(0L, timeProvider.GetTimestamp() - cbStart) : 0L;
        }

        private static bool IsWorkloadAlive(IRaptorWorkload workload)
        {
            if (workload == null)
                return false;
            if (workload is UnityEngine.Object unityObj && unityObj == null)
                return false;
            return true;
        }

        private bool IsValidInternal(RaptorWorkloadHandle handle)
        {
            return handle.Index >= 0 &&
                   handle.Index < slotCount &&
                   slots[handle.Index].inUse &&
                   !slots[handle.Index].pendingRemoval &&
                   slots[handle.Index].version == handle.Version;
        }

        private int AcquireSlotIndex()
        {
            if (freeCount > 0)
                return freeSlots[--freeCount];

            if (slotCount >= slots.Length)
            {
                int newCap = slots.Length * 2;
                Array.Resize(ref slots, newCap);
                Array.Resize(ref freeSlots, newCap);
            }

            return slotCount++;
        }

        private void InsertIntoBucket(int slotIndex, int priorityIdx)
        {
            ref PriorityBucket bucket = ref buckets[priorityIdx];
            if (bucket.count >= bucket.indices.Length)
                Array.Resize(ref bucket.indices, bucket.indices.Length * 2);

            int pos = bucket.count++;
            bucket.indices[pos] = slotIndex;
            slots[slotIndex].bucketPosition = pos;
        }

        private void RemoveFromBucket(int slotIndex, int priorityIdx)
        {
            ref PriorityBucket bucket = ref buckets[priorityIdx];
            int pos = slots[slotIndex].bucketPosition;
            int lastPos = bucket.count - 1;

            if (pos < 0 || pos > lastPos || bucket.indices[pos] != slotIndex)
                return;

            if (pos != lastPos)
            {
                int movedSlotIndex = bucket.indices[lastPos];
                bucket.indices[pos] = movedSlotIndex;
                slots[movedSlotIndex].bucketPosition = pos;
            }

            bucket.count--;
            if (bucket.count == 0)
                bucket.cursor = 0;
            else if (pos < bucket.cursor)
                bucket.cursor--;
            else if (bucket.cursor >= bucket.count)
                bucket.cursor = 0;

            slots[slotIndex].bucketPosition = -1;
        }

        private void MoveSlotPriority(int slotIndex, RaptorWorkloadPriority newPriority)
        {
            int oldP = (int)slots[slotIndex].priority;
            int newP = (int)newPriority;
            if (oldP == newP)
                return;

            RemoveFromBucket(slotIndex, oldP);
            slots[slotIndex].priority = newPriority;
            InsertIntoBucket(slotIndex, newP);
        }

        private void FinalizeRemoval(int slotIndex)
        {
            ref WorkloadSlot slot = ref slots[slotIndex];
            if (!slot.inUse)
                return;

            RemoveFromBucket(slotIndex, (int)slot.priority);
            slot.workload = null;
            slot.inUse = false;
            slot.enabled = false;
            slot.pendingRemoval = false;
            slot.immediateRequested = false;

            freeSlots[freeCount++] = slotIndex;
            registeredCount--;
        }

        private void QueuePendingRemoval(int slotIndex)
        {
            if (pendingRemovalCount >= pendingRemovalSlots.Length)
                Array.Resize(ref pendingRemovalSlots, pendingRemovalSlots.Length * 2);

            pendingRemovalSlots[pendingRemovalCount++] = slotIndex;
        }

        private void QueuePendingMove(int slotIndex, int version, RaptorWorkloadPriority newPriority)
        {
            if (pendingMoveCount >= pendingMoves.Length)
                Array.Resize(ref pendingMoves, pendingMoves.Length * 2);

            pendingMoves[pendingMoveCount++] = new PendingPriorityMove
            {
                slotIndex = slotIndex,
                version = version,
                newPriority = newPriority
            };
        }

        private void FlushPendingMutations()
        {
            for (int i = 0; i < pendingMoveCount; i++)
            {
                PendingPriorityMove move = pendingMoves[i];
                if (move.slotIndex >= 0 &&
                    move.slotIndex < slotCount &&
                    slots[move.slotIndex].inUse &&
                    !slots[move.slotIndex].pendingRemoval &&
                    slots[move.slotIndex].version == move.version)
                {
                    MoveSlotPriority(move.slotIndex, move.newPriority);
                }
            }
            pendingMoveCount = 0;

            for (int i = 0; i < pendingRemovalCount; i++)
            {
                FinalizeRemoval(pendingRemovalSlots[i]);
            }
            pendingRemovalCount = 0;
        }

        private void ResetTickStamps()
        {
            currentTickId = 1;
            for (int i = 0; i < slotCount; i++)
            {
                slots[i].lastEvaluatedTickId = 0;
            }
        }
    }
}
