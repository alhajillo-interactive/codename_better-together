using BetterTogether.Localization;
using TMPro;
using UnityEngine;
using T = BetterTogether.Player.GnomeAnimationTimings;

namespace BetterTogether.Player
{
    /// <summary>
    /// Cartoon effects that punctuate the gnome's animations (plan agreed by the two animation reviews, Docs/v2/debate-animacion.md):
    /// - hard landing: two big puffs to the sides as seen from the camera and three small ones behind, laid on the ground's
    ///   slope; soft landings have none (the squash is enough);
    /// - kicked: a two-frame impact star beside the foot and a fan of ground puffs towards the push, after the take;
    /// - a big fall: one drop flung off the tip of the hat (no "!", which reads as "spotted");
    /// - skid dust, one puff behind the heels on a dash, a speed trail while thrown, boost / throw / faceplant dust;
    /// - "¡JA!" twice per laugh (only gnome players see it: the body laughing is the risk everyone sees), "¡PFFT!" on the
    ///   taunt's raspberry, spit, sweat under the tower, foot-tap dust and a sigh while impatient.
    /// Driven only by the Animator state (itself fed by replicated state on every peer): no extra traffic. Particles are emitted
    /// by hand from pools built once; nothing allocates per frame. Sprint dust, petrify dust and dizzy stars already live in
    /// SprintFeel, PetrifyFeel and Kickable.
    /// </summary>
    public class GnomeCartoonFx : MonoBehaviour
    {
        private static readonly int LandId = Animator.StringToHash("Land");
        private static readonly int SkidId = Animator.StringToHash("Derrape");
        private static readonly int DashId = Animator.StringToHash("Arranque");
        private static readonly int BulletId = Animator.StringToHash("LanzadoBala");
        private static readonly int ThrownId = Animator.StringToHash("Lanzado");
        private static readonly int FaceplantId = Animator.StringToHash("DeCara");
        private static readonly int FallStartId = Animator.StringToHash("CaidaInicio");
        private static readonly int DoubleTakeId = Animator.StringToHash("DobleMirada");
        private static readonly int KickedId = Animator.StringToHash("StunInit");
        private static readonly int LaughId = Animator.StringToHash("Carcajada");
        private static readonly int TauntId = Animator.StringToHash("Burla");
        private static readonly int TauntEchoId = Animator.StringToHash("BurlaEspejo");
        private static readonly int TowerBaseId = Animator.StringToHash("TorreBase");
        private static readonly int BoostId = Animator.StringToHash("Aupar");
        private static readonly int ThrowId = Animator.StringToHash("Lanzar");
        private static readonly int FidgetId = Animator.StringToHash("Impaciencia");
        private static readonly int TowerLoadParameter = Animator.StringToHash("TowerLoad");
        private static readonly int JumpUpId = Animator.StringToHash("JumpUp");
        private static readonly int FallId = Animator.StringToHash("Fall");
        private static readonly int DanceId = Animator.StringToHash("Baile");
        private static readonly int TowerTopId = Animator.StringToHash("TorreArriba");
        private static readonly int DizzyId = Animator.StringToHash("stunned");
        private static readonly int FallHeightParameter = Animator.StringToHash("FallHeight");
        private static readonly Color[] NoteColors = { new(1f, 0.55f, 0.75f), new(1f, 0.85f, 0.3f), new(0.55f, 0.85f, 1f) };
        private static readonly Color MarkColor = new(1f, 0.35f, 0.3f);
        private static readonly Color StreakColor = new(1f, 1f, 1f);
        private static readonly Quaternion HalfTurn = Quaternion.Euler(0f, 180f, 0f);

        /// <summary>Look-dev without a network (Alturas): show the gnome-only words anyway.</summary>
        public static bool ShowGnomeWordsToEveryone;

