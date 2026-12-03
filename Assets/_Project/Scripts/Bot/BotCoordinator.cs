using BetterTogether.Diagnostics;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Team coordinator of the gnome bots (B2.2): the only place with utility scoring. It fills the two places of a cooperative job
    /// (<see cref="CoopRecipe"/>) with the free bots that score best (distance x free x low threat, with hysteresis: a place is kept at
    /// least <see cref="MinStaySeconds"/> and only swapped for a candidate that beats it by <see cref="SwapMargin"/>), watches the job
    /// and cancels it cleanly when a place becomes invalid. One instance per master, plain C#, nothing networked; a new master starts
    /// with none (its bots get down and go back to escorting or wandering). Jobs live in a fixed pool: no allocation per tick.
    /// Starts: <see cref="TryStartJob"/> (public API for B2.3 and B3), the F8 debug key, and the "vigia" (watchers) weight.
    /// </summary>
    public sealed partial class BotCoordinator
    {
        public const int MaxJobs = 2;

        // Balance values.
        private const float TickInterval = 0.2f;        // 5 Hz.
        public static float MinStaySeconds => BotBalance.Current.minStaySeconds;
        public static float SwapMargin => BotBalance.Current.swapMargin;
        private static float StartThreatMax => BotBalance.Current.startThreatMax; // A bot with more threat than this is not offered a job.
        private const float CancelThreat = BotTeamSense.ThreatMedium;
        private static float DistanceScale => BotBalance.Current.distanceScale;
        private static float LedgeSeconds => BotBalance.Current.ledgeSeconds; // On the ledge island this long means success.
        private static float LedgeTolerance => BotBalance.Current.ledgeTolerance;
        private static float LedgeRadius => BotBalance.Current.ledgeRadius;
        private static float JobMaxSeconds => BotBalance.Current.jobMaxSeconds;
        private static float EndedGrace => BotBalance.Current.endedGrace; // After the end, brains have this long to get down before being let go.
        private static float AllDoneGrace => BotBalance.Current.allDoneGrace;
        private static float WatchCheckSeconds => BotBalance.Current.watchCheckSeconds;
        private static float WatchDwellSeconds => BotBalance.Current.watchDwellSeconds;
        private const float DebugDwellSeconds = 2.5f;
        private const int MaxBrains = 3;

        private readonly GnomeBotBrain[] _brains;       // By seat (index 0 unused); owned by the MatchManager.
        private readonly CoopJob[] _jobs = new CoopJob[MaxJobs];
        private readonly GnomeBotBrain[] _free = new GnomeBotBrain[MaxBrains];
        private readonly float[] _freeThreat = new float[MaxBrains];
        private readonly System.Random _rng;
        private CoopRecipe[] _recipes = System.Array.Empty<CoopRecipe>();
        private CoopRecipe[] _recipesSource;
        private BotTeamSense _team;
        private float _now;

        /// <summary>The director's key routine (BotDirector.Key) has the bots: the coordinator starts no tower or idle job meanwhile.</summary>
        public bool KeyBusy { get; set; }
        private float _nextTick;
        private float _nextWatch;
        private int _nextRecipe;

        // Contract with humans (B2.3).
        private static float ReserveMatch => BotBalance.Current.reserveMatch; // A stored reservation matches a position this close.
        private const int MaxTracks = 8;
        private const int MaxReservations = 8;
        private BotContractSettings _contract = new();
        private NetworkRunner _runner;
        private float _nextOfferTime;
        private readonly HumanTrack[] _tracks = new HumanTrack[MaxTracks];
        private readonly Reservation[] _reservations = new Reservation[MaxReservations];
        private int _nextReservation;
        private GnomeBotBrain _lastOfferBrain; // The bot of the last offer TryStartHumanOffer launched (for the answer to a wheel order).

        private struct HumanTrack
        {
            public int raw;
            public float frozenSince; // Simulation time the human became stone or caged; negative when free.
        }

        private struct Reservation
        {
            public Vector3 position;
            public float until;
            public int owner;
        }

        public BotCoordinator(GnomeBotBrain[] brains, int seed)
        {
            _brains = brains;
            _rng = new System.Random(seed);
            for (var i = 0; i < MaxJobs; i++)
                _jobs[i] = new CoopJob();
        }

        /// <summary>Balance values of the contract with humans (offer, reservations). Never null.</summary>
        public BotContractSettings Contract
        {
            get => _contract;
            set => _contract = value ?? new BotContractSettings();
        }

        /// <summary>Probability per check (every 10 s) that two free bots go up to a ledge to keep watch. 0 = never (default).</summary>
        public float WatchWeight { get; set; }

        /// <summary>Recipes the debug key and the watchers pick from.</summary>
        /// <summary>Prank recipes (<see cref="CoopRecipe.Travesura"/> &gt;= 0) go to the prank player (B3.4), the rest to the debug key and watchers.</summary>
        public void SetRecipes(CoopRecipe[] recipes)
        {
            if (ReferenceEquals(recipes, _recipesSource) && _recipesSource != null)
                return; // Called every tick with the same array: split it once.

            _recipesSource = recipes;
            SplitRecipes(recipes);
        }

        /// <summary>Job in pool position <paramref name="index"/> (may be idle). For the debug overlay.</summary>
        public CoopJob GetJob(int index) => index >= 0 && index < MaxJobs ? _jobs[index] : null;

        /// <summary>Number of jobs that are not idle.</summary>
        public int ActiveJobs
        {
            get
            {
                var count = 0;
                for (var i = 0; i < MaxJobs; i++)
                {
                    if (_jobs[i].Status != CoopJob.JobStatus.Idle)
                        count++;
                }

                return count;
            }
        }

        // ---- Tick ----

        /// <summary>Master only, once per tick while the match is Playing; works at 5 Hz.</summary>
        public void Tick(NetworkRunner runner, BotTeamSense team)
        {
            _now = runner.SimulationTime;
            _runner = runner;
            _team = team;
            if (_now < _nextTick)
                return;

            _nextTick = _now + TickInterval;
            UpdateHumans();
            DropOrphanOrders();
            for (var i = 0; i < MaxJobs; i++)
                UpdateJob(_jobs[i]);

            UpdateCarry();
            UpdatePranks();
            UpdateMischief();
            UpdateStranded();
            UpdateTower3();

            if (WatchWeight > 0f && _now >= _nextWatch)
            {
                _nextWatch = _now + WatchCheckSeconds;
                if (_recipes.Length > 0 && ActiveJobs == 0 && !KeyBusy && (team == null || !team.CamperKnown) && _rng.NextDouble() < WatchWeight)
                    TryStartBest(_recipes[_rng.Next(_recipes.Length)], WatchDwellSeconds);
            }
        }

        /// <summary>Other phases (or the master leaving the match): every running job is cancelled; the brains are released by the caller.</summary>
        public void CancelAll(NetworkRunner runner, string reason)
        {
            _now = runner.SimulationTime;
            CancelAllCarry(reason);
            ResetPranks();
            Mischief.Reset(_now);
            ResetTower3();
            for (var i = 0; i < MaxJobs; i++)
            {
                var job = _jobs[i];
                if (job.Status == CoopJob.JobStatus.Idle)
                    continue;

                job.Cancel(reason, _now);
                Report(job);
                ReleaseBrains(job);
                job.Recycle();
            }

            BotLinkRecipes.Clear();
        }

        // ---- Starting jobs ----

        /// <summary>
        /// Starts <paramref name="recipe"/> with <paramref name="a"/> in place A and <paramref name="b"/> in place B. Both must be bots this
        /// master runs and free (escorting or wandering). False when a place is not available, a spot is missing or the pool is full.
        /// Humans take places by contract in B2.3; until then a human place is refused.
        /// </summary>
        public bool TryStartJob(CoopRecipe recipe, PlayerCharacter a, PlayerCharacter b)
        {
            if (recipe == null || a == null || b == null || a == b || !a.IsBotSimulated || !b.IsBotSimulated)
                return false;

            var brainA = FindBrain(a);
            var brainB = FindBrain(b);
            if (brainA == null || brainB == null || !brainA.IsFreeForJob(_now) || !brainB.IsFreeForJob(_now) || RecipeReservedByHuman(recipe))
                return false;

            return Launch(recipe, brainA, brainB, WatchDwellSeconds);
        }

        /// <summary>Debug key (F8): starts the next recipe with the two free bots that score best for it.</summary>
        public bool StartDebugJob()
        {
            if (_recipes.Length == 0)
            {
                Debug.LogWarning("[BotCoordinator] No recipes assigned to the MatchManager (Bot Recipes). Run GnoMore/V2/Bots/Colocar CoopSpots en Alturas.");
                return false;
            }

            var recipe = _recipes[_nextRecipe % _recipes.Length];
            _nextRecipe++;
            var ok = TryStartBest(recipe, DebugDwellSeconds);
            Debug.Log($"[BotCoordinator] F8: recipe {recipe.Id} {(ok ? "started" : "not started (needs two free bots and all spots in the scene)")}.");
            return ok;
        }

        private bool TryStartBest(CoopRecipe recipe, float dwell)
        {
            // A free human nearby is offered the place first (B2.3); two bots are used only when nobody takes it.
            if (TryStartHumanOffer(recipe, dwell))
                return true;

            if (RecipeReservedByHuman(recipe))
                return false;

            if (!TryFirstGoTo(recipe, CoopSlot.A, out var positionA) || !TryFirstGoTo(recipe, CoopSlot.B, out var positionB))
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
            for (var i = 0; i < count; i++)
            {
                for (var j = 0; j < count; j++)
                {
                    if (i == j)
                        continue;

                    var score = Score(_free[i], _freeThreat[i], positionA) + Score(_free[j], _freeThreat[j], positionB);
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

            return bestA != null && bestB != null && Launch(recipe, bestA, bestB, dwell);
        }

        // Utility of a bot for a place: closer is better, a bot under threat is worth less. (Freeness is a precondition, not a factor.)
        private static float Score(GnomeBotBrain brain, float threat, Vector3 place)
        {
            var offset = place - brain.Character.transform.position;
            offset.y = 0f;
            return 1f / (1f + offset.magnitude / DistanceScale) * (1f - threat);
        }

        private bool Launch(CoopRecipe recipe, GnomeBotBrain brainA, GnomeBotBrain brainB, float dwell, int linkIndex = -1)
        {
            CoopJob job = null;
            for (var i = 0; i < MaxJobs; i++)
            {
                if (_jobs[i].Status == CoopJob.JobStatus.Idle)
                {
                    job = _jobs[i];
                    break;
                }
            }

            if (job == null || !Describe(recipe, out var upSlot, out var landing, out var ledgeY, out var descent))
                return false;

            job.Begin(recipe, brainA.Character, brainB.Character, _now, dwell);
            job.LinkIndex = linkIndex;
            job.UpSlot = upSlot;
            job.LandingPosition = landing;
            job.LedgeY = ledgeY;
            job.DescentDirection = descent;
            brainA.StartJob(job, 0, _now);
            brainB.StartJob(job, 1, _now);
            return true;
        }

        // Checks that every spot of the recipe exists and reads the landing (which slot ends up, where, how high, the way down).
        private static bool Describe(CoopRecipe recipe, out int upSlot, out Vector3 landing, out float ledgeY, out Vector3 descent)
        {
            upSlot = -1;
            landing = default;
            ledgeY = 0f;
            descent = Vector3.zero;
            var steps = recipe.Steps;
            if (steps == null || steps.Length == 0)
                return false;

            CoopSpot landingSpot = null;
            CoopSpot baseSpot = null;
            var usesPoint = false;
            for (var i = 0; i < steps.Length; i++)
            {
                if (steps[i].verb == CoopVerb.UsePoint)
                    usesPoint = true;

                var id = steps[i].spotId;
                if (string.IsNullOrEmpty(id))
                    continue;

                var spot = CoopSpot.Find(id);
                if (spot == null)
                {
                    Debug.LogWarning($"[BotCoordinator] Recipe {recipe.Id}: spot \"{id}\" is not in the scene.");
                    return false;
                }

                if (steps[i].verb == CoopVerb.GoTo && spot.Kind == CoopSpotKind.Landing)
                {
                    landingSpot = spot;
                    upSlot = (int)steps[i].slot;
                }
                else if (baseSpot == null && spot.Kind == CoopSpotKind.Base)
                {
                    baseSpot = spot;
                }
            }

            // A prank recipe succeeds when both places finished their step (the point is used up on the ledge), not on reaching the ledge.
            if (usesPoint)
                upSlot = -1;

            if (landingSpot == null)
                return true;

            landing = landingSpot.transform.position;
            ledgeY = landingSpot.LedgeHeight > 0f ? landingSpot.LedgeHeight : landing.y;
            if (baseSpot != null)
            {
                descent = baseSpot.transform.position - landing;
                descent.y = 0f;
            }

            if (descent.sqrMagnitude < 0.0001f)
            {
                descent = -landingSpot.transform.forward;
                descent.y = 0f;
            }

            descent = descent.sqrMagnitude > 0.0001f ? descent.normalized : Vector3.back;
            return true;
        }

        internal static bool TryFirstGoTo(CoopRecipe recipe, CoopSlot slot, out Vector3 position)
        {
            position = default;
            var steps = recipe.Steps;
            for (var i = 0; i < steps.Length; i++)
            {
                if (steps[i].slot != slot || steps[i].verb != CoopVerb.GoTo)
                    continue;

                var spot = CoopSpot.Find(steps[i].spotId);
                if (spot == null)
                    return false;

                position = spot.transform.position;
                return true;
            }

            return false;
        }

        // ---- Watching a job ----

        private void UpdateJob(CoopJob job)
        {
            switch (job.Status)
            {
                case CoopJob.JobStatus.Idle:
                    return;
                case CoopJob.JobStatus.Running:
                    UpdateRunning(job);
                    break;
            }

            if (job.Status == CoopJob.JobStatus.Running)
                return;

            // Ended (by us or by a brain: a step timed out): report once, then let the brains get down before the job goes back to the pool.
            Report(job);
            if (job.BrainsInside <= 0 || _now - job.EndTime > EndedGrace)
            {
                ReleaseBrains(job);
                job.Recycle();
            }
        }

        private void UpdateRunning(CoopJob job)
        {
            var reason = CheckPlaces(job);
            if (reason == null && _now - job.StartTime > JobMaxSeconds)
                reason = "job_timeout";

            if (reason == null && job.HumanSlot < 0 && !job.ForHuman && RecipeReservedByHuman(job.Recipe))
                reason = "reserved_by_human"; // A human stands at (or just left) one of our spots: never steal their finish.

            if (reason != null)
            {
                job.Cancel(reason, _now);
                return;
            }

            if (job.HumanSlot >= 0)
            {
                // Another human at one of our spots: the invited one is excluded.
                var invited = job.GetSlot(job.HumanSlot);
                if (invited != null && RecipeReservedByHuman(job.Recipe, invited.Participant.Raw))
                {
                    job.Cancel("reserved_by_human", _now);
                    return;
                }

                if (!UpdateHumanContract(job))
                    return;
            }

            if (job.UpSlot >= 0)
            {
                if (IsOnLedge(job.GetSlot(job.UpSlot), job))
                {
                    if (job.LedgeSince < 0f)
                        job.LedgeSince = _now;

                    if (_now - job.LedgeSince >= LedgeSeconds)
                    {
                        job.Succeed(_now);
                        return;
                    }
                }
                else
                {
                    job.LedgeSince = -1f;
                }

                if (job.SlotDone[0] && job.SlotDone[1])
                {
                    if (job.AllDoneSince < 0f)
                        job.AllDoneSince = _now;
                    else if (_now - job.AllDoneSince > AllDoneGrace)
                        job.Cancel("ledge_missed", _now);
                }
            }
            else if (job.SlotDone[0] && job.SlotDone[1])
            {
                job.Succeed(_now);
                return;
            }

            TrySwap(job, 0);
            TrySwap(job, 1);
        }

        // Null while both places are valid; otherwise why the job must stop.
        private string CheckPlaces(CoopJob job)
        {
            for (var slot = 0; slot < 2; slot++)
            {
                var character = job.GetSlot(slot);
                if (slot == job.HumanSlot)
                {
                    // A human place: valid while the person is there as a gnome; its authority is its own client, not ours.
                    if (character == null || character.Object == null || !character.Object.IsValid || character.Role != PlayerRole.Gnome)
                        return "place_invalid";

                    if (FrozenTooLong(character.Participant.Raw))
                        return "human_frozen";

                    continue;
                }

                if (character == null || character.Object == null || !character.Object.IsValid || !character.HasStateAuthority ||
                    character.Role != PlayerRole.Gnome)
                    return "place_invalid";

                var brain = FindBrain(character);
                if (brain == null || brain.Job != job)
                    return "brain_lost";

                var stone = brain.Stone;
                if (stone != null && stone.IsStone)
                    return "stone";

                if (character.TryGetComponent<GnomeCapture>(out var capture) && capture.IsCaptured)
                    return "captured";

                if (_team != null && _team.ThreatFor(character, stone) >= CancelThreat)
                    return "threat";
            }

            return null;
        }

        private static bool IsOnLedge(PlayerCharacter character, CoopJob job)
        {
            if (character == null)
                return false;

            var position = character.transform.position;
            var flat = position - job.LandingPosition;
            flat.y = 0f;
            if (flat.sqrMagnitude > LedgeRadius * LedgeRadius || Mathf.Abs(position.y - job.LedgeY) >= LedgeTolerance)
                return false;

            return !character.TryGetComponent<PlayerMovement>(out var movement) || !movement.IsAirborne;
        }

        // Hysteresis: a place that is not yet in position is kept for at least MinStaySeconds and only given to a bot that beats it by SwapMargin.
        private void TrySwap(CoopJob job, int slot)
        {
            if (job.HumanSlot >= 0 || job.Barrier[slot] > 0 || _now - job.SlotSince[slot] < MinStaySeconds)
                return;

            var current = job.GetSlot(slot);
            if (!TryFirstGoTo(job.Recipe, (CoopSlot)slot, out var place) || current == null)
                return;

            var currentBrain = FindBrain(current);
            var currentThreat = _team != null && currentBrain != null ? _team.ThreatFor(current, currentBrain.Stone) : 0f;
            var currentScore = Score(currentBrain, currentThreat, place);
            GnomeBotBrain candidate = null;
            var bestScore = currentScore + SwapMargin;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || brain.Character == null || brain.Character == current || !brain.IsFreeForJob(_now))
                    continue;

                var threat = _team != null ? _team.ThreatFor(brain.Character, brain.Stone) : 0f;
                if (threat >= StartThreatMax)
                    continue;

                var score = Score(brain, threat, place);
                if (score > bestScore)
                {
                    bestScore = score;
                    candidate = brain;
                }
            }

            if (candidate == null)
                return;

            currentBrain.LeaveJob();
            job.SetSlot(slot, candidate.Character, _now);
            candidate.StartJob(job, slot, _now);
        }

        // ---- Contract with humans (B2.3) ----

        /// <summary>
        /// True when a human gnome reserves <paramref name="position"/>: within <see cref="BotContractSettings.reserveRadius"/> of it, or
        /// it was within the last <see cref="BotContractSettings.reserveLingerSeconds"/>. A human caged or stone for more than
        /// <see cref="BotContractSettings.frozenExpireSeconds"/> reserves nothing. Public for B3 (mischief points). Master only.
        /// </summary>
        public bool IsReservedByHuman(Vector3 position, int excludeRaw = 0)
        {
            var c = _contract;
            var radiusSqr = c.reserveRadius * c.reserveRadius;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var human = all[i];
                if (!IsHumanGnome(human) || (excludeRaw != 0 && human.Participant.Raw == excludeRaw) || FrozenTooLong(human.Participant.Raw))
                    continue;

                var offset = human.transform.position - position;
                var height = Mathf.Abs(offset.y);
                offset.y = 0f;
                if (height <= c.reserveHeight && offset.sqrMagnitude <= radiusSqr)
                {
                    Remember(position, human.Participant.Raw);
                    return true;
                }
            }

            for (var i = 0; i < MaxReservations; i++)
            {
                ref var r = ref _reservations[i];
                if (r.until <= _now || (excludeRaw != 0 && r.owner == excludeRaw) || FrozenTooLong(r.owner))
                    continue;

                var offset = r.position - position;
                if (offset.sqrMagnitude < ReserveMatch * ReserveMatch)
                    return true;
            }

            return false;
        }

        private void Remember(Vector3 position, int owner)
        {
            var until = _now + _contract.reserveLingerSeconds;
            for (var i = 0; i < MaxReservations; i++)
            {
                ref var existing = ref _reservations[i];
                if (existing.owner == owner && (existing.position - position).sqrMagnitude < ReserveMatch * ReserveMatch)
                {
                    existing.until = until;
                    return;
                }
            }

            _reservations[_nextReservation] = new Reservation { position = position, until = until, owner = owner };
            _nextReservation = (_nextReservation + 1) % MaxReservations;
        }

        private bool RecipeReservedByHuman(CoopRecipe recipe, int excludeRaw = 0)
        {
            var steps = recipe.Steps;
            for (var i = 0; i < steps.Length; i++)
            {
                var spot = CoopSpot.Find(steps[i].spotId);
                if (spot != null && IsReservedByHuman(spot.transform.position, excludeRaw))
                    return true;
            }

            return false;
        }

        private bool IsHumanGnome(PlayerCharacter character) =>
            character != null && character.Runner == _runner && !character.IsBot && character.Role == PlayerRole.Gnome &&
            character.Object != null && character.Object.IsValid;

        private static bool IsFrozen(PlayerCharacter character) =>
            (character.TryGetComponent<Petrifiable>(out var stone) && stone.IsStone) ||
            (character.TryGetComponent<GnomeCapture>(out var capture) && capture.IsCaptured);

        private int FindTrack(int raw, bool create)
        {
            var free = -1;
            for (var i = 0; i < MaxTracks; i++)
            {
                if (_tracks[i].raw == raw)
                    return i;

                if (free < 0 && _tracks[i].raw == 0)
                    free = i;
            }

            if (!create || free < 0)
                return -1;

            _tracks[free] = new HumanTrack { raw = raw, frozenSince = -1f };
            return free;
        }

        private bool FrozenTooLong(int raw)
        {
            var index = FindTrack(raw, false);
            return index >= 0 && _tracks[index].frozenSince >= 0f && _now - _tracks[index].frozenSince > _contract.frozenExpireSeconds;
        }

        // 5 Hz: how long each human has been stone or caged, and the reservations of every spot (so the linger time starts when they walk away).
        private void UpdateHumans()
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var human = all[i];
                if (!IsHumanGnome(human))
                    continue;

                var index = FindTrack(human.Participant.Raw, true);
                if (index < 0)
                    continue;

                if (!IsFrozen(human))
                    _tracks[index].frozenSince = -1f;
                else if (_tracks[index].frozenSince < 0f)
                    _tracks[index].frozenSince = _now;
            }

            var spots = CoopSpot.All;
            for (var i = 0; i < spots.Count; i++)
                IsReservedByHuman(spots[i].transform.position);
        }

        private bool HasHumanJob()
        {
            for (var i = 0; i < MaxJobs; i++)
            {
                if (_jobs[i].Status != CoopJob.JobStatus.Idle && _jobs[i].HumanSlot >= 0)
                    return true;
            }

            return false;
        }

        // The bot always takes the place that is not the climber's: a bot never climbs onto a human without the "Torre aqui" order (B2.5).
        private static int BotSlotFor(CoopRecipe recipe)
        {
            var climbA = false;
            var climbB = false;
            var steps = recipe.Steps;
            for (var i = 0; i < steps.Length; i++)
            {
                if (steps[i].verb != CoopVerb.Climb)
                    continue;

                if (steps[i].slot == CoopSlot.A)
                    climbA = true;
                else
                    climbB = true;
            }

            if (climbA && climbB)
                return -1;

            var slot = climbA ? 1 : 0;
            return GnomeBotBrain.OfferFor(recipe, slot) != 0 ? slot : -1;
        }

        // A human gnome who can be offered a place: not frozen, not in a tower, not in the air or stunned.
        private bool IsFreeHuman(PlayerCharacter human)
        {
            if (!IsHumanGnome(human) || IsFrozen(human))
                return false;

            if (human.TryGetComponent<GnomeStack>(out var stack) && (stack.IsRiding || stack.Rider != null))
                return false;

            return !human.TryGetComponent<PlayerMovement>(out var movement) || (!movement.IsAirborne && !movement.IsStunned);
        }

        private PlayerCharacter FindFreeHuman(Vector3 place, float range)
        {
            PlayerCharacter best = null;
            var bestDistance = range * range;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var human = all[i];
                if (!IsFreeHuman(human))
                    continue;

                var offset = human.transform.position - place;
                offset.y = 0f;
                if (offset.sqrMagnitude <= bestDistance)
                {
                    bestDistance = offset.sqrMagnitude;
                    best = human;
                }
            }

            return best;
        }

        private GnomeBotBrain PickFreeBot(Vector3 place, PlayerCharacter exclude, float minScore, out float score)
        {
            GnomeBotBrain best = null;
            score = minScore;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || brain.Character == null || brain.Character == exclude || !brain.IsFreeForJob(_now))
                    continue;

                var threat = _team != null ? _team.ThreatFor(brain.Character, brain.Stone) : 0f;
                if (threat >= StartThreatMax)
                    continue;

                var candidate = Score(brain, threat, place);
                if (candidate > score)
                {
                    score = candidate;
                    best = brain;
                }
            }

            return best;
        }

        // Offers the place to a free human within range: one bot goes to its spot, puts the offer up and waits for the human.
        private bool TryStartHumanOffer(CoopRecipe recipe, float dwell, PlayerCharacter only = null)
        {
            var c = _contract;
            // A human who asked for it (the ping wheel, B2.5) does not wait for the cooldown that follows an ignored offer.
            if ((only == null && _now < _nextOfferTime) || HasHumanJob() || recipe.Steps == null || recipe.Steps.Length == 0)
                return false;

            var botSlot = BotSlotFor(recipe);
            if (botSlot < 0 || !TryFirstGoTo(recipe, (CoopSlot)botSlot, out var botPlace) || !TryFirstGoTo(recipe, (CoopSlot)(1 - botSlot), out var humanPlace))
                return false;

            var human = only != null ? (IsFreeHuman(only) ? only : null) : FindFreeHuman(humanPlace, c.offerRange);
            if (human == null || RecipeReservedByHuman(recipe, human.Participant.Raw))
                return false;

            var brain = PickFreeBot(botPlace, null, float.MinValue, out _);
            if (brain == null)
                return false;

            CoopJob job = null;
            for (var i = 0; i < MaxJobs; i++)
            {
                if (_jobs[i].Status == CoopJob.JobStatus.Idle)
                {
                    job = _jobs[i];
                    break;
                }
            }

            if (job == null || !Describe(recipe, out var upSlot, out var landing, out var ledgeY, out var descent))
                return false;

            var a = botSlot == 0 ? brain.Character : human;
            var b = botSlot == 0 ? human : brain.Character;
            job.Begin(recipe, a, b, _now, dwell);
            job.UpSlot = upSlot;
            job.LandingPosition = landing;
            job.LedgeY = ledgeY;
            job.DescentDirection = descent;
            job.HumanSlot = 1 - botSlot;
            job.OfferWait = Mathf.Lerp(c.offerWaitMin, Mathf.Max(c.offerWaitMin, c.offerWaitMax), (float)_rng.NextDouble());
            brain.StartJob(job, botSlot, _now);
            _lastOfferBrain = brain;
            return true;
        }

        // Runs every coordinator tick for a job with a human place. False when the job was cancelled.
        private bool UpdateHumanContract(CoopJob job)
        {
            var c = _contract;
            var humanSlot = job.HumanSlot;
            var botSlot = 1 - humanSlot;
            var human = job.GetSlot(humanSlot);

            if (!job.HumanAssumed)
            {
                if (TryFirstGoTo(job.Recipe, (CoopSlot)humanSlot, out var spot))
                {
                    var offset = human.transform.position - spot;
                    var height = Mathf.Abs(offset.y);
                    offset.y = 0f;
                    if (height <= c.reserveHeight && offset.sqrMagnitude <= c.assumeRadius * c.assumeRadius)
                    {
                        job.HumanAssumed = true;
                        job.AssumedSince = _now;
                        Report("assumed", job);
                    }
                }
            }

            if (job.HumanAssumed)
            {
                // The human is in place: the rendezvous counts them as arrived. What they do next (R, the climb click) is theirs.
                job.Barrier[humanSlot] = 99;
            }
            else if (job.OfferStart >= 0f && _now - job.OfferStart > job.OfferWait)
            {
                return DeclineOffer(job, humanSlot);
            }

            // A human waits no more than humanMaxWait for the bot: it says "Ya voy" and another bot is looked for, or the job is let go.
            if (job.HumanAssumed && job.Barrier[botSlot] < 1)
            {
                if (!job.ComingSaid)
                {
                    if (_now - job.AssumedSince >= c.humanMaxWait)
                    {
                        job.ComingSaid = true;
                        job.ComingSince = _now;
                        Report("coming", job);
                        FindBrain(job.GetSlot(botSlot))?.Say(BotBark.YaVoy);
                        SwapLateBot(job, botSlot);
                    }
                }
                else if (_now - job.ComingSince >= c.humanMaxWait)
                {
                    job.Cancel("bot_late", _now);
                    return false;
                }
            }

            job.SlotDone[humanSlot] = job.SlotDone[botSlot];
            return true;
        }

        // Nobody came: the place goes to another free bot (the recipe goes on with two bots) or the job is cancelled.
        private bool DeclineOffer(CoopJob job, int humanSlot)
        {
            _nextOfferTime = _now + _contract.offerCooldown;
            Report("declined", job);
            var current = job.GetSlot(1 - humanSlot);
            if (TryFirstGoTo(job.Recipe, (CoopSlot)humanSlot, out var place))
            {
                var candidate = PickFreeBot(place, current, float.MinValue, out _);
                if (candidate != null)
                {
                    // The bot that waited for the human gives up ("Vale, solo") and the one that takes the place says it joins.
                    FindBrain(current)?.Say(BotBark.ValeSolo);
                    candidate.Say(BotBark.YYo);
                    job.SetSlot(humanSlot, candidate.Character, _now);
                    job.HumanSlot = -1;
                    job.HumanAssumed = false;
                    job.Barrier[humanSlot] = 0;
                    job.OfferStart = -1f;
                    candidate.StartJob(job, humanSlot, _now);
                    return true;
                }
            }

            job.Cancel("offer_declined", _now);
            return false;
        }

        // The bot is not at its spot and the human is waiting: a better placed free bot takes over.
        private void SwapLateBot(CoopJob job, int botSlot)
        {
            var current = job.GetSlot(botSlot);
            var currentBrain = FindBrain(current);
            if (currentBrain == null || !TryFirstGoTo(job.Recipe, (CoopSlot)botSlot, out var place))
                return;

            var currentThreat = _team != null ? _team.ThreatFor(current, currentBrain.Stone) : 0f;
            var candidate = PickFreeBot(place, current, Score(currentBrain, currentThreat, place), out _);
            if (candidate == null)
                return;

            currentBrain.LeaveJob();
            job.SetSlot(botSlot, candidate.Character, _now);
            job.Barrier[botSlot] = 0;
            job.ComingSince = _now;
            candidate.StartJob(job, botSlot, _now);
        }

        private void Report(string stage, CoopJob job)
        {
            if (!Telemetry.Enabled)
                return;

            Telemetry.Begin("bot_offer", job.GetSlot(1 - job.HumanSlot))
                .Str("stage", stage)
                .Str("recipe", job.Recipe != null ? job.Recipe.Id : "?")
                .Float("seconds", _now - job.StartTime)
                .Send();
        }

        // ---- Helpers ----

        private GnomeBotBrain FindBrain(PlayerCharacter bot)
        {
            if (bot == null)
                return null;

            int seat = bot.BotSeat;
            if (seat < 1 || seat >= _brains.Length)
                return null;

            var brain = _brains[seat];
            return brain != null && brain.Character == bot ? brain : null;
        }

        private void ReleaseBrains(CoopJob job)
        {
            for (var slot = 0; slot < 2; slot++)
            {
                var brain = FindBrain(job.GetSlot(slot));
                if (brain != null && brain.Job == job)
                    brain.LeaveJob();
            }
        }

        private void Report(CoopJob job)
        {
            if (job.Reported)
                return;

            job.Reported = true;
            if (job.Status == CoopJob.JobStatus.Succeeded)
                CelebrateDone();

            OnLinkJobEnded(job);

            if (!Telemetry.Enabled)
                return;

            Telemetry.Begin("bot_job", job.GetSlot(0))
                .Str("recipe", job.Recipe != null ? job.Recipe.Id : "?")
                .Str("result", job.Status == CoopJob.JobStatus.Succeeded ? "ok" : job.Reason ?? "cancel")
                .Float("duration", job.EndTime - job.StartTime)
                .Send();
        }
    }
}
