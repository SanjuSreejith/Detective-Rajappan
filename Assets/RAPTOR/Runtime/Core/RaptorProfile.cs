using System;
using UnityEngine;

namespace RAPTOR
{
    /// <summary>
    /// Configurable weights, spatial thresholds, and visibility caching settings
    /// used by <see cref="RaptorPerceptualScorer"/>.
    /// </summary>
    [Serializable]
    public struct RaptorPerceptualScoringSettings
    {
        [Header("Baseline Perceptual Weights")]
        [Min(0f)] public float distanceWeight;
        [Min(0f)] public float fovWeight;
        [Min(0f)] public float visibilityWeight;
        [Min(0f)] public float gameplayRelevanceWeight;

        [Header("Event / Encounter Additive Boosts")]
        [Min(0f)] public float activeInteractionBoost;
        [Min(0f)] public float activeEncounterBoost;

        [Header("Distance & Field of View")]
        [Min(0f)] public float nearFullDistance;
        [Min(0.5f)] public float maxRelevantDistance;
        [Range(10f, 180f)] public float fallbackFovDegrees;
        [Range(0f, 90f)] public float peripheralFovMarginDegrees;
        public bool useObserverCameraFov;

        [Header("Staggered Line-of-Sight Caching")]
        public bool enableVisibilityChecks;
        [Min(0f)] public float visibilityCacheDurationSeconds;
        [Min(0)] public int maxVisibilityChecksPerEvaluation;
        public LayerMask visibilityBlockerMask;

        public void Validate()
        {
            distanceWeight = SanitizeNonNegative(distanceWeight, 0.45f);
            fovWeight = SanitizeNonNegative(fovWeight, 0.25f);
            visibilityWeight = SanitizeNonNegative(visibilityWeight, 0.15f);
            gameplayRelevanceWeight = SanitizeNonNegative(gameplayRelevanceWeight, 0.15f);
            activeInteractionBoost = SanitizeNonNegative(activeInteractionBoost, 0.40f);
            activeEncounterBoost = SanitizeNonNegative(activeEncounterBoost, 0.60f);

            nearFullDistance = SanitizeNonNegative(nearFullDistance, 5f);
            if (float.IsNaN(maxRelevantDistance) || float.IsInfinity(maxRelevantDistance) || maxRelevantDistance < nearFullDistance + 1f)
                maxRelevantDistance = Mathf.Max(25f, nearFullDistance + 5f);

            fallbackFovDegrees = float.IsNaN(fallbackFovDegrees) ? 90f : Mathf.Clamp(fallbackFovDegrees, 10f, 180f);
            peripheralFovMarginDegrees = float.IsNaN(peripheralFovMarginDegrees) ? 25f : Mathf.Clamp(peripheralFovMarginDegrees, 0f, 90f);

            visibilityCacheDurationSeconds = SanitizeNonNegative(visibilityCacheDurationSeconds, 0.35f);
            if (maxVisibilityChecksPerEvaluation < 0)
                maxVisibilityChecksPerEvaluation = 0;
        }

        private static float SanitizeNonNegative(float v, float fallback)
        {
            if (float.IsNaN(v) || float.IsInfinity(v))
                return fallback;
            return v < 0f ? 0f : v;
        }

