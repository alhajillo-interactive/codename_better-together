using BetterTogether.Bot.Logic;
using BetterTogether.Interaction;
using BetterTogether.Localization;
using BetterTogether.Player;
using BetterTogether.Repair;
using Fusion;
using UnityEngine;
using UnityEngine.Serialization;

namespace BetterTogether.Bot
{
    /// <summary>What the camper says about his routine (the bark over his head, Docs/propuesta-flujo-campista.md §3).</summary>
    public enum CampistaLinea : byte
    {
        Ninguna,
        Motor,
        Aceite,
        Herramientas,
        Buscando,
        Encontradas,
        Uf,
        Reparar,
        AlCarro,
        Arrancar,
        QuienLanzo,
        MiMiel,
        ComoMiel,
        AMiSilla,
        Sentado,
        SinMiel,
        CasiMiel,
        Ladrones,
        CasiMotor,
        MotorListo,
    }

    /// <summary>
    /// The pace of the camper's repair (Docs/propuesta-flujo-campista.md §3): he never goes straight and fast. Before each new step he
    /// stops, faces where he goes and says it (anticipation); with the engine in his arms he stops every few metres to catch his
    /// breath; and he does not know where the tool box is: he searches the hiding places of <see cref="Repair.CarRepair"/> in his own
    /// order, looking around at each, until he sees it. These pauses are the gnomes' windows.
    /// Master only for the simulation (local state, rebuilt from scratch by a new master: he re-anticipates and searches again).
    /// Replicated: only the line he says and a sequence (<see cref="NetLine"/>), shown as the bark by every peer, late joiners
    /// included. A gnome leaving changes nothing.
    /// </summary>
    public partial class CampistaBot
    {
        [Header("Routine pace")]
        [Tooltip("Seconds he stops before each new step of the repair, facing where he goes and saying it (the gnomes read it).")]
        [SerializeField, Min(0f)] private float _anticipateSeconds = 1.2f;
        [Tooltip("Metres he walks with the engine in his arms before he stops to catch his breath.")]
        [SerializeField, Min(0.5f)] private float _restEvery = 5f;
        [Tooltip("Seconds of each breather with the engine.")]
        [SerializeField, Min(0f)] private float _restSeconds = 1.2f;
        [Tooltip("Walking speed while he looks for the tool box (m/s).")]
        [SerializeField, Min(0.1f)] private float _searchSpeed = 1.6f;
        [Tooltip("Seconds he searches each hiding place, looking around.")]
        [SerializeField, Min(0f)] private float _searchSeconds = 2.5f;
        [Tooltip("Metres at which he notices the tool box (walking past it or searching its hiding place).")]
        [SerializeField, Min(0.5f)] private float _toolsNoticeRadius = 3f;
        [Tooltip("Seconds he may take to reach a hiding place before he gives up on it and tries the next one.")]
        [SerializeField, Min(1f)] private float _searchLegTimeout = 20f;
        [Tooltip("Degrees he turns to each side while he looks around a hiding place.")]
        [SerializeField, Range(0f, 120f)] private float _lookAroundDegrees = 60f;
        [Tooltip("Metres from a spot's ground point at which he counts as arrived and starts the hold.")]
        [SerializeField, Min(0.2f)] private float _standArrive = 0.7f;
        [Tooltip("Share of the distance his speed should cover that counts as progress (below it, for a while, he is stuck and steps aside).")]
        [SerializeField, Range(0.1f, 0.9f)] private float _stuckProgress = 0.35f;
        [Tooltip("Seconds without getting closer to a spot's ground point after which he uses the spot from where he is (if it is in reach).")]
        [SerializeField, Min(0.2f)] private float _approachPatience = 1.2f;

        [Networked] private CampistaLinea NetLine { get; set; }
        [Networked] private byte NetLineSeq { get; set; }

        // Master only.
        private CampistaLinea _task;
        private float _anticipateUntil;
        private float _restUntil;
        private float _heavyWalked;
        private bool _restSaid;
        private bool _toolsKnown;
        private bool _searchShuffled;
        private int _searchIndex;
        private float _searchUntil = -1f;
        private float _searchLegStart = -1f;
        private Quaternion _searchFacing;
        private readonly int[] _searchOrder = new int[8];
        // Every peer: the line shown last.
        private byte _shownLineSeq;

        private bool Resting => Time.time < _restUntil;

        // Master only: how close he got to the ground point he walks to, and since when he has not got closer.
        private Vector3 _approachTarget;
        private float _approachBest;
        private float _approachSince;