        [Tooltip("Animator of the visual model. Empty: the one PlayerMovement presents with, or the first child Animator.")]
        [SerializeField] private Animator _animator;
        [Tooltip("Dust puff sprite (particle material).")]
        [SerializeField] private Material _puffMaterial;
        [Tooltip("Sweat / spit drop sprite (particle material).")]
        [SerializeField] private Material _dropMaterial;
        [Tooltip("Impact star sprite (unlit quad material).")]
        [SerializeField] private Material _impactMaterial;
        [Tooltip("Speed-line strip for the trail (unlit material).")]
        [SerializeField] private Material _trailMaterial;
        [Tooltip("Music note sprite (particle material) for the dance.")]
        [SerializeField] private Material _noteMaterial;
        [Tooltip("Strain marks sprite (particle material): effort under a weight.")]
        [SerializeField] private Material _markMaterial;
        [Tooltip("Small star sprite (particle material) popping off hard hits.")]
        [SerializeField] private Material _starMaterial;
        [Tooltip("Speed streak sprite (particle material, stretched along its velocity).")]
        [SerializeField] private Material _streakMaterial;
        [Tooltip("Comic font for the onomatopoeias.")]
        [SerializeField] private TMP_FontAsset _font;
        [Tooltip("Outline material of the comic font.")]
        [SerializeField] private Material _fontMaterial;
        [Tooltip("Dust colour (tints the puff sprite).")]
        [SerializeField] private Color _dustColor = new(1f, 0.95f, 0.85f);
        [Tooltip("Base puff size (m); each effect scales it.")]
        [SerializeField, Min(0.01f)] private float _puffSize = 0.1f;
        [Tooltip("Impact star: size (m) and how long it stays (s; two frames at 30 fps).")]
        [SerializeField] private Vector2 _impact = new(0.18f, 1f / 15f);
        [Tooltip("Distance from the head bone to the tip of the hat (m), where the big-fall drop flies off.")]
        [SerializeField, Min(0f)] private float _hatTip = 0.16f;
        [Tooltip("Width of an onomatopoeia at its biggest (m).")]
        [SerializeField, Min(0.05f)] private float _wordWidth = 0.22f;
        [Tooltip("Ground layers the dust lies on.")]
        [SerializeField] private LayerMask _groundMask = ~0;

        private Transform _head;
        private ParticleSystem _puffs;
        private ParticleSystem _drops;
        private ParticleSystem _notes;
        private ParticleSystem _marks;
        private ParticleSystem _stars;
        private ParticleSystem _streaks;
        private float _nextNote, _nextMark, _nextStreak;
        private Transform _impactQuad;
        private TrailRenderer _trail;
        private readonly TextMeshPro[] _words = new TextMeshPro[3];
        private readonly float[] _wordBorn = new float[3];
        private int _nextWord;
        private float _impactBorn = -10f;
        private int _state;
        private float _lastTime;
        private float _stateTime;
        private float _nextSkidPuff;
        private bool _kickCloudDone;
        private Vector3 _lastPosition, _velocity;
        private bool _ready;
        private Camera _camera;
        private GnomeCartoonCues _cues;
        private GnomeSecondaryRig _rig;
        private bool _noteLeft;
        private ParticleSystem.EmitParams _emit;

        private const float WordLife = 0.75f;

        /// <summary>Look-dev only: hands the effect assets to an instance added at runtime (call before its Start).</summary>
        public void UseExtraAssets(Material note, Material mark, Material star, Material streak)
        {
            _noteMaterial = note;
            _markMaterial = mark;
            _starMaterial = star;
            _streakMaterial = streak;
        }