        public static RaptorPerceptualScoringSettings CreatePreset(RaptorProfilePreset preset)
        {
            switch (preset)
            {
                case RaptorProfilePreset.LowEnd:
                    return new RaptorPerceptualScoringSettings
                    {
                        distanceWeight = 0.50f,
                        fovWeight = 0.25f,
                        visibilityWeight = 0.10f,
                        gameplayRelevanceWeight = 0.15f,
                        activeInteractionBoost = 0.40f,
                        activeEncounterBoost = 0.60f,
                        nearFullDistance = 4f,
                        maxRelevantDistance = 22f,
                        fallbackFovDegrees = 85f,
                        peripheralFovMarginDegrees = 20f,
                        useObserverCameraFov = true,
                        enableVisibilityChecks = true,
                        visibilityCacheDurationSeconds = 0.60f,
                        maxVisibilityChecksPerEvaluation = 2,
                        visibilityBlockerMask = Physics.DefaultRaycastLayers
                    };

                case RaptorProfilePreset.HighEnd:
                    return new RaptorPerceptualScoringSettings
                    {
                        distanceWeight = 0.40f,
                        fovWeight = 0.25f,
                        visibilityWeight = 0.20f,
                        gameplayRelevanceWeight = 0.15f,
                        activeInteractionBoost = 0.40f,
                        activeEncounterBoost = 0.60f,
                        nearFullDistance = 7f,
                        maxRelevantDistance = 40f,
                        fallbackFovDegrees = 95f,
                        peripheralFovMarginDegrees = 30f,
                        useObserverCameraFov = true,
                        enableVisibilityChecks = true,
                        visibilityCacheDurationSeconds = 0.20f,
                        maxVisibilityChecksPerEvaluation = 8,
                        visibilityBlockerMask = Physics.DefaultRaycastLayers
                    };

                case RaptorProfilePreset.Custom:
                case RaptorProfilePreset.Balanced:
                default:
                    return new RaptorPerceptualScoringSettings
                    {
                        distanceWeight = 0.45f,
                        fovWeight = 0.25f,
                        visibilityWeight = 0.15f,
                        gameplayRelevanceWeight = 0.15f,
                        activeInteractionBoost = 0.40f,
                        activeEncounterBoost = 0.60f,
                        nearFullDistance = 5f,
                        maxRelevantDistance = 30f,
                        fallbackFovDegrees = 90f,
                        peripheralFovMarginDegrees = 25f,
                        useObserverCameraFov = true,
                        enableVisibilityChecks = true,
                        visibilityCacheDurationSeconds = 0.35f,
                        maxVisibilityChecksPerEvaluation = 4,
                        visibilityBlockerMask = Physics.DefaultRaycastLayers
                    };
            }
        }
    }

    /// <summary>
    /// Configurable tier update intervals, score thresholds, and transition hysteresis
    /// parameters for <see cref="RaptorAdaptiveManager"/>.
    /// </summary>
    [Serializable]
    public struct RaptorAdaptiveSimulationSettings
    {
        [Header("Evaluation Scheduling")]
        [Min(0.01f)] public float evaluationIntervalSeconds;
        [Min(0.05f)] public float adaptiveMaxDeferralSeconds;
        [Min(0)] public int maxEntitiesEvaluatedPerStep;

        [Header("Simulation Tier Update Intervals (seconds)")]
        [Min(0f)] public float fullIntervalSeconds;
        [Min(0f)] public float reducedIntervalSeconds;
        [Min(0f)] public float lightweightIntervalSeconds;
        [Min(0f)] public float dormantIntervalSeconds;
        [Tooltip("When enabled, Dormant tier pauses periodic scheduled ticks and relies on immediate wakeup or re-evaluation promotion.")]
        public bool dormantEventDrivenOnly;

        [Header("Score Thresholds & Hysteresis")]
        [Range(0f, 1f)] public float fullThreshold;
        [Range(0f, 1f)] public float reducedThreshold;
        [Range(0f, 1f)] public float lightweightThreshold;
        [Range(0f, 0.25f)] public float scoreHysteresisMargin;

        [Header("Transition Cooldowns (seconds)")]
        [Min(0f)] public float upgradeCooldownSeconds;
        [Min(0f)] public float downgradeCooldownSeconds;

        public void Validate()
        {
            if (float.IsNaN(evaluationIntervalSeconds) || float.IsInfinity(evaluationIntervalSeconds) || evaluationIntervalSeconds < 0.01f)
                evaluationIntervalSeconds = 0.12f;

            if (float.IsNaN(adaptiveMaxDeferralSeconds) || float.IsInfinity(adaptiveMaxDeferralSeconds) || adaptiveMaxDeferralSeconds < evaluationIntervalSeconds)
                adaptiveMaxDeferralSeconds = Mathf.Max(0.25f, evaluationIntervalSeconds * 2f);

            if (maxEntitiesEvaluatedPerStep < 0)
                maxEntitiesEvaluatedPerStep = 0;

            fullIntervalSeconds = SanitizeNonNegative(fullIntervalSeconds, 0f);
            reducedIntervalSeconds = Mathf.Max(fullIntervalSeconds, SanitizeNonNegative(reducedIntervalSeconds, 0.08f));
            lightweightIntervalSeconds = Mathf.Max(reducedIntervalSeconds, SanitizeNonNegative(lightweightIntervalSeconds, 0.35f));
            dormantIntervalSeconds = Mathf.Max(lightweightIntervalSeconds, SanitizeNonNegative(dormantIntervalSeconds, 1.50f));

            lightweightThreshold = float.IsNaN(lightweightThreshold) ? 0.15f : Mathf.Clamp01(lightweightThreshold);
            reducedThreshold = float.IsNaN(reducedThreshold) ? 0.40f : Mathf.Clamp(reducedThreshold, lightweightThreshold, 1f);
            fullThreshold = float.IsNaN(fullThreshold) ? 0.70f : Mathf.Clamp(fullThreshold, reducedThreshold, 1f);
            scoreHysteresisMargin = float.IsNaN(scoreHysteresisMargin) ? 0.06f : Mathf.Clamp(scoreHysteresisMargin, 0f, 0.25f);

            upgradeCooldownSeconds = SanitizeNonNegative(upgradeCooldownSeconds, 0f);
            downgradeCooldownSeconds = SanitizeNonNegative(downgradeCooldownSeconds, 1.0f);
        }