        /// <summary>Authority: true while he still gets closer to <paramref name="target"/> (false after a while without progress).</summary>
        private bool Approaching(Vector3 target)
        {
            var offset = target - transform.position;
            offset.y = 0f;
            var distance = offset.magnitude;
            if ((target - _approachTarget).sqrMagnitude > 0.25f || distance < _approachBest - 0.1f)
            {
                _approachTarget = target;
                _approachBest = distance;
                _approachSince = Time.time;
                return true;
            }

            return Time.time - _approachSince < _approachPatience;
        }

        // Authority: a new routine (a match reset).
        private void ResetRoutine()
        {
            _task = CampistaLinea.Ninguna;
            _anticipateUntil = 0f;
            _restUntil = 0f;
            _heavyWalked = 0f;
            _restSaid = false;
            ResetSearch();
            ResetHoney();
            ResetEngineWork();
        }

        private void ResetSearch()
        {
            _toolsKnown = false;
            _searchShuffled = false;
            _searchIndex = 0;
            _searchUntil = -1f;
            _searchLegStart = -1f;
        }

        // Authority: the bark line, replicated (every peer shows it from the sequence).
        private void Say(CampistaLinea line)
        {
            NetLine = line;
            NetLineSeq++;
        }

        /// <summary>Authority: true while he stops before a new step of the repair, facing <paramref name="target"/> and saying it.</summary>
        private bool Anticipate(CampistaLinea task, Vector3 target)
        {
            if (task != _task)
            {
                _task = task;
                _anticipateUntil = Time.time + _anticipateSeconds;
                CancelPerform();
                Say(task);
            }

            if (Time.time >= _anticipateUntil)
                return false;

            Stop();
            Face(target);
            return true;
        }

        /// <summary>
        /// Authority, from <see cref="Move"/>: counts the metres walked with the engine and starts a breather every <see cref="_restEvery"/>.
        /// True while he rests (he does not walk).
        /// </summary>
        private bool TickRest(float walkedThisTick)
        {
            if (Resting)
                return true;

            if (_restSaid)
            {
                // The breather is over: back to what he was doing.
                _restSaid = false;
                Say(_task);
            }

            if (!IsHeavy(_held))
            {
                _heavyWalked = 0f;
                return false;
            }

            _heavyWalked += walkedThisTick;
            if (_heavyWalked < _restEvery)
                return false;

            _heavyWalked = 0f;
            _restUntil = Time.time + _restSeconds;
            _restSaid = true;
            Say(CampistaLinea.Uf);
            return true;
        }

        /// <summary>
        /// Authority, in the repair step: true once he knows where the tool box is. Until then he walks from hiding place to hiding
        /// place in a shuffled order and looks around each one; he notices the box when he comes near it. Having searched them all he
        /// remembers where he left it (no dead end).
        /// </summary>
        private bool FindTools()
        {
            var tools = _repair.ToolsItem;
            if (_toolsKnown || tools == null || tools.IsHeld)
                return true;

            if (Near(tools.transform.position, _toolsNoticeRadius))
                return Found();

            var count = _repair.ToolSpotCount;
            if (!_searchShuffled)
                Shuffle(count);

            if (_searchIndex >= count)
                return Found();

            var spot = _repair.ToolSpot(_searchOrder[_searchIndex]);
            if (_searchUntil < 0f)
            {
                if (_searchLegStart < 0f)
                {
                    _searchLegStart = Time.time;
                    Say(CampistaLinea.Herramientas);
                }

                GoTo(spot, _searchSpeed);
                var timedOut = Time.time - _searchLegStart > _searchLegTimeout;
                if (!Near(spot, 1.2f) && !timedOut)
                    return false;

                _searchUntil = Time.time + _searchSeconds;
                _searchFacing = transform.rotation;
                Say(CampistaLinea.Buscando);
            }

            Stop();
            if (Time.time < _searchUntil)
            {
                // Looks to one side, then the other: the gnomes see him search.
                var phase = Mathf.Sin((_searchUntil - Time.time) / Mathf.Max(0.1f, _searchSeconds) * Mathf.PI * 2f);
                var look = _searchFacing * Quaternion.Euler(0f, phase * _lookAroundDegrees, 0f);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, _turnSpeed * Runner.DeltaTime);
                return false;
            }

            _searchUntil = -1f;
            _searchLegStart = -1f;
            _searchIndex++;
            return false;
        }