        /// <summary>Look-dev only: hands the effect assets to an instance added at runtime (call before its Start).</summary>
        public void UseAssets(Material puff, Material drop, Material impact, Material trail, TMP_FontAsset font, Material fontMaterial)
        {
            _puffMaterial = puff;
            _dropMaterial = drop;
            _impactMaterial = impact;
            _trailMaterial = trail;
            _font = font;
            _fontMaterial = fontMaterial;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ShowGnomeWordsToEveryone = false;

        private void Start()
        {
            if (_animator == null && TryGetComponent<PlayerMovement>(out var movement))
                _animator = movement.VisualAnimator;
            if (_animator == null)
            {
                foreach (var candidate in GetComponentsInChildren<Animator>())
                {
                    if (candidate.runtimeAnimatorController != null)
                    {
                        _animator = candidate;
                        break;
                    }
                }
            }

            if (_animator == null || _puffMaterial == null)
                return;

            foreach (var t in _animator.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "mixamorig:Head")
                {
                    _head = t;
                    break;
                }
            }

            _puffs = CreateSystem("FxPolvo", _puffMaterial, 0f, 0.45f);
            _drops = CreateSystem("FxGotas", _dropMaterial != null ? _dropMaterial : _puffMaterial, 2.5f, 0.6f);
            if (_noteMaterial != null)
                _notes = CreateSystem("FxNotas", _noteMaterial, -0.12f, 0.9f);
            if (_markMaterial != null)
                _marks = CreateSystem("FxEsfuerzo", _markMaterial, 0f, 0.3f);
            if (_starMaterial != null)
                _stars = CreateSystem("FxEstrellitas", _starMaterial, 1.5f, 0.45f);
            if (_streakMaterial != null)
                _streaks = CreateSystem("FxRayas", _streakMaterial, 0f, 0.18f, true);
            CreateImpact();
            CreateTrail();
            CreateWords();
            _lastPosition = transform.position;
            TryGetComponent(out _cues);
            TryGetComponent(out _rig);
            _ready = true;
        }