        private static float SanitizeNonNegative(float v, float fallback)
        {
            if (float.IsNaN(v) || float.IsInfinity(v))
                return fallback;
            return v < 0f ? 0f : v;
        }

        public static RaptorAdaptiveSimulationSettings CreatePreset(RaptorProfilePreset preset)
        {
            switch (preset)
            {
                case RaptorProfilePreset.LowEnd:
                    return new RaptorAdaptiveSimulationSettings
                    {
                        evaluationIntervalSeconds = 0.20f,
                        adaptiveMaxDeferralSeconds = 0.50f,
                        maxEntitiesEvaluatedPerStep = 12,
                        fullIntervalSeconds = 0f,
                        reducedIntervalSeconds = 0.15f,
                        lightweightIntervalSeconds = 0.50f,
                        dormantIntervalSeconds = 2.50f,
                        dormantEventDrivenOnly = false,
                        fullThreshold = 0.75f,
                        reducedThreshold = 0.45f,
                        lightweightThreshold = 0.20f,
                        scoreHysteresisMargin = 0.06f,
                        upgradeCooldownSeconds = 0.10f,
                        downgradeCooldownSeconds = 0.75f
                    };

                case RaptorProfilePreset.HighEnd:
                    return new RaptorAdaptiveSimulationSettings
                    {
                        evaluationIntervalSeconds = 0.08f,
                        adaptiveMaxDeferralSeconds = 0.25f,
                        maxEntitiesEvaluatedPerStep = 48,
                        fullIntervalSeconds = 0f,
                        reducedIntervalSeconds = 0.04f,
                        lightweightIntervalSeconds = 0.20f,
                        dormantIntervalSeconds = 1.00f,
                        dormantEventDrivenOnly = false,
                        fullThreshold = 0.65f,
                        reducedThreshold = 0.35f,
                        lightweightThreshold = 0.12f,
                        scoreHysteresisMargin = 0.05f,
                        upgradeCooldownSeconds = 0f,
                        downgradeCooldownSeconds = 1.50f
                    };

                case RaptorProfilePreset.Custom:
                case RaptorProfilePreset.Balanced:
                default:
                    return new RaptorAdaptiveSimulationSettings
                    {
                        evaluationIntervalSeconds = 0.12f,
                        adaptiveMaxDeferralSeconds = 0.35f,
                        maxEntitiesEvaluatedPerStep = 24,
                        fullIntervalSeconds = 0f,
                        reducedIntervalSeconds = 0.08f,
                        lightweightIntervalSeconds = 0.35f,
                        dormantIntervalSeconds = 1.50f,
                        dormantEventDrivenOnly = false,
                        fullThreshold = 0.70f,
                        reducedThreshold = 0.40f,
                        lightweightThreshold = 0.15f,
                        scoreHysteresisMargin = 0.06f,
                        upgradeCooldownSeconds = 0.05f,
                        downgradeCooldownSeconds = 1.10f
                    };
            }
        }
    }

    /// <summary>
    /// Configurable room/zone relevance thresholds, connected-room pre-warming,
    /// adaptive score boosts, and tier mappings for <see cref="RaptorZoneManager"/>.
    /// </summary>
    [Serializable]
    public struct RaptorZoneSettings
    {
        [Header("Zone Evaluation Scheduling")]
        [Min(0.01f)] public float evaluationIntervalSeconds;
        [Min(0.05f)] public float maxDeferralSeconds;

