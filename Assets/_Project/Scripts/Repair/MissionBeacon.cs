using System.Collections.Generic;
using BetterTogether.Bot.Logic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BetterTogether.Repair
{
    /// <summary>
    /// The current mission's place, shown in the world for the local player (Bryan, 2026-12-17: "mejorar cómo guiamos con shader, con
    /// iluminación, con balizas"): a beam of light standing on the target, a ring on the ground that keeps opening out, a small warm
    /// point light and, when the target is an item, a glowing rim on the item itself (its own meshes drawn once more with
    /// GnoMore/MissionRim, so its materials are never touched). Fed every frame by <see cref="RepairHUD"/> with the same objective as
    /// the sign and the arrow.
    /// Presentation only, nothing networked. Everything fades with <see cref="LightEase"/> (no light jumps): a new target far from the
    /// old one is faded in from nothing where it is. Near the player the beam dims (the ring and the rim are enough there).
    /// Built once at run time; nothing allocates per frame (the item's meshes are gathered once per new item into a reused list).
    /// </summary>
    public sealed class MissionBeacon : MonoBehaviour
    {
        private const string BeaconShaderPath = "Shaders/MissionBeacon";
        private const string RimShaderPath = "Shaders/MissionRim";
        private const float ColumnWidth = 1.1f;
        private const float ColumnHeight = 7f;
        private const float RingRadius = 1.1f;
        private const float LightHeight = 1.2f;
        private const float LightRange = 4f;
        private const float LightIntensity = 1.2f;
        private const float FadeSeconds = 0.45f;
        private const float FollowSharpness = 12f;  // How fast it follows a moving target (an item someone carries).
        private const float JumpDistance = 3f;      // Past this the target is a new place: fade in there instead of sliding over.
        private const float NearDistance = 3.5f;    // Within this of the player the beam dims to NearColumn.
        private const float NearColumn = 0.2f;
        private const int MaxRimMeshes = 8;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int ModeId = Shader.PropertyToID("_Mode");

        private Transform _column;
        private Transform _ring;
        private Light _light;
        private Material _columnMaterial;
        private Material _ringMaterial;
        private Material _rimMaterial;
        private RenderParams _rimParams;
        private readonly List<MeshFilter> _rimMeshes = new();
        private Transform _focus;
        private Vector3 _position;
        private bool _placed;
        private float _alpha;
        private float _columnAlpha;
        private float _lastColumnAlpha = -1f;
        private float _lastRingAlpha = -1f;

        /// <summary>A beacon in the given colour (HDR is fine: the shaders are additive). Null when its shaders are missing.</summary>
        public static MissionBeacon Create(Color color)
        {
            var beaconShader = Resources.Load<Shader>(BeaconShaderPath);
            if (beaconShader == null)
            {
                Debug.LogWarning("[MissionBeacon] Resources/" + BeaconShaderPath + " is missing: no beacon in the world.");
                return null;
            }

            var go = new GameObject("MissionBeacon");
            var beacon = go.AddComponent<MissionBeacon>();
            beacon.Build(beaconShader, Resources.Load<Shader>(RimShaderPath), color);
            return beacon;
        }

        private void Build(Shader beaconShader, Shader rimShader, Color color)
        {
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

            _columnMaterial = new Material(beaconShader) { name = "MissionBeam" };
            _columnMaterial.SetColor(ColorId, color);
            _columnMaterial.SetFloat(ModeId, 0f);
            _column = Part("Beam", quad, _columnMaterial);
            _column.localScale = new Vector3(ColumnWidth, ColumnHeight, 1f);

            _ringMaterial = new Material(beaconShader) { name = "MissionRing" };
            _ringMaterial.SetColor(ColorId, color);
            _ringMaterial.SetFloat(ModeId, 1f);
            _ring = Part("Ring", quad, _ringMaterial);
            _ring.localPosition = new Vector3(0f, 0.04f, 0f);
            _ring.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _ring.localScale = new Vector3(RingRadius * 2f, RingRadius * 2f, 1f);

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, LightHeight, 0f);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = color;
            _light.range = LightRange;
            _light.intensity = 0f;
            _light.shadows = LightShadows.None;
            _light.enabled = false;

            if (rimShader != null)
            {
                _rimMaterial = new Material(rimShader) { name = "MissionRim" };
                _rimMaterial.SetColor(ColorId, color);
                _rimParams = new RenderParams(_rimMaterial)
                {
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                };
            }

            SetVisible(false);
        }

        private Transform Part(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.transform;
        }

        /// <summary>
        /// Every frame, from the HUD: where the mission is (<paramref name="on"/> false: nowhere), the item there if any, and where the
        /// local player stands (the beam dims near them).
        /// </summary>
        public void Tick(bool on, Vector3 target, Transform focus, Vector3 viewer, float dt)
        {
            if (on && (!_placed || (target - _position).sqrMagnitude > JumpDistance * JumpDistance))
            {
                // A new place: start from nothing there, never slide across the camp.
                _position = target;
                _placed = true;
                _alpha = 0f;
                _columnAlpha = 0f;
            }
            else if (on)
            {
                _position = Vector3.Lerp(_position, target, 1f - Mathf.Exp(-FollowSharpness * dt));
            }

            if (!ReferenceEquals(focus, _focus))
                SetFocus(on ? focus : null);

            var near = on && (Flat(viewer - _position)).sqrMagnitude < NearDistance * NearDistance;
            _alpha = LightEase.Toward(_alpha, on ? 1f : 0f, dt, FadeSeconds);
            _columnAlpha = LightEase.Toward(_columnAlpha, on ? (near ? NearColumn : 1f) : 0f, dt, FadeSeconds);

            var visible = _alpha > 0f || _columnAlpha > 0f;
            SetVisible(visible);
            if (!visible)
                return;

            transform.position = _position;
            SetAlpha(_columnMaterial, _columnAlpha, ref _lastColumnAlpha);
            SetAlpha(_ringMaterial, _alpha, ref _lastRingAlpha);
            _light.intensity = LightIntensity * _alpha;

            DrawRim();
        }

        private void DrawRim()
        {
            if (_rimMaterial == null || _focus == null || _rimMeshes.Count == 0)
                return;

            _rimMaterial.SetFloat(AlphaId, _alpha);
            _rimParams.layer = _focus.gameObject.layer;
            for (var i = 0; i < _rimMeshes.Count; i++)
            {
                var filter = _rimMeshes[i];
                if (filter == null || !filter.gameObject.activeInHierarchy)
                    continue;
                var mesh = filter.sharedMesh;
                if (mesh == null)
                    continue;
                var matrix = filter.transform.localToWorldMatrix;
                for (var sub = 0; sub < mesh.subMeshCount; sub++)
                    Graphics.RenderMesh(_rimParams, mesh, sub, matrix);
            }
        }

        // The item's visible meshes (enabled mesh renderers only), once per new item.
        private void SetFocus(Transform focus)
        {
            _focus = focus;
            _rimMeshes.Clear();
            if (focus == null)
                return;

            focus.GetComponentsInChildren(false, _rimMeshes);
            for (var i = _rimMeshes.Count - 1; i >= 0; i--)
            {
                if (!_rimMeshes[i].TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled)
                    _rimMeshes.RemoveAt(i);
            }

            if (_rimMeshes.Count > MaxRimMeshes)
                _rimMeshes.RemoveRange(MaxRimMeshes, _rimMeshes.Count - MaxRimMeshes);
        }

        private static void SetAlpha(Material material, float alpha, ref float last)
        {
            if (Mathf.Abs(alpha - last) < 0.002f)
                return;
            last = alpha;
            material.SetFloat(AlphaId, alpha);
        }

        private void SetVisible(bool visible)
        {
            if (_column.gameObject.activeSelf == visible)
                return;
            _column.gameObject.SetActive(visible);
            _ring.gameObject.SetActive(visible);
            _light.enabled = visible;
        }

        /// <summary>Gone at once (the match ended, the HUD hid): the next target fades in from nothing.</summary>
        public void Clear()
        {
            _placed = false;
            _alpha = 0f;
            _columnAlpha = 0f;
            SetFocus(null);
            SetVisible(false);
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        private void OnDestroy()
        {
            Destroy(_columnMaterial);
            Destroy(_ringMaterial);
            if (_rimMaterial != null)
                Destroy(_rimMaterial);
        }
    }
}
