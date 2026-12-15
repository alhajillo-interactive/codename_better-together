using BetterTogether.Interaction;
using BetterTogether.Localization;
using BetterTogether.Match;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Repair
{
    /// <summary>The engine track of the repair, in order.</summary>
    public enum RepairStep : byte
    {
        RemoveEngine,
        Oil,
        MountEngine,
        Start,
        Leave,
        Gone,
    }

    /// <summary>
    /// The camper's goal (Docs/diseno-partida.md §4): take the engine out, pour oil on the bench, put it back, inflate the four tyres,
    /// start the car and drive away. Each wait sends the camper away (fetch oil, fetch the pump) and each step has a pressure: leaving
    /// it alone too long costs progress, never the match (the engine seizes, the oil leaks, the car stalls, a tyre over-inflates and pops).
    /// <para>
    /// Master client object. Only the state authority writes the replicated state, in <see cref="FixedUpdateNetwork"/> and in the RPCs;
    /// a camper's step is <see cref="RequestAct"/> → RPC → validated with the same <see cref="CanAct"/> the prompt shows. Waits and
    /// pressures are <see cref="TickTimer"/>s, so nothing changes every tick. Late joiner: reads the step, timers and tyre mask and the
    /// view snaps to them. Master migration: everything is replicated, the new master just keeps ticking the timers. The camper leaving:
    /// the state stays where it was for whoever plays the camper next (a new match resets it, <see cref="IMatchResettable"/>).
    /// </para>
    /// </summary>
    public sealed class CarRepair : NetworkBehaviour, IPinSpot, IMatchResettable
    {
        public const int TyreCount = 4;
        private const byte AllTyres = (1 << TyreCount) - 1;

        [Header("Places")]
        [Tooltip("The hood: take the engine out.")]
        [SerializeField] private RepairSpot _hood;
        [Tooltip("The work bench: pour the oil, put the engine back.")]
        [SerializeField] private RepairSpot _bench;
        [Tooltip("The driver's door: start the car and leave.")]
        [SerializeField] private RepairSpot _door;
        [Tooltip("The four tyres, in tyre index order.")]
        [SerializeField] private RepairSpot[] _tyres = new RepairSpot[TyreCount];
        [Tooltip("The exhaust on the roof snorkel (trap T2).")]
        [SerializeField] private RepairSpot _exhaust;
        [Tooltip("Where the pump rests while it inflates each tyre, in tyre index order.")]
        [SerializeField] private Transform[] _pumpPoints = new Transform[TyreCount];

        [Header("Items")]
        [Tooltip("The oil drum (scene Carryable with RepairItem Oil). It goes back to the tent each time it is poured.")]
        [SerializeField] private Carryable _oil;
        [Tooltip("The air pump (scene Carryable with RepairItem Pump).")]
        [SerializeField] private Carryable _pump;
        [Tooltip("The spare tyre (scene Carryable with RepairItem SpareTyre), for a tyre burst by a thistle.")]
        [SerializeField] private Carryable _spare;
        [Tooltip("The gnomes' ingredients, in TrapKind order: honey jar, pine cone, thistle (scene Carryables with RepairItem).")]
        [SerializeField] private Carryable[] _ingredients = new Carryable[3];

        [Header("Traps (Docs/diseno-partida.md §6)")]
        [SerializeField, Min(0.2f), Tooltip("Hold for a gnome to plant a trap (it makes noise all along).")] private float _holdPlant = 3.5f;
        [SerializeField, Min(0.2f), Tooltip("Hold for the camper to remove a trap he spotted.")] private float _holdClean = 2f;
        [SerializeField, Min(0.2f), Tooltip("Hold for the camper to unplug the exhaust after the cone blew.")] private float _holdUnclog = 4f;
        [SerializeField, Min(0.2f), Tooltip("Hold for the camper to put the spare tyre on.")] private float _holdChange = 5f;
        [SerializeField, Min(0f), Tooltip("A gnome planting in the exhaust must stand this high at least (m above the ground under the car): a tower.")] private float _exhaustMinFeet = 0.35f;
        [SerializeField, Min(0f), Tooltip("Seconds the bees chase the camper after the honey blows (he loses them in water).")] private float _swarmSeconds = 15f;
        [SerializeField, Range(0.1f, 1f), Tooltip("Speed of the camper while the swarm chases him.")] private float _swarmSpeed = 0.6f;
        [SerializeField, Min(0f), Tooltip("Seconds the camper's face stays black with soot after the cone blows.")] private float _sootSeconds = 8f;
        [SerializeField, Min(1f), Tooltip("An ingredient dropped away from its source goes back after this many seconds.")] private float _ingredientReturn = 20f;

        [Header("Molestias (Docs/diseno-partida.md §6): no Disaster, they cost the camper time")]
        [SerializeField, Min(0.2f), Tooltip("Hold for a gnome to open the valve of the tyre being inflated (it loses its progress).")] private float _holdDeflate = 1.5f;
        [SerializeField, Min(0.2f), Tooltip("Hold for a gnome to honk the horn (a false alarm).")] private float _holdHorn = 0.8f;
        [SerializeField, Min(0f), Tooltip("Seconds between two honks.")] private float _hornCooldown = 10f;
        [SerializeField, Range(0.1f, 1f), Tooltip("Speed of the camper without his trousers, until he gets them back.")] private float _noPantsSpeed = 0.8f;
        [Tooltip("The camper's trousers (scene Carryable with RepairItem Pants): hidden until a bullet gnome knocks him down.")]
        [SerializeField] private Carryable _pants;

        [Header("Hold times (s)")]
        [SerializeField, Min(0.2f), Tooltip("Hold to take the engine out.")] private float _holdRemove = 4f;
        [SerializeField, Min(0.2f), Tooltip("Hold to pour the oil.")] private float _holdPour = 3f;
        [SerializeField, Min(0.2f), Tooltip("Hold to free a seized engine.")] private float _holdUnseize = 3f;
        [SerializeField, Min(0.2f), Tooltip("Hold to put the engine back.")] private float _holdMount = 5f;
        [SerializeField, Min(0.2f), Tooltip("Hold to start the car.")] private float _holdStart = 2f;
        [SerializeField, Min(0.2f), Tooltip("Hold to hook the pump to a tyre.")] private float _holdPump = 1.5f;
        [SerializeField, Min(0.2f), Tooltip("Hold to get in and drive away.")] private float _holdLeave = 2f;

        [Header("Waits (s)")]
        [SerializeField, Min(0f), Tooltip("The engine cools on the bench before it takes oil.")] private float _coolSeconds = 40f;
        [SerializeField, Min(0f), Tooltip("The oil settles before the engine goes back in.")] private float _settleSeconds = 30f;
        [SerializeField, Min(0f), Tooltip("The engine warms up before the car can leave.")] private float _warmSeconds = 30f;
        [SerializeField, Min(1f), Tooltip("Seconds the pump needs for one tyre.")] private float _inflateSeconds = 15f;
        [SerializeField, Min(0f), Tooltip("Seconds of the departure (the car drives away; the match ends after it).")] private float _departSeconds = 5f;

        [Header("Pressures (s after the wait ends)")]
        [SerializeField, Min(1f), Tooltip("Cooled engine left without oil this long seizes: one more hold at the bench to free it.")] private float _seizeAfter = 90f;
        [SerializeField, Min(1f), Tooltip("Settled oil left this long with the engine out leaks: another drum of oil.")] private float _leakAfter = 90f;
        [SerializeField, Min(1f), Tooltip("Warm engine left this long without leaving stalls: start the car again.")] private float _stallAfter = 45f;
        [SerializeField, Min(1f), Tooltip("Pump left on an inflated tyre this long over-inflates it and it pops: inflate it again.")] private float _popAfter = 20f;
        [SerializeField, Min(1f), Tooltip("The HUD warns about a pressure when this many seconds are left.")] private float _warnSeconds = 25f;

        [Header("Reach")]
        [SerializeField, Min(0.5f), Tooltip("Farthest the camper's feet can be from a spot (m).")] private float _reach = 2.6f;
        [SerializeField, Min(0f), Tooltip("Extra reach the authority allows (m): it sees a remote camper slightly behind.")] private float _authoritySlack = 0.6f;

        [Networked] private RepairStep StepValue { get; set; }
        [Networked] private TickTimer WaitTimer { get; set; }
        [Networked] private TickTimer PressureTimer { get; set; }
        [Networked] private NetworkBool Seized { get; set; }
        [Networked] private byte TyreMask { get; set; }
        [Networked] private sbyte PumpTyre { get; set; }
        [Networked] private TickTimer PumpTimer { get; set; }
        [Networked] private TickTimer PopTimer { get; set; }
        [Networked] private TickTimer DepartTimer { get; set; }
        [Networked] private byte PopCount { get; set; }
        [Networked] private byte LeakCount { get; set; }
        [Networked] private byte StallCount { get; set; }
        [Networked] private byte DisasterCount { get; set; }
        // Traps: which are armed (bit per TrapKind), on which tyre the thistle is, a tyre burst by it, the clogged exhaust.
        [Networked] private byte ArmedMask { get; set; }
        // Tyre index + 1, 0 = none (a fresh object is 0, so no master has to initialise it).
        [Networked] private byte ThistleSlot { get; set; }
        [Networked] private byte FlatSlot { get; set; }
        [Networked] private NetworkBool Clogged { get; set; }
        [Networked] private TickTimer SwarmTimer { get; set; }
        [Networked] private TickTimer SootTimer { get; set; }
        // Presentation of a disaster: which trap blew last, and a sequence that changes on every blast.
        [Networked] private TrapKind LastBurst { get; set; }
        [Networked] private byte BurstSeq { get; set; }
        // Molestias: presentation sequences (hiss, honk), the horn's cooldown and the trousers.
        [Networked] private byte HissSeq { get; set; }
        [Networked] private byte HonkSeq { get; set; }
        [Networked] private TickTimer HornTimer { get; set; }
        [Networked] private NetworkBool PantsOff { get; set; }

        // Master only: an ingredient someone carried and then left lying around goes back to its source after a while.
        private readonly bool[] _ingredientTouched = new bool[3];
        private readonly float[] _ingredientRestSince = new float[3];

        private bool _isSpawned;

        /// <summary>The spawned repair of the match, or null (a level without the car repair).</summary>
        public static CarRepair Current { get; private set; }

        public bool IsReady => _isSpawned;
        public RepairStep Step => _isSpawned ? StepValue : RepairStep.RemoveEngine;
        public bool IsSeized => _isSpawned && Seized;
        public byte Tyres => _isSpawned ? TyreMask : (byte)0;
        public bool AllTyresInflated => Tyres == AllTyres;
        public int InflatingTyre => _isSpawned ? PumpTyre : -1;
        public byte Pops => _isSpawned ? PopCount : (byte)0;
        public byte Leaks => _isSpawned ? LeakCount : (byte)0;
        public byte Stalls => _isSpawned ? StallCount : (byte)0;

        /// <summary>Disasters the gnomes have set off (3 win the match). Phase 3 of the design fills it.</summary>
        public int Disasters => _isSpawned ? DisasterCount : 0;

        /// <summary>True once the car has driven away (the camper wins).</summary>
        public bool HasLeft => _isSpawned && StepValue == RepairStep.Gone && DepartTimer.Expired(Runner);

        /// <summary>Only the camper takes the pump off a tyre: gnomes sabotage with traps, not by unplugging the pump.</summary>
        public bool AllowsTakeFromPinBy(PlayerRole role) => role == PlayerRole.Camper;

        /// <summary>Seconds the departure lasts.</summary>
        public float DepartSeconds => _departSeconds;

        /// <summary>0 to 1: how far the departure is, from the replicated timer (late joiners see the same moment).</summary>
        public float DepartProgress01 => _isSpawned && StepValue == RepairStep.Gone
            ? 1f - Mathf.Clamp01((DepartTimer.RemainingTime(Runner) ?? 0f) / Mathf.Max(0.01f, _departSeconds))
            : 0f;

        /// <summary>True while the car is driving away.</summary>
        public bool IsDeparting => _isSpawned && StepValue == RepairStep.Gone;

        /// <summary>True while the current wait (cooling, settling, warming) runs.</summary>
        public bool IsWaiting => _isSpawned && WaitTimer.IsRunning && !WaitTimer.Expired(Runner);

        public float WaitRemaining => _isSpawned ? WaitTimer.RemainingTime(Runner) ?? 0f : 0f;

        /// <summary>Total seconds of the current wait, for a progress bar.</summary>
        public float WaitTotal => Step switch
        {
            RepairStep.Oil => _coolSeconds,
            RepairStep.MountEngine => _settleSeconds,
            RepairStep.Leave => _warmSeconds,
            _ => 1f,
        };

        /// <summary>Seconds of inflation left on the tyre the pump is on (0 when none).</summary>
        public float InflateRemaining => _isSpawned && PumpTyre >= 0 ? PumpTimer.RemainingTime(Runner) ?? 0f : 0f;
        public float InflateSeconds => _inflateSeconds;

        public bool IsArmed(TrapKind trap) => _isSpawned && (ArmedMask & (1 << (int)trap)) != 0;
        public int ThistleTyreIndex => _isSpawned ? ThistleSlot - 1 : -1;
        public int FlatTyreIndex => _isSpawned ? FlatSlot - 1 : -1;
        public bool IsClogged => _isSpawned && Clogged;
        public bool SwarmActive => _isSpawned && SwarmTimer.IsRunning && !SwarmTimer.Expired(Runner);
        public float SootRemaining => _isSpawned && SootTimer.IsRunning ? SootTimer.RemainingTime(Runner) ?? 0f : 0f;
        public float SootSeconds => _sootSeconds;
        public TrapKind LastBurstKind => _isSpawned ? LastBurst : TrapKind.Honey;
        public byte Bursts => _isSpawned ? BurstSeq : (byte)0;
        public Carryable GetIngredient(TrapKind trap) => _ingredients != null && (int)trap < _ingredients.Length ? _ingredients[(int)trap] : null;
        public Carryable SpareItem => _spare;
        public RepairSpot Exhaust => _exhaust;

        /// <summary>Speed factor for a player: the camper runs slower while the bees chase him (read by his own movement).</summary>
        public float SpeedFactorFor(PlayerRole role) =>
            role != PlayerRole.Camper ? 1f : (SwarmActive ? _swarmSpeed : 1f) * (NoPants ? _noPantsSpeed : 1f);

        public byte Hisses => _isSpawned ? HissSeq : (byte)0;
        public byte Honks => _isSpawned ? HonkSeq : (byte)0;
        public bool NoPants => _isSpawned && PantsOff;
        public Carryable PantsItem => _pants;

        /// <summary>Whether a trap can be planted now (its window, Docs/diseno-partida.md §6), whatever the gnome holds.</summary>
        public bool WindowOpen(TrapKind trap)
        {
            if (!_isSpawned || IsArmed(trap))
                return false;

            return trap switch
            {
                TrapKind.Honey => StepValue == RepairStep.RemoveEngine || StepValue == RepairStep.Oil,
                TrapKind.Cone => StepValue <= RepairStep.MountEngine && !Clogged,
                _ => StepValue == RepairStep.Start || StepValue == RepairStep.Leave,
            };
        }

        /// <summary>Where the engine is now (the honey goes with it): the hood while it is in the car, the bench while it is out.</summary>
        public RepairSpot EngineSpot => StepValue == RepairStep.Oil || StepValue == RepairStep.MountEngine ? _bench : _hood;

        public RepairSpot Hood => _hood;
        public RepairSpot Bench => _bench;
        public RepairSpot Door => _door;
        public RepairSpot GetTyre(int index) => _tyres[index];
        public Carryable OilItem => _oil;
        public Carryable PumpItem => _pump;

        /// <summary>0 to 1: how much of the repair is done (engine track and tyres), for the sky and the HUD.</summary>
        public float Progress01
        {
            get
            {
                if (!_isSpawned)
                    return 0f;

                var done = (int)StepValue;
                for (var i = 0; i < TyreCount; i++)
                    if ((TyreMask & (1 << i)) != 0)
                        done++;
                return Mathf.Clamp01(done / (float)((int)RepairStep.Gone + TyreCount));
            }
        }

        /// <summary>Editor builder hook.</summary>
        public void ConfigurePants(Carryable pants) => _pants = pants;

        public void ConfigureTraps(RepairSpot exhaust, Carryable spare, Carryable[] ingredients)
        {
            _exhaust = exhaust;
            _spare = spare;
            _ingredients = ingredients;
        }

        public void Configure(RepairSpot hood, RepairSpot bench, RepairSpot door, RepairSpot[] tyres, Transform[] pumpPoints, Carryable oil, Carryable pump)
        {
            _hood = hood;
            _bench = bench;
            _door = door;
            _tyres = tyres;
            _pumpPoints = pumpPoints;
            _oil = oil;
            _pump = pump;
        }

        public override void Spawned()
        {
            _isSpawned = true;
            Current = this;
            if (HasStateAuthority && StepValue == RepairStep.RemoveEngine && !WaitTimer.IsRunning)
                PumpTyre = -1;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _isSpawned = false;
            if (Current == this)
                Current = null;
        }

        public Transform GetPinPoint(int slot) => _pumpPoints[Mathf.Clamp(slot, 0, TyreCount - 1)];

        /// <summary>Authority only (called by the match manager at every match start).</summary>
        public void ResetForMatch()
        {
            StepValue = RepairStep.RemoveEngine;
            WaitTimer = default;
            PressureTimer = default;
            Seized = false;
            TyreMask = 0;
            PumpTyre = -1;
            PumpTimer = default;
            PopTimer = default;
            DepartTimer = default;
            PopCount = 0;
            LeakCount = 0;
            StallCount = 0;
            DisasterCount = 0;
            ArmedMask = 0;
            ThistleSlot = 0;
            FlatSlot = 0;
            Clogged = false;
            SwarmTimer = default;
            SootTimer = default;
            HornTimer = default;
            PantsOff = false;
            for (var i = 0; i < _ingredientTouched.Length; i++)
                _ingredientTouched[i] = false;
        }

        #region Rules (mirror predicate)

        /// <summary>
        /// Whether <paramref name="interactor"/> can do what <paramref name="spot"/> offers right now. The client uses it for the prompt
        /// (slack 0) and the master to validate (with its slack): the same rule on both sides.
        /// </summary>
        public bool CanAct(PlayerInteractor interactor, RepairSpot spot, float slack)
        {
            if (interactor == null)
                return false;

            return CanActAt(interactor.Role, interactor.transform.position, interactor.Carried, spot, slack);
        }

        // The rule itself, for whoever stands at this position with this item in hand (a player or the bot camper).
        private bool CanActAt(PlayerRole role, Vector3 position, Carryable carried, RepairSpot spot, float slack)
        {
            if (!_isSpawned || spot == null || !MatchManager.AllowsInteraction)
                return false;

            var offset = position - spot.Position;
            offset.y = 0f;
            var reach = _reach + slack;
            if (offset.sqrMagnitude > reach * reach)
                return false;

            if (role == PlayerRole.Gnome)
                return carried == null ? MolestOn(spot) != Molest.None : CanPlant(position, carried, spot, slack);
            if (role != PlayerRole.Camper)
                return false;

            // A trap he can see on this spot comes first: removing it (or fixing what it broke).
            if (CleanupOn(spot) != Cleanup.None)
                return CleanupAllowed(spot, carried);

            switch (spot.Kind)
            {
                case RepairSpotKind.Hood:
                    return StepValue == RepairStep.RemoveEngine && carried == null;
                case RepairSpotKind.Bench:
                    if (StepValue == RepairStep.Oil)
                        return Seized || (IsItem(carried, RepairItemKind.Oil) && !IsWaiting);
                    return StepValue == RepairStep.MountEngine && !IsWaiting && carried == null;
                case RepairSpotKind.Door:
                    if (carried != null || Clogged || FlatSlot != 0)
                        return false;
                    if (StepValue == RepairStep.Start)
                        return TyreMask == AllTyres;
                    return StepValue == RepairStep.Leave && !IsWaiting && TyreMask == AllTyres;
                case RepairSpotKind.Tyre:
                    var bit = 1 << spot.Index;
                    return (TyreMask & bit) == 0 && PumpTyre != spot.Index && IsItem(carried, RepairItemKind.Pump) && StepValue < RepairStep.Gone;
            }

            return false;
        }

        private enum Molest : byte { None, Deflate, Honk }

        // What an empty-handed gnome can do on this spot: open the valve of the tyre being inflated, honk the horn.
        private Molest MolestOn(RepairSpot spot)
        {
            if (StepValue == RepairStep.Gone)
                return Molest.None;

            if (spot.Kind == RepairSpotKind.Tyre && PumpTyre == spot.Index && (TyreMask & (1 << spot.Index)) == 0 && PumpTimer.IsRunning)
                return Molest.Deflate;

            if (spot.Kind == RepairSpotKind.Door && (!HornTimer.IsRunning || HornTimer.Expired(Runner)))
                return Molest.Honk;

            return Molest.None;
        }

        private enum Cleanup : byte { None, Honey, Cone, Thistle, Unclog, ChangeTyre }

        // What the camper fixes on this spot before anything else: a trap whose clue he can see, or what a disaster broke.
        private Cleanup CleanupOn(RepairSpot spot)
        {
            if (StepValue == RepairStep.Gone)
                return Cleanup.None;

            switch (spot.Kind)
            {
                case RepairSpotKind.Hood:
                case RepairSpotKind.Bench:
                    return IsArmed(TrapKind.Honey) && spot == EngineSpot ? Cleanup.Honey : Cleanup.None;
                case RepairSpotKind.Exhaust:
                    if (Clogged)
                        return Cleanup.Unclog;
                    return IsArmed(TrapKind.Cone) ? Cleanup.Cone : Cleanup.None;
                case RepairSpotKind.Tyre:
                    if (FlatSlot == spot.Index + 1)
                        return Cleanup.ChangeTyre;
                    return IsArmed(TrapKind.Thistle) && ThistleSlot == spot.Index + 1 ? Cleanup.Thistle : Cleanup.None;
            }

            return Cleanup.None;
        }

        private bool CleanupAllowed(RepairSpot spot, Carryable carried) =>
            CleanupOn(spot) == Cleanup.ChangeTyre ? IsItem(carried, RepairItemKind.SpareTyre) : true;

        // A gnome plants the ingredient it carries on the spot of its trap, inside the trap's window.
        private bool CanPlant(Vector3 position, Carryable carried, RepairSpot spot, float slack)
        {
            if (carried == null || !carried.TryGetComponent<RepairItem>(out var item))
                return false;

            switch (item.Kind)
            {
                case RepairItemKind.Honey:
                    return (spot.Kind == RepairSpotKind.Hood || spot.Kind == RepairSpotKind.Bench) && spot == EngineSpot && WindowOpen(TrapKind.Honey);
                case RepairItemKind.Cone:
                    // From a tower: the planter's feet well above the ground under the car.
                    return spot.Kind == RepairSpotKind.Exhaust && WindowOpen(TrapKind.Cone) && position.y >= transform.position.y + _exhaustMinFeet - slack;
                case RepairItemKind.Thistle:
                    return spot.Kind == RepairSpotKind.Tyre && WindowOpen(TrapKind.Thistle) && FlatSlot != spot.Index + 1;
            }

            return false;
        }

        public float HoldTimeFor(PlayerInteractor interactor, RepairSpot spot)
        {
            if (interactor != null && interactor.Role == PlayerRole.Gnome)
                return interactor.Carried != null ? _holdPlant : MolestOn(spot) == Molest.Honk ? _holdHorn : _holdDeflate;

            return CleanupOn(spot) switch
            {
                Cleanup.None => StepHoldTime(spot),
                Cleanup.Unclog => _holdUnclog,
                Cleanup.ChangeTyre => _holdChange,
                _ => _holdClean,
            };
        }

        private float StepHoldTime(RepairSpot spot) => spot.Kind switch
        {
            RepairSpotKind.Hood => _holdRemove,
            RepairSpotKind.Bench => StepValue == RepairStep.Oil ? (Seized ? _holdUnseize : _holdPour) : _holdMount,
            RepairSpotKind.Door => StepValue == RepairStep.Start ? _holdStart : _holdLeave,
            _ => _holdPump,
        };

        /// <summary>The prompt of a spot for this player; empty for gnomes (they see nothing to do here yet).</summary>
        public string PromptFor(PlayerInteractor interactor, RepairSpot spot)
        {
            if (!_isSpawned || interactor == null)
                return string.Empty;

            if (interactor.Role == PlayerRole.Gnome)
            {
                if (interactor.Carried != null)
                    return PlantPrompt(interactor.Carried, spot);

                return MolestOn(spot) switch
                {
                    Molest.Deflate => Loc.FromSpanish("Abrir la válvula"),
                    Molest.Honk => Loc.FromSpanish("Tocar la bocina"),
                    _ => string.Empty,
                };
            }
            if (interactor.Role != PlayerRole.Camper)
                return string.Empty;

            switch (CleanupOn(spot))
            {
                case Cleanup.Honey: return Loc.FromSpanish("Quitar la miel");
                case Cleanup.Cone: return Loc.FromSpanish("Quitar la piña");
                case Cleanup.Thistle: return Loc.FromSpanish("Quitar el cardo");
                case Cleanup.Unclog: return Loc.FromSpanish("Destapar el escape");
                case Cleanup.ChangeTyre:
                    return IsItem(interactor.Carried, RepairItemKind.SpareTyre) ? Loc.FromSpanish("Cambiar la llanta") : Loc.FromSpanish("Falta la llanta de repuesto");
            }

            switch (spot.Kind)
            {
                case RepairSpotKind.Exhaust:
                    return string.Empty;
                case RepairSpotKind.Hood:
                    if (StepValue != RepairStep.RemoveEngine)
                        return string.Empty;
                    return interactor.Carried == null ? Loc.FromSpanish("Sacar el motor") : Loc.FromSpanish("Suelta lo que llevas");
                case RepairSpotKind.Bench:
                    if (StepValue == RepairStep.Oil)
                    {
                        if (Seized)
                            return Loc.FromSpanish("Desatascar el motor");
                        if (IsWaiting)
                            return Loc.FromSpanish("El motor se está enfriando");
                        return IsItem(interactor.Carried, RepairItemKind.Oil) ? Loc.FromSpanish("Echar aceite") : Loc.FromSpanish("Falta el aceite");
                    }

                    if (StepValue == RepairStep.MountEngine)
                    {
                        if (IsWaiting)
                            return Loc.FromSpanish("El aceite se está asentando");
                        return interactor.Carried == null ? Loc.FromSpanish("Montar el motor") : Loc.FromSpanish("Suelta lo que llevas");
                    }
                    return string.Empty;
                case RepairSpotKind.Door:
                    if (Clogged && StepValue == RepairStep.Start)
                        return Loc.FromSpanish("El escape está tapado");
                    if (FlatSlot != 0 && (StepValue == RepairStep.Start || StepValue == RepairStep.Leave))
                        return Loc.FromSpanish("Hay una llanta reventada");
                    if (interactor.Carried != null && (StepValue == RepairStep.Start || StepValue == RepairStep.Leave))
                        return Loc.FromSpanish("Suelta lo que llevas");
                    if (StepValue == RepairStep.Start)
                        return TyreMask == AllTyres ? Loc.FromSpanish("Arrancar") : Loc.FromSpanish("Faltan llantas por inflar");
                    if (StepValue == RepairStep.Leave)
                    {
                        if (IsWaiting)
                            return Loc.FromSpanish("El motor se está calentando");
                        return TyreMask == AllTyres ? Loc.FromSpanish("Salir del bosque") : Loc.FromSpanish("Faltan llantas por inflar");
                    }
                    return string.Empty;
                default:
                    var bit = 1 << spot.Index;
                    if ((TyreMask & bit) != 0)
                        return Loc.FromSpanish("Llanta inflada");
                    if (PumpTyre == spot.Index)
                        return Loc.FromSpanish("Inflando…");
                    return IsItem(interactor.Carried, RepairItemKind.Pump) ? Loc.FromSpanish("Inflar llanta") : Loc.FromSpanish("Falta la bomba");
            }
        }

        private string PlantPrompt(Carryable carried, RepairSpot spot)
        {
            if (carried == null || !carried.TryGetComponent<RepairItem>(out var item))
                return string.Empty;

            return item.Kind switch
            {
                RepairItemKind.Honey when (spot.Kind == RepairSpotKind.Hood || spot.Kind == RepairSpotKind.Bench) && spot == EngineSpot =>
                    WindowOpen(TrapKind.Honey) ? Loc.FromSpanish("Echar miel al motor") : Loc.FromSpanish("Ahora no: la miel ya está o no es su momento"),
                RepairItemKind.Cone when spot.Kind == RepairSpotKind.Exhaust =>
                    WindowOpen(TrapKind.Cone) ? Loc.FromSpanish("Meter la piña en el escape") : Loc.FromSpanish("Ahora no: el escape está caliente"),
                RepairItemKind.Thistle when spot.Kind == RepairSpotKind.Tyre =>
                    WindowOpen(TrapKind.Thistle) ? Loc.FromSpanish("Poner el cardo bajo la llanta") : Loc.FromSpanish("Ahora no: espera a que arranque"),
                _ => string.Empty,
            };
        }

        public static bool IsItem(Carryable carried, RepairItemKind kind) =>
            carried != null && carried.TryGetComponent<RepairItem>(out var item) && item.Kind == kind;

        #endregion

        #region Requests

        /// <summary>The camper finished holding the key on <paramref name="spot"/>: asks the master to do it.</summary>
        public void RequestAct(PlayerInteractor interactor, RepairSpot spot)
        {
            if (!_isSpawned || interactor == null || spot == null)
                return;

            // The state the camper saw when the hold ended: the master refuses the request if a pressure changed it meanwhile
            // (e.g. the car stalled while "Salir del bosque" was held), instead of applying another action.
            RPC_Act(interactor.Id, (byte)spot.Kind, (byte)spot.Index, (byte)StepValue, Seized);

            // The pump starts flying to the tyre at once; the authority still decides.
            if (spot.Kind == RepairSpotKind.Tyre && !HasStateAuthority && interactor.Carried == _pump && _pump != null)
                _pump.PredictPin(this, spot.Index);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_Act(NetworkBehaviourId interactorId, byte kind, byte index, byte seenStep, NetworkBool seenSeized, RpcInfo info = default)
        {
            if (seenStep != (byte)StepValue || (bool)seenSeized != (bool)Seized)
                return;

            var spot = FindSpot((RepairSpotKind)kind, index);
            if (spot == null || !Runner.TryFindBehaviour(interactorId, out PlayerInteractor who) || !CanAct(who, spot, _authoritySlack))
                return;

            // Only the camper's own peer may act for it. A call made on this very peer carries no remote source.
            var owner = who.Object.StateAuthority;
            if (info.Source != owner && !(info.Source == PlayerRef.None && Runner.LocalPlayer == owner))
                return;

            Apply(spot, who.Carried, who.Role);
        }

        /// <summary>
        /// Master only: the bot camper (a master-client object with no PlayerInteractor) acts on <paramref name="spot"/> from
        /// <paramref name="position"/> holding <paramref name="held"/>. Same rule and same result as a player's request.
        /// </summary>
        public bool BotAct(Vector3 position, Carryable held, RepairSpot spot)
        {
            if (!_isSpawned || !HasStateAuthority || !CanActAt(PlayerRole.Camper, position, held, spot, _authoritySlack))
                return false;

            Apply(spot, held, PlayerRole.Camper);
            return true;
        }

        /// <summary>Master only: would <see cref="BotAct"/> succeed now? (Lets the bot wait at the spot instead of guessing.)</summary>
        public bool BotCanAct(Vector3 position, Carryable held, RepairSpot spot) =>
            _isSpawned && HasStateAuthority && CanActAt(PlayerRole.Camper, position, held, spot, _authoritySlack);

        /// <summary>Master only, for the bot camper: the hold time of what the spot offers him now.</summary>
        public float BotHoldTime(RepairSpot spot) => HoldTimeFor(null, spot);

        // Authority: the effect of an accepted action. `carried` is what the camper (or bot) holds.
        private void Apply(RepairSpot spot, Carryable carried, PlayerRole role)
        {
            if (role == PlayerRole.Gnome)
            {
                if (carried != null)
                {
                    Plant(spot, carried);
                    return;
                }

                switch (MolestOn(spot))
                {
                    case Molest.Deflate:
                        // The air goes out: the tyre starts again from flat (the pump stays on it, inflating).
                        PumpTimer = TickTimer.CreateFromSeconds(Runner, _inflateSeconds);
                        HissSeq++;
                        break;
                    case Molest.Honk:
                        HornTimer = TickTimer.CreateFromSeconds(Runner, _hornCooldown);
                        HonkSeq++;
                        break;
                }

                return;
            }

            switch (CleanupOn(spot))
            {
                case Cleanup.Honey:
                    Disarm(TrapKind.Honey);
                    return;
                case Cleanup.Cone:
                    Disarm(TrapKind.Cone);
                    return;
                case Cleanup.Thistle:
                    Disarm(TrapKind.Thistle);
                    return;
                case Cleanup.Unclog:
                    Clogged = false;
                    return;
                case Cleanup.ChangeTyre:
                    UseUp(carried);
                    TyreMask |= (byte)(1 << spot.Index);
                    FlatSlot = 0;
                    return;
            }

            switch (spot.Kind)
            {
                case RepairSpotKind.Hood:
                    StepValue = RepairStep.Oil;
                    WaitTimer = TickTimer.CreateFromSeconds(Runner, _coolSeconds);
                    PressureTimer = TickTimer.CreateFromSeconds(Runner, _coolSeconds + _seizeAfter);
                    break;
                case RepairSpotKind.Bench when StepValue == RepairStep.Oil && Seized:
                    Seized = false;
                    PressureTimer = TickTimer.CreateFromSeconds(Runner, _seizeAfter);
                    break;
                case RepairSpotKind.Bench when StepValue == RepairStep.Oil:
                    // The drum is used up: it goes back to the tent for the next time.
                    UseUp(carried);
                    StepValue = RepairStep.MountEngine;
                    WaitTimer = TickTimer.CreateFromSeconds(Runner, _settleSeconds);
                    PressureTimer = TickTimer.CreateFromSeconds(Runner, _settleSeconds + _leakAfter);
                    break;
                case RepairSpotKind.Bench:
                    StepValue = RepairStep.Start;
                    WaitTimer = default;
                    PressureTimer = default;
                    break;
                case RepairSpotKind.Door when StepValue == RepairStep.Start && IsArmed(TrapKind.Cone):
                    // T2: the plugged exhaust blows backwards. The car does not start; the exhaust must be unplugged.
                    Disarm(TrapKind.Cone);
                    Clogged = true;
                    SootTimer = TickTimer.CreateFromSeconds(Runner, _sootSeconds);
                    Burst(TrapKind.Cone);
                    break;
                case RepairSpotKind.Door when StepValue == RepairStep.Start && IsArmed(TrapKind.Honey):
                    // T1: the engine spits honey and the bees chase the camper. Empty it on the bench and oil it again.
                    Disarm(TrapKind.Honey);
                    SwarmTimer = TickTimer.CreateFromSeconds(Runner, _swarmSeconds);
                    StepValue = RepairStep.Oil;
                    WaitTimer = default;
                    Seized = false;
                    PressureTimer = TickTimer.CreateFromSeconds(Runner, _seizeAfter);
                    Burst(TrapKind.Honey);
                    break;
                case RepairSpotKind.Door when StepValue == RepairStep.Leave && IsArmed(TrapKind.Thistle):
                    // T3: the tyre bursts as he drives off; the car spins into the ditch. Spare tyre, then start again.
                    var flat = ThistleSlot;
                    Disarm(TrapKind.Thistle);
                    if (flat > 0)
                    {
                        TyreMask = (byte)(TyreMask & ~(1 << (flat - 1)));
                        FlatSlot = flat;
                    }

                    StepValue = RepairStep.Start;
                    WaitTimer = default;
                    PressureTimer = default;
                    Burst(TrapKind.Thistle);
                    break;
                case RepairSpotKind.Door when StepValue == RepairStep.Start:
                    StepValue = RepairStep.Leave;
                    WaitTimer = TickTimer.CreateFromSeconds(Runner, _warmSeconds);
                    PressureTimer = TickTimer.CreateFromSeconds(Runner, _warmSeconds + _stallAfter);
                    break;
                case RepairSpotKind.Door:
                    StepValue = RepairStep.Gone;
                    WaitTimer = default;
                    PressureTimer = default;
                    DepartTimer = TickTimer.CreateFromSeconds(Runner, _departSeconds);
                    break;
                case RepairSpotKind.Tyre:
                    carried.ForceReleaseAll();
                    carried.ClearBotHold();
                    carried.Pin(this, spot.Index);
                    PumpTyre = (sbyte)spot.Index;
                    PumpTimer = TickTimer.CreateFromSeconds(Runner, _inflateSeconds);
                    PopTimer = default;
                    break;
            }
        }

        // Authority: a gnome plants the ingredient it carries; the ingredient goes back to its source for the next time.
        private void Plant(RepairSpot spot, Carryable carried)
        {
            if (carried == null || !carried.TryGetComponent<RepairItem>(out var item))
                return;

            var trap = item.Kind switch
            {
                RepairItemKind.Honey => TrapKind.Honey,
                RepairItemKind.Cone => TrapKind.Cone,
                _ => TrapKind.Thistle,
            };

            UseUp(carried);
            ArmedMask |= (byte)(1 << (int)trap);
            if (trap == TrapKind.Thistle)
                ThistleSlot = (byte)(spot.Index + 1);
        }

        private void Disarm(TrapKind trap)
        {
            ArmedMask = (byte)(ArmedMask & ~(1 << (int)trap));
            if (trap == TrapKind.Thistle)
                ThistleSlot = 0;
        }

        /// <summary>
        /// Sent by the camper's authority when a bullet gnome knocked him down (<see cref="CamperKnockdown"/>): his trousers fly off and
        /// land where he fell. The master validates that the match runs and that he still had them.
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_StealPants(Vector3 where)
        {
            if (!_isSpawned || PantsOff || _pants == null || StepValue == RepairStep.Gone || MatchManager.Instance == null
                || MatchManager.Instance.Phase != MatchPhase.Playing)
                return;

            PantsOff = true;
            _pants.PlaceAt(where + Vector3.up * 0.3f, Quaternion.identity);
        }

        // The camper picked his trousers up: he puts them on (they vanish back home). A gnome carrying them is his flag.
        private void UpdatePants()
        {
            if (!PantsOff || _pants == null || !_pants.IsHeld)
                return;

            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character != null && character.Role == PlayerRole.Camper && character.TryGetComponent<PlayerInteractor>(out var interactor)
                    && _pants.IsHeldBy(interactor))
                {
                    PantsOff = false;
                    UseUp(_pants);
                    return;
                }
            }
        }

        /// <summary>Master only, for the bot camper: it got its trousers back.</summary>
        public void BotRecoverPants(Carryable held)
        {
            if (!HasStateAuthority || !PantsOff || held != _pants)
                return;

            PantsOff = false;
            UseUp(_pants);
        }

        private void Burst(TrapKind trap)
        {
            DisasterCount++;
            LastBurst = trap;
            BurstSeq++;
        }

        // An item that was used (the drum poured, an ingredient planted, the spare put on) goes back to where it started.
        private static void UseUp(Carryable item)
        {
            if (item == null)
                return;

            item.ForceReleaseAll();
            item.ClearBotHold();
            item.ResetForMatch();
        }

        private RepairSpot FindSpot(RepairSpotKind kind, int index) => kind switch
        {
            RepairSpotKind.Hood => _hood,
            RepairSpotKind.Bench => _bench,
            RepairSpotKind.Door => _door,
            RepairSpotKind.Exhaust => _exhaust,
            _ => index >= 0 && index < TyreCount ? _tyres[index] : null,
        };

        #endregion

        #region Simulation (authority)

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || MatchManager.Instance == null || MatchManager.Instance.Phase != MatchPhase.Playing)
                return;

            UpdatePressure();
            UpdatePump();
            UpdateSwarm();
            UpdateIngredients();
            UpdatePants();
        }

        // The bees give up when the camper jumps in the water.
        private void UpdateSwarm()
        {
            if (!SwarmTimer.IsRunning)
                return;

            if (SwarmTimer.Expired(Runner))
            {
                SwarmTimer = default;
                return;
            }

            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character == null || character.Role != PlayerRole.Camper)
                    continue;

                var feet = character.transform.position;
                if (BetterTogether.Environment.WaterBody.TryGetSurface(feet, out var top) && top > feet.y + 0.1f)
                    SwarmTimer = default;
            }
        }

        // An ingredient someone carried and dropped away from its trap goes back to its source after a while.
        private void UpdateIngredients()
        {
            if (_ingredients == null)
                return;

            for (var i = 0; i < _ingredients.Length && i < _ingredientTouched.Length; i++)
            {
                var item = _ingredients[i];
                if (item == null)
                    continue;

                if (item.IsHeld || item.Inert)
                {
                    _ingredientTouched[i] = true;
                    _ingredientRestSince[i] = -1f;
                    continue;
                }

                if (!_ingredientTouched[i])
                    continue;

                if (_ingredientRestSince[i] < 0f)
                    _ingredientRestSince[i] = Time.time;
                else if (Time.time - _ingredientRestSince[i] >= _ingredientReturn)
                {
                    item.ResetForMatch();
                    _ingredientTouched[i] = false;
                    _ingredientRestSince[i] = -1f;
                }
            }
        }

        private void UpdatePressure()
        {
            if (!PressureTimer.Expired(Runner))
                return;

            PressureTimer = default;
            switch (StepValue)
            {
                case RepairStep.Oil:
                    Seized = true;
                    break;
                case RepairStep.MountEngine:
                    // The oil leaked out: back to fetching a drum, no cooling this time (the engine is already cold).
                    StepValue = RepairStep.Oil;
                    WaitTimer = default;
                    LeakCount++;
                    PressureTimer = TickTimer.CreateFromSeconds(Runner, _seizeAfter);
                    break;
                case RepairStep.Leave:
                    StepValue = RepairStep.Start;
                    WaitTimer = default;
                    StallCount++;
                    break;
            }
        }

        private void UpdatePump()
        {
            if (PumpTyre < 0 || StepValue == RepairStep.Gone)
                return;

            var tyre = PumpTyre;
            var bit = (byte)(1 << tyre);

            // The camper took the pump away: an unfinished tyre stops (its progress is lost), a finished one is safe.
            if (_pump == null || !_pump.IsPinnedTo(this, tyre))
            {
                PumpTyre = -1;
                PumpTimer = default;
                PopTimer = default;
                return;
            }

            if ((TyreMask & bit) == 0)
            {
                if (!PumpTimer.Expired(Runner))
                    return;

                TyreMask |= bit;
                PumpTimer = default;
                PopTimer = TickTimer.CreateFromSeconds(Runner, _popAfter);
                return;
            }

            if (!PopTimer.Expired(Runner))
                return;

            // Left on a full tyre too long: it over-inflates and pops. The pump stays there, switched off.
            TyreMask = (byte)(TyreMask & ~bit);
            PopCount++;
            PumpTyre = -1;
            PopTimer = default;
        }

        #endregion

        #region Pressure (presentation)

        /// <summary>
        /// The nearest pressure, for the HUD: what is about to go wrong and how many seconds are left. False when nothing is close
        /// (more than the warning seconds left) or nothing is pending.
        /// </summary>
        public bool TryGetPressure(out string label, out float remaining)
        {
            label = null;
            remaining = 0f;
            if (!_isSpawned)
                return false;

            var best = float.MaxValue;
            if (PressureTimer.IsRunning && !IsWaiting)
            {
                var left = PressureTimer.RemainingTime(Runner) ?? 0f;
                if (left <= _warnSeconds && left < best)
                {
                    best = left;
                    label = StepValue switch
                    {
                        RepairStep.Oil => Loc.FromSpanish("¡El motor se va a agarrotar!"),
                        RepairStep.MountEngine => Loc.FromSpanish("¡El aceite se está saliendo!"),
                        _ => Loc.FromSpanish("¡El carro se va a calar!"),
                    };
                }
            }

            if (PumpTyre >= 0 && (TyreMask & (1 << PumpTyre)) != 0 && PopTimer.IsRunning)
            {
                var left = PopTimer.RemainingTime(Runner) ?? 0f;
                if (left <= _warnSeconds && left < best)
                {
                    best = left;
                    label = Loc.FromSpanish("¡La llanta se va a reventar! Mueve la bomba");
                }
            }

            if (label == null)
                return false;

            remaining = best;
            return true;
        }

        #endregion
    }
}