        [Header("Spatial Distances & Hysteresis")]
        [Min(0.5f)] public float nearbyZoneDistance;
        [Min(1f)] public float maxRelevantZoneDistance;
        [Min(0f)] public float nearbyHysteresisMargin;
        [Min(0f)] public float zoneDowngradeCooldownSeconds;
        public bool usePositionBoundsFallback;

        [Header("Zone Tier Mapping")]
        [Tooltip("When true, rooms directly connected to the player's current room stay at Full tier instead of Reduced.")]
        public bool prewarmConnectedZonesAtFull;
        public RaptorSimulationTier nearbyZoneTier;
        public RaptorSimulationTier distantZoneTier;

        [Header("Adaptive Manager Integration")]
        public bool allowZoneAdaptiveBoosts;
        [Range(0f, 1f)] public float currentZoneScoreBoost;
        [Range(0f, 1f)] public float connectedZoneScoreBoost;
        [Range(0f, 1f)] public float nearbyZoneScoreBoost;

        public void Validate()
        {
            if (float.IsNaN(evaluationIntervalSeconds) || float.IsInfinity(evaluationIntervalSeconds) || evaluationIntervalSeconds < 0.01f)
                evaluationIntervalSeconds = 0.15f;

            if (float.IsNaN(maxDeferralSeconds) || float.IsInfinity(maxDeferralSeconds) || maxDeferralSeconds < evaluationIntervalSeconds)
                maxDeferralSeconds = Mathf.Max(0.30f, evaluationIntervalSeconds * 2f);

            nearbyZoneDistance = SanitizeNonNegative(nearbyZoneDistance, 12f);
            if (nearbyZoneDistance < 0.5f)
                nearbyZoneDistance = 0.5f;

            if (float.IsNaN(maxRelevantZoneDistance) || float.IsInfinity(maxRelevantZoneDistance) || maxRelevantZoneDistance < nearbyZoneDistance + 1f)
                maxRelevantZoneDistance = Mathf.Max(25f, nearbyZoneDistance + 10f);

            nearbyHysteresisMargin = SanitizeNonNegative(nearbyHysteresisMargin, 1.5f);
            zoneDowngradeCooldownSeconds = SanitizeNonNegative(zoneDowngradeCooldownSeconds, 0.75f);

            if (nearbyZoneTier < RaptorSimulationTier.Full || nearbyZoneTier > RaptorSimulationTier.Dormant)
                nearbyZoneTier = RaptorSimulationTier.Lightweight;

            if (distantZoneTier < nearbyZoneTier || distantZoneTier > RaptorSimulationTier.Dormant)
                distantZoneTier = RaptorSimulationTier.Dormant;

            currentZoneScoreBoost = SanitizeClamped01(currentZoneScoreBoost, 0.30f);
            connectedZoneScoreBoost = SanitizeClamped01(connectedZoneScoreBoost, 0.15f);
            nearbyZoneScoreBoost = SanitizeClamped01(nearbyZoneScoreBoost, 0.05f);
        }

        private static float SanitizeNonNegative(float v, float fallback)
        {
            if (float.IsNaN(v) || float.IsInfinity(v))
                return fallback;
            return v < 0f ? 0f : v;
        }

        private static float SanitizeClamped01(float v, float fallback)
        {
            if (float.IsNaN(v) || float.IsInfinity(v))
                return fallback;
            return Mathf.Clamp01(v);
        }

