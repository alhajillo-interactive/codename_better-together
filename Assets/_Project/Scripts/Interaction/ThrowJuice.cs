using BetterTogether.Audio;
using BetterTogether.Combat;
using BetterTogether.Localization;
using BetterTogether.Player;
using BetterTogether.UI;
using TMPro;
using UnityEngine;

namespace BetterTogether.Interaction
{
    /// <summary>
    /// Game feel of throwing things (Bryan, 2026-12-16: "game feeling y juice para mejorar la sensación de lanzar cosas y de que te
    /// lancen cosas"). Presentation only, one per scene (ThrowablesBuilder puts it under "Lanzables"):
    /// - the thrower feels the throw at once (field of view kick, a small roll, a whoosh), before the master answers;
    /// - everyone sees a speed trail behind a thrown item and hears it fly;
    /// - a hit shows an impact star, a burst of dust and sparks, a comic word and a squash of the item, plays the hit sound,
    ///   freezes the victim's animation for a moment (hit stop) and nudges the view of anyone close by;
    /// - the thrower gets a hit confirm (a stronger kick and a sound), a human camper who is hit feels it in his view, and the
    ///   camper bot flinches. A gnome who is hit already gets the kick's shake, roll and flash from Kickable.
    /// Carryable calls it from its presentation RPCs and from the local thrower's input: it never reads or writes networked state.
    /// Everything is built once in Awake; nothing allocates per frame. Never touches Time.timeScale.
    /// </summary>
    public class ThrowJuice : MonoBehaviour
    {
        private const int TrailCount = 4;
        private const int StarCount = 3;
        private const int WordCount = 3;
        private const int PopCount = 4;
        private const float WordLife = 0.6f;
        private static readonly Quaternion HalfTurn = Quaternion.Euler(0f, 180f, 0f);

        /// <summary>The juice of the loaded scene, or null (no feel, nothing breaks).</summary>
        public static ThrowJuice Instance { get; private set; }

        [Header("Assets (GnoMore > V2 > Lanzables)")]
        [Tooltip("Dust puff sprite (particle material).")]
        [SerializeField] private Material _puffMaterial;
        [Tooltip("Impact star sprite (unlit quad material).")]
        [SerializeField] private Material _impactMaterial;
        [Tooltip("Speed trail material.")]
        [SerializeField] private Material _trailMaterial;
        [Tooltip("Spark streak sprite (stretched particles).")]
        [SerializeField] private Material _sparkMaterial;
        [Tooltip("Comic font of the hit words.")]
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private Material _fontMaterial;

        [Header("Sounds")]
        [Tooltip("Whoosh of a throw: heard by the thrower at once and by everyone else where the item leaves the hands.")]
        [SerializeField] private SoundCue _throwSound;
        [Tooltip("Sound of a thrown item hitting someone, where it hits.")]
        [SerializeField] private SoundCue _hitSound;
        [Tooltip("Extra sound only the thrower hears when the throw lands.")]
        [SerializeField] private SoundCue _confirmSound;

        [Header("Thrower")]
        [Tooltip("Field of view kick (degrees) and its time (s) the moment the thrower lets go.")]
        [SerializeField] private Vector2 _throwFov = new(3f, 0.16f);
        [Tooltip("Roll (degrees) and its time (s) of the thrower's view as the arm swings.")]
        [SerializeField] private Vector2 _throwRoll = new(-2f, 0.14f);
        [Tooltip("Field of view kick (degrees) and its time (s) when the throw hits someone.")]
        [SerializeField] private Vector2 _confirmFov = new(4.5f, 0.22f);

