using BetterTogether.Audio;
using BetterTogether.Bot;
using BetterTogether.Bot.Logic;
using BetterTogether.Player;
using BetterTogether.UI;
using UnityEngine;

namespace BetterTogether.Cinematics
{
    /// <summary>
    /// The honey prank's own show: a jet of honey flies from the engine into the camper's face, splashes off it and coats it, drips
    /// off his chin; then a swarm of bees flies in from behind him and chases his head for a while (lagging behind as he runs from side
    /// to side, CampistaBot.BeeFlee) before flying off. Built once from primitives (no prefab needed), shown on every peer
    /// from the same replicated burst, whether or not that peer's camera is taken. Presentation only; no allocations per frame.
    /// <para>Juice (Docs/cinematica-miel.md, "Juice"): a short local slow motion on the splat (the show's own clock and his
    /// animation slow down; Time.timeScale is never touched), a squash and wobble of his body at the hit, a drop falling off his
    /// chin while he holds the reaction, the bees flying in as a tight cluster, a comic stare (they stop circling and look at him)
    /// before he bolts, his arms flailing while he runs, and a buzz that grows as the bees arrive and rises in pitch for the
    /// chase. Default sounds come from Resources/PrankCinematicSounds when none is set here.</para>
    /// </summary>
    public sealed partial class PrankCinematic
    {
        [Header("Honey on his face")]
        [Tooltip("Material of the honey (glossy amber). Empty = a URP Lit amber made at runtime.")]
        [SerializeField] private Material _honeyMaterial;
        [Tooltip("Radius (m) of his face: the honey blobs are laid out and sized from it.")]
        [SerializeField, Min(0.02f)] private float _faceRadius = 0.13f;
        [Tooltip("Seconds each blob takes to splat on.")]
        [SerializeField, Min(0.01f)] private float _splatSeconds = 0.22f;
        [Tooltip("Seconds the honey stays on his face after the hit.")]
        [SerializeField, Min(0f)] private float _honeySeconds = 12f;
        [Tooltip("Longest drip (m) hanging off his chin.")]
        [SerializeField, Min(0f)] private float _dripLength = 0.16f;
        [Tooltip("Sound of the honey splatting on his face (optional).")]
        [SerializeField] private SoundCue _splatCue;

        [Header("Honey jet and splash")]
        [Tooltip("Drops of the jet that flies from the engine into his face.")]
        [SerializeField, Range(0, 16)] private int _jetDrops = 9;
        [Tooltip("Seconds the jet takes from the engine to his face (it lands at the hit).")]
        [SerializeField, Min(0.05f)] private float _jetSeconds = 0.32f;
        [Tooltip("Height (m) of the jet's arc above the straight line.")]
        [SerializeField, Min(0f)] private float _jetArc = 0.3f;
        [Tooltip("Drops that splash off his face at the hit.")]
        [SerializeField, Range(0, 24)] private int _splashDrops = 14;
        [Tooltip("Seconds a splash drop flies before it is gone.")]
        [SerializeField, Min(0.1f)] private float _splashSeconds = 0.7f;
        [Tooltip("Speed (m/s) of the splash drops off his face.")]
        [SerializeField, Min(0f)] private float _splashSpeed = 2.2f;

        [Header("Bees")]
        [Tooltip("How many bees come out of the honey.")]
        [SerializeField, Range(0, 24)] private int _beeCount = 12;
        [Tooltip("Size of each bee (1 = about 7 cm long, cartoon size).")]
        [SerializeField, Min(0.1f)] private float _beeSize = 1f;
        [Tooltip("Seconds after the hit when the first bee flies in (they arrive during the medium shot, before he runs).")]
        [SerializeField, Min(0f)] private float _beesAfterHit = 0.95f;
        [Tooltip("Seconds between the first and the last bee flying in (short: they come as one tight cluster).")]
        [SerializeField, Min(0f)] private float _beeStagger = 0.45f;
        [Tooltip("Seconds each bee takes to fly in to his head.")]
        [SerializeField, Min(0.05f)] private float _beeTravelSeconds = 0.8f;
        [Tooltip("Where the bees fly in from, from his face at the hit: metres behind him (x) and above (y), spread sideways (z). " +
                 "A small spread makes them read as one swarm in formation.")]
        [SerializeField] private Vector3 _beeArriveFrom = new(5f, 2.5f, 0.7f);
        [Tooltip("How fast the swarm keeps up with his head (per second; lower = it trails further behind when he runs).")]
        [SerializeField, Min(0.1f)] private float _beeFollowRate = 3.5f;
        [Tooltip("Radius (m) of the swarm around his head (closest, farthest).")]
        [SerializeField] private Vector2 _beeOrbit = new(0.22f, 0.45f);
        [Tooltip("Seconds the bees chase him after the hit, before flying off.")]
        [SerializeField, Min(0f)] private float _beeChaseSeconds = 14f;
        [Tooltip("Seconds the bees take to fly off.")]
        [SerializeField, Min(0.1f)] private float _beeLeaveSeconds = 1.8f;
        [Tooltip("Body, stripes and wings of the bees. Empty = simple runtime materials.")]
        [SerializeField] private Material _beeBodyMaterial, _beeStripeMaterial, _beeWingMaterial;
        [Tooltip("Buzz of the swarm, looped while the bees are out (optional).")]
        [SerializeField] private AudioClip _buzzLoop;
        [SerializeField, Range(0f, 1f)] private float _buzzVolume = 0.6f;
        [Tooltip("Pitch of the buzz during the stare (x, lower: 'uh-oh') and during the chase (y, higher: attack).")]
        [SerializeField] private Vector2 _buzzPitch = new(0.9f, 1.18f);

