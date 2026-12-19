using BetterTogether.Audio;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// The camper grunts when something angers him, so the gnomes hear that the prank worked: a grunt on every rage hit
    /// (<see cref="CampistaBot.RageHitSeq"/>: a can, a throw, the horn, the honey in his face, a big prank) and a bigger one on a
    /// tantrum (<see cref="CampistaBot.TantrumSeq"/>, his rage climbing a stage). Heard by everyone, in 3D from his head.
    /// Presentation only (LateUpdate) from replicated counters, no RPC. Late joiner and master change: the first values seen are the
    /// baseline, so nothing old is replayed. A camper who leaves takes this with him. No allocation per frame.
    /// Also the swing of his kick (the replicated Patada action), so the gnomes hear the leg coming.
    /// </summary>
    [RequireComponent(typeof(CampistaBot))]
    public sealed class CamperGrunts : MonoBehaviour
    {
        [Tooltip("A grunt (several variations) when something angers him.")]
        [SerializeField] private SoundCue _gruntSfx;
        [Tooltip("Played on a tantrum, when his rage climbs a stage. Empty = the grunt.")]
        [SerializeField] private SoundCue _tantrumSfx;
        [Tooltip("Height of his mouth above his feet (m): where the grunt comes from.")]
        [SerializeField, Min(0f)] private float _mouthHeight = 1.6f;
        [Tooltip("Seconds after a grunt before another plain grunt can play (a tantrum always plays).")]
        [SerializeField, Min(0f)] private float _cooldown = 1.2f;
        [Tooltip("The swing of his kick (heard when the kick starts). May be empty.")]
        [SerializeField] private SoundCue _kickSwingSfx;

        private CampistaBot _bot;
        private bool _seen;
        private byte _lastHit;
        private byte _lastTantrum;
        private byte _lastAction;
        private float _nextGrunt;

        private void Awake() => _bot = GetComponent<CampistaBot>();

        private void OnDisable() => _seen = false;

        private void LateUpdate()
        {
            if (!_bot.RageReady)
            {
                _seen = false;
                return;
            }

            var hit = _bot.RageHitSeq;
            var tantrum = _bot.TantrumSeq;
            if (!_seen)
            {
                _seen = true;
                _lastHit = hit;
                _lastAction = _bot.ActionSeq;
                _lastTantrum = tantrum;
                return;
            }

            var actionSeq = _bot.ActionSeq;
            if (actionSeq != _lastAction)
            {
                _lastAction = actionSeq;
                if (_bot.Action == CampistaAccion.Patada)
                    _kickSwingSfx.PlayAt(transform.position + Vector3.up * 0.4f);
            }

            var mouth = transform.position + Vector3.up * _mouthHeight;
            if (tantrum != _lastTantrum)
            {
                _lastTantrum = tantrum;
                _lastHit = hit;
                (_tantrumSfx != null ? _tantrumSfx : _gruntSfx).PlayAt(mouth);
                _nextGrunt = Time.time + _cooldown;
                return;
            }

            if (hit == _lastHit)
                return;

            _lastHit = hit;
            if (Time.time < _nextGrunt)
                return;

            _gruntSfx.PlayAt(mouth);
            _nextGrunt = Time.time + _cooldown;
        }
    }
}