        private bool Found()
        {
            if (!_toolsKnown)
            {
                _toolsKnown = true;
                Say(CampistaLinea.Encontradas);
            }

            return true;
        }

        // A new random order of the hiding places (no allocation: a fixed buffer).
        private void Shuffle(int count)
        {
            _searchShuffled = true;
            for (var i = 0; i < count; i++)
                _searchOrder[i] = i;
            for (var i = count - 1; i > 0; i--)
            {
                var j = Random.Range(0, i + 1);
                (_searchOrder[i], _searchOrder[j]) = (_searchOrder[j], _searchOrder[i]);
            }
        }

        // ---- The honey break (CarRepair.HoneyStage): he takes his honey out, sits by it, and the gnomes must lure him away ----

        [Header("Honey break")]
        [Tooltip("At the start of the repair step he takes his honey out of the caravan, sets it on the side table by his chair and sits to watch it. The gnomes must lure him away to steal it.")]
        [SerializeField, FormerlySerializedAs("_honeyBreakfast")] private bool _honeyBreak = true;
        [Tooltip("Longest he sits watching his honey (counted only while he sits). He waits there until the gnomes lure him away and " +
                 "steal it; if they have not by then, he eats it, the gnomes lose the honey prank and he goes on with the repair.")]
        [SerializeField, Min(5f)] private float _honeyWatchSeconds = 210f;
        [Tooltip("Seconds he eats his honey, standing by the table (the gnomes' last chance).")]
        [SerializeField, Min(0f)] private float _eatHoneySeconds = 3f;
        [Tooltip("Seconds of watching left when he says he is about to eat it (the gnomes' warning).")]
        [SerializeField, Min(0f)] private float _honeyWarnSeconds = 30f;
        [Tooltip("Metres around his honey (on the table, or in a thief's hands) where a gnome he sees counts as at work: he chases.")]
        [SerializeField, Min(0.5f)] private float _honeyGuardRadius = 2.5f;

        // Master only: since when he tries to reach the caravan or his chair (he gives up on a route that never arrives), when the
        // honey break last ran (a gap means he was taken away: the leg starts again), how long he has watched his honey this match,
        // whether his chair is out of reach, and whether he already said that his honey is gone.
        private float _honeyLegSince = -1f;
        private float _honeyLastTick = -1f;
        private HoneyStage _honeyLegStage;
        private float _honeyLastSeat = -1f;
        private bool _honeyNoChair;
        private float _honeyLastNear = -1f;   // Last tick he was by his table while the honey was on it (SimNow).
        private float _honeyLastCarry = -1f;  // Last tick the carried honey was in his hands or at his feet (SimNow).
        private HoneyStage _honeyLastStage;
        // Master only, written each tick by the honey break: he sits this tick (published as NetSeated).
        private bool _seatedNow;

        [Networked] private NetworkBool NetSeated { get; set; }
        // Networked so a new master (host migration) keeps the count: seconds he has watched his honey this match, and whether he
        // already said that it is gone. The watch is a base (seconds folded in when he stood up) plus the run since the tick he sat
        // (0: not sitting), so the master writes it on a sit and a stand, not every tick.
        [Networked] private float HoneySatBase { get; set; }
        [Networked] private int HoneySatSinceTick { get; set; }
        [Networked] private NetworkBool HoneyGoneSaid { get; set; }
        // Whether his honey break is guarding the honey on his table (he will come back to it after a chase); false while he carries
        // the oil first, after he gave up an unreachable chair, and outside the table stage. Networked: the HUD reads it.
        [Networked] private NetworkBool HoneyGuard { get; set; }

        /// <summary>Presentation: his honey on the table is his to guard right now (lured away or not). False before Spawned.</summary>
        public bool HoneyGuarding => _isSpawned && HoneyGuard;

        /// <summary>Presentation: he sits on his chair watching his honey (with no chair: he stands guard by it). False before Spawned.</summary>
        public bool Seated => _isSpawned && NetSeated;

        /// <summary>Presentation: he has sat by his honey since he put it on the table (so a stand-up is the gnomes' chance).</summary>
        public bool HoneyWatchStarted => _isSpawned && HoneySat > 0f;

        // Seconds he has watched his honey this match, live while he sits: the base plus the finished ticks since he sat (the tick
        // being simulated is not counted yet, here and in the fold alike, so a stand-up never takes time back).
        private float HoneySat => HoneySatSinceTick == 0 ? HoneySatBase
            : HoneySatBase + Mathf.Max(0, Runner.Tick.Raw - HoneySatSinceTick) * Runner.DeltaTime;

