using System.Collections.Generic;
using BetterTogether.Bot;
using UnityEngine;
using UnityEngine.Rendering;

namespace BetterTogether.Cinematics
{
    /// <summary>
    /// His face coated in honey. From the splat to the end of the cinematic his own meshes are drawn once more with
    /// GnoMore/HoneyCoat (Resources/Shaders/HoneyCoat), kept to his face: from the brow to the beard, the cap, the ears and the
    /// back of his head left clean, the glasses left on top. The look is Bryan's reference (2026-12-18): almost opaque, wet amber
    /// honey with a crisp wavy edge, a darker bead along it, sharp glints and drips off the beard. The face frame is measured once
    /// per show on his glasses ("lentes"), in his head bone's space, so it follows his head when he runs. His materials are never
    /// touched; it fades once the cinematic ends and the match goes on. Presentation only, every peer the same way.
    /// (Rivers of honey down the beard and chest, the lumps and the two strands off his brow come in the next steps:
    /// Docs/cinematica-miel.md.)
    /// </summary>
    public sealed partial class PrankCinematic
    {
        private const string CoatShaderPath = "Shaders/HoneyCoat";
        private const string GlassesName = "lentes";
        private const string GlassesSwirlName = "RemolinoGafas";

        private static readonly int CoatColorThinId = Shader.PropertyToID("_ColorThin");
        private static readonly int CoatColorThickId = Shader.PropertyToID("_ColorThick");
        private static readonly int CoatOpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int CoatFadeId = Shader.PropertyToID("_Fade");
        private static readonly int CoatOriginId = Shader.PropertyToID("_MaskOrigin");
        private static readonly int CoatRightId = Shader.PropertyToID("_MaskRight");
        private static readonly int CoatUpId = Shader.PropertyToID("_MaskUp");
        private static readonly int CoatForwardId = Shader.PropertyToID("_MaskForward");
        private static readonly int CoatSizeId = Shader.PropertyToID("_MaskSize");
        private static readonly int CoatCoverageId = Shader.PropertyToID("_Coverage");
        private static readonly int CoatDripId = Shader.PropertyToID("_Drip");
        private static readonly int CoatEdgeNoiseId = Shader.PropertyToID("_EdgeNoise");
        private static readonly int CoatGlossId = Shader.PropertyToID("_Gloss");
        private static readonly int CoatInflateId = Shader.PropertyToID("_Inflate");

        [Header("Honey coat on his face")]
        [Tooltip("Coat his face in honey from the splat to the end of the cinematic.")]
        [SerializeField] private bool _honeyCoat = true;
        [Tooltip("Colour where the honey is thin (light, yellow) and where it is thick (dark amber).")]
        [SerializeField] private Color _coatColorThin = new(1f, 0.72f, 0.15f, 1f);
        [SerializeField] private Color _coatColorThick = new(0.85f, 0.38f, 0.03f, 1f);
        [Tooltip("How opaque it is (about 0.9: his skin no longer shows, the shape of his face does).")]
        [SerializeField, Range(0f, 1f)] private float _coatOpacity = 0.9f;
        [Tooltip("How far past his glasses it reaches to each side (1 = the width of the glasses).")]
        [SerializeField, Range(0.5f, 2f)] private float _coatWidth = 1.2f;
        [Tooltip("How far above the top of his glasses it reaches (m): up to the brow, the cap stays clean.")]
        [SerializeField] private float _coatBrow = 0.03f;
        [Tooltip("How far below his eyes it reaches (m): over the beard to the chin (more in the drips).")]
        [SerializeField, Min(0.02f)] private float _coatChin = 0.17f;
        [Tooltip("How far behind his glasses it reaches (m): his cheeks yes, his ears and the back of his head no.")]
        [SerializeField, Min(0f)] private float _coatBack = 0.06f;
        [Tooltip("Seconds the coat takes to spread over his face after the splat (done before the honey on the lens runs off).")]
        [SerializeField, Min(0.01f)] private float _coatSpreadSeconds = 0.3f;
        [Tooltip("How far the bottom edge runs down in drips (0 = none).")]
        [SerializeField, Range(0f, 1.5f)] private float _coatDrip = 0.7f;
        [Tooltip("How wavy its edge is.")]
        [SerializeField, Range(0f, 0.4f)] private float _coatEdgeNoise = 0.14f;
        [Tooltip("How glossy it is.")]
        [SerializeField, Range(0f, 1f)] private float _coatGloss = 0.85f;
        [Tooltip("Thickness (m): how far it stands off his skin (more where it pools and along its edge).")]
        [SerializeField, Range(0f, 0.03f)] private float _coatThickness = 0.012f;
        [Tooltip("Seconds it takes to fade once the cinematic is over.")]
        [SerializeField, Min(0.01f)] private float _coatFadeSeconds = 0.4f;
        [Tooltip("Test only: paint his whole head and chest, ignoring the cut to his face, to check that the coat is drawn at all.")]
        [SerializeField] private bool _coatDebugNoCut;

