using BetterTogether.Diagnostics;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>What the team is doing as a whole (B5.4). Start is the circle of the first seconds.</summary>
    public enum DirectorMode : byte { Start, Accompany, GoWithFlow, Initiative, Defense }

    /// <summary>The plan inside a mode (section 17 C of the design). Circle is the start; the rest are the strategies for one human and two bots.</summary>
    public enum DirectorStrategy : byte { None, Circle, WithYou, BaitAndHands, Rescue, Regroup, LateInitiative, Propose, Tutorial }

    /// <summary>
    /// Team director (B5.4, section 17 C): the master decides at 1 Hz what the bots do as a team, from the human's intent
    /// (<see cref="BotIntentReader"/>), the camper (<see cref="BotTeamSense"/>) and the state of the match. It replaces the automatic start
    /// of the pranks: the bots no longer go for a prank on their own at 6-12 s but circle around the human first, accompany a human on a
    /// mission (a bot takes the complementary place and another one keeps watch), go with the flow when the human does something else
    /// (Tina proposes a mission with a ping and a question), defend (distract the camper, free a caged human) and, only when the human
    /// ignored two proposals, the match is behind and 90 s went by, take the initiative ("¡Pues vamos nosotros!"). Plain C#, nothing
    /// networked, owned by the <see cref="BotCoordinator"/>. Roles: Tina guides (pings, walks ahead), Ramon distracts, Pipo keeps to
    /// the nearest human (the brain's own escort). A role that needs a bot to walk uses the mischief primitives of the brain (so a threat,
    /// a stone or a job ends it at once). Jobs the director started are interruptible: when the intent or the mode changes they are
    /// cancelled and the next tick plans again. A new master starts with none and plans again in a second; a human who joins late is read
    /// by the intent reader; a leaving human drops the focus. No allocation per tick.
    /// </summary>
    public sealed partial class BotDirector
    {
        private const float DecideSeconds = 1f;
        private const int SeatRamon = 1;
        private const int SeatTina = 2;
        private const int SeatPipo = 3;

        private enum Task : byte { None, Circle, Guide, Watch, Mimic, Show, Follow, Key }

        private struct Slot
        {
            public Task task;
            public Vector3 goal;
            public bool walking;
            public bool arrived;
            public float angle;
            public float nextGesture;
            public float nextFace;
            public float holdUntil;
            public float nextBark;
            public byte action;
            public byte phase;
            public int linkPlusOne; // Follow (tutorial): the height link the bot is stuck at, plus one (0 = none).
        }

        private static BotBalance B => BotBalance.Current;

        private readonly BotCoordinator _c;
        private readonly GnomeBotBrain[] _brains;
        private readonly System.Random _rng;
        private readonly Slot[] _slots;

        private DirectorMode _mode = DirectorMode.GoWithFlow;
        private DirectorStrategy _strategy;
        private string _why = "init";
        private bool _init;
        private float _nextDecide;
        private float _realStart; // Time.time of the start of the match.
        private float _circleEnd;
        private bool _circleCut;
        private bool _firstPinged;
        private PlayerCharacter _focus;
        private int _focusRaw;
        private float _freeSince = -1f;
        private float _lastMissionTime = float.NegativeInfinity;
        private float _lastInitiativeEnd = float.NegativeInfinity;
        private int _baseIgnored;
        private bool _armed;
        private float _armUntil;
        private DirectorMode _jobOrigin = DirectorMode.GoWithFlow;
        private bool _hadJob;
        private bool _joinOk;
        private Vector3 _target;
        private bool _hasTarget;
        private float _farSince = -1f;
        private float _nextRegroup;
        private float _nextOrder;
        private int _baitSeat;
        private int _rescueSeat;
        private float _nextDownPing;
        private float _humanPingTime = float.NegativeInfinity;
        private bool _subscribed;

        public BotDirector(BotCoordinator coordinator, GnomeBotBrain[] brains, int seed)
        {
            _c = coordinator;
            _brains = brains;
            _rng = new System.Random(unchecked(seed * 13 + 5));
            _slots = new Slot[brains.Length];
        }

        /// <summary>Current mode (for the debug overlay).</summary>
        public DirectorMode Mode => _mode;

        /// <summary>Current strategy (for the debug overlay).</summary>
        public DirectorStrategy Strategy => _strategy;

        /// <summary>Why the plan changed last (for the debug overlay).</summary>
        public string Why => _why;

        /// <summary>The human the team follows, or null.</summary>
        public PlayerCharacter Focus => _focus;

        /// <summary>Role of the bot in seat <paramref name="seat"/> right now ("Circulo", "Guia", "Vigia", "Cebo", "Rescate", "Lookout"), or an empty text.</summary>
        public string RoleOf(int seat)
        {
            if (seat == _baitSeat && seat > 0)
                return "Cebo";

            if (seat == _rescueSeat && seat > 0)
                return "Rescate";

            // B6: the bot left below after a throw or a tower of three keeps watch (the coordinator runs it; the director only names it).
            if (seat > 0 && seat == _c.LookoutSeat)
                return "Lookout";

            if (seat < 1 || seat >= _slots.Length)
                return string.Empty;

            switch (_slots[seat].task)
            {
                case Task.Circle: return "Circulo";
                case Task.Guide: return "Guia";
                case Task.Watch: return "Vigia";
                case Task.Mimic: return "Imita";
                case Task.Show: return "Ensena";
                case Task.Follow: return "Sube";
                case Task.Key: return "Llave";
                default: return string.Empty;
            }
        }

        /// <summary>Forgets everything (the match ended, the phase changed or the master left). Gives the owned bots back.</summary>
        public void Reset()
        {
            ReleaseAll("reset");
            _init = false;
            ResetMimic();
            ResetKey();
            _mode = DirectorMode.GoWithFlow;
            _strategy = DirectorStrategy.None;
            _why = "init";
            if (_subscribed)
            {
                GnomePing.Received -= OnPing;
                _subscribed = false;
            }

            _humanPingTime = float.NegativeInfinity;
            _focus = null;
            _focusRaw = 0;
            _armed = false;
            _hadJob = false;
            _baitSeat = 0;
            _rescueSeat = 0;
            _freeSince = -1f;
            _farSince = -1f;
            _lastMissionTime = float.NegativeInfinity;
            _lastInitiativeEnd = float.NegativeInfinity;
            _nextDecide = 0f;
            _nextDownPing = 0f;
        }

        /// <summary>
        /// The coordinator asks before it starts the active prank on its own. Accompany with the human close to a point: yes, with the human
        /// first (a bot takes the complementary place). Initiative: yes, but with two bots. Anything else: no.
        /// </summary>
        public bool AllowsPrankStart(out bool botsOnly)
        {
            botsOnly = false;
            if (_mode == DirectorMode.Accompany && _joinOk)
                return true;

            if (_mode == DirectorMode.Initiative && _armed)
            {
                botsOnly = true;
                return true;
            }

            return false;
        }

        /// <summary>The coordinator started the prank job the director allowed.</summary>
        public void OnPrankStarted(bool botsOnly)
        {
            _jobOrigin = botsOnly ? DirectorMode.Initiative : DirectorMode.Accompany;
            _hadJob = true;
            if (botsOnly)
                _armed = false; // Started: from now on the job itself keeps the mode.

            Report("job_start");
        }

        // ---- Tick ----

        /// <summary>Master only, at 5 Hz (the coordinator's tick): upkeep of the owned bots every call, a new plan once a second.</summary>
        public void Tick()
        {
            var now = _c.Now;
            var match = MatchManager.Instance;
            if (match == null || match.Phase != MatchPhase.Playing || match.BotIntent == null)
            {
                if (_mode != DirectorMode.GoWithFlow || _strategy != DirectorStrategy.None)
                {
                    ReleaseAll("no_match");
                    SetPlan(DirectorMode.GoWithFlow, DirectorStrategy.None, "no_match");
                }

                return;
            }

            if (now >= _nextDecide)
            {
                _nextDecide = now + DecideSeconds;
                // The burrow's door does not depend on the pranks: the car-repair match (rama unificado) has its TravesuraLayout
                // switched off, and gating the whole director on it left the key routine dead (the bots never came to the door).
                if (match.TravesurasRunning)
                    Decide(match, match.BotIntent, now);
                else
                    DecideKeyOnly(match, match.BotIntent, now);
            }

            for (var seat = 1; seat < _slots.Length; seat++)
            {
                // The key's bots are driven together by TickKey (a human may stand on one of them: Upkeep would let it go).
                if (_slots[seat].task != Task.None && _slots[seat].task != Task.Key)
                    Upkeep(seat, now);
            }

            TickKey(now);
            TickMimic(now);
        }

        // ---- Plan (1 Hz) ----

        // A match with no pranks (the car repair): the director only runs the burrow's door (BotDirector.Key); the rest of the plans
        // (circle, accompany, initiative) are about pranks and stay off. Same focus rules as Decide, so the key routine can call the human.
        private void DecideKeyOnly(MatchManager match, BotIntentReader intent, float now)
        {
            var focus = PickFocus(intent, out _);
            if (focus != _focus)
            {
                _focus = focus;
                _focusRaw = focus != null ? focus.Participant.Raw : 0;
                _freeSince = -1f;
                _farSince = -1f;
            }

            if (TryKey(match, focus, now))
                return;

            if (_mode != DirectorMode.GoWithFlow || _strategy != DirectorStrategy.None)
            {
                ReleaseAll("no_travesuras");
                SetPlan(DirectorMode.GoWithFlow, DirectorStrategy.None, "no_travesuras");
            }
        }

        private void Decide(MatchManager match, BotIntentReader intent, float now)
        {
            var elapsed = Mathf.Max(0f, match.MatchDuration - match.TimeRemaining);
            if (!_init)
                Init(elapsed);

            var focus = PickFocus(intent, out var reading);
            if (focus != _focus)
            {
                _focus = focus;
                _focusRaw = focus != null ? focus.Participant.Raw : 0;
                _freeSince = -1f;
                _farSince = -1f;
                _c.CancelPrankJob("focus_changed");
            }

            // 0. The burrow's door (BotDirector.Key): the key goes up the trunk, with or without a human gnome.
            if (TryKey(match, focus, now))
                return;

            if (focus == null)
            {
                CancelOrders(now);
                ReleaseAll("no_human");
                SetPlan(DirectorMode.GoWithFlow, DirectorStrategy.None, "no_human");
                return;
            }

            var state = reading.state;
            var timeNow = Time.time;
            if (state == HumanIntent.Mission)
                _lastMissionTime = timeNow;

            var camperNear = false;
            var camperAt = default(Vector3);
            var team = _c.DirectorTeam;
            if (team != null && team.CamperKnown)
            {
                camperAt = team.LastKnownPosition;
                camperNear = Flat(camperAt - focus.transform.position) <= B.directorCamperNear;
            }

            _hasTarget = _c.TryActivePrankPoint(focus.transform.position, out var point, out _);
            _target = point;
            var job = _c.RunningPrankJob;
            if (job == null && _hadJob)
            {
                _hadJob = false;
                if (_jobOrigin == DirectorMode.Initiative)
                {
                    _lastInitiativeEnd = timeNow;
                    _baseIgnored = intent.NoCount;
                }
            }

            // 1. A frozen human: free it. 2. The human flees from a known camper: distract him.
            if (IsFrozen(focus))
            {
                ReleaseAll("defense");
                SetPlan(DirectorMode.Defense, DirectorStrategy.Rescue, "human_down");
                OrderBait(camperAt, camperNear || (team != null && team.CamperKnown), now);
                OrderRescue(focus.transform.position, now);
                return;
            }

            // A bot of the team is caged or stone: another one goes to free it and pings where it is so the human comes too.
            var downSeat = FirstDownBot();
            if (downSeat > 0)
            {
                ReleaseAll("defense");
                SetPlan(DirectorMode.Defense, DirectorStrategy.Rescue, "bot_down");
                OrderRescue(_brains[downSeat].Character.transform.position, now);
                if (timeNow >= _nextDownPing && PingBy(_rescueSeat > 0 ? _rescueSeat : SeatTina, _brains[downSeat].Character.transform.position, BotBark.Juntos, now, true, downSeat))
                    _nextDownPing = timeNow + B.directorRegroupCooldown;

                return;
            }

            if (state == HumanIntent.Fleeing && camperNear)
            {
                ReleaseAll("defense");
                CancelRescue(now);
                SetPlan(DirectorMode.Defense, DirectorStrategy.BaitAndHands, "camper_on_human");
                OrderBait(camperAt, true, now);
                return;
            }

            // 3. The tutorial of the mushroom house (BotDirector.Tutorial): while the clock waits for the gnomes, the bots show the moves.
            if (TryTutorial(match, focus, now))
                return;

            // 4. The start of the match: the circle, the first ping and the early cut.
            if (elapsed < _circleEnd && !_circleCut)
            {
                if (CircleCut(reading, state))
                {
                    _circleCut = true;
                    SetPlan(DirectorMode.GoWithFlow, DirectorStrategy.None, "circle_cut");
                }
                else
                {
                    CancelOrders(now);
                    SetPlan(DirectorMode.Start, DirectorStrategy.Circle, "start");
                    if (!_firstPinged && elapsed >= B.directorFirstPingAt && _hasTarget)
                    {
                        _firstPinged = true;
                        PingBy(SeatTina, point, BotBark.PorAqui, now);
                    }

                    SetAll(Task.Circle);
                    return;
                }
            }

            // 5. A job the bots started on their own is interruptible by the human's mission.
            if (job != null && _jobOrigin == DirectorMode.Initiative)
            {
                if (state == HumanIntent.Mission)
                {
                    _c.CancelPrankJob("human_joined");
                    _lastInitiativeEnd = timeNow;
                    _baseIgnored = intent.NoCount;
                }
                else
                {
                    CancelOrders(now);
                    SetPlan(DirectorMode.Initiative, DirectorStrategy.LateInitiative, "bots_play");
                    ReleaseAll("initiative");
                    return;
                }
            }

            // 6. A mission (or a yes to Tina's question): accompany the human.
            var askedYes = intent.LastAsk == AskResult.Yes && timeNow - intent.LastAskTime < B.directorAskYesSeconds;
            if (state == HumanIntent.Mission || askedYes)
            {
                _armed = false;
                _freeSince = -1f;
                var near = _hasTarget && Flat(point - focus.transform.position) <= B.directorJoinDistance;
                _joinOk = near && job == null;
                SetPlan(DirectorMode.Accompany, camperNear && job != null ? DirectorStrategy.BaitAndHands : DirectorStrategy.WithYou, state == HumanIntent.Mission ? "mission" : "asked_yes");
                AssignAccompany(job, near, camperNear, camperAt, point, now);
                return;
            }

            // 7. Anything else: go with the flow. The bots escort by themselves; Tina proposes, regroups or takes the initiative.
            _joinOk = false;
            if (job != null && _jobOrigin == DirectorMode.Accompany && !job.HumanAssumed)
                _c.CancelPrankJob("intent_changed");

            CancelOrders(now);
            ReleaseAll("flow");
            if (_armed)
            {
                if (now > _armUntil || job != null)
                {
                    _armed = false;
                    _lastInitiativeEnd = timeNow;
                    _baseIgnored = intent.NoCount;
                }
                else
                {
                    SetPlan(DirectorMode.Initiative, DirectorStrategy.LateInitiative, "armed");
                    return;
                }
            }

            SetPlan(DirectorMode.GoWithFlow, intent.LastAsk == AskResult.Pending ? DirectorStrategy.Propose : DirectorStrategy.None, state == HumanIntent.Clowning ? "clowning" : "free");
            if (state == HumanIntent.Free || state == HumanIntent.Idle)
            {
                if (_freeSince < 0f)
                    _freeSince = timeNow;
            }
            else
            {
                _freeSince = -1f;
            }

            if (job == null && TryInitiative(match, intent, elapsed, timeNow, now))
                return;

            if (TryRegroup(focus, now, timeNow))
                return;

            if (_hasTarget && _freeSince >= 0f && timeNow - _freeSince >= B.directorAskDelay && job == null && !intent.AskOnCooldown && elapsed >= _circleEnd)
            {
                if (intent.AskTeam(focus, point, _brains))
                    SetPlan(DirectorMode.GoWithFlow, DirectorStrategy.Propose, "ask");
            }
        }

        // Any human's ping ends the calm of the start (the early cut); the event is per sender, no polling of the last ping.
        private void Subscribe()
        {
            if (_subscribed)
                return;

            _subscribed = true;
            GnomePing.Received += OnPing;
        }

        private void OnPing(PlayerCharacter sender, Vector3 point, byte kind)
        {
            if (sender != null && !sender.IsBot)
                _humanPingTime = Time.time;
        }

        private void Init(float elapsed)
        {
            _init = true;
            Subscribe();
            _circleCut = false;
            _firstPinged = false;
            _realStart = Time.time - elapsed;
            var min = B.directorCircleMin;
            // A master that takes over in mid-match does not start a circle.
            _circleEnd = elapsed > 5f ? 0f : Mathf.Lerp(min, Mathf.Max(min, B.directorCircleMax), (float)_rng.NextDouble());
            _baseIgnored = 0;
        }

        private bool CircleCut(in BotIntentReader.Reading reading, HumanIntent state)
        {
            if (state != HumanIntent.Free && state != HumanIntent.Idle)
                return true; // Near a point, an emote or a camper: the calm is over.

            if (_humanPingTime >= _realStart)
                return true;

            return reading.lastGestureTime >= _realStart && reading.lastGestureTime > 0f;
        }

        // Late initiative: all three conditions, then the announcement and the prank with two bots.
        private bool TryInitiative(MatchManager match, BotIntentReader intent, float elapsed, float timeNow, float now)
        {
            var layout = TravesuraLayout.Current;
            if (layout == null || layout.Needed <= 0 || !_hasTarget || match.MatchDuration <= 0f)
                return false;

            var progress = (float)match.TravesurasDone / layout.Needed;
            var behind = progress < elapsed / match.MatchDuration - B.directorBehindMargin;
            var ignored = intent.NoCount - _baseIgnored >= B.directorInitiativeIgnored;
            var quiet = Mathf.Min(elapsed, Mathf.Min(timeNow - _lastMissionTime, timeNow - _lastInitiativeEnd)) > B.directorInitiativeSeconds;
            if (!behind || !ignored || !quiet)
                return false;

            // Somebody has to say it, so somebody has to be free; if no bot can, try again at the next tick.
            if (!PingBy(SeatTina, _target, BotBark.Pues, now, false))
                return false;

            _armed = true;
            _armUntil = now + B.directorInitiativeArmSeconds;
            SetPlan(DirectorMode.Initiative, DirectorStrategy.LateInitiative, "behind_ignored_90s");
            return true;
        }

        // Regroup: every bot far from the human for a while; Tina calls them with a ping where the human is.
        private bool TryRegroup(PlayerCharacter focus, float now, float timeNow)
        {
            var near = false;
            var any = false;
            var origin = focus.transform.position;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || brain.Character == null || !brain.Character.IsBotSimulated)
                    continue;

                any = true;
                if (Flat(brain.Character.transform.position - origin) <= B.directorRegroupDistance)
                    near = true;
            }

            if (!any || near)
            {
                _farSince = -1f;
                return false;
            }

            if (_farSince < 0f)
                _farSince = timeNow;

            if (timeNow - _farSince < B.directorRegroupSeconds || timeNow < _nextRegroup)
                return false;

            if (!PingBy(SeatTina, origin, BotBark.Juntos, now))
                return false;

            _nextRegroup = timeNow + B.directorRegroupCooldown;
            _strategy = DirectorStrategy.Regroup;
            Report("regroup");
            return true;
        }

        // Accompany: with the job running the bot left over keeps watch; without it Tina leads the human to the point.
        private void AssignAccompany(CoopJob job, bool humanNearPoint, bool camperNear, Vector3 camperAt, Vector3 point, float now)
        {
            if (job != null)
            {
                var watcher = FreeBotNotInJob(job, SeatTina, SeatRamon, SeatPipo);
                if (camperNear)
                {
                    // Bait and hands: Ramon (or whoever is free) distracts, the others work.
                    var bait = FreeBotNotInJob(job, SeatRamon, SeatPipo, SeatTina);
                    if (bait != 0)
                    {
                        Release(bait, "bait");
                        OrderBait(camperAt, true, now);
                        if (watcher == bait)
                            watcher = 0;
                    }
                }
                else
                {
                    CancelOrders(now);
                }

                for (var seat = 1; seat < _slots.Length; seat++)
                {
                    var want = seat == watcher ? Task.Watch : Task.None;
                    if (_slots[seat].task != want)
                    {
                        if (_slots[seat].task != Task.None)
                            Release(seat, "retask");

                        if (want != Task.None)
                            Own(seat, want, point, now);
                    }
                }

                return;
            }

            CancelOrders(now);
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                var want = seat == SeatTina && _hasTarget && !humanNearPoint ? Task.Guide : Task.None;
                if (_slots[seat].task == want)
                    continue;

                if (_slots[seat].task != Task.None)
                    Release(seat, "retask");

                if (want != Task.None)
                    Own(seat, want, point, now);
            }
        }

        // First of three seats (by preference) whose bot is free and not part of the job; 0 when none.
        private int FreeBotNotInJob(CoopJob job, int a, int b, int c)
        {
            for (var i = 0; i < 3; i++)
            {
                var seat = i == 0 ? a : i == 1 ? b : c;
                var brain = seat < _brains.Length ? _brains[seat] : null;
                if (brain == null || brain.Character == null || !brain.Character.IsBotSimulated || brain.InJob)
                    continue;

                if (job.GetSlot(0) == brain.Character || job.GetSlot(1) == brain.Character)
                    continue;

                if (_slots[seat].task == Task.None && !brain.CanStartMischief(_c.Now))
                    continue;

                if (brain.HasOrder && seat != _baitSeat)
                    continue;

                return seat;
            }

            return 0;
        }

        // ---- Focus ----

        // The human with the most evidence of a mission; with none, the one closest to the bots. A little loyalty to the current one.
        private PlayerCharacter PickFocus(BotIntentReader intent, out BotIntentReader.Reading best)
        {
            best = default;
            PlayerCharacter chosen = null;
            var bestScore = float.NegativeInfinity;
            for (var i = 0; i < intent.Count; i++)
            {
                var reading = intent.GetAt(i);
                if (reading.human == null)
                    continue;

                var score = reading.state == HumanIntent.Mission ? 100f + reading.confidence * 10f : 0f;
                if (reading.human == _focus)
                    score += 5f;

                score -= NearestBotDistance(reading.human.transform.position) * 0.1f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = reading;
                    chosen = reading.human;
                }
            }

            return chosen;
        }

        private float NearestBotDistance(Vector3 position)
        {
            var best = 1000f;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || brain.Character == null)
                    continue;

                best = Mathf.Min(best, Flat(brain.Character.transform.position - position));
            }

            return best;
        }

        // ---- Roles: the mischief primitives of the brain ----

        private void SetAll(Task task)
        {
            var now = _c.Now;
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task == task)
                    continue;

                if (_slots[seat].task != Task.None)
                    Release(seat, "retask");

                Own(seat, task, _target, now);
            }
        }

        private void Own(int seat, Task task, Vector3 point, float now)
        {
            var brain = seat < _brains.Length ? _brains[seat] : null;
            if (brain == null || brain.Character == null || !brain.Character.IsBotSimulated || !brain.CanStartMischief(now))
                return;

            brain.MischiefBegin();
            var slot = new Slot { task = task, angle = seat * 120f + 30f, nextGesture = now + 1.5f + (float)_rng.NextDouble() * 2f, nextFace = now };
            if (task == Task.Watch)
            {
                // Opposite side of the camper when it is known, otherwise to the side of the point; the spot is sampled by the walk itself.
                var team = _c.DirectorTeam;
                var away = team != null && team.CamperKnown ? point - team.LastKnownPosition : Quaternion.Euler(0f, slot.angle, 0f) * Vector3.forward;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f)
                    away = Vector3.forward;

                slot.goal = point + away.normalized * B.directorWatchDistance;
            }

            if (task == Task.Guide)
                slot.nextBark = 0f;

            _slots[seat] = slot;
            if (Telemetry.Enabled)
                Report("own_" + task);
        }

        private void Release(int seat, string reason)
        {
            if (seat < 1 || seat >= _slots.Length || _slots[seat].task == Task.None)
                return;

            _slots[seat] = default;
            var brain = _brains[seat];
            if (brain != null && brain.InMischief)
                brain.MischiefEnd();
        }

        private void ReleaseAll(string reason)
        {
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                // A reaction to the human's joke is short and belongs to the flow: only a change of plan cuts it.
                if (_slots[seat].task == Task.Mimic && reason == "flow")
                    continue;

                Release(seat, reason);
            }
        }

        private void Upkeep(int seat, float now)
        {
            var brain = _brains[seat];
            var team = _c.DirectorTeam;
            if (brain == null || brain.Character == null || !brain.InMischief || brain.IsStoneOrCaptured || brain.MischiefHumanRider ||
                brain.MischiefThreat(team) > B.directorMaxThreat)
            {
                // Somebody with priority took the bot (a job, an order, a threat): the role is over, nothing to undo.
                _slots[seat] = default;
                if (brain != null && brain.InMischief)
                    brain.MischiefEnd();

                return;
            }

            ref var slot = ref _slots[seat];
            var human = _focus;
            if (human == null)
            {
                Release(seat, "no_human");
                return;
            }

            switch (slot.task)
            {
                case Task.Circle:
                    UpkeepCircle(seat, brain, ref slot, human, now);
                    break;
                case Task.Guide:
                    UpkeepGuide(seat, brain, ref slot, human, now);
                    break;
                case Task.Watch:
                    UpkeepWatch(brain, ref slot, team, now);
                    break;
                case Task.Mimic:
                    UpkeepMimic(seat, brain, ref slot, human, now);
                    break;
                case Task.Show:
                    UpkeepShow(seat, brain, ref slot, human, now);
                    break;
                case Task.Follow:
                    UpkeepFollow(seat, brain, ref slot, human, now);
                    break;
            }
        }

        // The circle: each bot at its place of the ring around the human, facing him; now and then a gesture of its personality.
        private void UpkeepCircle(int seat, GnomeBotBrain brain, ref Slot slot, PlayerCharacter human, float now)
        {
            var center = human.transform.position;
            var ring = center + Quaternion.Euler(0f, slot.angle, 0f) * Vector3.forward * B.directorCircleRadius;
            if (!slot.walking || Flat(ring - slot.goal) > 1.2f)
            {
                slot.goal = ring;
                slot.walking = true;
                slot.arrived = false;
                brain.MischiefWalk(ring, true, 1f, 0.5f);
                return;
            }

            if (!slot.arrived)
            {
                if (!brain.MischiefArrived && !brain.MischiefFailed)
                    return;

                slot.arrived = true;
                slot.nextFace = now;
            }

            if (now < slot.holdUntil)
                return;

            if (slot.holdUntil > 0f)
                slot.holdUntil = 0f;

            if (now >= slot.nextGesture)
            {
                slot.nextGesture = now + 4f + (float)_rng.NextDouble() * 3f;
                if (seat == SeatRamon)
                {
                    brain.MischiefHold(0f, false, true); // Ramon dances in the circle.
                    slot.holdUntil = now + 3f;
                    slot.nextFace = slot.holdUntil;
                    return;
                }

                var movement = brain.MischiefMovement;
                if (movement != null)
                    movement.PlayCoopGesture(seat == SeatPipo ? PlayerMovement.CoopGesture.CoverFace : PlayerMovement.CoopGesture.NodPoint);
            }

            if (now >= slot.nextFace)
            {
                slot.nextFace = now + 1f;
                brain.MischiefFace(center);
            }
        }

        // Guide: Tina walks a few meters ahead of the human towards the point, and pings it from time to time.
        private void UpkeepGuide(int seat, GnomeBotBrain brain, ref Slot slot, PlayerCharacter human, float now)
        {
            if (!_hasTarget)
            {
                Release(seat, "no_target");
                return;
            }

            var from = human.transform.position;
            var toward = _target - from;
            toward.y = 0f;
            var distance = toward.magnitude;
            var ahead = Mathf.Min(B.directorGuideAhead, Mathf.Max(0f, distance - 2f));
            var spot = distance > 0.1f ? from + toward / distance * ahead : from;
            if (!slot.walking || Flat(spot - slot.goal) > 1.5f)
            {
                slot.goal = spot;
                slot.walking = true;
                var run = Flat(brain.Character.transform.position - spot) > 6f;
                brain.MischiefWalk(spot, run, 1f, 1f);
            }

            if (now >= slot.nextBark)
            {
                slot.nextBark = now + B.directorGuidePingSeconds;
                brain.Say(BotBark.PorAqui, human.Participant.Raw);
                Ping(brain, _target);
            }
        }

        // Watch: the bot left over stands off the prank point looking at where the camper is, and warns when he comes.
        private void UpkeepWatch(GnomeBotBrain brain, ref Slot slot, BotTeamSense team, float now)
        {
            if (!slot.walking)
            {
                slot.walking = true;
                brain.MischiefWalk(slot.goal, false, 1f, 1.2f);
                return;
            }

            if (!slot.arrived)
            {
                if (!brain.MischiefArrived && !brain.MischiefFailed)
                    return;

                slot.arrived = true;
            }

            if (team != null && team.CamperKnown)
            {
                var camper = team.LastKnownPosition;
                if (now >= slot.nextFace)
                {
                    slot.nextFace = now + 1f;
                    brain.MischiefFace(camper);
                }

                if (now >= slot.nextBark && Flat(camper - _target) <= B.directorCamperNear)
                {
                    slot.nextBark = now + B.directorWatchBarkSeconds;
                    brain.Say(BotBark.Viene, _focusRaw);
                }
            }
            else if (now >= slot.nextFace)
            {
                slot.nextFace = now + 3f;
                brain.MischiefFace(slot.goal + Quaternion.Euler(0f, (float)_rng.NextDouble() * 360f, 0f) * Vector3.forward * 5f);
            }
        }

        // ---- Orders: bait and rescue (the brains' own order machinery) ----

        private void OrderBait(Vector3 camperAt, bool camperKnown, float now)
        {
            if (!camperKnown || now < _nextOrder)
                return;

            var brain = _baitSeat > 0 ? _brains[_baitSeat] : null;
            if (brain != null && brain.HasOrder)
                return; // Already distracting.

            _nextOrder = now + B.directorOrderRetry;
            for (var i = 0; i < 3; i++)
            {
                var seat = i == 0 ? SeatRamon : i == 1 ? SeatPipo : SeatTina;
                var candidate = seat < _brains.Length ? _brains[seat] : null;
                if (candidate == null || candidate.Character == null || !candidate.Character.IsBotSimulated || seat == _rescueSeat || candidate.InJob)
                    continue;

                Release(seat, "order");
                if (candidate.TryOrder(BotOrderKind.Distract, camperAt, _focusRaw, _c.Orders, now))
                {
                    _baitSeat = seat;
                    Report("bait");
                    return;
                }
            }
        }

        private void OrderRescue(Vector3 near, float now)
        {
            var brain = _rescueSeat > 0 ? _brains[_rescueSeat] : null;
            if (brain != null && (brain.HasOrder || brain.InJob))
                return;

            _rescueSeat = 0;
            for (var i = 0; i < 3; i++)
            {
                var seat = i == 0 ? SeatTina : i == 1 ? SeatPipo : SeatRamon;
                var candidate = seat < _brains.Length ? _brains[seat] : null;
                if (candidate == null || candidate.Character == null || !candidate.Character.IsBotSimulated || seat == _baitSeat)
                    continue;

                Release(seat, "rescue");
                if (candidate.TryOrderRescue(near, 30f, now))
                {
                    _rescueSeat = seat;
                    Report("rescue");
                    return;
                }
            }
        }

        private void CancelOrders(float now)
        {
            if (_baitSeat > 0)
            {
                var brain = _brains[_baitSeat];
                if (brain != null && brain.HasOrder)
                    brain.CancelOrder(_focusRaw);

                _baitSeat = 0;
            }

            CancelRescue(now);
        }

        // A rescue is finished by the brain itself; the director only forgets it.
        private void CancelRescue(float now) => _rescueSeat = 0;

        // ---- Helpers ----

        // One bot (by preference the given seat, otherwise any free one) pings a place and says a line. Without a free bot nothing happens.
        private bool PingBy(int seat, Vector3 place, BotBark line, float now, bool withPing = true, int exclude = 0)
        {
            for (var i = 0; i < _brains.Length; i++)
            {
                var index = i == 0 ? seat : i;
                var brain = index > 0 && index < _brains.Length && index != exclude ? _brains[index] : null;
                if (brain == null || brain.Character == null || !brain.Character.IsBotSimulated || brain.IsStoneOrCaptured)
                    continue;

                brain.Say(line, _focusRaw);
                if (withPing)
                    Ping(brain, place);

                return true;
            }

            return false;
        }

        private static void Ping(GnomeBotBrain brain, Vector3 place)
        {
            if (brain.Character.TryGetComponent<GnomePing>(out var ping))
                ping.PingAt(place, GnomePing.KindPlace);
        }

        // Seat of the first bot that is caged or stone; 0 when none.
        private int FirstDownBot()
        {
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain != null && brain.Character != null && brain.Character.IsBotSimulated && brain.IsStoneOrCaptured)
                    return seat;
            }

            return 0;
        }

        private static bool IsFrozen(PlayerCharacter character) =>
            (character.TryGetComponent<Petrifiable>(out var stone) && stone.IsStone) ||
            (character.TryGetComponent<GnomeCapture>(out var capture) && capture.IsCaptured);

        private static float Flat(Vector3 delta) => Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);

        private void SetPlan(DirectorMode mode, DirectorStrategy strategy, string why)
        {
            if (mode == _mode && strategy == _strategy)
                return;

            _mode = mode;
            _strategy = strategy;
            _why = why;
            Report(why);
        }

        private void Report(string why)
        {
            if (!Telemetry.Enabled)
                return;

            Telemetry.Begin("bot_director")
                .Str("mode", _mode.ToString())
                .Str("strategy", _strategy.ToString())
                .Str("why", why)
                .Int("human", _focusRaw)
                .Send();
        }
    }
}
