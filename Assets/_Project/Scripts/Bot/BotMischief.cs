using BetterTogether.Diagnostics;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Mischief between bots (B3.3): the low priority layer that makes the gnomes bother each other so the human sees chaos without
    /// taking part. One per master, plain C#, nothing networked (the bark and the gestures already replicate), ticked at 5 Hz by the
    /// <see cref="BotCoordinator"/>; the brains only obey its primitives (<c>GnomeBotBrain.Mischief.cs</c>). One gag at a time, only
    /// with no threat and in front of a human, and every gag has three beats (anticipation, gag, reaction) with a timeout on each step.
    /// Any interruption cuts it on the spot and cleanly (nobody is left mounted); a new master starts with none, so the gag is lost and
    /// the bots go back to their business (the rule of B2.2). Late joiners and leavers need nothing: the brains' states are local.
    /// </summary>
    public sealed class BotMischief
    {
        /// <summary>The gags of the card, plus the dance round of a finished task.</summary>
        public enum Gag : byte { None, Imitator, Throw, LookAtMe, StatueNudge, Shove, RideOn, Taunt, Dance }

        private enum Beat : byte { Idle, Anticipation, Gag, Reaction }

        private const float TickSeconds = 0.2f;
        private const int TrailLength = 10;
        private const int GagCount = 9;

        private readonly GnomeBotBrain[] _brains; // By seat (index 0 unused); owned by the MatchManager.
        private readonly System.Random _rng;
        private readonly float[] _victimStamp; // Two stamps per seat: the last two times it was the victim.
        private readonly Vector3[] _trail = new Vector3[TrailLength];

        private BotMischiefSettings _settings = new();
        private TravesuraPoint[] _points;
        private float _nextPointRefresh;
        private int _trailHead;
        private int _trailCount;

        private Gag _gag;
        private Gag _lastGag;
        private Beat _beat;
        private int _step;
        private float _stepUntil;
        private float _beatStart;
        private float _gagUntil;
        private float _hardUntil;
        private float _calmSince;
        private float _nextAllowed;
        private float _lostSince;
        private float _freezeUntil;
        private bool _forced;
        private bool _scold;
        private bool _scoldGestured;
        private int _joker;
        private int _victim;
        private int _third;
        private GnomeBotBrain _jb;
        private GnomeBotBrain _vb;
        private GnomeBotBrain _tb;
        private PlayerCharacter _human;
        private Vector3 _p0;
        private Vector3 _p1;
        private Vector3 _dir;
        private int _lastTravesuras = -1;
        private int _forceCursor;

        public BotMischief(GnomeBotBrain[] brains, int seed)
        {
            _brains = brains;
            _rng = new System.Random(unchecked(seed * 17 + 3));
            _victimStamp = new float[brains.Length * 2];
            for (var i = 0; i < _victimStamp.Length; i++)
                _victimStamp[i] = -1000f;
        }

        /// <summary>Balance values (the MatchManager hands them over every tick; null keeps the current ones).</summary>
        public BotMischiefSettings Settings
        {
            get => _settings;
            set
            {
                if (value != null)
                    _settings = value;
            }
        }

        /// <summary>A gag (or a dance round) is running.</summary>
        public bool Active => _gag != Gag.None;

        /// <summary>The running gag (None when idle). For the debug overlay.</summary>
        public Gag Current => _gag;

        // ---------------------------------------------------------------- Tick

        /// <summary>Master only, 5 Hz, while the match is Playing.</summary>
        public void Tick(NetworkRunner runner, float now, BotTeamSense team)
        {
            if (!_settings.enabled)
            {
                if (Active)
                    End(now, "disabled");

                return;
            }

            var maxThreat = AnyBotThreat(team, out var anyDown);
            var action = maxThreat > _settings.maxThreat || anyDown;
            PollTravesuras(runner, now, team, action);
            if (Active)
            {
                if (action)
                {
                    End(now, "action");
                    _calmSince = now;
                    return;
                }

                Run(runner, now, team);
                return;
            }

            if (action)
            {
                _calmSince = now;
                return;
            }

            if (now < _nextAllowed)
                return;

            var calm = Mathf.Clamp01((now - _calmSince) / _settings.calmRampSeconds);
            if (calm <= 0f)
                return;

            // One roll per tick, for the bots that look for trouble: the calmer it is, the likelier; Ramón rolls far more than Tina.
            var perTick = _settings.chancePerSecond * BotDifficulty.Current.mischiefFrequencyMultiplier * calm * TickSeconds;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null)
                    continue;

                var weight = brain.Persona.mischiefWeight;
                if (weight < _settings.starterMinWeight || _rng.NextDouble() >= perTick * weight)
                    continue;

                if (TryBegin(runner, now, team, seat, Gag.None, false))
                    return;
            }
        }

        /// <summary>Debug key (F10): forces the next gag in the list that can run now (cycles on every press). False when none can.</summary>
        public bool TryForce(NetworkRunner runner, float now, BotTeamSense team)
        {
            if (Active)
                End(now, "forced");

            var joker = 0;
            var best = -1f;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain != null && brain.Persona.mischiefWeight > best && brain.CanStartMischief(now))
                {
                    best = brain.Persona.mischiefWeight;
                    joker = seat;
                }
            }

            if (joker == 0)
                return false;

            for (var i = 0; i < GagCount; i++)
            {
                var gag = (Gag)(1 + (_forceCursor + i) % (GagCount - 1));
                if (gag == Gag.Dance || !TryBegin(runner, now, team, joker, gag, true))
                    continue;

                _forceCursor = (int)gag % (GagCount - 1);
                return true;
            }

            return false;
        }

        /// <summary>A human finished a prank or a recipe: the free bots dance around it for a moment (if no gag is running).</summary>
        public bool Celebrate(NetworkRunner runner, float now, BotTeamSense team)
        {
            if (!_settings.enabled || Active || AnyBotThreat(team, out var down) > _settings.maxThreat || down)
                return false;

            PlayerCharacter best = null;
            var bestSqr = _settings.danceHumanDistance * _settings.danceHumanDistance;
            var bots = FirstFreeBot(now);
            if (bots == 0)
                return false;

            var origin = _brains[bots].Character.transform.position;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var human = all[i];
                if (!IsFreeHumanGnome(human, runner) || IsKeepOut(runner, human.transform.position, null))
                    continue;

                var sqr = Flat(human.transform.position - origin).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = human;
                }
            }

            if (best == null)
                return false;

            _human = best;
            _joker = _victim = _third = 0;
            _jb = _vb = _tb = null;
            var count = 0;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || !brain.CanStartMischief(now))
                    continue;

                if (count == 0) { _joker = seat; _jb = brain; }
                else if (count == 1) { _victim = seat; _vb = brain; }
                else if (count == 2) { _third = seat; _tb = brain; }
                else break;

                count++;
            }

            Start(now, Gag.Dance, false);
            _dir = best.transform.position;
            _step = 0;
            _beat = Beat.Gag;
            _stepUntil = now + _settings.approachTimeout;
            _gagUntil = now + _settings.approachTimeout + _settings.danceSeconds + 1f;
            Ring();
            return true;
        }

        /// <summary>The match left the Playing phase or the coordinator is being reset: the gag ends cleanly.</summary>
        public void Reset(float now)
        {
            if (Active)
                End(now, "reset");

            _lastTravesuras = -1;
        }

        // ---------------------------------------------------------------- Starting

        // Looks for a victim, a gag and an audience for the joker; false (nothing changed) when there is none.
        private bool TryBegin(NetworkRunner runner, float now, BotTeamSense team, int joker, Gag only, bool force)
        {
            var jb = _brains[joker];
            if (jb == null || !jb.CanStartMischief(now))
                return false;

            var jokerPos = jb.Character.transform.position;
            var jokerWeight = jb.Persona.mischiefWeight;
            var victim = PickVictim(now, joker, force);
            var victimPos = victim != 0 ? _brains[victim].Character.transform.position : jokerPos;
            var center = victim != 0 ? (jokerPos + victimPos) * 0.5f : jokerPos;
            PlayerCharacter witness;
            if (force)
                witness = NearestFreeHuman(runner, center);
            else if (!FindWitness(runner, center, out witness))
                return false;

            if (witness == null || IsKeepOut(runner, center, witness) || IsKeepOut(runner, witness.transform.position, null))
                return false;

            var disguised = victim != 0 && _brains[victim].MischiefDisguised;
            var gag = only;
            if (gag == Gag.None)
            {
                gag = PickGag(jokerWeight, victim, disguised);
                if (gag == Gag.None)
                    return false;
            }
            else if (!Feasible(gag, jokerWeight, victim, disguised))
            {
                return false;
            }

            if (gag != Gag.Imitator && victim == 0)
                return false;

            _human = witness;
            _joker = joker;
            _victim = gag == Gag.Imitator ? 0 : victim;
            _third = 0;
            _jb = jb;
            _vb = _victim != 0 ? _brains[_victim] : null;
            _tb = null;
            Start(now, gag, force);
            return true;
        }

        private void Start(float now, Gag gag, bool force)
        {
            _gag = gag;
            _lastGag = gag;
            _forced = force;
            _beat = Beat.Anticipation;
            _beatStart = now;
            _step = 0;
            _lostSince = -1f;
            _freezeUntil = 0f;
            _scold = false;
            _trailCount = 0;
            _hardUntil = now + 60f;
            _stepUntil = now + _settings.approachTimeout;
            _jb?.MischiefBegin();
            if (_vb != null && gag != Gag.StatueNudge)
                _vb.MischiefBegin();

            if (gag != Gag.Dance)
            {
                var look = _vb != null ? _vb.Character.transform.position : _human.transform.position;
                _jb.MischiefFace(look);
                _jb.Say(BotBark.Jeje);
            }

            if (_victim != 0 && gag != Gag.Dance)
                Stamp(_victim, now);

            if (Telemetry.Enabled && _jb != null)
                Telemetry.Begin("bot_mischief", _jb.Character).Str("gag", gag.ToString()).Int("joker", _joker).Int("victim", _victim).Int("forced", force ? 1 : 0).Send();
        }

        private int FirstFreeBot(float now)
        {
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                if (_brains[seat] != null && _brains[seat].CanStartMischief(now))
                    return seat;
            }

            return 0;
        }

        // Victim by weight (Pipo first), skipping any that already took the limit inside the window.
        private int PickVictim(float now, int joker, bool force)
        {
            var total = 0f;
            for (var seat = 1; seat < _brains.Length; seat++)
                total += VictimScore(now, joker, seat, force);

            if (total <= 0f)
                return 0;

            var roll = (float)_rng.NextDouble() * total;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                roll -= VictimScore(now, joker, seat, force);
                if (roll <= 0f && VictimScore(now, joker, seat, force) > 0f)
                    return seat;
            }

            return 0;
        }

        private float VictimScore(float now, int joker, int seat, bool force)
        {
            var brain = _brains[seat];
            if (seat == joker || brain == null)
                return 0f;

            // A disguised bot is hiding (statue nudge); every other victim has to be free like the joker.
            if (!brain.CanStartMischief(now) && !brain.MischiefDisguised)
                return 0f;

            if (!force)
            {
                var recent = 0;
                if (now - _victimStamp[seat * 2] < _settings.victimWindowSeconds)
                    recent++;
                if (now - _victimStamp[seat * 2 + 1] < _settings.victimWindowSeconds)
                    recent++;

                if (recent >= _settings.maxPerVictim)
                    return 0f;
            }

            return Mathf.Max(0.01f, brain.Persona.mischiefVictimWeight);
        }

        private void Stamp(int seat, float now)
        {
            // Slot (seat * 2) holds the newest stamp, slot (seat * 2 + 1) the one before.
            _victimStamp[seat * 2 + 1] = _victimStamp[seat * 2];
            _victimStamp[seat * 2] = now;
        }

        private bool Feasible(Gag gag, float jokerWeight, int victim, bool disguised)
        {
            switch (gag)
            {
                case Gag.Imitator: return jokerWeight >= _settings.imitatorMinWeight;
                case Gag.StatueNudge: return victim != 0 && disguised;
                case Gag.Dance: return false;
                default: return victim != 0 && !disguised;
            }
        }

        // Random gag by weight (the funnier ones first), never the same as the last one.
        private Gag PickGag(float jokerWeight, int victim, bool disguised)
        {
            var total = 0f;
            for (var g = 1; g < GagCount; g++)
                total += GagWeight((Gag)g, jokerWeight, victim, disguised);

            if (total <= 0f)
                return Gag.None;

            var roll = (float)_rng.NextDouble() * total;
            for (var g = 1; g < GagCount; g++)
            {
                var w = GagWeight((Gag)g, jokerWeight, victim, disguised);
                roll -= w;
                if (roll <= 0f && w > 0f)
                    return (Gag)g;
            }

            return Gag.None;
        }

        private float GagWeight(Gag gag, float jokerWeight, int victim, bool disguised)
        {
            if (gag == _lastGag || !Feasible(gag, jokerWeight, victim, disguised))
                return 0f;

            switch (gag)
            {
                case Gag.Imitator: return 3f;
                case Gag.Throw: return 3f;
                case Gag.LookAtMe: return 2f;
                case Gag.StatueNudge: return 4f;
                case Gag.Shove: return 1.5f;
                default: return 1f;
            }
        }

        // ---------------------------------------------------------------- Running

        private void Run(NetworkRunner runner, float now, BotTeamSense team)
        {
            if (!StillValid(runner, now, team))
                return;

            if (IsKeepOut(runner, _gag == Gag.Imitator || _gag == Gag.Dance ? _human.transform.position : ActorCenter(), null))
            {
                End(now, "keep_out");
                return;
            }

            // Without an audience the gag stops after a few seconds (a forced one keeps going, so it can be tested from anywhere).
            var seen = _human != null && (_forced || _gag == Gag.Dance || _gag == Gag.Imitator || FindWitness(runner, ActorCenter(), out _));
            if (seen)
            {
                _lostSince = -1f;
            }
            else if (_lostSince < 0f)
            {
                _lostSince = now;
            }
            else if (now - _lostSince >= _settings.witnessLostSeconds)
            {
                End(now, "no_audience");
                return;
            }

            if (now >= _hardUntil || now >= _stepUntil)
            {
                End(now, "timeout");
                return;
            }

            switch (_beat)
            {
                case Beat.Anticipation:
                    if (now - _beatStart >= _settings.anticipationSeconds)
                    {
                        _beat = Beat.Gag;
                        _step = 0;
                        _stepUntil = now + _settings.approachTimeout;
                    }

                    break;
                case Beat.Gag:
                    RunGag(now);
                    break;
                case Beat.Reaction:
                    RunReaction(now);
                    break;
            }
        }

        // Every brain in the gag is still ours and nobody is stone, caged, under threat or with a human on it.
        private bool StillValid(NetworkRunner runner, float now, BotTeamSense team)
        {
            if (!BrainOk(_joker, _jb, now, team, true) || (_victim != 0 && !BrainOk(_victim, _vb, now, team, _gag != Gag.StatueNudge)) ||
                (_third != 0 && !BrainOk(_third, _tb, now, team, true)))
            {
                End(now, "interrupt");
                return false;
            }

            if (_gag != Gag.Dance && !IsFreeHumanGnome(_human, runner))
            {
                End(now, "human_gone");
                return false;
            }

            return true;
        }

        private bool BrainOk(int seat, GnomeBotBrain brain, float now, BotTeamSense team, bool mustObey)
        {
            if (brain == null || _brains[seat] != brain || brain.Character == null || brain.IsStoneOrCaptured || brain.MischiefHumanRider)
                return false;

            if (brain.MischiefThreat(team) > _settings.maxThreat)
                return false;

            return !mustObey || brain.InMischief;
        }

        private void RunGag(float now)
        {
            switch (_gag)
            {
                case Gag.Imitator: GagImitator(now); break;
                case Gag.Throw: GagThrow(now); break;
                case Gag.LookAtMe: GagLookAtMe(now); break;
                case Gag.StatueNudge:
                case Gag.Shove: GagShove(now); break;
                case Gag.RideOn: GagRideOn(now); break;
                case Gag.Taunt: GagTaunt(now); break;
                case Gag.Dance: GagDance(now); break;
            }
        }

        // Ramón walks 1.5 m behind the human with a lag, and freezes in a pose whenever the human turns round to look at him.
        private void GagImitator(float now)
        {
            var human = _human.transform;
            _trail[_trailHead] = human.position;
            _trailHead = (_trailHead + 1) % TrailLength;
            if (_trailCount < TrailLength)
                _trailCount++;

            if (_step == 0)
            {
                _step = 1;
                _gagUntil = now + Mathf.Lerp(_settings.imitatorSeconds.x, _settings.imitatorSeconds.y, (float)_rng.NextDouble());
                _stepUntil = _gagUntil + 1f;
            }

            if (now >= _gagUntil)
            {
                _jb.Say(BotBark.Jeje);
                End(now, "done");
                return;
            }

            var jokerPos = _jb.Character.transform.position;
            var forward = Flat(human.forward);
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            var toJoker = Flat(jokerPos - human.position);
            var watched = toJoker.sqrMagnitude < _settings.imitatorWatchDistance * _settings.imitatorWatchDistance && Vector3.Angle(forward, toJoker) < _settings.imitatorTurnAngle;
            if (watched && now >= _freezeUntil)
            {
                // Caught: one stiff pose per freeze (the guard above makes this run once until the freeze ends).
                _freezeUntil = now + Mathf.Max(_settings.imitatorFreezeSeconds, _settings.gestureStillSeconds);
                _jb.MischiefMovement?.PlayCoopGesture(PlayerMovement.CoopGesture.Stiff);
            }

            // Never in the human's way: too close, or the human walking at it, means a pose (the copy waits behind).
            var previous = _trail[(_trailHead - 2 + 2 * TrailLength) % TrailLength];
            var step = Flat(human.position - previous);
            var closing = _trailCount > 1 && step.magnitude / TickSeconds > 1f && toJoker.sqrMagnitude > 0.0001f &&
                Vector3.Dot(step.normalized, toJoker.normalized) > 0.5f && toJoker.sqrMagnitude < 9f;
            if (toJoker.sqrMagnitude < _settings.imitatorDistance * _settings.imitatorDistance || closing)
                _freezeUntil = Mathf.Max(_freezeUntil, now + TickSeconds * 2f);

            if (now < _freezeUntil)
            {
                _jb.MischiefHold();
                return;
            }

            var lag = Mathf.Clamp(Mathf.RoundToInt(_settings.imitatorLagSeconds / TickSeconds), 0, _trailCount - 1);
            var delayed = _trail[(_trailHead - 1 - lag + 2 * TrailLength) % TrailLength];
            _jb.MischiefWalk(delayed - forward * _settings.imitatorDistance, false, 1f, 0.4f);
            _stepUntil = _gagUntil + 1f;
        }

        // The joker lifts the victim towards a free side; the victim stays stiff for a second after it lands.
        private void GagThrow(float now)
        {
            var va = _vb.MischiefAssist;
            var ja = _jb.MischiefAssist;
            if (va == null || ja == null)
            {
                End(now, "no_verb");
                return;
            }

            var victimPos = _vb.Character.transform.position;
            if (_step == 0)
            {
                if (!FindLanding(victimPos, _jb.Character.transform.position, out _dir))
                {
                    End(now, "no_landing");
                    return;
                }

                _p0 = victimPos - _dir * (_settings.verbReach * 0.8f);
                _step = 1;
                _stepUntil = now + _settings.approachTimeout;
            }

            if (_step == 1)
            {
                _jb.MischiefWalk(_p0, false, _settings.sneakSpeed, 0.35f);
                _vb.MischiefFace(_p0);
                if (_jb.MischiefFailed)
                {
                    End(now, "unreachable");
                    return;
                }

                if (_jb.MischiefArrived || Flat(_p0 - _jb.Character.transform.position).sqrMagnitude < 0.25f)
                {
                    _jb.MischiefFace(victimPos);
                    if (ja.TryBoost(va, _dir))
                    {
                        _step = 2;
                        _beatStart = now;
                        _stepUntil = now + _settings.verbTimeout + 2f;
                    }
                }

                return;
            }

            // Step 2: wait for the flight (at most a moment), then the stiff second.
            _vb.MischiefHold();
            var airborne = _vb.MischiefMovement != null && _vb.MischiefMovement.IsAirborne;
            if (_step == 2 && (airborne || now - _beatStart > 0.8f))
            {
                _step = airborne ? 3 : 4;
                _beatStart = now;
            }

            if (_step == 3 && !airborne)
            {
                _step = 4;
                _beatStart = now;
                _vb.MischiefMovement?.PlayCoopGesture(PlayerMovement.CoopGesture.Stiff); // Once: landing after the throw.
            }

            if (_step == 4 && now - _beatStart >= Mathf.Max(_settings.throwStiffSeconds, _settings.gestureStillSeconds))
                BeginReaction(now);
        }

        // Two bots build a tower in front of the human; the one on top shows off and jumps.
        private void GagLookAtMe(float now)
        {
            var js = _jb.MischiefStack;
            var vs = _vb.MischiefStack;
            if (js == null || vs == null)
            {
                End(now, "no_verb");
                return;
            }

            if (_step == 0)
            {
                var human = _human.transform;
                var forward = Flat(human.forward);
                forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
                var spot = human.position + forward * _settings.towerFrontDistance + new Vector3(forward.z, 0f, -forward.x) * _settings.towerSideOffset;
                if (!_vb.MischiefTrySample(spot, 1.5f, out _p0) || IsKeepOut(RunnerOf(), _p0, null))
                {
                    End(now, "no_spot");
                    return;
                }

                _step = 1;
                _stepUntil = now + _settings.approachTimeout + 4f;
            }

            if (_step == 1)
            {
                _vb.MischiefWalk(_p0, false, 1f, 0.4f);
                var baseNear = Flat(_p0 - _vb.Character.transform.position).sqrMagnitude < 0.5f;
                _jb.MischiefWalk(baseNear ? _vb.Character.transform.position : _p0, false, 1f, _settings.verbReach * 0.8f);
                if (_vb.MischiefFailed || _jb.MischiefFailed)
                {
                    End(now, "unreachable");
                    return;
                }

                if (baseNear)
                {
                    _vb.MischiefHold();
                    if (Flat(_vb.Character.transform.position - _jb.Character.transform.position).sqrMagnitude <= _settings.verbReach * _settings.verbReach &&
                        js.TryClimbOnto(vs))
                    {
                        _step = 2;
                        _beatStart = now;
                        _stepUntil = now + _settings.towerShowSeconds + _settings.verbTimeout + 4f;
                        _jb.Say(BotBark.MiraMira);
                    }
                }

                return;
            }

            if (_step == 2)
            {
                _jb.MischiefHold();
                if (!js.IsRiding)
                {
                    End(now, "fell");
                    return;
                }

                if (now - _beatStart >= _settings.towerShowSeconds * 0.5f)
                    _jb.MischiefAssist?.TryTaunt();

                if (now - _beatStart >= _settings.towerShowSeconds)
                {
                    var toHuman = Flat(_human.transform.position - _jb.Character.transform.position);
                    if (js.RequestDismount(true, toHuman.sqrMagnitude > 0.01f ? toHuman.normalized : Vector3.forward))
                    {
                        _step = 3;
                        _beatStart = now;
                    }
                    else if (now - _beatStart > _settings.towerShowSeconds + _settings.verbTimeout)
                    {
                        End(now, "no_dismount");
                    }
                }

                return;
            }

            // Step 3: the jump; once it is on its feet the base cries out.
            if (!js.IsRiding && !(_jb.MischiefMovement != null && _jb.MischiefMovement.IsAirborne) && now - _beatStart > 0.4f)
                BeginReaction(now);
            else if (now - _beatStart > 3f)
                End(now, "timeout");
        }

        // Pass-by: the joker brushes the victim (a plain walk with less separation; no new physics). Statue nudge uses the same walk.
        private void GagShove(float now)
        {
            var victimPos = _vb.Character.transform.position;
            if (_step == 0)
            {
                var jokerPos = _jb.Character.transform.position;
                var toVictim = Flat(victimPos - jokerPos);
                _dir = toVictim.sqrMagnitude > 0.01f ? toVictim.normalized : Vector3.forward;
                var side = new Vector3(_dir.z, 0f, -_dir.x) * (_rng.Next(2) == 0 ? 1f : -1f) * _settings.brushDistance;
                _p0 = victimPos - _dir * 1.5f + side;
                _p1 = victimPos + _dir * _settings.passBeyond + side;
                _step = 1;
                _stepUntil = now + _settings.approachTimeout + 4f;
            }

            if (_jb.MischiefFailed)
            {
                End(now, "unreachable");
                return;
            }

            var jokerAt = _jb.Character.transform.position;
            if (_step == 1)
            {
                _jb.MischiefWalk(_p0, false, _settings.sneakSpeed, 0.4f);
                if (_jb.MischiefArrived)
                    _step = 2;

                return;
            }

            _jb.MischiefWalk(_p1, false, 1f, 0.5f);
            if (_jb.MischiefArrived || Flat(_p1 - jokerAt).sqrMagnitude < 0.36f)
                BeginReaction(now);
        }

        // The joker climbs onto the victim to be annoying; after a moment the victim spins and drops it.
        private void GagRideOn(float now)
        {
            var js = _jb.MischiefStack;
            var vs = _vb.MischiefStack;
            if (js == null || vs == null)
            {
                End(now, "no_verb");
                return;
            }

            if (_step == 0)
            {
                _step = 1;
                _stepUntil = now + _settings.approachTimeout + _settings.verbTimeout;
            }

            if (_step == 1)
            {
                _jb.MischiefWalk(_vb.Character.transform.position, false, _settings.sneakSpeed, _settings.verbReach * 0.8f);
                if (_jb.MischiefFailed)
                {
                    End(now, "unreachable");
                    return;
                }

                if (Flat(_vb.Character.transform.position - _jb.Character.transform.position).sqrMagnitude <= _settings.verbReach * _settings.verbReach &&
                    js.TryClimbOnto(vs))
                {
                    _step = 2;
                    _beatStart = now;
                    _stepUntil = now + _settings.rideSeconds + _settings.verbTimeout + 4f;
                    _vb.MischiefHold(_settings.rideSpinSpeed);
                }

                return;
            }

            if (_step == 2)
            {
                _jb.MischiefHold();
                if (!js.IsRiding)
                {
                    BeginReaction(now);
                    return;
                }

                if (now - _beatStart >= _settings.rideSeconds)
                {
                    var away = Flat(_jb.Character.transform.position - _vb.Character.transform.position);
                    if (js.RequestDismount(true, away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward))
                        _step = 3;
                    else if (now - _beatStart > _settings.rideSeconds + _settings.verbTimeout)
                        End(now, "no_dismount");
                }

                return;
            }

            _vb.MischiefHold();
            if (!js.IsRiding)
                BeginReaction(now);
        }

        // The joker walks up to 2 m and makes fun of the victim.
        private void GagTaunt(float now)
        {
            var victimPos = _vb.Character.transform.position;
            if (_step == 0)
            {
                var from = Flat(_jb.Character.transform.position - victimPos);
                _dir = from.sqrMagnitude > 0.01f ? from.normalized : Vector3.back;
                _p0 = victimPos + _dir * _settings.tauntDistance;
                _step = 1;
                _stepUntil = now + _settings.approachTimeout;
            }

            if (_step == 1)
            {
                _jb.MischiefWalk(_p0, false, _settings.sneakSpeed, 0.35f);
                if (_jb.MischiefFailed)
                {
                    End(now, "unreachable");
                    return;
                }

                if (_jb.MischiefArrived)
                {
                    _step = 2;
                    _beatStart = now;
                    _jb.Say(BotBark.Burla);
                }

                return;
            }

            _jb.MischiefFace(victimPos);
            _jb.MischiefAssist?.TryTaunt();
            if (now - _beatStart >= 1.4f)
                BeginReaction(now);
        }

        // Dance round: the free bots walk to a ring round the human, turn to it, and dance.
        private void GagDance(float now)
        {
            if (!IsFreeHumanGnome(_human, RunnerOf()))
            {
                End(now, "human_gone");
                return;
            }

            var center = _human.transform.position;
            if (_step == 0)
            {
                Ring();
                var arrived = true;
                if (_jb != null)
                    arrived &= _jb.MischiefArrived;
                if (_vb != null)
                    arrived &= _vb.MischiefArrived;
                if (_tb != null)
                    arrived &= _tb.MischiefArrived;

                if (arrived || FailedAny())
                {
                    _step = 1;
                    _beatStart = now;
                    _stepUntil = now + _settings.danceSeconds + 3f;
                }

                return;
            }

            if (now - _beatStart < 0.4f)
            {
                _jb?.MischiefFace(center);
                _vb?.MischiefFace(center);
                _tb?.MischiefFace(center);
                return;
            }

            _jb?.MischiefHold(0f, false, true);
            _vb?.MischiefHold(0f, false, true);
            _tb?.MischiefHold(0f, false, true);
            if (now - _beatStart >= 0.4f + _settings.danceSeconds)
                End(now, "done");
        }

        private bool FailedAny() => (_jb != null && _jb.MischiefFailed) || (_vb != null && _vb.MischiefFailed) || (_tb != null && _tb.MischiefFailed);

        // Sends each dancer to its place on the ring; the same call every tick keeps the walk going.
        private void Ring()
        {
            var center = _human.transform.position;
            var n = (_jb != null ? 1 : 0) + (_vb != null ? 1 : 0) + (_tb != null ? 1 : 0);
            var index = 0;
            RingOne(_jb, ref index, n, center);
            RingOne(_vb, ref index, n, center);
            RingOne(_tb, ref index, n, center);
        }

        private void RingOne(GnomeBotBrain brain, ref int index, int n, Vector3 center)
        {
            if (brain == null)
                return;

            var angle = (index * 360f / Mathf.Max(1, n)) + 40f;
            index++;
            var point = center + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * _settings.danceRingRadius;
            brain.MischiefTrySample(point, 2f, out var sampled);
            brain.MischiefWalk(sampled, false, 1f, 0.5f);
        }

        // ---------------------------------------------------------------- Reaction

        // The victim shouts and chases the joker for a few seconds, or Tina steps in between and scolds.
        private void BeginReaction(float now)
        {
            _beat = Beat.Reaction;
            _beatStart = now;
            _step = 0;
            _tb = null;
            _third = 0;
            _scold = false;
            _scoldGestured = false;
            if (_vb == null)
            {
                End(now, "done");
                return;
            }

            // The victim of a statue nudge was hiding: it only reacts if it is free to.
            if (!_vb.InMischief)
            {
                if (!_vb.CanStartMischief(now))
                {
                    End(now, "done");
                    return;
                }

                _vb.MischiefBegin();
            }

            if (_rng.NextDouble() < _settings.scoldChance)
            {
                for (var seat = 1; seat < _brains.Length; seat++)
                {
                    var brain = _brains[seat];
                    if (seat == _joker || seat == _victim || brain == null || !brain.CanStartMischief(now))
                        continue;

                    // The one who scolds is the least of a victim of the rest (Tina).
                    if (_tb == null || brain.Persona.mischiefVictimWeight < _tb.Persona.mischiefVictimWeight)
                    {
                        _tb = brain;
                        _third = seat;
                    }
                }
            }

            _scold = _tb != null;
            if (_scold)
            {
                _tb.MischiefBegin();
                _p0 = (_jb.Character.transform.position + _vb.Character.transform.position) * 0.5f;
                _gagUntil = now + _settings.scoldSeconds;
                _tb.Say(BotBark.Regana);
            }
            else
            {
                _vb.Say(BotBark.Ramon);
                _vb.MischiefMovement?.PlayCoopGesture(PlayerMovement.CoopGesture.ShakeFist); // Once; RunReaction keeps the victim still first.
                _gagUntil = now + Mathf.Lerp(_settings.chaseSeconds.x, _settings.chaseSeconds.y, (float)_rng.NextDouble());
                var away = Flat(_jb.Character.transform.position - _vb.Character.transform.position);
                _dir = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            }

            _stepUntil = _gagUntil + 2f;
            _hardUntil = Mathf.Max(_hardUntil, _gagUntil + 5f);
        }

        private void RunReaction(float now)
        {
            if (_scold)
            {
                _tb.MischiefWalk(_p0, false, 1f, 0.6f);
                if (_tb.MischiefArrived)
                {
                    _tb.MischiefFace(_jb.Character.transform.position);
                    if (!_scoldGestured)
                    {
                        _scoldGestured = true; // Once per scolding, on arrival (walking would cut the clip).
                        _tb.MischiefMovement?.PlayCoopGesture(PlayerMovement.CoopGesture.WagFinger);
                    }
                }

                _vb.MischiefFace(_jb.Character.transform.position);
                _jb.MischiefFace(_tb.Character.transform.position);
                if (now >= _gagUntil)
                    End(now, "scolded");

                return;
            }

            // The joker strolls away, laughing; the victim walks after it quickly (a walk, never a run).
            var victimAt = _vb.Character.transform.position;
            var jokerAt = _jb.Character.transform.position;
            var flee = jokerAt + _dir * 3f;
            _jb.MischiefTrySample(flee, 3f, out var sampled);
            _jb.MischiefWalk(sampled, false, 0.9f, 0.5f);
            if (now - _beatStart < _settings.gestureStillSeconds)
                _vb.MischiefHold(); // Shaking the fist first, then the chase.
            else
                _vb.MischiefWalk(jokerAt, false, 1f, 1f);
            if (now >= _gagUntil || Flat(jokerAt - victimAt).sqrMagnitude < 1.1f * 1.1f)
                End(now, "chased");
        }

        // ---------------------------------------------------------------- Ending

        /// <summary>Ends the gag at once and cleanly: riders step off first, then every brain goes back to its business.</summary>
        private void End(float now, string result)
        {
            if (_gag == Gag.None)
                return;

            if (Telemetry.Enabled && _jb != null)
                Telemetry.Begin("bot_mischief_end", _jb.Character).Str("gag", _gag.ToString()).Str("result", result).Send();

            Release(_jb);
            Release(_vb);
            Release(_tb);
            _gag = Gag.None;
            _beat = Beat.Idle;
            _jb = _vb = _tb = null;
            _joker = _victim = _third = 0;
            _human = null;
            _forced = false;
            _scold = false;
            _nextAllowed = now + _settings.cooldownSeconds / BotDifficulty.Current.mischiefFrequencyMultiplier;
            _calmSince = now;
        }

        private static void Release(GnomeBotBrain brain)
        {
            if (brain == null)
                return;

            var stack = brain.MischiefStack;
            if (stack != null && stack.IsRiding && !brain.MischiefHumanRider)
                stack.RequestDismount(false, Vector3.zero);

            brain.MischiefEnd();
        }

        // ---------------------------------------------------------------- Helpers

        // Highest threat on any bot; anyDown is true when a bot is stone or caged (action in the match).
        private float AnyBotThreat(BotTeamSense team, out bool anyDown)
        {
            var max = 0f;
            anyDown = false;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null)
                    continue;

                if (brain.IsStoneOrCaptured)
                    anyDown = true;

                max = Mathf.Max(max, brain.MischiefThreat(team));
            }

            return max;
        }

        // A task of the humans was completed: the free bots dance round the nearest human.
        private void PollTravesuras(NetworkRunner runner, float now, BotTeamSense team, bool action)
        {
            var match = MatchManager.Instance;
            if (match == null)
                return;

            var done = match.TravesurasDone;
            if (_lastTravesuras < 0)
            {
                _lastTravesuras = done;
                return;
            }

            if (done > _lastTravesuras && !action)
                Celebrate(runner, now, team);

            _lastTravesuras = done;
        }

        private NetworkRunner _runnerCache;

        private NetworkRunner RunnerOf()
        {
            if (_runnerCache == null)
            {
                for (var seat = 1; seat < _brains.Length && _runnerCache == null; seat++)
                {
                    if (_brains[seat] != null && _brains[seat].Character != null)
                        _runnerCache = _brains[seat].Character.Runner;
                }
            }

            return _runnerCache;
        }

        private Vector3 ActorCenter()
        {
            var a = _jb != null ? _jb.Character.transform.position : Vector3.zero;
            return _vb != null ? (a + _vb.Character.transform.position) * 0.5f : a;
        }

        private static bool IsFreeHumanGnome(PlayerCharacter human, NetworkRunner runner)
        {
            if (human == null || human.IsBot || human.Role != PlayerRole.Gnome || human.Object == null || !human.Object.IsValid || human.Runner != runner)
                return false;

            if (human.TryGetComponent<Petrifiable>(out var stone) && stone.IsStone)
                return false;

            return !(human.TryGetComponent<GnomeCapture>(out var capture) && capture.IsCaptured);
        }

        private PlayerCharacter NearestFreeHuman(NetworkRunner runner, Vector3 point)
        {
            PlayerCharacter best = null;
            var bestSqr = float.MaxValue;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var human = all[i];
                if (!IsFreeHumanGnome(human, runner))
                    continue;

                var sqr = Flat(human.transform.position - point).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = human;
                }
            }

            return best;
        }

        // A free human that sees the point: inside its horizontal view cone and within the audience distance.
        private bool FindWitness(NetworkRunner runner, Vector3 point, out PlayerCharacter witness)
        {
            witness = null;
            var bestSqr = float.MaxValue;
            var maxSqr = _settings.witnessDistance * _settings.witnessDistance;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var human = all[i];
                if (!IsFreeHumanGnome(human, runner))
                    continue;

                var offset = Flat(point - human.transform.position);
                var sqr = offset.sqrMagnitude;
                if (sqr > maxSqr || sqr >= bestSqr)
                    continue;

                if (sqr > 0.0001f && Vector3.Angle(Flat(human.transform.forward), offset) > _settings.witnessHalfAngle)
                    continue;

                bestSqr = sqr;
                witness = human;
            }

            return witness != null;
        }

        // Never near a prank point, the cage, or a human that is at a prank point.
        private bool IsKeepOut(NetworkRunner runner, Vector3 point, PlayerCharacter human)
        {
            var keep = _settings.keepOutDistance;
            var keepSqr = keep * keep;
            var cages = GnomeCage.All;
            for (var i = 0; i < cages.Count; i++)
            {
                var cage = cages[i];
                if (cage != null && Flat(cage.transform.position - point).sqrMagnitude <= keepSqr)
                    return true;
            }

            RefreshPoints();
            if (_points == null)
                return false;

            var all = PlayerCharacter.All;
            for (var p = 0; p < _points.Length; p++)
            {
                var spot = _points[p];
                if (spot == null)
                    continue;

                var position = spot.Position;
                if (Flat(position - point).sqrMagnitude <= keepSqr)
                    return true;

                // A human next to a prank point is probably doing it: nothing within 6 m of that human either.
                for (var i = 0; i < all.Count; i++)
                {
                    var other = all[i];
                    if (!IsFreeHumanGnome(other, runner) || Flat(other.transform.position - position).sqrMagnitude > keepSqr)
                        continue;

                    if (Flat(other.transform.position - point).sqrMagnitude <= keepSqr)
                        return true;
                }
            }

            return false;
        }

        // The level's prank points, collected now and then (never per frame; this runs on the decision of a gag only).
        private void RefreshPoints()
        {
            if (_points != null && _points.Length > 0 && !(_points[0] == null))
                return;

            if (Time.unscaledTime < _nextPointRefresh)
                return;

            _nextPointRefresh = Time.unscaledTime + 10f;
            _points = UnityEngine.Object.FindObjectsByType<TravesuraPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        }

        // A free side for the throw: away from the joker first, then turning either way; the landing must be on the Gnomo NavMesh.
        // A human closer than 'landingHumanClearance' to the flight line (victim to landing) or to the landing spot.
        private bool HumanNearSegment(Vector3 a, Vector3 b)
        {
            var runner = RunnerOf();
            var all = PlayerCharacter.All;
            var ab = Flat(b - a);
            var lengthSqr = ab.sqrMagnitude;
            var clearSqr = _settings.landingHumanClearance * _settings.landingHumanClearance;
            for (var i = 0; i < all.Count; i++)
            {
                var human = all[i];
                if (!IsFreeHumanGnome(human, runner))
                    continue;

                var ap = Flat(human.transform.position - a);
                var t = lengthSqr > 0.0001f ? Mathf.Clamp01(Vector3.Dot(ap, ab) / lengthSqr) : 0f;
                if ((ap - ab * t).sqrMagnitude < clearSqr)
                    return true;
            }

            return false;
        }

        private bool FindLanding(Vector3 victimPos, Vector3 jokerPos, out Vector3 direction)
        {
            var away = Flat(victimPos - jokerPos);
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            for (var i = 0; i < 7; i++)
            {
                var angle = i == 0 ? 0f : ((i + 1) / 2) * 50f * (i % 2 == 1 ? 1f : -1f);
                direction = Quaternion.Euler(0f, angle, 0f) * away;
                var land = victimPos + direction * _settings.throwLandingDistance;
                if (HumanNearSegment(victimPos, land) || HumanNearSegment(land, land))
                    continue;

                if (_vb.MischiefTrySample(land, 0.8f, out var sampled) && Mathf.Abs(sampled.y - victimPos.y) < 0.6f && !IsKeepOut(RunnerOf(), sampled, null))
                    return true;
            }

            direction = away;
            return false;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
