using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// What the gnome bots know about the camper as a team (B1.2). One instance, owned by the master's MatchManager, updated at 10 Hz;
    /// plain C# (nothing networked), rebuilt empty by a new master, so a migration just forgets. Fair information only: the camper is
    /// "known" while any gnome (human or bot) has a clear line to him within <see cref="SightRange"/> or is within
    /// <see cref="HearRange"/> of him, and forgotten <see cref="ForgetSeconds"/> after the last such stimulus. Never reads the
    /// shutter cooldown, the plates, or whether a camper that is not looking could see someone.
    /// </summary>
    public sealed class BotTeamSense
    {
        // Balance values.
        public static float SightRange => BotBalance.Current.sightRange;
        public static float HearRange => BotBalance.Current.hearRange;
        public static float ForgetSeconds => BotBalance.Current.forgetSeconds;
        private const float UpdateInterval = 0.1f;
        private static float CloseThreatDistance => BotBalance.Current.closeThreatDistance;
        private static float FacingThreatDistance => BotBalance.Current.facingThreatDistance;
        private static float FacingThreatAngle => BotBalance.Current.facingThreatAngle;
        private static float EyeHeight => BotBalance.Current.eyeHeight; // Gnome eye above the feet.
        private static float ChestHeight => BotBalance.Current.chestHeight; // Camper chest above the feet.
        public const float ThreatMax = 1f;
        public const float ThreatHigh = 0.8f;
        public const float ThreatMedium = 0.6f;

        private static int _environmentMask = -1;

        private float _nextUpdate;
        private bool _known;
        private Vector3 _lastPosition;
        private Vector3 _lastForward;
        private bool _hasForward;
        private float _lastStimulus = float.NegativeInfinity;
        private GnomeBotBrain[] _brains;

        /// <summary>The camper is currently remembered (seen or heard in the last few seconds).</summary>
        public bool CamperKnown => _known;

        /// <summary>Last known position of the camper (meaningful while <see cref="CamperKnown"/>).</summary>
        public Vector3 LastKnownPosition => _lastPosition;

        /// <summary>Facing of the camper the last time a gnome actually saw him (not heard); false when never seen.</summary>
        public bool TryGetLastSeenForward(out Vector3 forward)
        {
            forward = _lastForward;
            return _hasForward;
        }

        /// <summary>Seconds since the last stimulus (infinite when there never was one).</summary>
        public float SecondsSinceStimulus(float now) => now - _lastStimulus;

        /// <summary>Brains of the bots the master runs, by seat (index 0 unused). Set by the MatchManager; read-only here.</summary>
        public void SetBrains(GnomeBotBrain[] brains) => _brains = brains;

        /// <summary>
        /// Whether <paramref name="bot"/> could go to a rescue right now: its brain is escorting or wandering, not rescuing, hiding,
        /// stone or cooling down. A bot with no brain here (not run by this master) never counts.
        /// </summary>
        public bool IsBotFreeToRescue(PlayerCharacter bot, float now)
        {
            if (_brains == null || bot == null)
                return false;

            int seat = bot.BotSeat;
            if (seat < 1 || seat >= _brains.Length)
                return false;

            var brain = _brains[seat];
            return brain != null && brain.Character == bot && brain.CanTakeRescue(now);
        }

        /// <summary>True when <paramref name="bot"/> is rescuing someone at (about) <paramref name="site"/>.</summary>
        public bool IsBotRescuingNear(PlayerCharacter bot, Vector3 site)
        {
            if (_brains == null || bot == null)
                return false;

            int seat = bot.BotSeat;
            if (seat < 1 || seat >= _brains.Length)
                return false;

            var brain = _brains[seat];
            return brain != null && brain.Character == bot && brain.IsRescuingNear(site);
        }

        /// <summary>A bot of this master is on a cooperative job with a human (the joker leaves the human alone, B3.2).</summary>
        public bool HumanInJob()
        {
            if (_brains == null)
                return false;

            for (var i = 1; i < _brains.Length; i++)
            {
                var job = _brains[i] != null ? _brains[i].Job : null;
                if (job != null && job.HumanSlot >= 0 && job.Status != CoopJob.JobStatus.Idle)
                    return true;
            }

            return false;
        }

        /// <summary>Forgets everything (phase change, new master).</summary>
        public void Reset()
        {
            _known = false;
            _hasForward = false;
            _lastStimulus = float.NegativeInfinity;
            _nextUpdate = 0f;
        }

        /// <summary>Master only, once per tick: refreshes the memory at 10 Hz. <paramref name="now"/> is the runner's simulation time.</summary>
        public void Tick(NetworkRunner runner)
        {
            var now = runner.SimulationTime;
            if (now < _nextUpdate)
                return;

            _nextUpdate = now + UpdateInterval;
            if (_environmentMask < 0)
                _environmentMask = LayerMask.GetMask("Environment");

            var hasCamper = TryFindCamper(runner, out var camperPosition, out var camperForward);
            if (!hasCamper)
            {
                if (_known && now - _lastStimulus >= ForgetSeconds)
                    _known = false;
                return;
            }

            var perceptionScale = BotDifficulty.Current.perceptionRangeMultiplier; // Fixed for the whole match (B4.2).
            var chest = camperPosition + Vector3.up * ChestHeight;
            var seen = false;
            var heard = false;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count && !seen; i++)
            {
                var gnome = all[i];
                if (gnome == null || gnome.Role != PlayerRole.Gnome || gnome.Runner != runner || gnome.Object == null || !gnome.Object.IsValid)
                    continue;

                if (gnome.TryGetComponent<GnomeCapture>(out var capture) && capture.IsCaptured)
                    continue; // Carried by the camper or caged: not looking around.

                var eye = gnome.transform.position + Vector3.up * EyeHeight;
                var to = chest - eye;
                var distance = to.magnitude;
                if (distance <= HearRange * perceptionScale)
                    heard = true;

                if (distance <= SightRange * perceptionScale && distance > 0.01f && !Physics.Raycast(eye, to / distance, distance, _environmentMask, QueryTriggerInteraction.Ignore))
                    seen = true;
            }

            if (seen || heard)
            {
                _known = true;
                _lastPosition = camperPosition;
                _lastStimulus = now;
                if (seen)
                {
                    _lastForward = camperForward;
                    _hasForward = true;
                }
            }
            else if (_known && now - _lastStimulus >= ForgetSeconds)
            {
                _known = false;
            }
        }

        /// <summary>
        /// Threat to <paramref name="bot"/>, 0..1. Maximum when an active camper gaze has it locked or in the picture; high when the known camper is
        /// closer than 6 m; medium when he is closer than 10 m and faces the bot (as last seen). Uses only what a human gnome could see.
        /// </summary>
        public float ThreatFor(PlayerCharacter bot, Petrifiable stone)
        {
            var threat = 0f;
            var runner = bot != null ? bot.Runner : null;
            var gazes = CamperGaze.All;
            for (var i = 0; i < gazes.Count; i++)
            {
                var gaze = gazes[i];
                if (gaze == null || (runner != null && gaze.Runner != runner) || !gaze.IsActive)
                    continue;

                if (stone != null && (gaze.LockedTarget == stone || stone.IsVisibleTo(gaze)))
                    return ThreatMax;
            }

            if (!_known || bot == null)
                return threat;

            var offset = bot.transform.position - _lastPosition;
            var distance = offset.magnitude;
            var fearScale = BotDifficulty.Current.fearDistanceMultiplier; // Fixed for the whole match (B4.2).
            if (distance < CloseThreatDistance * fearScale)
                return ThreatHigh;

            if (distance < FacingThreatDistance * fearScale && _hasForward)
            {
                var flat = offset;
                flat.y = 0f;
                var forward = _lastForward;
                forward.y = 0f;
                if (flat.sqrMagnitude > 0.0001f && forward.sqrMagnitude > 0.0001f && Vector3.Angle(forward, flat) < FacingThreatAngle)
                    return ThreatMedium;
            }

            return threat;
        }

        /// <summary>
        /// Whether <paramref name="site"/> is calm enough to go there: the camper is not remembered (nothing seen or heard for
        /// <paramref name="unknownSeconds"/>) or the last known position is further than <paramref name="minDistance"/> from it.
        /// </summary>
        public bool IsSiteCalm(Vector3 site, float minDistance, float unknownSeconds, float now)
        {
            if (!_known || now - _lastStimulus >= unknownSeconds)
                return true;

            var offset = site - _lastPosition;
            offset.y = 0f;
            return offset.sqrMagnitude > minDistance * minDistance;
        }

        // The camper is a PlayerCharacter with the Camper role; otherwise (bot camper) the CampistaBot. Never reads a camera.
        private static bool TryFindCamper(NetworkRunner runner, out Vector3 position, out Vector3 forward)
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var other = all[i];
                if (other != null && other.Role == PlayerRole.Camper && other.Runner == runner && other.Object != null && other.Object.IsValid)
                {
                    position = other.transform.position;
                    forward = other.transform.forward;
                    return true;
                }
            }

            var bot = CampistaBot.Instance;
            if (bot != null && bot.Object != null && bot.Object.IsValid && bot.Runner == runner)
            {
                position = bot.transform.position;
                forward = bot.transform.forward;
                return true;
            }

            position = default;
            forward = default;
            return false;
        }
    }
}
