using BetterTogether.Environment;
using BetterTogether.Match;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Audio
{
    /// <summary>
    /// Follows the phase of the <see cref="MatchManager"/> on the same object: lobby (waiting and countdown),
    /// playing and ended each have their own track (point them all to the same one for a song that never restarts).
    /// It reads the networked state every frame, so players who join mid-match get the right music too.
    /// Leave a track empty for silence in that state. When a match ends it also plays a win or lose stinger,
    /// depending on the local player's side.
    /// </summary>
    [RequireComponent(typeof(MatchManager))]
    public class MatchMusic : MonoBehaviour
    {
        [SerializeField] private MusicTrack _lobby;
        [SerializeField] private MusicTrack _playing;
        [Tooltip("Optional. Plays instead of the playing track while the fire is lit (milestone 2, defending it); empty keeps the playing track.")]
        [SerializeField] private MusicTrack _playingDefend;
        [Tooltip("Optional. Tense track that replaces the playing and defend tracks once night falls; empty keeps them.")]
        [SerializeField] private MusicTrack _playingNight;
        [Tooltip("Short ending piece; set it to not loop.")]
        [SerializeField] private MusicTrack _ended;

        [Header("Result")]
        [Tooltip("Played when the match ends and the local player's side won. Use a non-Spatial cue.")]
        [SerializeField] private SoundCue _winSfx;
        [Tooltip("Played when the match ends and the local player's side lost. Use a non-Spatial cue.")]
        [SerializeField] private SoundCue _loseSfx;

        private MatchManager _match;
        private MatchPhase? _shownTrackPhase;
        private MatchPhase? _lastPhase;
        private bool _shownDefend;
        private bool _shownNight;
        private DayNightCycle _cycle;
        private float _nextCycleSearch;
        private bool _resultPending;

        private void Awake() => _match = GetComponent<MatchManager>();

        private void Update()
        {
            if (_match.Object == null || !_match.Object.IsValid)
                return;

            // While the additive lobby and the world are both loaded there are two managers; only the active one drives the music.
            if (MatchManager.Instance != _match)
                return;

            var phase = _match.Phase;
            UpdateResultSound(phase);

            if (phase == MatchPhase.Countdown)
                phase = MatchPhase.Waiting;

            // The milestone is derived from the lit fire, so late joiners and a new master hear the same track.
            var defend = phase == MatchPhase.Playing && _playingDefend != null && MatchStage.Current == MatchStage.Stage.DefendFire;
            var night = phase == MatchPhase.Playing && _playingNight != null && IsNight();
            if (phase == _shownTrackPhase && defend == _shownDefend && night == _shownNight)
                return;

            _shownTrackPhase = phase;
            _shownDefend = defend;
            _shownNight = night;
            AudioManager.PlayMusic(phase switch
            {
                MatchPhase.Waiting => _lobby,
                MatchPhase.Playing => night ? _playingNight : defend ? _playingDefend : _playing,
                _ => _ended,
            });
        }

        // Night comes from the sky clock, which derives from the match timer: late joiners and a new master agree.
        private bool IsNight()
        {
            if (_cycle == null && Time.unscaledTime >= _nextCycleSearch)
            {
                _cycle = FindAnyObjectByType<DayNightCycle>();
                _nextCycleSearch = Time.unscaledTime + 1f;
            }

            return _cycle != null && _cycle.IsNight;
        }

        private void OnDestroy()
        {
            // Leaving the session goes back to the menu music. Unloading the lobby mid-match must not: the world's manager stays active.
            if (_shownTrackPhase.HasValue && (MatchManager.Instance == null || MatchManager.Instance == _match))
                AudioManager.PlayMusic(_lobby);
        }

        // Only a transition into Ended seen by this client counts, so late joiners don't hear a stale result.
        // The result may arrive a tick after the phase, so it waits for it.
        private void UpdateResultSound(MatchPhase phase)
        {
            if (phase != _lastPhase)
            {
                _resultPending = phase == MatchPhase.Ended && _lastPhase.HasValue;
                _lastPhase = phase;
            }

            if (!_resultPending)
                return;

            var result = _match.Result;
            if (result == MatchResult.None)
                return;

            _resultPending = false;
            var local = PlayerCharacter.Local;
            if (local == null)
                return;

            var won = local.Role == PlayerRole.Camper ? result == MatchResult.CamperWins : result == MatchResult.GnomesWin;
            (won ? _winSfx : _loseSfx).Play();
        }
    }
}