        private void OnDisable()
        {
            if (_trail != null)
                _trail.emitting = false;
            if (_impactQuad != null)
                _impactQuad.gameObject.SetActive(false);
            for (var i = 0; i < _words.Length; i++)
            {
                if (_words[i] != null)
                    _words[i].gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (!_ready || !_animator.isActiveAndEnabled)
                return;

            var position = transform.position;
            if (Time.deltaTime > 0f)
                _velocity = (position - _lastPosition) / Time.deltaTime;
            _lastPosition = position;

            // While blending into a state, the state being entered is the one that matters.
            var info = _animator.IsInTransition(0) ? _animator.GetNextAnimatorStateInfo(0) : _animator.GetCurrentAnimatorStateInfo(0);
            var state = info.shortNameHash;
            var time = info.normalizedTime;
            if (state != _state)
            {
                Enter(state);
                _state = state;
                _lastTime = 0f;
                _stateTime = 0f;
                _kickCloudDone = false;
            }
            else if (time < _lastTime)
            {
                _lastTime = 0f; // the state restarted: its timed events count again
            }

            During(state, time, info.length);
            Extras(state, time, info.length);
            _lastTime = time;
            _stateTime += Time.deltaTime * _animator.speed; // Animator time: a hit stop holds the cloud with the pose
            Present();
        }

        // ---------------- Triggers ----------------

        private void Enter(int state)
        {
            var feet = transform.position + Vector3.up * 0.02f;
            if (state == LandId)
            {
                HardLanding();
                // The hat flops forward over the eyes and hangs there, then springs back; the beard swings down.
                Kick(GnomeSecondaryRig.Parts.Hat, (ViewForward() * 0.4f + transform.forward + Vector3.down * 1.2f).normalized * 3f, 0.25f, 1f, 0.2f);
                Kick(GnomeSecondaryRig.Parts.Beard, Vector3.down * 1.5f);
            }
            else if (state == DashId)
            {
                Burst(feet - transform.forward * 0.06f, -transform.forward + Vector3.up * 0.3f, 1, 0.6f, _puffSize * 1.4f);
                Streaks(transform.position + Vector3.up * 0.15f, -transform.forward, 3, 0.12f);
                Kick(GnomeSecondaryRig.Parts.Hat | GnomeSecondaryRig.Parts.Beard, -transform.forward * 2f);
            }
            else if (state == BulletId)
            {
                Ring(feet, 5, 1f, _puffSize * 0.7f);
            }
            else if (state == FaceplantId)
            {
                Ring(feet, 6, 1.1f, _puffSize);
                Stars(transform.position + Vector3.up * 0.15f, 4);
            }
            else if (state == JumpUpId)
            {
                // No dust (every jump, unseen at distance): the hat squashes down on take-off and whips up at the top.
                Kick(GnomeSecondaryRig.Parts.Hat, Vector3.down * 1.5f);
            }
            else if (state == DoubleTakeId)
            {
                // The hat stands up stiff with fright for the take, then wilts.
                Kick(GnomeSecondaryRig.Parts.Hat, Vector3.up * 1f, 3f, 0f, 0.6f);
            }
            else if (state == DizzyId)
            {
                Kick(GnomeSecondaryRig.Parts.Hat, Vector3.zero, 0.6f, 4f, 30f);
            }
            else if (state == FallStartId)
                HatDrop();
            else if (state == KickedId)
            {
                ShowImpact();
                // Hat and beard drag behind the push; the nose wobbles sideways.
                var push = Vector3.ProjectOnPlane(Push(), Vector3.up);
                var away = push.sqrMagnitude > 0.0001f ? push.normalized : -transform.forward;
                Kick(GnomeSecondaryRig.Parts.Hat | GnomeSecondaryRig.Parts.Beard, -away * 2.5f);
                Kick(GnomeSecondaryRig.Parts.Nose, Vector3.Cross(Vector3.up, away) * 1.5f);
            }
            else if (_state == DizzyId)
            {
                Kick(GnomeSecondaryRig.Parts.Hat, Vector3.up * 1.2f, 1f, 1f, 0.01f); // leaving the daze: the hat perks up
            }

            if (_trail != null)
            {
                var flying = state == BulletId || state == ThrownId;
                if (flying && !_trail.emitting)
                    _trail.Clear();
                _trail.emitting = flying;
            }
        }

        private void During(int state, float time, float length)
        {
            var feet = transform.position + Vector3.up * 0.02f;
            if (state == SkidId && time < 0.6f && Time.time >= _nextSkidPuff)
            {
                _nextSkidPuff = Time.time + 0.035f;
                Burst(feet + transform.forward * 0.08f, transform.forward + Vector3.up * 0.4f, 1, 0.9f, _puffSize * 0.6f);
            }
            else if (state == KickedId && !_kickCloudDone && _stateTime >= T.KickCloud)
            {
                _kickCloudDone = true;
                KickFan(feet);
                Stars(transform.position + Vector3.up * 0.3f, 3); // first the hit, then the daze
            }
            else if (state == LaughId)
            {
                if (Crossed(time, T.LaughHa / length) || Crossed(time, T.LaughHiccup / length))
                {
                    if (ShowGnomeWordsToEveryone || GnomeStack.Local != null)
                        Word(Loc.T("fx.ja"), new Color(1f, 0.82f, 0.25f));
                    if (Crossed(time, T.LaughHa / length))
                        Tears();
                }
            }
            else if ((state == TauntId && Crossed(time, T.TauntRaspberry / length)) ||
                     (state == TauntEchoId && Crossed(time, (T.TauntRaspberry + T.TauntEchoDelay) / length)))
            {
                Spit();
                Word(Loc.T("fx.pfft"), new Color(1f, 0.55f, 0.7f));
            }
            else if (state == BoostId && Crossed(time, T.BoostPush / length))
            {
                Ring(feet, 5, 0.9f, _puffSize * 0.7f);
            }
            else if (state == ThrowId && Crossed(time, T.ThrowShove / length))
            {
                Ring(feet, 4, 0.8f, _puffSize * 0.6f);
            }
            else if (state == FidgetId)
            {
                for (var i = 1; i < T.FidgetTaps; i += 2)
                {
                    if (Crossed(time, (T.FidgetTapStart + i * T.FidgetTapStep) / length))
                        Burst(feet + transform.right * 0.04f + transform.forward * 0.04f, Vector3.up, 2, 0.4f, _puffSize * 0.4f);
                }

                if (Crossed(time, T.FidgetSigh / length) && _head != null)
                    Burst(_head.position + transform.forward * 0.08f, transform.forward + Vector3.down * 0.3f, 1, 0.5f, _puffSize * 0.7f);
            }
        }

        // Extra punctuation, each one rate limited so three gnomes on screen stay readable.
        private void Extras(int state, float time, float length)
        {
            // A statue must not give itself away: nothing keeps coming out of a frozen gnome.
            if (_animator.speed <= 0f)
                return;

            var now = Time.time;
            var body = transform.position + Vector3.up * 0.15f;
            if (state == FallId && _animator.GetFloat(FallHeightParameter) > 0.8f && now >= _nextStreak)
            {
                // A long fall: streaks the gnome drops past (they stay, it falls), in a ring outside its silhouette and behind it.
                _nextStreak = now + 0.125f;
                var around = Random.insideUnitCircle.normalized * Random.Range(0.3f, 0.38f);
                Streaks(body + new Vector3(around.x, 0.25f, around.y) + ViewForward() * 0.2f, Vector3.up, 1, 0.2f);
            }
            else if (state == DanceId && now >= _nextNote)
            {
                _nextNote = now + 0.5f;
                Note();
            }
            else if (state == TowerBaseId && now >= _nextMark && (time % 1f) > 0.45f)
            {
                _nextMark = now + 1.2f;
                Strain();
            }
            else if (state == TowerTopId)
            {
                // Nearly falling off: one drop at the far end of each wobble (see TowerTopKeys: 0.4 s and 1.8 s of 2.8 s).
                var wobble = time % 1f;
                if (Crossed(wobble + Mathf.Floor(time), Mathf.Floor(time) + 0.15f) || Crossed(wobble + Mathf.Floor(time), Mathf.Floor(time) + 0.65f))
                    Sweat(1);
            }

            if (state == BoostId && Crossed(time, 0.22f / length))
                Strain();
            else if (state == ThrowId && Crossed(time, 0.22f / length))
                Strain();
            else if (state == DoubleTakeId && Crossed(time, T.DoubleTake / length) && _head != null)
                TakeLines();
            else if ((state == TauntId || state == TauntEchoId) && length > 0f)
            {
                var offset = state == TauntEchoId ? T.TauntEchoDelay : 0f;
                for (var i = 0; i < 6; i += 3)
                {
                    if (Crossed(time, (0.5f + i * 0.13f + offset) / length))
                    {
                        var side = (i & 1) == 0 ? 1f : -1f;
                        Streaks(transform.position + Vector3.up * 0.1f + ViewRight() * (0.1f * side), ViewRight() * side, 1, 0.12f);
                    }
                }
            }
        }

        private bool Crossed(float time, float mark) => _lastTime < mark && time >= mark;

        private void Kick(GnomeSecondaryRig.Parts parts, Vector3 velocity, float stiffness = 1f, float gravity = 1f, float seconds = 0f)
        {
            if (_rig != null)
                _rig.Impulse(parts, velocity, stiffness, gravity, seconds);
        }

        // Where the kick sends the gnome: the kicker knows it at once (its own prediction); everyone else sees it move.
        private Vector3 Push()
        {
            if (_cues != null && _cues.HasPredictedPush)
                return _cues.PredictedPush;
            return _velocity.sqrMagnitude > 0.01f ? _velocity : Vector3.zero;
        }

        // ---------------- Effects ----------------

        // The classic "paf": two big clouds squirting out to the sides as the viewer sees them, three small ones behind.
        private void HardLanding()
        {
            var feet = Ground(transform.position, out var normal);
            var right = Vector3.ProjectOnPlane(ViewRight(), normal).normalized;
            var back = Vector3.ProjectOnPlane(ViewForward(), normal).normalized;
            for (var side = -1; side <= 1; side += 2)
                Emit(_puffs, feet + right * (0.06f * side) + normal * 0.03f, right * (1.8f * side) + normal * 0.2f, _puffSize * 1.6f, _dustColor);
            for (var i = -1; i <= 1; i++)
                Emit(_puffs, feet + back * 0.05f + normal * 0.02f, (back + right * (0.6f * i)).normalized * 0.8f, _puffSize * 0.6f, _dustColor);
        }

        // After the take: a fan of ground puffs in the direction of the push, none above the hips.
        private void KickFan(Vector3 feet)
        {
            var ground = Ground(feet, out var normal);
            var push = Vector3.ProjectOnPlane(Push(), normal);
            if (push.sqrMagnitude < 0.0001f)
                push = -transform.forward;
            push.Normalize();
            for (var i = 0; i < 4; i++)
            {
                var angle = Mathf.Lerp(-45f, 45f, i / 3f);
                var direction = Quaternion.AngleAxis(angle, normal) * push;
                Emit(_puffs, ground + normal * 0.03f, direction * 1.3f + normal * 0.15f, _puffSize * 1.4f, _dustColor);
            }
        }

        private void ShowImpact()
        {
            if (_impactQuad == null)
                return;
            _impactBorn = Time.time;
            _impactQuad.gameObject.SetActive(true);
        }

        private void Ring(Vector3 center, int count, float speed, float size)
        {
            var ground = Ground(center, out var normal);
            var tangent = Vector3.Cross(normal, Vector3.right).sqrMagnitude > 0.01f ? Vector3.Cross(normal, Vector3.right).normalized : Vector3.forward;
            for (var i = 0; i < count; i++)
            {
                var angle = (i + Random.value * 0.5f) / count * 360f;
                var direction = Quaternion.AngleAxis(angle, normal) * tangent;
                Emit(_puffs, ground + direction * 0.04f + normal * 0.03f, (direction + normal * 0.15f) * speed * Random.Range(0.8f, 1.2f),
                    size * Random.Range(0.7f, 1.3f), _dustColor);
            }
        }

        private void Burst(Vector3 origin, Vector3 direction, int count, float speed, float size)
        {
            for (var i = 0; i < count; i++)
            {
                var spread = direction.normalized + Random.insideUnitSphere * 0.45f;
                Emit(_puffs, origin, spread * speed, size * Random.Range(0.8f, 1.2f), _dustColor);
            }
        }

        private void HatDrop()
        {
            if (_head == null)
                return;
            var tip = _head.position + _head.up * _hatTip;
            Emit(_drops, tip, (_head.up + ViewRight() * 0.6f) * 1.2f, _puffSize * 0.4f, Color.white);
        }

        private void Sweat(int count)
        {
            if (_head == null)
                return;
            for (var i = 0; i < count; i++)
            {
                var side = Random.value < 0.5f ? -1f : 1f;
                var direction = transform.right * side + Vector3.up * 1.3f;
                Emit(_drops, _head.position + Vector3.up * 0.06f + transform.right * side * 0.05f, direction * 0.8f, _puffSize * 0.35f, Color.white);
            }
        }

        private void Spit()
        {
            if (_head == null)
                return;
            for (var i = 0; i < 8; i++)
            {
                var direction = transform.forward + Random.insideUnitSphere * 0.35f + Vector3.up * 0.2f;
                Emit(_drops, _head.position + transform.forward * 0.07f, direction * Random.Range(1f, 1.8f), _puffSize * 0.22f, Color.white);
            }
        }

        private void Stars(Vector3 origin, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var direction = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * new Vector3(1f, 2.2f, 0f);
                Emit(_stars, origin, direction.normalized * Random.Range(1f, 1.6f), _puffSize * 0.5f, Color.white);
            }
        }