        private readonly List<Renderer> _coatRenderers = new();
        private readonly List<Mesh> _coatBaked = new();
        private Material _coatMaterial;
        private RenderParams _coatParams;
        private bool _coatShaderTried;
        private float _coatEndFade;

        // The face frame, measured once per show on his glasses, in his head bone's space (so it follows his head).
        private Vector3 _coatLocalOrigin, _coatLocalRight, _coatLocalUp, _coatLocalForward;
        private float _coatHalfWidth = 0.075f, _coatGlassesTop = 0.025f;
        private Mesh _coatMeasure;

        // Once per show, after TakeBody: his visible meshes (the model when it is known, never the show's own honey and bees, never
        // his glasses, which stay on top of the honey), and the face frame.
        private void BeginHoneyCoat(CampistaBot camper)
        {
            _coatRenderers.Clear();
            _coatEndFade = 1f;
            if (!_honeyCoat || !EnsureCoatMaterial())
                return;

            var root = _bodyAnimator != null ? _bodyAnimator.transform : camper.transform;
            root.GetComponentsInChildren(false, _coatRenderers);
            SkinnedMeshRenderer glasses = null;
            for (var i = _coatRenderers.Count - 1; i >= 0; i--)
            {
                var coated = _coatRenderers[i];
                var keep = coated is SkinnedMeshRenderer || (coated is MeshRenderer && coated.TryGetComponent<MeshFilter>(out _));
                var rendererName = coated.name;
                if (rendererName == GlassesName && coated is SkinnedMeshRenderer lenses)
                {
                    glasses = lenses;
                    keep = false;
                }
                else if (rendererName.Contains(GlassesSwirlName))
                {
                    keep = false;
                }

                if (!keep || (_showRoot != null && coated.transform.IsChildOf(_showRoot)))
                    _coatRenderers.RemoveAt(i);
            }

            MeasureFace(camper, glasses);
            var glassesFound = glasses != null ? "encontradas" : "NO encontradas";
            var offset = Vector3.Distance(_anchor.TransformPoint(_coatLocalOrigin), _anchor.TransformPoint(_faceAnchor));
            Debug.Log($"[Cinemática] Miel en la cara: {_coatRenderers.Count} malla(s), gafas {glassesFound}, ancho {_coatHalfWidth * 200f:0} cm, " +
                      $"de los ojos a la ceja {(_coatGlassesTop + _coatBrow) * 100f:0} cm, centro a {offset * 100f:0} cm del punto de la cara.", this);
        }