        public static RaptorZoneSettings CreatePreset(RaptorProfilePreset preset)
        {
            switch (preset)
            {
                case RaptorProfilePreset.LowEnd:
                    return new RaptorZoneSettings
                    {
                        evaluationIntervalSeconds = 0.25f,
                        maxDeferralSeconds = 0.55f,
                        nearbyZoneDistance = 8f,
                        maxRelevantZoneDistance = 24f,
                        nearbyHysteresisMargin = 1.0f,
                        zoneDowngradeCooldownSeconds = 0.50f,
                        usePositionBoundsFallback = true,
                        prewarmConnectedZonesAtFull = false,
                        nearbyZoneTier = RaptorSimulationTier.Lightweight,
                        distantZoneTier = RaptorSimulationTier.Dormant,
                        allowZoneAdaptiveBoosts = true,
                        currentZoneScoreBoost = 0.30f,
                        connectedZoneScoreBoost = 0.12f,
                        nearbyZoneScoreBoost = 0.04f
                    };

                case RaptorProfilePreset.HighEnd:
                    return new RaptorZoneSettings
                    {
                        evaluationIntervalSeconds = 0.10f,
                        maxDeferralSeconds = 0.25f,
                        nearbyZoneDistance = 18f,
                        maxRelevantZoneDistance = 50f,
                        nearbyHysteresisMargin = 2.0f,
                        zoneDowngradeCooldownSeconds = 1.0f,
                        usePositionBoundsFallback = true,
                        prewarmConnectedZonesAtFull = true,
                        nearbyZoneTier = RaptorSimulationTier.Reduced,
                        distantZoneTier = RaptorSimulationTier.Lightweight,
                        allowZoneAdaptiveBoosts = true,
                        currentZoneScoreBoost = 0.35f,
                        connectedZoneScoreBoost = 0.20f,
                        nearbyZoneScoreBoost = 0.08f
                    };

                case RaptorProfilePreset.Custom:
                case RaptorProfilePreset.Balanced:
                default:
                    return new RaptorZoneSettings
                    {
                        evaluationIntervalSeconds = 0.15f,
                        maxDeferralSeconds = 0.40f,
                        nearbyZoneDistance = 12f,
                        maxRelevantZoneDistance = 35f,
                        nearbyHysteresisMargin = 1.5f,
                        zoneDowngradeCooldownSeconds = 0.75f,
                        usePositionBoundsFallback = true,
                        prewarmConnectedZonesAtFull = false,
                        nearbyZoneTier = RaptorSimulationTier.Lightweight,
                        distantZoneTier = RaptorSimulationTier.Dormant,
                        allowZoneAdaptiveBoosts = true,
                        currentZoneScoreBoost = 0.30f,
                        connectedZoneScoreBoost = 0.15f,
                        nearbyZoneScoreBoost = 0.05f
                    };
            }
        }
    }

    /// <summary>
    /// Configurable secondary camera and mirror scheduling, RenderTexture scaling,
    /// and Dormant suspension settings used by <see cref="RaptorCameraManager"/>.
    /// </summary>
    [Serializable]
    public struct RaptorCameraOptimizationSettings
    {
        [Header("Evaluation Scheduling")]
        [Min(0.01f)] public float evaluationIntervalSeconds;
        [Min(0.05f)] public float maxDeferralSeconds;

        [Header("Render Intervals by Tier (seconds)")]
        [Min(0f)] public float fullIntervalSeconds;
        [Min(0.01f)] public float reducedIntervalSeconds;
        [Min(0.02f)] public float lightweightIntervalSeconds;
        [Min(0.05f)] public float dormantIntervalSeconds;

        [Header("RenderTexture Resolution Scaling")]
        public bool allowRenderTextureScaling;
        [Range(0.25f, 1f)] public float reducedResolutionScale;
        [Range(0.25f, 1f)] public float lightweightResolutionScale;

        [Header("Scheduling Policies & Hysteresis")]
        public bool allowDormantSuspension;
        public bool updateOnMovementOnlyInLightweight;
        [Range(0f, 1f)] public float fullThreshold;
        [Range(0f, 1f)] public float reducedThreshold;
        [Range(0f, 1f)] public float lightweightThreshold;
        [Range(0f, 0.25f)] public float scoreHysteresisMargin;
        [Min(0f)] public float upgradeCooldownSeconds;
        [Min(0f)] public float downgradeCooldownSeconds;

