using System;
using System.Collections.Generic;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Tracks runtime playback history, repeat-policy state, shuffle bags,
    /// multi-scope cooldown timestamps, and rejection/cancellation diagnostics.
    /// Session-only by default; never touches legacy PlayerPrefs keys.
    /// </summary>
    public class DialoguePlaybackHistory
    {
        public string LastPlayedGroupId { get; set; } = "";
        public string LastPlayedEntryId { get; set; } = "";
        public string LastSelectionReason { get; set; } = "None";
        public string LastRejectionReason { get; set; } = "";
        public string LastCancellationReason { get; set; } = "";

        private readonly Dictionary<string, string> lastEntryIdByArray = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> sequentialCursorByArray = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> shuffleBagByArray = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        private readonly HashSet<string> playedOnceArrayKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> playedOnceEntryIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> playedOnceGroupIds = new HashSet<string>(StringComparer.Ordinal);

        private readonly Dictionary<string, double> lastEntryTimes = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> lastArrayTimes = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> lastGroupTimes = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> lastSuspectTimes = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly Dictionary<DialogueTriggerType, double> lastEventTimes = new Dictionary<DialogueTriggerType, double>();
        private double lastAnyDialogueTime = double.NegativeInfinity;

        private readonly List<string> debugLog = new List<string>();
        public IReadOnlyList<string> DebugLog => debugLog;
        public IReadOnlyDictionary<string, double> GroupCooldownTimestamps => lastGroupTimes;
        public IReadOnlyDictionary<string, double> ArrayCooldownTimestamps => lastArrayTimes;
        public double LastAnyDialogueTime => lastAnyDialogueTime;

        public void RecordDebugEvent(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            debugLog.Add(message);
            if (debugLog.Count > 60)
                debugLog.RemoveAt(0);
        }

        public void ClearDebugLog()
        {
            debugLog.Clear();
            LastRejectionReason = "";
            LastCancellationReason = "";
        }

        public string GetLastEntryIdForArray(string arrayKey)
        {
            if (string.IsNullOrEmpty(arrayKey)) return "";
            return lastEntryIdByArray.TryGetValue(arrayKey, out string val) ? val : "";
        }

        public void SetLastEntryIdForArray(string arrayKey, string entryKey)
        {
            if (!string.IsNullOrEmpty(arrayKey))
                lastEntryIdByArray[arrayKey] = entryKey ?? "";
        }

        public int GetSequentialCursor(string arrayKey)
        {
            if (string.IsNullOrEmpty(arrayKey)) return 0;
            return sequentialCursorByArray.TryGetValue(arrayKey, out int idx) ? idx : 0;
        }

        public void SetSequentialCursor(string arrayKey, int cursor)
        {
            if (!string.IsNullOrEmpty(arrayKey))
                sequentialCursorByArray[arrayKey] = cursor;
        }

        public List<string> GetOrCreateShuffleBag(string arrayKey)
        {
            if (string.IsNullOrEmpty(arrayKey)) return new List<string>();
            if (!shuffleBagByArray.TryGetValue(arrayKey, out var bag))
            {
                bag = new List<string>();
                shuffleBagByArray[arrayKey] = bag;
            }
            return bag;
        }

        public bool IsArrayBlockedByRepeatPolicy(DialogueArraySO arr, DialogueReactionContext ctx)
        {
            if (arr == null) return true;
            if (arr.repeatPolicy == DialogueRepeatPolicy.RepeatIndefinitely) return false;

            string key = BuildRepeatPolicyKey(GetArrayKey(arr), arr.repeatPolicy, ctx);
            return playedOnceArrayKeys.Contains(key);
        }

        public void MarkArrayPlayed(DialogueArraySO arr, DialogueReactionContext ctx, double timestamp)
        {
            if (arr == null) return;
            string arrayKey = GetArrayKey(arr);
            lastArrayTimes[arrayKey] = timestamp;

            if (arr.repeatPolicy != DialogueRepeatPolicy.RepeatIndefinitely)
            {
                string policyKey = BuildRepeatPolicyKey(arrayKey, arr.repeatPolicy, ctx);
                playedOnceArrayKeys.Add(policyKey);
            }
        }

        public bool IsEntryBlockedByCooldownOrOnce(DialogueEntrySO entry, double now)
        {
            if (entry == null) return true;
            string key = GetEntryKey(entry);
            if (entry.playOncePerSession && playedOnceEntryIds.Contains(key))
                return true;

            if (entry.cooldownSeconds > 0f &&
                lastEntryTimes.TryGetValue(key, out double last) &&
                (now - last) < entry.cooldownSeconds)
            {
                return true;
            }
            return false;
        }

        public bool IsArrayOnCooldown(DialogueArraySO arr, double now)
        {
            if (arr == null) return true;
            string key = GetArrayKey(arr);
            float minGap = Math.Max(arr.cooldownSeconds, arr.minIntervalBetweenEntriesSeconds);
            if (minGap > 0f && lastArrayTimes.TryGetValue(key, out double last) && (now - last) < minGap)
                return true;
            return false;
        }

        public bool IsGroupBlocked(DialogueGroupSO grp, DialogueReactionContext ctx, double now, out string rejectionReason)
        {
            rejectionReason = "";
            if (grp == null)
            {
                rejectionReason = "NULL_GROUP";
                return true;
            }

            string grpKey = GetGroupKey(grp);
            if (grp.playOncePerSession && playedOnceGroupIds.Contains(grpKey))
            {
                rejectionReason = $"GROUP_PLAYED_ONCE:{grpKey}";
                return true;
            }

            if (grp.groupCooldownSeconds > 0f &&
                lastGroupTimes.TryGetValue(grpKey, out double lastGrp) &&
                (now - lastGrp) < grp.groupCooldownSeconds)
            {
                rejectionReason = $"GROUP_COOLDOWN:{grpKey}";
                return true;
            }

            if (grp.minDialogueIntervalSeconds > 0f &&
                (now - lastAnyDialogueTime) < grp.minDialogueIntervalSeconds)
            {
                rejectionReason = $"GLOBAL_INTERVAL:{grpKey}";
                return true;
            }

            if (grp.perSuspectCooldownSeconds > 0f &&
                ctx != null && !string.IsNullOrEmpty(ctx.activeSuspectId) &&
                lastSuspectTimes.TryGetValue(ctx.activeSuspectId, out double lastSusp) &&
                (now - lastSusp) < grp.perSuspectCooldownSeconds)
            {
                rejectionReason = $"SUSPECT_COOLDOWN:{ctx.activeSuspectId}";
                return true;
            }

            if (grp.perEventCooldownSeconds > 0f &&
                ctx != null &&
                lastEventTimes.TryGetValue(ctx.eventType, out double lastEvt) &&
                (now - lastEvt) < grp.perEventCooldownSeconds)
            {
                rejectionReason = $"EVENT_COOLDOWN:{ctx.eventType}";
                return true;
            }

            return false;
        }

        public void RecordPlaybackCommitted(
            DialogueGroupSO grp,
            DialogueArraySO arr,
            IReadOnlyList<DialogueEntrySO> entries,
            DialogueReactionContext ctx,
            double now,
            string selectionReason)
        {
            lastAnyDialogueTime = now;
            LastSelectionReason = selectionReason ?? "Selected";

            if (grp != null)
            {
                string grpKey = GetGroupKey(grp);
                LastPlayedGroupId = grpKey;
                lastGroupTimes[grpKey] = now;
                if (grp.playOncePerSession)
                    playedOnceGroupIds.Add(grpKey);
            }

            if (arr != null)
            {
                MarkArrayPlayed(arr, ctx, now);
            }

            if (entries != null)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    var e = entries[i];
                    if (e == null) continue;
                    string eKey = GetEntryKey(e);
                    LastPlayedEntryId = eKey;
                    lastEntryTimes[eKey] = now;
                    if (e.playOncePerSession)
                        playedOnceEntryIds.Add(eKey);
                }
            }

            if (ctx != null)
            {
                if (!string.IsNullOrEmpty(ctx.activeSuspectId))
                    lastSuspectTimes[ctx.activeSuspectId] = now;
                lastEventTimes[ctx.eventType] = now;
            }
        }

        public void ResetArrayHistory(DialogueArraySO arr)
        {
            if (arr == null) return;
            string arrayKey = GetArrayKey(arr);
            lastEntryIdByArray.Remove(arrayKey);
            sequentialCursorByArray.Remove(arrayKey);
            shuffleBagByArray.Remove(arrayKey);
            lastArrayTimes.Remove(arrayKey);

            string prefix = $"{arrayKey}|";
            var toRemove = new List<string>();
            foreach (string k in playedOnceArrayKeys)
            {
                if (k.StartsWith(prefix, StringComparison.Ordinal))
                    toRemove.Add(k);
            }
            for (int i = 0; i < toRemove.Count; i++)
                playedOnceArrayKeys.Remove(toRemove[i]);

            RecordDebugEvent($"Reset history for array '{arrayKey}'.");
        }

        public void OnBoardSessionClosed()
        {
            RemoveRepeatKeysWithSuffix("|BOARD_SESSION");
        }

        public void OnSuspectSwitched(string newSuspectId)
        {
            // Suspect-scoped repeat keys stay distinct per suspectId; explicit reset policy clears if needed.
        }

        public void ResetAll()
        {
            LastPlayedGroupId = "";
            LastPlayedEntryId = "";
            LastSelectionReason = "None";
            LastRejectionReason = "";
            LastCancellationReason = "";
            lastEntryIdByArray.Clear();
            sequentialCursorByArray.Clear();
            shuffleBagByArray.Clear();
            playedOnceArrayKeys.Clear();
            playedOnceEntryIds.Clear();
            playedOnceGroupIds.Clear();
            lastEntryTimes.Clear();
            lastArrayTimes.Clear();
            lastGroupTimes.Clear();
            lastSuspectTimes.Clear();
            lastEventTimes.Clear();
            lastAnyDialogueTime = double.NegativeInfinity;
            debugLog.Clear();
        }

        private void RemoveRepeatKeysWithSuffix(string suffix)
        {
            var toRemove = new List<string>();
            foreach (string k in playedOnceArrayKeys)
            {
                if (k.EndsWith(suffix, StringComparison.Ordinal))
                    toRemove.Add(k);
            }
            for (int i = 0; i < toRemove.Count; i++)
                playedOnceArrayKeys.Remove(toRemove[i]);
        }

        private static string BuildRepeatPolicyKey(string arrayKey, DialogueRepeatPolicy policy, DialogueReactionContext ctx)
        {
            switch (policy)
            {
                case DialogueRepeatPolicy.PlayOncePerCase:
                    return $"{arrayKey}|CASE:{ctx?.caseId ?? "default"}";
                case DialogueRepeatPolicy.PlayOncePerSuspect:
                    return $"{arrayKey}|SUSPECT:{ctx?.activeSuspectId ?? ""}";
                case DialogueRepeatPolicy.PlayOncePerBoardSession:
                    return $"{arrayKey}|BOARD_SESSION";
                case DialogueRepeatPolicy.PlayOncePerInvestigationSession:
                    return $"{arrayKey}|SESSION";
                case DialogueRepeatPolicy.PlayOnceUntilReset:
                case DialogueRepeatPolicy.ManualResetOnly:
                default:
                    return $"{arrayKey}|MANUAL";
            }
        }

        public static string GetArrayKey(DialogueArraySO arr) =>
            arr == null ? "" : (!string.IsNullOrEmpty(arr.arrayId) ? arr.arrayId : arr.name);

        public static string GetEntryKey(DialogueEntrySO entry) =>
            entry == null ? "" : (!string.IsNullOrEmpty(entry.dialogueId) ? entry.dialogueId : entry.name);

        public static string GetGroupKey(DialogueGroupSO grp) =>
            grp == null ? "" : (!string.IsNullOrEmpty(grp.groupId) ? grp.groupId : grp.name);
    }
}