        [Header("Juice: the hit")]
        [Tooltip("Seconds the show runs in slow motion right after the splat (0 = no slow motion). Local presentation only: the " +
                 "match, the bots and the network keep their own time.")]
        [SerializeField, Min(0f)] private float _hitStopSeconds = 0.12f;
        [Tooltip("Seconds to ease back from the slow motion to normal speed.")]
        [SerializeField, Min(0f)] private float _hitStopRecover = 0.22f;
        [Tooltip("Speed of the slow motion (0.15 = almost frozen).")]
        [SerializeField, Range(0.02f, 1f)] private float _hitStopRate = 0.15f;
        [Tooltip("Slow his animation down with the show during the slow motion.")]
        [SerializeField] private bool _hitStopAnimation = true;
        [Tooltip("How much his body squashes at the hit (0 = none): wider and shorter, then a wobble back.")]
        [SerializeField, Range(0f, 0.3f)] private float _hitSquash = 0.1f;
        [Tooltip("Seconds of the wobble after the squash.")]
        [SerializeField, Min(0.05f)] private float _hitSquashSeconds = 0.45f;
        [Tooltip("How many times the wobble swings while it dies out.")]
        [SerializeField, Min(0f)] private float _hitSquashCycles = 2.5f;
        [Tooltip("Seconds after the hit when a drop falls off his chin (a beat while he holds the reaction; negative = never).")]
        [SerializeField] private float _dripFallAt = 0.95f;
        [Tooltip("Sound of the drop falling off his chin (optional).")]
        [SerializeField] private SoundCue _dripCue;

        [Header("Juice: the stare and the bolt")]
        [Tooltip("Seconds from the start when the bees stop circling and stare at him, all at once (a comic pause before the chase).")]
        [SerializeField, Min(0f)] private float _stareAt = 3.05f;
        [Tooltip("Seconds of the stare (0 = none). He bolts at PrankCinematicPlan.ChaseStartSeconds, right after it.")]
        [SerializeField, Min(0f)] private float _stareSeconds = 0.42f;
        [Tooltip("How fast the bees still circle during the stare (share of their speed).")]
        [SerializeField, Range(0f, 1f)] private float _stareSpin = 0.1f;
        [Tooltip("His yelp when he bolts (optional; a short placeholder by default until there is a real scream).")]
        [SerializeField] private SoundCue _yelpCue;
        [Tooltip("Wave his arms over his head while he runs from the bees (on top of the run animation).")]
        [SerializeField] private bool _flailArms = true;
        [Tooltip("How far up his arms go (share of the way from down to straight up): the middle and the swing either side.")]
        [SerializeField] private Vector2 _flailRaise = new(0.6f, 0.25f);
        [Tooltip("Swings per second of his arms.")]
        [SerializeField, Min(0f)] private float _flailSpeed = 2.4f;
        [Tooltip("Gamepad rumble when the bees stare (low motor, high motor, seconds). Only on a peer whose camera is in the cinematic.")]
        [SerializeField] private Vector3 _stareRumble = new(0f, 0.18f, 0.4f);
        [Tooltip("Gamepad rumble when he bolts (low motor, high motor, seconds).")]
        [SerializeField] private Vector3 _boltRumble = new(0.25f, 0.4f, 0.22f);

        // Honey blobs on the face: x right, y up, z towards the camera side of the face (in face radii); w = size.
        private static readonly Vector4[] Blobs =
        {
            new(0f, 0.1f, 0.9f, 0.95f), new(-0.45f, 0.35f, 0.7f, 0.62f), new(0.5f, 0.25f, 0.72f, 0.66f),
            new(0.2f, -0.35f, 0.85f, 0.56f), new(-0.3f, -0.22f, 0.8f, 0.52f), new(0f, 0.72f, 0.5f, 0.7f),
            new(0.78f, -0.1f, 0.45f, 0.46f), new(-0.72f, 0.05f, 0.45f, 0.46f),
        };

        // Drips hanging off the chin: where they hang (same frame as the blobs); w = share of the longest drip.
        private static readonly Vector4[] Drips =
        {
            new(-0.22f, -0.62f, 0.72f, 0.8f), new(0.28f, -0.58f, 0.66f, 1f), new(0.02f, -0.78f, 0.55f, 0.6f),
        };

        private Transform _showRoot;
        private Transform[] _blobs, _drips;
        private Vector3[] _blobAnchor, _dripAnchor;
        private Transform[] _bees, _wingsLeft, _wingsRight;
        private Vector3[] _beePrevious, _beeStart;
        private Transform[] _jet, _splash;
        private Vector3[] _splashVelocity;
        private Vector3 _jetFrom;
        private Vector3 _swarmCentre;
        private Vector3 _splashFrom;
        private bool _splashSet;
        private AudioSource _buzz;
        private float _buzzOut = 1f;   // 1 while this screen plays the cinematic; eases to 0 once it is over or skipped.
        private const float BuzzOutSeconds = 0.35f;
        private Material _ownHoney, _ownBody, _ownStripe, _ownWing;
        private Mesh _sphere, _quad;