        [Header("Hit")]
        [Tooltip("Seconds the victim's animation freezes on impact (visual hit stop).")]
        [SerializeField, Min(0f)] private float _hitStopSeconds = 0.09f;
        [Tooltip("Impact star: size (m) and how long it stays (s).")]
        [SerializeField] private Vector2 _impact = new(0.45f, 0.1f);
        [Tooltip("Dust puffs and sparks in a hit burst.")]
        [SerializeField, Min(0)] private int _puffCount = 7;
        [SerializeField, Min(0)] private int _sparkCount = 6;
        [Tooltip("Size (m) of a dust puff.")]
        [SerializeField, Min(0.01f)] private float _puffSize = 0.16f;
        [Tooltip("Width (m) of a hit word.")]
        [SerializeField, Min(0.05f)] private float _wordWidth = 0.55f;
        [Tooltip("Squash of the item on impact (scale at the peak) and its time (s).")]
        [SerializeField] private Vector2 _pop = new(1.45f, 0.16f);
        [Tooltip("Players this close (m) to a hit feel it in their view.")]
        [SerializeField, Min(0f)] private float _nearRange = 6f;
        [Tooltip("Field of view kick (degrees) at the hit for a view right next to it (it fades with distance).")]
        [SerializeField] private float _nearFov = 2f;
        [Tooltip("Roll (degrees), time (s) and flash of a human camper's view when a thrown item hits him.")]
        [SerializeField] private Vector2 _camperRoll = new(5f, 0.25f);
        [SerializeField] private Color _camperFlash = new(1f, 1f, 1f, 0.25f);
        [SerializeField, Min(0f)] private float _camperFlashTime = 0.1f;

        [Header("Gamepad")]
        [Tooltip("Vibration of the thrower's gamepad at the throw: heavy motor, light motor (0..1) and seconds.")]
        [SerializeField] private Vector3 _throwRumble = new(0.1f, 0.3f, 0.08f);
        [Tooltip("Vibration of the thrower's gamepad when the throw hits someone: heavy motor, light motor (0..1) and seconds.")]
        [SerializeField] private Vector3 _confirmRumble = new(0.35f, 0.55f, 0.12f);
        [Tooltip("Vibration of the gamepad of whoever is hit: heavy motor, light motor (0..1) and seconds.")]
        [SerializeField] private Vector3 _victimRumble = new(0.7f, 0.8f, 0.22f);

        [Header("Trail")]
        [Tooltip("Seconds the trail lasts behind the item, and its width (m) at the head.")]
        [SerializeField] private Vector2 _trail = new(0.22f, 0.12f);
        [Tooltip("Below this speed (m/s) the trail stops.")]
        [SerializeField, Min(0f)] private float _trailMinSpeed = 3f;
        [Tooltip("The trail stops after this many seconds anyway.")]
        [SerializeField, Min(0.1f)] private float _trailMaxSeconds = 2.5f;

        private struct TrailSlot
        {
            public TrailRenderer Trail;
            public Carryable Item;
            public Vector3 Last;
            public float Started;
        }

        private struct PopSlot
        {
            public Transform Visual;
            public Vector3 Rest;
            public float Started;
        }

        private readonly TrailSlot[] _trails = new TrailSlot[TrailCount];
        private readonly Transform[] _stars = new Transform[StarCount];
        private readonly float[] _starBorn = new float[StarCount];
        private readonly TextMeshPro[] _words = new TextMeshPro[WordCount];
        private readonly float[] _wordBorn = new float[WordCount];
        private readonly PopSlot[] _pops = new PopSlot[PopCount];
        private ParticleSystem _puffs;
        private ParticleSystem _sparks;
        private ParticleSystem.EmitParams _emit;
        private int _nextStar;
        private int _nextWord;
        private int _nextPop;
        private Animator _flinch;
        private float _flinchUntil = -1f;
        private Camera _camera;

        private void Awake()
        {
            if (Instance != null && Instance != this)
                Debug.LogWarning($"{name}: another ThrowJuice ({Instance.name}) is already active; this one replaces it.", this);
            Instance = this;

            _puffs = CreateSystem("FxLanzablePolvo", _puffMaterial, 0f, 0.45f, false);
            _sparks = CreateSystem("FxLanzableChispas", _sparkMaterial, 0.6f, 0.25f, true);
            for (var i = 0; i < TrailCount; i++)
                _trails[i].Trail = CreateTrail(i);
            for (var i = 0; i < StarCount; i++)
                _stars[i] = CreateStar(i);
            for (var i = 0; i < WordCount; i++)
                _words[i] = CreateWord(i);
        }

        private void OnDestroy()
        {
            ReleaseFlinch();
            if (Instance == this)
                Instance = null;
        }

        // ---------------- Calls from Carryable ----------------

