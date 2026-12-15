using System;
using BetterTogether.Diagnostics;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>What a human gnome seems to be doing, as read by the bots (B5.3). Free is the default: when in doubt, Free.</summary>
    public enum HumanIntent : byte { Free, Mission, Clowning, Fleeing, Idle }

    /// <summary>Result of the last <see cref="BotIntentReader.AskTeam"/>.</summary>
    public enum AskResult : byte { None, Pending, Yes, No }

    /// <summary>
    /// Reads the intent of each human gnome from strong signals only (master, 5 Hz, plain C#, nothing networked): a ping near an active prank
    /// point, staying near one, using one, a taunt or a dance, a known camper close. Hysteresis: a new state is entered after
    /// <c>intentEnterSeconds</c> and left after <c>intentExitSeconds</c> (a ping, a used point or a long stay near a point enter at once:
    /// they are the evidence). Also holds the social confirmation <see cref="AskTeam"/> (Tina asks "¿Vamos?" with a ping). A new master
    /// starts with none; it re-reads in seconds. Read API for the director (B5.4): <see cref="TryGet"/>, <see cref="Count"/>,
    /// <see cref="GetAt"/>, <see cref="IgnoredProposals"/>, <see cref="LastAsk"/>. No allocation per tick.
    /// </summary>
    public sealed class BotIntentReader
    {
        public const int MaxHumans = 4;
        private const int MaxPoints = 8;

        private static BotBalance B => BotBalance.Current;

        /// <summary>State of one human, a snapshot copy for the readers of the API.</summary>
        public struct Reading
        {
            public int raw;
            public PlayerCharacter human;
            public HumanIntent state;
            /// <summary>Only for Mission: the prank point the human goes for.</summary>
            public Vector3 point;
            public int pointIndex;
            public int travesura;
            /// <summary>0..1: how long the state has been held, saturating at the exit time.</summary>
            public float confidence;
            public PlayerMovement.CoopGesture lastGesture;
            public float lastGestureTime;
        }

        private struct Slot
        {
            public int raw;
            public PlayerCharacter human;
            public PlayerMovement movement;
            public float pingTime;
            public Vector3 pingPoint;
            public byte pingKind;
            public HumanIntent state;
            public HumanIntent candidate;
            public float candidateSince;
            public float stateSince;
            public Vector3 point;
            public int pointIndex;
            public int travesura;
            public int dwellPoint;
            public float dwellSince;
            public float missionUntil;
            public Vector3 missionPoint;
            public int missionIndex;
            public int missionTravesura;
            public float clowningUntil;
            public Vector3 idleAnchor;
            public float idleSince;
            public PlayerMovement.CoopGesture lastGesture;
            public float lastGestureTime;
            public float seen;
        }

        private readonly Slot[] _slots = new Slot[MaxHumans];
        private int _slotCount;
        private float _nextTick;
        private bool _subscribed;
        private NetworkRunner _runner;
        private TravesuraPoint[] _points = Array.Empty<TravesuraPoint>();
        private TravesuraLayout _pointsOwner;
        private int _lastTravesura = -1;
        private int _lastNeeded;

        // Social confirmation.
        private int _askRaw;
        private Vector3 _askPlace;
        private float _askStart;
        private float _askStartDistance;
        private float _askUntil;
        private float _nextAsk;
        private int _ignored;

        /// <summary>Result of the last ask (Pending while waiting for the answer).</summary>
        public AskResult LastAsk { get; private set; }

        /// <summary>Time (<see cref="Time.time"/>) the last ask was answered.</summary>
        public float LastAskTime { get; private set; } = float.NegativeInfinity;

        /// <summary>Proposals the humans ignored in a row (reset by a yes). For the director's "late initiative" condition.</summary>
        public int IgnoredProposals => _ignored;

        /// <summary>Monotonic count of proposals the humans answered with a no (never reset by a yes); it restarts with <see cref="Reset"/>.</summary>
        public int NoCount { get; private set; }

        /// <summary>Humans being read.</summary>
        public int Count => _slotCount;

        /// <summary>Copy of the reading of the human in position <paramref name="index"/> (0..Count-1).</summary>
        public Reading GetAt(int index)
        {
            if (index < 0 || index >= _slotCount)
                return default;

            return ToReading(in _slots[index]);
        }

        /// <summary>Intent of <paramref name="human"/>; false (Free) when it is not read yet.</summary>
        public bool TryGet(PlayerCharacter human, out Reading reading)
        {
            var raw = human != null ? human.Participant.Raw : 0;
            for (var i = 0; i < _slotCount; i++)
            {
                if (_slots[i].raw == raw && raw != 0)
                {
                    reading = ToReading(in _slots[i]);
                    return true;
                }
            }

            reading = default;
            return false;
        }

        /// <summary>Intent of <paramref name="human"/>, Free when unknown.</summary>
        public HumanIntent StateOf(PlayerCharacter human) => TryGet(human, out var reading) ? reading.state : HumanIntent.Free;

        /// <summary>Master only: forgets everything (other phase, new match). Keeps the cooldown of nothing.</summary>
        public void Reset()
        {
            Unsubscribe();
            _slotCount = 0;
            Array.Clear(_slots, 0, _slots.Length);
            _lastTravesura = -1;
            _lastNeeded = 0;
            _askRaw = 0;
            _nextAsk = 0f;
            _ignored = 0;
            NoCount = 0;
            LastAsk = AskResult.None;
            LastAskTime = float.NegativeInfinity;
        }

        /// <summary>Stops listening to the gesture event; call when the owner is destroyed.</summary>
        public void Dispose() => Reset();

        // ---- Tick ----

        /// <summary>Master only, while the match is Playing (any frame; works at 5 Hz).</summary>
        public void Tick(NetworkRunner runner, MatchManager match, BotTeamSense team, GnomeBotBrain[] brains)
        {
            var now = Time.time;
            if (!_subscribed)
            {
                PlayerMovement.GestureSeen += OnGesture;
                GnomePing.Received += OnPing;
                _subscribed = true;
            }

            if (now < _nextTick)
                return;

            _nextTick = now + Mathf.Max(0.05f, B.intentTickInterval);
            _runner = runner;
            RefreshPoints();
            var needed = NeededMask(match);
            var active = match != null && match.TravesurasRunning ? match.ActiveTravesura : -1;
            var usedMask = active == _lastTravesura ? _lastNeeded & ~needed : 0;
            _lastTravesura = active;
            _lastNeeded = needed;

            CollectHumans(runner, now);
            for (var i = 0; i < _slotCount; i++)
                Read(ref _slots[i], now, team, active, needed, usedMask);

            UpdateAsk(now);
        }

        private void CollectHumans(NetworkRunner runner, float now)
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var human = all[i];
                if (!IsHumanGnome(human, runner))
                    continue;

                var raw = human.Participant.Raw;
                var index = -1;
                for (var s = 0; s < _slotCount; s++)
                {
                    if (_slots[s].raw == raw)
                    {
                        index = s;
                        break;
                    }
                }

                if (index < 0)
                {
                    if (_slotCount >= MaxHumans)
                        continue;

                    index = _slotCount++;
                    _slots[index] = new Slot
                    {
                        raw = raw,
                        human = human,
                        movement = human.GetComponent<PlayerMovement>(),
                        pingTime = float.NegativeInfinity,
                        candidateSince = now,
                        stateSince = now,
                        dwellPoint = -1,
                        idleAnchor = human.transform.position,
                        idleSince = now,
                        lastGestureTime = float.NegativeInfinity,
                    };
                }

                _slots[index].human = human;
                _slots[index].seen = now;
            }

            // A human that left (or stopped being a gnome) is forgotten; the slots stay packed.
            for (var s = _slotCount - 1; s >= 0; s--)
            {
                if (_slots[s].seen >= now - 0.001f)
                    continue;

                _slots[s] = _slots[_slotCount - 1];
                _slots[_slotCount - 1] = default;
                _slotCount--;
            }
        }

        private void Read(ref Slot slot, float now, BotTeamSense team, int active, int needed, int usedMask)
        {
            var human = slot.human;
            var position = human.transform.position;
            var candidate = HumanIntent.Free;
            var strong = false;

            // Mission evidence: ping near an active point, using one, or staying near one.
            var nearIndex = NearestNeeded(position, active, needed, B.intentDwellRadius, out var nearPoint);
            if (nearIndex >= 0)
            {
                if (slot.dwellPoint != nearIndex)
                {
                    slot.dwellPoint = nearIndex;
                    slot.dwellSince = now;
                }
            }
            else
                slot.dwellPoint = -1;

            if (usedMask != 0)
            {
                var usedIndex = NearestUsed(position, active, usedMask, B.intentDwellRadius, out var usedPosition);
                if (usedIndex >= 0)
                    SetMissionEvidence(ref slot, now, usedPosition, usedIndex, active);
            }

            if (now - slot.pingTime < B.intentMissionEvidenceSeconds && slot.pingKind != GnomePing.KindCamper)
            {
                var pingIndex = NearestNeeded(slot.pingPoint, active, needed, B.intentPingRadius, out var pingPoint);
                if (pingIndex >= 0)
                    SetMissionEvidence(ref slot, now, pingPoint, pingIndex, active, slot.pingTime);
            }

            if (slot.dwellPoint >= 0 && now - slot.dwellSince >= B.intentDwellSeconds)
                SetMissionEvidence(ref slot, now, nearPoint, slot.dwellPoint, active);

            // Clowning: a taunt or a dance (replicated state of PlayerMovement).
            if (slot.movement != null && slot.movement.IsDancing)
                slot.clowningUntil = now + 1f;

            var frozen = IsFrozen(human);
            if (frozen)
                candidate = HumanIntent.Free;
            else if (now < slot.missionUntil && active >= 0 && slot.missionTravesura == active)
            {
                // Evidence of a mission wins over the camper being close: the human keeps at it (the director baits the camper).
                candidate = HumanIntent.Mission;
                strong = true;
            }
            else if (team != null && team.CamperKnown && (team.LastKnownPosition - position).sqrMagnitude <= B.intentCamperDistance * B.intentCamperDistance)
                candidate = HumanIntent.Fleeing;
            else if (now < slot.clowningUntil)
                candidate = HumanIntent.Clowning;

            // Idle: stood still for a long time with nothing else going on.
            if ((position - slot.idleAnchor).sqrMagnitude > B.intentIdleMove * B.intentIdleMove)
            {
                slot.idleAnchor = position;
                slot.idleSince = now;
            }
            else if (candidate == HumanIntent.Free && !frozen && now - slot.idleSince >= B.intentIdleSeconds)
                candidate = HumanIntent.Idle;

            Apply(ref slot, candidate, strong, now);
        }

        private static void SetMissionEvidence(ref Slot slot, float now, Vector3 point, int index, int travesura, float since = -1f)
        {
            var start = since >= 0f ? since : now;
            slot.missionUntil = Mathf.Max(slot.missionUntil, start + B.intentMissionEvidenceSeconds);
            slot.missionPoint = point;
            slot.missionIndex = index;
            slot.missionTravesura = travesura;
        }

        // Hysteresis: a different candidate must hold enter seconds (from Free) or exit seconds (from any other state). Missions backed
        // by a ping, a used point or a long stay enter at once; the evidence is the wait.
        private static void Apply(ref Slot slot, HumanIntent candidate, bool strong, float now)
        {
            if (candidate == slot.state)
            {
                slot.candidate = candidate;
                slot.candidateSince = now;
                if (candidate == HumanIntent.Mission)
                {
                    slot.point = slot.missionPoint;
                    slot.pointIndex = slot.missionIndex;
                    slot.travesura = slot.missionTravesura;
                }

                return;
            }

            if (slot.candidate != candidate)
            {
                slot.candidate = candidate;
                slot.candidateSince = now;
            }

            var needed = strong && slot.state == HumanIntent.Free ? 0f : slot.state == HumanIntent.Free ? B.intentEnterSeconds : B.intentExitSeconds;
            if (candidate != HumanIntent.Free && slot.state != HumanIntent.Free && strong)
                needed = 0f;
            if (now - slot.candidateSince < needed)
                return;

            var previous = slot.state;
            slot.state = candidate;
            slot.stateSince = now;
            if (candidate == HumanIntent.Mission)
            {
                slot.point = slot.missionPoint;
                slot.pointIndex = slot.missionIndex;
                slot.travesura = slot.missionTravesura;
            }

            if (Telemetry.Enabled)
                Telemetry.Begin("bot_intent", slot.human).Str("from", previous.ToString()).Str("to", candidate.ToString()).Send();
        }

        private Reading ToReading(in Slot slot) => new Reading
        {
            raw = slot.raw,
            human = slot.human,
            state = slot.state,
            point = slot.point,
            pointIndex = slot.pointIndex,
            travesura = slot.travesura,
            confidence = Mathf.Clamp01((Time.time - slot.stateSince) / Mathf.Max(0.01f, B.intentExitSeconds)),
            lastGesture = slot.lastGesture,
            lastGestureTime = slot.lastGestureTime,
        };

        // ---- Gestures ----

        private void OnGesture(PlayerMovement movement, PlayerMovement.CoopGesture gesture)
        {
            if (movement == null || !movement.TryGetComponent<PlayerCharacter>(out var character))
                return;

            var raw = character.Participant.Raw;
            for (var i = 0; i < _slotCount; i++)
            {
                if (_slots[i].raw != raw || raw == 0)
                    continue;

                _slots[i].lastGesture = gesture;
                _slots[i].lastGestureTime = Time.time;
                if (gesture == PlayerMovement.CoopGesture.Taunt)
                    _slots[i].clowningUntil = Time.time + B.intentClowningEvidenceSeconds;
                return;
            }
        }

        // Per sender: a ping of one human never hides the ping of another.
        private void OnPing(PlayerCharacter sender, Vector3 point, byte kind)
        {
            if (sender == null || !sender.TryGetComponent<PlayerCharacter>(out var character))
                return;

            var raw = character.Participant.Raw;
            for (var i = 0; i < _slotCount; i++)
            {
                if (_slots[i].raw != raw || raw == 0)
                    continue;

                _slots[i].pingTime = Time.time;
                _slots[i].pingPoint = point;
                _slots[i].pingKind = kind;
                return;
            }
        }

        private void Unsubscribe()
        {
            if (!_subscribed)
                return;

            PlayerMovement.GestureSeen -= OnGesture;
            GnomePing.Received -= OnPing;
            _subscribed = false;
        }

        // ---- Points ----

        private void RefreshPoints()
        {
            var layout = TravesuraLayout.Current;
            if (layout == null)
            {
                _points = Array.Empty<TravesuraPoint>();
                _pointsOwner = null;
                return;
            }

            if (_pointsOwner != layout)
            {
                _points = layout.GetComponentsInChildren<TravesuraPoint>(true);
                _pointsOwner = layout;
            }
        }

        // Bit i = point i of the active prank still needed.
        private int NeededMask(MatchManager match)
        {
            if (match == null || !match.TravesurasRunning)
                return 0;

            var active = match.ActiveTravesura;
            var mask = 0;
            for (var i = 0; i < _points.Length; i++)
            {
                var point = _points[i];
                if (point != null && point.Travesura == active && point.Point < MaxPoints && match.IsPointNeeded(active, point.Point))
                    mask |= 1 << point.Point;
            }

            return mask;
        }

        private int NearestNeeded(Vector3 from, int active, int mask, float radius, out Vector3 position)
        {
            position = default;
            if (active < 0 || mask == 0)
                return -1;

            return Nearest(from, active, mask, radius, out position);
        }

        private int NearestUsed(Vector3 from, int active, int mask, float radius, out Vector3 position) => Nearest(from, active, mask, radius, out position);

        private int Nearest(Vector3 from, int active, int mask, float radius, out Vector3 position)
        {
            position = default;
            var best = -1;
            var bestSqr = radius * radius;
            for (var i = 0; i < _points.Length; i++)
            {
                var point = _points[i];
                if (point == null || point.Travesura != active || point.Point >= MaxPoints || (mask & (1 << point.Point)) == 0)
                    continue;

                var sqr = (point.Position - from).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = point.Point;
                    position = point.Position;
                }
            }

            return best;
        }

        // ---- Social confirmation ----

        /// <summary>
        /// Tina asks <paramref name="human"/> "¿Vamos?" with a ping at <paramref name="place"/>. Yes: the human gets within
        /// <c>askYesDistance</c> of the place (or that much closer) or pings there before <c>askWaitSeconds</c>. No: it is ignored; the
        /// bots do not ask again for <c>askNoCooldown</c>. False (nothing said) when another ask is pending, the cooldown runs, the
        /// human already is on a mission or Tina is not there to ask.
        /// </summary>
        public bool AskTeam(PlayerCharacter human, Vector3 place, GnomeBotBrain[] brains)
        {
            var now = Time.time;
            if (_runner == null || !IsHumanGnome(human, _runner) || _askRaw != 0 || now < _nextAsk || StateOf(human) == HumanIntent.Mission)
                return false;

            var tina = FindAsker(brains);
            if (tina == null || tina.Character == null)
                return false;

            tina.Say(BotBark.Vamos, human.Participant.Raw);
            if (tina.Character.TryGetComponent<GnomePing>(out var ping))
                ping.PingAt(place, GnomePing.KindPlace);

            _askRaw = human.Participant.Raw;
            _askPlace = place;
            _askStart = now;
            _askStartDistance = Flat(human.transform.position - place);
            _askUntil = now + B.askWaitSeconds;
            LastAsk = AskResult.Pending;
            _nextAsk = now + B.askYesCooldown;
            if (Telemetry.Enabled)
                Telemetry.Begin("bot_intent", human).Str("from", "ask").Str("to", "pending").Send();
            return true;
        }

        /// <summary>True while the cooldown after the last ask (or a no) still runs.</summary>
        public bool AskOnCooldown => Time.time < _nextAsk;

        private static GnomeBotBrain FindAsker(GnomeBotBrain[] brains)
        {
            if (brains == null)
                return null;

            // Seat 2 is Tina (the strategist); any other live bot can ask if she is not there.
            GnomeBotBrain any = null;
            for (var i = 1; i < brains.Length; i++)
            {
                var brain = brains[i];
                if (brain == null || brain.Character == null || !brain.Character.IsBotSimulated)
                    continue;

                if (i == 2)
                    return brain;

                any ??= brain;
            }

            return any;
        }

        private void UpdateAsk(float now)
        {
            if (_askRaw == 0)
                return;

            PlayerCharacter human = null;
            for (var i = 0; i < _slotCount; i++)
            {
                if (_slots[i].raw == _askRaw)
                    human = _slots[i].human;
            }

            if (human == null)
            {
                _askRaw = 0;
                LastAsk = AskResult.None;
                return;
            }

            var distance = Flat(human.transform.position - _askPlace);
            var pinged = GnomePing.LastPingSender == human && GnomePing.LastPingTime >= _askStart &&
                         Flat(GnomePing.LastPingPoint - _askPlace) <= B.intentPingRadius;
            if (distance <= B.askYesDistance || _askStartDistance - distance >= B.askYesDistance || pinged)
            {
                Answer(human, AskResult.Yes, now);
                _nextAsk = now + B.askYesCooldown;
                _ignored = 0;
            }
            else if (now >= _askUntil)
            {
                Answer(human, AskResult.No, now);
                _nextAsk = now + B.askNoCooldown;
                _ignored++;
                NoCount++;
            }
        }

        private void Answer(PlayerCharacter human, AskResult result, float now)
        {
            _askRaw = 0;
            LastAsk = result;
            LastAskTime = now;
            if (Telemetry.Enabled)
                Telemetry.Begin("bot_intent", human).Str("from", "ask").Str("to", result.ToString()).Send();
        }

        // ---- Helpers ----

        private static float Flat(Vector3 delta) => Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);

        private static bool IsHumanGnome(PlayerCharacter character, NetworkRunner runner) =>
            character != null && character.Runner == runner && !character.IsBot && character.Role == PlayerRole.Gnome &&
            character.Object != null && character.Object.IsValid;

        private static bool IsFrozen(PlayerCharacter character) =>
            (character.TryGetComponent<Petrifiable>(out var stone) && stone.IsStone) ||
            (character.TryGetComponent<GnomeCapture>(out var capture) && capture.IsCaptured);
    }
}