        private void Streaks(Vector3 origin, Vector3 direction, int count, float length)
        {
            for (var i = 0; i < count; i++)
            {
                var offset = Vector3.ProjectOnPlane(Random.insideUnitSphere, direction) * 0.06f;
                Emit(_streaks, origin + offset, direction.normalized * (length / 0.18f * 2f), _puffSize * 0.25f, StreakColor);
            }
        }

        private void Tears()
        {
            if (_head == null)
                return;
            for (var side = -1; side <= 1; side += 2)
            {
                var direction = ViewRight() * side + Vector3.up * 1.1f;
                Emit(_drops, _head.position + Vector3.up * 0.05f + ViewRight() * (0.07f * side), direction * 1.5f, _puffSize * 0.9f, Color.white);
            }
        }

        private void Note()
        {
            if (_head == null)
                return;
            _noteLeft = !_noteLeft;
            var side = _noteLeft ? -1f : 1f;
            var color = NoteColors[Random.Range(0, NoteColors.Length)];
            var tip = _head.position + _head.up * (_hatTip + 0.1f);
            Emit(_notes, tip + ViewRight() * (0.1f * side), ViewRight() * (0.12f * side) + Vector3.up * 0.25f, _puffSize * 1.5f, color);
        }

        private void Strain()
        {
            if (_head == null)
                return;
            var side = Random.value < 0.5f ? -1f : 1f;
            Emit(_marks, _head.position + Vector3.up * 0.08f + ViewRight() * (0.11f * side), Vector3.zero, _puffSize * 0.8f, MarkColor);
        }

