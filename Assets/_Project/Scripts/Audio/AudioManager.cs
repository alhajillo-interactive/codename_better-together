using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace BetterTogether.Audio
{
    /// <summary>The volume channels of the main mixer, each with its own player setting.</summary>
    public enum AudioChannel
    {
        Master,
        Music,
        Sfx,
        Voice,
    }

    /// <summary>
    /// Plays music and sound effects on this machine only (each client hears its own copy) and owns the player's
    /// volume settings. Everything goes through <c>Resources/MainMixer</c>: Master → Music, SFX and Voice (voice chat
    /// and gnome chatter route there through <c>VoiceChatSettings</c>). Created automatically at startup.
    /// <para>SFX: <c>cue.Play()</c> / <c>cue.PlayAt(position)</c> on a <see cref="SoundCue"/>.</para>
    /// <para>Music: <see cref="PlayMusic"/> / <see cref="StopMusic"/>; tracks crossfade.</para>
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class AudioManager : MonoBehaviour
    {
        private const string MixerResource = "MainMixer";
        private static readonly string[] VolumeParameters = { "master_vol", "music_vol", "sfx_vol", "voice_vol" };
        // Music starts at half so it doesn't cover voice chat.
        private static readonly float[] DefaultVolumes = { 1f, 0.5f, 0.8f, 1f };

        [Tooltip("Seconds to fade between music tracks.")]
        [SerializeField, Min(0f)] private float _musicFade = 1.5f;
        [Tooltip("Default seconds to fade between ambience beds (e.g. day to night).")]
        [SerializeField, Min(0f)] private float _ambienceFade = 3f;

        private static AudioManager _instance;
        private static bool _quitting;
        private static AudioMixer _mixer;
        private static bool _mixerLoaded;

        // The four music/ambience sources are serialized so they survive a script reload during Play (the plain C# players
        // around them do not, and are rebuilt from these in OnEnable).
        [SerializeField, HideInInspector] private AudioSource[] _trackSources;

        private readonly List<AudioSource> _sfxSources = new();
        // SFX sources playing a cue with a fade out (SoundCue.FadeOutAfter); few at a time, capacity reserved up front.
        private readonly List<SfxFade> _fades = new(16);
        private AudioMixerGroup _sfxGroup;
        private TrackPlayer _music;
        private TrackPlayer _ambience;

        public static MusicTrack CurrentTrack => _instance != null ? _instance._music.Current : null;
        public static MusicTrack CurrentAmbience => _instance != null ? _instance._ambience.Current : null;

        public static AudioMixer Mixer
        {
            get
            {
                if (!_mixerLoaded)
                {
                    _mixerLoaded = true;
                    _mixer = Resources.Load<AudioMixer>(MixerResource);
                    if (_mixer == null)
                        Debug.LogWarning($"[AudioManager] No mixer at Resources/{MixerResource}; volume settings won't apply.");
                }

                return _mixer;
            }
        }

        public static AudioMixerGroup MusicGroup => FindGroup("Music");
        public static AudioMixerGroup SfxGroup => FindGroup("SFX");
        public static AudioMixerGroup VoiceGroup => FindGroup("Voice");

        private static AudioManager Instance
        {
            get
            {
                if (_instance == null && !_quitting)
                    new GameObject(nameof(AudioManager)).AddComponent<AudioManager>();
                return _instance;
            }
        }

        /// <summary>Player setting, 0..1. Saved between sessions.</summary>
        public static float GetVolume(AudioChannel channel) =>
            PlayerPrefs.GetFloat(VolumeKey(channel), DefaultVolumes[(int)channel]);

        public static void SetVolume(AudioChannel channel, float value)
        {
            value = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(VolumeKey(channel), value);
            ApplyVolume(channel, value);
        }

        public static void PlaySfx(SoundCue cue, Vector3? position)
        {
            if (cue == null || !cue.IsPlayable)
                return;

            var now = Time.unscaledTime;
            if (now - cue.LastPlayTime < cue.MinInterval)
                return;
            cue.LastPlayTime = now;

            Instance?.PlaySfxInternal(cue, position);
        }

        /// <summary>Crossfades to <paramref name="track"/>. Does nothing if it is already playing; null stops the music.</summary>
        public static void PlayMusic(MusicTrack track)
        {
            if (track == null)
                StopMusic();
            else
                Instance?._music.Play(track, Instance._musicFade);
        }

        public static void StopMusic()
        {
            if (_instance != null)
                _instance._music.Play(null, _instance._musicFade);
        }

        /// <summary>
        /// Crossfades the background ambience (independent from music) to <paramref name="track"/>; null stops it.
        /// Ambience goes through the SFX group. <paramref name="fadeSeconds"/> overrides the default fade.
        /// </summary>
        public static void PlayAmbience(MusicTrack track, float? fadeSeconds = null)
        {
            if (track == null)
                StopAmbience(fadeSeconds);
            else
                Instance?._ambience.Play(track, fadeSeconds ?? Instance._ambienceFade);
        }

        public static void StopAmbience(float? fadeSeconds = null)
        {
            if (_instance != null)
                _instance._ambience.Play(null, fadeSeconds ?? _instance._ambienceFade);
        }

        // Exists from the start so saved volumes (including voice) apply before anything plays.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateAtStartup() => _ = Instance;

        // Statics survive between Play sessions when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _quitting = false;
            _mixerLoaded = false;
            _mixer = null;
        }

        private static string VolumeKey(AudioChannel channel) => $"audio.{channel.ToString().ToLowerInvariant()}";

        private static void ApplyVolume(AudioChannel channel, float value)
        {
            // 0..1 slider to decibels; the mixer floor is -80 dB.
            var mixer = Mixer;
            if (mixer != null)
                mixer.SetFloat(VolumeParameters[(int)channel], value > 0.0001f ? Mathf.Log10(value) * 20f : -80f);
        }

        private static AudioMixerGroup FindGroup(string groupName)
        {
            var mixer = Mixer;
            if (mixer == null)
                return null;

            var groups = mixer.FindMatchingGroups(groupName);
            return groups.Length > 0 ? groups[0] : null;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            Restore();
        }

        // After a script reload in Play (scripts recompiled while playing) this object survives but its statics and plain C#
        // fields are gone: OnEnable runs again, claims the instance back and rebuilds the players before the next Update.
        private void OnEnable()
        {
            if (_instance == null)
                _instance = this;
            if (_instance != this)
            {
                // Someone asked for the manager before this OnEnable ran and a new one was created: keep that one.
                Destroy(gameObject);
                return;
            }

            Restore();
        }

        private void Restore()
        {
            if (_music != null)
                return;

            _sfxGroup = SfxGroup;
            if (_trackSources == null || _trackSources.Length != 4 || System.Array.IndexOf(_trackSources, null) >= 0)
            {
                var musicGroup = MusicGroup;
                _trackSources = new[]
                {
                    CreateSource("Music", musicGroup), CreateSource("Music", musicGroup),
                    CreateSource("Ambience", _sfxGroup), CreateSource("Ambience", _sfxGroup),
                };
            }

            _music = new TrackPlayer(_trackSources[0], _trackSources[1]);
            _ambience = new TrackPlayer(_trackSources[2], _trackSources[3]);

            // Reuse the SFX sources that already exist (after a reload) instead of piling up new ones.
            _sfxSources.Clear();
            foreach (Transform child in transform)
                if (child.name == "SFX" && child.TryGetComponent<AudioSource>(out var source))
                    _sfxSources.Add(source);
        }

        // Mixer values set during Awake can be ignored by Unity, so apply them here.
        private void Start()
        {
            foreach (AudioChannel channel in System.Enum.GetValues(typeof(AudioChannel)))
                ApplyVolume(channel, GetVolume(channel));
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        private void OnApplicationQuit() => _quitting = true;

        private void Update()
        {
            if (_music == null)
                return;
            _music.Tick(Time.unscaledDeltaTime);
            _ambience.Tick(Time.unscaledDeltaTime);
            TickFades();
        }

        private void PlaySfxInternal(SoundCue cue, Vector3? position)
        {
            var source = GetFreeSfxSource();
            var spatial = cue.Spatial && position.HasValue;
            StopFading(source);

            source.transform.position = spatial ? position.Value : transform.position;
            source.spatialBlend = spatial ? 1f : 0f;
            source.maxDistance = Mathf.Max(1f, cue.MaxDistance);
            source.resource = cue.PickResource();
            source.volume = cue.Volume;
            source.pitch = Random.Range(cue.PitchRange.x, cue.PitchRange.y);
            source.Play();

            if (cue.FadeOutAfter > 0f)
                _fades.Add(new SfxFade
                {
                    Source = source, Volume = cue.Volume, From = Time.unscaledTime + cue.FadeOutAfter,
                    Duration = Mathf.Max(0.01f, cue.FadeOutTime),
                });
        }

        // A reused source no longer belongs to the fade of its previous cue.
        private void StopFading(AudioSource source)
        {
            for (var i = _fades.Count - 1; i >= 0; i--)
            {
                if (_fades[i].Source == source)
                    _fades.RemoveAt(i);
            }
        }

        private void TickFades()
        {
            var now = Time.unscaledTime;
            for (var i = _fades.Count - 1; i >= 0; i--)
            {
                var fade = _fades[i];
                if (fade.Source == null || !fade.Source.isPlaying)
                {
                    _fades.RemoveAt(i);
                    continue;
                }

                var left = 1f - Mathf.Clamp01((now - fade.From) / fade.Duration);
                fade.Source.volume = fade.Volume * left;
                if (left > 0f)
                    continue;

                fade.Source.Stop();
                _fades.RemoveAt(i);
            }
        }

        private struct SfxFade
        {
            public AudioSource Source;
            public float Volume;
            public float From;
            public float Duration;
        }

        private AudioSource GetFreeSfxSource()
        {
            foreach (var source in _sfxSources)
            {
                if (!source.isPlaying)
                    return source;
            }

            var created = CreateSource("SFX", _sfxGroup);
            created.rolloffMode = AudioRolloffMode.Linear;
            created.minDistance = 1f;
            _sfxSources.Add(created);
            return created;
        }

        private AudioSource CreateSource(string sourceName, AudioMixerGroup group)
        {
            var child = new GameObject(sourceName);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = group;
            return source;
        }

        /// <summary>Plays one looping track at a time and crossfades between two sources when it changes.</summary>
        private sealed class TrackPlayer
        {
            private readonly Channel[] _channels;
            private int _active;
            private float _fade;

            public TrackPlayer(AudioSource a, AudioSource b) => _channels = new[] { new Channel(a), new Channel(b) };

            public MusicTrack Current { get; private set; }

            public void Play(MusicTrack track, float fadeSeconds)
            {
                // A non-looping track that already ended can be played again.
                if (track == Current && (track == null || _channels[_active].IsPlaying))
                    return;

                Current = track;
                _fade = fadeSeconds;
                _channels[_active].FadeOut();

                if (track == null || track.Clip == null)
                    return;

                _active = 1 - _active;
                _channels[_active].FadeIn(track);
            }

            public void Tick(float deltaTime)
            {
                var step = _fade > 0f ? deltaTime / _fade : 1f;
                foreach (var channel in _channels)
                    channel.Tick(step);
            }
        }

        /// <summary>One of the two sources of a <see cref="TrackPlayer"/>.</summary>
        private sealed class Channel
        {
            private readonly AudioSource _source;
            private float _level;
            private float _target;
            private float _trackVolume;
            // The looping clip that follows an intro, or null.
            private AudioClip _next;
            private bool _nextLoop;

            public Channel(AudioSource source)
            {
                _source = source;
                _source.spatialBlend = 0f;
            }

            public bool IsPlaying => _source.isPlaying;

            public void FadeIn(MusicTrack track)
            {
                var intro = track.Intro != null;
                _source.clip = intro ? track.Intro : track.Clip;
                _source.loop = !intro && track.Loop;
                _next = intro ? track.Clip : null;
                _nextLoop = track.Loop;
                _trackVolume = track.Volume;
                _level = 0f;
                _target = 1f;
                _source.volume = 0f;
                _source.Play();
            }

            public void FadeOut()
            {
                _target = 0f;
                _next = null;
            }

            public void Tick(float step)
            {
                if (!_source.isPlaying)
                {
                    // The intro ended while this channel is still wanted: the loop follows.
                    if (_next == null || _target <= 0f)
                        return;

                    _source.clip = _next;
                    _source.loop = _nextLoop;
                    _next = null;
                    _source.Play();
                }

                _level = Mathf.MoveTowards(_level, _target, step);
                _source.volume = _level * _trackVolume;

                if (_level <= 0f && _target <= 0f)
                    _source.Stop();
            }
        }
    }
}