        private bool _showOn;
        private float _showClock;      // Seconds since the show started, on its own clock (slowed in the hit-stop).
        private float _showRealStart;  // Time.time at the start (the stare and the bolt keep the bot's real time).
        private float _beeSpin;        // The swarm's circling, integrated (so it can slow down for the stare without a jump).
        private float _swarmSize;      // Smoothed share of the bees that are out (the buzz grows with it).
        private bool _stareCued, _boltCued, _dripCued, _squirtCued;
        private Transform _anchor;
        private Vector3 _faceAnchor;
        private Transform _fallingDrop;
        private Vector3 _fallFrom;

        // His animation and body during the show (presentation only, put back exactly as they were).
        private Animator _bodyAnimator;
        private float _bodyAnimatorSpeed = 1f;
        private bool _bodyAnimatorSlowed;
        private Transform _squashModel;
        private Vector3 _squashWritten, _squashFactor = Vector3.one;
        private Transform _armLeft, _armRight, _forearmLeft, _forearmRight;
        private Quaternion _flailLeftDelta = Quaternion.identity, _flailRightDelta = Quaternion.identity;
        private Quaternion _flailLeftWritten, _flailRightWritten;
        private bool _flailOn;

        private void StartHoneyShow(CampistaBot camper, Transform head, Vector3 face, Vector3 facing, Vector3 origin)
        {
            BuildShow();

            // A show still on (a second burst): give his body back before taking it again.
            ReleaseBody();
            _anchor = head != null ? head : camper.Eye;
            _faceAnchor = _anchor.InverseTransformPoint(face);
            _jetFrom = origin + Vector3.up * 0.3f;
            _swarmCentre = face;
            _splashSet = false;
            _showClock = 0f;
            _showRealStart = Time.time;
            _beeSpin = 0f;
            _swarmSize = 0f;
            _stareCued = _boltCued = _dripCued = _squirtCued = false;
            _buzzOut = 1f;
            _showOn = true;
            _showRoot.gameObject.SetActive(true);
            _fallingDrop.gameObject.SetActive(false);
            TakeBody(camper);
            BeginHoneyCoat(camper);
            ResetHoneyMask();

            // The camera's side of his face (the close-up's planned angle; PrankCinematic.Run re-aims it at the angle it really
            // picks, AimHoney), so the honey covers what we see.
            var toCamera = Quaternion.AngleAxis(_closeYaw * 0.7f, Vector3.up) * facing;
            var right = Vector3.Cross(Vector3.up, toCamera);
            LayHoney(face, toCamera);

            // The bees fly in from behind him, high and spread out (each its own lane, the same on every peer).
            for (var i = 0; i < _bees.Length; i++)
            {
                var spread = (Fraction(i * 0.618034f) - 0.5f) * 2f * _beeArriveFrom.z;
                _beeStart[i] = face - facing * _beeArriveFrom.x + Vector3.up * (_beeArriveFrom.y + Fraction(i * 0.37f) * 0.8f)
                               + right * spread;
                _bees[i].gameObject.SetActive(false);
                _beePrevious[i] = _beeStart[i];
            }

            for (var i = 0; i < _splash.Length; i++)
                _splash[i].gameObject.SetActive(false);
            for (var i = 0; i < _jet.Length; i++)
                _jet[i].gameObject.SetActive(false);

            if (_buzz != null)
            {
                _buzz.volume = 0f;
                _buzz.pitch = 1f;
                if (_buzz.clip != null && !_buzz.isPlaying)
                    _buzz.Play();
            }
        }

        // The honey's blobs, drips and splash laid out on the side of his face that looks towards toCamera (flat).
        private void LayHoney(Vector3 face, Vector3 toCamera)
        {
            toCamera.y = 0f;
            toCamera = toCamera.sqrMagnitude > 1e-4f ? toCamera.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, toCamera);
            for (var i = 0; i < Blobs.Length; i++)
            {
                var b = Blobs[i];
                _blobAnchor[i] = _anchor.InverseTransformPoint(face + (right * b.x + Vector3.up * b.y + toCamera * b.z) * _faceRadius);
                _blobs[i].localScale = Vector3.zero;
            }

            for (var i = 0; i < Drips.Length; i++)
            {
                var d = Drips[i];
                _dripAnchor[i] = _anchor.InverseTransformPoint(face + (right * d.x + Vector3.up * d.y + toCamera * d.z) * _faceRadius);
                _drips[i].localScale = Vector3.zero;
            }

            // The splash flies off the face towards the camera's side and up, each drop its own way.
            for (var i = 0; i < _splash.Length; i++)
            {
                var angle = i * 2.39996f;
                var outward = right * Mathf.Cos(angle) + Vector3.up * (0.6f + 0.5f * Mathf.Sin(angle)) + toCamera * (0.5f + Fraction(i * 0.37f));
                _splashVelocity[i] = outward.normalized * (_splashSpeed * (0.7f + 0.6f * Fraction(i * 0.618034f)));
            }
        }