        // The classic take: short lines bursting out round the head.
        private void TakeLines()
        {
            for (var i = 0; i < 6; i++)
            {
                var angle = i * 60f + 30f;
                var direction = Quaternion.AngleAxis(angle, ViewForward()) * ViewRight();
                Emit(_streaks, _head.position + Vector3.up * 0.06f + direction * 0.12f, direction * 1.2f, _puffSize * 0.25f, StreakColor);
            }
        }

        private void Word(string text, Color color)
        {
            var word = _words[_nextWord];
            if (word == null || _head == null)
                return;
            if (word.text != text)
                word.text = text;
            word.color = color;
            word.gameObject.SetActive(true);
            word.transform.position = _head.position + Vector3.up * 0.2f + ViewRight() * Random.Range(-0.06f, 0.06f);
            _wordBorn[_nextWord] = Time.time;
            _nextWord = (_nextWord + 1) % _words.Length;
        }

        private void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size, Color color)
        {
            if (system == null)
                return;
            _emit.position = position;
            _emit.velocity = velocity;
            _emit.startSize = size;
            _emit.startColor = color;
            _emit.rotation = Random.Range(0f, 360f);
            system.Emit(_emit, 1);
        }

        // Dust lies on the ground under the point (following its slope); in the air it just stays where it is.
        private Vector3 Ground(Vector3 point, out Vector3 normal)
        {
            // From just above the feet: inside the gnome's own capsule (ignored), below its head and any rider on it.
            if (Physics.Raycast(point + Vector3.up * 0.05f, Vector3.down, out var hit, 0.4f, _groundMask, QueryTriggerInteraction.Ignore))
            {
                normal = hit.normal;
                return hit.point;
            }

            normal = Vector3.up;
            return point;
        }

