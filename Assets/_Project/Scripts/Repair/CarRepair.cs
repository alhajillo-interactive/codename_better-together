using BetterTogether.Bot.Logic;
using BetterTogether.Interaction;
using BetterTogether.Localization;
using BetterTogether.Match;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Repair
{
    /// <summary>
    /// The camper's honey break (Docs/implementacion, section 7): the honey is his and lives hidden in the caravan. Once the engine is
    /// on the bench the bot camper takes it out, sets it on the side table by his chair and sits down to watch it. The gnomes must
    /// draw him away (throw something at him, or one of them lets himself be chased) and steal it; then they pour it on the engine.
    /// Only used when the scene has the honey's pin points (<see cref="CarRepair.HoneyRoutine"/>).
    /// </summary>
    // Order matters: the HUD and CarRepair compare stages (before OnTable = still the camper's, out of the gnomes' reach).
    public enum HoneyStage : byte
    {
        /// <summary>Hidden in the caravan: nobody can take it. A human camper's honey goes to the side table by itself.</summary>
        InCamper,
        /// <summary>The bot camper took it out: in his hand (gnomes cannot take it there), or on the ground if a throw made him drop it.</summary>
        Carried,
        /// <summary>On the side table by his chair: still his, but the gnomes can take it. He sits and watches it.</summary>
        OnTable,
        /// <summary>A gnome took it (or poured it): he goes on without it. Put back, it goes to the side table, for the gnomes.</summary>
        Taken,
        /// <summary>He ate it after watching it long enough: no honey trap for the rest of act 1.</summary>
        Eaten,
    }

    /// <summary>
    /// The repair, in order (Docs/campista-bot-secuencia.md). <see cref="MatchAct.ForStep"/> splits the match into acts by name
    /// (TakeEngine and Repair: act 1; MountEngine and Start: act 2).
    /// </summary>
    public enum RepairStep : byte
    {
        /// <summary>The engine is in the car: carry it to the bench.</summary>
        TakeEngine,
        /// <summary>The engine is on the bench: bring the oil and the tools, then repair it.</summary>
        Repair,
        /// <summary>The engine is repaired: carry it back to the car.</summary>
        MountEngine,
        /// <summary>The engine is in the car: start it.</summary>
        Start,
        /// <summary>The car drives away: the camper wins.</summary>
        Gone,
    }

    /// <summary>
    /// The camper's goal (Docs/campista-bot-secuencia.md): carry the engine from the car to the bench, bring the oil and the tools
    /// to the bench, repair the engine there, carry it back to the car and start it. The engine, the oil and the tools are scene
    /// Carryables pinned to this object (<see cref="IPinSpot"/>); where they rest is the state, so nothing is duplicated.
    /// The gnomes' traps: honey on the engine blows when it is repaired (oil in the camper's face, the oil is lost) and a pine cone
    /// in the exhaust blows when the car starts (it must be unplugged). Each blast is a Disaster. The match is split into two acts
    /// (<see cref="ActRules"/>): the honey belongs to act 1 and the pine cone to act 2, and each act is sabotaged at most once.
    /// <para>
    /// Master client object. Only the state authority writes the replicated state, in <see cref="FixedUpdateNetwork"/> and in the RPCs;
    /// a player's step is <see cref="RequestAct"/> → RPC → validated with the same <see cref="CanAct"/> the prompt shows, and the bot
    /// camper (master) uses the same rule through <see cref="BotAct"/>. Late joiner: reads the step, the traps and the pins, and the
    /// view snaps to them. Master migration: everything is replicated (the engine is re-pinned only at a match start). The camper
    /// leaving: the state stays for whoever plays the camper next (a new match resets it, <see cref="IMatchResettable"/>).
    /// </para>
    /// </summary>
    public sealed class CarRepair : NetworkBehaviour, IPinSpot, IMatchResettable
    {
        /// <summary>Pin slots: where each item rests on this object.</summary>
        public const int SlotEngineInCar = 0, SlotEngineOnBench = 1, SlotOil = 2, SlotTools = 3;

        /// <summary>The honey's pin slots: hidden in the caravan, and on the side table by the camper's chair.</summary>
        public const int SlotHoneyHome = 4, SlotHoneyTable = 5;

        public const int SlotCount = 6;

        [Header("Places")]
        [Tooltip("The hood: the engine goes back in here.")]
        [SerializeField] private RepairSpot _hood;
        [Tooltip("The work bench: the engine, the oil and the tools are left here, and the engine is repaired here.")]
        [SerializeField] private RepairSpot _bench;
        [Tooltip("The driver's door: start the car.")]
        [SerializeField] private RepairSpot _door;
        [Tooltip("The exhaust on the roof snorkel (the pine cone trap).")]
        [SerializeField] private RepairSpot _exhaust;
        [Tooltip("Where the items rest, in slot order: engine in the car, engine on the bench, oil on the bench, tools on the bench, honey hidden in the caravan, honey on the side table. Without the last two the honey is a plain ingredient (no honey break).")]
        [SerializeField] private Transform[] _pinPoints = new Transform[SlotCount];

        [Header("Items")]
        [Tooltip("The engine (scene Carryable with RepairItem Engine). Heavy: carried in both arms.")]
        [SerializeField] private Carryable _engine;
        [Tooltip("The oil can (scene Carryable with RepairItem Oil). It goes back to its start when it is used or wasted.")]
        [SerializeField] private Carryable _oil;
        [Tooltip("The tool box (scene Carryable with RepairItem Tools). It goes back to its start after the repair.")]
        [SerializeField] private Carryable _tools;
        [Tooltip("The gnomes' ingredients, in TrapKind order: honey jar, pine cone (scene Carryables with RepairItem).")]
        [SerializeField] private Carryable[] _ingredients = new Carryable[2];
        [Tooltip("Hiding places of the tool box: each match the box starts at one of them, picked at random by the master. The camper knows the area, not the place, and searches them (Docs/propuesta-flujo-campista.md §3).")]
        [SerializeField] private Transform[] _toolSpots = new Transform[0];
        [SerializeField, Tooltip("The oil and the tools are already on the work bench from the start and stay there (Bryan, 2026-12-17): "
                                 + "the camper only carries the engine to the bench and works; the gnomes have to lure him away to pour the honey. "
                                 + "Off: the old errands (the camper fetches the oil and searches the tool box, and fetches oil again after a blast).")]
        private bool _suppliesOnBench = true;

        [Header("Hold times (s)")]
        [SerializeField, Min(0.2f), Tooltip("Hold to leave an item on the bench or the engine in the car.")] private float _holdPlace = 2f;
        [SerializeField, Min(0.2f), Tooltip("Hold to repair the engine on the bench, with the oil and the tools.")] private float _holdRepair = 12f;
        [SerializeField, Min(0.1f), Tooltip("Hold to repair the engine with the honey on it: it blows almost as soon as he starts (Bryan, 2026-12-17: \"apenas empieza, se le explota el motor\").")]
        private float _holdRepairHoney = 0.3f;
        [SerializeField, Min(0.2f), Tooltip("Hold to put the engine back in the car.")] private float _holdMount = 6f;
        [SerializeField, Min(0.2f), Tooltip("Hold to start the car.")] private float _holdStart = 5f;

        [Header("Traps")]
        [SerializeField, Min(0.2f), Tooltip("Hold for a gnome to plant a trap (it makes noise all along).")] private float _holdPlant = 3.5f;
        [SerializeField, Min(0.2f), Tooltip("Hold for the camper to remove a trap he spotted.")] private float _holdClean = 2f;
        [SerializeField, Min(0.2f), Tooltip("Hold for the camper to unplug the exhaust after the cone blew.")] private float _holdUnclog = 4f;
        [SerializeField, Min(0f), Tooltip("A gnome planting in the exhaust must stand this high at least (m above the ground under the car): a tower.")] private float _exhaustMinFeet = 0.25f;
        [SerializeField, Min(0f), Tooltip("Seconds the camper's face stays black with soot (or oil) after a trap blows.")] private float _sootSeconds = 8f;
        [SerializeField, Min(1f), Tooltip("An ingredient dropped away from its source goes back after this many seconds.")] private float _ingredientReturn = 20f;

        [Header("Honey break (bot camper)")]
        [Tooltip("Where the camper's hips go when he sits (the chair's seat); its forward is where he looks. Empty: he stands by the table instead.")]
        [SerializeField] private Transform _seat;
        [Tooltip("Where his feet stand while he sits (beside the chair, on the walkable floor).")]
        [SerializeField] private Transform _seatStand;
        [Tooltip("Looping seated pose, sampled onto the camper's model while he sits (humanoid clip).")]
        [SerializeField] private AnimationClip _sitClip;
        [Tooltip("The gnomes' hiding place for his stolen honey (Bryan, 2026-12-17: \"roba la miel y ponla en un lugar seguro\"). A jar " +
                 "left there stays hidden for the rest of the act; anywhere else it stays where it fell (_stolenHoneyStays). Empty: no " +
                 "hiding place, a stolen jar goes straight to the engine as before.")]
        [SerializeField] private Transform _honeySafe;
        [Tooltip("A stolen jar a gnome drops (or loses when the camper catches it) stays where it fell, for the gnomes to pick up again; it " +
                 "never goes back to his side table by itself (Bryan, 2026-12-17: it reappeared on the table). Off: back on his table after " +
                 "a while, as before.")]
        [SerializeField] private bool _stolenHoneyStays = true;
        [Tooltip("Radius (m) of the hiding place, on the ground.")]
        [SerializeField, Min(0.3f)] private float _honeySafeRadius = 1.4f;
        [Tooltip("How far (m) above or below the hiding place's point a jar still counts as in it.")]
        [SerializeField, Min(0.1f)] private float _honeySafeHeight = 1f;

        [Header("Molestias: no Disaster, they cost the camper time")]
        [SerializeField, Min(0.2f), Tooltip("Hold for a gnome to honk the horn (a false alarm).")] private float _holdHorn = 0.8f;
        [SerializeField, Min(0f), Tooltip("Seconds between two honks.")] private float _hornCooldown = 10f;
        [SerializeField, Tooltip("The horn can be honked only once per match (a one-shot annoyance of the camper, Docs/plan-bots-ia.md).")] private bool _hornOncePerMatch = true;
        [SerializeField, Range(0.1f, 1f), Tooltip("Speed of the camper without his trousers, until he gets them back.")] private float _noPantsSpeed = 0.8f;
        [Tooltip("The camper's trousers (scene Carryable with RepairItem Pants): hidden until a bullet gnome knocks him down.")]
        [SerializeField] private Carryable _pants;

        [Header("Departure")]
        [SerializeField, Min(0f), Tooltip("Seconds of the departure (the car drives away; the match ends after it).")] private float _departSeconds = 5f;

        [Header("Reach")]
        [SerializeField, Min(0.5f), Tooltip("Farthest the camper's feet can be from a spot (m).")] private float _reach = 2.6f;
        [SerializeField, Min(0f), Tooltip("Extra reach the authority allows (m): it sees a remote camper slightly behind.")] private float _authoritySlack = 0.6f;

        [Networked] private RepairStep StepValue { get; set; }
        [Networked] private TickTimer DepartTimer { get; set; }
        [Networked] private byte DisasterCount { get; set; }
        // Acts sabotaged: bit 0 act 1 (the honey blew), bit 1 act 2 (the pine cone blew). See ActRules.
        [Networked] private byte SabotageMask { get; set; }
        // Traps: which are armed (bit per TrapKind) and the clogged exhaust.
        [Networked] private byte ArmedMask { get; set; }
        // Two bits per trap: collected, delivered, planted. Shared objective progress survives drops and trap consumption.
        [Networked] private byte TrapObjectiveSteps { get; set; }
        [Networked] private NetworkBool Clogged { get; set; }
        [Networked] private TickTimer SootTimer { get; set; }
        // Presentation of a disaster: which trap blew last, and a sequence that changes on every blast.
        [Networked] private TrapKind LastBurst { get; set; }
        [Networked] private byte BurstSeq { get; set; }
        // Presentation of a finished step (the repair, the start): a sequence that changes on each one.
        [Networked] private byte StepSeq { get; set; }
        // Molestias: the honk sequence, the horn's cooldown and the trousers.
        [Networked] private byte HonkSeq { get; set; }
        [Networked] private TickTimer HornTimer { get; set; }
        [Networked] private NetworkBool HornHonked { get; set; }
        [Networked] private NetworkBool PantsOff { get; set; }
        // The camper's honey break (HoneyStage).
        [Networked] private HoneyStage HoneyStageValue { get; set; }
        // The gnomes already stole his honey once this match: a jar he gets back after that is no longer marked as his, so one act
        // scores one steal (a gnome could otherwise drop it on his table and take it again for points).
        [Networked] private NetworkBool HoneyStealScored { get; set; }
        // The stolen jar lies in the gnomes' hiding place (set by the authority every tick from where it rests).
        [Networked] private NetworkBool HoneyHidden { get; set; }
        // The gnomes' first mission (Bryan, 2026-12-17: "lánzale fruta al campista"): somebody already hit the camper with a thrown item.
        [Networked] private NetworkBool CamperHitScored { get; set; }
        // Which hiding place the tool box starts at this match (index into _toolSpots).
        [Networked] private byte ToolSpotIndex { get; set; }

        // Master only: an ingredient someone carried and then left lying around goes back to its source after a while.
        private readonly bool[] _ingredientTouched = new bool[2];
        private readonly float[] _ingredientRestSince = new float[2];
        // Master only: the engine is pinned in the car on the first tick after a match reset (after every item has reset itself). (The
        // honey is put where its stage says every tick, by KeepHoneyInPlace.)
        private bool _pinEngineNextTick;
        // Master only: same for the oil and the tools when they start on the bench (_suppliesOnBench).
        private bool _pinSuppliesNextTick;

        private bool _isSpawned;
        // Every peer: the hiding place whose position is the tool box's start pose here (-1: none applied yet).
        private int _appliedToolSpot = -1;

        /// <summary>The spawned repair of the match, or null (a level without the car repair).</summary>
        public static CarRepair Current { get; private set; }

        public bool IsReady => _isSpawned;
        public RepairStep Step => _isSpawned ? StepValue : RepairStep.TakeEngine;

        /// <summary>Disasters the gnomes have set off (the match manager decides how many win).</summary>
        public int Disasters => _isSpawned ? DisasterCount : 0;

        /// <summary>Which acts the gnomes sabotaged (one bit per act, <see cref="ActRules"/>).</summary>
        public byte Sabotage => _isSpawned ? SabotageMask : (byte)0;

        /// <summary>Whether act 1 or 2 was sabotaged.</summary>
        public bool ActSabotaged(int act) => _isSpawned && ActRules.IsSabotaged(SabotageMask, act);

        /// <summary>True once the car has driven away (the match ends; who wins depends on the acts sabotaged).</summary>
        public bool HasLeft => _isSpawned && StepValue == RepairStep.Gone && DepartTimer.Expired(Runner);

        public float DepartSeconds => _departSeconds;

        /// <summary>0 to 1: how far the departure is, from the replicated timer (late joiners see the same moment).</summary>
        public float DepartProgress01 => _isSpawned && StepValue == RepairStep.Gone
            ? 1f - Mathf.Clamp01((DepartTimer.RemainingTime(Runner) ?? 0f) / Mathf.Max(0.01f, _departSeconds))
            : 0f;

        public bool IsDeparting => _isSpawned && StepValue == RepairStep.Gone;

        public bool IsArmed(TrapKind trap) => _isSpawned && (ArmedMask & (1 << (int)trap)) != 0;

        /// <summary>Where the camper's honey is in its story (<see cref="Repair.HoneyStage"/>).</summary>
        public HoneyStage HoneyState => _isSpawned ? HoneyStageValue : HoneyStage.InCamper;

        /// <summary>
        /// The scene has the honey break (its two pin points): the honey starts hidden in the caravan and the bot camper sits to watch it.
        /// False in a scene built before it: the honey is a plain ingredient wherever it starts, as before.
        /// </summary>
        public bool HoneyRoutine => _pinPoints != null && _pinPoints.Length > SlotHoneyTable && _pinPoints[SlotHoneyHome] != null
                                    && _pinPoints[SlotHoneyTable] != null && GetIngredient(TrapKind.Honey) != null;

        /// <summary>The honey is out where a gnome can get it (on the side table, on the ground or in a gnome's hands), not hidden or eaten.</summary>
        public bool HoneyOut
        {
            get
            {
                if (!HoneyRoutine)
                    return true;
                var honey = GetIngredient(TrapKind.Honey);
                return HoneyState switch
                {
                    HoneyStage.OnTable or HoneyStage.Taken => !honey.IsPinnedTo(this, SlotHoneyHome),
                    HoneyStage.Carried => !honey.Inert,
                    _ => false,
                };
            }
        }

        /// <summary>Whether the gnomes can take this ingredient now (the honey only once it is out of the caravan and out of his hand).</summary>
        public bool IngredientFree(TrapKind trap) => GetIngredient(trap) != null && (trap != TrapKind.Honey || HoneyOut);

        /// <summary>Where the honey waits on the side table by his chair.</summary>
        public Vector3 HoneyTablePoint => HoneyRoutine ? _pinPoints[SlotHoneyTable].position : transform.position;

        /// <summary>The level has the gnomes' hiding place for the stolen honey.</summary>
        public bool HasHoneySafe => _honeySafe != null && HoneyRoutine;

        /// <summary>The gnomes' hiding place for the stolen honey (the table when the level has none).</summary>
        public Vector3 HoneySafePoint => _honeySafe != null ? _honeySafe.position : HoneyTablePoint;

        /// <summary>Radius (m) of the hiding place.</summary>
        public float HoneySafeRadius => _honeySafeRadius;

        /// <summary>The stolen jar lies hidden in the gnomes' hiding place (it waits there for the engine on the bench).</summary>
        public bool HoneyStashed => _isSpawned && HasHoneySafe && HoneyHidden && HoneyStageValue == HoneyStage.Taken;

        /// <summary>The chair: where his hips go when he sits (forward: where he looks). Null: no chair, he waits standing.</summary>
        public Transform Seat => _seat;

        /// <summary>Where his feet stand while he sits (or while he waits by the table without a chair).</summary>
        public Vector3 SeatStandPosition => _seatStand != null ? _seatStand.position : HoneyTablePoint;

        /// <summary>The looping seated pose (presentation).</summary>
        public AnimationClip SitClip => _sitClip;
        public int ObjectiveStep(TrapKind trap) => _isSpawned ? (TrapObjectiveSteps >> ((int)trap * 2)) & 3 : 0;
        public int HoneyHidingStep => _isSpawned ? (TrapObjectiveSteps >> 4) & 3 : 0;
        public bool IsClogged => _isSpawned && Clogged;
        public float SootRemaining => _isSpawned && SootTimer.IsRunning ? SootTimer.RemainingTime(Runner) ?? 0f : 0f;
        public float SootSeconds => _sootSeconds;
        public TrapKind LastBurstKind => _isSpawned ? LastBurst : TrapKind.Honey;
        public byte Bursts => _isSpawned ? BurstSeq : (byte)0;
        public byte Steps => _isSpawned ? StepSeq : (byte)0;
        public Carryable GetIngredient(TrapKind trap) => _ingredients != null && (int)trap < _ingredients.Length ? _ingredients[(int)trap] : null;

        public RepairSpot Hood => _hood;
        public RepairSpot Bench => _bench;
        public RepairSpot Door => _door;
        public RepairSpot Exhaust => _exhaust;
        public Carryable EngineItem => _engine;
        public Carryable OilItem => _oil;
        public Carryable ToolsItem => _tools;

        public bool OilOnBench => _oil != null && _oil.IsPinnedTo(this, SlotOil);
        public bool ToolsOnBench => _tools != null && _tools.IsPinnedTo(this, SlotTools);
        public bool EngineOnBench => _engine != null && _engine.IsPinnedTo(this, SlotEngineOnBench);
        public bool EngineInCar => _engine != null && _engine.IsPinnedTo(this, SlotEngineInCar);

        /// <summary>Where the engine rests now (the honey goes on it): the hood while it is in the car, the bench otherwise.</summary>
        public RepairSpot EngineSpot => StepValue == RepairStep.TakeEngine ? _hood : _bench;

        /// <summary>Speed factor for a player: the camper runs slower without his trousers (read by his own movement).</summary>
        public float SpeedFactorFor(PlayerRole role) => role != PlayerRole.Camper ? 1f : NoPants ? _noPantsSpeed : 1f;

        public byte Honks => _isSpawned ? HonkSeq : (byte)0;

        /// <summary>True once the horn was honked this match and it cannot be honked again.</summary>
        public bool HornUsed => _isSpawned && _hornOncePerMatch && HornHonked;
        public bool NoPants => _isSpawned && PantsOff;
        public Carryable PantsItem => _pants;

        /// <summary>0 to 1: how much of the repair is done, for the sky and the HUD.</summary>
        public float Progress01
        {
            get
            {
                if (!_isSpawned)
                    return 0f;

                var done = (int)StepValue * 3f;
                if (StepValue == RepairStep.Repair)
                    done += (OilOnBench ? 1f : 0f) + (ToolsOnBench ? 1f : 0f);
                return Mathf.Clamp01(done / ((int)RepairStep.Gone * 3f));
            }
        }

        /// <summary>Whether a trap can be planted now, whatever the gnome holds.</summary>
        public bool WindowOpen(TrapKind trap)
        {
            if (!_isSpawned || IsArmed(trap))
                return false;

            return trap switch
            {
                // Act 1: on the engine while it rests on the bench (with the honey break first: Bryan, 2026-12-17; a scene without it
                // also in the car), before it is repaired; closed once it blew. Shut while the camper bot works at the engine
                // (CampistaBot.EngineWork): the gnomes lure him away first.
                TrapKind.Honey => EngineWork.HoneyWindow(
                    HoneyStash.EngineTakesHoney(HoneyRoutine, StepValue == RepairStep.TakeEngine && EngineInCar,
                        StepValue == RepairStep.Repair && EngineOnBench)
                    && !ActSabotaged(1) && HoneyStageValue != HoneyStage.Eaten,
                    StepValue == RepairStep.Repair && CamperWorksOnEngine),
                // Act 2: from the moment the engine is to be mounted until the car starts.
                _ => (StepValue == RepairStep.MountEngine || StepValue == RepairStep.Start) && !Clogged && !ActSabotaged(2),
            };
        }

        // The camper bot works at the engine right now (replicated, so every peer shows the same prompt).
        private static bool CamperWorksOnEngine
        {
            get
            {
                var bot = BetterTogether.Bot.CampistaBot.Instance;
                return bot != null && bot.WorkingOnEngine;
            }
        }

        /// <summary>Master only, for the bot camper: the spot offers him the engine's repair itself (no trap to remove first).</summary>
        public bool IsRepairAction(RepairSpot spot, Carryable held, bool seesTraps) =>
            _isSpawned && spot != null && CleanupFor(spot, seesTraps) == Cleanup.None && BenchActionFor(spot, held) == BenchAction.Repair;

        /// <summary>
        /// The honey's act is still to be played (not planted, not blown, the engine not repaired yet). Its window can still be shut for
        /// a moment, while the camper carries the engine from the car to the bench: the hints wait for it instead of giving up.
        /// </summary>
        public bool HoneyActOn => _isSpawned && !IsArmed(TrapKind.Honey) && !ActSabotaged(1) && StepValue <= RepairStep.Repair
                                  && HoneyStageValue != HoneyStage.Eaten;

        /// <summary>The engine rests on the bench in the repair step: the honey goes on it there (once he is lured away from it).</summary>
        public bool EngineReadyForHoney => _isSpawned && StepValue == RepairStep.Repair && EngineOnBench;

        /// <summary>The cone's act has not started yet (Act 1 still running): the cone can be fetched and kept for it.</summary>
        public bool ConeActAhead => _isSpawned && !IsArmed(TrapKind.Cone) && !ActSabotaged(2) && StepValue < RepairStep.MountEngine;

        /// <summary>
        /// Only the camper takes items off the car or the bench, and only what the step needs: the engine out of the car to repair it,
        /// the repaired engine off the bench; the oil and the tools while they are not used yet.
        /// </summary>
        public bool AllowsTakeFromPinBy(PlayerRole role, Carryable item)
        {
            if (!_isSpawned)
                return false;

            // The honey: never out of the caravan by hand; off the side table only by a gnome (the camper watches it from his chair).
            // Once the act is over (planted, blown, eaten, the engine repaired) nobody lifts it again: a steal is scored once per act.
            if (item != null && item == GetIngredient(TrapKind.Honey))
                return role == PlayerRole.Gnome && HoneyActOn && item.IsPinnedTo(this, SlotHoneyTable);

            if (role != PlayerRole.Camper)
                return false;

            if (item == _engine)
                return StepValue == RepairStep.TakeEngine && EngineInCar || StepValue == RepairStep.MountEngine && EngineOnBench;

            return StepValue <= RepairStep.Repair;
        }

        public bool AllowsTakeFromPinBy(PlayerRole role) => role == PlayerRole.Camper;

        // A scene built before the honey break has only the first four points: the honey's slots are never used there (HoneyRoutine).
        public Transform GetPinPoint(int slot) => _pinPoints[Mathf.Clamp(slot, 0, Mathf.Min(SlotCount, _pinPoints.Length) - 1)];

        /// <summary>Editor builder hook.</summary>
        public void Configure(RepairSpot hood, RepairSpot bench, RepairSpot door, RepairSpot exhaust, Transform[] pinPoints,
            Carryable engine, Carryable oil, Carryable tools, Carryable[] ingredients, Carryable pants)
        {
            _hood = hood;
            _bench = bench;
            _door = door;
            _exhaust = exhaust;
            _pinPoints = pinPoints;
            _engine = engine;
            _oil = oil;
            _tools = tools;
            _ingredients = ingredients;
            _pants = pants;
        }

#if UNITY_EDITOR
        /// <summary>Editor (CarRepairBuilder): the chair of the honey break and the seated pose.</summary>
        public void ConfigureHoneyBreak(Transform seat, Transform seatStand, AnimationClip sitClip)
        {
            _seat = seat;
            _seatStand = seatStand;
            _sitClip = sitClip;
        }

        /// <summary>Editor (CarRepairBuilder): the gnomes' hiding place for the stolen honey.</summary>
        public void ConfigureHoneySafe(Transform safe, float radius)
        {
            _honeySafe = safe;
            _honeySafeRadius = Mathf.Max(0.3f, radius);
        }
#endif

        public override void Spawned()
        {
            _isSpawned = true;
            Current = this;
            ApplyToolSpot();
            if (HasStateAuthority && StepValue == RepairStep.TakeEngine && _engine != null && !_engine.IsPinned && !_engine.IsHeld)
                _pinEngineNextTick = true;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _isSpawned = false;
            if (Current == this)
                Current = null;
        }

        /// <summary>Authority only (called by the match manager at every match start).</summary>
        public void ResetForMatch()
        {
            StepValue = RepairStep.TakeEngine;
            DepartTimer = default;
            DisasterCount = 0;
            SabotageMask = 0;
            ArmedMask = 0;
            TrapObjectiveSteps = 0;
            Clogged = false;
            SootTimer = default;
            HornTimer = default;
            HornHonked = false;
            PantsOff = false;
            HoneyStageValue = HoneyStage.InCamper;
            HoneyStealScored = false;
            HoneyHidden = false;
            CamperHitScored = false;
            _pinEngineNextTick = true;
            _pinSuppliesNextTick = SuppliesOnBench;
            for (var i = 0; i < _ingredientTouched.Length; i++)
                _ingredientTouched[i] = false;

            // The tool box hides somewhere else every match (unless it waits on the bench).
            if (ToolSpotCount > 0 && !SuppliesOnBench)
            {
                ToolSpotIndex = (byte)Random.Range(0, ToolSpotCount);
                ApplyToolSpot();
                if (_tools != null)
                    _tools.PlaceAt(_tools.StartPosition, _tools.transform.rotation);
            }
        }

        /// <summary>Hiding places of the tool box (the camper searches them in his own order).</summary>
        public int ToolSpotCount => _toolSpots != null ? Mathf.Min(_toolSpots.Length, 8) : 0;

        /// <summary>Where hiding place <paramref name="index"/> is.</summary>
        public Vector3 ToolSpot(int index) => _toolSpots[index].position;

        public override void Render()
        {
            if (_isSpawned && ToolSpotIndex != _appliedToolSpot)
                ApplyToolSpot();
        }

        // Every peer: this match's hiding place is the tool box's start pose, so a used or lost box comes back there (also after a
        // master change). Late joiners apply it in Spawned.
        private void ApplyToolSpot()
        {
            _appliedToolSpot = ToolSpotIndex;
            if (_tools == null || ToolSpotIndex >= ToolSpotCount || _toolSpots[ToolSpotIndex] == null)
                return;

            _tools.SetStartPosition(_toolSpots[ToolSpotIndex].position);
        }

#if UNITY_EDITOR
        /// <summary>Editor (CarRepairBuilder): the hiding places of the tool box.</summary>
        public void ConfigureToolSpots(Transform[] spots) => _toolSpots = spots;
#endif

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
        // `seesTraps` false: the bot camper did not notice the trap here, so it does not remove it (it blows on the step).
        private bool CanActAt(PlayerRole role, Vector3 position, Carryable carried, RepairSpot spot, float slack, bool seesTraps = true)
        {
            if (!_isSpawned || spot == null || !MatchManager.AllowsInteraction || StepValue == RepairStep.Gone)
                return false;

            var offset = position - spot.Position;
            offset.y = 0f;
            var reach = _reach + slack;
            if (offset.sqrMagnitude > reach * reach)
                return false;

            if (role == PlayerRole.Gnome)
                return carried == null ? CanHonk(spot) : CanPlant(position, carried, spot, slack);
            if (role != PlayerRole.Camper)
                return false;

            // A trap he can see on this spot comes first: removing it (or unplugging the exhaust).
            if (CleanupFor(spot, seesTraps) != Cleanup.None)
                return true;

            return BenchActionFor(spot, carried) != BenchAction.None;
        }

        private enum BenchAction : byte { None, LeaveEngine, LeaveOil, LeaveTools, Repair, MountEngine, Start }

        // What the camper does on a spot with what he carries (traps aside).
        private BenchAction BenchActionFor(RepairSpot spot, Carryable carried)
        {
            switch (spot.Kind)
            {
                case RepairSpotKind.Bench:
                    // With the honey on it he only has to grab the engine for it to blow (Bryan, 2026-12-17: "coge el motor y explota"):
                    // no oil or tools needed.
                    if (carried == null)
                        return StepValue == RepairStep.Repair && EngineOnBench && (IsArmed(TrapKind.Honey) || OilOnBench && ToolsOnBench)
                            ? BenchAction.Repair
                            : BenchAction.None;
                    if (carried == _engine)
                        return StepValue == RepairStep.TakeEngine ? BenchAction.LeaveEngine : BenchAction.None;
                    if (StepValue > RepairStep.Repair)
                        return BenchAction.None;
                    if (carried == _oil)
                        return OilOnBench ? BenchAction.None : BenchAction.LeaveOil;
                    return carried == _tools && !ToolsOnBench ? BenchAction.LeaveTools : BenchAction.None;
                case RepairSpotKind.Hood:
                    return StepValue == RepairStep.MountEngine && carried == _engine ? BenchAction.MountEngine : BenchAction.None;
                case RepairSpotKind.Door:
                    return StepValue == RepairStep.Start && carried == null && !Clogged ? BenchAction.Start : BenchAction.None;
            }

            return BenchAction.None;
        }

        // An empty-handed gnome honks the horn at the door (a false alarm), every so often.
        private bool CanHonk(RepairSpot spot) =>
            spot.Kind == RepairSpotKind.Door && !(_hornOncePerMatch && HornHonked) && (!HornTimer.IsRunning || HornTimer.Expired(Runner));

        private enum Cleanup : byte { None, Honey, Cone, Unclog }

        // What the camper fixes on this spot before anything else: a trap whose clue he can see, or the exhaust the cone plugged.
        private Cleanup CleanupOn(RepairSpot spot)
        {
            switch (spot.Kind)
            {
                case RepairSpotKind.Hood:
                case RepairSpotKind.Bench:
                    return IsArmed(TrapKind.Honey) && spot == EngineSpot ? Cleanup.Honey : Cleanup.None;
                case RepairSpotKind.Exhaust:
                    if (Clogged)
                        return Cleanup.Unclog;
                    return IsArmed(TrapKind.Cone) ? Cleanup.Cone : Cleanup.None;
            }

            return Cleanup.None;
        }

        // What he fixes here when he may have missed the trap: a plugged exhaust is always seen (the car will not start); a planted
        // trap only when he noticed it. Before this, any action on the engine removed the honey, so it could never blow.
        private Cleanup CleanupFor(RepairSpot spot, bool seesTraps)
        {
            var cleanup = CleanupOn(spot);
            return seesTraps || cleanup == Cleanup.Unclog ? cleanup : Cleanup.None;
        }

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
            }

            return false;
        }

        public float HoldTimeFor(PlayerInteractor interactor, RepairSpot spot)
        {
            if (interactor != null && interactor.Role == PlayerRole.Gnome)
                return interactor.Carried != null ? _holdPlant : _holdHorn;

            return CleanupOn(spot) switch
            {
                Cleanup.None => StepHoldTime(spot, interactor != null ? interactor.Carried : null),
                Cleanup.Unclog => _holdUnclog,
                _ => _holdClean,
            };
        }

        /// <summary>Master only, for the bot camper: the hold time of what the spot offers him with this item in hand.</summary>
        public float BotHoldTime(RepairSpot spot, Carryable held, bool seesTraps = true) =>
            CleanupFor(spot, seesTraps) switch
            {
                Cleanup.None => StepHoldTime(spot, held),
                Cleanup.Unclog => _holdUnclog,
                _ => _holdClean,
            };

        private float StepHoldTime(RepairSpot spot, Carryable carried) => BenchActionFor(spot, carried) switch
        {
            BenchAction.Repair => IsArmed(TrapKind.Honey) ? _holdRepairHoney : _holdRepair,
            BenchAction.MountEngine => _holdMount,
            BenchAction.Start => _holdStart,
            _ => _holdPlace,
        };

        /// <summary>The prompt of a spot for this player; empty when there is nothing to do there.</summary>
        public string PromptFor(PlayerInteractor interactor, RepairSpot spot)
        {
            if (!_isSpawned || interactor == null || StepValue == RepairStep.Gone)
                return string.Empty;

            var carried = interactor.Carried;
            if (interactor.Role == PlayerRole.Gnome)
            {
                if (carried != null)
                    return PlantPrompt(carried, spot);
                // At the engine with empty hands during act 1 (not yet sabotaged): what to do with the honey (it is the camper's), or
                // that he ate it.
                if (spot == EngineSpot && HoneyRoutine && StepValue <= RepairStep.Repair && !IsArmed(TrapKind.Honey) && !ActSabotaged(1))
                    return HoneyStageValue switch
                    {
                        // A human camper (or a bot without the break) never takes it out: it comes out to his table by itself.
                        HoneyStage.InCamper or HoneyStage.Carried when !BotPlaysHoneyBreak => Loc.T("reparacion.sabotea_miel_pronto"),
                        HoneyStage.InCamper or HoneyStage.Carried => Loc.T("reparacion.sabotea_miel_espera"),
                        HoneyStage.Eaten => Loc.T("reparacion.miel_comida"),
                        // The engine still in the car: the honey goes on it once it is on the bench (steal it and hide it first).
                        _ when !EngineReadyForHoney => Loc.T("reparacion.sabotea_miel_luego"),
                        _ => Loc.T("reparacion.sabotea_miel"),
                    };
                return CanHonk(spot) ? Loc.T("reparacion.tocar_bocina") : string.Empty;
            }
            if (interactor.Role != PlayerRole.Camper)
                return string.Empty;

            switch (CleanupOn(spot))
            {
                case Cleanup.Honey: return Loc.T("reparacion.quitar_miel");
                case Cleanup.Cone: return Loc.T("reparacion.quitar_pina");
                case Cleanup.Unclog: return Loc.T("reparacion.destapar_escape");
            }

            switch (BenchActionFor(spot, carried))
            {
                case BenchAction.LeaveEngine: return Loc.T("reparacion.dejar_motor");
                case BenchAction.LeaveOil: return Loc.T("reparacion.dejar_aceite");
                case BenchAction.LeaveTools: return Loc.T("reparacion.dejar_herramientas");
                case BenchAction.Repair: return Loc.T("reparacion.reparar");
                case BenchAction.MountEngine: return Loc.T("reparacion.montar");
                case BenchAction.Start: return Loc.T("reparacion.arrancar");
            }

            // Why nothing happens here yet.
            switch (spot.Kind)
            {
                case RepairSpotKind.Bench when StepValue == RepairStep.Repair && carried == null:
                    if (!OilOnBench)
                        return Loc.T("reparacion.falta_aceite");
                    return !ToolsOnBench ? Loc.T("reparacion.faltan_herramientas") : string.Empty;
                case RepairSpotKind.Door when StepValue == RepairStep.Start:
                    return Clogged ? Loc.T("reparacion.escape_tapado") : Loc.T("reparacion.suelta");
            }

            return string.Empty;
        }

        /// <summary>
        /// For the HUD's status line when this player can't use the spot right now: why, or what to do instead. Never an action text
        /// (those promise a press): when the action itself would work a little closer (or from a tower) it says that; otherwise the
        /// spot's own explanation (the honey hints, "Ahora no: ...", "Falta el aceite"). Empty when there is nothing to say.
        /// </summary>
        public string StatusFor(PlayerInteractor interactor, RepairSpot spot)
        {
            if (!_isSpawned || interactor == null || spot == null || !MatchManager.AllowsInteraction)
                return string.Empty;
            var prompt = PromptFor(interactor, spot);
            if (string.IsNullOrEmpty(prompt))
                return string.Empty;

            var position = interactor.transform.position;
            var atSpot = new Vector3(spot.Position.x, position.y, spot.Position.z);
            if (CanActAt(interactor.Role, atSpot, interactor.Carried, spot, 0f))
                return Loc.T("reparacion.acercate");
            // The cone needs the planter's feet up (a tower or the crates).
            if (interactor.Role == PlayerRole.Gnome && IsItem(interactor.Carried, RepairItemKind.Cone)
                && CanActAt(interactor.Role, atSpot + Vector3.up * 100f, interactor.Carried, spot, 0f))
                return Loc.T("reparacion.pina_torre");
            // The action can't happen here at all right now, so the prompt is an explanation.
            return prompt;
        }

        private string PlantPrompt(Carryable carried, RepairSpot spot)
        {
            if (carried == null || !carried.TryGetComponent<RepairItem>(out var item))
                return string.Empty;

            return item.Kind switch
            {
                RepairItemKind.Honey when (spot.Kind == RepairSpotKind.Hood || spot.Kind == RepairSpotKind.Bench) && spot == EngineSpot =>
                    WindowOpen(TrapKind.Honey) ? Loc.T("reparacion.echar_miel")
                    : IsArmed(TrapKind.Honey) ? Loc.T("reparacion.miel_puesta")
                    : ActSabotaged(1) ? Loc.T("reparacion.miel_estallo")
                    : HoneyStageValue == HoneyStage.Eaten ? Loc.T("reparacion.miel_comida")
                    : StepValue == RepairStep.Repair && CamperWorksOnEngine ? Loc.T("reparacion.miel_alejalo")
                    : HoneyActOn && HasHoneySafe && !EngineReadyForHoney ? Loc.T("reparacion.miel_aun_no")
                    : HoneyActOn ? Loc.T("reparacion.miel_espera")
                    : Loc.T("reparacion.miel_tarde"),
                // At the hood or the bench without the engine (it moved): say where it is, not nothing.
                RepairItemKind.Honey when spot.Kind == RepairSpotKind.Hood || spot.Kind == RepairSpotKind.Bench =>
                    WindowOpen(TrapKind.Honey) || HoneyActOn
                        ? Loc.T(StepValue == RepairStep.TakeEngine ? "reparacion.miel_motor_carro" : "reparacion.miel_motor_mesa")
                        : string.Empty,
                RepairItemKind.Cone when spot.Kind == RepairSpotKind.Exhaust =>
                    WindowOpen(TrapKind.Cone) ? Loc.T("reparacion.meter_pina")
                    : StepValue < RepairStep.MountEngine ? Loc.T("reparacion.pina_acto2")
                    : Loc.T("reparacion.escape_caliente"),
                _ => string.Empty,
            };
        }

        public static bool IsItem(Carryable carried, RepairItemKind kind) =>
            carried != null && carried.TryGetComponent<RepairItem>(out var item) && item.Kind == kind;

        #endregion

        #region Requests

        /// <summary>The player finished holding the key on <paramref name="spot"/>: asks the master to do it.</summary>
        public void RequestAct(PlayerInteractor interactor, RepairSpot spot)
        {
            if (!_isSpawned || interactor == null || spot == null)
                return;

            // The step the player saw when the hold ended: the master refuses the request if it changed meanwhile.
            RPC_Act(interactor.Id, (byte)spot.Kind, (byte)StepValue);

            // The item starts flying to its place at once; the authority still decides.
            var carried = interactor.Carried;
            if (!HasStateAuthority && carried != null && TryGetSlot(BenchActionFor(spot, carried), out var slot))
                carried.PredictPin(this, slot);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_Act(NetworkBehaviourId interactorId, byte kind, byte seenStep, RpcInfo info = default)
        {
            if (seenStep != (byte)StepValue)
                return;

            var spot = FindSpot((RepairSpotKind)kind);
            if (spot == null || !Runner.TryFindBehaviour(interactorId, out PlayerInteractor who) || !CanAct(who, spot, _authoritySlack))
                return;

            // Only the player's own peer may act for it. A call made on this very peer carries no remote source.
            var owner = who.Object.StateAuthority;
            if (info.Source != owner && !(info.Source == PlayerRef.None && Runner.LocalPlayer == owner))
                return;

            Apply(spot, who.Carried, who.Role);
        }

        /// <summary>
        /// Master only: the bot camper (a master-client object with no PlayerInteractor) acts on <paramref name="spot"/> from
        /// <paramref name="position"/> holding <paramref name="held"/>. Same rule and same result as a player's request, except that a
        /// trap it did not notice (<paramref name="seesTraps"/> false) is not removed: the step goes on and the trap can blow.
        /// </summary>
        public bool BotAct(Vector3 position, Carryable held, RepairSpot spot, bool seesTraps = true)
        {
            if (!_isSpawned || !HasStateAuthority || !CanActAt(PlayerRole.Camper, position, held, spot, _authoritySlack, seesTraps))
                return false;

            Apply(spot, held, PlayerRole.Camper, seesTraps);
            return true;
        }

        /// <summary>Master only: would <see cref="BotAct"/> succeed now? (Lets the bot wait at the spot instead of guessing.)</summary>
        public bool BotCanAct(Vector3 position, Carryable held, RepairSpot spot, bool seesTraps = true) =>
            _isSpawned && HasStateAuthority && CanActAt(PlayerRole.Camper, position, held, spot, _authoritySlack, seesTraps);

        private static bool TryGetSlot(BenchAction action, out int slot)
        {
            slot = action switch
            {
                BenchAction.LeaveEngine => SlotEngineOnBench,
                BenchAction.LeaveOil => SlotOil,
                BenchAction.LeaveTools => SlotTools,
                BenchAction.MountEngine => SlotEngineInCar,
                _ => -1,
            };
            return slot >= 0;
        }

        // Authority: the effect of an accepted action. `carried` is what the camper (or bot) holds.
        private void Apply(RepairSpot spot, Carryable carried, PlayerRole role, bool seesTraps = true)
        {
            if (role == PlayerRole.Gnome)
            {
                if (carried != null)
                    Plant(carried);
                else if (CanHonk(spot))
                {
                    HornTimer = TickTimer.CreateFromSeconds(Runner, _hornCooldown);
                    HornHonked = true;
                    HonkSeq++;
                }

                return;
            }

            switch (CleanupFor(spot, seesTraps))
            {
                case Cleanup.Honey:
                    Disarm(TrapKind.Honey);
                    // He wiped the honey off: the jar is back on his side table, and the gnomes may try again (the bot sits by it
                    // again; his watch time goes on from where it was, so this ends).
                    if (HoneyRoutine)
                    {
                        PinHoney(SlotHoneyTable, true);
                        HoneyStageValue = HoneyStage.OnTable;
                    }
                    return;
                case Cleanup.Cone:
                    Disarm(TrapKind.Cone);
                    return;
                case Cleanup.Unclog:
                    Clogged = false;
                    return;
            }

            var action = BenchActionFor(spot, carried);
            if (TryGetSlot(action, out var slot))
            {
                PinHere(carried, slot);
                switch (action)
                {
                    case BenchAction.LeaveEngine:
                        StepValue = RepairStep.Repair;
                        break;
                    case BenchAction.MountEngine:
                        StepValue = RepairStep.Start;
                        StepSeq++;
                        break;
                }

                return;
            }

            switch (action)
            {
                case BenchAction.Repair when IsArmed(TrapKind.Honey):
                    // The honey blows: the engine spits the oil in the camper's face; the repair starts again (the oil stays on the bench when
                    // the supplies wait there, otherwise it is lost and goes back to its start).
                    Disarm(TrapKind.Honey);
                    if (OilOnBench)
                        UseUpSupply(_oil, SlotOil);
                    SootTimer = TickTimer.CreateFromSeconds(Runner, _sootSeconds);
                    Burst(TrapKind.Honey);
                    break;
                case BenchAction.Repair:
                    UseUpSupply(_oil, SlotOil);
                    UseUpSupply(_tools, SlotTools);
                    StepValue = RepairStep.MountEngine;
                    StepSeq++;
                    break;
                case BenchAction.Start when IsArmed(TrapKind.Cone):
                    // The plugged exhaust blows backwards. The car does not start; the exhaust must be unplugged.
                    Disarm(TrapKind.Cone);
                    Clogged = true;
                    SootTimer = TickTimer.CreateFromSeconds(Runner, _sootSeconds);
                    Burst(TrapKind.Cone);
                    break;
                case BenchAction.Start:
                    StepValue = RepairStep.Gone;
                    StepSeq++;
                    DepartTimer = TickTimer.CreateFromSeconds(Runner, _departSeconds);
                    break;
            }
        }

        // Authority: the item leaves the hands and rests on its slot.
        private void PinHere(Carryable item, int slot)
        {
            if (item == null)
                return;

            item.ForceReleaseAll();
            item.ClearBotHold();
            item.Pin(this, slot);
        }

        // Authority: a gnome plants the ingredient it carries; the ingredient goes back to its source for the next time.
        private void Plant(Carryable carried)
        {
            if (carried == null || !carried.TryGetComponent<RepairItem>(out var item))
                return;

            var trap = item.Kind == RepairItemKind.Honey ? TrapKind.Honey : TrapKind.Cone;
            if (trap == TrapKind.Honey && HoneyRoutine)
            {
                // Poured: the jar hides in the caravan while the honey is on the engine (back on the side table if he wipes it off).
                HoneyStageValue = HoneyStage.Taken;
                PinHoney(SlotHoneyHome);
            }
            else
                UseUp(carried);
            ArmedMask |= (byte)(1 << (int)trap);
            SetObjectiveStep(trap, 3);
        }

        private void SetObjectiveStep(TrapKind trap, int step)
        {
            var shift = (int)trap * 2;
            TrapObjectiveSteps = (byte)((TrapObjectiveSteps & ~(3 << shift)) | (step << shift));
        }

        private void Disarm(TrapKind trap) => ArmedMask = (byte)(ArmedMask & ~(1 << (int)trap));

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

        /// <summary>Master only, for the bot camper at the caravan's door: he takes his honey out. True once it is in his hand.</summary>
        public bool BotTakeHoneyOut(Transform hand)
        {
            var honey = GetIngredient(TrapKind.Honey);
            if (!_isSpawned || !HasStateAuthority || !HoneyRoutine || hand == null || HoneyStageValue != HoneyStage.InCamper)
                return false;

            honey.BotHold(hand);
            HoneyStageValue = HoneyStage.Carried;
            return true;
        }

        /// <summary>Master only, for the bot camper by his chair: he sets the honey he carries on the side table.</summary>
        public bool BotPutHoneyOnTable(Carryable held)
        {
            if (!_isSpawned || !HasStateAuthority || !HoneyRoutine || held == null || held != GetIngredient(TrapKind.Honey)
                || HoneyStageValue != HoneyStage.Carried)
                return false;

            PinHoney(SlotHoneyTable, true);
            HoneyStageValue = HoneyStage.OnTable;
            return true;
        }

        /// <summary>
        /// Master only, for the bot camper who came across his stolen jar lying around (he only knows where it is when he walks right by
        /// it): it is in his hands again, so he carries it back to his side table as on his break. False unless the act is still on.
        /// </summary>
        public bool BotReclaimHoney(Carryable held)
        {
            if (!_isSpawned || !HasStateAuthority || !HoneyRoutine || held == null || held != GetIngredient(TrapKind.Honey)
                || HoneyStageValue != HoneyStage.Taken || !HoneyActOn)
                return false;

            HoneyStageValue = HoneyStage.Carried;
            if (HoneyHidden)
                HoneyHidden = false;
            return true;
        }

        /// <summary>
        /// Master only: the honey goes to the side table without anyone carrying it, for a human camper (who has no honey break) or
        /// when the bot cannot reach the caravan. The act still happens: the gnomes steal it from the table.
        /// </summary>
        public void PutHoneyOnTable()
        {
            if (!_isSpawned || !HasStateAuthority || !HoneyRoutine || HoneyStageValue > HoneyStage.Carried)
                return;

            PinHoney(SlotHoneyTable, true);
            HoneyStageValue = HoneyStage.OnTable;
        }

        /// <summary>
        /// Master only, for the bot camper: nobody stole it while he watched, so he eats his honey from within <paramref name="reach"/> m.
        /// No honey trap after that in act 1 (the jar goes back into the caravan, empty).
        /// </summary>
        public bool BotEatHoney(Vector3 position, float reach)
        {
            var honey = GetIngredient(TrapKind.Honey);
            if (!_isSpawned || !HasStateAuthority || !HoneyRoutine || HoneyStageValue != HoneyStage.OnTable
                || !honey.IsPinnedTo(this, SlotHoneyTable))
                return false;

            var offset = honey.transform.position - position;
            offset.y = 0f;
            if (offset.sqrMagnitude > reach * reach)
                return false;

            PinHoney(SlotHoneyHome);
            HoneyStageValue = HoneyStage.Eaten;
            return true;
        }

        // Authority: the honey jar leaves any hands and rests in one of its slots (hidden in the caravan, or on the side table).
        // <paramref name="owned"/>: he set it there himself (or it went back to him while the act is on), so a gnome taking it off is
        // a steal (score), like taking what a camper player held. Never on a return after the act, or a steal could be farmed.
        private void PinHoney(int slot, bool owned = false)
        {
            var honey = GetIngredient(TrapKind.Honey);
            if (honey == null)
                return;

            PinHere(honey, slot);
            if (owned && slot == SlotHoneyTable && !HoneyStealScored)
                honey.MarkCamperOwned();
            _ingredientTouched[(int)TrapKind.Honey] = false;
            _ingredientRestSince[(int)TrapKind.Honey] = -1f;
        }

        private void Burst(TrapKind trap)
        {
            DisasterCount++;
            SabotageMask = ActRules.MarkSabotaged(SabotageMask, MatchAct.ForStep(StepValue));
            LastBurst = trap;
            BurstSeq++;
        }

        /// <summary>A gnome already hit the camper with a thrown item this match (the gnomes' first mission is done).</summary>
        public bool CamperHit => _isSpawned && CamperHitScored;

        /// <summary>
        /// The gnomes' first mission, before the honey (Bryan, 2026-12-17): find a fruit and throw it at the camper, so they learn that it
        /// angers him. Open from the start of the first act until somebody hits him, or until the honey is stolen anyway.
        /// </summary>
        public bool FirstHitMissionOn => _isSpawned && !CamperHitScored && StepValue <= RepairStep.Repair && HoneyStageValue < HoneyStage.Taken;

        /// <summary>Authority: a thrown item (or a tin can) hit the camper, bot or human.</summary>
        public void ScoreCamperHit()
        {
            if (_isSpawned && HasStateAuthority)
                CamperHitScored = true;
        }

        /// <summary>The oil and the tools wait on the work bench from the start (the scene has their two bench points).</summary>
        public bool SuppliesOnBench => _suppliesOnBench && _oil != null && _tools != null && _pinPoints != null
                                       && _pinPoints.Length > SlotTools && _pinPoints[SlotOil] != null && _pinPoints[SlotTools] != null;

        // The oil or the tools were used: with the supplies on the bench they stay (or go back) on their bench point, so the camper
        // never has to fetch them again; otherwise they go back to where they started.
        private void UseUpSupply(Carryable item, int slot)
        {
            if (SuppliesOnBench)
                PinHere(item, slot);
            else
                UseUp(item);
        }

        // An item that was used (the oil poured, an ingredient planted) goes back to where it started.
        private static void UseUp(Carryable item)
        {
            if (item == null)
                return;

            item.ForceReleaseAll();
            item.ClearBotHold();
            item.Unpin();
            item.ResetForMatch();
        }

        private RepairSpot FindSpot(RepairSpotKind kind) => kind switch
        {
            RepairSpotKind.Hood => _hood,
            RepairSpotKind.Bench => _bench,
            RepairSpotKind.Door => _door,
            RepairSpotKind.Exhaust => _exhaust,
            _ => null,
        };

        #endregion

        #region Simulation (authority)

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority)
                return;

            if (_pinEngineNextTick && _engine != null)
            {
                _pinEngineNextTick = false;
                _engine.ForceReleaseAll();
                _engine.ClearBotHold();
                _engine.Pin(this, SlotEngineInCar);
            }

            if (_pinSuppliesNextTick)
            {
                _pinSuppliesNextTick = false;
                if (SuppliesOnBench)
                {
                    PinHere(_oil, SlotOil);
                    PinHere(_tools, SlotTools);
                }
            }

            KeepHoneyInPlace();

            if (MatchManager.Instance == null || MatchManager.Instance.Phase != MatchPhase.Playing)
                return;

            // A human camper has no honey break: from the start of the act his honey is on the side table, for the gnomes (the honey
            // comes first, Bryan 2026-12-17). The same when no bot plays it (none spawned, or his honey break is switched off).
            if (HoneyRoutine && StepValue <= RepairStep.Repair && HoneyStageValue == HoneyStage.InCamper && !BotPlaysHoneyBreak)
                PutHoneyOnTable();

            UpdateIngredients();
            UpdateTrapObjectives();
            UpdatePants();
        }

        // Authority, every tick: the honey is where its stage says, whatever happened in between (a match reset, a new master that
        // missed the reset, the jar lost off the map and put back at its start pose inside the caravan). Hidden: pinned in the
        // caravan. On the table: pinned there unless a gnome holds it (the ingredients pass marks it taken). Back loose at the
        // caravan in hand stages: it goes to the table instead (the gnomes cannot reach it in there).
        private void KeepHoneyInPlace()
        {
            if (!HoneyRoutine)
                return;

            var honey = GetIngredient(TrapKind.Honey);
            if (honey.IsHeld || honey.Inert && !honey.IsPinned)
                return; // In someone's hands (a gnome's, or the bot's).

            switch (HoneyStageValue)
            {
                case HoneyStage.InCamper when !honey.IsPinnedTo(this, SlotHoneyHome):
                case HoneyStage.Eaten when !honey.IsPinnedTo(this, SlotHoneyHome):
                    PinHoney(SlotHoneyHome);
                    break;
                case HoneyStage.OnTable when !honey.IsPinnedTo(this, SlotHoneyTable):
                    PinHoney(SlotHoneyTable, HoneyActOn);
                    break;
                // The "his jar" mark lives on the master only: a new master marks the jar already on his table again, or the first steal
                // after a host change would not score.
                case HoneyStage.OnTable when HoneyActOn && !HoneyStealScored && !honey.LastHeldByCamper:
                    honey.MarkCamperOwned();
                    break;
                // A stolen jar lost off the map (respawned at its start, in the caravan): to the gnomes' hiding place, not his table.
                case HoneyStage.Taken when _stolenHoneyStays && HoneyActOn && HasHoneySafe && !honey.IsPinned
                                           && NearHoneyHome(honey.transform.position):
                    honey.PlaceAt(HoneySafePoint + Vector3.up * 0.3f, honey.transform.rotation);
                    break;
                case HoneyStage.Carried or HoneyStage.Taken when !honey.IsPinned && NearHoneyHome(honey.transform.position):
                    PinHoney(SlotHoneyTable, HoneyActOn);
                    HoneyStageValue = HoneyStage.OnTable;
                    break;
                // A stolen jar dropped back on his table (resting there half a second) is simply his honey on the table again, not
                // "gone" for the 20 s return.
                case HoneyStage.Taken when HoneyActOn && !honey.IsPinned && RestingOnHoneyTable(honey):
                    PinHoney(SlotHoneyTable, true);
                    HoneyStageValue = HoneyStage.OnTable;
                    break;
            }
        }

        private bool RestingOnHoneyTable(Carryable honey)
        {
            var since = _ingredientRestSince[(int)TrapKind.Honey];
            if (since < 0f || Time.time - since < 0.5f)
                return false;
            var offset = honey.transform.position - HoneyTablePoint;
            return Mathf.Abs(offset.y) < 0.4f && offset.x * offset.x + offset.z * offset.z < 0.5f * 0.5f;
        }

        /// <summary>
        /// Any peer: the bot camper plays the honey break in this match (else the honey comes out to the table by itself at the Repair
        /// step). The one place this is decided: the HUD, the camper's prompts and the gnome bots all read it. The switch is serialized
        /// on the bot's prefab, so every peer agrees.
        /// </summary>
        public bool HoneyBreakByBot => HoneyRoutine && BotPlaysHoneyBreak;

        private static bool BotPlaysHoneyBreak =>
            MatchManager.Instance != null && MatchManager.Instance.HasBotCamper && BetterTogether.Bot.CampistaBot.Instance != null
            && BetterTogether.Bot.CampistaBot.Instance.PlaysHoneyBreak;

        // The gnomes' hiding place holds this point (a jar at rest there).
        private bool InHoneySafe(Vector3 position)
        {
            if (!HasHoneySafe)
                return false;
            var offset = position - _honeySafe.position;
            return HoneyStash.InHidingPlace(offset.x, offset.y, offset.z, _honeySafeRadius, _honeySafeHeight);
        }

        // The hidden home is inside the caravan's body: only a jar that really came back there (a respawn) is that close; one dropped
        // against the caravan's side by its door is not.
        private bool NearHoneyHome(Vector3 position) => (position - _pinPoints[SlotHoneyHome].position).sqrMagnitude < 0.3f * 0.3f;

        private void UpdateTrapObjectives()
        {
            var honey = GetIngredient(TrapKind.Honey);
            if (HasHoneySafe && honey != null)
            {
                var hiddenStep = HoneyHidingStep;
                if (HoneyStashed) hiddenStep = 3;
                else if (honey.IsHeldByGnomes)
                {
                    var offset = honey.transform.position - HoneySafePoint;
                    offset.y = 0f;
                    hiddenStep = Mathf.Max(hiddenStep, offset.sqrMagnitude <= HoneySafeRadius * HoneySafeRadius ? 2 : 1);
                }
                TrapObjectiveSteps = (byte)((TrapObjectiveSteps & ~0x30) | (hiddenStep << 4));
            }
            for (var trap = TrapKind.Honey; trap <= TrapKind.Cone; trap++)
            {
                var item = GetIngredient(trap);
                if (item == null || !item.IsHeldByGnomes || IsArmed(trap)) continue;
                if (trap == TrapKind.Honey && HoneyRoutine && !EngineReadyForHoney) continue;
                var spot = trap == TrapKind.Honey ? EngineSpot : Exhaust;
                if (spot == null) continue;
                var step = ObjectiveStep(trap);
                if (step == 3)
                {
                    if (!WindowOpen(trap)) continue;
                    step = 0;
                }
                var offset = item.transform.position - spot.Position;
                offset.y = 0f;
                SetObjectiveStep(trap, Mathf.Max(step, offset.sqrMagnitude <= _reach * _reach ? 2 : 1));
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

                // The camper's honey (honey break): it is his until a gnome holds it. Hidden, in his hand, on his table or dropped by him
                // (he picks it up again), it stays where it is; once taken, a jar left lying around goes back to his side table.
                if (i == (int)TrapKind.Honey && HoneyRoutine)
                {
                    if (item.IsHeldByGnomes && HoneyStageValue is HoneyStage.Carried or HoneyStage.OnTable)
                    {
                        // Only a grab off his table uses up the match's one scored steal: a jar he dropped while carrying it was never
                        // marked as his, so that grab scored nothing and must not spend it.
                        if (HoneyStageValue == HoneyStage.OnTable)
                            HoneyStealScored = true;
                        HoneyStageValue = HoneyStage.Taken;
                    }
                    // Resting in the gnomes' hiding place: it stays there, hidden from him, for the rest of the act.
                    var hidden = HoneyStageValue == HoneyStage.Taken && !item.IsPinned && !item.IsHeld && !item.Inert
                                 && InHoneySafe(item.transform.position);
                    if (HoneyHidden != hidden)
                        HoneyHidden = hidden;
                    if (HoneyStageValue != HoneyStage.Taken || item.IsPinned || hidden)
                    {
                        _ingredientTouched[i] = false;
                        _ingredientRestSince[i] = -1f;
                        continue;
                    }

                    // Taken and loose: always counts as touched (a new master did not see the gnome carry it).
                    _ingredientTouched[i] = true;

                    // Stolen and dropped while the act is on (a gnome let it go, or lost it when the camper caught it): it stays where
                    // it fell (_stolenHoneyStays). Its rest time is still kept: a jar put back on his own table becomes his again.
                    if (_stolenHoneyStays && HoneyActOn)
                    {
                        if (item.IsHeld || item.Inert)
                            _ingredientRestSince[i] = -1f;
                        else if (_ingredientRestSince[i] < 0f)
                            _ingredientRestSince[i] = Time.time;
                        continue;
                    }
                }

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
                else if (HoneyStash.GoesBackToTable(false, Time.time - _ingredientRestSince[i], _ingredientReturn))
                {
                    if (i == (int)TrapKind.Honey && HoneyRoutine && HoneyActOn)
                    {
                        PinHoney(SlotHoneyTable, true); // Back on his table: he guards it again.
                        HoneyStageValue = HoneyStage.OnTable;
                    }
                    else if (i == (int)TrapKind.Honey && HoneyRoutine)
                        PinHoney(SlotHoneyHome); // The act is over: it goes back into the caravan, out of reach (no second steal).
                    else
                        item.ResetForMatch();
                    if (ObjectiveStep((TrapKind)i) < 3) SetObjectiveStep((TrapKind)i, 0);
                    _ingredientTouched[i] = false;
                    _ingredientRestSince[i] = -1f;
                }
            }
        }

        #endregion
    }
}
