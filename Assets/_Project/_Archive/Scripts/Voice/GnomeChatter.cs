using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Voice
{
    /// <summary>
    /// What the camper hears instead of a gnome's real voice: gibberish "mi" sounds while the gnome talks.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class GnomeChatter : NetworkBehaviour
    {
        [SerializeField] private PlayerVoice _voice;
        [SerializeField] private AudioClip[] _clips;
        [SerializeField] private Vector2 _pitchRange = new(0.9f, 1.3f);
        [SerializeField] private Vector2 _intervalRange = new(0.12f, 0.25f);

        [Header("Bot (no PlayerVoice): fake human speech rhythm")]
        [Tooltip("Seconds a bot keeps chirping after each of its barks.")]
        [SerializeField] private Vector2 _barkBurstRange = new(0.5f, 1.2f);
        [Tooltip("Length in seconds of a spontaneous chirp burst of a bot (a human talking).")]
        [SerializeField] private Vector2 _idleBurstRange = new(0.6f, 2f);
        [Tooltip("Seconds between spontaneous chirp bursts of a bot.")]
        [SerializeField] private Vector2 _idleGapRange = new(6f, 20f);
        [Tooltip("Bot seat of the chatty one (Ramon). Its idle gaps are multiplied by the factor below.")]
        [Range(0, 3)] [SerializeField] private int _chattySeat = 1;
        [Tooltip("Multiplier of the idle gap for the chatty seat (below 1 = talks more often).")]
        [Range(0.2f, 1f)] [SerializeField] private float _chattyGapFactor = 0.5f;

        private AudioSource _audio;
        private PlayerCharacter _character;
        private float _nextChirpTime;
        private bool _seqSeen;
        private byte _lastSeq;
        private float _burstEnd;
        private float _nextIdleBurst;

        private void Awake()
        {
            _audio = GetComponent<AudioSource>();
            _character = GetComponentInParent<PlayerCharacter>();
        }

        public override void Spawned()
        {
            // The GnomeBot variant has no PlayerVoice: it chirps in bursts derived from its replicated barks (see Render).
            if (_voice != null)
                _voice.Settings.ApplyToChatter(_audio);

            _seqSeen = false;
            _burstEnd = 0f;
            ScheduleIdleBurst();
        }

        private void ScheduleIdleBurst()
        {
            var gap = Random.Range(_idleGapRange.x, _idleGapRange.y);
            if (_character != null && _character.BotSeat == _chattySeat)
                gap *= _chattyGapFactor;
            _nextIdleBurst = Time.time + gap;
        }

        // A bot has no microphone, so its "talking" is made up from replicated state: each new bark (BarkSeq changes) opens a burst,
        // and now and then a burst starts by itself, like a person speaking. Late joiners take the current BarkSeq as baseline.
        private bool BotIsTalking()
        {
            var seq = _character.BarkSeq;
            if (!_seqSeen)
            {
                _seqSeen = true;
                _lastSeq = seq;
            }
            else if (seq != _lastSeq)
            {
                _lastSeq = seq;
                _burstEnd = Time.time + Random.Range(_barkBurstRange.x, _barkBurstRange.y);
            }

            if (Time.time >= _nextIdleBurst)
            {
                _burstEnd = Mathf.Max(_burstEnd, Time.time + Random.Range(_idleBurstRange.x, _idleBurstRange.y));
                ScheduleIdleBurst();
            }

            return Time.time < _burstEnd;
        }

        public override void Render()
        {
            var local = PlayerCharacter.Local;
            if (_voice == null && _character != null)
            {
                // Keep the baseline updated even when the local player is not the camper.
                var talking = BotIsTalking();
                if (local == null || local.Role != PlayerRole.Camper || !talking || _clips.Length == 0)
                    return;
            }
            else if (local == null || local.Role != PlayerRole.Camper || _voice == null || !_voice.IsTalking || _clips.Length == 0)
                return;

            if (Time.time < _nextChirpTime)
                return;

            var clip = _clips[Random.Range(0, _clips.Length)];
            _audio.pitch = Random.Range(_pitchRange.x, _pitchRange.y);
            _audio.PlayOneShot(clip);
            _nextChirpTime = Time.time + Random.Range(_intervalRange.x, _intervalRange.y) + clip.length / _audio.pitch;
        }
    }
}
