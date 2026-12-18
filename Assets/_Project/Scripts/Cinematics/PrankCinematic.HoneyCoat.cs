using System.Collections.Generic;
using BetterTogether.Bot;
using UnityEngine;
using UnityEngine.Rendering;

namespace BetterTogether.Cinematics
{
    /// <summary>
    /// 2026-12-18 (Bryan: "en vez de verse la cara, se vea todo naranja"): opaque and over his whole head from the front, a
    /// mask of honey; the eyes blinking through it, the honey on the lens and the amber pulse are in PrankCinematic.HoneyMask.
    /// His whole face coated in honey (Bryan, 2026-12-17: "quiero que la cara esté llena de miel ... cubierta por una capa delante
    /// de miel, así como medio naranja ... semi-transparentosa, casi no tanta transparencia"). From the splat to the end of the
    /// cinematic, his own meshes are drawn once more with GnoMore/HoneyCoat (Resources/Shaders/HoneyCoat), kept to a ball around
    /// his face that grows from the splat and runs down in drips. His materials are never touched; it is gone once the cinematic
    /// ends and the match goes on. Presentation only, every peer the same way.
    /// </summary>
    public sealed partial class PrankCinematic
    {
        private const string CoatShaderPath = "Shaders/HoneyCoat";

        private static readonly int CoatColorId = Shader.PropertyToID("_Color");
        private static readonly int CoatOpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int CoatCenterId = Shader.PropertyToID("_Center");
        private static readonly int CoatFacingId = Shader.PropertyToID("_Facing");
        private static readonly int CoatRadiusId = Shader.PropertyToID("_Radius");
        private static readonly int CoatCoverageId = Shader.PropertyToID("_Coverage");
        private static readonly int CoatFrontBiasId = Shader.PropertyToID("_FrontBias");
        private static readonly int CoatDripId = Shader.PropertyToID("_Drip");
        private static readonly int CoatGlossId = Shader.PropertyToID("_Gloss");
        private static readonly int CoatInflateId = Shader.PropertyToID("_Inflate");

        [Header("Honey coat on his face")]
        [Tooltip("Coat his whole face in honey from the splat to the end of the cinematic.")]
        [SerializeField] private bool _honeyCoat = true;
        [Tooltip("Colour of the coat (amber, a bit orange).")]
        [SerializeField] private Color _coatColor = new(1f, 0.52f, 0.06f, 1f);
        [Tooltip("How opaque the coat is (1 = you no longer see his face under it).")]
        [SerializeField, Range(0f, 1f)] private float _coatOpacity = 1f;
        [Tooltip("Radius (m) of the coat around his face.")]
        [SerializeField, Min(0.02f)] private float _coatRadius = 0.26f;
        [Tooltip("How far (m) the centre of the coat sits behind the front of his face (more = more of his head is covered).")]
        [SerializeField, Min(0f)] private float _coatDepth = 0.04f;
        [Tooltip("Seconds the coat takes to spread over his face after the splat.")]
        [SerializeField, Min(0.01f)] private float _coatSpreadSeconds = 0.3f;
        [Tooltip("How much less of it is on the back of his head (0 = all round the same).")]
        [SerializeField, Range(0f, 1f)] private float _coatFrontBias = 0.35f;
        [Tooltip("How far it runs down in drips (0 = none).")]
        [SerializeField, Range(0f, 1.5f)] private float _coatDrip = 0.6f;
        [Tooltip("How glossy it is.")]
        [SerializeField, Range(0f, 1f)] private float _coatGloss = 0.8f;
        [Tooltip("Thickness (m): how far it stands off his skin.")]
        [SerializeField, Range(0f, 0.03f)] private float _coatThickness = 0.012f;
        [Tooltip("Seconds it takes to fade once the cinematic is over.")]
        [SerializeField, Min(0.01f)] private float _coatFadeSeconds = 0.4f;

        private readonly List<Renderer> _coatRenderers = new();
        private readonly List<Mesh> _coatBaked = new();
        private Material _coatMaterial;
        private RenderParams _coatParams;
        private bool _coatShaderTried;
        private float _coatEndFade;