        /// <summary>Local thrower, at the press (before the master answers): the view kicks and the whoosh plays.</summary>
        public void ThrowLocal()
        {
            var punch = CameraPunch.Instance;
            if (punch != null)
            {
                punch.PunchFov(_throwFov.x, _throwFov.y);
                punch.PunchRoll(_throwRoll.x, _throwRoll.y);
            }

            Rumble.Pulse(_throwRumble.x, _throwRumble.y, _throwRumble.z);

            if (_throwSound != null && View() != null)
                _throwSound.PlayAt(_camera.transform.position);
        }

        /// <summary>Every peer, when the master lets a thrown item go: the trail starts; others than the thrower hear the whoosh.</summary>
        public void Thrown(Carryable item, Vector3 position, bool localThrower)
        {
            if (!localThrower && _throwSound != null)
                _throwSound.PlayAt(position);
            StartTrail(item);
        }

        /// <summary>
        /// Every peer, when a thrown item hits someone. <paramref name="victim"/> is the player or camper bot hit (may be null on a
        /// peer that does not know it); <paramref name="localThrower"/> / <paramref name="localVictim"/> say whose view this is.
        /// </summary>
        public void Hit(Carryable item, Vector3 position, Vector3 direction, Component victim, bool gnomeVictim, bool localThrower, bool localVictim)
        {
            StopTrail(item);
            if (_hitSound != null)
                _hitSound.PlayAt(position);

            ShowStar(position);
            Burst(position, direction);
            Word(position, Loc.T(gnomeVictim ? "fx.pum" : "fx.toc"), gnomeVictim ? new Color(1f, 0.85f, 0.25f) : new Color(1f, 0.45f, 0.3f));
            Pop(item);

            // The victim freezes for a moment where it was hit.
            if (victim != null)
            {
                if (victim.TryGetComponent<Kickable>(out var kickable))
                    kickable.PlayHitStop(_hitStopSeconds, direction);
                else
                    Flinch(victim.GetComponentInChildren<Animator>());
            }

            if (localThrower)
                Rumble.Pulse(_confirmRumble.x, _confirmRumble.y, _confirmRumble.z);
            else if (localVictim)
                Rumble.Pulse(_victimRumble.x, _victimRumble.y, _victimRumble.z);

            var punch = CameraPunch.Instance;
            if (localThrower)
            {
                if (punch != null)
                    punch.PunchFov(_confirmFov.x, _confirmFov.y);
                if (_confirmSound != null && View() != null)
                    _confirmSound.PlayAt(_camera.transform.position);
            }
            else if (localVictim && !gnomeVictim)
            {
                // A human camper hit by a thrown item (a gnome gets the kick's own feel from Kickable).
                if (punch != null)
                {
                    var side = View() != null && Vector3.Dot(direction, _camera.transform.right) < 0f ? -1f : 1f;
                    punch.PunchRoll(side * _camperRoll.x, _camperRoll.y);
                }

                if (ScreenFlash.Instance != null)
                    ScreenFlash.Instance.Flash(_camperFlash, _camperFlashTime);
            }
            else if (!localVictim && punch != null && View() != null && _nearRange > 0f)
            {
                var distance = Vector3.Distance(_camera.transform.position, position);
                if (distance < _nearRange)
                    punch.PunchFov(_nearFov * (1f - distance / _nearRange), _confirmFov.y);
            }
        }

        /// <summary>Every peer: the thrown item stopped flying without a hit (bump, grab, reset).</summary>
        public void StopTrail(Carryable item)
        {
            for (var i = 0; i < TrailCount; i++)
                if (_trails[i].Item == item)
                    EndTrail(i);
        }

        // ---------------- Presentation ----------------

