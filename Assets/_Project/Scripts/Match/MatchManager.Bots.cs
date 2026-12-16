using BetterTogether.Bot;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Networking;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Match
{
    /// <summary>
    /// Bot roster (B0.3). Only the state authority (master client) runs it, in <see cref="FixedUpdateNetwork"/>: it keeps the
    /// match at <c>_gnomeTarget</c> gnomes by spawning gnome bots (the GnomeBot prefab variant, no voice) and gives their seat
    /// up to humans that join. Nothing is stored that a new master would need: it finds its bots in <see cref="PlayerCharacter.All"/>.
    /// </summary>
    public partial class MatchManager
    {
        private const int MaxBotSeats = 3;
        // Mid-match fill: gnome points tried, and how far (m) from them nobody may stand.
        private const int MaxFillRanks = 12;
        private const float FillClearance = 1f;

        [Header("Bots")]
        [Tooltip("The master keeps the match at Gnome Target gnomes by adding gnome bots, and lets them go when humans join.")]
        [SerializeField] private bool _fillWithBots;
        [Tooltip("Gnomes in a match, humans and bots together (1..3, one bot seat each).")]
        [Range(1, MaxBotSeats)] [SerializeField] private int _gnomeTarget = 3;
        [Tooltip("GnomeBot prefab (variant of Gnome without voice). Assigned by GnoMore/V2/Bots/Crear prefab GnomeBot.")]
        [SerializeField] private NetworkObject _botGnomePrefab;
        [Tooltip("CampistaBot prefab: spawned by the master at the camper's spawn when the match has a bot camper and the scene has none.")]
        [SerializeField] private NetworkObject _botCamperPrefab;
        [Tooltip("Names of the bots by seat: element 0 is seat 1. A missing name falls back to \"Gnomo N\".")]
        [SerializeField] private string[] _botNames = { "Ramón", "Tina", "Pipo" };
        [Tooltip("During a match, seconds a seat has to stay empty before a bot fills it. Initial bots appear during the countdown.")]
        [Min(0f)] [SerializeField] private float _fillDelaySeconds = 5f;
        [Tooltip("During a match, seconds after which a surplus bot leaves as soon as it is free even if a human is near.")]
        [Min(0f)] [SerializeField] private float _handoverMaxSeconds = 20f;
        [Tooltip("During a match, a surplus bot only leaves when it is farther than this (m) from every human character.")]
        [Min(0f)] [SerializeField] private float _handoverSafeDistance = 8f;

        [Tooltip("Difficulty bots start the lobby with: 0 Easy, 1 Normal, 2 Hard (B4.2). Anyone can change it in the lobby.")]
        [Range(0, 2)] [SerializeField] private byte _defaultBotDifficulty = 1;

        /// <summary>Replicated bot difficulty as level + 1 (0 = not set yet, 1 Easy, 2 Normal, 3 Hard). Written only by the state authority; fixed once the match starts.</summary>
        [Networked, OnChangedRender(nameof(OnBotDifficultyChanged))] private byte BotDifficultyValue { get; set; }

        /// <summary>Bot difficulty shown in the lobby (the replicated one; Normal before spawn).</summary>
        public byte BotDifficultyLevel => ResolveBotDifficulty();

        // Level 0-2 from the replicated value (level + 1); 0 means the authority has not seeded it yet, so the serialized default applies.
        private byte ResolveBotDifficulty() => _isSpawned && BotDifficultyValue != 0 ? (byte)(BotDifficultyValue - 1) : (byte)Mathf.Min(_defaultBotDifficulty, (byte)2);

        /// <summary>Asks the authority to change the bot difficulty. Only accepted in the lobby (Waiting) with a value of 0-2.</summary>
        public void SetBotDifficulty(byte level)
        {
            if (!_isSpawned || CurrentPhase != MatchPhase.Waiting || level > 2)
                return;

            RPC_SetBotDifficulty(level);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_SetBotDifficulty(byte level)
        {
            if (CurrentPhase != MatchPhase.Waiting || level > 2)
                return;

            BotDifficultyValue = (byte)(level + 1);
        }

        private void OnBotDifficultyChanged() => BotDifficulty.SetLevel(ResolveBotDifficulty());

        // Master-local cache of the bots this peer runs, by seat (index 0 unused). Rebuilt from PlayerCharacter.All every tick,
        // so a new master after a migration needs nothing from the old one. Components are cached when a seat's character changes.
        private struct BotSlot
        {
            public bool Present;
            // The master runs this bot (HasStateAuthority). Only owned bots can be despawned or teleported.
            public bool Owned;
            public PlayerCharacter Character;
            public PlayerMovement Movement;
            public Petrifiable Stone;
            public GnomeCapture Capture;
            public GnomeStack Stack;
            public PlayerInteractor Interactor;
            // Spawned this peer but not yet in PlayerCharacter.All (guards against spawning the same seat twice).
            public NetworkObject Pending;
        }

        [Tooltip("Cooperative routes (CoopRecipe) the bots can run: the F8 debug key and the watchers pick from them. Assigned by GnoMore/V2/Bots/Colocar CoopSpots en Alturas.")]
        [SerializeField] private CoopRecipe[] _botRecipes;
        [Tooltip("Chance, at each 10 s check, that two free bots go up to a ledge to keep watch (B2.2). 0 = never.")]
        [Range(0f, 1f)] [SerializeField] private float _botWatchWeight;

        [Tooltip("Contract between bots and humans (B2.3): offer range and waits, reservation radius and linger, frozen expiry.")]
        [SerializeField] private BotContractSettings _botContract = new();

        [Tooltip("Two-gnome carry of the bots (B2.4): signals from the human, approach, tension and the bot pair.")]
        [SerializeField] private BotCarrySettings _botCarry = new();

        [Tooltip("Orders of the ping wheel (B2.5): range, timers and limits of Ven, Torre aquí, Distrae and ¡Ayuda!.")]
        [SerializeField] private BotOrderSettings _botOrders = new();
        [Tooltip("Balance of the gags the bots play on each other (B3.3).")]
        [SerializeField] private BotMischiefSettings _botMischief = new();

        [Tooltip("How the bots play the list of pranks (B3.4): start delay, retry time and dwell on the ledge. Recipes with a prank index go in Bot Recipes too.")]
        [SerializeField] private BotPrankSettings _botPranks = new();

        private readonly BotSlot[] _botSlots = new BotSlot[MaxBotSeats + 1];
        // One brain per seat this peer runs (B1.1). Created on demand, so a new master after a migration builds its own on the first tick.
        private readonly GnomeBotBrain[] _botBrains = new GnomeBotBrain[MaxBotSeats + 1];
        // Local timers of the master: after a migration they restart, which only delays a fill or a handover a little.
        private TickTimer _fillTimer;
        private TickTimer _handoverTimer;
        private bool _botsPlaced;
        private bool _botBrainsSeeded;
        // Shared perception of the camper for every bot brain (master only, rebuilt empty by a new master).
        private BotTeamSense _botTeamSense;
        // Team coordinator of the cooperative jobs (B2.2): master only, rebuilt empty by a new master (a job is never migrated).
        private BotCoordinator _botCoordinator;
        private BotIntentReader _botIntent;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private BotDebugOverlay _botOverlay;
#endif

        /// <summary>True when the master completes the gnomes with bots.</summary>
        public bool FillWithBots => _fillWithBots;

        /// <summary>Brain of the bot in <paramref name="seat"/> (1..3) run by this peer, or null (not the master, no such bot). For the debug overlay.</summary>
        public GnomeBotBrain GetBotBrain(int seat) => seat >= 1 && seat <= MaxBotSeats ? _botBrains[seat] : null;

        /// <summary>Coordinator of the cooperative jobs run by this peer, or null (not the master yet). For the debug overlay.</summary>
        public BotCoordinator BotCoordinator => _botCoordinator;

        /// <summary>Intent reader of the human gnomes (B5.3), or null (not the master yet). For the director and the debug overlay.</summary>
        public BotIntentReader BotIntent => _botIntent;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Debug key (F9, master only): two bots carry the nearest loose heavy item to a point in front of the local player (B2.4).</summary>
        public bool DebugStartCarryPair() => _isSpawned && HasStateAuthority && CurrentPhase == MatchPhase.Playing && _botCoordinator != null && DebugPreempt() && _botCoordinator.StartDebugCarryPair(PlayerCharacter.Local);

        /// <summary>
        /// Why the F8/F9 debug keys cannot start anything right now (player-facing Spanish, shown on screen), or null when they may try.
        /// <paramref name="needsRecipes"/> is true for F8, which runs the CoopRecipes.
        /// </summary>
        public string DebugBlocker(bool needsRecipes)
        {
            if (!_isSpawned || !HasStateAuthority)
                return "solo funciona en la ventana del master";
            if (!_fillWithBots)
                return "activa Fill With Bots en el GameManager";
            if (CurrentPhase != MatchPhase.Playing)
                return "espera a que empiece la partida (ahora: " + CurrentPhase + ")";
            if (_botCoordinator == null)
                return "el coordinador de bots aún no existe";
            if (needsRecipes && (_botRecipes == null || _botRecipes.Length == 0))
                return "no hay recetas: ejecuta GnoMore > V2 > Bots > Colocar CoopSpots en Alturas y guarda la escena";
            return null;
        }

        /// <summary>Debug key (F8, master only): starts the next cooperative recipe with the two free bots that suit it best.</summary>
        public bool DebugStartCoopJob() => _isSpawned && HasStateAuthority && CurrentPhase == MatchPhase.Playing && _botCoordinator != null && DebugPreempt() && _botCoordinator.StartDebugJob();

        /// <summary>Debug key (F10, master only): forces the next gag between bots.</summary>
        public bool DebugStartMischief() => _isSpawned && HasStateAuthority && CurrentPhase == MatchPhase.Playing && _botCoordinator != null && DebugPreempt() && _botCoordinator.StartDebugMischief();

        // B5.6: the debug keys go before any job or mode of the bots (always true, so it chains in the conditions above).
        private bool DebugPreempt()
        {
            _botCoordinator.DebugPreempt();
            return true;
        }
#endif

        // Next time each sender may give an order, indexed by participant (orders are rate limited per person, not globally).
        private readonly float[] _nextBotOrderBy = new float[8];

        /// <summary>
        /// Mirror predicate of the ping wheel (B2.5): <paramref name="character"/> is a live human gnome that is free (not stone, not caged)
        /// in a running match. The client does not open the wheel when it is false and the master refuses the order with the same test.
        /// </summary>
        public static bool CanGiveBotOrder(PlayerCharacter character)
        {
            var match = Instance;
            if (character == null || match == null || match.Phase != MatchPhase.Playing || character.IsBot || character.Role != PlayerRole.Gnome
                || character.Object == null || !character.Object.IsValid)
                return false;

            if (!character.TryGetComponent<Petrifiable>(out var stone) || stone.IsStone || !stone.IsAvailable)
                return false;

            return !character.TryGetComponent<GnomeCapture>(out var capture) || !capture.IsCaptured;
        }

        /// <summary>
        /// A human gnome gives a bot an order with the ping wheel (<see cref="BotOrderKind"/>), or cancels its last one. <paramref name="target"/> is
        /// what the human looks at (a heavy item, a cage, a stone gnome...) or null. Any peer; the master validates and answers (the bot speaks).
        /// </summary>
        public void RequestBotOrder(byte kind, Vector3 point, NetworkBehaviour target)
        {
            if (_isSpawned)
                RPC_BotOrder(kind, point, target != null && target.Object != null && target.Object.IsValid ? target.Id : default);
        }

        // Master only. Untrusted input: the sender must pass CanGiveBotOrder, the kind must be known, the point finite and within range of the
        // sender, and each sender's orders are spaced out. A refusal that the sender can see (not free, out of range, too fast) is answered by the
        // closest bot with "No puedo". The coordinator does the rest.
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_BotOrder(byte kind, Vector3 point, NetworkBehaviourId target, RpcInfo info = default)
        {
            if (_botCoordinator == null || CurrentPhase != MatchPhase.Playing || (kind > BotOrderKind.Distract && kind != BotOrderKind.Cancel))
                return;

            var sender = FindHumanGnome(info.Source != PlayerRef.None ? info.Source : Runner.LocalPlayer);
            if (sender == null)
                return;

            if (!CanGiveBotOrder(sender))
            {
                if (kind != BotOrderKind.Cancel)
                    _botCoordinator.RefuseOrder(sender, point);

                return;
            }

            if (kind != BotOrderKind.Cancel)
            {
                var range = _botOrders.maxOrderRange;
                var sum = point.x + point.y + point.z;
                if (float.IsNaN(sum) || float.IsInfinity(sum) || (point - sender.transform.position).sqrMagnitude > range * range)
                    return;

                var slot = sender.Participant.Raw & 7;
                if (Runner.SimulationTime < _nextBotOrderBy[slot])
                {
                    _botCoordinator.RefuseOrder(sender, point);
                    return;
                }

                _nextBotOrderBy[slot] = Runner.SimulationTime + _botOrders.minOrderInterval;
            }

            NetworkBehaviour targetBehaviour = null;
            if (target.IsValid)
                Runner.TryFindBehaviour(target, out targetBehaviour);

            _botCoordinator.HandleOrder(sender, kind, point, targetBehaviour);
        }

        // The live human gnome played by <paramref name="player"/>, or null.
        private PlayerCharacter FindHumanGnome(PlayerRef player)
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character != null && character.Runner == Runner && !character.IsBot && character.Role == PlayerRole.Gnome
                    && character.Object != null && character.Object.IsValid && character.Object.StateAuthority == player)
                    return character;
            }

            return null;
        }

        /// <summary>Highest bot seat, for loops over <see cref="GetBotBrain"/>.</summary>
        public int BotSeatCount => MaxBotSeats;

        private bool _botAuthorityDropped;

        // Lost the state authority (the master left or changed): the intent reader and the director forget everything, once.
        private void DropBotAuthorityState()
        {
            if (_botAuthorityDropped)
                return;

            _botAuthorityDropped = true;
            _botIntent?.Reset();
            _botCoordinator?.ResetDirector();
        }

        // Authority only, once per tick (called from FixedUpdateNetwork).
        private void UpdateBots()
        {
            if (!_fillWithBots || _botGnomePrefab == null)
                return;

            var phase = CurrentPhase;
            if (phase != MatchPhase.Countdown)
                _botsPlaced = false;

            var present = RefreshBotSlots();
            TickBotBrains(phase);
            var wanted = Mathf.Clamp(_gnomeTarget - CountHumanGnomes(phase), 0, MaxBotSeats);

            switch (phase)
            {
                case MatchPhase.Waiting:
                    _fillTimer = default;
                    _handoverTimer = default;
                    if (present > 0)
                        RetireBot(HighestFreeSeat());
                    break;
                case MatchPhase.Countdown:
                    _fillTimer = default;
                    _handoverTimer = default;
                    if (present > wanted)
                        RetireBot(HighestFreeSeat());
                    else
                        for (var missing = wanted - present; missing > 0; missing--)
                            CreateBot(LowestFreeSeat(), phase);

                    if (phase == MatchPhase.Countdown && !_botsPlaced)
                    {
                        _botsPlaced = true;
                        PlaceBotsAtMatchSpawns();
                    }

                    break;
                case MatchPhase.Playing:
                    if (present > wanted)
                    {
                        _fillTimer = default;
                        UpdateHandover();
                    }
                    else if (present < wanted)
                    {
                        _handoverTimer = default;
                        UpdateFill();
                    }
                    else
                    {
                        _fillTimer = default;
                        _handoverTimer = default;
                    }

                    break;
                default:
                    _fillTimer = default;
                    _handoverTimer = default;
                    break;
            }
        }

        // Authority only, once per tick: runs the brain of every bot this peer owns while the match is Playing; otherwise the bot stands still.
        private void TickBotBrains(MatchPhase phase)
        {
            // New match: every brain starts with a fresh random source (once per countdown).
            var reseed = phase == MatchPhase.Countdown && !_botBrainsSeeded;
            if (phase != MatchPhase.Countdown)
                _botBrainsSeeded = false;
            else
                _botBrainsSeeded = true;

            // The team's memory of the camper only lives while the match is being played.
            _botTeamSense ??= new BotTeamSense();
            _botTeamSense.SetBrains(_botBrains);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Debug overlay (F7), added at run time on the master only; it reads brains and never changes anything.
            if (_botOverlay == null)
                _botOverlay = gameObject.AddComponent<BotDebugOverlay>();
#endif
            if (phase == MatchPhase.Playing)
                _botTeamSense.Tick(Runner);
            else
                _botTeamSense.Reset();

            var matchSeed = unchecked(Seed * 31 + (int)Runner.Tick.Raw);
            for (var seat = 1; seat <= MaxBotSeats; seat++)
            {
                var slot = _botSlots[seat];
                var brain = _botBrains[seat];
                var usable = slot.Present && slot.Owned && slot.Character != null && slot.Character.Object != null && slot.Character.Object.IsValid;
                if (!usable)
                {
                    // Seat lost, handed over or despawned: let the brain go (and make sure the body is not left walking).
                    if (brain != null)
                    {
                        brain.Release();
                        _botBrains[seat] = null;
                    }

                    continue;
                }

                if (brain == null || brain.Character != slot.Character)
                {
                    brain?.Release();
                    brain = new GnomeBotBrain(slot.Character, matchSeed);
                    _botBrains[seat] = brain;
                }

                if (reseed)
                    brain.Reseed(matchSeed);

                if (phase == MatchPhase.Playing)
                    brain.Tick(Runner, Runner.DeltaTime, _botTeamSense);
                else
                    brain.Release();
            }

            // Cooperative jobs (B2.2): the coordinator watches them at 5 Hz; outside the match nothing runs.
            _botCoordinator ??= new BotCoordinator(_botBrains, matchSeed);
            _botCoordinator.WatchWeight = _botWatchWeight;
            _botCoordinator.Contract = _botContract;
            _botCoordinator.Carry = _botCarry;
            _botCoordinator.Orders = _botOrders;
            _botCoordinator.MischiefSettings = _botMischief;
            _botCoordinator.Pranks = _botPranks;
            _botCoordinator.SetRecipes(_botRecipes);
            // Intent of the human gnomes (B5.3), read at 5 Hz while Playing.
            _botIntent ??= new BotIntentReader();
            if (phase == MatchPhase.Playing)
                _botIntent.Tick(Runner, this, _botTeamSense, _botBrains);
            else
                _botIntent.Reset();

            if (phase == MatchPhase.Playing)
                _botCoordinator.Tick(Runner, _botTeamSense);
            else
                _botCoordinator.CancelAll(Runner, "phase");
        }

        // Humans that will be gnomes: in the lobby and the countdown every human but the future camper (all of them with a bot camper);
        // afterwards everybody connected but the camper. Derived from the active players, so a human that is being respawned still counts.
        private int CountHumanGnomes(MatchPhase phase)
        {
            var count = 0;
            if (phase == MatchPhase.Waiting || phase == MatchPhase.Countdown)
            {
                foreach (var _ in Runner.ActivePlayers)
                    count++;

                return Mathf.Max(0, count - (_botCamper ? 0 : 1));
            }

            var camper = CurrentCamper;
            foreach (var player in Runner.ActivePlayers)
            {
                if (player != camper)
                    count++;
            }

            return count;
        }

        // Refreshes _botSlots from PlayerCharacter.All (no allocations) and returns how many seats are taken.
        private int RefreshBotSlots()
        {
            for (var seat = 1; seat <= MaxBotSeats; seat++)
            {
                _botSlots[seat].Present = false;
                _botSlots[seat].Owned = false;
            }

            PlayerCharacter duplicate = null;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character == null || character.Runner != Runner || !character.IsBot || character.Role != PlayerRole.Gnome)
                    continue;

                int seat = character.BotSeat;
                if (seat < 1 || seat > MaxBotSeats)
                    continue;

                ref var slot = ref _botSlots[seat];
                if (slot.Present && slot.Character != character)
                {
                    // Two bots in one seat (e.g. a spawn that raced a migration): the second one goes.
                    if (character.HasStateAuthority)
                        duplicate = character;
                    continue;
                }

                if (slot.Character != character)
                {
                    slot.Character = character;
                    slot.Movement = character.GetComponent<PlayerMovement>();
                    slot.Stone = character.GetComponent<Petrifiable>();
                    slot.Capture = character.GetComponent<GnomeCapture>();
                    slot.Stack = character.GetComponent<GnomeStack>();
                    slot.Interactor = character.GetComponent<PlayerInteractor>();
                }

                slot.Present = true;
                slot.Owned = character.HasStateAuthority;
                slot.Pending = null;
            }

            if (duplicate != null)
                Runner.Despawn(duplicate.Object);

            var taken = 0;
            for (var seat = 1; seat <= MaxBotSeats; seat++)
            {
                if (IsSeatTaken(seat))
                    taken++;
            }

            return taken;
        }

        private bool IsSeatTaken(int seat)
        {
            var slot = _botSlots[seat];
            return slot.Present || (slot.Pending != null && slot.Pending.IsValid);
        }

        private int LowestFreeSeat()
        {
            for (var seat = 1; seat <= MaxBotSeats; seat++)
            {
                if (!IsSeatTaken(seat))
                    return seat;
            }

            return 0;
        }

        // Highest seat whose bot we may despawn and that is free right now (0 when none: the caller waits).
        private int HighestFreeSeat()
        {
            for (var seat = MaxBotSeats; seat >= 1; seat--)
            {
                var slot = _botSlots[seat];
                if (slot.Present && slot.Owned && IsBotFree(slot) && !(_botBrains[seat] != null && _botBrains[seat].InJob))
                    return seat;
            }

            return 0;
        }

        private void CreateBot(int seat, MatchPhase phase)
        {
            if (seat < 1 || seat > MaxBotSeats)
                return;

            var spawner = PlayerSpawner.Instance;
            if (spawner == null)
                return;

            var id = ParticipantId.FromBot((byte)seat);
            // Lobby avatar spot while waiting; during the countdown and the match the bot starts where its gnome would.
            var (position, rotation) = phase == MatchPhase.Waiting ? spawner.GetSpawnPose(id) : spawner.GetMatchSpawnPose(id, PlayerRole.Gnome);
            if (phase == MatchPhase.Playing && spawner.HasGnomeSpawns)
            {
                // In a match the deterministic rank may be taken by a bot that was there first: use the first free gnome point.
                for (var rank = 0; rank < MaxFillRanks; rank++)
                {
                    if (!spawner.TryGetGnomePoseByRank(rank, out var candidate) || IsAnyoneNear(candidate.position, FillClearance))
                    {
                        continue;
                    }

                    (position, rotation) = candidate;
                    break;
                }
            }

            var botName = _botNames != null && seat - 1 < _botNames.Length ? _botNames[seat - 1] : null;
            var botSeat = (byte)seat;

            var spawned = Runner.Spawn(
                _botGnomePrefab,
                position,
                rotation,
                inputAuthority: null,
                onBeforeSpawned: (runner, spawnedObject) =>
                {
                    if (!spawnedObject.TryGetComponent<PlayerCharacter>(out var character))
                        return;

                    character.MarkAsBot(botSeat);
                    character.SetBotName(botName);
                },
                flags: NetworkSpawnFlags.SharedModeStateAuthMasterClient);

            _botSlots[seat].Pending = spawned;
        }

        // Authority only: despawns the bot of a seat with no effects or notices. Its score row stays.
        private void RetireBot(int seat)
        {
            if (seat < 1 || seat > MaxBotSeats)
                return;

            ref var slot = ref _botSlots[seat];
            var character = slot.Character;
            slot.Present = false;
            slot.Character = null;
            slot.Pending = null;
            if (character != null && character.Object != null && character.Object.IsValid && character.HasStateAuthority)
                Runner.Despawn(character.Object);
        }

        private void UpdateFill()
        {
            if (!_fillTimer.IsRunning)
            {
                _fillTimer = TickTimer.CreateFromSeconds(Runner, _fillDelaySeconds);
                return;
            }

            if (!_fillTimer.Expired(Runner))
                return;

            _fillTimer = default;
            CreateBot(LowestFreeSeat(), MatchPhase.Playing);
        }

        // A surplus bot (a human took its place) leaves when it is free and away from every human; after _handoverMaxSeconds as soon as it is free.
        private void UpdateHandover()
        {
            if (!_handoverTimer.IsRunning)
                _handoverTimer = TickTimer.CreateFromSeconds(Runner, _handoverMaxSeconds);

            var overdue = _handoverTimer.Expired(Runner);
            var pick = 0;
            for (var seat = MaxBotSeats; seat >= 1; seat--)
            {
                var slot = _botSlots[seat];
                if (!slot.Present || !slot.Owned || !IsBotFree(slot))
                    continue;

                // A bot in a cooperative job leaves only when overdue.
                if (!overdue && _botBrains[seat] != null && _botBrains[seat].InJob)
                    continue;

                if (!IsNearHuman(slot.Character.transform.position))
                {
                    pick = seat;
                    break;
                }

                if (overdue && pick == 0)
                    pick = seat;
            }

            if (pick == 0)
                return;

            _handoverTimer = default;
            RetireBot(pick);
        }

        // Free: not stone, not carried or caged, not in a tower, not holding an object.
        private static bool IsBotFree(in BotSlot slot)
        {
            if (slot.Stone != null && slot.Stone.IsStone)
                return false;

            if (slot.Capture != null && slot.Capture.IsCaptured)
                return false;

            if (slot.Stack != null && (slot.Stack.IsRiding || slot.Stack.RidersAbove > 0))
                return false;

            return slot.Interactor == null || slot.Interactor.Carried == null;
        }

        private bool IsAnyoneNear(Vector3 position, float distance)
        {
            var limit = distance * distance;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character != null && character.Runner == Runner && (character.transform.position - position).sqrMagnitude < limit)
                    return true;
            }

            return false;
        }

        private bool IsNearHuman(Vector3 position)
        {
            var limit = _handoverSafeDistance * _handoverSafeDistance;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character == null || character.Runner != Runner || character.IsBot)
                    continue;

                if ((character.transform.position - position).sqrMagnitude < limit)
                    return true;
            }

            return false;
        }

        // Once per countdown, on the master (and again if a new master takes over mid-countdown): bots go to their match spawn, as the
        // humans do when they apply their role. PlayerMovement.Teleport touches no camera, so the master's own view is unaffected.
        private void PlaceBotsAtMatchSpawns()
        {
            var spawner = PlayerSpawner.Instance;
            if (spawner == null)
                return;

            for (var seat = 1; seat <= MaxBotSeats; seat++)
            {
                var slot = _botSlots[seat];
                if (!slot.Present || !slot.Owned || slot.Movement == null)
                    continue;

                var (position, rotation) = spawner.GetMatchSpawnPose(ParticipantId.FromBot((byte)seat), PlayerRole.Gnome);
                slot.Movement.Teleport(position, rotation);
            }
        }

        // Authority, at the start of a countdown with a bot camper: the scene may have none (AlturasRed), so the master spawns one at
        // the camper's spawn point. A master object: it migrates with the master; late joiners get it like any networked object.
        private void EnsureBotCamper()
        {
            if (!_botCamper || BetterTogether.Bot.CampistaBot.Instance != null || _botCamperPrefab == null)
                return;

            var spawner = PlayerSpawner.Instance;
            var pose = spawner != null ? spawner.GetMatchSpawnPose(default, PlayerRole.Camper) : (Vector3.zero, Quaternion.identity);
            Runner.Spawn(_botCamperPrefab, pose.Item1, pose.Item2, inputAuthority: null, flags: NetworkSpawnFlags.SharedModeStateAuthMasterClient);
        }
    }
}