        /// <summary>
        /// The close-up took another angle than planned (something was in the way): the honey goes on the side of his face that the
        /// camera really sees. Only before the hit (nothing has splatted yet, so nothing jumps).
        /// </summary>
        private void AimHoney(Vector3 face, Vector3 facing, Vector3 cameraDirection)
        {
            if (!_showOn || _anchor == null || _showClock >= _hitAt)
                return;
            LayHoney(face, Vector3.Slerp(facing, cameraDirection, 0.7f));
        }

        private void StopHoneyShow()
        {
            _showOn = false;
            ReleaseBody();
            if (_showRoot != null)
                _showRoot.gameObject.SetActive(false);
            if (_buzz != null)
                _buzz.Stop();
            EndHoneyMask();
        }

        // His animator, his model (for the squash) and his arms (for the flailing), found once per show.
        private void TakeBody(CampistaBot camper)
        {
            var view = camper.GetComponentInChildren<CampistaV2Animator>();
            _bodyAnimator = view != null ? view.Animator : null;
            _bodyAnimatorSlowed = false;
            _squashModel = null;
            _armLeft = _armRight = _forearmLeft = _forearmRight = null;
            if (_bodyAnimator == null)
                return;

            // The model only, never his networked body (its colliders and NavMesh agent must keep their size).
            if (_bodyAnimator.transform != camper.transform)
                _squashModel = _bodyAnimator.transform;
            if (_bodyAnimator.isHuman)
            {
                _armLeft = _bodyAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _armRight = _bodyAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _forearmLeft = _bodyAnimator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                _forearmRight = _bodyAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            }
        }

        // Everything of his body put back exactly as it was (the show ends, is cut short or starts again).
        private void ReleaseBody()
        {
            if (_bodyAnimator != null && _bodyAnimatorSlowed)
                _bodyAnimator.speed = _bodyAnimatorSpeed;
            _bodyAnimatorSlowed = false;
            UndoSquash();
            UndoFlail();
            _squashModel = null;
            _bodyAnimator = null;
            _armLeft = _armRight = _forearmLeft = _forearmRight = null;
        }

        private void LateUpdate()
        {
            if (!_showOn)
                return;

            var camper = CampistaBot.Instance;
            if (_anchor == null || camper == null || !camper.IsPresentable)
            {
                StopHoneyShow();
                return;
            }

            // The show's own clock: slowed for a moment right after the splat (hit-stop), never Time.timeScale.
            var dt = Time.deltaTime;
            var rate = PrankCinematicPlan.ShowRate(_showClock - _hitAt, _hitStopSeconds, _hitStopRecover, _hitStopRate);
            _showClock += dt * rate;
            var now = Time.time;
            var sinceHit = _showClock - _hitAt;
            var real = now - _showRealStart;
            UpdateBody(camper, sinceHit, rate, now);
            UpdateJet(sinceHit);
            UpdateSplash(sinceHit);
            var honeyOn = UpdateHoney(sinceHit);
            UpdateHoneyCoat(sinceHit, camper);
            UpdateHoneyMask(sinceHit);
            UpdateDripFall(sinceHit);
            FadeBuzzOut(dt);
            var beesOn = UpdateBees(sinceHit, now, real, dt);
            UpdateBeats(real, camper);
            if (!honeyOn && !beesOn && sinceHit > 0f)
                StopHoneyShow();
        }

        // The bees go on chasing him in the world after the cinematic (up to _beeChaseSeconds), but their buzz is the cinematic's:
        // once this screen is no longer playing it (it ended, was skipped, or never played here) the buzz fades out and stops, so
        // it does not go on over the gnomes' win (Bryan, 2026-12-18: "cuando termina la escena ... no se están quitando el sonido
        // de las abejas").
        private void FadeBuzzOut(float dt)
        {
            // A skip fades it with the screen, not after.
            if ((IsPlaying && !_skipped) || _buzz == null)
                return;

            _buzzOut = Mathf.MoveTowards(_buzzOut, 0f, dt / BuzzOutSeconds);
            if (_buzzOut <= 0f)
            {
                _buzz.volume = 0f;
                if (_buzz.isPlaying)
                    _buzz.Stop();
            }
        }

        // His body: slowed with the show in the hit-stop, squashed and wobbling at the hit, arms flailing while he runs. Each frame
        // starts by taking off last frame's touch if the animation did not already write over it, so nothing adds up.
        private void UpdateBody(CampistaBot camper, float sinceHit, float rate, float now)
        {
            if (_bodyAnimator != null && _hitStopAnimation)
            {
                if (rate < 0.999f)
                {
                    if (!_bodyAnimatorSlowed)
                    {
                        _bodyAnimatorSlowed = true;
                        _bodyAnimatorSpeed = _bodyAnimator.speed;
                    }
                    _bodyAnimator.speed = _bodyAnimatorSpeed * rate;
                }
                else if (_bodyAnimatorSlowed)
                {
                    _bodyAnimatorSlowed = false;
                    _bodyAnimator.speed = _bodyAnimatorSpeed;
                }
            }

            UndoSquash();
            if (_squashModel != null && _hitSquash > 0f)
            {
                var wobble = PrankCinematicPlan.Wobble(sinceHit, _hitSquashSeconds, _hitSquashCycles) * _hitSquash;
                if (wobble != 0f)
                {
                    // Volume kept: shorter and wider on the squash, taller and thinner on the swing back.
                    var side = 1f / Mathf.Sqrt(Mathf.Max(0.2f, 1f - wobble));
                    _squashFactor = new Vector3(side, 1f - wobble, side);
                    _squashWritten = Vector3.Scale(_squashModel.localScale, _squashFactor);
                    _squashModel.localScale = _squashWritten;
                }
            }

            UndoFlail();
            if (_flailArms && camper.FleeingBees && _armLeft != null && _armRight != null && _forearmLeft != null && _forearmRight != null)
            {
                var swing = now * _flailSpeed * Mathf.PI * 2f;
                _flailLeftDelta = Flail(_armLeft, _forearmLeft, _flailRaise.x + _flailRaise.y * Mathf.Sin(swing));
                _flailRightDelta = Flail(_armRight, _forearmRight, _flailRaise.x + _flailRaise.y * Mathf.Sin(swing + Mathf.PI));
                _flailLeftWritten = _armLeft.localRotation;
                _flailRightWritten = _armRight.localRotation;
                _flailOn = true;
            }
        }