        private void LateUpdate()
        {
            var now = Time.time;
            var dt = Mathf.Max(Time.deltaTime, 1e-4f);
            for (var i = 0; i < TrailCount; i++)
            {
                ref var slot = ref _trails[i];
                if (slot.Item == null)
                    continue;

                var position = slot.Item.transform.position;
                var speed = (position - slot.Last).magnitude / dt;
                slot.Last = position;
                slot.Trail.transform.position = position;
                // Give it a few frames to leave the hands before the speed can stop it.
                if (slot.Item.HolderCount > 0 || now - slot.Started > _trailMaxSeconds || (now - slot.Started > 0.12f && speed < _trailMinSpeed))
                    EndTrail(i);
            }

            var facing = View() != null ? _camera.transform.rotation : Quaternion.identity;
            for (var i = 0; i < StarCount; i++)
            {
                var star = _stars[i];
                if (star == null || !star.gameObject.activeSelf)
                    continue;
                var age = now - _starBorn[i];
                if (age > _impact.y)
                {
                    star.gameObject.SetActive(false);
                    continue;
                }

                star.rotation = facing;
                star.localScale = Vector3.one * (_impact.x * (age < _impact.y * 0.5f ? 1.15f : 0.9f));
            }

            for (var i = 0; i < WordCount; i++)
            {
                var word = _words[i];
                if (word == null || !word.gameObject.activeSelf)
                    continue;
                var age = now - _wordBorn[i];
                if (age > WordLife)
                {
                    word.gameObject.SetActive(false);
                    continue;
                }

                var t = age / WordLife;
                word.transform.rotation = facing * HalfTurn;
                word.transform.position += Vector3.up * (0.5f * Time.deltaTime);
                var pop = age < 0.08f ? Mathf.Lerp(1.6f, 1f, age / 0.08f) : Mathf.Lerp(1f, 0.6f, (t - 0.13f) / 0.87f);
                // The text mesh is about 0.5 units wide at font size 3.
                word.transform.localScale = Vector3.one * (pop * _wordWidth / 0.5f);
            }

            for (var i = 0; i < PopCount; i++)
            {
                ref var pop = ref _pops[i];
                if (pop.Visual == null)
                    continue;
                var u = (now - pop.Started) / Mathf.Max(_pop.y, 0.01f);
                if (u >= 1f)
                {
                    pop.Visual.localScale = pop.Rest;
                    pop.Visual = null;
                    continue;
                }

                // Squash flat along the hit, then spring back with a small overshoot.
                var s = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.5f);
                var wide = 1f + (_pop.x - 1f) * s;
                var flat = 1f - (_pop.x - 1f) * 0.6f * s;
                pop.Visual.localScale = new Vector3(pop.Rest.x * wide, pop.Rest.y * flat, pop.Rest.z * wide);
            }

            if (_flinch != null && now >= _flinchUntil)
                ReleaseFlinch();
        }

        private void StartTrail(Carryable item)
        {
            if (item == null)
                return;

            var pick = -1;
            var oldest = float.MaxValue;
            for (var i = 0; i < TrailCount; i++)
            {
                if (_trails[i].Item == item || _trails[i].Item == null)
                {
                    pick = i;
                    break;
                }

                if (_trails[i].Started < oldest)
                {
                    oldest = _trails[i].Started;
                    pick = i;
                }
            }

            ref var slot = ref _trails[pick];
            if (slot.Trail == null)
                return;
            var position = item.transform.position;
            slot.Item = item;
            slot.Last = position;
            slot.Started = Time.time;
            slot.Trail.emitting = false;
            slot.Trail.transform.position = position;
            slot.Trail.Clear();
            slot.Trail.emitting = true;
        }

        private void EndTrail(int i)
        {
            _trails[i].Item = null;
            if (_trails[i].Trail != null)
                _trails[i].Trail.emitting = false; // What was drawn fades out on its own.
        }

        private void ShowStar(Vector3 position)
        {
            var star = _stars[_nextStar];
            if (star == null)
                return;
            _starBorn[_nextStar] = Time.time;
            _nextStar = (_nextStar + 1) % StarCount;
            star.position = position;
            star.gameObject.SetActive(true);
        }

        private void Burst(Vector3 position, Vector3 direction)
        {
            var back = direction.sqrMagnitude > 1e-4f ? -direction.normalized : Vector3.up;
            for (var i = 0; i < _puffCount; i++)
            {
                var spread = (Random.insideUnitSphere + back * 0.6f + Vector3.up * 0.3f).normalized;
                Emit(_puffs, position, spread * Random.Range(1.2f, 2.4f), _puffSize * Random.Range(0.8f, 1.3f), new Color(1f, 0.96f, 0.88f));
            }

            for (var i = 0; i < _sparkCount; i++)
            {
                var spread = (Random.onUnitSphere + Vector3.up * 0.4f).normalized;
                Emit(_sparks, position, spread * Random.Range(3f, 5.5f), _puffSize * 0.35f, new Color(1f, 0.9f, 0.45f));
            }
        }

