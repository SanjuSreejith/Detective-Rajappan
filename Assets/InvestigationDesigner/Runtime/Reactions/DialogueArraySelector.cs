using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    /// <summary>
    /// Selects DialogueEntrySO lines from a DialogueArraySO using all 6 Phase 8 playback modes
    /// (Random, Sequential, ShuffleBag, RandomNoImmediateRepeat, WeightedRandom, FixedSequence),
    /// respecting conditions, enabled flags, cooldowns, and repeat policies.
    /// </summary>
    public class DialogueArraySelector
    {
        private readonly System.Random defaultRng;
        private readonly Dictionary<string, System.Random> seededRngByArray = new Dictionary<string, System.Random>(StringComparer.Ordinal);

        public DialogueArraySelector(int? seed = null)
        {
            defaultRng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
        }

        public bool CanSelectFromArray(
            DialogueArraySO arr,
            DialogueReactionContext ctx,
            DialoguePlaybackHistory history,
            double now,
            Func<List<DialogueCondition>, DialogueReactionContext, bool> conditionEvaluator,
            out string rejectionReason)
        {
            rejectionReason = "";
            if (arr == null || !arr.enabled)
            {
                rejectionReason = "ARRAY_DISABLED_OR_NULL";
                return false;
            }

            if (arr.entries == null || arr.entries.Count == 0)
            {
                rejectionReason = "ARRAY_EMPTY";
                return false;
            }

            if (!string.IsNullOrEmpty(arr.suspectIdFilter) &&
                ctx != null &&
                !string.Equals(arr.suspectIdFilter, ctx.activeSuspectId, StringComparison.Ordinal))
            {
                rejectionReason = "ARRAY_SUSPECT_MISMATCH";
                return false;
            }

            if (conditionEvaluator != null && !conditionEvaluator(arr.conditions, ctx))
            {
                rejectionReason = "ARRAY_CONDITIONS_UNMET";
                return false;
            }

            if (history != null)
            {
                if (history.IsArrayBlockedByRepeatPolicy(arr, ctx))
                {
                    rejectionReason = $"ARRAY_REPEAT_POLICY:{arr.repeatPolicy}";
                    return false;
                }

                if (history.IsArrayOnCooldown(arr, now))
                {
                    rejectionReason = $"ARRAY_COOLDOWN:{DialoguePlaybackHistory.GetArrayKey(arr)}";
                    return false;
                }
            }

            return true;
        }

        public DialogueEntrySO SelectNextEntry(
            DialogueArraySO arr,
            DialogueReactionContext ctx,
            DialoguePlaybackHistory history,
            double now,
            Func<List<DialogueCondition>, DialogueReactionContext, bool> conditionEvaluator = null,
            bool commitHistory = true)
        {
            var validEntries = CollectValidEntries(arr, ctx, history, now, conditionEvaluator);
            if (validEntries.Count == 0)
                return null;

            string arrayKey = DialoguePlaybackHistory.GetArrayKey(arr);
            System.Random rng = ResolveRng(arr, arrayKey);
            DialogueEntrySO chosen = null;

            switch (arr.playbackMode)
            {
                case DialoguePlaybackMode.Sequential:
                case DialoguePlaybackMode.FixedSequence:
                {
                    int cursor = history != null ? history.GetSequentialCursor(arrayKey) : 0;
                    if (cursor < 0 || cursor >= validEntries.Count) cursor = 0;
                    chosen = validEntries[cursor];
                    if (commitHistory && history != null)
                    {
                        int next = (cursor + 1) % validEntries.Count;
                        history.SetSequentialCursor(arrayKey, next);
                    }
                    break;
                }

                case DialoguePlaybackMode.ShuffleBag:
                {
                    if (history == null)
                    {
                        chosen = validEntries[rng.Next(validEntries.Count)];
                        break;
                    }

                    List<string> bag = history.GetOrCreateShuffleBag(arrayKey);
                    var validMap = new Dictionary<string, DialogueEntrySO>(StringComparer.Ordinal);
                    for (int i = 0; i < validEntries.Count; i++)
                    {
                        string k = DialoguePlaybackHistory.GetEntryKey(validEntries[i]);
                        if (!validMap.ContainsKey(k)) validMap[k] = validEntries[i];
                    }

                    // Prune stale IDs
                    bag.RemoveAll(id => !validMap.ContainsKey(id));

                    if (bag.Count == 0)
                    {
                        for (int i = 0; i < validEntries.Count; i++)
                            bag.Add(DialoguePlaybackHistory.GetEntryKey(validEntries[i]));

                        // Fisher-Yates shuffle
                        for (int i = bag.Count - 1; i > 0; i--)
                        {
                            int swapIdx = rng.Next(i + 1);
                            string tmp = bag[i];
                            bag[i] = bag[swapIdx];
                            bag[swapIdx] = tmp;
                        }
                    }

                    string nextId = bag[0];
                    if (commitHistory)
                        bag.RemoveAt(0);
                    chosen = validMap[nextId];
                    break;
                }

                case DialoguePlaybackMode.RandomNoImmediateRepeat:
                {
                    string lastId = history != null ? history.GetLastEntryIdForArray(arrayKey) : "";
                    if (validEntries.Count > 1 && !string.IsNullOrEmpty(lastId))
                    {
                        var pool = new List<DialogueEntrySO>(validEntries.Count);
                        for (int i = 0; i < validEntries.Count; i++)
                        {
                            if (!string.Equals(DialoguePlaybackHistory.GetEntryKey(validEntries[i]), lastId, StringComparison.Ordinal))
                                pool.Add(validEntries[i]);
                        }
                        if (pool.Count > 0)
                        {
                            chosen = pool[rng.Next(pool.Count)];
                            break;
                        }
                    }
                    chosen = validEntries[rng.Next(validEntries.Count)];
                    break;
                }

                case DialoguePlaybackMode.WeightedRandom:
                {
                    float totalWeight = 0f;
                    for (int i = 0; i < validEntries.Count; i++)
                        totalWeight += Mathf.Max(0.01f, validEntries[i].playbackWeight);

                    double roll = rng.NextDouble() * totalWeight;
                    float accum = 0f;
                    for (int i = 0; i < validEntries.Count; i++)
                    {
                        accum += Mathf.Max(0.01f, validEntries[i].playbackWeight);
                        if (roll <= accum)
                        {
                            chosen = validEntries[i];
                            break;
                        }
                    }
                    if (chosen == null) chosen = validEntries[validEntries.Count - 1];
                    break;
                }

                case DialoguePlaybackMode.Random:
                default:
                    chosen = validEntries[rng.Next(validEntries.Count)];
                    break;
            }

            if (chosen != null && commitHistory && history != null)
            {
                history.SetLastEntryIdForArray(arrayKey, DialoguePlaybackHistory.GetEntryKey(chosen));
            }

            return chosen;
        }

        public List<DialogueEntrySO> SelectMultipleLines(
            DialogueArraySO arr,
            DialogueReactionContext ctx,
            DialoguePlaybackHistory history,
            double now,
            Func<List<DialogueCondition>, DialogueReactionContext, bool> conditionEvaluator = null,
            bool commitHistory = true)
        {
            var validEntries = CollectValidEntries(arr, ctx, history, now, conditionEvaluator);
            if (validEntries.Count == 0)
                return new List<DialogueEntrySO>();

            if (arr.playbackMode == DialoguePlaybackMode.FixedSequence ||
                arr.playbackMode == DialoguePlaybackMode.Sequential)
            {
                if (commitHistory && history != null)
                {
                    string arrayKey = DialoguePlaybackHistory.GetArrayKey(arr);
                    history.SetLastEntryIdForArray(arrayKey, DialoguePlaybackHistory.GetEntryKey(validEntries[validEntries.Count - 1]));
                    history.SetSequentialCursor(arrayKey, 0);
                }
                return validEntries;
            }

            var single = SelectNextEntry(arr, ctx, history, now, conditionEvaluator, commitHistory);
            return single != null ? new List<DialogueEntrySO> { single } : new List<DialogueEntrySO>();
        }

        public static List<DialogueEntrySO> CollectValidEntries(
            DialogueArraySO arr,
            DialogueReactionContext ctx,
            DialoguePlaybackHistory history,
            double now,
            Func<List<DialogueCondition>, DialogueReactionContext, bool> conditionEvaluator)
        {
            var valid = new List<DialogueEntrySO>();
            if (arr == null || arr.entries == null) return valid;

            for (int i = 0; i < arr.entries.Count; i++)
            {
                DialogueEntrySO e = arr.entries[i];
                if (e == null || !e.enabled) continue;
                if (string.IsNullOrWhiteSpace(e.text) && e.voiceClip == null) continue;
                if (conditionEvaluator != null && !conditionEvaluator(e.conditions, ctx)) continue;
                if (history != null && history.IsEntryBlockedByCooldownOrOnce(e, now)) continue;
                valid.Add(e);
            }
            return valid;
        }

        private System.Random ResolveRng(DialogueArraySO arr, string arrayKey)
        {
            if (arr != null && arr.useFixedSeed)
            {
                if (!seededRngByArray.TryGetValue(arrayKey, out var r))
                {
                    r = new System.Random(arr.randomSeed);
                    seededRngByArray[arrayKey] = r;
                }
                return r;
            }
            return defaultRng;
        }
    }
}