        // Turns the upper arm so it points `raise` of the way from where the animation has it towards straight up. Returns the turn.
        private static Quaternion Flail(Transform arm, Transform forearm, float raise)
        {
            var along = forearm.position - arm.position;
            if (along.sqrMagnitude < 1e-6f)
                return Quaternion.identity;
            along.Normalize();
            var target = Vector3.Slerp(along, Vector3.up, Mathf.Clamp01(raise));
            var delta = Quaternion.FromToRotation(along, target);
            arm.rotation = delta * arm.rotation;
            return delta;
        }

        private void UndoSquash()
        {
            if (_squashModel != null && _squashModel.localScale == _squashWritten && _squashFactor != Vector3.one)
                _squashModel.localScale = new Vector3(_squashWritten.x / _squashFactor.x, _squashWritten.y / _squashFactor.y,
                    _squashWritten.z / _squashFactor.z);
            _squashFactor = Vector3.one;
        }

        private void UndoFlail()
        {
            if (!_flailOn)
                return;
            _flailOn = false;
            // Only if the animation did not write the arm this frame (an Animator culled off screen, say).
            if (_armLeft != null && _armLeft.localRotation == _flailLeftWritten)
                _armLeft.rotation = Quaternion.Inverse(_flailLeftDelta) * _armLeft.rotation;
            if (_armRight != null && _armRight.localRotation == _flailRightWritten)
                _armRight.rotation = Quaternion.Inverse(_flailRightDelta) * _armRight.rotation;
        }

        // The beats of the show in the bot's real time: the stare, then the bolt (when the bot really starts running).
        private void UpdateBeats(float real, CampistaBot camper)
        {
            var onCamera = IsPlaying;
            if (!_stareCued && _stareSeconds > 0f && real >= _stareAt)
            {
                _stareCued = true;
                if (onCamera)
                    Rumble.Pulse(_stareRumble.x, _stareRumble.y, _stareRumble.z);
            }

            if (!_boltCued && real >= PrankCinematicPlan.ChaseStartSeconds && camper.FleesBees)
            {
                _boltCued = true;
                var yelp = _yelpCue != null ? _yelpCue : Sounds != null ? Sounds.Yelp : null;
                if (yelp != null)
                    yelp.PlayAt(_anchor.TransformPoint(_faceAnchor));
                if (onCamera)
                    Rumble.Pulse(_boltRumble.x, _boltRumble.y, _boltRumble.z);
            }
        }

        // One drop lets go of his chin while he holds the reaction, and falls.
        private void UpdateDripFall(float sinceHit)
        {
            if (_fallingDrop == null || _dripFallAt < 0f || Drips.Length == 0)
                return;
            var age = sinceHit - _dripFallAt;
            if (age < 0f || age > 0.6f)
            {
                if (_fallingDrop.gameObject.activeSelf)
                    _fallingDrop.gameObject.SetActive(false);
                return;
            }

            if (!_dripCued)
            {
                _dripCued = true;
                var tip = Mathf.Min(1, Drips.Length - 1);
                _fallFrom = _anchor.TransformPoint(_dripAnchor[tip]) + Vector3.down * (_dripLength * Drips[tip].w);
                var drip = _dripCue != null ? _dripCue : Sounds != null ? Sounds.Drip : null;
                if (drip != null)
                    drip.PlayAt(_fallFrom);
            }

            if (!_fallingDrop.gameObject.activeSelf)
                _fallingDrop.gameObject.SetActive(true);
            // Stretches as it falls (a teardrop), then is gone.
            var size = _faceRadius * 0.22f * (1f - age / 0.6f * 0.5f);
            _fallingDrop.SetPositionAndRotation(_fallFrom + Vector3.down * (4.9f * age * age), Quaternion.identity);
            _fallingDrop.localScale = new Vector3(size, size * (1f + age * 3f), size);
        }

        private PrankCinematicSounds Sounds => PrankCinematicSounds.Defaults;