        public void Validate()
        {
            if (float.IsNaN(evaluationIntervalSeconds) || float.IsInfinity(evaluationIntervalSeconds) || evaluationIntervalSeconds < 0.01f)
                evaluationIntervalSeconds = 0.15f;

            if (float.IsNaN(maxDeferralSeconds) || float.IsInfinity(maxDeferralSeconds) || maxDeferralSeconds < evaluationIntervalSeconds)
                maxDeferralSeconds = Mathf.Max(0.30f, evaluationIntervalSeconds * 2f);

            fullIntervalSeconds = SanitizeNonNegative(fullIntervalSeconds, 0f);
            reducedIntervalSeconds = Mathf.Max(0.016f, SanitizeNonNegative(reducedIntervalSeconds, 0.05f));
            lightweightIntervalSeconds = Mathf.Max(reducedIntervalSeconds, SanitizeNonNegative(lightweightIntervalSeconds, 0.20f));
            dormantIntervalSeconds = Mathf.Max(lightweightIntervalSeconds, SanitizeNonNegative(dormantIntervalSeconds, 1.00f));

            reducedResolutionScale = float.IsNaN(reducedResolutionScale) ? 0.85f : Mathf.Clamp(reducedResolutionScale, 0.25f, 1f);
            lightweightResolutionScale = float.IsNaN(lightweightResolutionScale) ? 0.60f : Mathf.Clamp(lightweightResolutionScale, 0.25f, reducedResolutionScale);

            lightweightThreshold = float.IsNaN(lightweightThreshold) ? 0.20f : Mathf.Clamp01(lightweightThreshold);
            reducedThreshold = float.IsNaN(reducedThreshold) ? 0.45f : Mathf.Clamp(reducedThreshold, lightweightThreshold, 1f);
            fullThreshold = float.IsNaN(fullThreshold) ? 0.75f : Mathf.Clamp(fullThreshold, reducedThreshold, 1f);
            scoreHysteresisMargin = float.IsNaN(scoreHysteresisMargin) ? 0.06f : Mathf.Clamp(scoreHysteresisMargin, 0f, 0.25f);

            upgradeCooldownSeconds = SanitizeNonNegative(upgradeCooldownSeconds, 0f);
            downgradeCooldownSeconds = SanitizeNonNegative(downgradeCooldownSeconds, 0.90f);
        }

        private static float SanitizeNonNegative(float v, float fallback)
        {
            if (float.IsNaN(v) || float.IsInfinity(v))
                return fallback;
            return v < 0f ? 0f : v;
        }

        public static RaptorCameraOptimizationSettings CreatePreset(RaptorProfilePreset preset)
        {
            switch (preset)
            {
                case RaptorProfilePreset.LowEnd:
                    return new RaptorCameraOptimizationSettings
                    {
                        evaluationIntervalSeconds = 0.20f,
                        maxDeferralSeconds = 0.45f,
                        fullIntervalSeconds = 0f,
                        reducedIntervalSeconds = 0.08f,
                        lightweightIntervalSeconds = 0.30f,
                        dormantIntervalSeconds = 1.50f,
                        allowRenderTextureScaling = true,
                        reducedResolutionScale = 0.75f,
                        lightweightResolutionScale = 0.50f,
                        allowDormantSuspension = true,
                        updateOnMovementOnlyInLightweight = true,
                        fullThreshold = 0.78f,
                        reducedThreshold = 0.50f,
                        lightweightThreshold = 0.25f,
                        scoreHysteresisMargin = 0.06f,
                        upgradeCooldownSeconds = 0f,
                        downgradeCooldownSeconds = 0.60f
                    };

                case RaptorProfilePreset.HighEnd:
                    return new RaptorCameraOptimizationSettings
                    {
                        evaluationIntervalSeconds = 0.10f,
                        maxDeferralSeconds = 0.25f,
                        fullIntervalSeconds = 0f,
                        reducedIntervalSeconds = 0.033f,
                        lightweightIntervalSeconds = 0.12f,
                        dormantIntervalSeconds = 0.75f,
                        allowRenderTextureScaling = true,
                        reducedResolutionScale = 1.00f,
                        lightweightResolutionScale = 0.75f,
                        allowDormantSuspension = true,
                        updateOnMovementOnlyInLightweight = true,
                        fullThreshold = 0.68f,
                        reducedThreshold = 0.40f,
                        lightweightThreshold = 0.15f,
                        scoreHysteresisMargin = 0.05f,
                        upgradeCooldownSeconds = 0f,
                        downgradeCooldownSeconds = 1.25f
                    };

                case RaptorProfilePreset.Custom:
                case RaptorProfilePreset.Balanced:
                default:
                    return new RaptorCameraOptimizationSettings
                    {
                        evaluationIntervalSeconds = 0.15f,
                        maxDeferralSeconds = 0.35f,
                        fullIntervalSeconds = 0f,
                        reducedIntervalSeconds = 0.05f,
                        lightweightIntervalSeconds = 0.20f,
                        dormantIntervalSeconds = 1.00f,
                        allowRenderTextureScaling = true,
                        reducedResolutionScale = 0.85f,
                        lightweightResolutionScale = 0.60f,
                        allowDormantSuspension = true,
                        updateOnMovementOnlyInLightweight = true,
                        fullThreshold = 0.75f,
                        reducedThreshold = 0.45f,
                        lightweightThreshold = 0.20f,
                        scoreHysteresisMargin = 0.06f,
                        upgradeCooldownSeconds = 0f,
                        downgradeCooldownSeconds = 0.90f
                    };
            }
        }
    }

