using BetterTogether.Audio;
using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// Makes a big plant look alive: a slow sway and a soft breathing scale, each plant on its own phase, plus a springy reaction
    /// when a <see cref="PlantToucher"/> brushes past (squash and stretch, a lean away and an optional particle burst: spores,
    /// bubbles, leaves). Local presentation only (no network state): every peer animates its own copy.
    /// </summary>
    public class LivingPlant : MonoBehaviour
    {
        [Header("Idle")]
        [Tooltip("Sway amplitude (degrees).")]
        [SerializeField, Min(0f)] private float _swayDegrees = 3f;
        [Tooltip("Sway cycles per second.")]
        [SerializeField, Min(0f)] private float _swaySpeed = 0.35f;
        [Tooltip("Breathing scale amplitude (fraction of the size).")]
        [SerializeField, Min(0f)] private float _breath = 0.025f;
        [Tooltip("Breaths per second.")]
        [SerializeField, Min(0f)] private float _breathSpeed = 0.22f;

        [Header("Reaction")]
        [Tooltip("Horizontal distance (m) at which a toucher makes the plant react. 0 = never.")]
        [SerializeField, Min(0f)] private float _reactRadius = 1.2f;
        [Tooltip("Squash amount of a reaction (fraction of the size).")]
        [SerializeField, Min(0f)] private float _squash = 0.12f;
        [Tooltip("Lean away from the toucher (degrees).")]
        [SerializeField, Min(0f)] private float _lean = 8f;
        [Tooltip("Spring stiffness: higher wobbles faster.")]
        [SerializeField, Min(1f)] private float _stiffness = 120f;
        [Tooltip("Spring damping: higher settles sooner.")]
        [SerializeField, Min(0f)] private float _damping = 7f;
        [Tooltip("Particles emitted on each reaction. Optional.")]
        [SerializeField] private ParticleSystem _burst;
        [Tooltip("How many particles a reaction emits.")]
        [SerializeField, Min(0)] private int _burstCount = 16;
        [Tooltip("Seconds before the plant can react again.")]
        [SerializeField, Min(0f)] private float _cooldown = 0.6f;

        [Header("Sound")]
        [Tooltip("Spatial cue when someone bumps into the plant (a mushroom's push, by colour). May be empty.")]
        [SerializeField] private SoundCue _touchSfx;
        [Tooltip("Spatial cue the plant makes by itself now and then while the listener is near (the umbrella mushroom's own sound). May be empty.")]
        [SerializeField] private SoundCue _ambientSfx;
        [Tooltip("Seconds between two ambient sounds (random in this range).")]
        [SerializeField] private Vector2 _ambientInterval = new(18f, 40f);
        [Tooltip("The ambient sound only plays when the listener is within this distance (m).")]
        [SerializeField, Min(1f)] private float _ambientRange = 14f;
        [Tooltip("Glow colour (HDR) the whole cap lights up with while its sound plays; black = no light.")]
        [SerializeField, ColorUsage(false, true)] private Color _flashColor = Color.black;
        [Tooltip("Seconds the light lasts (the length of the ambient sound).")]
        [SerializeField, Min(0.05f)] private float _flashTime = 0.8f;

        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int GlowStartId = Shader.PropertyToID("_GlowStart");
        private static MaterialPropertyBlock _block;
        // The cap renderers (material named "...Sombrero..."), found in Awake only for plants that flash.
        private Renderer[] _capRenderers;
        private float _flashStart = float.NegativeInfinity;
        private bool _flashing;
        private float _nextAmbient;

        private Quaternion _baseRotation;
        private Vector3 _baseScale;
        private float _phase;

        // Spring state: _wobble drives squash/stretch, _tilt the lean (local axis away from the toucher).
        private float _wobble;
        private float _wobbleVelocity;
        private Vector2 _tilt;
        private Vector2 _tiltVelocity;
        private bool _touched;
        private float _nextReaction;

        private void Awake()
        {
            _baseRotation = transform.localRotation;
            _baseScale = transform.localScale;
            var p = transform.position;
            _phase = Mathf.Repeat(p.x * 0.37f + p.z * 0.61f, 1f) * Mathf.PI * 2f;
            _nextAmbient = Time.time + Random.Range(_ambientInterval.x * 0.3f, _ambientInterval.y);
            if (_flashColor.maxColorComponent > 0f)
                FindCapRenderers();
        }

        /// <summary>Kicks the spring from outside (a snap, a landing). <paramref name="from"/> is the world point the push comes from.</summary>
        public void Kick(float strength, Vector3 from)
        {
            _wobbleVelocity -= strength * 14f;
            var away = transform.position - from;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-4f)
            {
                away = transform.InverseTransformDirection(away.normalized);
                _tiltVelocity += new Vector2(away.z, -away.x) * strength * 60f;
            }

            if (_burst != null && _burstCount > 0)
                _burst.Emit(Mathf.RoundToInt(_burstCount * Mathf.Clamp(strength, 0.4f, 1.5f)));
        }

        private void LateUpdate()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            DetectTouch();
            UpdateAmbientSound();
            UpdateFlash();

            // Damped springs back to rest.
            _wobbleVelocity += (-_stiffness * _wobble - _damping * _wobbleVelocity) * dt;
            _wobble += _wobbleVelocity * dt;
            _tiltVelocity += (-_stiffness * 0.6f * _tilt - _damping * _tiltVelocity) * dt;
            _tilt += _tiltVelocity * dt;

            var t = Time.time;
            var swayX = Mathf.Sin(t * _swaySpeed * Mathf.PI * 2f + _phase) * _swayDegrees + _tilt.x * _lean;
            var swayZ = Mathf.Cos(t * _swaySpeed * Mathf.PI * 1.3f + _phase * 1.7f) * _swayDegrees * 0.6f + _tilt.y * _lean;
            transform.localRotation = _baseRotation * Quaternion.Euler(swayX, 0f, swayZ);

            var breath = 1f + Mathf.Sin(t * _breathSpeed * Mathf.PI * 2f + _phase) * _breath;
            var squash = Mathf.Clamp(_wobble * _squash, -0.4f, 0.4f);
            var wide = breath * (1f - squash * 0.5f);
            var tall = (2f - breath) * (1f + squash);
            transform.localScale = new Vector3(_baseScale.x * wide, _baseScale.y * tall, _baseScale.z * wide);
        }

        // The plant's own sound, only near the listener so a far one costs nothing; it lights up while it sounds.
        private void UpdateAmbientSound()
        {
            if (_ambientSfx == null || Time.time < _nextAmbient)
                return;

            _nextAmbient = Time.time + Random.Range(_ambientInterval.x, _ambientInterval.y);
            var view = Camera.main;
            if (view == null || (view.transform.position - transform.position).sqrMagnitude > _ambientRange * _ambientRange)
                return;

            _ambientSfx.PlayAt(transform.position);
            Flash();
        }

        private void Flash()
        {
            if (_capRenderers == null || _capRenderers.Length == 0)
                return;

            _flashStart = Time.time;
            _flashing = true;
        }

        // Quick rise, then a fade over the sound's length. The glow normally starts high on the plant (_GlowStart), so while
        // flashing it starts below the cap and the whole cap lights; the property block is cleared at the end so it batches again.
        private void UpdateFlash()
        {
            if (!_flashing)
                return;

            var u = (Time.time - _flashStart) / _flashTime;
            if (u >= 1f)
            {
                _flashing = false;
                foreach (var r in _capRenderers)
                    r.SetPropertyBlock(null);
                return;
            }

            var amount = u < 0.15f ? u / 0.15f : 1f - (u - 0.15f) / 0.85f;
            _block ??= new MaterialPropertyBlock();
            foreach (var r in _capRenderers)
            {
                r.GetPropertyBlock(_block);
                _block.SetColor(GlowColorId, _flashColor * amount);
                _block.SetFloat(GlowStartId, -1f);
                r.SetPropertyBlock(_block);
            }
        }

        private void FindCapRenderers()
        {
            var renderers = GetComponentsInChildren<MeshRenderer>(true);
            var count = 0;
            foreach (var r in renderers)
            {
                var material = r.sharedMaterial;
                if (material != null && material.HasProperty(GlowColorId) && material.name.Contains("Sombrero"))
                    renderers[count++] = r;
            }

            System.Array.Resize(ref renderers, count);
            _capRenderers = renderers;
        }

        private void DetectTouch()
        {
            if (_reactRadius <= 0f)
                return;

            var toucher = PlantToucher.Nearest(transform.position, out var distance);
            var inside = toucher != null && distance < _reactRadius * Mathf.Max(_baseScale.x, 0.5f);
            if (inside && !_touched && Time.time >= _nextReaction)
            {
                // Running through hits harder than tiptoeing.
                Kick(Mathf.Lerp(0.5f, 1.3f, Mathf.InverseLerp(1f, 6f, toucher.Speed)), toucher.Point);
                // A gnome doesn't hear the plants the other gnomes bump into (the voice chat comes first); its own and the camper's yes.
                if (_touchSfx != null && !Audio.HearingRules.IsAllyGnome(toucher.Character))
                {
                    _touchSfx.PlayAt(transform.position);
                    Flash();
                }
                _nextReaction = Time.time + _cooldown;
            }

            _touched = inside;
        }

#if UNITY_EDITOR
        /// <summary>Editor only: reaction setup for the level builder.</summary>
        public void ConfigureReaction(float radius, float squash, float lean, ParticleSystem burst, int burstCount)
        {
            _reactRadius = radius;
            _squash = squash;
            _lean = lean;
            _burst = burst;
            _burstCount = burstCount;
        }
#endif
    }
}