        // The blobs splat on one after another, stay, then shrink away; the drips stretch down off his chin. Returns whether any shows.
        private bool UpdateHoney(float sinceHit)
        {
            if (sinceHit < 0f)
                return true;

            var fade = sinceHit < _honeySeconds ? 1f : 1f - (sinceHit - _honeySeconds) / 0.6f;
            if (fade <= 0f)
            {
                for (var i = 0; i < _blobs.Length; i++)
                    _blobs[i].localScale = Vector3.zero;
                for (var i = 0; i < _drips.Length; i++)
                    _drips[i].localScale = Vector3.zero;
                return false;
            }

            // The round blobs are the splat itself: once the coat covers his face (as the honey on the lens runs off) they shrink
            // away, so they never hide the coat or his glasses, nor float off his face when the camera arcs round him.
            var blobsKeep = _coatMaterial != null && _coatRenderers.Count > 0
                ? 1f - PrankCinematicPlan.Progress(sinceHit, _lensCover + _lensHold, 0.3f)
                : 1f;
            var diameter = _faceRadius * 1.15f;
            for (var i = 0; i < Blobs.Length; i++)
            {
                var splat = PrankCinematicPlan.Splat((sinceHit - i * 0.025f) / _splatSeconds) * fade * blobsKeep;
                _blobs[i].position = _anchor.TransformPoint(_blobAnchor[i]);
                // Flattened against the face a little, so it reads as a coat and not as balls.
                _blobs[i].localScale = new Vector3(1.1f, 0.85f, 1f) * (Blobs[i].w * diameter * splat);
            }

            for (var i = 0; i < Drips.Length; i++)
            {
                var grow = Mathf.Clamp01((sinceHit - 0.2f) / 2.5f);
                var length = _dripLength * Drips[i].w * Mathf.Sqrt(grow) * fade;
                var width = _faceRadius * 0.28f * fade * Mathf.Clamp01(sinceHit / _splatSeconds);
                var hang = _anchor.TransformPoint(_dripAnchor[i]);
                _drips[i].SetPositionAndRotation(hang + Vector3.down * (length * 0.5f), Quaternion.identity);
                _drips[i].localScale = new Vector3(width, width + length, width);
            }

            return true;
        }

        // The jet: drops leave the engine one after another and arc into his face, the first landing at the hit.
        private void UpdateJet(float sinceHit)
        {
            if (_jet.Length == 0)
                return;

            // The jet leaves the engine with a wet 'splort'.
            if (!_squirtCued && sinceHit + _jetSeconds >= 0f)
            {
                _squirtCued = true;
                var squirt = Sounds != null ? Sounds.Squirt : null;
                if (squirt != null)
                    squirt.PlayAt(_jetFrom);
            }

            var face = _anchor.TransformPoint(_faceAnchor);
            var spacing = 0.035f;
            for (var i = 0; i < _jet.Length; i++)
            {
                // Drop i lands i * spacing after the hit; it left the engine _jetSeconds before that.
                var k = (sinceHit - i * spacing + _jetSeconds) / _jetSeconds;
                var flying = k > 0f && k < 1f;
                var drop = _jet[i];
                if (drop.gameObject.activeSelf != flying)
                    drop.gameObject.SetActive(flying);
                if (!flying)
                    continue;

                var position = Vector3.Lerp(_jetFrom, face, k) + Vector3.up * PrankCinematicPlan.Arc(k, _jetArc);
                var size = _faceRadius * (0.55f - 0.03f * i) * (0.6f + 0.4f * k);
                drop.position = position;
                // Stretched along its flight, like a thick string of honey.
                var along = face - _jetFrom;
                drop.rotation = along.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(along, Vector3.up) : drop.rotation;
                drop.localScale = new Vector3(size, size, size * 2.2f);
            }
        }

        // The splash: drops burst off his face at the hit, fall under gravity and shrink away.
        private void UpdateSplash(float sinceHit)
        {
            // Where his face was when it hit: the drops fly on from there, whatever he does next.
            if (!_splashSet && sinceHit >= 0f)
            {
                _splashSet = true;
                _splashFrom = _anchor.TransformPoint(_faceAnchor);
                var splat = _splatCue != null ? _splatCue : Sounds != null ? Sounds.Splat : null;
                if (splat != null)
                    splat.PlayAt(_splashFrom);
                if (IsPlaying)
                    Rumble.Pulse(_hitRumble.x, _hitRumble.y, _hitRumble.z);
            }
            for (var i = 0; i < _splash.Length; i++)
            {
                var age = sinceHit - i * 0.01f;
                var flying = age >= 0f && age < _splashSeconds;
                var drop = _splash[i];
                if (drop.gameObject.activeSelf != flying)
                    drop.gameObject.SetActive(flying);
                if (!flying)
                    continue;

                drop.position = _splashFrom + _splashVelocity[i] * age + Vector3.down * (4.9f * age * age);
                var size = _faceRadius * 0.32f * (1f - age / _splashSeconds) * (0.7f + 0.6f * Fraction(i * 0.37f));
                drop.localScale = new Vector3(size, size, size);
            }
        }

