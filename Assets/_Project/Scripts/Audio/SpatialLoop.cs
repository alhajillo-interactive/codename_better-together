using System.Collections.Generic;
using BetterTogether.Fireplace;
using UnityEngine;

namespace BetterTogether.Audio
{
    /// <summary>
    /// A looping 3D sound on a world object (the campfire crackle, the aura of the blue mushrooms): louder the closer the listener
    /// gets. Emitters that share a clip share a few voices that follow the ones nearest the listener, so sixty mushrooms cost two
    /// audio sources. Local presentation only (no network state): every peer hears its own copy; the campfire one follows the
    /// replicated <see cref="FireplaceManager.IsLit"/>, so late joiners and a new master agree.
    /// </summary>
    public class SpatialLoop : MonoBehaviour
    {
        [Tooltip("Looping clip. Emitters with the same clip share the same voices.")]
        [SerializeField] private AudioClip _clip;
        [Tooltip("Volume at the emitter.")]
        [SerializeField, Range(0f, 1f)] private float _volume = 0.6f;
        [Tooltip("Distance (m) at which the loop starts to be heard; it is at full volume within a fifth of it.")]
        [SerializeField, Min(1f)] private float _maxDistance = 12f;
        [Tooltip("How many of the nearest emitters with this clip can sound at once (the first emitter registered decides).")]
        [SerializeField, Range(1, 4)] private int _voices = 2;
        [Tooltip("Optional: only sounds while this fire is lit.")]
        [SerializeField] private FireplaceManager _onlyWhileLit;

        private static readonly Dictionary<AudioClip, Pool> Pools = new();
        private static Runner _runner;

        private bool Audible => _onlyWhileLit == null || (_onlyWhileLit.IsReady && _onlyWhileLit.IsLit);

        private void OnEnable()
        {
            if (_clip == null)
                return;

            if (_runner == null)
            {
                var go = new GameObject(nameof(SpatialLoop) + "Voices");
                DontDestroyOnLoad(go);
                _runner = go.AddComponent<Runner>();
            }

            if (!Pools.TryGetValue(_clip, out var pool))
            {
                pool = new Pool(_clip, _voices, _runner.transform);
                Pools.Add(_clip, pool);
            }

            pool.Emitters.Add(this);
        }

        private void OnDisable()
        {
            if (_clip != null && Pools.TryGetValue(_clip, out var pool))
                pool.Emitters.Remove(this);
        }

        // Statics survive between Play sessions when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Pools.Clear();
            _runner = null;
        }

        /// <summary>Moves the voices of every clip to the emitters nearest the listener, fading them in and out.</summary>
        private sealed class Runner : MonoBehaviour
        {
            private void Update()
            {
                var view = Camera.main;
                if (view == null)
                    return;

                var listener = view.transform.position;
                var dt = Time.unscaledDeltaTime;
                foreach (var pool in Pools.Values)
                    pool.Tick(listener, dt);
            }
        }

        private sealed class Pool
        {
            private const float FadeSeconds = 0.6f;

            public readonly List<SpatialLoop> Emitters = new();
            private readonly AudioSource[] _sources;
            private readonly SpatialLoop[] _targets;
            private readonly SpatialLoop[] _nearest;
            private readonly float[] _levels;

            public Pool(AudioClip clip, int voices, Transform parent)
            {
                _sources = new AudioSource[voices];
                _targets = new SpatialLoop[voices];
                _nearest = new SpatialLoop[voices];
                _levels = new float[voices];
                var group = AudioManager.SfxGroup;
                for (var i = 0; i < voices; i++)
                {
                    var source = new GameObject(clip.name).AddComponent<AudioSource>();
                    source.transform.SetParent(parent, false);
                    source.clip = clip;
                    source.loop = true;
                    source.playOnAwake = false;
                    source.spatialBlend = 1f;
                    source.dopplerLevel = 0f;
                    source.rolloffMode = AudioRolloffMode.Linear;
                    source.volume = 0f;
                    source.outputAudioMixerGroup = group;
                    _sources[i] = source;
                }
            }

            public void Tick(Vector3 listener, float dt)
            {
                FindNearest(listener);
                var step = dt / FadeSeconds;
                for (var v = 0; v < _sources.Length; v++)
                {
                    var source = _sources[v];
                    var target = _targets[v];
                    var keep = target != null && System.Array.IndexOf(_nearest, target) >= 0;
                    if (!keep && _levels[v] <= 0f)
                    {
                        // Silent voice: take a near emitter nobody plays yet.
                        target = _targets[v] = TakeFree();
                        keep = target != null;
                        if (keep)
                        {
                            source.maxDistance = target._maxDistance;
                            source.minDistance = target._maxDistance * 0.2f;
                            source.time = Random.Range(0f, source.clip.length * 0.9f);
                        }
                    }

                    _levels[v] = Mathf.MoveTowards(_levels[v], keep ? 1f : 0f, step);
                    if (target != null)
                    {
                        source.transform.position = target.transform.position;
                        source.volume = _levels[v] * target._volume;
                    }

                    if (_levels[v] > 0f && !source.isPlaying)
                        source.Play();
                    else if (_levels[v] <= 0f && source.isPlaying)
                        source.Stop();
                }
            }

            // The audible emitters nearest the listener and within their range, one per voice.
            private void FindNearest(Vector3 listener)
            {
                System.Array.Clear(_nearest, 0, _nearest.Length);
                for (var i = 0; i < Emitters.Count; i++)
                {
                    var emitter = Emitters[i];
                    var d = (emitter.transform.position - listener).sqrMagnitude;
                    if (d > emitter._maxDistance * emitter._maxDistance || !emitter.Audible)
                        continue;

                    for (var k = 0; k < _nearest.Length; k++)
                    {
                        if (_nearest[k] == null)
                        {
                            _nearest[k] = emitter;
                            break;
                        }

                        if (d < (_nearest[k].transform.position - listener).sqrMagnitude)
                        {
                            for (var j = _nearest.Length - 1; j > k; j--)
                                _nearest[j] = _nearest[j - 1];
                            _nearest[k] = emitter;
                            break;
                        }
                    }
                }
            }

            private SpatialLoop TakeFree()
            {
                foreach (var candidate in _nearest)
                {
                    if (candidate != null && System.Array.IndexOf(_targets, candidate) < 0)
                        return candidate;
                }

                return null;
            }
        }
    }
}
