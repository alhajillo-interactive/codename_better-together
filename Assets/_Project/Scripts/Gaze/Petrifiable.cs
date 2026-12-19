using System.Collections.Generic;
using BetterTogether.Audio;
using BetterTogether.Bot.Logic;
using BetterTogether.Diagnostics;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Networking;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Gaze
{
    /// <summary>
    /// A player that freezes while a camper keeps it locked (see <see cref="CamperGaze"/>), or when the bot camper photographs
    /// or grabs it. The camper decides who is locked; the owner of this player freezes it once the lock is full and publishes
    /// <see cref="IsPetrified"/>. Once petrified the player stays stone, even if the camper looks away, until it breaks free,
    /// is kicked free or the stone breaks by itself (and never between matches). Ways out, all played by the owner:
    /// - on the ground: the needle minigame, Space (or the left click) with the needle in the green;
    /// - in the camper's hands: mashing Space fills a meter that drains by itself; full = free, hopping out to his side;
    /// - in the cage (no longer stone): the needle minigame again, harder; the cage opens through GnomeCage.RPC_RequestSelfFree.
    ///   A bot gnome walks out after a while.
    /// Every client tints a petrified player like stone.
    /// The press that frees the gnome doesn't also do something else: the press is only counted here in Update (while still
    /// stone), and the release happens in a later FixedUpdateNetwork, in a frame where WasPressedThisFrame is already false.
    /// </summary>
    [RequireComponent(typeof(PlayerMovement))]
    [DefaultExecutionOrder(100)]
    public class Petrifiable : NetworkBehaviour
    {
        [Tooltip("Heights above the feet that are checked; seeing any of them counts (e.g. feet and head).")]
        [SerializeField] private float[] _checkHeights = { 0.1f, 0.4f };
        [Tooltip("Height of the head above the feet; markers float above it.")]
        [SerializeField] private float _headHeight = 0.7f;
        [Tooltip("Warning level shown when the player is inside a camper's cone but not locked.")]
        [Range(0f, 1f)]
        [SerializeField] private float _coneWarning = 0.6f;

        [Header("Break free: the stone minigame (Docs/diseno-partida.md §8)")]
        [Tooltip("Clicks inside the green zone needed to break free.")]
        [SerializeField, Range(1, 9)] private int _hitsToBreak = 3;
        [Tooltip("Seconds after which the stone breaks by itself.")]
        [SerializeField, Min(1f)] private float _stoneSeconds = 20f;
        [Tooltip("Sweeps per second of the needle across the bar (there and back is two).")]
        [SerializeField, Min(0.1f)] private float _needleSpeed = 0.9f;
        [Tooltip("Extra needle speed for every miss since the last hit (fraction of the base speed). A hit brings it back to the base speed.")]
        [SerializeField, Min(0f)] private float _missSpeedUp = 0.2f;
        [Tooltip("Most extra speed misses can add in all (fraction of the base speed): 0.5 = never more than 1.5 times as fast.")]
        [SerializeField, Min(0f)] private float _maxMissSpeedUp = 0.5f;
        [Tooltip("Extra room on each side of the green zone for a press (fraction of the bar), so a press the player saw in the green is not lost to a frame of lag. Stone and cage.")]
        [SerializeField, Range(0f, 0.1f)] private float _pressGrace = 0.03f;
        [Tooltip("Width of the green zone, as a fraction of the bar.")]
        [SerializeField, Range(0.05f, 0.9f)] private float _greenWidth = 0.22f;
        [Tooltip("Extra width of the green zone for every teammate's help (fraction of the bar), up to the cap below.")]
        [SerializeField, Range(0f, 0.5f)] private float _helpWidth = 0.12f;
        [Tooltip("Widest the green zone gets with help (fraction of the bar).")]
        [SerializeField, Range(0.1f, 1f)] private float _maxGreenWidth = 0.5f;
        [Tooltip("Meter filled by one press while the camper carries this gnome (mash Space to break free).")]
        [SerializeField, Range(0.01f, 1f)] private float _strugglePerPress = 0.09f;
        [Tooltip("How much of the struggle meter drains each second: only quick, steady mashing fills it.")]
        [SerializeField, Min(0f)] private float _struggleDrain = 0.35f;
        [Tooltip("Seconds between two counted hits of a bot gnome (a skilled player needs about 3-4 s for three).")]
        [SerializeField, Min(0.1f)] private float _botHitInterval = 1.2f;
        [Header("Escape from the cage")]
        [Tooltip("Hits in the green needed to open the cage from inside.")]
        [SerializeField, Range(1, 9)] private int _cageHitsToEscape = 3;
        [Tooltip("Width of the green zone in the cage, as a fraction of the bar (narrower than the stone's).")]
        [SerializeField, Range(0.05f, 0.9f)] private float _cageGreenWidth = 0.16f;
        [Tooltip("Sweeps per second of the needle in the cage.")]
        [SerializeField, Min(0.1f)] private float _cageNeedleSpeed = 1.1f;
        [Tooltip("Seconds in the cage before the minigame starts (the camper gets to walk away).")]
        [SerializeField, Min(0f)] private float _cageWarmup = 2f;
        [Tooltip("Seconds a bot gnome stays in the cage before it gets itself out (its teammates may free it sooner).")]
        [SerializeField, Min(1f)] private float _botCageSeconds = 15f;

        [Header("Release")]
        [Tooltip("Seconds the camper can't lock this player after it broke free.")]
        [SerializeField] private float _releaseImmunity = 2.5f;
        [Tooltip("Forward speed of the hop when released.")]
        [SerializeField] private float _hopForward = 2f;
        [Tooltip("Upward speed of the hop when released.")]
        [SerializeField] private float _hopUp = 2.5f;
        [Tooltip("Seconds without control after the hop.")]
        [SerializeField] private float _hopStun = 0.25f;

        [Header("Stone look")]
        [Tooltip("Root of the visual; every renderer below it is tinted.")]
        [SerializeField] private Transform _visual;
        [Tooltip("Garden-figurine plaster colour (#EFE6D6) the body turns into.")]
        [SerializeField] private Color _stoneColor = new(0.937f, 0.902f, 0.839f);
        [Tooltip("How much of the plaster colour replaces the original at full stone: 1 = flat plaster, lower lets the hat colour still read.")]
        [SerializeField, Range(0f, 1f)] private float _stoneStrength = 0.8f;
        [Tooltip("Seconds the stone tint takes to sweep from the feet to the head (and back when freed).")]
        [SerializeField] private float _sweepTime = 0.4f;
        [Tooltip("Height fraction of the body that is mid-blend at any moment; bigger = softer sweep edge.")]
        [Range(0.05f, 1f)]
        [SerializeField] private float _sweepBand = 0.35f;

        [Header("Sound")]
        [Tooltip("Tension sting when the camper locks onto you. Only you hear it; set the cue to not Spatial.")]
        [SerializeField] private SoundCue _watchedSfx;
        [Tooltip("Heard by everyone when this player turns to stone.")]
        [SerializeField] private SoundCue _petrifySfx;
        [Tooltip("Each press while frozen. Only you hear it; set the cue to not Spatial.")]
        [SerializeField] private SoundCue _pressSfx;
        [Tooltip("Each press outside the green in the needle minigames (stone and cage). Only you hear it; set the cue to not Spatial.")]
        [SerializeField] private SoundCue _missSfx;
        [Tooltip("Heard by everyone when this player breaks free.")]
        [SerializeField] private SoundCue _releaseSfx;
        [Tooltip("Looping 2D source: the stone hum while you are stone or locked in the cage (the escape minigame). Only you hear it. May be empty.")]
        [SerializeField] private AudioSource _stoneLoop;
        [Tooltip("Volume of the stone hum.")]
        [SerializeField, Range(0f, 1f)] private float _stoneLoopVolume = 0.45f;

        private static readonly List<Petrifiable> _all = new();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        // The gnome models use the project's watercolor shader, whose tint has its own name.
        private static readonly int WatercolorColorId = Shader.PropertyToID("_WatercolorBaseColor");

        private PlayerMovement _movement;
        private GnomeStack _stack;
        private Renderer[] _renderers;
        // One slot per tintable material (renderer + submesh): which colour property it has and its original value.
        private int[] _slotRenderer;
        private int[] _slotMaterial;
        private int[] _slotColorId;
        private Color[] _originalColors;
        private float[] _relativeHeights; // 0 = feet, 1 = head, per renderer: when the sweep reaches it.
        private MaterialPropertyBlock _block;
        private float _focusHeight;
        private float _stoneAmount;
        private Color _overlayTint = Color.white;
        private float _overlayAmount;
        private int _pendingHits;
        private float _nextBotHit;
        // Owner only, presentation of the minigames: the needles, the green zones and the struggle meter are local (only the
        // stone's hits and the cage's opening are replicated).
        private readonly NeedleGauge _stoneGauge = new();
        private readonly NeedleGauge _cageGauge = new();
        private readonly StruggleMeter _struggle = new();
        private float _cagedSince = -1f;
        private float _cageRequestedAt = -1f;
        private float _botCagedSince = -1f;
        private float _botCageRequestedAt = -1f;
        // Owner only: extra green width from teammates' help in this stone.
        private float _helpBonus;
        private bool _wasLocked;
        private bool _isSpawned;
        private bool _lastPetrified;
        private bool _stoneSnapped; // The first Render after spawn sets the tint without a sweep (late joiners).
        private GnomeCapture _capture;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private float _freezeStartTime; // Owner only, telemetry: when the current freeze began.
#endif

        public static Petrifiable Local { get; private set; }

        /// <summary>Every spawned petrifiable player, local and remote.</summary>
        public static IReadOnlyList<Petrifiable> All => _all;

        [Networked] public NetworkBool IsPetrified { get; private set; }
        // The minigame: cracks so far and when the stone breaks by itself. Written only on a hit, a freeze or a release.
        [Networked] private byte Hits { get; set; }
        [Networked] private TickTimer StoneTimer { get; set; }
        [Networked] private TickTimer GazeImmunity { get; set; }

        /// <summary>Safe to read at any time, unlike <see cref="IsPetrified"/> which needs a spawned object.</summary>
        public bool IsStone => _isSpawned && IsPetrified;

        public bool IsAvailable => _isSpawned;

        /// <summary>True while held as stone, itself or by a frozen tower below. Safe to read at any time.</summary>
        public bool IsHeldStone => _isSpawned && HoldsStill;

        // Stone itself, or riding on a tower whose base (or anyone below) is stone: held still and tinted like stone.
        private bool HoldsStill => (bool)IsPetrified || (_stack != null && _stack.IsTowerFrozen);

        /// <summary>True while the camper cannot lock this player (just broke free or was kicked free).</summary>
        public bool IsGazeImmune => _isSpawned && (!GazeImmunity.ExpiredOrNotRunning(Runner) || IsLockedInCage);

        /// <summary>True while a cage holds this player: it has no time limit, so it stays out of reach of the camera until freed.</summary>
        public bool IsLockedInCage => _isSpawned && GnomeCage.IsCaged(Object.Id);

        /// <summary>Cracks so far in the current stone, or hits in the cage's minigame while caged (0 otherwise).</summary>
        public int StoneHits => IsLockedInCage ? _cageGauge.Hits : IsStone ? Hits : 0;

        /// <summary>Cracks needed to break free (hits needed to open the cage while caged).</summary>
        public int HitsToBreak => IsLockedInCage ? _cageHitsToEscape : _hitsToBreak;

        /// <summary>0..1 progress toward breaking free (the struggle meter while carried, the cage's hits while caged).</summary>
        public float BreakFraction => IsLockedInCage ? Mathf.Clamp01((float)_cageGauge.Hits / _cageHitsToEscape)
            : !IsStone ? 0f
            : IsStruggling ? Mathf.Max(_struggle.Progress, (float)Hits / _hitsToBreak)
            : Mathf.Clamp01((float)Hits / _hitsToBreak);

        /// <summary>Seconds until the stone breaks by itself (0 when not stone).</summary>
        public float StoneRemaining => IsStone ? StoneTimer.RemainingTime(Runner) ?? 0f : 0f;

        /// <summary>Stone in the camper's hands: mashing Space breaks free (no needle).</summary>
        public bool IsStruggling => IsStone && _capture != null && _capture.IsCarried;

        /// <summary>Owner presentation: caged and the cage's minigame has started (after a short wait).</summary>
        public bool CageMinigameReady => IsLockedInCage && _cagedSince >= 0f && Time.time - _cagedSince >= _cageWarmup;

        /// <summary>Owner presentation: where the needle is on the bar (0..1).</summary>
        public float Needle => IsLockedInCage ? _cageGauge.Needle : _stoneGauge.Needle;

        /// <summary>Owner presentation: centre and width of the green zone on the bar (0..1).</summary>
        public float GreenCenter => IsLockedInCage ? _cageGauge.GreenCenter : _stoneGauge.GreenCenter;
        public float GreenWidth => IsLockedInCage ? _cageGreenWidth : Mathf.Min(_maxGreenWidth, _greenWidth + _helpBonus);

        /// <summary>Owner only: misses in the needle minigames (stone and cage), for HUD feedback (a miss speeds the needle up).</summary>
        public int MissCount { get; private set; }

        /// <summary>The camper gaze that currently locks this player, if any.</summary>
        public CamperGaze LockedBy
        {
            get
            {
                foreach (var gaze in CamperGaze.All)
                {
                    if (gaze != null && gaze.LockedTarget == this)
                        return gaze;
                }

                return null;
            }
        }

        /// <summary>Where the gaze aims for scoring: between the checked heights.</summary>
        public Vector3 FocusPoint => transform.position + Vector3.up * _focusHeight;

        /// <summary>Top of the head; markers float above it.</summary>
        public Vector3 HeadPosition => transform.position + Vector3.up * _headHeight;

        /// <summary>Owner only: a camper has this player locked but it is not frozen yet.</summary>
        public bool IsWatched { get; private set; }

        /// <summary>Owner only: this player is the camper's locked target.</summary>
        public bool IsLockTarget { get; private set; }

        /// <summary>Owner only: 0..1 warning for the HUD (lock fill, or a fixed low value inside a cone).</summary>
        public float WarningProgress { get; private set; }

        /// <summary>Owner only: total key presses counted while frozen, for HUD feedback.</summary>
        public int PressCount { get; private set; }

        /// <summary>Owner only: how many times this player was set free, for HUD feedback.</summary>
        public int ReleaseCount { get; private set; }

        /// <summary>Root of the visual (renderers only); presentation code may offset it briefly, never the networked root.</summary>
        public Transform Visual => _visual;

        /// <summary>Cached disguise component of this gnome (null on players without one).</summary>
        public GardenDisguise Disguise { get; private set; }

        /// <summary>
        /// Presentation: a non-stone tint (e.g. the garden disguise) blended over the original colours by <paramref name="amount"/>.
        /// This component is the single owner of the renderers' property block; stone is composed on top of the overlay.
        /// </summary>
        public void SetOverlayTint(Color tint, float amount)
        {
            if (_overlayAmount == amount && _overlayTint == tint)
                return;

            _overlayTint = tint;
            _overlayAmount = amount;
            ApplyStone();
        }

        private void Awake()
        {
            _movement = GetComponent<PlayerMovement>();
            Disguise = GetComponent<GardenDisguise>();
            _stack = GetComponent<GnomeStack>();
            TryGetComponent(out _capture);
            _block = new MaterialPropertyBlock();
            _renderers = _visual != null ? _visual.GetComponentsInChildren<Renderer>() : new Renderer[0];
            BuildTintSlots();

            ComputeRelativeHeights();

            var sum = 0f;
            foreach (var height in _checkHeights)
                sum += height;
            _focusHeight = _checkHeights.Length > 0 ? sum / _checkHeights.Length : 0.25f;
        }

        public override void Spawned()
        {
            _isSpawned = true;
            _stoneSnapped = false;
            _lastPetrified = IsPetrified; // Late joiners don't hear a freeze that already happened.
            _all.Add(this);
            if (!HasStateAuthority)
                return;

            MatchManager.OnGameStarted += HandleGameStarted;
            if (!PlayerCharacter.IsLocalHumanObject(this))
                return;

            Local = this;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _isSpawned = false;
            _all.Remove(this);
            MatchManager.OnGameStarted -= HandleGameStarted;
            if (Local == this)
                Local = null;
        }

        private void HandleGameStarted() { }

        /// <summary>True if any checked point of this player is inside the gaze's cone (optionally widened) with a clear line.</summary>
        public bool IsVisibleTo(CamperGaze gaze, float extraAngle = 0f, float extraRange = 0f)
        {
            if (gaze == null || !_isSpawned)
                return false;

            var feet = transform.position;
            foreach (var height in _checkHeights)
            {
                if (gaze.CanSee(feet + Vector3.up * height, transform, extraAngle, extraRange))
                    return true;
            }

            return false;
        }

        /// <summary>The bot camper's flash reached this gnome. Its owner decides, with the same rules as the camera.</summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_BotFreeze()
        {
            var match = MatchManager.Instance;
            if (IsPetrified || IsGazeImmune || GnomeCage.IsCaged(Object.Id) || match == null || match.Phase != MatchPhase.Playing)
                return;

            BeginFreeze();
            _movement.IsFrozen = true;
        }

        /// <summary>
        /// The bot camper grabs this gnome to take it to the cage. Its owner decides, like the photo: in play, not caged, not just
        /// freed (immune) and not part of a tower. The grab holds it still (stone) for the carry; mashing Space breaks free.
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_BotGrab()
        {
            if (!CanBeGrabbed)
                return;

            BeginFreeze();
            _movement.IsFrozen = true;
        }

        /// <summary>Mirror of <see cref="RPC_BotGrab"/>'s rule, for the camper's decision. Safe to read at any time.</summary>
        public bool CanBeGrabbed
        {
            get
            {
                var match = MatchManager.Instance;
                if (!_isSpawned || IsPetrified || IsGazeImmune || match == null || match.Phase != MatchPhase.Playing)
                    return false;
                return _stack == null || (!_stack.IsRiding && _stack.RidersAbove == 0);
            }
        }

        /// <summary>
        /// A teammate helps (Docs/diseno-partida.md §8): the green zone of the minigame gets wider. Its owner, who plays the minigame,
        /// decides: stone, not caged. A bot owner (no minigame to widen) gets a crack instead.
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_RescueStone()
        {
            if (!IsPetrified || GnomeCage.IsCaged(Object.Id))
                return;

            if (TryGetComponent<PlayerCharacter>(out var character) && character.IsBotSimulated)
                _pendingHits++;
            else
                _helpBonus = Mathf.Min(_maxGreenWidth - _greenWidth, _helpBonus + _helpWidth);
        }

        /// <summary>Owner only: frees a stone gnome that was put in the cage, silently (no release count or sound), with immunity.</summary>
        public void ReleaseForCage(float immunitySeconds)
        {
            if (!_isSpawned || !HasStateAuthority)
                return;

            if (IsPetrified)
                ClearStone("cage");
            GazeImmunity = TickTimer.CreateFromSeconds(Runner, immunitySeconds);
        }

        /// <summary>Owner only (called by the kick): frees the statue, grants immunity and forgets the break progress.</summary>
        public void ForceRelease(float immunitySeconds)
        {
            if (!_isSpawned || !HasStateAuthority)
                return;

            if (IsPetrified)
                Release(immunitySeconds, false);
            else
                GazeImmunity = TickTimer.CreateFromSeconds(Runner, immunitySeconds);
        }

        /// <summary>
        /// Bot verb (owner of a bot only): a click in the minigame while stone (not while caged). A bot lands one hit every
        /// <c>_botHitInterval</c> seconds, like a skilled player. FixedUpdateNetwork applies it. Returns whether it was counted.
        /// </summary>
        public bool BotPress()
        {
            if (!_isSpawned || !IsPetrified || GnomeCage.IsCaged(Object.Id) || Time.time < _nextBotHit)
                return false;

            if (!TryGetComponent<PlayerCharacter>(out var character) || !character.IsBotSimulated)
                return false;

            _nextBotHit = Time.time + _botHitInterval;
            _pendingHits++;
            PressCount++;
            return true;
        }

        // Owner only, every frame: local input and presentation. Nothing networked is written here; the presses
        // are counted and handed to FixedUpdateNetwork, which owns the state.
        private void Update()
        {
            if (Local != this)
                return;

            var locker = LockedBy;
            var locked = locker != null;
            if (locked && !_wasLocked)
                _watchedSfx.Play(); // Only this gnome hears it (2D), like the HUD warning.

            _wasLocked = locked;
            IsLockTarget = locked;

            var dt = Time.deltaTime;
            var caged = GnomeCage.IsCaged(Object.Id);
            if (IsPetrified && !caged)
            {
                if (IsStruggling)
                    TickStruggle(dt);
                else
                {
                    _struggle.Reset();
                    TickMinigame(dt);
                }
            }
            else
            {
                _stoneGauge.Reset(_stoneGauge.GreenCenter);
                _struggle.Reset();
                _helpBonus = 0f;
            }

            if (caged)
                TickCage(dt);
            else
            {
                _cagedSince = -1f;
                _cageRequestedAt = -1f;
            }

            _movement.IsFrozen = HoldsStill || _movement.IsCaptured;
            IsWatched = locked && !IsPetrified;
            WarningProgress = ComputeWarning(locker, IsGazeImmune);
        }

        // Owner only: freezes the player when the camper's lock is full, applies the buffered presses and releases it.
        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority)
                return;

            var hits = _pendingHits;
            _pendingHits = 0;

            // Nobody is stone between matches, and the gaze can't freeze anyone in the lobby or the countdown.
            var match = MatchManager.Instance;
            var betweenMatches = match != null && (match.Phase == MatchPhase.Waiting || match.Phase == MatchPhase.Countdown);
            if (betweenMatches && IsPetrified)
                ClearStone("reset");

            var locker = LockedBy;
            var shouldFreeze = !betweenMatches && locker != null && locker.LockProgress >= 1f && !IsGazeImmune
                              && !GnomeCage.IsCaged(Object.Id); // A caged gnome can't be frozen again: it would mash its way out.
            if (shouldFreeze && !IsPetrified)
                BeginFreeze();

            if (IsPetrified)
            {
                // A new authority (master change, e.g. a bot gnome) never ran BeginFreeze: give it the full stone time.
                if (!StoneTimer.IsRunning)
                    StoneTimer = TickTimer.CreateFromSeconds(Runner, _stoneSeconds);
                UpdateBreaking(hits);
            }

            TickBotCage();
            _movement.IsFrozen = HoldsStill || _movement.IsCaptured;
        }

        // Authority of a bot gnome: after a while in the cage it gets itself out (its teammates may free it sooner).
        private void TickBotCage()
        {
            if (!GnomeCage.IsCaged(Object.Id) || !TryGetComponent<PlayerCharacter>(out var character) || !character.IsBotSimulated)
            {
                _botCagedSince = -1f;
                _botCageRequestedAt = -1f;
                return;
            }

            if (_botCagedSince < 0f)
                _botCagedSince = Time.time;
            if (Time.time - _botCagedSince < _botCageSeconds || Time.time - _botCageRequestedAt < 1f)
                return;

            _botCageRequestedAt = Time.time;
            RequestCageOpen();
        }

        private void RequestCageOpen()
        {
            var cage = GnomeCage.FindHolding(Object.Id);
            if (cage != null && cage.CanSelfFree(Object.Id))
                cage.RPC_RequestSelfFree(Object.Id);
        }

        private void BeginFreeze()
        {
            Hits = 0;
            StoneTimer = TickTimer.CreateFromSeconds(Runner, _stoneSeconds);
            IsPetrified = true;
            _petrifySfx.PlayAt(transform.position);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _freezeStartTime = Time.time;
            if (Telemetry.Enabled) Telemetry.Begin("freeze_start").Int("gnome", Object.StateAuthority.PlayerId).CamperOffset(transform).Send();
#endif
        }

        private void UpdateBreaking(int hits)
        {
            if (hits > 0)
                Hits = (byte)Mathf.Min(255, Hits + hits);

            if (Hits >= _hitsToBreak || StoneTimer.Expired(Runner))
                Release(_releaseImmunity, true);
        }

        // Owner only, every frame while stone on the ground: the needle sweeps; a press in the green is a crack, a miss speeds it up.
        private void TickMinigame(float dt)
        {
            _stoneGauge.Tick(dt, _needleSpeed, _missSpeedUp, _maxMissSpeedUp);
            if (Local != this || !ClickIntent.PrimaryPressed(ClickAction.Minigame))
                return;

            if (_stoneGauge.Press(GreenWidth, Random.value, _pressGrace))
            {
                _pendingHits++;
                PressCount++;
                _pressSfx.Play();
            }
            else
            {
                MissCount++;
                _missSfx.Play();
            }
        }

        // Owner only, every frame while the camper carries this stone: every press fills the meter, which drains by itself;
        // full = all the cracks at once (FixedUpdateNetwork releases it with the hop out of his hands).
        private void TickStruggle(float dt)
        {
            _struggle.Tick(dt, _struggleDrain);
            if (Local != this || !ClickIntent.PrimaryPressed(ClickAction.Minigame))
                return;

            PressCount++;
            _pressSfx.Play();
            if (_struggle.Press(_strugglePerPress))
            {
                _pendingHits += _hitsToBreak;
                _struggle.Reset();
            }
        }

        // Owner only, every frame in the cage: after a short wait the needle sweeps; enough hits in the green open the cage.
        private void TickCage(float dt)
        {
            if (_cagedSince < 0f)
            {
                _cagedSince = Time.time;
                _cageGauge.Reset(0.25f + Random.value * 0.5f);
            }

            if (!CageMinigameReady)
                return;

            _cageGauge.Tick(dt, _cageNeedleSpeed, _missSpeedUp, _maxMissSpeedUp);
            // Enough hits: ask the cage to open (asked again every second until it does, in case a request was lost or refused).
            if (_cageGauge.Hits >= _cageHitsToEscape)
            {
                if (Time.time - _cageRequestedAt >= 1f)
                {
                    _cageRequestedAt = Time.time;
                    RequestCageOpen();
                }

                return;
            }

            if (!ClickIntent.PrimaryPressed(ClickAction.Minigame))
                return;

            if (_cageGauge.Press(_cageGreenWidth, Random.value, _pressGrace))
            {
                PressCount++;
                _pressSfx.Play();
            }
            else
            {
                MissCount++;
                _missSfx.Play();
            }
        }

        private void Release(float immunitySeconds, bool hop)
        {
            ClearStone(hop ? "mash" : "kick");
            GazeImmunity = TickTimer.CreateFromSeconds(Runner, immunitySeconds);
            ReleaseCount++;

            if (hop)
                Hop();

            _releaseSfx.PlayAt(transform.position); // After the hop, so it plays where the gnome now is.
        }

        // Silent release: no immunity, hop, sound or release count (also used between matches).
        private void ClearStone(string how)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Telemetry.Enabled && IsPetrified && how != "reset") // A reset happens between matches, outside the play window.
                Telemetry.Begin("freeze_end").Int("gnome", Object.StateAuthority.PlayerId).Float("duration", Time.time - _freezeStartTime).Str("how", how).CamperOffset(transform).Send();
