using System;
using BetterTogether.Match;
using UnityEngine;

namespace BetterTogether.Audio
{
    /// <summary>
    /// The 2D nature bed of the outdoors: several loops at once (birds, winds, crickets) that fade in while the match is being
    /// played, plus an occasional one-shot (a bird, bugs, a cricket) placed at a random point around the listener. Local
    /// presentation from the replicated match phase only: a late joiner hears the same, a master change changes nothing and a
    /// player who leaves takes nothing along. Lives next to the <see cref="MatchManager"/> it follows.
    /// </summary>
    [RequireComponent(typeof(MatchManager))]
    public class NatureAmbience : MonoBehaviour
    {
        [Serializable]
        public struct Layer
        {
            [Tooltip("Looping 2D clip of the bed.")]
            public AudioClip Clip;
            [Tooltip("Volume of this layer.")]
            [Range(0f, 1f)] public float Volume;
        }

        [Tooltip("Loops that play together as the nature bed (2D).")]
        [SerializeField] private Layer[] _layers = Array.Empty<Layer>();
        [Tooltip("Seconds the bed takes to fade in when the match starts.")]
        [SerializeField, Min(0.01f)] private float _fadeIn = 4f;
        [Tooltip("Seconds the bed takes to fade out when the match is over or the players are back in the lobby.")]
        [SerializeField, Min(0.01f)] private float _fadeOut = 2f;

        [Header("Occasional one-shots")]
        [Tooltip("Spatial cues with variations (birds and crickets, bugs...), one played now and then around the listener; a cue with more variations comes up more often. Each cue keeps its own volume. May be empty.")]
        [SerializeField] private SoundCue[] _oneShots = Array.Empty<SoundCue>();
        [Tooltip("Seconds between two one-shots (random in this range).")]
        [SerializeField] private Vector2 _oneShotInterval = new(6f, 16f);
        [Tooltip("Distance (m) from the listener at which a one-shot sounds (random in this range).")]
        [SerializeField] private Vector2 _oneShotDistance = new(5f, 16f);

        private MatchManager _match;
        private AudioSource[] _sources;
        private float _level;
        private float _nextOneShot;

        private void Awake()
        {
            _match = GetComponent<MatchManager>();
            _sources = new AudioSource[_layers.Length];
            var group = AudioManager.SfxGroup;
            for (var i = 0; i < _layers.Length; i++)
            {
                if (_layers[i].Clip == null)
                    continue;

                var source = new GameObject("Nature " + _layers[i].Clip.name).AddComponent<AudioSource>();
                source.transform.SetParent(transform, false);
                source.clip = _layers[i].Clip;
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = 0f;
                source.outputAudioMixerGroup = group;
                _sources[i] = source;
            }
        }

        private void OnDisable()
        {
            _level = 0f;
            foreach (var source in _sources)
            {
                if (source != null)
                    source.Stop();
            }
        }

        private void Update()
        {
            // With the additive lobby and the world both loaded there are two managers; only the active one drives the bed.
            var wanted = _match.Object != null && _match.Object.IsValid && MatchManager.Instance == _match &&
                         _match.Phase is MatchPhase.Playing or MatchPhase.Ended;
            var dt = Time.unscaledDeltaTime;
            _level = Mathf.MoveTowards(_level, wanted ? 1f : 0f, dt / (wanted ? _fadeIn : _fadeOut));

            for (var i = 0; i < _sources.Length; i++)
            {
                var source = _sources[i];
                if (source == null)
                    continue;

                source.volume = _level * _layers[i].Volume;
                if (_level > 0f && !source.isPlaying)
                {
                    // Each layer starts at a random point so the bed never sounds the same twice.
                    source.time = UnityEngine.Random.Range(0f, source.clip.length * 0.9f);
                    source.Play();
                }
                else if (_level <= 0f && source.isPlaying)
                {
                    source.Stop();
                }
            }

            UpdateOneShots(wanted);
        }

        private void UpdateOneShots(bool wanted)
        {
            var now = Time.time;
            if (!wanted || _oneShots.Length == 0)
            {
                _nextOneShot = now + UnityEngine.Random.Range(_oneShotInterval.x, _oneShotInterval.y);
                return;
            }

            if (now < _nextOneShot)
                return;

            _nextOneShot = now + UnityEngine.Random.Range(_oneShotInterval.x, _oneShotInterval.y);
            var view = Camera.main;
            if (view == null)
                return;

            var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            var distance = UnityEngine.Random.Range(_oneShotDistance.x, _oneShotDistance.y);
            var offset = new Vector3(Mathf.Cos(angle) * distance, UnityEngine.Random.Range(1f, 5f), Mathf.Sin(angle) * distance);
            PickOneShot().PlayAt(view.transform.position + offset);
        }

        // Random cue weighted by its number of variations, so each clip comes up about as often as the others. Null-safe: PlayAt
        // skips a missing cue.
        private SoundCue PickOneShot()
        {
            var total = 0;
            foreach (var cue in _oneShots)
                total += Weight(cue);

            var pick = UnityEngine.Random.Range(0, total);
            foreach (var cue in _oneShots)
            {
                pick -= Weight(cue);
                if (pick < 0)
                    return cue;
            }

            return null;
        }

        private static int Weight(SoundCue cue) =>
            cue == null ? 0 : Mathf.Max(1, cue.Variations != null ? cue.Variations.Length : 0);
    }
}