        // The bees fly in from behind him one after another and circle his head, the swarm lagging behind as he runs; then they fly
        // off. Returns whether any shows.
        private bool UpdateBees(float sinceHit, float now, float real, float dt)
        {
            var count = _bees.Length;
            if (count == 0)
                return false;

            var head = _anchor.TransformPoint(_faceAnchor);
            _swarmCentre = Vector3.Lerp(_swarmCentre, head, PrankCinematicPlan.FollowFactor(dt, _beeFollowRate));
            var face = _swarmCentre;
            // The stare: they all but stop circling and turn to look at him, then the chase.
            var stare = PrankCinematicPlan.Window(real, _stareAt, _stareSeconds, Mathf.Min(0.12f, _stareSeconds * 0.3f));
            _beeSpin += dt * Mathf.Lerp(1f, _stareSpin, stare);
            var arrived = 0;
            var leave = (sinceHit - _beeChaseSeconds) / _beeLeaveSeconds;
            if (leave >= 1f)
            {
                for (var i = 0; i < count; i++)
                    if (_bees[i].gameObject.activeSelf)
                        _bees[i].gameObject.SetActive(false);
                if (_buzz != null)
                    _buzz.volume = 0f;
                return false;
            }

            var any = false;
            for (var i = 0; i < count; i++)
            {
                var bee = _bees[i];
                var age = sinceHit - _beesAfterHit - PrankCinematicPlan.LaunchDelay(i, count, _beeStagger);
                if (age < 0f)
                    continue;

                if (!bee.gameObject.activeSelf)
                    bee.gameObject.SetActive(true);
                any = true;

                // A fixed lane per bee (golden-angle phases): the swarm looks busy, and is the same on every peer.
                var phase = i * 2.39996f;
                var lane = Fraction(i * 0.618034f);
                var speed = (1.7f + (i % 3) * 0.4f) * (i % 2 == 0 ? 1f : -1f);
                var radius = Mathf.Lerp(_beeOrbit.x, _beeOrbit.y, lane);
                var angle = phase + _beeSpin * speed;
                var height = Mathf.Sin(now * 2.3f + phase) * 0.12f + (Fraction(i * 0.37f) - 0.4f) * 0.2f;
                var jitter = new Vector3(Mathf.PerlinNoise(now * 3f, phase) - 0.5f, Mathf.PerlinNoise(phase, now * 3f) - 0.5f,
                    Mathf.PerlinNoise(now * 3f + 7f, phase) - 0.5f) * 0.12f;
                var circling = face + new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius) + jitter;

                var k = Mathf.SmoothStep(0f, 1f, age / _beeTravelSeconds);
                var position = Vector3.Lerp(_beeStart[i], circling, k) + Vector3.up * PrankCinematicPlan.Arc(k, 0.3f);
                var size = _beeSize * Mathf.Clamp01(age / 0.15f);
                if (leave > 0f)
                {
                    // Flying off: up and out, each its own way, shrinking into the distance.
                    var outward = new Vector3(Mathf.Cos(phase), 0f, Mathf.Sin(phase));
                    position += (outward * 3f + Vector3.up * 2f) * (leave * leave);
                    size *= 1f - leave;
                }

                if (k >= 1f)
                    arrived++;
                var velocity = position - _beePrevious[i];
                _beePrevious[i] = position;
                var rotation = velocity.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(velocity, Vector3.up) : bee.rotation;
                var toFace = head - position;
                if (stare > 0f && toFace.sqrMagnitude > 1e-6f)
                    rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(toFace, Vector3.up), stare);
                bee.SetPositionAndRotation(position, rotation);
                bee.localScale = new Vector3(size, size, size);