    /// <summary>
    /// Value-type configuration payload for RAPTOR Core, Scheduler, Adaptive Simulation, Zones, Cameras, and Monitor.
    /// Can be authored as a <see cref="RaptorProfile"/> asset or created from a preset
    /// at runtime with zero heap allocation.
    /// </summary>
    [Serializable]
    public struct RaptorProfileData
    {
        public RaptorProfilePreset preset;

        [Header("Frame & Cooperative Soft Budget")]
        [Tooltip("Target frame duration in ms used only as a reference for pressure estimation (e.g. 16.667 for 60 FPS).")]
        [Min(1f)]
        public float targetFrameTimeMs;

        [Tooltip("Soft execution budget in ms for non-critical scheduled workloads per frame. Does not guarantee hard preemption.")]
        [Min(0f)]
        public float softExecutionBudgetMs;

        [Tooltip("Soft cap on non-critical scheduled workloads executed per frame (0 = no count cap).")]
        [Min(0)]
        public int maxWorkloadsPerFrame;

        [Tooltip("If true, Critical workloads execute whenever due regardless of remaining soft budget.")]
        public bool bypassBudgetForCriticalWorkloads;

        [Tooltip("If true, workloads whose maxDeferralSeconds deadline has elapsed execute even when soft budget is reached.")]
        public bool enforceMaxDeferralDeadlines;

        [Header("Diagnostics & Overhead Measurement")]
        [Tooltip("Measures each executed workload individually so scheduler bookkeeping overhead can be isolated from callback work.")]
        public bool measureIndividualWorkloads;

        [Tooltip("Number of recent frames retained in the diagnostics ring buffer.")]
        [Range(16, 512)]
        public int diagnosticsWindowSize;

        [Tooltip("Reads Unity FrameTimingManager metrics when supported by the active platform/settings.")]
        public bool captureUnityFrameTiming;

        [Header("Phase 2: Perceptual Scoring")]
        public RaptorPerceptualScoringSettings perceptualScoring;

        [Header("Phase 2: Adaptive Simulation")]
        public RaptorAdaptiveSimulationSettings adaptiveSimulation;

        [Header("Phase 3: Room & Zone Simulation")]
        public RaptorZoneSettings zoneSimulation;

        [Header("Phase 4: Secondary Camera & Mirror Optimization")]
        public RaptorCameraOptimizationSettings cameraOptimization;

        /// <summary>
        /// Sanitizes inspector or serialized values into safe runtime ranges.
        /// </summary>
        public void Validate()
        {
            if (float.IsNaN(targetFrameTimeMs) || float.IsInfinity(targetFrameTimeMs) || targetFrameTimeMs < 1f)
                targetFrameTimeMs = 16.667f;

            if (float.IsNaN(softExecutionBudgetMs) || float.IsInfinity(softExecutionBudgetMs) || softExecutionBudgetMs < 0f)
                softExecutionBudgetMs = 0f;

            if (maxWorkloadsPerFrame < 0)
                maxWorkloadsPerFrame = 0;

            diagnosticsWindowSize = Mathf.Clamp(diagnosticsWindowSize <= 0 ? 120 : diagnosticsWindowSize, 16, 512);

            perceptualScoring.Validate();
            adaptiveSimulation.Validate();
            zoneSimulation.Validate();
            cameraOptimization.Validate();
        }