        private Camera View()
        {
            if (_camera == null)
                _camera = Camera.main;
            return _camera;
        }

        private Vector3 ViewRight() => View() != null ? _camera.transform.right : transform.right;

        private Vector3 ViewForward() => View() != null ? _camera.transform.forward : transform.forward;

        // The impact star cuts in and out; words pop in (1.4 → 1), float up and shrink. Both face the camera.
        private void Present()
        {
            var facing = View() != null ? _camera.transform.rotation : Quaternion.identity;

            if (_impactQuad != null && _impactQuad.gameObject.activeSelf)
            {
                if (Time.time - _impactBorn > _impact.y)
                {
                    _impactQuad.gameObject.SetActive(false);
                }
                else
                {
                    var away = Vector3.ProjectOnPlane(Push(), Vector3.up);
                    var towardKicker = away.sqrMagnitude > 0.0001f ? -away.normalized : transform.forward;
                    _impactQuad.SetPositionAndRotation(transform.position + Vector3.up * 0.1f + towardKicker * 0.12f, facing);
                    _impactQuad.localScale = Vector3.one * (_impact.x / Mathf.Max(transform.lossyScale.x, 0.0001f));
                }
            }

            for (var i = 0; i < _words.Length; i++)
            {
                var word = _words[i];
                if (word == null || !word.gameObject.activeSelf)
                    continue;
                var age = Time.time - _wordBorn[i];
                if (age > WordLife)
                {
                    word.gameObject.SetActive(false);
                    continue;
                }

                var t = age / WordLife;
                // A text mesh reads from its back side; turn it half round so it reads the right way towards the camera.
                word.transform.rotation = facing * HalfTurn;
                word.transform.position += Vector3.up * (0.3f * Time.deltaTime);
                var pop = age < 0.1f ? Mathf.Lerp(1.4f, 1f, age / 0.1f) : Mathf.Lerp(1f, 0.6f, (t - 0.13f) / 0.87f);
                // The text mesh is about 0.5 units wide at font size 3; scale it to the wanted world width.
                word.transform.localScale = Vector3.one * (pop * _wordWidth / 0.5f / Mathf.Max(transform.lossyScale.x, 0.0001f));
            }
        }

