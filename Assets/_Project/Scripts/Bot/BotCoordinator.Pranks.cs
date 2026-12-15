using BetterTogether.Diagnostics;
using BetterTogether.Match;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// The bots play the list of pranks (B3.4, part of the <see cref="BotCoordinator"/>). It reads the active prank of the
    /// <see cref="MatchManager"/> (replicated state, so a new master simply picks it up), finds the <see cref="CoopRecipe"/> whose
    /// <see cref="CoopRecipe.Travesura"/> is that index and starts it with the usual machinery: a free human within the offer range is
    /// offered the place first (B2.3: "¿Vienes?", 3-5 s) and, if nobody takes it, two bots do it. A human at one of the spots keeps the
    /// bots away (<see cref="IsReservedByHuman"/>), and when a human did the first half of a prank the bots only finish it once a human
    /// has been caged or stone for longer than the contract's expiry. Nothing here is networked; no allocation per tick.
    /// </summary>
    public sealed partial class BotCoordinator
    {
        private static float PointReservedGrace => BotBalance.Current.pointReservedGrace; // A human at a point of the prank for longer than this cancels the bots' job.
        private static float PointNearest => BotBalance.Current.pointNearest; // A spot and "its" TravesuraPoint are never farther apart than this (m).

        private static TravesuraPoint[] _pointCache = System.Array.Empty<TravesuraPoint>();
        private static TravesuraLayout _pointCacheOwner;

        private CoopRecipe[] _prankRecipes = System.Array.Empty<CoopRecipe>();
        private BotPrankSettings _pranks = new();
        private int _prankActive = -1;
        private float _prankNextTry;
        private int _prankPointsDone;
        private CoopJob _prankJob;
        private int _prankJobGeneration;
        private bool _prankJobHuman;
        private int _prankJobIndex;
        private BotDirector _director;

        /// <summary>The team director (B5.4): decides when and how the bots play the pranks. Created on first use.</summary>
        public BotDirector Director => _director ??= new BotDirector(this, _brains, _rng.Next());

        /// <summary>
        /// Debug keys F8/F9/F10 go before whatever the bots are doing (B5.6): every job, carry, gag and director role is cancelled cleanly
        /// and the orders are dropped, so the bots are free for the key's own start. Editor and development builds only.
        /// </summary>
        public void DebugPreempt()
        {
            if (_runner == null)
                return;

            CancelAll(_runner, "debug");
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain != null && brain.HasOrder)
                    brain.CancelOrder(0);
            }
        }

        internal void ResetDirector()
        {
            _director?.Reset();
            ResetTower3();
        }

        // Read access of the director to the coordinator's state.
        internal float Now => _now;

        internal BotTeamSense DirectorTeam => _team;

        /// <summary>The prank job the coordinator started and that is still running, or null.</summary>
        internal CoopJob RunningPrankJob => _prankJob != null && _prankJob.Generation == _prankJobGeneration && _prankJob.Status == CoopJob.JobStatus.Running ? _prankJob : null;

        /// <summary>Cancels the running prank job (the director's plan changed); the usual job upkeep winds it down and frees the bots.</summary>
        internal void CancelPrankJob(string reason)
        {
            var job = RunningPrankJob;
            if (job != null)
                job.Cancel(reason, _now);
        }

        /// <summary>The nearest still-needed point of the active prank to <paramref name="from"/>; false when there is none.</summary>
        internal bool TryActivePrankPoint(Vector3 from, out Vector3 position, out int travesura)
        {
            position = default;
            travesura = -1;
            var match = MatchManager.Instance;
            if (match == null || !match.TravesurasRunning || match.ActiveTravesura < 0 || !RefreshPointCache())
                return false;

            var active = match.ActiveTravesura;
            var best = float.MaxValue;
            for (var i = 0; i < _pointCache.Length; i++)
            {
                var point = _pointCache[i];
                if (point == null || point.Travesura != active || !match.IsPointNeeded(active, point.Point))
                    continue;

                var offset = point.Position - from;
                offset.y = 0f;
                if (offset.sqrMagnitude < best)
                {
                    best = offset.sqrMagnitude;
                    position = point.Position;
                    travesura = active;
                }
            }

            return travesura >= 0;
        }

        /// <summary>Balance values of the pranks played by the bots. Never null.</summary>
        public BotPrankSettings Pranks
        {
            get => _pranks;
            set => _pranks = value ?? new BotPrankSettings();
        }

        private void SplitRecipes(CoopRecipe[] recipes)
        {
            var plain = 0;
            var pranks = 0;
            if (recipes != null)
            {
                for (var i = 0; i < recipes.Length; i++)
                {
                    if (recipes[i] == null)
                        continue;

                    if (recipes[i].Travesura >= 0)
                        pranks++;
                    else
                        plain++;
                }
            }

            _recipes = plain > 0 ? new CoopRecipe[plain] : System.Array.Empty<CoopRecipe>();
            _prankRecipes = pranks > 0 ? new CoopRecipe[pranks] : System.Array.Empty<CoopRecipe>();
            var p = 0;
            var q = 0;
            for (var i = 0; recipes != null && i < recipes.Length; i++)
            {
                if (recipes[i] == null)
                    continue;

                if (recipes[i].Travesura >= 0)
                    _prankRecipes[q++] = recipes[i];
                else
                    _recipes[p++] = recipes[i];
            }
        }

        private void ResetPranks()
        {
            _prankActive = -1;
            _prankJob = null;
            _prankPointsDone = 0;
            _director?.Reset();
        }

        /// <summary>
        /// The TravesuraPoint of prank <paramref name="travesura"/> nearest to <paramref name="position"/> (within 2 m), or null. The
        /// points of the level are collected once per layout, so asking is free of allocation. Used by the brains to resolve UsePoint.
        /// </summary>
        internal static TravesuraPoint FindPointNear(int travesura, Vector3 position)
        {
            if (!RefreshPointCache())
                return null;

            TravesuraPoint best = null;
            var bestDistance = PointNearest * PointNearest;
            for (var i = 0; i < _pointCache.Length; i++)
            {
                var point = _pointCache[i];
                if (point == null || point.Travesura != travesura)
                    continue;

                var distance = (point.Position - position).sqrMagnitude;
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = point;
                }
            }

            return best;
        }

        // The points of the current layout, collected once per layout instance (a new scene or layout collects again).
        private static bool RefreshPointCache()
        {
            var layout = TravesuraLayout.Current;
            if (layout == null)
                return false;

            if (_pointCacheOwner != layout)
            {
                _pointCache = layout.GetComponentsInChildren<TravesuraPoint>(true);
                _pointCacheOwner = layout;
            }

            return true;
        }

        private CoopRecipe FindPrankRecipe(int travesura)
        {
            for (var i = 0; i < _prankRecipes.Length; i++)
            {
                if (_prankRecipes[i].Travesura == travesura)
                    return _prankRecipes[i];
            }

            return null;
        }

        // 5 Hz, master only: follow the active prank, watch the bots' prank job and start one when it is time.
        private void UpdatePranks()
        {
            var match = MatchManager.Instance;
            WatchPrankJob(match);
            Director.Tick();
            if (match == null || !match.TravesurasRunning || _prankRecipes.Length == 0)
            {
                _prankActive = -1;
                return;
            }

            var active = match.ActiveTravesura;
            if (active != _prankActive)
            {
                // A new prank (or none): the director decides when the bots play it (B5.4), no timer of its own.
                _prankActive = active;
                _prankNextTry = 0f;
                _prankPointsDone = 0;
            }

            if (active < 0)
                return;

            var done = CountPointsDone(match, active);
            _prankPointsDone = done;
            WatchPointReservation(match);
            if (!_pranks.enabled || _prankJob != null || _now < _prankNextTry || ActiveJobs > 0 || !Director.AllowsPrankStart(out var botsOnly))
                return;

            var recipe = FindPrankRecipe(active);
            if (recipe == null)
                return;

            _prankNextTry = _now + _pranks.retrySeconds;
            // The first half is a human's (replicated TravFirst): leave the second to another free human if there is one; otherwise
            // the bots finish it as soon as they can (TryStartBest still respects the reservations of the humans).
            var first = match.TravesuraFirst;
            if (done > 0 && first.IsValid && !first.IsBot && AnotherFreeHuman(first.Raw))
                return;

            // Initiative: two bots, the human is not offered the place (the offer is suppressed for this call only).
            var savedOffer = _nextOfferTime;
            if (botsOnly)
                _nextOfferTime = _now + 1f;

            var started = TryStartBest(recipe, _pranks.dwellSeconds);
            if (botsOnly)
                _nextOfferTime = savedOffer;

            if (!started)
                return;

            Director.OnPrankStarted(botsOnly);

            for (var i = 0; i < MaxJobs; i++)
            {
                var job = _jobs[i];
                if (job.Status == CoopJob.JobStatus.Running && job.Recipe == recipe)
                {
                    _prankJob = job;
                    _prankJobGeneration = job.Generation;
                    _prankJobHuman = job.HumanSlot >= 0;
                    _prankJobIndex = active;
                    break;
                }
            }

            if (Telemetry.Enabled)
                Telemetry.Begin("bot_travesura").Str("stage", "start").Int("index", active).Int("human", _prankJobHuman ? 1 : 0).Int("resumed", done > 0 ? 1 : 0).Send();
        }

        // Ends the bookkeeping of the prank job and reports it; cancels it when its prank went away without it.
        private void WatchPrankJob(MatchManager match)
        {
            var job = _prankJob;
            if (job == null)
                return;

            if (job.Generation != _prankJobGeneration)
            {
                _prankJob = null; // Pooled object reused for something else.
                return;
            }

            var travesura = _prankJobIndex; // The recipe is gone once the job went back to the pool.
            var finished = match != null && travesura >= 0 && (match.TravesurasDoneMask & (1 << travesura)) != 0;
            if (job.Status == CoopJob.JobStatus.Running)
            {
                if (match == null || match.ActiveTravesura == travesura)
                    return;

                // The prank is over or was replaced: finished with this job's points it is a success, otherwise somebody else ended it.
                if (finished)
                    job.Succeed(_now);
                else
                    job.Cancel("prank_over", _now);
            }

            _prankJob = null;
            _prankNextTry = _now + _pranks.retrySeconds;
            if (Telemetry.Enabled)
            {
                Telemetry.Begin("bot_travesura")
                    .Str("stage", "end")
                    .Int("index", travesura)
                    .Str("result", job.Reason ?? "cancel")
                    .Int("human", _prankJobHuman ? 1 : 0)
                    .Int("done", finished ? 1 : 0)
                    .Float("seconds", job.EndTime - job.StartTime)
                    .Send();
            }
        }

        private static int CountPointsDone(MatchManager match, int travesura)
        {
            if (!RefreshPointCache())
                return 0;

            var count = 0;
            for (var i = 0; i < _pointCache.Length; i++)
            {
                var point = _pointCache[i];
                if (point != null && point.Travesura == travesura && !match.IsPointNeeded(travesura, point.Point))
                    count++;
            }

            return count;
        }

        private bool AnotherFreeHuman(int excludeRaw)
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var human = all[i];
                if (IsFreeHuman(human) && human.Participant.Raw != excludeRaw)
                    return true;
            }

            return false;
        }

        // The running prank job: is a human (not the invited one) at one of its points? The brain waits meanwhile; after
        // PointReservedGrace seconds the job is cancelled.
        private void WatchPointReservation(MatchManager match)
        {
            var job = _prankJob;
            if (job == null || job.Generation != _prankJobGeneration || job.Status != CoopJob.JobStatus.Running || job.Recipe == null)
                return;

            var excludeRaw = job.HumanSlot >= 0 && job.GetSlot(job.HumanSlot) != null ? job.GetSlot(job.HumanSlot).Participant.Raw : 0;
            var reserved = false;
            var steps = job.Recipe.Steps;
            for (var i = 0; i < steps.Length && !reserved; i++)
            {
                if (steps[i].verb != CoopVerb.UsePoint)
                    continue;

                var spot = CoopSpot.Find(steps[i].spotId);
                var point = spot != null ? FindPointNear(job.Recipe.Travesura, spot.transform.position) : null;
                reserved = point != null && match.IsPointNeeded(job.Recipe.Travesura, point.Point) && IsReservedByHuman(point.Position, excludeRaw);
            }

            job.PointReserved = reserved;
            if (!reserved)
            {
                job.PointReservedSince = -1f;
                return;
            }

            if (job.PointReservedSince < 0f)
                job.PointReservedSince = _now;
            else if (_now - job.PointReservedSince > PointReservedGrace)
                job.Cancel("human_reserved", _now);
        }
    }
}
