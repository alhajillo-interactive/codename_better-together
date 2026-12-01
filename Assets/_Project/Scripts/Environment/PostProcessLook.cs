using BetterTogether.Diagnostics;
using BetterTogether.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace BetterTogether.Environment
{
    /// <summary>
    /// The V2 illustrated look of a scene: switches on the ink-and-paper full-screen pass (global _GnoInkStrength) while the scene
    /// is loaded, and blends a «miniature lens» volume (shallow depth of field) in while the local player is a gnome, so a 0.5 m
    /// gnome sees a world of giants. Local presentation only; every peer decides from its own local player.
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

        private HeightTestWalker _walker;

        private void OnEnable()
        {
            Shader.SetGlobalFloat(InkStrengthId, _inkStrength);
            Shader.SetGlobalFloat(InkThicknessId, _inkThickness);
            Shader.SetGlobalFloat(DappleStrengthId, _dappleStrength);
            Shader.SetGlobalVector(DappleClearId, _sunnyClearing);
            _walker = FindFirstObjectByType<HeightTestWalker>();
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
        }

#if UNITY_EDITOR
        /// <summary>Editor only: wiring from the level builder.</summary>
        public void Configure(Volume gnomeLens) => _gnomeLens = gnomeLens;
#endif
    }
}
