using BetterTogether.Bot;
using BetterTogether.Diagnostics;
using BetterTogether.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BetterTogether.Environment
{
    /// <summary>
    /// The V2 illustrated look of a scene: switches on the ink-and-paper full-screen pass (global _GnoInkStrength) while the scene
    /// is loaded, and blends a «miniature lens» volume (shallow depth of field) in while the local player is a gnome, so a 0.5 m
    /// gnome sees a world of giants. Local presentation only; every peer decides from its own local player.
    /// The blur only reaches far things (Bryan, 2026-12-17: "el desenfoque debería ser con cosas más distantes, no puedo ver bien
    /// al campista"): it starts at <see cref="_lensStart"/> m and, while the camper is farther than that, it starts a few metres
    /// behind him so he always stays sharp.
    /// </summary>
    public class PostProcessLook : MonoBehaviour
    {
        private static readonly int InkStrengthId = Shader.PropertyToID("_GnoInkStrength");
        private static readonly int InkThicknessId = Shader.PropertyToID("_GnoInkThickness");
        private static readonly int DappleStrengthId = Shader.PropertyToID("_GnoDappleStrength");
        private static readonly int DappleClearId = Shader.PropertyToID("_GnoDappleClear");

        [Tooltip("Strength of the ink lines and paper grain (0 off, 1 full).")]
        [SerializeField, Range(0f, 1f)] private float _inkStrength = 1f;
        [Tooltip("Multiplier of the ink line thickness (1 = the game's lines; the trailer draws bolder ones).")]
        [SerializeField, Range(0.5f, 3f)] private float _inkThickness = 1f;
        [Tooltip("Dappled light from an unseen canopy (0 off, 1 full).")]
        [SerializeField, Range(0f, 1f)] private float _dappleStrength = 0.55f;
        [Tooltip("Centre (x, z) and radius of the sunny clearing, where the dapple is weak.")]
        [SerializeField] private Vector3 _sunnyClearing = new(0f, 0f, 7f);
        [Tooltip("Volume with the gnome's miniature lens; its weight follows the local player's role.")]
        [SerializeField] private Volume _gnomeLens;
        [Tooltip("Seconds the lens takes to blend in or out.")]
        [SerializeField, Min(0.01f)] private float _blendSeconds = 0.6f;
        [Tooltip("Metres from the camera where the gnome's blur starts (it was 5 m in the lens profile, which blurred the camper).")]
        [SerializeField, Min(0f)] private float _lensStart = 14f;
        [Tooltip("Metres over which the blur ramps up to full after its start.")]
        [SerializeField, Min(1f)] private float _lensRamp = 30f;
        [Tooltip("Maximum blur radius (the profile had 1.2).")]
        [SerializeField, Range(0.5f, 1.5f)] private float _lensMaxRadius = 1f;
        [Tooltip("Keep the camper sharp: while he is farther than the start, the blur starts this many metres behind him.")]
        [SerializeField] private bool _keepCamperSharp = true;
        [SerializeField, Min(0f)] private float _camperMargin = 4f;
        [Tooltip("Farthest the blur start may move to follow the camper (the fog hides everything past ~75 m).")]
        [SerializeField, Min(1f)] private float _lensStartMax = 45f;
        [Tooltip("How fast the blur start follows the camper (1/s, frame-rate independent).")]
        [SerializeField, Min(0.1f)] private float _lensFollowRate = 3f;

        private HeightTestWalker _walker;
        private VolumeProfile _lensProfile;
        private DepthOfField _dof;
        private float _start;

        private void OnEnable()
        {
            Shader.SetGlobalFloat(InkStrengthId, _inkStrength);
            Shader.SetGlobalFloat(InkThicknessId, _inkThickness);
            Shader.SetGlobalFloat(DappleStrengthId, _dappleStrength);
            Shader.SetGlobalVector(DappleClearId, _sunnyClearing);
            _walker = FindFirstObjectByType<HeightTestWalker>();
            // Our own copy of the lens profile (Volume.profile instantiates it), so the runtime focus never edits the asset.
            if (_gnomeLens != null && _dof == null)
            {
                _lensProfile = _gnomeLens.profile;
                if (_lensProfile != null && _lensProfile.TryGet(out _dof))
                {
                    _dof.gaussianMaxRadius.Override(_lensMaxRadius);
                    _start = _lensStart;
                    ApplyLens(_start);
                }
            }
        }

        private void OnDestroy()
        {
            if (_lensProfile != null && _gnomeLens != null && _lensProfile != _gnomeLens.sharedProfile)
                Destroy(_lensProfile);
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(InkStrengthId, 0f);
            Shader.SetGlobalFloat(InkThicknessId, 1f);
            Shader.SetGlobalFloat(DappleStrengthId, 0f);
        }

        private void Update()
        {
            if (_gnomeLens == null)
                return;

            var gnome = GnomeStack.Local != null || (_walker != null && _walker.isActiveAndEnabled && !_walker.IsCamper);
            _gnomeLens.weight = Mathf.MoveTowards(_gnomeLens.weight, gnome ? 1f : 0f, Time.deltaTime / _blendSeconds);
            if (_dof == null || _gnomeLens.weight <= 0f)
                return;

            var target = _lensStart;
            var camper = _keepCamperSharp ? CampistaBot.Instance : null;
            var view = camper != null ? Camera.main : null;
            if (view != null)
            {
                var behind = Vector3.Distance(view.transform.position, camper.transform.position) + _camperMargin;
                target = Mathf.Clamp(behind, _lensStart, _lensStartMax);
            }
            _start = Mathf.Lerp(_start, target, 1f - Mathf.Exp(-_lensFollowRate * Time.deltaTime));
            ApplyLens(_start);
        }

        private void ApplyLens(float start)
        {
            _dof.gaussianStart.Override(start);
            _dof.gaussianEnd.Override(start + _lensRamp);
        }

#if UNITY_EDITOR
        /// <summary>Editor only: wiring from the level builder.</summary>
        public void Configure(Volume gnomeLens) => _gnomeLens = gnomeLens;
#endif
    }
}
