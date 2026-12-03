using BetterTogether.Match;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// B6, part of the coordinator: (1) the tower of three for a human (a <see cref="HeightLinkKind.Tower3Human"/> link: the human stands
    /// at the foot of a ledge or pings it, two free bots build a tower and hold it, the human climbs with the normal climb prompt), and
    /// (2) the lookout: the bot left below after a throw or a tower of three stands off the foot of the ledge, looking outwards, until the
    /// gnome up there comes down. Master only, 5 Hz, plain C#, nothing networked. Late joiner: nothing to replay (the tower is made of the
    /// usual replicated stacks). New master: starts with no tower and no lookout. A human who leaves cancels the tower; the bots that
    /// held it step off by the usual end of a job.
    /// </summary>
    public sealed partial class BotCoordinator
    {
        private static BotBalance Bal => BotBalance.Current;

        // Tower of three.
        private float _t3Cooldown;
        private int _t3Raw;
        private int _t3Link = -1;
        private float _t3Since = -1f;
        private CoopJob _t3Job;
        private int _t3Gen;
        private bool _t3Said;
        private PlayerCharacter _t3Human;
        private bool _t3Subscribed;
        private int _t3PingRaw;
        private float _t3PingTime = float.NegativeInfinity;
        private Vector3 _t3PingPoint;

        // Lookout.
        private GnomeBotBrain _loPendingBrain;
        private HeightLink _loPendingLink;
        private PlayerCharacter _loPendingWatched;
        private float _loPendingUntil;
        private int _loSeat;
        private Vector3 _loPoint;
        private Vector3 _loOutward;
        private Vector3 _loOrigin;
        private float _loSince;
        private float _loNextFace;
        private bool _loWalking;
        private bool _loArrivedSaid;
        private float _loNotUpSince = -1f;
        private float _loDestY;
        private Vector3 _loDest;
        private PlayerCharacter _loWatched;

        /// <summary>Seat of the bot that stands lookout at the foot of a ledge (B6), or 0 when none. For the director and the overlay.</summary>
        public int LookoutSeat => _loSeat;

        private void ResetTower3()
        {
            if (_t3Subscribed)
            {
                GnomePing.Received -= OnTower3Ping;
                _t3Subscribed = false;
            }

            EndLookout(false);
            _loPendingBrain = null;
            _loPendingWatched = null;
            _t3Job = null;
            _t3Human = null;
            _t3Since = -1f;
            _t3Link = -1;
            _t3Raw = 0;
            _t3Cooldown = 0f;
            _t3PingTime = float.NegativeInfinity;
        }

        private void OnTower3Ping(PlayerCharacter sender, Vector3 point, byte kind)
        {
            if (sender == null || sender.IsBot)
                return;

            _t3PingRaw = sender.Participant.Raw;
            _t3PingTime = _now;
            _t3PingPoint = point;
        }

        // 5 Hz.
        private void UpdateTower3()
        {
            UpdateLookout();
            var graph = BotHeightGraph.Current;
            if (graph == null)
                return;

            if (!_t3Subscribed)
            {
                _t3Subscribed = true;
                GnomePing.Received += OnTower3Ping;
            }

            if (_t3Job != null)
            {
                WatchTower3();
                return;
            }

            // The director's key routine has the bots (the burrow's own tower of three): no tower for a human meanwhile.
            if (KeyBusy || _now < _t3Cooldown || ActiveJobs >= MaxJobs)
                return;

            var links = graph.Links;
            var all = PlayerCharacter.All;
            var intent = MatchManager.Instance != null ? MatchManager.Instance.BotIntent : null;
            var pinged = _now - _t3PingTime <= Bal.tower3PingSeconds;
            var trackedStill = false;
            for (var h = 0; h < all.Count; h++)
            {
                var human = all[h];
                if (!IsFreeHuman(human))
                    continue;

                var state = intent != null ? intent.StateOf(human) : HumanIntent.Free;
                var raw = human.Participant.Raw;
                var position = human.transform.position;
                var chosen = -1;
                var dwellTrigger = false;
                var best = float.MaxValue;
                for (var l = 0; l < links.Length; l++)
                {
                    if (!links[l].NeedsHuman)
                        continue;

                    var offset = position - links[l].origin;
                    var height = Mathf.Abs(offset.y);
                    offset.y = 0f;
                    var distance = offset.magnitude;
                    if (pinged && _t3PingRaw == raw && height <= Bal.tower3HeightTolerance && distance <= Bal.tower3PingHumanRange
                        && FlatDistance(_t3PingPoint, links[l].destination) <= Bal.tower3PingRadius && state != HumanIntent.Fleeing && distance < best)
                    {
                        best = distance;
                        chosen = l;
                        dwellTrigger = false;
                    }
                    else if (height <= Bal.tower3HeightTolerance && distance <= Bal.tower3Radius && distance < best && chosen < 0)
                    {
                        best = distance;
                        chosen = l;
                        dwellTrigger = true;
                    }
                }

                if (chosen < 0)
                    continue;

                var ready = !dwellTrigger;
                if (dwellTrigger)
                {
                    // Standing at the foot of a ledge, with no stronger intent: the dwell must reach tower3DwellSeconds.
                    if (state != HumanIntent.Free && state != HumanIntent.Idle)
                        continue;

                    if (_t3Raw == raw && _t3Link == chosen && _t3Since >= 0f)
                    {
                        trackedStill = true;
                        ready = _now - _t3Since >= Bal.tower3DwellSeconds;
                    }
                    else
                    {
                        _t3Raw = raw;
                        _t3Link = chosen;
                        _t3Since = _now;
                        trackedStill = true;
                    }
                }

                if (ready && TryStartTower3(graph, chosen, human))
                {
                    _t3PingTime = float.NegativeInfinity;
                    return;
                }
            }

            if (!trackedStill)
                _t3Since = -1f;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return (a - b).magnitude;
        }

        // The two free bots nearest to the base of the tower build it. A = base, B = middle.
        private bool TryStartTower3(BotHeightGraph graph, int index, PlayerCharacter human)
        {
            var link = graph.Links[index];
            GnomeBotBrain a = null;
            GnomeBotBrain b = null;
            var bestA = float.MaxValue;
            var bestB = float.MaxValue;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || brain.Character == null || !brain.IsFreeForJob(_now))
                    continue;

                if (_team != null && _team.ThreatFor(brain.Character, brain.Stone) >= StartThreatMax)
                    continue;

                var distance = FlatDistance(brain.Character.transform.position, link.origin);
                if (distance > Bal.linkHelperMaxDistance)
                    continue;

                if (distance < bestA)
                {
                    b = a;
                    bestB = bestA;
                    a = brain;
                    bestA = distance;
                }
                else if (distance < bestB)
                {
                    b = brain;
                    bestB = distance;
                }
            }

            if (a == null || b == null)
                return false;

            var recipe = BotLinkRecipes.Get(index, link);
            if (recipe == null || !Launch(recipe, a, b, WatchDwellSeconds, index))
                return false;

            for (var i = 0; i < MaxJobs; i++)
            {
                var job = _jobs[i];
                if (job.Status == CoopJob.JobStatus.Running && job.Recipe == recipe)
                {
                    job.ForHuman = true;
                    _t3Job = job;
                    _t3Gen = job.Generation;
                    break;
                }
            }

            _t3Said = false;
            _t3Human = human;
            _t3Since = -1f;
            return _t3Job != null;
        }

        private void WatchTower3()
        {
            var job = _t3Job;
            if (job.Generation != _t3Gen || job.Status == CoopJob.JobStatus.Idle)
            {
                _t3Job = null;
                return;
            }

            if (job.Status != CoopJob.JobStatus.Running)
                return; // The end is handled by OnLinkJobEnded.

            if (_t3Human == null || !IsHumanGnome(_t3Human) || IsFrozen(_t3Human))
            {
                job.Cancel("human_left", _now);
                return;
            }

            if (!_t3Said)
            {
                var middle = job.GetSlot(1);
                if (middle != null && middle.TryGetComponent<GnomeStack>(out var stack) && stack.IsRiding)
                {
                    // The tower stands: Tina (or whoever of the two is guiding) calls the human up. The normal climb prompt appears by itself.
                    _t3Said = true;
                    var speaker = FindBrain(job.GetSlot(0));
                    for (var slot = 0; slot < 2; slot++)
                    {
                        var member = FindBrain(job.GetSlot(slot));
                        if (member != null && Director.RoleOf(member.Character.BotSeat) == "Guia")
                            speaker = member;
                    }

                    if (speaker != null)
                        speaker.Say(BotBark.TorreDeTres, _t3Human.Participant.Raw);
                }
            }
        }

        // Called once when a job ends (Report): the cooldown of the tower of three and the lookout left below.
        private void OnLinkJobEnded(CoopJob job)
        {
            if (job.Recipe == null)
                return;

            var graph = BotHeightGraph.Current;
            if (job.ForHuman)
            {
                // A human who climbed has its next offer soon; one who did not waits tower3Cooldown.
                _t3Cooldown = _now + (job.Status == CoopJob.JobStatus.Succeeded ? Bal.tower3SuccessCooldown : Bal.tower3Cooldown);
                if (job.Status == CoopJob.JobStatus.Succeeded && graph != null && job.LinkIndex >= 0 && job.LinkIndex < graph.Links.Length)
                    QueueLookout(FindBrain(job.GetSlot(0)), graph.Links[job.LinkIndex], graph, _t3Human);

                if (_t3Job == job)
                    _t3Job = null;

                return;
            }

            if (job.Status == CoopJob.JobStatus.Succeeded && graph != null && job.LinkIndex >= 0 && job.LinkIndex < graph.Links.Length
                && graph.Links[job.LinkIndex].kind == HeightLinkKind.Throw)
            {
                // The thrower (A) stays below and keeps watch for the human the team follows (when it goes up).
                QueueLookout(FindBrain(job.GetSlot(0)), graph.Links[job.LinkIndex], graph, Director.Focus);
            }
        }

        // ---- Lookout ----

        // The gnome left below has no way up again on its own (no pull-up between the two islands): it keeps watch. Starts when it is free.
        private void QueueLookout(GnomeBotBrain brain, in HeightLink link, BotHeightGraph graph, PlayerCharacter watched)
        {
            if (brain == null || watched == null || graph.TryFindPullUp(link, out _))
                return;

            _loPendingBrain = brain;
            _loPendingLink = link;
            _loPendingWatched = watched;
            _loPendingUntil = _now + Bal.lookoutPendingSeconds;
        }

        private void UpdateLookout()
        {
            if (_loPendingBrain != null)
            {
                if (_now > _loPendingUntil || _loPendingBrain.Character == null)
                {
                    _loPendingBrain = null;
                }
                else if (_loSeat == 0 && _loPendingWatched != null && _loPendingWatched.transform.position.y >= _loPendingLink.destination.y - Bal.lookoutUpTolerance
                    && _loPendingBrain.CanStartMischief(_now))
                {
                    BeginLookout(_loPendingBrain, _loPendingLink, _loPendingWatched);
                    _loPendingBrain = null;
                }
            }

            if (_loSeat == 0)
                return;

            var brain = _brains[_loSeat];
            if (brain == null || brain.Character == null || !brain.InMischief || brain.InJob || brain.IsStoneOrCaptured || brain.MischiefHumanRider
                || brain.MischiefThreat(_team) > BotBalance.Current.directorMaxThreat || _now - _loSince > Bal.lookoutMaxSeconds
                || _loWatched == null || _loWatched.Object == null || !_loWatched.Object.IsValid)
            {
                EndLookout(true);
                return;
            }

            // The watched gnome came down (more than lookoutNotUpSeconds off the ledge) or went far away: back to normal behaviour.
            var watchedPosition = _loWatched.transform.position;
            if (watchedPosition.y >= _loDestY - Bal.lookoutUpTolerance)
            {
                _loNotUpSince = -1f;
            }
            else
            {
                if (_loNotUpSince < 0f)
                    _loNotUpSince = _now;

                if (_now - _loNotUpSince > Bal.lookoutNotUpSeconds)
                {
                    EndLookout(true);
                    return;
                }
            }

            if (FlatDistance(watchedPosition, _loDest) > Bal.lookoutReleaseDistance)
            {
                EndLookout(true);
                return;
            }

            if (!_loWalking)
            {
                _loWalking = true;
                brain.MischiefWalk(_loPoint, false, 1f, Bal.lookoutStopRadius);
                return;
            }

            if (!brain.MischiefArrived && !brain.MischiefFailed)
                return;

            if (!_loArrivedSaid)
            {
                _loArrivedSaid = true;
                brain.Say(BotBark.OsVigilo);
            }

            if (_now >= _loNextFace)
            {
                _loNextFace = _now + Bal.lookoutFaceSeconds;
                brain.MischiefFace(brain.Character.transform.position + _loOutward * Bal.lookoutFaceDistance);
            }
        }

        private void BeginLookout(GnomeBotBrain brain, in HeightLink link, PlayerCharacter watched)
        {
            var seat = -1;
            for (var i = 1; i < _brains.Length; i++)
            {
                if (_brains[i] == brain)
                {
                    seat = i;
                    break;
                }
            }

            if (seat < 1)
                return;

            var dir = link.destination - link.origin;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
            var distance = 0.5f * (Bal.lookoutMinDistance + Bal.lookoutMaxDistance);
            var point = link.origin - dir * distance;
            if (brain.MischiefTrySample(point, Bal.lookoutSampleRadius, out var sampled))
                point = sampled;

            brain.MischiefBegin();
            _loSeat = seat;
            _loPoint = point;
            _loOutward = -dir;
            _loOrigin = link.origin;
            _loDestY = link.destination.y;
            _loDest = link.destination;
            _loSince = _now;
            _loNextFace = 0f;
            _loWalking = false;
            _loArrivedSaid = false;
            _loNotUpSince = -1f;
            _loWatched = watched;
        }

        private void EndLookout(bool endGag)
        {
            if (_loSeat == 0)
                return;

            var brain = _loSeat < _brains.Length ? _brains[_loSeat] : null;
            _loSeat = 0;
            _loWatched = null;
            if (endGag && brain != null && brain.InMischief)
                brain.MischiefEnd();
        }
    }
}