        // Once per show, after TakeBody: his visible meshes (the model when it is known, never the show's own honey and bees).
        private void BeginHoneyCoat(CampistaBot camper)
        {
            _coatRenderers.Clear();
            _coatEndFade = 1f;
            if (!_honeyCoat || !EnsureCoatMaterial())
                return;

            var root = _bodyAnimator != null ? _bodyAnimator.transform : camper.transform;
            root.GetComponentsInChildren(false, _coatRenderers);
            for (var i = _coatRenderers.Count - 1; i >= 0; i--)
            {
                var coated = _coatRenderers[i];
                var keep = coated is SkinnedMeshRenderer || (coated is MeshRenderer && coated.TryGetComponent<MeshFilter>(out _));
                if (!keep || (_showRoot != null && coated.transform.IsChildOf(_showRoot)))
                    _coatRenderers.RemoveAt(i);
            }
        }

        private bool EnsureCoatMaterial()
        {
            if (_coatMaterial != null)
                return true;
            if (_coatShaderTried)
                return false;

            _coatShaderTried = true;
            var shader = Resources.Load<Shader>(CoatShaderPath);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning($"[Cinemática] {CoatShaderPath} is missing or not supported: no honey coat on his face.", this);
                return false;
            }

            _coatMaterial = new Material(shader) { name = "HoneyCoat" };
            _coatParams = new RenderParams(_coatMaterial) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            return true;
        }

        // Every frame of the show, after his animation: the coat grows from the splat and fades when the cinematic is over.
        private void UpdateHoneyCoat(float sinceHit, CampistaBot camper)
        {
            if (_coatMaterial == null || _coatRenderers.Count == 0 || sinceHit <= 0f)
                return;

            if (!IsPlaying)
                _coatEndFade -= Time.deltaTime / _coatFadeSeconds;
            if (_coatEndFade <= 0f)
                return;

            var spread = Mathf.Clamp01(sinceHit / _coatSpreadSeconds);
            spread = 1f - (1f - spread) * (1f - spread);
            var face = _anchor.TransformPoint(_faceAnchor);
            var facing = (_bodyAnimator != null ? _bodyAnimator.transform : camper.transform).forward;
            facing.y = 0f;
            facing = facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.forward;

            _coatMaterial.SetColor(CoatColorId, _coatColor);
            _coatMaterial.SetFloat(CoatOpacityId, _coatOpacity * Mathf.Clamp01(_coatEndFade));
            _coatMaterial.SetVector(CoatCenterId, face - facing * _coatDepth);
            _coatMaterial.SetVector(CoatFacingId, facing);
            _coatMaterial.SetFloat(CoatRadiusId, _coatRadius);
            _coatMaterial.SetFloat(CoatCoverageId, spread);
            _coatMaterial.SetFloat(CoatFrontBiasId, _coatFrontBias);
            _coatMaterial.SetFloat(CoatDripId, _coatDrip);
            _coatMaterial.SetFloat(CoatGlossId, _coatGloss);
            _coatMaterial.SetFloat(CoatInflateId, _coatThickness);

            var baked = 0;
            for (var i = 0; i < _coatRenderers.Count; i++)
            {
                var coated = _coatRenderers[i];
                if (coated == null || !coated.enabled || !coated.gameObject.activeInHierarchy)
                    continue;

                Mesh mesh;
                Matrix4x4 matrix;
                var t = coated.transform;
                if (coated is SkinnedMeshRenderer skinned)
                {
                    if (skinned.sharedMesh == null)
                        continue;
                    if (baked == _coatBaked.Count)
                        _coatBaked.Add(new Mesh { name = "HoneyCoatBaked" });
                    mesh = _coatBaked[baked++];
                    skinned.BakeMesh(mesh, true);
                    matrix = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
                }
                else
                {
                    mesh = coated.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                    if (mesh == null)
                        continue;
                    matrix = t.localToWorldMatrix;
                }

                _coatParams.layer = coated.gameObject.layer;
                for (var sub = 0; sub < mesh.subMeshCount; sub++)
                    Graphics.RenderMesh(_coatParams, mesh, sub, matrix);
            }
        }

        private void DestroyHoneyCoat()
        {
            if (_coatMaterial != null)
                Destroy(_coatMaterial);
            _coatMaterial = null;
            for (var i = 0; i < _coatBaked.Count; i++)
            {
                if (_coatBaked[i] != null)
                    Destroy(_coatBaked[i]);
            }

            _coatBaked.Clear();
            _coatRenderers.Clear();
        }
    }
}
