using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace RAPTOR
{
    /// <summary>
    /// Tracks pre-RAPTOR baseline state for managed Unity components (cameras, lights,
    /// particles, behaviours, renderers, colliders, GameObjects) and custom restorables
    /// so disabling RAPTOR restores everything cleanly without leaving systems off.
    /// </summary>
    public sealed class RaptorStateRegistry
    {
        private static readonly ProfilerMarker RestoreMarker = new ProfilerMarker("RAPTOR.StateRestore");

        private struct BehaviourSnapshot
        {
            public Behaviour target;
            public bool originalEnabled;
        }

        private struct RendererSnapshot
        {
            public Renderer target;
            public bool originalEnabled;
        }

        private struct ColliderSnapshot
        {
            public Collider target;
            public bool originalEnabled;
        }

        private struct GameObjectSnapshot
        {
            public GameObject target;
            public bool originalActive;
        }

        private struct ParticleSnapshot
        {
            public ParticleSystem target;
            public bool originalEmissionEnabled;
            public bool wasPlaying;
            public bool wasPaused;
        }

        private readonly Dictionary<int, int> behaviourIndexById = new Dictionary<int, int>(32);
        private readonly List<BehaviourSnapshot> behaviourSnapshots = new List<BehaviourSnapshot>(32);

        private readonly Dictionary<int, int> rendererIndexById = new Dictionary<int, int>(16);
        private readonly List<RendererSnapshot> rendererSnapshots = new List<RendererSnapshot>(16);

        private readonly Dictionary<int, int> colliderIndexById = new Dictionary<int, int>(16);
        private readonly List<ColliderSnapshot> colliderSnapshots = new List<ColliderSnapshot>(16);

        private readonly Dictionary<int, int> gameObjectIndexById = new Dictionary<int, int>(32);
        private readonly List<GameObjectSnapshot> gameObjectSnapshots = new List<GameObjectSnapshot>(32);

        private readonly Dictionary<int, int> particleIndexById = new Dictionary<int, int>(16);
        private readonly List<ParticleSnapshot> particleSnapshots = new List<ParticleSnapshot>(16);

        private readonly List<IRaptorRestorable> restorables = new List<IRaptorRestorable>(16);

        /// <summary>
        /// Total count of distinct managed component snapshots and custom restorables tracked.
        /// </summary>
        public int ManagedCount =>
            behaviourSnapshots.Count +
            rendererSnapshots.Count +
            colliderSnapshots.Count +
            gameObjectSnapshots.Count +
            particleSnapshots.Count +
            restorables.Count;

        /// <summary>
        /// Captures the original enabled state of any Behaviour (Camera, Light, AudioSource,
        /// NavMeshAgent, Animator, MonoBehaviour). First capture wins until restored or released.
        /// </summary>
        public void CaptureBehaviour(Behaviour component)
        {
            if (component == null)
                return;

            int id = component.GetInstanceID();
            if (behaviourIndexById.ContainsKey(id))
                return;

            behaviourIndexById[id] = behaviourSnapshots.Count;
            behaviourSnapshots.Add(new BehaviourSnapshot
            {
                target = component,
                originalEnabled = component.enabled
            });
        }

        public void CaptureRenderer(Renderer renderer)
        {
            if (renderer == null)
                return;

            int id = renderer.GetInstanceID();
            if (rendererIndexById.ContainsKey(id))
                return;

            rendererIndexById[id] = rendererSnapshots.Count;
            rendererSnapshots.Add(new RendererSnapshot
            {
                target = renderer,
                originalEnabled = renderer.enabled
            });
        }

        public void CaptureCollider(Collider collider)
        {
            if (collider == null)
                return;

            int id = collider.GetInstanceID();
            if (colliderIndexById.ContainsKey(id))
                return;

            colliderIndexById[id] = colliderSnapshots.Count;
            colliderSnapshots.Add(new ColliderSnapshot
            {
                target = collider,
                originalEnabled = collider.enabled
            });
        }

        public void CaptureGameObject(GameObject target)
        {
            if (target == null)
                return;

            int id = target.GetInstanceID();
            if (gameObjectIndexById.ContainsKey(id))
                return;

            gameObjectIndexById[id] = gameObjectSnapshots.Count;
            gameObjectSnapshots.Add(new GameObjectSnapshot
            {
                target = target,
                originalActive = target.activeSelf
            });
        }

        public void CaptureParticleSystem(ParticleSystem ps)
        {
            if (ps == null)
                return;

            int id = ps.GetInstanceID();
            if (particleIndexById.ContainsKey(id))
                return;

            ParticleSystem.EmissionModule emission = ps.emission;
            particleIndexById[id] = particleSnapshots.Count;
            particleSnapshots.Add(new ParticleSnapshot
            {
                target = ps,
                originalEmissionEnabled = emission.enabled,
                wasPlaying = ps.isPlaying,
                wasPaused = ps.isPaused
            });
        }

        public void RegisterRestorable(IRaptorRestorable restorable)
        {
            if (restorable == null || restorables.Contains(restorable))
                return;

            restorables.Add(restorable);
        }

        public void UnregisterRestorable(IRaptorRestorable restorable)
        {
            if (restorable == null)
                return;

            restorables.Remove(restorable);
        }

        /// <summary>
        /// Restores all captured component states to their exact pre-RAPTOR values,
        /// invokes custom restorables, and clears component snapshots so re-enabling RAPTOR
        /// captures fresh baseline state.
        /// </summary>
        public void RestoreAll()
        {
            using (RestoreMarker.Auto())
            {
                for (int i = 0; i < gameObjectSnapshots.Count; i++)
                {
                    GameObjectSnapshot snap = gameObjectSnapshots[i];
                    if (snap.target != null && snap.target.activeSelf != snap.originalActive)
                        snap.target.SetActive(snap.originalActive);
                }

                for (int i = 0; i < behaviourSnapshots.Count; i++)
                {
                    BehaviourSnapshot snap = behaviourSnapshots[i];
                    if (snap.target != null && snap.target.enabled != snap.originalEnabled)
                        snap.target.enabled = snap.originalEnabled;
                }

                for (int i = 0; i < rendererSnapshots.Count; i++)
                {
                    RendererSnapshot snap = rendererSnapshots[i];
                    if (snap.target != null && snap.target.enabled != snap.originalEnabled)
                        snap.target.enabled = snap.originalEnabled;
                }

                for (int i = 0; i < colliderSnapshots.Count; i++)
                {
                    ColliderSnapshot snap = colliderSnapshots[i];
                    if (snap.target != null && snap.target.enabled != snap.originalEnabled)
                        snap.target.enabled = snap.originalEnabled;
                }

                for (int i = 0; i < particleSnapshots.Count; i++)
                {
                    ParticleSnapshot snap = particleSnapshots[i];
                    if (snap.target == null)
                        continue;

                    ParticleSystem.EmissionModule emission = snap.target.emission;
                    emission.enabled = snap.originalEmissionEnabled;

                    if (snap.wasPlaying)
                    {
                        if (!snap.target.isPlaying)
                            snap.target.Play(true);
                    }
                    else if (snap.wasPaused)
                    {
                        if (!snap.target.isPaused)
                            snap.target.Pause(true);
                    }
                    else if (snap.target.isPlaying || snap.target.isPaused)
                    {
                        snap.target.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }
                }

                for (int i = restorables.Count - 1; i >= 0; i--)
                {
                    IRaptorRestorable restorable = restorables[i];
                    if (restorable == null)
                    {
                        restorables.RemoveAt(i);
                        continue;
                    }

                    // Guard against destroyed UnityEngine.Object implementing IRaptorRestorable
                    if (restorable is Object unityObj && unityObj == null)
                    {
                        restorables.RemoveAt(i);
                        continue;
                    }

                    restorable.RestoreManagedState();
                }

                behaviourIndexById.Clear();
                behaviourSnapshots.Clear();
                rendererIndexById.Clear();
                rendererSnapshots.Clear();
                colliderIndexById.Clear();
                colliderSnapshots.Clear();
                gameObjectIndexById.Clear();
                gameObjectSnapshots.Clear();
                particleIndexById.Clear();
                particleSnapshots.Clear();
            }
        }
    }
}
