using TMPro;
using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Cartoon effects that punctuate the gnome's animations: dust rings on landings, a skid trail, puffs on a dash, a speed
    /// trail while thrown, an alert "!" with sweat drops before a fall or on a double take, an impact cloud when kicked,
    /// "¡JA!" when laughing, spit on the taunt's raspberry, sweat under the weight of a tower.
    /// Driven only by the Animator state the gnome is in (itself fed by replicated state on every peer), so everyone sees the
    /// same punctuation with no extra traffic. Particles are emitted by hand from pools built once; nothing allocates per frame.
    /// Sprint dust, petrify dust and dizzy stars already live in SprintFeel, PetrifyFeel and Kickable; this doesn't repeat them.
    /// </summary>
    public class GnomeCartoonFx : MonoBehaviour
    {
        private static readonly int LandId = Animator.StringToHash("Land");
        private static readonly int SoftLandId = Animator.StringToHash("AterrizajeSuave");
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

        [Tooltip("Animator of the visual model. Empty: the one PlayerMovement presents with, or the first child Animator.")]
        [SerializeField] private Animator _animator;
        [Tooltip("Dust puff sprite (particle material).")]
        [SerializeField] private Material _puffMaterial;
        [Tooltip("Sweat / spit drop sprite (particle material).")]
        [SerializeField] private Material _dropMaterial;
        [Tooltip("Alert burst with an exclamation mark (unlit quad material).")]
        [SerializeField] private Material _alertMaterial;
        [Tooltip("Speed-line strip for the trail (unlit material).")]
        [SerializeField] private Material _trailMaterial;
        [Tooltip("Comic font for the onomatopoeias.")]
        [SerializeField] private TMP_FontAsset _font;
        [Tooltip("Outline material of the comic font.")]
        [SerializeField] private Material _fontMaterial;
        [Tooltip("Dust colour (tints the puff sprite).")]
        [SerializeField] private Color _dustColor = new(1f, 0.95f, 0.85f);
        [Tooltip("Puff size (m) for a hard landing; the others scale from it.")]
        [SerializeField, Min(0.01f)] private float _puffSize = 0.1f;
        [Tooltip("Alert burst: height above the head bone (m), sideways offset to clear the hat (m) and size (m).")]
        [SerializeField] private Vector3 _alert = new(0.3f, 0.13f, 0.17f);
        [Tooltip("Width of an onomatopoeia at its biggest (m).")]
        [SerializeField, Min(0.05f)] private float _wordWidth = 0.22f;
        [Tooltip("Seconds between sweat drops while carrying one gnome; two gnomes sweat twice as fast.")]
        [SerializeField, Min(0.05f)] private float _sweatInterval = 0.5f;

        private Transform _head;
        private ParticleSystem _puffs;
        private ParticleSystem _drops;
        private Transform _alertQuad;
        private TrailRenderer _trail;
        private readonly TextMeshPro[] _words = new TextMeshPro[3];
        private readonly float[] _wordBorn = new float[3];
        private int _nextWord;
        private float _alertBorn = -10f;
        private int _state;
        private float _lastTime;
        private float _nextSweat, _nextSkidPuff, _nextLaughWord;
        private bool _ready;
        private Camera _camera;
        private ParticleSystem.EmitParams _emit;

        private const float WordLife = 0.7f;
        private static readonly Quaternion HalfTurn = Quaternion.Euler(0f, 180f, 0f);
        private const float AlertLife = 0.55f;

        /// <summary>Look-dev only: hands the effect assets to an instance added at runtime (call before its Start).</summary>
        public void UseAssets(Material puff, Material drop, Material alert, Material trail, TMP_FontAsset font, Material fontMaterial)
        {
            _puffMaterial = puff;
            _dropMaterial = drop;
            _alertMaterial = alert;
            _trailMaterial = trail;
            _font = font;
            _fontMaterial = fontMaterial;
        }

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
            CreateAlert();
            CreateTrail();
            CreateWords();
            _ready = true;
        }

        private void OnDisable()
        {
            if (_trail != null)
                _trail.emitting = false;
            if (_alertQuad != null)
                _alertQuad.gameObject.SetActive(false);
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

            // While blending into a state, the state being entered is the one that matters.
            var info = _animator.IsInTransition(0) ? _animator.GetNextAnimatorStateInfo(0) : _animator.GetCurrentAnimatorStateInfo(0);
            var state = info.shortNameHash;
            var time = info.normalizedTime;
            if (state != _state)
            {
                Enter(state);
                _state = state;
                _lastTime = 0f;
            }
            else if (time < _lastTime)
            {
                _lastTime = 0f; // the state restarted: its timed events count again
            }

            During(state, time, info.length);
            _lastTime = time;
            Present();
        }

        // ---------------- Triggers ----------------

        private void Enter(int state)
        {
            var feet = transform.position + Vector3.up * 0.02f;
            if (state == LandId)
                Ring(feet, 12, 1.3f, _puffSize);
            else if (state == SoftLandId)
                Ring(feet, 5, 0.7f, _puffSize * 0.55f);
            else if (state == DashId)
                Burst(feet - transform.forward * 0.05f, -transform.forward, 6, 1.4f, _puffSize * 0.7f);
            else if (state == BulletId)
                Ring(feet, 6, 1f, _puffSize * 0.6f);
            else if (state == FaceplantId)
                Ring(feet, 10, 1.1f, _puffSize * 0.9f);
            else if (state == FallStartId)
                Alarm();
            else if (state == KickedId)
                Ring(transform.position + Vector3.up * 0.2f, 9, 1.6f, _puffSize * 0.9f);
            else if (state == LaughId)
                _nextLaughWord = Time.time + 0.12f;

            if (_trail != null)
            {
                var flying = state == BulletId || state == ThrownId || state == DashId;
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
            else if (state == DoubleTakeId && Crossed(time, 0.5f))
            {
                Alarm();
            }
            else if (state == LaughId && time < 0.9f && Time.time >= _nextLaughWord)
            {
                _nextLaughWord = Time.time + 0.28f;
                Word("¡JA!", new Color(1f, 0.82f, 0.25f));
            }
            else if ((state == TauntId && Crossed(time, 0.64f)) || (state == TauntEchoId && Crossed(time, 0.65f)))
            {
                Spit();
                Word("¡PFFT!", new Color(1f, 0.55f, 0.7f));
            }
            else if (state == TowerBaseId && Time.time >= _nextSweat)
            {
                var load = Mathf.Max(_animator.GetFloat(TowerLoadParameter), 1f);
                _nextSweat = Time.time + _sweatInterval / load;
                Sweat(1);
            }
            else if (state == BoostId && Crossed(time, 0.4f))
            {
                Ring(feet, 6, 0.9f, _puffSize * 0.6f);
            }
            else if (state == ThrowId && Crossed(time, 0.42f))
            {
                Ring(feet, 4, 0.8f, _puffSize * 0.5f);
            }
            else if (state == FidgetId)
            {
                // Foot taps (see FidgetKeys: 1.35 s + i * 0.13, the odd ones put the foot down) and the sigh at 2.2 s.
                for (var i = 1; i < 6; i += 2)
                {
                    if (Crossed(time, (1.35f + i * 0.13f) / length))
                        Burst(feet + transform.right * 0.04f + transform.forward * 0.04f, Vector3.up, 2, 0.4f, _puffSize * 0.35f);
                }

                if (Crossed(time, 2.2f / length) && _head != null)
                    Burst(_head.position + transform.forward * 0.08f, transform.forward + Vector3.down * 0.3f, 1, 0.5f, _puffSize * 0.6f);
            }
        }

        private bool Crossed(float time, float mark) => _lastTime < mark && time >= mark;

        // ---------------- Effects ----------------

        private void Ring(Vector3 center, int count, float speed, float size)
        {
            for (var i = 0; i < count; i++)
            {
                var angle = (i + Random.value * 0.4f) / count * Mathf.PI * 2f;
                var direction = new Vector3(Mathf.Cos(angle), 0.15f, Mathf.Sin(angle));
                Emit(_puffs, center + direction * 0.04f, direction * speed * Random.Range(0.8f, 1.2f), size * Random.Range(0.8f, 1.2f), _dustColor);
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

        private void Alarm()
        {
            _alertBorn = Time.time;
            if (_alertQuad != null)
                _alertQuad.gameObject.SetActive(true);
            Sweat(2);
        }

        private void Word(string text, Color color)
        {
            var word = _words[_nextWord];
            if (word == null || _head == null)
                return;
            word.text = text;
            word.color = color;
            word.gameObject.SetActive(true);
            word.transform.position = _head.position + Vector3.up * 0.18f + transform.right * Random.Range(-0.08f, 0.08f);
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

        // Alert pops in (overshoot), holds, and snaps away; words float up and shrink. Both face the camera.
        private void Present()
        {
            if (_camera == null)
                _camera = Camera.main;
            var facing = _camera != null ? _camera.transform.rotation : Quaternion.identity;

            if (_alertQuad != null && _alertQuad.gameObject.activeSelf)
            {
                var age = Time.time - _alertBorn;
                if (age > AlertLife || _head == null)
                {
                    _alertQuad.gameObject.SetActive(false);
                }
                else
                {
                    var pop = age < 0.08f ? age / 0.08f * 1.3f : age < 0.16f ? Mathf.Lerp(1.3f, 1f, (age - 0.08f) / 0.08f) : age > AlertLife - 0.06f ? 0.4f : 1f;
                    var side = _camera != null ? _camera.transform.right : transform.right;
                    _alertQuad.SetPositionAndRotation(_head.position + Vector3.up * _alert.x + side * _alert.y, facing);
                    _alertQuad.localScale = Vector3.one * (_alert.z * pop / Mathf.Max(transform.lossyScale.x, 0.0001f));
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
                word.transform.position += Vector3.up * (0.35f * Time.deltaTime);
                // The text mesh is about 0.5 units wide at font size 3; scale it to the wanted world width.
                var scale = (t < 0.15f ? Mathf.Lerp(0.3f, 1f, t / 0.15f) : Mathf.Lerp(1f, 0.55f, (t - 0.15f) / 0.85f)) * (_wordWidth / 0.5f);
                word.transform.localScale = Vector3.one * (scale / Mathf.Max(transform.lossyScale.x, 0.0001f));
            }
        }

        // ---------------- Construction (once) ----------------

        private ParticleSystem CreateSystem(string name, Material material, float gravity, float life)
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
            main.maxParticles = 96;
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
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        private void CreateAlert()
        {
            if (_alertMaterial == null)
                return;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "FxAlerta";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _alertMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quad.SetActive(false);
            _alertQuad = quad.transform;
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