                var flap = Mathf.Sin(now * 70f + phase) * 55f;
                _wingsLeft[i].localRotation = Quaternion.Euler(0f, 0f, 20f + flap);
                _wingsRight[i].localRotation = Quaternion.Euler(0f, 0f, -20f - flap);
            }

            if (_buzz != null)
            {
                // A crescendo as they arrive (from a faint buzz with the first bee), lower in the stare, higher in the chase.
                _swarmSize = Mathf.Lerp(_swarmSize, (float)arrived / count, PrankCinematicPlan.FollowFactor(dt, 4f));
                var swell = any ? Mathf.Lerp(0.25f, 1f, _swarmSize) : 0f;
                _buzz.transform.position = face;
                _buzz.volume = _buzzVolume * swell * (leave > 0f ? 1f - leave : 1f) * _buzzOut;
                var chase = real >= PrankCinematicPlan.ChaseStartSeconds ? 1f : 0f;
                var pitch = Mathf.Lerp(1f, _buzzPitch.y, chase);
                _buzz.pitch = Mathf.Lerp(pitch, _buzzPitch.x, stare);
            }

            return any || sinceHit < _beesAfterHit + _beeStagger;
        }

        private static float Fraction(float value) => value - Mathf.Floor(value);

        // Built once, on the first honey prank: blobs, drips, bees, the buzz. Never per frame.
        private void BuildShow()
        {
            if (_showRoot != null)
                return;

            _showRoot = new GameObject("MielYAbejas").transform;
            _showRoot.SetParent(transform, false);
            _sphere = PrimitiveMesh(PrimitiveType.Sphere);
            _quad = PrimitiveMesh(PrimitiveType.Quad);

            var honey = _honeyMaterial != null ? _honeyMaterial : (_ownHoney = RuntimeMaterial(new Color(1f, 0.6f, 0.08f), 0.95f));
            _blobs = new Transform[Blobs.Length];
            _blobAnchor = new Vector3[Blobs.Length];
            for (var i = 0; i < _blobs.Length; i++)
                _blobs[i] = Part("Miel", _showRoot, _sphere, honey, Vector3.zero, Vector3.zero);
            _drips = new Transform[Drips.Length];
            _dripAnchor = new Vector3[Drips.Length];
            for (var i = 0; i < _drips.Length; i++)
                _drips[i] = Part("Gota", _showRoot, _sphere, honey, Vector3.zero, Vector3.zero);

            var body = _beeBodyMaterial != null ? _beeBodyMaterial : (_ownBody = RuntimeMaterial(new Color(1f, 0.78f, 0.1f), 0.4f));
            var stripe = _beeStripeMaterial != null ? _beeStripeMaterial : (_ownStripe = RuntimeMaterial(new Color(0.08f, 0.06f, 0.05f), 0.3f));
            var wing = _beeWingMaterial != null ? _beeWingMaterial : (_ownWing = RuntimeMaterial(new Color(0.85f, 0.93f, 1f), 0.8f));
            _jet = new Transform[_jetDrops];
            for (var i = 0; i < _jet.Length; i++)
            {
                _jet[i] = Part("Chorro", _showRoot, _sphere, honey, Vector3.zero, Vector3.zero);
                _jet[i].gameObject.SetActive(false);
            }
            _fallingDrop = Part("GotaCae", _showRoot, _sphere, honey, Vector3.zero, Vector3.zero);
            _fallingDrop.gameObject.SetActive(false);
            _splash = new Transform[_splashDrops];
            _splashVelocity = new Vector3[_splashDrops];
            for (var i = 0; i < _splash.Length; i++)
            {
                _splash[i] = Part("Salpicadura", _showRoot, _sphere, honey, Vector3.zero, Vector3.zero);
                _splash[i].gameObject.SetActive(false);
            }

            _bees = new Transform[_beeCount];
            _wingsLeft = new Transform[_beeCount];
            _wingsRight = new Transform[_beeCount];
            _beePrevious = new Vector3[_beeCount];
            _beeStart = new Vector3[_beeCount];
            for (var i = 0; i < _beeCount; i++)
            {
                var bee = new GameObject("Abeja").transform;
                bee.SetParent(_showRoot, false);
                bee.gameObject.SetActive(false);
                // About 7 cm long, nose along +Z: a fat yellow body, two dark bands, a dark head, two wings on top.
                Part("Cuerpo", bee, _sphere, body, Vector3.zero, new Vector3(0.045f, 0.042f, 0.07f));
                Part("Raya", bee, _sphere, stripe, new Vector3(0f, 0f, 0.008f), new Vector3(0.047f, 0.044f, 0.012f));
                Part("Raya", bee, _sphere, stripe, new Vector3(0f, 0f, -0.015f), new Vector3(0.044f, 0.041f, 0.011f));
                Part("Cabeza", bee, _sphere, stripe, new Vector3(0f, 0.004f, 0.038f), new Vector3(0.026f, 0.026f, 0.026f));
                _wingsLeft[i] = Wing(bee, wing, -1f);
                _wingsRight[i] = Wing(bee, wing, 1f);
                _bees[i] = bee;
            }

            var buzzLoop = _buzzLoop != null ? _buzzLoop : Sounds != null ? Sounds.BuzzLoop : null;
            if (buzzLoop != null)
            {
                _buzz = new GameObject("Zumbido").AddComponent<AudioSource>();
                _buzz.transform.SetParent(_showRoot, false);
                _buzz.clip = buzzLoop;
                _buzz.outputAudioMixerGroup = AudioManager.SfxGroup;
                _buzz.loop = true;
                _buzz.playOnAwake = false;
                // Mostly 2D: a cinematic sound, heard as well in the wide shot as in the close-up.
                _buzz.spatialBlend = 0.35f;
                _buzz.minDistance = 1.5f;
                _buzz.maxDistance = 25f;
                _buzz.volume = 0f;
            }

            _showRoot.gameObject.SetActive(false);
        }

        // A wing hinged at the bee's back: the pivot sits at the root, the quad reaches out to the side.
        private Transform Wing(Transform bee, Material material, float side)
        {
            var hinge = new GameObject("Ala").transform;
            hinge.SetParent(bee, false);
            hinge.localPosition = new Vector3(side * 0.008f, 0.02f, 0.006f);
            var blade = Part("Hoja", hinge, _quad, material, new Vector3(side * 0.024f, 0f, 0f), new Vector3(0.05f, 0.03f, 1f));
            blade.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return hinge;
        }

        private static Transform Part(string partName, Transform parent, Mesh mesh, Material material, Vector3 position, Vector3 scale)
        {
            var go = new GameObject(partName);
            var part = go.transform;
            part.SetParent(parent, false);
            part.localPosition = position;
            part.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return part;
        }

        // The built-in primitive's mesh, without keeping the primitive (or its collider) around.
        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(go);
            return mesh;
        }

        private static Material RuntimeMaterial(Color color, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = "Cine_" + color };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Cull", 0f); // Both sides: the wings are single quads.
            return material;
        }

        private void DestroyShowAssets()
        {
            DestroyHoneyCoat();
            DestroyHoneyMask();
            if (_ownHoney != null)
                Destroy(_ownHoney);
            if (_ownBody != null)
                Destroy(_ownBody);
            if (_ownStripe != null)
                Destroy(_ownStripe);
            if (_ownWing != null)
                Destroy(_ownWing);
        }
    }
}