        // Authority: folds the run so far into the base. On a tick he does not sit it also stops the clock; while he sits it runs on
        // from this tick (a fold about once a second, so a host change loses at most that much and never counts the handover gap).
        private void FoldHoneyWatchClock(bool keepRunning)
        {
            if (HoneySatSinceTick == 0)
                return;
            HoneySatBase = HoneySat;
            HoneySatSinceTick = keepRunning ? Mathf.Max(1, Runner.Tick.Raw) : 0;
        }

        private void StopHoneyWatchClock() => FoldHoneyWatchClock(false);

        /// <summary>Presentation: seconds of watching left before he eats his honey (it only runs while he sits). Every peer reads the
        /// replicated clock with its own tick, so it is a close estimate on proxies, good for a countdown.</summary>
        public float HoneyWaitLeft => _isSpawned ? Mathf.Max(0f, _honeyWatchSeconds - HoneySat) : _honeyWatchSeconds;

        /// <summary>Presentation: the honey clock runs (he sits by it). False while a lure has him up.</summary>
        public bool HoneyClockRunning => _isSpawned && HoneySatSinceTick != 0;

        /// <summary>Presentation: his watch is over and he is about to eat it (the gnomes' last chance).</summary>
        public bool HoneyAboutToEat => _isSpawned && HoneyWait.TimeUp(HoneySat, _honeyWatchSeconds);

        /// <summary>Presentation: where he is seen: on his chair while he sits (the capsule stands beside it), else his body.</summary>
        public Vector3 PresentedPosition
        {
            get
            {
                var seat = Seated && _repair != null ? _repair.Seat : null;
                return seat != null ? new Vector3(seat.position.x, transform.position.y, seat.position.z) : transform.position;
            }
        }

        /// <summary>Presentation: he sits on a real chair (seated, and the scene has one), so his body is drawn on it, not at his capsule.</summary>
        public bool SitsOnChair => Seated && _repair != null && _repair.Seat != null;

        /// <summary>How close to his honey he counts as guarding it (m): a gnome bot grabs it only once he is past this.</summary>
        public float HoneyGuardRadius => _honeyGuardRadius;

        /// <summary>Whether this bot plays the honey break (CarRepair puts the honey on the table by itself otherwise).</summary>
        public bool PlaysHoneyBreak => _honeyBreak;

        /// <summary>
        /// Whether a point (a thrown item's centre) touches his body while he sits: the model is drawn on the chair, beside the capsule
        /// that stands next to it, and the gnomes aim at what they see.
        /// </summary>
        public bool SeatedBodyTouches(Vector3 point, float reach)
        {
            var seat = Seated && _repair != null ? _repair.Seat : null;
            if (seat == null)
                return false;
            var hips = seat.position;
            var along = Mathf.Clamp(point.y - hips.y, -0.1f, SeatedChest);
            var closest = new Vector3(hips.x, hips.y + along, hips.z);
            // Half the flying item's reach: the jar on his side table is a hand away, and a throw at the jar must not count as at him.
            var limit = SeatedRadius + reach * 0.5f;
            return (point - closest).sqrMagnitude <= limit * limit;
        }

        private const float SeatedChest = 0.75f;  // From the hips to the top of his head, sitting.
        private const float SeatedRadius = 0.35f;

        private void ResetHoney()
        {
            _honeyLegSince = -1f;
            _honeyLastTick = -1f;
            _honeyLastNear = -1f;
            _honeyLastCarry = -1f;
            _honeyShoutUntil = -1f;
            if (_isSpawned && HasStateAuthority)
            {
                HoneySatBase = 0f;
                HoneySatSinceTick = 0;
                HoneyGoneSaid = false;
                HoneyGuard = false;
            }
            _honeyLastSeat = -1f;
            _honeyNoChair = false;
            _honeyLastStage = HoneyStage.InCamper;
            _seatedNow = false;
        }