        // ---------------- Construction (once) ----------------

        private ParticleSystem CreateSystem(string name, Material material, float gravity, float life, bool stretched = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = life;
            main.gravityModifier = gravity;
            main.maxParticles = 64;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;

            // Cartoon puff: pops to full size fast, then shrinks away (no fade: the sprites are alpha clipped).
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.15f, 1.1f), new Keyframe(0.5f, 0.9f), new Keyframe(1f, 0f)));
            var limit = system.limitVelocityOverLifetime;
            limit.enabled = gravity <= 0f;
            limit.drag = 4f;
            limit.limit = 10f;
            var rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = stretched ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretched)
            {
                renderer.velocityScale = 0.05f;
                renderer.lengthScale = 2f;
                var noSpin = system.rotationOverLifetime;
                noSpin.enabled = false;
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        private void CreateImpact()
        {
            if (_impactMaterial == null)
                return;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "FxImpacto";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _impactMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quad.SetActive(false);
            _impactQuad = quad.transform;
        }

        private void CreateTrail()
        {
            if (_trailMaterial == null)
                return;
            var go = new GameObject("FxEstela");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 0.18f;
            _trail = go.AddComponent<TrailRenderer>();
            _trail.sharedMaterial = _trailMaterial;
            _trail.time = 0.22f;
            _trail.minVertexDistance = 0.03f;
            _trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(1f, 0f));
            _trail.textureMode = LineTextureMode.Stretch;
            _trail.alignment = LineAlignment.View;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.emitting = false;
        }

        private void CreateWords()
        {
            if (_font == null)
                return;
            for (var i = 0; i < _words.Length; i++)
            {
                var go = new GameObject("FxPalabra");
                go.transform.SetParent(transform, false);
                var text = go.AddComponent<TextMeshPro>();
                text.font = _font;
                if (_fontMaterial != null)
                    text.fontSharedMaterial = _fontMaterial;
                text.fontSize = 3f;
                text.alignment = TextAlignmentOptions.Center;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                go.SetActive(false);
                _words[i] = text;
            }
        }
    }
}