        // Between his eyes, how wide his glasses are and how high they reach, from the glasses' own vertices in this pose. Without
        // glasses (another model): a guess from the point the camera aims at.
        private void MeasureFace(CampistaBot camper, SkinnedMeshRenderer glasses)
        {
            // His networked root's facing (as PrankCinematic.Facing): the model under it may be imported with a rotation.
            var forward = camper.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            var origin = _anchor.TransformPoint(_faceAnchor) + forward * 0.09f;
            _coatHalfWidth = 0.075f;
            _coatGlassesTop = 0.025f;

            if (glasses != null && glasses.sharedMesh != null)
            {
                if (_coatMeasure == null)
                    _coatMeasure = new Mesh { name = "HoneyCoatMeasure" };
                // Without useScale and with an unscaled matrix: his bones already carry the model's scale (x1.66), so useScale
                // would shrink him and the face frame would land at his waist.
                glasses.BakeMesh(_coatMeasure);
                var t = glasses.transform;
                var matrix = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
                var vertices = _coatMeasure.vertices;
                if (vertices.Length > 0)
                {
                    var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                    var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                    for (var i = 0; i < vertices.Length; i++)
                    {
                        var p = matrix.MultiplyPoint3x4(vertices[i]);
                        var local = new Vector3(Vector3.Dot(p, right), p.y, Vector3.Dot(p, forward));
                        min = Vector3.Min(min, local);
                        max = Vector3.Max(max, local);
                    }

                    var centre = (min + max) * 0.5f;
                    var measured = right * centre.x + Vector3.up * centre.y + forward * centre.z;
                    var halfWidth = (max.x - min.x) * 0.5f;
                    var top = (max.y - min.y) * 0.5f;
                    // Only if it looks like a pair of glasses on his face; otherwise keep the guess.
                    if (Vector3.Distance(measured, origin) < 0.25f && halfWidth > 0.02f && halfWidth < 0.15f && top < 0.1f)
                    {
                        origin = measured;
                        _coatHalfWidth = halfWidth;
                        _coatGlassesTop = Mathf.Max(0.005f, top);
                    }
                    else
                    {
                        Debug.LogWarning("[Cinemática] The glasses did not measure like glasses on his face: the honey coat uses a guess.", this);
                    }
                }
            }

            _coatLocalOrigin = _anchor.InverseTransformPoint(origin);
            _coatLocalRight = _anchor.InverseTransformDirection(right);
            _coatLocalUp = _anchor.InverseTransformDirection(Vector3.up);
            _coatLocalForward = _anchor.InverseTransformDirection(forward);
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

            _coatMaterial.SetColor(CoatColorThinId, _coatColorThin);
            _coatMaterial.SetColor(CoatColorThickId, _coatColorThick);
            _coatMaterial.SetFloat(CoatOpacityId, _coatOpacity);
            _coatMaterial.SetFloat(CoatFadeId, Mathf.Clamp01(_coatEndFade));
            _coatMaterial.SetVector(CoatOriginId, _anchor.TransformPoint(_coatLocalOrigin));
            _coatMaterial.SetVector(CoatRightId, _anchor.TransformDirection(_coatLocalRight));
            _coatMaterial.SetVector(CoatUpId, _anchor.TransformDirection(_coatLocalUp));
            _coatMaterial.SetVector(CoatForwardId, _anchor.TransformDirection(_coatLocalForward));
            _coatMaterial.SetVector(CoatSizeId, _coatDebugNoCut
                ? new Vector4(0.6f, 0.6f, 0.9f, 0.6f)
                : new Vector4(_coatHalfWidth * _coatWidth, _coatGlassesTop + _coatBrow, _coatChin, _coatBack));
            _coatMaterial.SetFloat(CoatCoverageId, spread);
            _coatMaterial.SetFloat(CoatDripId, _coatDrip);
            _coatMaterial.SetFloat(CoatEdgeNoiseId, _coatEdgeNoise);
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
                    skinned.BakeMesh(mesh); // Unscaled, like the face frame: his bones already carry the model's scale.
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
            if (_coatMeasure != null)
                Destroy(_coatMeasure);
            _coatMeasure = null;
        }
    }
}