        /// <summary>
        /// Authority, at the start of the repair step (before the oil): true while the honey break holds him. In order: he walks to the
        /// caravan and takes his honey out; carries it to his chair and sets it on the side table; sits and watches it. Anything that
        /// takes him away (a throw, a gnome in his face) is the brain's: when he comes back here he sits again if the honey is still
        /// there, and goes on with the oil if it is not. After <see cref="_honeyWatchSeconds"/> seated he eats it.
        /// </summary>
        private bool HoneyBreak()
        {
            if (!_repair.HoneyRoutine)
                return false;
            if (!_honeyBreak)
            {
                HoneyGuard = false; // No break: CarRepair puts the honey on his table by itself, for the gnomes.
                return false;
            }

            var honey = _repair.GetIngredient(TrapKind.Honey);
            var stage = HoneyStageNow();
            switch (stage)
            {
                case HoneyStage.InCamper:
                    SetWorkBranch(WorkHoney + (int)stage);
                    return TakeHoneyOut();
                case HoneyStage.Carried:
                    SetWorkBranch(WorkHoney + (int)stage);
                    return CarryHoneyToTable(honey);
                case HoneyStage.OnTable:
                    // Back on his table while he carries the oil or the tools: he puts those on the bench first.
                    if (_honeyNoChair || _held != null && _held != honey && IsRepairItem(_held))
                    {
                        HoneyGuard = false;
                        return false;
                    }
                    HoneyGuard = true;
                    SetWorkBranch(WorkHoney + (int)stage);
                    return WatchHoney(honey);
                case HoneyStage.Taken:
                    // Right after "¡Ladrones!" he stays turned toward where it went while the line shows, or the oil line that comes next
                    // would replace it at once (a chase, when he sees the thief, still wins: it is not part of the routine).
                    if (SimNow < _honeyShoutUntil)
                    {
                        Stop();
                        Face(_investigatePoint);
                        return true;
                    }
                    if (HoneyGoneSaid)
                        return false;
                    SetWorkBranch(WorkHoney + (int)stage);
                    return NoticeHoneyGone();
                default: // Eaten
                    return false;
            }
        }

        // Authority: he is not guarding his honey right now (on another step, or carrying a repair item first).
        private void StopGuardingHoney()
        {
            if (HoneyGuard)
                HoneyGuard = false;
        }

        // The stage, noticing changes since the last look: back on his table he guards it again; gone from under his nose (he was by
        // it a moment ago) he hears it and turns to look where it went (the thief he then sees by his honey is chased).
        private HoneyStage HoneyStageNow()
        {
            var stage = _repair.HoneyState;
            if (stage == _honeyLastStage)
                return stage;

            HoneyGuard = false;

            if (stage == HoneyStage.OnTable)
            {
                _honeyNoChair = false;
                HoneyGoneSaid = false;
            }
            else if (stage == HoneyStage.Taken && TheftUnderHisNose())
            {
                var honey = _repair.GetIngredient(TrapKind.Honey);
                Say(CampistaLinea.Ladrones);
                HoneyGoneSaid = true;
                _honeyShoutUntil = SimNow + LineHoldSeconds;
                _hasInvestigatePoint = false;
                CancelThrowPatrol();
                SetInvestigatePoint(honey.transform.position);
                _alertUntil = Time.time + HoneyTheftAlertSeconds;
            }

            _honeyLastStage = stage;
            return stage;
        }

        private const float HoneyTheftAlertSeconds = 4f;
        // Master only (SimNow): until when he holds still after shouting "¡Ladrones!".
        private float _honeyShoutUntil = -1f;

        // A theft he notices at once: the jar is in a gnome's hands (not already poured and hidden) and he was right there a moment ago,
        // carrying it on a leg of his break, or by his table (seated, eating, or in a tantrum by it). Later he only finds it gone.
        private bool TheftUnderHisNose()
        {
            var honey = _repair.GetIngredient(TrapKind.Honey);
            if (honey == null || honey.IsPinned)
                return false;
            return _honeyLastStage == HoneyStage.Carried && _honeyLastCarry >= 0f && SimNow - _honeyLastCarry < SameRunGap
                   || _honeyLastStage == HoneyStage.OnTable && _honeyLastNear >= 0f && SimNow - _honeyLastNear < SameRunGap;
        }

        // Authority, every tick he works (a tantrum too): the stage is watched even while the brain is busy elsewhere, so a theft right
        // in front of him is heard when it happens.
        private void WatchHoneyStage()
        {
            if (_repair == null || !_repair.IsReady || !_repair.HoneyRoutine || !_honeyBreak)
                return;

            var near = _honeyGuardRadius + 1f;
            var stage = _repair.HoneyState;
            if (stage == HoneyStage.OnTable)
            {
                var offset = PresentedPosition - _repair.HoneyTablePoint;
                offset.y = 0f;
                if (offset.sqrMagnitude <= near * near)
                    _honeyLastNear = SimNow;
            }
            else if (stage == HoneyStage.Carried)
            {
                // In his hands, or dropped at his feet (a throw made him let go): a grab right then is under his nose.
                var offset = _repair.GetIngredient(TrapKind.Honey).transform.position - transform.position;
                offset.y = 0f;
                if (offset.sqrMagnitude <= near * near)
                    _honeyLastCarry = SimNow;
            }

            HoneyStageNow();
        }