        public static RaptorProfileData CreatePreset(RaptorProfilePreset preset)
        {
            RaptorProfilePreset resolved = preset == RaptorProfilePreset.Custom ? RaptorProfilePreset.Custom : preset;
            switch (preset)
            {
                case RaptorProfilePreset.LowEnd:
                    return new RaptorProfileData
                    {
                        preset = RaptorProfilePreset.LowEnd,
                        targetFrameTimeMs = 33.333f,
                        softExecutionBudgetMs = 1.0f,
                        maxWorkloadsPerFrame = 8,
                        bypassBudgetForCriticalWorkloads = true,
                        enforceMaxDeferralDeadlines = true,
                        measureIndividualWorkloads = true,
                        diagnosticsWindowSize = 90,
                        captureUnityFrameTiming = true,
                        perceptualScoring = RaptorPerceptualScoringSettings.CreatePreset(RaptorProfilePreset.LowEnd),
                        adaptiveSimulation = RaptorAdaptiveSimulationSettings.CreatePreset(RaptorProfilePreset.LowEnd),
                        zoneSimulation = RaptorZoneSettings.CreatePreset(RaptorProfilePreset.LowEnd),
                        cameraOptimization = RaptorCameraOptimizationSettings.CreatePreset(RaptorProfilePreset.LowEnd)
                    };

                case RaptorProfilePreset.HighEnd:
                    return new RaptorProfileData
                    {
                        preset = RaptorProfilePreset.HighEnd,
                        targetFrameTimeMs = 16.667f,
                        softExecutionBudgetMs = 4.0f,
                        maxWorkloadsPerFrame = 32,
                        bypassBudgetForCriticalWorkloads = true,
                        enforceMaxDeferralDeadlines = true,
                        measureIndividualWorkloads = true,
                        diagnosticsWindowSize = 180,
                        captureUnityFrameTiming = true,
                        perceptualScoring = RaptorPerceptualScoringSettings.CreatePreset(RaptorProfilePreset.HighEnd),
                        adaptiveSimulation = RaptorAdaptiveSimulationSettings.CreatePreset(RaptorProfilePreset.HighEnd),
                        zoneSimulation = RaptorZoneSettings.CreatePreset(RaptorProfilePreset.HighEnd),
                        cameraOptimization = RaptorCameraOptimizationSettings.CreatePreset(RaptorProfilePreset.HighEnd)
                    };

                case RaptorProfilePreset.Custom:
                case RaptorProfilePreset.Balanced:
                default:
                    return new RaptorProfileData
                    {
                        preset = resolved == RaptorProfilePreset.Custom ? RaptorProfilePreset.Custom : RaptorProfilePreset.Balanced,
                        targetFrameTimeMs = 16.667f,
                        softExecutionBudgetMs = 2.0f,
                        maxWorkloadsPerFrame = 16,
                        bypassBudgetForCriticalWorkloads = true,
                        enforceMaxDeferralDeadlines = true,
                        measureIndividualWorkloads = true,
                        diagnosticsWindowSize = 120,
                        captureUnityFrameTiming = true,
                        perceptualScoring = RaptorPerceptualScoringSettings.CreatePreset(RaptorProfilePreset.Balanced),
                        adaptiveSimulation = RaptorAdaptiveSimulationSettings.CreatePreset(RaptorProfilePreset.Balanced),
                        zoneSimulation = RaptorZoneSettings.CreatePreset(RaptorProfilePreset.Balanced),
                        cameraOptimization = RaptorCameraOptimizationSettings.CreatePreset(RaptorProfilePreset.Balanced)
                    };
            }
        }
    }

    /// <summary>
    /// Configurable ScriptableObject asset holding RAPTOR runtime parameters for
    /// Low-End, Balanced, High-End, or Custom hardware profiles.
    /// </summary>
    [CreateAssetMenu(fileName = "RaptorProfile", menuName = "RAPTOR/Performance Profile")]
    public sealed class RaptorProfile : ScriptableObject
    {
        [SerializeField]
        private RaptorProfileData settings = RaptorProfileData.CreatePreset(RaptorProfilePreset.Balanced);

        public RaptorProfileData Settings
        {
            get
            {
                settings.Validate();
                return settings;
            }
        }

        public RaptorProfilePreset Preset => settings.preset;

        public void ApplyPreset(RaptorProfilePreset preset)
        {
            settings = RaptorProfileData.CreatePreset(preset);
        }

        public void SetData(RaptorProfileData data)
        {
            data.Validate();
            settings = data;
        }

        private void OnValidate()
        {
            settings.Validate();
        }
    }
}