#endif
            IsPetrified = false;
            Hits = 0;
            StoneTimer = default;
            _pendingHits = 0;
            _movement.IsFrozen = _stack != null && _stack.IsTowerFrozen;
        }

        private void Hop()
        {
            // Freed from the camper's hands: start from where the camper really is (extrapolated) and leave to its side.
            if (_capture != null && _capture.TryPlaceForEscape(out var outward))
            {
                _movement.ApplyKnockback(outward * _hopForward + Vector3.up * _hopUp, _hopStun);
                return;
            }

            // Local is only assigned to the local human: a bot never reads the master's camera.
            var forward = Local == this && FirstPersonCamera.Instance != null ? FirstPersonCamera.Instance.transform.forward : transform.forward;
            forward = Vector3.ProjectOnPlane(forward, Vector3.up);
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : transform.forward;
            _movement.ApplyKnockback(forward * _hopForward + Vector3.up * _hopUp, _hopStun);
        }

        private float ComputeWarning(CamperGaze locker, bool immune)
        {
            if (IsPetrified || immune)
                return 0f;

            if (locker != null)
                return Mathf.Clamp01(locker.LockProgress);

            foreach (var gaze in CamperGaze.All)
            {
                if (IsVisibleTo(gaze))
                    return _coneWarning;
            }

            return 0f;
        }

        // Only the human who is stone (or caged, escaping) hears the hum, 2D, fading in and out with the replicated state.
        private void UpdateStoneLoop(bool stone)
        {
            if (_stoneLoop == null)
                return;

            var target = stone && PlayerCharacter.IsLocalHumanObject(this) ? _stoneLoopVolume : 0f;
            _stoneLoop.volume = Mathf.MoveTowards(_stoneLoop.volume, target, Time.deltaTime * Mathf.Max(_stoneLoopVolume, 0.01f) / 0.5f);
            if (_stoneLoop.volume > 0f)
            {
                if (!_stoneLoop.isPlaying)
                    _stoneLoop.Play();
            }
            else if (_stoneLoop.isPlaying)
            {
                _stoneLoop.Stop();
            }
        }

        public override void Render()
        {
            // The owner plays it when freezing; everyone else hears it when the replicated state flips.
            var petrified = IsPetrified;
            if (petrified && !_lastPetrified && !HasStateAuthority)
                _petrifySfx.PlayAt(transform.position);
            _lastPetrified = petrified;
            UpdateStoneLoop((bool)petrified || IsLockedInCage);

            var target = (bool)petrified || (_stack != null && _stack.IsTowerFrozen) ? 1f : 0f;
            if (!_stoneSnapped)
            {
                _stoneSnapped = true;
                _stoneAmount = target;
                if (target > 0f)
                    ApplyStone();
                return;
            }

            if (Mathf.Approximately(_stoneAmount, target))
                return;

            var step = _sweepTime > 0f ? Time.deltaTime / _sweepTime : 1f;
            _stoneAmount = Mathf.MoveTowards(_stoneAmount, target, step);
            ApplyStone();
        }

        // Height of each renderer's center inside the combined bounds, as 0..1 (feet..head).
        private void ComputeRelativeHeights()
        {
            _relativeHeights = new float[_renderers.Length];
            var minY = float.MaxValue;
            var maxY = float.MinValue;
            foreach (var renderer in _renderers)
            {
                var bounds = renderer.bounds;
                minY = Mathf.Min(minY, bounds.min.y);
                maxY = Mathf.Max(maxY, bounds.max.y);
            }

            var height = maxY - minY;
            if (_renderers.Length == 0 || height < 0.0001f)
                return;

            for (var i = 0; i < _renderers.Length; i++)
                _relativeHeights[i] = Mathf.Clamp01((_renderers[i].bounds.center.y - minY) / height);
        }

        // Awake only: finds every material that has a tint colour (URP Lit or the watercolor shader), per submesh.
        private void BuildTintSlots()
        {
            var count = 0;
            foreach (var renderer in _renderers)
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    if (TintColorId(material) != 0)
                        count++;
                }
            }

            _slotRenderer = new int[count];
            _slotMaterial = new int[count];
            _slotColorId = new int[count];
            _originalColors = new Color[count];
            var slot = 0;
            for (var i = 0; i < _renderers.Length; i++)
            {
                var materials = _renderers[i].sharedMaterials;
                for (var m = 0; m < materials.Length; m++)
                {
                    var id = TintColorId(materials[m]);
                    if (id == 0)
                        continue;

                    _slotRenderer[slot] = i;
                    _slotMaterial[slot] = m;
                    _slotColorId[slot] = id;
                    _originalColors[slot] = materials[m].GetColor(id);
                    slot++;
                }
            }
        }

        private static int TintColorId(Material material)
        {
            if (material == null)
                return 0;
            if (material.HasProperty(BaseColorId))
                return BaseColorId;
            return material.HasProperty(WatercolorColorId) ? WatercolorColorId : 0;
        }

        // The sweep front moves from below the feet to above the head: renderers it has passed are stone.
        private void ApplyStone()
        {
            for (var slot = 0; slot < _slotRenderer.Length; slot++)
            {
                var i = _slotRenderer[slot];
                if (_renderers[i] == null)
                    continue;

                var amount = Mathf.Clamp01((_stoneAmount * (1f + _sweepBand) - _relativeHeights[i]) / _sweepBand);
                var baseColor = Color.Lerp(_originalColors[slot], _overlayTint, _overlayAmount);
                _block.Clear();
                _block.SetColor(_slotColorId[slot], Color.Lerp(baseColor, _stoneColor, amount * _stoneStrength));
                _renderers[i].SetPropertyBlock(_block, _slotMaterial[slot]);
            }
        }
    }
}