        // A new master (Shared mode): his honey break goes on from the networked state, not from what this peer last saw (a peer that
        // was master earlier keeps old values). Seated now: he stays seated, without a second "Sentado".
        private void AdoptHoneyState()
        {
            _honeyLegSince = -1f;
            _honeyLastTick = -1f;
            _honeyLastNear = -1f;
            _honeyLastCarry = -1f;
            _honeyShoutUntil = -1f;
            // The watch clock of the old master stopped when it left: the gap until now is not watching (at most the last second
            // before the handover is lost, see FoldHoneyWatchClock).
            if (_isSpawned && HoneySatSinceTick != 0)
                HoneySatSinceTick = 0;
            _honeyNoChair = false;
            _honeyLastStage = _repair != null && _repair.IsReady ? _repair.HoneyState : HoneyStage.InCamper;
            _honeyLastSeat = Seated ? SimNow : -1f;
            // The holds and the lines from an earlier mastership of this peer: a stale timer would end an eat at once, a stale line skip
            // a walk the line dedupe thinks was done.
            CancelPerform();
            _workBranch = 0;
            _anticipateUntil = 0f;
            _task = NetLine;
        }

        // The honey break's "was this run a tick ago" windows run on the simulation clock: a host frame hitch must not read as an absence.
        private float SimNow => Runner.SimulationTime;
        private const float SameRunGap = 0.5f;

        // Back from wherever the gnomes took him, his honey is gone: he walks back to his chair, looks at the empty table and says it once.
        // Then on to the oil.
        private bool NoticeHoneyGone()
        {
            var stand = _repair.SeatStandPosition;
            var table = _repair.HoneyTablePoint;
            if (_task != CampistaLinea.SinMiel && !Near(stand, _standArrive + 0.6f) && HoneyLegOnTime())
            {
                GoTo(stand, _walkSpeed);
                if (!_movingNow || Approaching(stand))
                    return true;
            }

            if (Anticipate(CampistaLinea.SinMiel, table))
                return true;
            HoneyGoneSaid = true;
            return false;
        }

        /// <summary>Whether a point is by his honey while the honey act is on: on his table, or in a gnome's hands after a theft.</summary>
        private bool NearHoney(Vector3 point)
        {
            if (!_repair.HoneyRoutine || !_repair.HoneyActOn)
                return false;
            var honey = _repair.GetIngredient(TrapKind.Honey);
            var stage = _repair.HoneyState;
            return (stage == HoneyStage.OnTable || stage == HoneyStage.Taken && honey.IsHeldByGnomes)
                   && (honey.transform.position - point).sqrMagnitude <= _honeyGuardRadius * _honeyGuardRadius;
        }

        // True while a leg of the honey break (to the caravan, to the chair) still has time; past it the route never arrives.
        // Step timeouts he gets to walk back to his chair once he has sat by his honey (a lure can take him far).
        private const float ReturnLegTimeouts = 6f;

        private bool HoneyLegOnTime(float timeouts = 2f)
        {
            var stage = _repair.HoneyState;
            if (_honeyLegSince < 0f || stage != _honeyLegStage || SimNow - _honeyLastTick > SameRunGap)
            {
                _honeyLegStage = stage;
                _honeyLegSince = SimNow;
            }

            _honeyLastTick = SimNow;
            return SimNow - _honeyLegSince <= _stepTimeout * timeouts;
        }

        // Walks to the caravan's door, says it, and takes his honey out (it appears in his hand).
        private bool TakeHoneyOut()
        {
            var door = _repair.Door;
            if (door == null || !HoneyLegOnTime())
            {
                // The caravan is out of reach: his honey is on the table anyway, so the act is not lost.
                Debug.LogWarning(door == null
                    ? "[CampistaBot] The car repair has no caravan door: the honey goes to the table by itself."
                    : "[CampistaBot] No route to the caravan's door: the honey goes to the table by itself.");
                _repair.PutHoneyOnTable();
                return true;
            }

            if (_held != null)
            {
                DropHeld();
                return true;
            }

            if (Anticipate(CampistaLinea.MiMiel, door.Position))
                return true;

            var stand = door.StandPosition;
            if (_performUntil < 0f)
            {
                GoTo(stand, _walkSpeed);
                if (_movingNow && !Near(stand, _standArrive) && Approaching(stand))
                    return true;
            }

            Stop();
            Face(door.Position);
            if (Perform(_useSeconds, CampistaAccion.Agarrar) && _repair.BotTakeHoneyOut(_hand))
                _held = _repair.GetIngredient(TrapKind.Honey);
            return true;
        }

