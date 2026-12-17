using BetterTogether.Bot.Logic;
using BetterTogether.Environment;
using BetterTogether.Fireplace;
using BetterTogether.Match;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// The camper's rage (Docs/plan-bots-ia.md): a 0 to 100 meter (<see cref="CamperRage"/>) fed by the car's disasters, the one-shot
    /// annoyances (the horn, the campfire put out: <see cref="CamperAnnoyances"/>) and gnomes dancing in his sight. Reaching a stage edge
    /// through an annoyance is a tantrum: he stops for a moment. Rage makes him faster and his kicks stronger. Also here: the routine waits
    /// for the burrow's door, the fire is kept lit, and the single photo of the match.
    /// Master only for the simulation; replicated: the rage as a byte, the milestones, the used annoyances, the photo and a tantrum
    /// sequence, all read by <see cref="CampistaRageView"/> and <see cref="CampistaBotAnimationV2"/> on every peer.
    /// New master: <see cref="RestoreRage"/> takes the replicated values back and the event counters (horn, disasters, fire) start from
    /// their current values, so nothing is counted twice. Late joiner: sees the replicated values. A gnome leaving changes nothing.
    /// </summary>
    public partial class CampistaBot
    {
        [Header("Rage (0 to 100)")]
        [Tooltip("Rage of each stage: the cap before the first disaster, doubled after it, 100 once the match is lost for the camper.")]
        [SerializeField, Min(1f)] private float _rageStage = 35f;
        [Tooltip("Rage a disaster adds (it never leaves the meter under the stage times the disasters).")]
        [SerializeField, Min(0f)] private float _rageDisasterBonus = 20f;
        [Tooltip("Rage for honking the car's horn (once per match).")]
        [SerializeField, Min(0f)] private float _rageHorn = 10f;
        [Tooltip("Rage for putting the campfire out (once per match; he lights it again anyway).")]
        [SerializeField, Min(0f)] private float _rageCampfire = 8f;
        [Tooltip("Rage per second for each gnome dancing in his sight (two count at most).")]
        [SerializeField, Min(0f)] private float _rageDancePerSecond = 3f;
        [Tooltip("Seconds he stops for a tantrum when an annoyance takes the rage to a stage edge.")]
        [SerializeField, Min(0f)] private float _tantrumSeconds = 2.5f;
        [Tooltip("Seconds he stops after a disaster (the oil in the face, the explosion) while its reaction plays.")]
        [SerializeField, Min(0f)] private float _disasterPauseSeconds = 3f;
        [Tooltip("Extra speed at full rage (0.3 = 30% faster).")]
        [SerializeField, Range(0f, 1f)] private float _rageSpeedBoost = 0.3f;
        [Tooltip("Extra kick strength at full rage (0.5 = 50% stronger).")]
        [SerializeField, Range(0f, 2f)] private float _rageKickBoost = 0.5f;

        [Header("Thrown items")]
        [Tooltip("Seconds he stands startled when a thrown item hits him (he drops what he was doing), before he goes to see who threw it.")]
        [SerializeField, Min(0f)] private float _throwStartleSeconds = 0.8f;
        [Tooltip("Seconds he keeps going to where a thrown item came from, ahead of the job, before he gives up and goes back to it.")]
        [SerializeField, Min(1f)] private float _throwAlertSeconds = 10f;

        [Networked] private byte NetRage { get; set; }
        [Networked] private byte NetRageMilestones { get; set; }
        [Networked] private byte NetAnnoyancesUsed { get; set; }
        [Networked] private byte NetTantrumSeq { get; set; }
        [Networked] private byte NetTantrumLevel { get; set; }
        [Networked] private NetworkBool NetPhotoUsed { get; set; }

        private CamperRage _rage;
        private CamperAnnoyances _annoyances;
        private int _seenDisasters;
        private byte _seenHonks;
        private int _seenFireOuts;
        private float _tantrumUntil = -1f;
        private float _alertUntil;

        // Hit by a thrown item and still on his way to see who threw it.
        private bool Alerted => _hasInvestigatePoint && Time.time < _alertUntil;

        /// <summary>Presentation: rage 0..1 (replicated as a byte). 0 before Spawned.</summary>
        public float Rage01 => _isSpawned ? NetRage / CamperRage.Max : 0f;

        /// <summary>Presentation: 0 calm, 1 angry, 2 furious (the stage of the meter).</summary>
        public int RageTier
        {
            get
            {
                if (!_isSpawned || _rage == null)
                    return 0;
                var rage = (float)NetRage;
                return rage >= _rage.Threshold(2) ? 2 : rage >= _rage.Threshold(1) ? 1 : 0;
            }
        }

        /// <summary>Presentation: rage at the stage edges (the ticks of the bar), 0..1.</summary>
        public float StageEdge01(int k) => _rage != null ? _rage.Threshold(k) / CamperRage.Max : 0.35f * k;

        /// <summary>Presentation: a sequence that changes on every tantrum of a milestone, and its level (1 or 2; 3 is the final one).</summary>
        public byte TantrumSeq => _isSpawned ? NetTantrumSeq : (byte)0;
        public byte TantrumLevel => _isSpawned ? NetTantrumLevel : (byte)0;

        /// <summary>Presentation: true while he still has the photo of the match.</summary>
        public bool PhotoLeft => !_isSpawned || !NetPhotoUsed;

        /// <summary>Presentation: true while the gnomes can still anger him once with this.</summary>
        public bool AnnoyanceAvailable(CamperAnnoyance kind) => _isSpawned && (NetAnnoyancesUsed & (byte)kind) == 0;

        /// <summary>Presentation: true once his routine runs (the burrow is open and the match plays).</summary>
        public bool RoutineStarted
        {
            get
            {
                var match = MatchManager.Instance;
                return _isSpawned && match != null && CanWork(match);
            }
        }

        /// <summary>Presentation: how far and how wide he sees (the flashlight shows it).</summary>
        public float SightRange => _perception != null ? _perception.FarRange : 12f;
        public float SightHalfAngle => _perception != null ? _perception.FarAngle : 50f;
        public Transform Eye => _eye != null ? _eye : transform;

        private float RageSpeed => RageEffects.SpeedFactor(Rage01, _rageSpeedBoost);

        // The speeds he moves at now (rage included), for the legs to show the right gait (CampistaV2Animator.SetGait).
        // Rage01 is replicated, so every peer computes the same.
        public float GaitWalkSpeed => _walkSpeed * RageSpeed;
        public float GaitRunSpeed => _runSpeed * RageSpeed;
        public float GaitCarrySpeed => _carrySpeed * RageSpeed;
        private float RageKick => RageEffects.KickFactor(Rage01, _rageKickBoost);
        private float RagePersistence => RageEffects.PersistenceFactor(Rage01);

        // Every peer: the rules (the thresholds are read by the presentation) and the views, made at runtime so no prefab changes.
        private void SpawnedRage()
        {
            var match = MatchManager.Instance;
            _rage = new CamperRage(_rageStage, _rageDisasterBonus, match != null ? match.DisastersToWin : 2);
            _annoyances = new CamperAnnoyances
            {
                HornRage = _rageHorn,
                CampfireRage = _rageCampfire,
                DanceRagePerSecond = _rageDancePerSecond,
            };
            if (!TryGetComponent<CampistaRageView>(out _))
                gameObject.AddComponent<CampistaRageView>();
        }

        // Authority (spawn and new master): back to the replicated values; the event counters start from now.
        private void RestoreRage()
        {
            if (_rage == null)
                return;

            _rage.Restore(NetRage, _repair != null && _repair.IsReady ? _repair.Disasters : 0, NetRageMilestones);
            _annoyances.Restore(NetAnnoyancesUsed);
            SeeCountersNow();
            _tantrumUntil = -1f;
        }

        // Authority, at every match start.
        private void ResetRage()
        {
            _rage?.Reset();
            _annoyances?.Reset();
            NetRage = 0;
            NetRageMilestones = 0;
            NetAnnoyancesUsed = 0;
            NetTantrumLevel = 0;
            NetPhotoUsed = false;
            _tantrumUntil = -1f;
            // The car and the fire may reset after or before this: a counter that goes down is taken as the new start (TickRage).
            SeeCountersNow();
        }

        private void SeeCountersNow()
        {
            _seenDisasters = _repair != null && _repair.IsReady ? _repair.Disasters : 0;
            _seenHonks = _repair != null && _repair.IsReady ? _repair.Honks : (byte)0;
            _seenFireOuts = _fire != null ? _fire.Extinguished : 0;
        }

        // The routine waits for the burrow's door (opened by the gnomes, or P in a development build).
        // The same gate as the player camper's (MatchManager.CamperMayAct), so both start at the same moment.
        private static bool CanWork(MatchManager match) => match != null && match == MatchManager.Instance && MatchManager.CamperMayAct;

        // Authority, while the gnomes are still shut in: the campfire is lit before they come out (it needs its logs).
        private void KeepFireLit(MatchManager match)
        {
            if (_repair != null && _fire != null && _fire.IsReady && match.Phase == MatchPhase.Playing && !_fire.IsLit)
                _fire.BotLight();
        }

        /// <summary>Authority, every tick of the routine: counts what angered him. True while a tantrum or a disaster stops him.</summary>
        private bool TickRage(float dt)
        {
            if (_rage == null)
                return false;

            var milestone = 0;
            if (_repair != null && _repair.IsReady)
            {
                var disasters = _repair.Disasters;
                if (disasters < _seenDisasters)
                    _seenDisasters = disasters;
                if (disasters > _seenDisasters)
                {
                    _seenDisasters = disasters;
                    _rage.OnDisaster(disasters); // The burst plays its own reaction and tantrum.
                    StopFor(_disasterPauseSeconds);
                }

                var honks = _repair.Honks;
                if (honks != _seenHonks)
                {
                    _seenHonks = honks;
                    milestone = Mathf.Max(milestone, _rage.Add(_annoyances.Use(CamperAnnoyance.Horn)));
                }
            }

            if (_fire != null && _fire.IsReady)
            {
                var outs = _fire.Extinguished;
                if (outs < _seenFireOuts)
                    _seenFireOuts = outs;
                if (outs > _seenFireOuts)
                {
                    _seenFireOuts = outs;
                    milestone = Mathf.Max(milestone, _rage.Add(_annoyances.Use(CamperAnnoyance.Campfire)));
                }
            }

            milestone = Mathf.Max(milestone, _rage.Add(_annoyances.Dance(DancersInSight(), dt)));
            if (milestone > 0 && milestone < 3)
            {
                NetTantrumLevel = (byte)milestone;
                NetTantrumSeq = (byte)(NetTantrumSeq + 1);
                StopFor(_tantrumSeconds);
            }

            NetRage = (byte)Mathf.Clamp(Mathf.RoundToInt(_rage.Value), 0, 100);
            NetRageMilestones = (byte)_rage.MilestoneMask;
            NetAnnoyancesUsed = _annoyances.UsedMask;
            return Time.time < _tantrumUntil;
        }

        /// <summary>
        /// Authority: a gnome hit him with a tin can thrown from <paramref name="from"/> (<see cref="Interaction.TinCan"/>). Adds the can's rage,
        /// with the usual short tantrum at a stage edge, and he goes to look where it came from.
        /// </summary>
        public void HitByCan(Vector3 from)
        {
            if (!_isSpawned || !HasStateAuthority || _rage == null || _annoyances == null || !CanWork(MatchManager.Instance))
                return;

            var milestone = _rage.Add(_annoyances.Can());
            if (milestone > 0 && milestone < 3)
            {
                NetTantrumLevel = (byte)milestone;
                NetTantrumSeq = (byte)(NetTantrumSeq + 1);
                StopFor(_tantrumSeconds);
            }

            NetRage = (byte)Mathf.Clamp(Mathf.RoundToInt(_rage.Value), 0, 100);
            NetRageMilestones = (byte)_rage.MilestoneMask;
            SetInvestigatePoint(from);
        }

        /// <summary>
        /// Authority: a gnome hit him with a carried item thrown from <paramref name="from"/> (<see cref="Interaction.Carryable"/>). The same
        /// rage as a tin can, but he always reacts: he stops startled, drops what he was doing (light items), says it, and then leaves the
        /// job to walk to where it came from; there he looks and goes back to work. A gnome he sees on the way can still be chased.
        /// </summary>
        public void HitByThrow(Vector3 from)
        {
            if (!_isSpawned || !HasStateAuthority || _rage == null || _annoyances == null || !CanWork(MatchManager.Instance))
                return;

            var milestone = _rage.Add(_annoyances.Can());
            if (milestone > 0 && milestone < 3)
            {
                NetTantrumLevel = (byte)milestone;
                NetTantrumSeq = (byte)(NetTantrumSeq + 1);
                StopFor(_tantrumSeconds);
            }
            else
            {
                StopFor(_throwStartleSeconds);
            }

            NetRage = (byte)Mathf.Clamp(Mathf.RoundToInt(_rage.Value), 0, 100);
            NetRageMilestones = (byte)_rage.MilestoneMask;
            Say(CampistaLinea.QuienLanzo);
            _hasInvestigatePoint = false;
            SetInvestigatePoint(from);
            _alertUntil = Time.time + _throwAlertSeconds;
        }

        // He stops where he is: whatever he did starts again after (a hold restarts, light items are put down).
        private void StopFor(float seconds)
        {
            if (seconds <= 0f)
                return;

            _tantrumUntil = Mathf.Max(_tantrumUntil, Time.time + seconds);
            CancelPerform();
            if (_held != null && !IsHeavy(_held))
                DropHeld();
            _raiseStarted = -1f;
            _kickAt = -1f;
            _kickTarget = null;
        }

        // Gnomes he sees right now that are dancing at him (no allocation: the contacts are reused).
        private int DancersInSight()
        {
            if (_senses == null)
                return 0;

            var count = 0;
            var contacts = _senses.Contacts;
            for (var i = 0; i < contacts.Count; i++)
            {
                var contact = contacts[i];
                if (contact == null || !contact.Visible || contact.Gnome == null || contact.Gnome.IsStone)
                    continue;

                if (contact.Gnome.TryGetComponent<PlayerMovement>(out var movement) && movement.IsDancing)
                    count++;
            }

            return count;
        }

        /// <summary>
        /// Authority, from the routine: the campfire is out, so he lights it again before going on (logs first when it lacks them).
        /// Not with the engine in his arms, and not when no log can be reached. True while he is on it.
        /// </summary>
        private bool DoFireErrand()
        {
            if (_fire == null || !_fire.IsReady || _fire.IsLit || IsRepairItem(_held))
                return false;

            if (!_fire.HasEnoughWood)
            {
                // No log left to fetch: the errand is impossible, so it never interrupts the repair (it used to drop the oil can
                // here and pick it up again forever, Docs/propuesta-flujo-campista.md §2).
                if (!(_held != null && _held.TryGetComponent<FireplaceWood>(out _)) && NearestWood() == null)
                    return false;

                SetWorkBranch(WorkFire);
                KeepOnly<FireplaceWood>();
                Fetch(NearestWood(), _placeWood);
                return true;
            }

            SetWorkBranch(WorkFire);
            if (_held != null)
                DropHeld();

            var fire = _fire.transform.position;
            GoTo(fire, _walkSpeed);
            if (Near(fire, _reach * 1.6f))
            {
                Face(fire);
                if (Perform(_useSeconds))
                    _fire.BotLight();
            }

            return true;
        }

        // Authority: the photo of the match is spent (also when the gnome stepped behind cover in time).
        private void SpendPhoto() => NetPhotoUsed = true;
    }
}
