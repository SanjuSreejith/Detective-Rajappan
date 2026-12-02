using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Central event bus for investigation gameplay events with duplicate-action suppression
    /// so duplicate callbacks in the same user action do not fire duplicate reactions.
    /// </summary>
    public class InvestigationEventManager
    {
        private readonly Func<double> timeProvider;
        private readonly Dictionary<string, double> recentEventTimestamps = new Dictionary<string, double>(StringComparer.Ordinal);
        private float duplicateSuppressionWindowSeconds = 0.15f;

        public event Action<DialogueReactionContext> OnInvestigationEventPublished;
        public event Action<DialogueReactionContext, string> OnEventSuppressed;

        public InvestigationEventManager(Func<double> timeProvider = null)
        {
            this.timeProvider = timeProvider ?? (() => (double)UnityEngine.Time.unscaledTime);
        }

        public void SetDuplicateSuppressionWindow(float seconds)
        {
            duplicateSuppressionWindowSeconds = seconds < 0f ? 0f : seconds;
        }

        public bool Publish(DialogueReactionContext context)
        {
            if (context == null) return false;

            double now = timeProvider();
            string signature = BuildSignature(context);

            if (duplicateSuppressionWindowSeconds > 0f &&
                recentEventTimestamps.TryGetValue(signature, out double lastTime) &&
                (now - lastTime) < duplicateSuppressionWindowSeconds)
            {
                OnEventSuppressed?.Invoke(context, "DUPLICATE_EVENT_SUPPRESSED");
                return false;
            }

            recentEventTimestamps[signature] = now;
            OnInvestigationEventPublished?.Invoke(context);
            return true;
        }

        public void Reset()
        {
            recentEventTimestamps.Clear();
        }

        private static string BuildSignature(DialogueReactionContext ctx)
        {
            string c1 = ctx.clueAId ?? "";
            string c2 = ctx.clueBId ?? "";
            if (string.Compare(c1, c2, StringComparison.Ordinal) > 0)
            {
                string tmp = c1;
                c1 = c2;
                c2 = tmp;
            }

            return $"{(int)ctx.eventType}|{ctx.caseId}|{ctx.activeSuspectId}|{ctx.boardIndex}|{c1}|{c2}|{ctx.deductionId}";
        }
    }
}