        // Carries the honey to his chair and sets it on the side table. Dropped (a throw startled him), he picks it up again first.
        private bool CarryHoneyToTable(Carryable honey)
        {
            if (_held != honey)
            {
                if (honey.IsHeld)
                    return true; // A gnome has it: the car marks it taken on its next tick (no step to the oil before that).
                if (!HoneyLegOnTime())
                {
                    Debug.LogWarning("[CampistaBot] Could not pick his honey up again: it goes to the table by itself.");
                    _repair.PutHoneyOnTable();
                    return true;
                }

                KeepOnly(honey);
                Take(honey);
                return true;
            }

            var stand = _repair.SeatStandPosition;
            var table = _repair.HoneyTablePoint;
            if (Anticipate(CampistaLinea.AMiSilla, table))
                return true;
            if (_performUntil < 0f && HoneyLegOnTime())
            {
                GoTo(stand, _walkSpeed);
                if (_movingNow && !Near(stand, _standArrive) && Approaching(stand))
                    return true;
            }

            Stop();
            Face(table);
            if (Perform(_useSeconds, CampistaAccion.Dejar))
            {
                if (!Near(stand, _standArrive + 1f))
                    Debug.LogWarning($"[CampistaBot] Could not reach his chair: the honey goes to the table from {transform.position}.");
                if (_repair.BotPutHoneyOnTable(honey))
                    _held = null;
            }
            return true;
        }

        // Sits by his honey and watches it. Long enough without anyone stealing it, he eats it. If his chair cannot be reached he leaves the
        // honey on the table and goes on with the repair: the gnomes can still steal it.
        private const float SeatAgainSeconds = 3f;
        // How close to the stand point he sits down: just past where a walk stops by itself (GoTo, 0.5 m), well inside the gap to
        // the chair (CarRepairBuilder.StandBesideChair), so his capsule ends beside the chair, never on it.
        private const float SeatArrive = 0.55f;

