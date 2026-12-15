using BetterTogether.Diagnostics;
using BetterTogether.Interaction;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Two-gnome carry of the bots (B2.4). A bot helps a human carry a heavy item only after a signal from that human: the request of the
    /// ping wheel ("¡Ayuda!", B2.5, through <see cref="RequestCarryHelp"/>), a normal ping on the item they hold, or (once they have carried
    /// it alone for <see cref="BotCarrySettings.soloSeconds"/>) a ping or a steady look at a bot. Two bots can also carry an item together
    /// (<see cref="TryStartCarryPair"/>, the F9 debug key and, from B3, the recipes). Jobs live in a fixed pool, master-local and never
    /// networked; a new master adopts the bots that still hold a heavy item (<see cref="RecoverOrphans"/>).
    /// </summary>
    public sealed partial class BotCoordinator
    {
        public const int MaxCarryJobs = 2;

        private struct CarryTrack
        {
            public int raw;
            public Carryable item;
            public float soloSince;
            public float lookSince;
            public float pingAt;
        }

        private readonly CarryJob[] _carryJobs = CreateCarryPool();
        private readonly CarryTrack[] _carryTracks = new CarryTrack[MaxTracks];
        private BotCarrySettings _carry = new();
        private int _seenPingSerial = GnomePing.PingSerial;
        private float _nextHelpTime;

        private static CarryJob[] CreateCarryPool()
        {
            var pool = new CarryJob[MaxCarryJobs];
            for (var i = 0; i < pool.Length; i++)
                pool[i] = new CarryJob();

            return pool;
        }

        /// <summary>Balance values of the two-gnome carry. Never null.</summary>
        public BotCarrySettings Carry
        {
            get => _carry;
            set => _carry = value ?? new BotCarrySettings();
        }

        /// <summary>Carry job in pool position <paramref name="index"/> (may be idle). For the debug overlay.</summary>
        public CarryJob GetCarryJob(int index) => index >= 0 && index < MaxCarryJobs ? _carryJobs[index] : null;

        // ---- 5 Hz ----

        private void UpdateCarry()
        {
            for (var i = 0; i < MaxCarryJobs; i++)
                UpdateCarryJob(_carryJobs[i]);

            RecoverOrphans();
            PollCarrySignals();
        }

        private void CancelAllCarry(string reason)
        {
            for (var i = 0; i < MaxCarryJobs; i++)
            {
                var job = _carryJobs[i];
                if (job.Status == CarryJob.CarryStatus.Idle)
                    continue;

                job.Cancel(reason, _now);
                ReleaseCarryBrains(job);
                job.Recycle();
            }
        }

        private void UpdateCarryJob(CarryJob job)
        {
            if (job.Status == CarryJob.CarryStatus.Idle)
                return;

            if (job.Status == CarryJob.CarryStatus.Running)
            {
                var reason = CheckCarry(job);
                if (reason == null && _now - job.StartTime > (job.Kind == CarryJob.CarryKind.BotPair ? _carry.pairMaxSeconds : _carry.helpMaxSeconds))
                    reason = "job_timeout";

                if (reason != null)
                    job.Cancel(reason, _now);
            }

            if (job.Status == CarryJob.CarryStatus.Running)
                return;

            // Ended: the brains let go of the item (bounded by releaseTimeout); the job goes back to the pool when they left.
            if (!job.Reported)
            {
                job.Reported = true;
                if (job.Status == CarryJob.CarryStatus.Cancelled && job.Kind == CarryJob.CarryKind.HelpHuman)
                    _nextHelpTime = _now + _carry.helpCooldown;
            }

            if (job.BrainsInside <= 0 || _now - job.EndTime > _carry.releaseTimeout + 1f)
            {
                ReleaseCarryBrains(job);
                job.Recycle();
            }
        }

        // Null while the job is valid; otherwise why it must stop.
        private string CheckCarry(CarryJob job)
        {
            var item = job.Item;
            if (item == null || item.Object == null || !item.Object.IsValid)
                return "item_gone";

            if (item.IsPinned || item.Inert)
                return "item_unavailable";

            if (job.Kind == CarryJob.CarryKind.HelpHuman)
            {
                var human = job.Human;
                if (human == null || !IsHumanGnome(human))
                    return "human_left";

                if (IsFrozen(human))
                    return "human_frozen";

                var found = 0;
                for (var seat = 1; seat < _brains.Length; seat++)
                {
                    var brain = _brains[seat];
                    if (brain == null || brain.CarryJob != job)
                        continue;

                    found++;
                    var reason = CheckCarryBot(brain);
                    if (reason != null)
                        return reason;
                }

                return found > 0 ? null : "brain_lost";
            }

            var leader = FindBrain(job.Leader);
            var follower = FindBrain(job.Follower);
            if (leader == null || follower == null || leader.CarryJob != job || follower.CarryJob != job)
                return "brain_lost";

            var failure = CheckCarryBot(leader) ?? CheckCarryBot(follower);
            if (failure != null)
                return failure;

            // A human who takes an end of the item ends the bot pair: with a human the bot never leads.
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var human = all[i];
                if (IsHumanGnome(human) && human.TryGetComponent<PlayerInteractor>(out var interactor) && item.IsHeldBy(interactor))
                    return "human_took";
            }

            return null;
        }

        private string CheckCarryBot(GnomeBotBrain brain)
        {
            var character = brain.Character;
            if (character == null || character.Object == null || !character.Object.IsValid || !character.HasStateAuthority || character.Role != PlayerRole.Gnome)
                return "place_invalid";

            var stone = brain.Stone;
            if (stone != null && stone.IsStone)
                return "stone";

            if (character.TryGetComponent<GnomeCapture>(out var capture) && capture.IsCaptured)
                return "captured";

            if (_team != null && _team.ThreatFor(character, stone) >= CancelThreat)
                return "threat";

            return null;
        }

        private void ReleaseCarryBrains(CarryJob job)
        {
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain != null && brain.CarryJob == job)
                    brain.LeaveCarry();
            }
        }

        // ---- After a master change ----

        // A bot that still holds a heavy item with no carry job (a new master has none): with a human at the other end it keeps helping
        // (the pair is kept by Carryable, only the bot's "sigo" state is rebuilt); otherwise it lets go. A bot that just left a job is
        // given orphanSeconds for its own release to arrive.
        private void RecoverOrphans()
        {
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || brain.Character == null || !brain.Character.IsBotSimulated || brain.InCarry || brain.InJob)
                    continue;

                if (_now - brain.CarryLeftAt < _carry.orphanSeconds)
                    continue;

                var interactor = brain.Interactor;
                var item = interactor != null ? interactor.Carried : null;
                if (item == null || item.GnomesRequired != 2)
                    continue;

                PlayerCharacter human = null;
                if (item.TryGetPair(out var first, out var second, out _))
                {
                    var other = first == interactor ? second : first;
                    if (other != null && other.TryGetComponent<PlayerCharacter>(out var partner) && IsHumanGnome(partner))
                        human = partner;
                }

                var job = FreeCarryJob();
                if (human == null || job == null)
                {
                    interactor.TryRelease();
                    continue;
                }

                job.BeginHelp(item, human, human.GetComponent<PlayerInteractor>(), _now, true);
                brain.StartCarry(job, CarryRole.Helper, _carry, _now);
            }
        }

        private CarryJob FreeCarryJob()
        {
            for (var i = 0; i < MaxCarryJobs; i++)
            {
                if (_carryJobs[i].Status == CarryJob.CarryStatus.Idle)
                    return _carryJobs[i];
            }

            return null;
        }

        private bool HasCarryJobFor(Carryable item)
        {
            for (var i = 0; i < MaxCarryJobs; i++)
            {
                var job = _carryJobs[i];
                if (job.Status != CarryJob.CarryStatus.Idle && job.Item == item)
                    return true;
            }

            return false;
        }

        // ---- Signals from the human ----

        private int FindCarryTrack(int raw)
        {
            var free = -1;
            for (var i = 0; i < MaxTracks; i++)
            {
                if (_carryTracks[i].raw == raw)
                    return i;

                if (free < 0 && _carryTracks[i].raw == 0)
                    free = i;
            }

            if (free < 0)
                return -1;

            _carryTracks[free] = new CarryTrack { raw = raw, soloSince = -1f, lookSince = -1f, pingAt = float.NegativeInfinity };
            return free;
        }

        private void PollCarrySignals()
        {
            // Limitation (accepted): GnomePing keeps only the LAST ping received, polled at 5 Hz; two pings in under 0.2 s lose the first
        // (its cooldown is 1 s, so it cannot happen in practice).
        // A ping received since the last check: remembered for its sender, and a ping on the item they hold asks for help at once.
            if (GnomePing.PingSerial != _seenPingSerial)
            {
                _seenPingSerial = GnomePing.PingSerial;
                var sender = GnomePing.LastPingSender;
                if (sender != null && IsHumanGnome(sender) && Time.time - GnomePing.LastPingTime < 2f)
                {
                    // A ping at the camper is not a request for help.
                    var index = GnomePing.LastPingKind != GnomePing.KindCamper ? FindCarryTrack(sender.Participant.Raw) : -1;
                    if (index >= 0)
                        _carryTracks[index].pingAt = _now;

                    if (GnomePing.LastPingKind == GnomePing.KindObject && sender.TryGetComponent<PlayerInteractor>(out var senderInteractor))
                    {
                        var held = senderInteractor.Carried;
                        if (held != null && held.GnomesRequired == 2 && held.HolderCount == 1 && PingOnItem(held, GnomePing.LastPingPoint))
                            RequestCarryHelp(sender, held, true);
                    }
                }
            }

            // A human who has carried a heavy item alone for a while and pinged or looks at a bot.
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var human = all[i];
                if (!IsHumanGnome(human))
                    continue;

                var index = FindCarryTrack(human.Participant.Raw);
                if (index < 0)
                    continue;

                ref var track = ref _carryTracks[index];
                Carryable item = null;
                if (human.TryGetComponent<PlayerInteractor>(out var interactor))
                {
                    item = interactor.Carried;
                    if (item != null && (item.GnomesRequired != 2 || item.HolderCount != 1))
                        item = null;
                }

                if (item != track.item)
                {
                    track.item = item;
                    track.soloSince = item != null ? _now : -1f;
                    track.lookSince = -1f;
                }

                if (item == null || _now - track.soloSince < _carry.soloSeconds || _now < _nextHelpTime || HasCarryJobFor(item))
                    continue;

                if (_now - track.pingAt <= _carry.pingWindow || IsLookingAtBot(human, ref track))
                    RequestCarryHelp(human, item, true);
            }
        }

        // True once the human has kept a free bot in the middle of their view for lookSeconds.
        private bool IsLookingAtBot(PlayerCharacter human, ref CarryTrack track)
        {
            var view = human.transform.forward;
            view.y = 0f;
            var seen = false;
            if (view.sqrMagnitude > 0.01f)
            {
                var c = _carry;
                for (var seat = 1; seat < _brains.Length && !seen; seat++)
                {
                    var brain = _brains[seat];
                    if (brain == null || brain.Character == null || !brain.IsFreeForJob(_now))
                        continue;

                    var offset = brain.Character.transform.position - human.transform.position;
                    offset.y = 0f;
                    seen = offset.sqrMagnitude <= c.lookRange * c.lookRange && offset.sqrMagnitude > 0.01f && Vector3.Angle(view, offset) <= c.lookAngle;
                }
            }

            if (!seen)
            {
                track.lookSince = -1f;
                return false;
            }

            if (track.lookSince < 0f)
                track.lookSince = _now;

            return _now - track.lookSince >= _carry.lookSeconds;
        }

        private bool PingOnItem(Carryable item, Vector3 point)
        {
            CarryGeometry.GetAxis(item, out var center, out _, out _);
            return (point - center).magnitude <= item.HoldHalfExtents.magnitude + _carry.pingOnItemMargin;
        }

        // ---- Starting a carry ----

        /// <summary>
        /// A human asks for help with a heavy item: the best free bot goes to the end opposite the human and takes it as the second
        /// holder; it never leads. The item is held by that human alone, or free (the bot waits at its far end for the human to pick it
        /// up). Public API for the ping wheel "¡Ayuda!" (B2.5). Master only. False when it cannot be served now.
        /// </summary>
        public bool RequestCarryHelp(PlayerCharacter human, Carryable item) => RequestCarryHelp(human, item, false);

        private bool RequestCarryHelp(PlayerCharacter human, Carryable item, bool inferred)
        {
            var ok = TryRequestCarryHelp(human, item);
            if (!ok && inferred)
                _nextHelpTime = _now + _carry.helpCooldown; // Do not retry (and log) the same signal at every 5 Hz check.

            if (Telemetry.Enabled && (ok || !inferred))
                Telemetry.Begin("bot_carry_request", human).Str("source", inferred ? "signal" : "ask").Int("ok", ok ? 1 : 0).Send();

            return ok;
        }

        private bool TryRequestCarryHelp(PlayerCharacter human, Carryable item)
        {
            if (human == null || item == null || !IsHumanGnome(human) || item.Object == null || !item.Object.IsValid)
                return false;

            if (item.GnomesRequired != 2 || item.IsPinned || item.Inert || IsFrozen(human))
                return false;

            if (!human.TryGetComponent<PlayerInteractor>(out var humanInteractor))
                return false;

            var holders = item.HolderCount;
            if (holders > 1 || (holders == 1 && !item.IsHeldBy(humanInteractor)))
                return false;

            if (HasCarryJobFor(item))
                return true;

            var job = FreeCarryJob();
            if (job == null)
                return false;

            var maxScore = 1f / (1f + _carry.helpMaxDistance / DistanceScale);
            var brain = PickFreeBot(item.transform.position, null, maxScore, out _);
            if (brain == null)
                return false;

            job.BeginHelp(item, human, humanInteractor, _now, false);
            brain.StartCarry(job, CarryRole.Helper, _carry, _now);
            return true;
        }

        /// <summary>
        /// Two free bots carry <paramref name="item"/> (heavy, loose) to <paramref name="destination"/>: the bot with the lower seat leads
        /// and walks the NavMesh route, the other follows and turns; on arrival both let go. For B3 recipes and the F9 debug key.
        /// </summary>
        public bool TryStartCarryPair(Carryable item, Vector3 destination)
        {
            if (item == null || item.Object == null || !item.Object.IsValid || item.GnomesRequired != 2 || item.HolderCount != 0 || item.IsPinned || item.Inert)
                return false;

            if (HasCarryJobFor(item) || FreeCarryJob() == null)
                return false;

            var count = 0;
            for (var seat = 1; seat < _brains.Length && count < MaxBrains; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || brain.Character == null || !brain.IsFreeForJob(_now))
                    continue;

                var threat = _team != null ? _team.ThreatFor(brain.Character, brain.Stone) : 0f;
                if (threat >= StartThreatMax)
                    continue;

                _free[count] = brain;
                _freeThreat[count] = threat;
                count++;
            }

            GnomeBotBrain bestA = null;
            GnomeBotBrain bestB = null;
            var best = float.MinValue;
            var place = item.transform.position;
            for (var i = 0; i < count; i++)
            {
                for (var j = i + 1; j < count; j++)
                {
                    var score = Score(_free[i], _freeThreat[i], place) + Score(_free[j], _freeThreat[j], place);
                    if (score > best)
                    {
                        best = score;
                        bestA = _free[i];
                        bestB = _free[j];
                    }
                }
            }

            for (var i = 0; i < MaxBrains; i++)
                _free[i] = null;

            if (bestA == null || bestB == null)
                return false;

            var leader = bestA.Character.BotSeat <= bestB.Character.BotSeat ? bestA : bestB;
            var follower = leader == bestA ? bestB : bestA;
            if (!leader.Navigator.TrySample(destination, 2.5f, out var sampled))
                return false;

            if (!leader.Character.TryGetComponent<PlayerInteractor>(out var leaderInteractor) || !follower.Character.TryGetComponent<PlayerInteractor>(out var followerInteractor))
                return false;

            CarryGeometry.GetAxis(item, out var center, out var axis, out _);
            var sign = CarryGeometry.EndSign(center, axis, leader.Character.transform.position, true);
            var job = FreeCarryJob();
            job.BeginPair(item, leader.Character, leaderInteractor, sign, follower.Character, followerInteractor, sampled, _now);
            leader.StartCarry(job, CarryRole.Leader, _carry, _now);
            follower.StartCarry(job, CarryRole.Follower, _carry, _now);
            return true;
        }

        /// <summary>
        /// Debug key (F9): the loose heavy item nearest to <paramref name="reference"/> is carried by two bots to a point
        /// <see cref="BotCarrySettings.debugCarryDistance"/> metres from it, in front of the reference player.
        /// </summary>
        public bool StartDebugCarryPair(PlayerCharacter reference)
        {
            var origin = reference != null ? reference.transform.position : Vector3.zero;
            Carryable best = null;
            var bestSqr = float.MaxValue;
            var items = Carryable.AllItems;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || item.GnomesRequired != 2 || item.HolderCount != 0 || item.IsPinned || item.Inert)
                    continue;

                var sqr = (item.transform.position - origin).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = item;
                }
            }

            var ok = false;
            if (best != null)
            {
                var forward = reference != null ? reference.transform.forward : Vector3.forward;
                forward.y = 0f;
                forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
                ok = TryStartCarryPair(best, best.transform.position + forward * _carry.debugCarryDistance);
            }

            Debug.Log($"[BotCoordinator] F9: carry pair {(ok ? "started with " + best.DisplayName : "not started (needs a loose heavy item and two free bots)")}.");
            return ok;
        }
    }
}
