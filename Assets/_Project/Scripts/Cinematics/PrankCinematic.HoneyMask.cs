using BetterTogether.Bot.Logic;
using BetterTogether.Repair;
using BetterTogether.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BetterTogether.Cinematics
{
    /// <summary>
    /// "Todo naranja" (Bryan, 2026-12-18: "en vez de verse la cara, se vea todo naranja como de miel"). Two layers on top of the
    /// honey coat (PrankCinematic.HoneyCoat), both presentation only and local to each screen:
    /// 1. Honey on the lens: at the splat a sheet of honey covers the whole screen, holds a moment and runs down off it in uneven
    ///    columns, uncovering the shot (Resources/Shaders/HoneyLens, a UI shader on the cinematic's own canvas, under the bars and
    ///    the stamp). Kept short (Bryan, after trying it: "dura demasiado, quítale un segundito").
    /// 2. An amber pulse: a global Volume built at runtime (warm colour filter, vignette, chromatic aberration, lens bulge) that
    ///    peaks under the honey and eases out as it runs off. Softer with "Reducir destellos". No camera shake (the cinematic's rule).
    /// Only while this screen is playing the cinematic; a skip or the end takes all of it off at once.
    /// (The cartoon eyes over the coat were taken out on 2026-12-18: Bryan saw them float over the face.)
    /// </summary>
    public sealed partial class PrankCinematic
    {
        private const string LensShaderPath = "Shaders/HoneyLens";

        private static readonly int LensColorId = Shader.PropertyToID("_Color");
        private static readonly int LensOpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int LensCoverId = Shader.PropertyToID("_Cover");
        private static readonly int LensSlideId = Shader.PropertyToID("_Slide");
        private static readonly int LensImpactId = Shader.PropertyToID("_Impact");
        private static readonly int LensAspectId = Shader.PropertyToID("_Aspect");
        private static readonly int LensSeedId = Shader.PropertyToID("_Seed");

        [Header("Honey on the lens (the screen goes orange)")]
        [Tooltip("At the splat, honey covers the whole screen and then runs down off it.")]
        [SerializeField] private bool _honeyLens = true;
        [Tooltip("Colour of the honey on the lens.")]
        [SerializeField] private Color _lensColor = new(1f, 0.56f, 0.08f, 1f);
        [Tooltip("How opaque it is (1 = nothing of the shot shows through).")]
        [SerializeField, Range(0f, 1f)] private float _lensOpacity = 0.97f;
        [Tooltip("Seconds after the splat the honey takes to cover the whole screen.")]
        [SerializeField, Min(0.01f)] private float _lensCover = 0.08f;
        [Tooltip("Seconds the screen stays all orange.")]
        [SerializeField, Min(0f)] private float _lensHold = 0.12f;
        [Tooltip("Seconds it takes to run down off the screen (it speeds up as it goes, like something heavy).")]
        [SerializeField, Min(0.05f)] private float _lensSlide = 0.3f;
        [Tooltip("Where on the screen it lands first (0..1, from the bottom left).")]
        [SerializeField] private Vector2 _lensImpact = new(0.5f, 0.56f);

        [Header("Amber pulse (post-processing)")]
        [Tooltip("At the splat the screen warms to amber, bulges and splits its colours a little, then eases back as the honey runs off.")]
        [SerializeField] private bool _amberPulse = true;
        [Tooltip("Seconds to reach the full pulse at the splat.")]
        [SerializeField, Min(0.01f)] private float _amberRise = 0.06f;
        [Tooltip("Seconds it takes to ease down to the rest level once the honey starts running off the screen.")]
        [SerializeField, Min(0.01f)] private float _amberFall = 0.4f;
        [Tooltip("How much of it stays for the rest of the close-up (0..1).")]
        [SerializeField, Range(0f, 1f)] private float _amberRest = 0.25f;
        [Tooltip("Seconds after the splat it starts to go away completely, and how long that takes.")]
        [SerializeField] private Vector2 _amberEnd = new(0.7f, 0.35f);
        [Tooltip("Warm colour filter at the full pulse.")]
        [SerializeField] private Color _amberTint = new(1f, 0.8f, 0.52f, 1f);
        [Tooltip("Vignette strength at the full pulse (amber-brown).")]
        [SerializeField, Range(0f, 1f)] private float _amberVignette = 0.4f;
        [Tooltip("Chromatic aberration at the full pulse.")]
        [SerializeField, Range(0f, 1f)] private float _amberAberration = 0.6f;
        [Tooltip("Lens bulge at the full pulse (as if seen through a drop of honey).")]
        [SerializeField, Range(-1f, 1f)] private float _amberBulge = 0.22f;
        [Tooltip("Strength of the aberration and the bulge with 'Reducir destellos'.")]
        [SerializeField, Range(0f, 1f)] private float _reducedAmberScale = 0.35f;

        private RawImage _lensImage;
        private Material _lensMaterial;
        private bool _lensShaderTried;

        private Volume _amberVolume;
        private VolumeProfile _amberProfile;
        private ChromaticAberration _amberSplit;
        private LensDistortion _amberLens;

        // Called from BuildOverlay before the bars, the stamp and the fade, so all of those stay on top of the honey.
        private void BuildHoneyLens(RectTransform root)
        {
            var go = new GameObject("MielEnLaPantalla", typeof(RectTransform), typeof(RawImage));
            var rect = (RectTransform)go.transform;
            rect.SetParent(root, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            _lensImage = go.GetComponent<RawImage>();
            _lensImage.raycastTarget = false;
            _lensImage.enabled = false;
        }

        // Once per show, at its start: nothing of the last one left on screen.
        private void ResetHoneyMask()
        {
            if (_lensImage != null)
                _lensImage.enabled = false;
            if (_lensMaterial != null)
                _lensMaterial.SetFloat(LensSeedId, Random.value * 17f);
            if (_amberVolume != null)
                _amberVolume.weight = 0f;
        }

        // Every frame of the show, after the coat.
        private void UpdateHoneyMask(float sinceHit)
        {
            var onScreen = IsPlaying && _playing == TrapKind.Honey && sinceHit > 0f;
            UpdateHoneyLens(onScreen, sinceHit);
            UpdateAmberPulse(onScreen, sinceHit);
        }

        // The end of the show, a skip or the end of the cinematic: off at once.
        private void EndHoneyMask()
        {
            if (_lensImage != null)
                _lensImage.enabled = false;
            if (_amberVolume != null)
                _amberVolume.weight = 0f;
        }

        private void UpdateHoneyLens(bool onScreen, float sinceHit)
        {
            if (_lensImage == null)
                return;

            var slide = Mathf.Clamp01((sinceHit - _lensCover - _lensHold) / _lensSlide);
            if (!_honeyLens || !onScreen || slide >= 1f || !EnsureLensMaterial())
            {
                _lensImage.enabled = false;
                return;
            }

            // Covers fast with a little overshoot, then runs down speeding up (like something heavy), never in jumps.
            var cover = Mathf.Clamp01(sinceHit / _lensCover);
            cover = 1f + 1.6f * Mathf.Pow(cover - 1f, 3f) + 0.6f * Mathf.Pow(cover - 1f, 2f);
            _lensMaterial.SetFloat(LensCoverId, cover);
            _lensMaterial.SetFloat(LensSlideId, slide * slide);
            _lensMaterial.SetColor(LensColorId, _lensColor);
            _lensMaterial.SetFloat(LensOpacityId, _lensOpacity);
            _lensMaterial.SetVector(LensImpactId, _lensImpact);
            _lensMaterial.SetFloat(LensAspectId, Screen.height > 0 ? (float)Screen.width / Screen.height : 1.7778f);
            _lensImage.enabled = true;
        }

        private bool EnsureLensMaterial()
        {
            if (_lensMaterial != null)
                return true;
            if (_lensShaderTried)
                return false;

            _lensShaderTried = true;
            var shader = Resources.Load<Shader>(LensShaderPath);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning($"[Cinemática] {LensShaderPath} is missing or not supported: no honey on the lens.", this);
                return false;
            }

            _lensMaterial = new Material(shader) { name = "HoneyLens" };
            _lensMaterial.SetFloat(LensSeedId, Random.value * 17f);
            _lensImage.material = _lensMaterial;
            return true;
        }

        private void UpdateAmberPulse(bool onScreen, float sinceHit)
        {
            if (!_amberPulse || !onScreen)
            {
                if (_amberVolume != null)
                    _amberVolume.weight = 0f;
                return;
            }

            if (!EnsureAmberVolume())
                return;

            // Full under the honey on the lens, easing down to the rest level as it runs off, then gone before the pull back.
            var holdEnd = _honeyLens ? _lensCover + _lensHold : _amberRise;
            float weight;
            if (sinceHit < _amberRise)
                weight = sinceHit / _amberRise;
            else if (sinceHit < holdEnd)
                weight = 1f;
            else
                weight = Mathf.Lerp(1f, _amberRest, PrankCinematicPlan.Progress(sinceHit, holdEnd, _amberFall));
            weight *= 1f - PrankCinematicPlan.Progress(sinceHit, _amberEnd.x, _amberEnd.y);

            var scale = FlashSettings.ReduceFlashes ? _reducedAmberScale : 1f;
            _amberSplit.intensity.value = _amberAberration * scale;
            _amberLens.intensity.value = _amberBulge * scale;
            _amberVolume.weight = Mathf.Clamp01(weight);
        }

        // Built the first time it is needed (after the world's own volumes were gathered by the lobby), kept for later shows.
        private bool EnsureAmberVolume()
        {
            if (_amberVolume != null)
                return true;

            var go = new GameObject("PulsoAmbar");
            go.transform.SetParent(transform, false);
            go.layer = 0; // Default: in every camera's volume mask.
            _amberVolume = go.AddComponent<Volume>();
            _amberVolume.isGlobal = true;
            _amberVolume.priority = 100f;
            _amberVolume.weight = 0f;

            _amberProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _amberProfile.name = "HoneyAmber";
            var colour = _amberProfile.Add<ColorAdjustments>(true);
            colour.colorFilter.Override(_amberTint);
            colour.saturation.Override(18f);
            var vignette = _amberProfile.Add<Vignette>(true);
            vignette.color.Override(new Color(0.45f, 0.2f, 0.02f, 1f));
            vignette.intensity.Override(_amberVignette);
            vignette.smoothness.Override(0.55f);
            _amberSplit = _amberProfile.Add<ChromaticAberration>(true);
            _amberSplit.intensity.Override(_amberAberration);
            _amberLens = _amberProfile.Add<LensDistortion>(true);
            _amberLens.intensity.Override(_amberBulge);
            _amberLens.scale.Override(0.98f);
            _amberVolume.sharedProfile = _amberProfile;
            return true;
        }

        private void DestroyHoneyMask()
        {
            if (_lensMaterial != null)
                Destroy(_lensMaterial);
            _lensMaterial = null;
            if (_amberProfile != null)
                Destroy(_amberProfile);
            _amberProfile = null;
        }
    }
}
