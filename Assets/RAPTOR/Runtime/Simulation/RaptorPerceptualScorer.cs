using UnityEngine;

namespace RAPTOR
{
    /// <summary>
    /// Default physics visibility query backed by <see cref="Physics.RaycastNonAlloc"/>
    /// with a preallocated hit buffer (zero GC allocations).
    /// </summary>
    public sealed class RaptorPhysicsVisibilityQuery : IRaptorVisibilityQuery
    {
        private const int HitBufferSize = 16;
        private readonly RaycastHit[] hitBuffer = new RaycastHit[HitBufferSize];

        public bool IsLineOfSightClear(Vector3 origin, Vector3 target, Transform ignoreTargetRoot, int blockerLayerMask)
        {
            if (blockerLayerMask == 0)
                return true;

            Vector3 delta = target - origin;
            float distance = delta.magnitude;
            if (distance <= 0.001f)
                return true;

            int hitCount = Physics.RaycastNonAlloc(
                origin,
                delta / distance,
                hitBuffer,
                distance,
                blockerLayerMask,
                QueryTriggerInteraction.Ignore);

            if (hitCount <= 0)
                return true;

            // Find closest hit that does not belong to the evaluated entity's own hierarchy.
            float nearestDist = float.MaxValue;
            Transform nearestHit = null;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = hitBuffer[i].collider;
                if (col == null)
                    continue;

                Transform ht = col.transform;
                if (ignoreTargetRoot != null && (ht == ignoreTargetRoot || ht.IsChildOf(ignoreTargetRoot)))
                    continue;

                if (hitBuffer[i].distance < nearestDist)
                {
                    nearestDist = hitBuffer[i].distance;
                    nearestHit = ht;
                }
            }

