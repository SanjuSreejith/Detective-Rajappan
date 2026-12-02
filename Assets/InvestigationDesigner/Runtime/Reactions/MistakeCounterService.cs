using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    public struct MistakeRecordOutcome
    {
        public bool countedAsMistake;
        public bool isSamePairRepeat;
        public bool thresholdTriggered;
        public MistakeThresholdDefinition reachedThreshold;
        public int activeScopeCount;
        public int globalCount;
        public int suspectCount;
        public int boardCount;
    }

    /// <summary>
    /// Tracks investigation connection mistakes across Global, PerSuspectId, PerSuspectBoard,
    /// or IndependentGlobalAndPerSuspect scopes, supports same-pair filtering and cooldowns,
    /// evaluates configurable thresholds without unexpected repetition, and defaults to session-only storage.
    /// </summary>
    public class MistakeCounterService
    {
        [Serializable]
        private class PersistedScopeEntry
        {
            public string key;
            public int count;
        }

        [Serializable]
        private class PersistedMistakeState
        {
            public int globalCount;
            public List<PersistedScopeEntry> suspectCounts = new List<PersistedScopeEntry>();
            public List<PersistedScopeEntry> boardCounts = new List<PersistedScopeEntry>();
        }

        private readonly Func<double> timeProvider;

        private string activeCaseId = "default";
        private MistakeTrackingConfig config = new MistakeTrackingConfig();

        private int globalMistakeCount = 0;
        private readonly Dictionary<string, int> suspectMistakeCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<int, int> boardMistakeCounts = new Dictionary<int, int>();

        private readonly Dictionary<string, Dictionary<string, double>> seenPairsByScope =
            new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<int>> firedThresholdsByScope =
            new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);

        public int GlobalMistakeCount => globalMistakeCount;
        public MistakeTrackingConfig Config => config;

        public MistakeCounterService(MistakeTrackingConfig initialConfig = null, string caseId = "default", Func<double> timeProvider = null)
        {
            this.timeProvider = timeProvider ?? (() => (double)Time.unscaledTime);
            Configure(caseId, initialConfig);
        }

        public void Configure(string caseId, MistakeTrackingConfig trackingConfig)
        {
            activeCaseId = string.IsNullOrEmpty(caseId) ? "default" : caseId;
            config = trackingConfig ?? new MistakeTrackingConfig();
            if (config.persistAcrossSessions)
            {
                LoadFromDedicatedPrefs();
            }
        }

        public MistakeRecordOutcome RecordConnectionAttempt(
            bool isCorrect,
            bool isRemoval,
            string suspectId,
            int boardIndex,
            string cardAId,
            string cardBId)
        {
            var outcome = new MistakeRecordOutcome
            {
                globalCount = globalMistakeCount,
                suspectCount = GetSuspectMistakeCount(suspectId),
                boardCount = GetBoardMistakeCount(boardIndex),
                activeScopeCount = GetEffectiveMistakeCount(suspectId, boardIndex)
            };

            // Connection removals and correct connections NEVER count as mistakes.
            if (isRemoval || isCorrect)
                return outcome;

            double now = timeProvider();
            string scopeKey = ResolveScopeKey(suspectId, boardIndex);
            string pairKey = CanonicalPairKey(cardAId, cardBId);

            if (!seenPairsByScope.TryGetValue(scopeKey, out var pairTimestamps))
            {
                pairTimestamps = new Dictionary<string, double>(StringComparer.Ordinal);
                seenPairsByScope[scopeKey] = pairTimestamps;
            }

            double lastTime = double.NegativeInfinity;
            bool seenBefore = !string.IsNullOrEmpty(pairKey) && pairTimestamps.TryGetValue(pairKey, out lastTime);
            outcome.isSamePairRepeat = seenBefore;

            bool shouldCount = true;
            if (seenBefore)
            {
                switch (config.countingBehavior)
                {
                    case MistakeCountingBehavior.IgnoreRepeatedSamePair:
                        shouldCount = false;
                        break;
                    case MistakeCountingBehavior.CountRepeatedAfterCooldown:
                        shouldCount = (now - lastTime) >= config.repeatedPairCooldownSeconds;
                        break;
                    case MistakeCountingBehavior.CountAllAttempts:
                    default:
                        shouldCount = true;
                        break;
                }
            }

            if (!string.IsNullOrEmpty(pairKey) && shouldCount)
            {
                pairTimestamps[pairKey] = now;
            }

            if (!shouldCount)
            {
                outcome.countedAsMistake = false;
                return outcome;
            }

            // Increment counters according to configured scope
            globalMistakeCount++;

            if (!string.IsNullOrEmpty(suspectId))
            {
                suspectMistakeCounts.TryGetValue(suspectId, out int sCount);
                suspectMistakeCounts[suspectId] = sCount + 1;
            }

            boardMistakeCounts.TryGetValue(boardIndex, out int bCount);
            boardMistakeCounts[boardIndex] = bCount + 1;

            outcome.countedAsMistake = true;
            outcome.globalCount = globalMistakeCount;
            outcome.suspectCount = GetSuspectMistakeCount(suspectId);
            outcome.boardCount = GetBoardMistakeCount(boardIndex);
            outcome.activeScopeCount = GetEffectiveMistakeCount(suspectId, boardIndex);

            // Evaluate thresholds (pick highest matching un-fired threshold; never fire multiple for the same mistake)
            var matchedThreshold = EvaluateThresholdForScope(scopeKey, suspectId, outcome.activeScopeCount);
            if (matchedThreshold != null)
            {
                outcome.thresholdTriggered = true;
                outcome.reachedThreshold = matchedThreshold;
            }

            if (config.persistAcrossSessions)
            {
                SaveToDedicatedPrefs();
            }

            return outcome;
        }

        public int GetSuspectMistakeCount(string suspectId)
        {
            if (string.IsNullOrEmpty(suspectId)) return 0;
            return suspectMistakeCounts.TryGetValue(suspectId, out int c) ? c : 0;
        }

        public int GetBoardMistakeCount(int boardIndex)
        {
            return boardMistakeCounts.TryGetValue(boardIndex, out int c) ? c : 0;
        }

        public int GetEffectiveMistakeCount(string suspectId, int boardIndex)
        {
            switch (config.scope)
            {
                case MistakeScope.Global:
                    return globalMistakeCount;
                case MistakeScope.PerSuspectId:
                    return GetSuspectMistakeCount(suspectId);
                case MistakeScope.IndependentGlobalAndPerSuspect:
                    return GetSuspectMistakeCount(suspectId);
                case MistakeScope.PerSuspectBoard:
                default:
                    return GetBoardMistakeCount(boardIndex);
            }
        }

        public void OnSuspectSwitched(string newSuspectId, int newBoardIndex)
        {
            if (config == null || !config.resetOnSuspectSwitch) return;

            suspectMistakeCounts.Clear();
            boardMistakeCounts.Clear();
            seenPairsByScope.Clear();
            firedThresholdsByScope.Clear();

            if (config.scope == MistakeScope.Global)
                globalMistakeCount = 0;

            if (config.persistAcrossSessions)
                SaveToDedicatedPrefs();
        }

        public void OnCaseSwitched(string newCaseId, MistakeTrackingConfig newConfig = null)
        {
            bool shouldReset = config == null || config.resetOnCaseSwitch;
            if (shouldReset)
            {
                ResetSession(clearPersisted: false);
            }
            Configure(newCaseId, newConfig ?? config);
        }

        public void OnBoardReopened()
        {
            if (config != null && config.resetOnBoardReopen)
            {
                ResetSession(clearPersisted: false);
            }
        }

        public void OnInvestigationRestarted()
        {
            if (config == null || config.resetOnInvestigationRestart)
            {
                ResetSession(clearPersisted: config != null && config.persistAcrossSessions);
            }
        }

        public void ResetSession(bool clearPersisted = false)
        {
            globalMistakeCount = 0;
            suspectMistakeCounts.Clear();
            boardMistakeCounts.Clear();
            seenPairsByScope.Clear();
            firedThresholdsByScope.Clear();

            if (clearPersisted)
            {
                PlayerPrefs.DeleteKey(GetDedicatedPrefsKey());
                PlayerPrefs.Save();
            }
        }

        private MistakeThresholdDefinition EvaluateThresholdForScope(string scopeKey, string suspectId, int count)
        {
            List<MistakeThresholdDefinition> candidates = GetApplicableThresholds(suspectId);
            if (candidates == null || candidates.Count == 0) return null;

            if (!firedThresholdsByScope.TryGetValue(scopeKey, out var fired))
            {
                fired = new HashSet<int>();
                firedThresholdsByScope[scopeKey] = fired;
            }

            MistakeThresholdDefinition best = null;
            for (int i = 0; i < candidates.Count; i++)
            {
                var def = candidates[i];
                if (def == null || def.mistakeCount <= 0) continue;
                if (count < def.mistakeCount) continue;
                if (fired.Contains(def.mistakeCount)) continue;

                if (best == null ||
                    def.priority > best.priority ||
                    (def.priority == best.priority && def.mistakeCount > best.mistakeCount))
                {
                    best = def;
                }
            }

            if (best != null)
            {
                // Mark this and any lower skipped threshold counts as handled so only one reaction triggers per mistake.
                for (int i = 0; i < candidates.Count; i++)
                {
                    var def = candidates[i];
                    if (def != null && def.mistakeCount > 0 && count >= def.mistakeCount)
                    {
                        fired.Add(def.mistakeCount);
                    }
                }
            }

            return best;
        }

        private List<MistakeThresholdDefinition> GetApplicableThresholds(string suspectId)
        {
            if (config == null) return null;

            if (!string.IsNullOrEmpty(suspectId) && config.perSuspectOverrides != null)
            {
                for (int i = 0; i < config.perSuspectOverrides.Count; i++)
                {
                    var ov = config.perSuspectOverrides[i];
                    if (ov != null && ov.suspectId == suspectId && ov.thresholds != null && ov.thresholds.Count > 0)
                        return ov.thresholds;
                }
            }

            return config.thresholds;
        }

        private string ResolveScopeKey(string suspectId, int boardIndex)
        {
            switch (config.scope)
            {
                case MistakeScope.Global:
                    return "GLOBAL";
                case MistakeScope.PerSuspectId:
                case MistakeScope.IndependentGlobalAndPerSuspect:
                    return $"SUSPECT:{suspectId}";
                case MistakeScope.PerSuspectBoard:
                default:
                    return $"BOARD:{boardIndex}";
            }
        }

        private static string CanonicalPairKey(string cardA, string cardB)
        {
            if (string.IsNullOrEmpty(cardA) || string.IsNullOrEmpty(cardB))
                return "";

            return string.Compare(cardA, cardB, StringComparison.Ordinal) <= 0
                ? $"{cardA}|{cardB}"
                : $"{cardB}|{cardA}";
        }

        private string GetDedicatedPrefsKey()
        {
            string prefix = string.IsNullOrWhiteSpace(config?.persistenceKeyPrefix)
                ? "ID_MistakeState_v1"
                : config.persistenceKeyPrefix;
            return $"{prefix}_{activeCaseId}";
        }

        private void SaveToDedicatedPrefs()
        {
            var data = new PersistedMistakeState { globalCount = globalMistakeCount };
            foreach (var kv in suspectMistakeCounts)
                data.suspectCounts.Add(new PersistedScopeEntry { key = kv.Key, count = kv.Value });
            foreach (var kv in boardMistakeCounts)
                data.boardCounts.Add(new PersistedScopeEntry { key = kv.Key.ToString(), count = kv.Value });

            PlayerPrefs.SetString(GetDedicatedPrefsKey(), JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        private void LoadFromDedicatedPrefs()
        {
            string raw = PlayerPrefs.GetString(GetDedicatedPrefsKey(), "");
            if (string.IsNullOrEmpty(raw)) return;

            try
            {
                var data = JsonUtility.FromJson<PersistedMistakeState>(raw);
                if (data == null) return;

                globalMistakeCount = data.globalCount;
                suspectMistakeCounts.Clear();
                boardMistakeCounts.Clear();

                if (data.suspectCounts != null)
                {
                    foreach (var s in data.suspectCounts)
                    {
                        if (!string.IsNullOrEmpty(s.key))
                            suspectMistakeCounts[s.key] = s.count;
                    }
                }

                if (data.boardCounts != null)
                {
                    foreach (var b in data.boardCounts)
                    {
                        if (int.TryParse(b.key, out int boardIdx))
                            boardMistakeCounts[boardIdx] = b.count;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MistakeCounterService] Failed to parse persisted mistake state: {ex.Message}");
            }
        }
    }
}