        private bool WatchHoney(Carryable honey)
        {
            if (_honeyNoChair)
                return false;

            // A gnome grabbed it this very tick: the car marks it taken on its own tick. Nothing to watch or eat until then.
            if (!honey.IsPinnedTo(_repair, CarRepair.SlotHoneyTable))
                return true;

            if (_held != null)
            {
                DropHeld();
                return true;
            }

            var stand = _repair.SeatStandPosition;
            var table = _repair.HoneyTablePoint;
            if (HoneyWait.TimeUp(HoneySat, _honeyWatchSeconds))
            {
                // Time to eat: he stands at the table, says it, and eats (the hold is the gnomes' last chance).
                if (Anticipate(CampistaLinea.ComoMiel, table))
                    return true;
                if (_performUntil < 0f && !Near(table, _reach))
                {
                    GoTo(table, _walkSpeed);
                    if (_movingNow && Approaching(table))
                        return true;
                }

                Stop();
                Face(table);
                // Starting the eat again after an interruption: he says it again (the line deduplicates per step).
                if (_performUntil < 0f && NetLine != CampistaLinea.ComoMiel)
                    Say(CampistaLinea.ComoMiel);
                if (Perform(_eatHoneySeconds, CampistaAccion.Agarrar) && !_repair.BotEatHoney(transform.position, _reach + _takeSlack))
                    _honeyNoChair = true; // Out of reach after all: he leaves it there and goes on (the gnomes can still take it).
                return true;
            }

            // At his chair: there, or still sitting from the last tick even if the route stopped him a little short. Only the walk there is
            // timed (a route that never arrives); sitting is not.
            var sitting = _honeyLastSeat >= 0f && SimNow - _honeyLastSeat < SameRunGap;
            if (!Near(stand, SeatArrive) && !(sitting && Near(stand, SeatArrive + 0.6f)))
            {
                if (Anticipate(CampistaLinea.AMiSilla, table))
                    return true;
                // Back from a lure he may start far off, behind obstacles or gnomes in the way: he gets much longer to reach his chair
                // again than the first time, so a slow way back never ends the whole watch (it used to give up after 24 s, and then he
                // went on with the oil for the rest of the match, long before his 5 minutes).
                if (!HoneyLegOnTime(HoneySat > 0f ? ReturnLegTimeouts : 2f))
                {
                    _honeyNoChair = true;
                    Debug.LogWarning("[CampistaBot] No route to his chair: he leaves the honey on the table and goes on.");
                    return false;
                }

                GoTo(stand, _walkSpeed);
                if (_movingNow && Approaching(stand))
                    return true;
                // Stopped short (the chair's legs, the table): close enough counts, too far and he waits for the route.
                if (!Near(stand, _standArrive + 0.6f))
                    return true;
            }

            // Seated: he faces where the chair looks (the table in front of it) and the gnomes have to bring him out of it. With no
            // chair in the scene he stands guard by the table instead (the same for the gnomes: he is watching).
            Stop();
            var seat = _repair.Seat;
            Face(seat != null ? transform.position + seat.forward : table);
            // Sitting down again (first time, or back from a real absence, not a glance): he says it once.
            if (_honeyLastSeat < 0f || SimNow - _honeyLastSeat > SeatAgainSeconds)
                Say(CampistaLinea.Sentado);
            _honeyLastSeat = SimNow;
            _seatedNow = true;
            // The clock starts on this tick (0 means stopped, so never 0); it counts this tick once it is over.
            if (HoneySatSinceTick == 0)
                HoneySatSinceTick = Mathf.Max(1, Runner.Tick.Raw);
            else if ((Runner.Tick.Raw - HoneySatSinceTick) * Runner.DeltaTime >= 1f)
                FoldHoneyWatchClock(true);
            var before = HoneySat;
            // The gnomes' warning: a little longer and he eats it.
            if (HoneyWait.WarnNow(before, Runner.DeltaTime, _honeyWatchSeconds, _honeyWarnSeconds))
                Say(CampistaLinea.CasiMiel);
            return true;
        }

        // Every peer, from Render: a new line is shown when its sequence changes.
        private bool LineChanged()
        {
            if (NetLineSeq == _shownLineSeq)
                return false;

            _shownLineSeq = NetLineSeq;
            _lineShownAt = Time.time;
            return true;
        }

        // Presentation: a new line stays in his bubble a moment whatever he does next (the theft makes him look round at once, the
        // warning comes just as the gnomes close in), then the bubble follows his goal again.
        private float _lineShownAt = -10f;
        private const float LineHoldSeconds = 2.5f;
        private bool LineHeld => NetLine != CampistaLinea.Ninguna && Time.time - _lineShownAt < LineHoldSeconds;

        private static string LineText(CampistaLinea line) => line switch
        {
            CampistaLinea.Motor => Loc.T("campistabot.motor"),
            CampistaLinea.Aceite => Loc.T("campistabot.aceite"),
            CampistaLinea.Herramientas => Loc.T("campistabot.herramientas"),
            CampistaLinea.Buscando => Loc.T("campistabot.buscando"),
            CampistaLinea.Encontradas => Loc.T("campistabot.encontradas"),
            CampistaLinea.Uf => Loc.T("campistabot.uf"),
            CampistaLinea.Reparar => Loc.T("campistabot.reparar"),
            CampistaLinea.AlCarro => Loc.T("campistabot.al_carro"),
            CampistaLinea.Arrancar => Loc.T("campistabot.arrancar"),
            CampistaLinea.QuienLanzo => Loc.T("campistabot.quien_lanzo"),
            CampistaLinea.MiMiel => Loc.T("campistabot.mi_miel"),
            CampistaLinea.ComoMiel => Loc.T("campistabot.como_miel"),
            CampistaLinea.AMiSilla => Loc.T("campistabot.a_mi_silla"),
            CampistaLinea.Sentado => Loc.T("campistabot.sentado"),
            CampistaLinea.SinMiel => Loc.T("campistabot.sin_miel"),
            CampistaLinea.CasiMiel => Loc.T("campistabot.casi_miel"),
            CampistaLinea.Ladrones => Loc.T("campistabot.ladrones"),
            CampistaLinea.CasiMotor => Loc.T("campistabot.casi_motor"),
            CampistaLinea.MotorListo => Loc.T("campistabot.motor_listo"),
            _ => "",
        };
    }
}
