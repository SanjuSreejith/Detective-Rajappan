using System;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Event/timer-driven idle dialogue scheduler.
    /// Schedules idle reactions only when the board is open, the player is not dragging or connecting,
    /// no story dialogue is active, and the playback queue is idle.
    /// </summary>
    public class IdleDialogueScheduler
    {
        private IdleDialogueConfig config = new IdleDialogueConfig();
        private System.Random rng = new System.Random();

        private bool isBoardOpen;
        private double nextIdleDueTime = double.PositiveInfinity;
        private double lastIdleTriggeredTime = double.NegativeInfinity;
        private int idleReactionsThisSession = 0;

        public int IdleReactionsThisSession => idleReactionsThisSession;
        public double NextIdleDueTime => nextIdleDueTime;

        public void Configure(IdleDialogueConfig cfg)
        {
            config = cfg ?? new IdleDialogueConfig();
            rng = config.useFixedSeed ? new System.Random(config.randomSeed) : new System.Random();
        }

        public void OnBoardOpened(double now)
        {
            isBoardOpen = true;
            ScheduleInitialDelay(now);
        }

        public void OnBoardClosed()
        {
            isBoardOpen = false;
            nextIdleDueTime = double.PositiveInfinity;
        }

        public void NotifyInteraction(double now)
        {
            if (!isBoardOpen || config == null || !config.enabled)
                return;

            ScheduleNextInterval(now);
        }

        public void ResetSession(double now)
        {
            idleReactionsThisSession = 0;
            lastIdleTriggeredTime = double.NegativeInfinity;
            if (isBoardOpen)
                ScheduleInitialDelay(now);
        }

        public bool TryEvaluateIdleTrigger(
            double now,
            bool isDragging,
            bool isConnecting,
            bool isStoryDialogueActive,
            bool isPlaybackBusy,
            string activeSuspectId,
            out string targetGroupId)
        {
            targetGroupId = "";
            if (config == null || !config.enabled)
                return false;

            if (!isBoardOpen || isDragging || isConnecting || isStoryDialogueActive || isPlaybackBusy)
            {
                // Push idle timer forward while player is busy or story is active
                if (isDragging || isConnecting || isStoryDialogueActive)
                    ScheduleNextInterval(now);
                return false;
            }

            if (config.maxIdleReactionsPerSession <= 0 ||
                idleReactionsThisSession >= config.maxIdleReactionsPerSession)
            {
                return false;
            }

            if (config.idleCooldownSeconds > 0f &&
                (now - lastIdleTriggeredTime) < config.idleCooldownSeconds)
            {
                return false;
            }

            if (now < nextIdleDueTime)
                return false;

            targetGroupId = ResolveIdleGroupId(activeSuspectId);
            idleReactionsThisSession++;
            lastIdleTriggeredTime = now;
            ScheduleNextInterval(now);
            return true;
        }

        private string ResolveIdleGroupId(string activeSuspectId)
        {
            if (!string.IsNullOrEmpty(activeSuspectId) && config.perSuspectIdleGroups != null)
            {
                for (int i = 0; i < config.perSuspectIdleGroups.Count; i++)
                {
                    var m = config.perSuspectIdleGroups[i];
                    if (m != null && string.Equals(m.suspectId, activeSuspectId, StringComparison.Ordinal) &&
                        !string.IsNullOrEmpty(m.dialogueGroupId))
                    {
                        return m.dialogueGroupId;
                    }
                }
            }
            return config.defaultIdleGroupId ?? "";
        }

        private void ScheduleInitialDelay(double now)
        {
            float delay = config != null ? Math.Max(0.5f, config.initialIdleDelaySeconds) : 12f;
            nextIdleDueTime = now + delay;
        }

        private void ScheduleNextInterval(double now)
        {
            if (config == null) return;
            float min = Math.Max(0.5f, config.minIdleIntervalSeconds);
            float max = Math.Max(min, config.maxIdleIntervalSeconds);
            double t = min + rng.NextDouble() * (max - min);
            nextIdleDueTime = now + t;
        }
    }
}