            // Nothing external occluded the ray to the entity's target point.
            return nearestHit == null;
        }
    }

    /// <summary>
    /// Evaluates perceptual relevance in [0, 1] for adaptive entities using distance,
    /// camera/player field of view, staggered cached line-of-sight checks, gameplay relevance,
    /// and active interaction/encounter boosts.
    /// </summary>
    public sealed class RaptorPerceptualScorer
    {
        private readonly IRaptorVisibilityQuery visibilityQuery;

        public RaptorPerceptualScorer(IRaptorVisibilityQuery customVisibilityQuery = null)
        {
            visibilityQuery = customVisibilityQuery ?? new RaptorPhysicsVisibilityQuery();
        }

        /// <summary>
        /// Computes perceptual score without allocating memory and updates the caller-owned visibility cache.
        /// Physics visibility checks are executed only when enabled, the entity supports visibility checks,
        /// the entity is within relevant distance and approximate FOV, the cache expired, and
        /// <paramref name="visibilityBudgetRemaining"/> is still positive.
        /// </summary>
        public RaptorPerceptualScoreResult Evaluate(
            IRaptorAdaptiveEntity entity,
            in RaptorPerceptualObserver observer,
            in RaptorPerceptualScoringSettings settings,
            float unscaledTime,
            ref bool cachedLineOfSight,
            ref float lastVisibilityCheckTime,
            ref bool hasVisibilitySample,
            ref int visibilityBudgetRemaining)
        {
            if (entity == null)
                return default;

            bool forced = entity.ForceFullSimulation;
            float gameplayFactor = Mathf.Clamp01(entity.GameplayRelevance);
            float boost = 0f;
            if (entity.IsInActiveInteraction)
                boost += settings.activeInteractionBoost;
            if (entity.IsInActiveEncounter)
                boost += settings.activeEncounterBoost;

            if (!observer.hasObserver)
            {
                float fallbackScore = forced
                    ? 1f
                    : Mathf.Clamp01(gameplayFactor + boost);

                return new RaptorPerceptualScoreResult
                {
                    finalScore = fallbackScore,
                    distance = 0f,
                    distanceFactor = 1f,
                    fovFactor = 1f,
                    visibilityFactor = 1f,
                    gameplayFactor = gameplayFactor,
                    boostApplied = boost,
                    lineOfSightClear = true,
                    visibilityCheckedNow = false,
                    forcedFull = forced
                };
            }

            Vector3 targetPos = entity.WorldPosition;
            Vector3 toEntity = targetPos - observer.position;
            float distance = toEntity.magnitude;

            float distanceFactor = ComputeDistanceFactor(distance, settings.nearFullDistance, settings.maxRelevantDistance);
            float fovDegrees = settings.useObserverCameraFov && observer.fieldOfViewDegrees > 1f
                ? observer.fieldOfViewDegrees
                : settings.fallbackFovDegrees;

            float fovFactor = ComputeFovFactor(
                observer.forward,
                toEntity,
                distance,
                fovDegrees,
                settings.peripheralFovMarginDegrees,
                settings.nearFullDistance);

            bool checkedNow = false;
            bool losClear = hasVisibilitySample ? cachedLineOfSight : (distance <= settings.nearFullDistance || fovFactor > 0f);

            if (settings.enableVisibilityChecks &&
                entity.SupportsVisibilityCheck &&
                distanceFactor > 0f &&
                fovFactor > 0f)
            {
                bool cacheExpired = !hasVisibilitySample ||
                                    (unscaledTime - lastVisibilityCheckTime) >= settings.visibilityCacheDurationSeconds;

                if (cacheExpired && visibilityBudgetRemaining > 0)
                {
                    visibilityBudgetRemaining--;
                    checkedNow = true;
                    lastVisibilityCheckTime = unscaledTime;
                    hasVisibilitySample = true;

                    losClear = visibilityQuery.IsLineOfSightClear(
                        observer.position,
                        entity.VisibilityTargetPosition,
                        entity.VisibilityRootTransform,
                        settings.visibilityBlockerMask.value);

                    cachedLineOfSight = losClear;
                }
            }

            float visibilityFactor = losClear ? 1f : 0f;

            float baselineWeightSum = settings.distanceWeight +
                                      settings.fovWeight +
                                      settings.visibilityWeight +
                                      settings.gameplayRelevanceWeight;

            float baselineScore;
            if (baselineWeightSum > 0.0001f)
            {
                float weighted = settings.distanceWeight * distanceFactor +
                                 settings.fovWeight * fovFactor +
                                 settings.visibilityWeight * visibilityFactor +
                                 settings.gameplayRelevanceWeight * gameplayFactor;
                baselineScore = weighted / baselineWeightSum;
            }
            else
            {
                baselineScore = gameplayFactor;
            }

            float finalScore = forced ? 1f : Mathf.Clamp01(baselineScore + boost);

            return new RaptorPerceptualScoreResult
            {
                finalScore = finalScore,
                distance = distance,
                distanceFactor = distanceFactor,
                fovFactor = fovFactor,
                visibilityFactor = visibilityFactor,
                gameplayFactor = gameplayFactor,
                boostApplied = boost,
                lineOfSightClear = losClear,
                visibilityCheckedNow = checkedNow,
                forcedFull = forced
            };
        }

        public static float ComputeDistanceFactor(float distance, float nearFullDistance, float maxRelevantDistance)
        {
            if (distance <= nearFullDistance)
                return 1f;

            if (distance >= maxRelevantDistance || maxRelevantDistance <= nearFullDistance)
                return 0f;

            return 1f - ((distance - nearFullDistance) / (maxRelevantDistance - nearFullDistance));
        }

        public static float ComputeFovFactor(
            Vector3 observerForward,
            Vector3 toEntity,
            float distance,
            float fovDegrees,
            float peripheralMarginDegrees,
            float closeProximityRadius)
        {
            if (distance <= 0.001f || distance <= Mathf.Max(0.5f, closeProximityRadius * 0.4f))
                return 1f;

            if (observerForward.sqrMagnitude < 0.0001f)
                return 1f;

            Vector3 dirNormalized = toEntity / distance;
            Vector3 fwdNormalized = observerForward.normalized;
            float dot = Mathf.Clamp(Vector3.Dot(fwdNormalized, dirNormalized), -1f, 1f);
            float angle = Mathf.Acos(dot) * Mathf.Rad2Deg;

            float halfFov = fovDegrees * 0.5f;
            if (angle <= halfFov)
                return 1f;

            if (peripheralMarginDegrees <= 0.001f || angle >= halfFov + peripheralMarginDegrees)
                return 0f;

            return 1f - ((angle - halfFov) / peripheralMarginDegrees);
        }
    }
}