        private void Word(Vector3 position, string text, Color color)
        {
            var word = _words[_nextWord];
            if (word == null || string.IsNullOrEmpty(text))
                return;
            _wordBorn[_nextWord] = Time.time;
            _nextWord = (_nextWord + 1) % WordCount;
            word.text = text;
            word.color = color;
            var side = View() != null ? _camera.transform.right * Random.Range(-0.1f, 0.1f) : Vector3.zero;
            word.transform.position = position + Vector3.up * 0.35f + side;
            word.gameObject.SetActive(true);
        }

        private void Pop(Carryable item)
        {
            if (item == null)
                return;
            var renderer = item.GetComponentInChildren<MeshRenderer>();
            if (renderer == null || renderer.transform == item.transform)
                return; // Only a child visual is squashed: the item's own scale is its collider's.

            var visual = renderer.transform;
            for (var i = 0; i < PopCount; i++)
                if (_pops[i].Visual == visual)
                {
                    _pops[i].Started = Time.time; // Already squashing: start again from its rest scale.
                    return;
                }

            ref var pop = ref _pops[_nextPop];
            if (pop.Visual != null)
                pop.Visual.localScale = pop.Rest;
            _nextPop = (_nextPop + 1) % PopCount;
            pop.Visual = visual;
            pop.Rest = visual.localScale;
            pop.Started = Time.time;
        }

        // The camper bot has no Kickable: its animation freezes here for the hit stop.
        private void Flinch(Animator animator)
        {
            if (animator == null || _hitStopSeconds <= 0f)
                return;
            if (_flinch != null && _flinch != animator)
                ReleaseFlinch();
            _flinch = animator;
            _flinchUntil = Time.time + _hitStopSeconds;
            AnimatorFreeze.Set(animator, AnimatorFreeze.Reason.HitStop, true);
        }

        private void ReleaseFlinch()
        {
            if (_flinch != null)
                AnimatorFreeze.Set(_flinch, AnimatorFreeze.Reason.HitStop, false);
            _flinch = null;
            _flinchUntil = -1f;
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

        private Camera View()
        {
            if (_camera == null || !_camera.isActiveAndEnabled)
                _camera = Camera.main;
            return _camera;
        }

        // ---------------- Construction (once) ----------------

        private ParticleSystem CreateSystem(string systemName, Material material, float gravity, float life, bool stretched)
        {
            if (material == null)
                return null;
            var go = new GameObject(systemName);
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
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;

            // Cartoon puff: pops to full size fast, then shrinks away.
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.15f, 1.1f), new Keyframe(0.5f, 0.9f), new Keyframe(1f, 0f)));
            var limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = stretched ? 2f : 5f;
            limit.limit = 12f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = stretched ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretched)
            {
                renderer.velocityScale = 0.05f;
                renderer.lengthScale = 2f;
            }
            else
            {
                var rotation = system.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            }

            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        private TrailRenderer CreateTrail(int index)
        {
            if (_trailMaterial == null)
                return null;
            var go = new GameObject("FxLanzableEstela" + index);
            go.transform.SetParent(transform, false);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = _trailMaterial;
            trail.time = _trail.x;
            trail.minVertexDistance = 0.03f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, _trail.y), new Keyframe(1f, 0f));
            trail.textureMode = LineTextureMode.Stretch;
            trail.alignment = LineAlignment.View;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            return trail;
        }

        private Transform CreateStar(int index)
        {
            if (_impactMaterial == null)
                return null;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "FxLanzableImpacto" + index;
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _impactMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            quad.SetActive(false);
            return quad.transform;
        }

        private TextMeshPro CreateWord(int index)
        {
            if (_font == null)
                return null;
            var go = new GameObject("FxLanzablePalabra" + index);
            go.transform.SetParent(transform, false);
            var text = go.AddComponent<TextMeshPro>();
            text.font = _font;
            if (_fontMaterial != null)
                text.fontSharedMaterial = _fontMaterial;
            text.fontSize = 3f;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            go.SetActive(false);
            return text;
        }
    }
}
