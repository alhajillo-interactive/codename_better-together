using BetterTogether.Bot.Logic;
using BetterTogether.Fireplace;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Player;
using BetterTogether.Repair;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// What the players see of the camper's rage and senses (Docs/plan-bots-ia.md), the same on every peer:
    /// - the yellow flashlight: a torch in his left hand (a simple test model) aimed where he looks, warmer (orange) as he gets angrier.
    ///   Its look is cartoon: a bright core cone inside a wide soft halo, both cut where they hit something, a pool of light with a
    ///   bright rim on that surface, and a glow on the lens. They are meshes and sprites because the V2 shaders ignore extra lights,
    ///   so the spot light alone does not show on the ground or the gnomes. At high rage the beam breathes;
    /// - the rage bar over his head, with ticks at the stage edges, that jumps on a tantrum;
    /// - a crossed camera over his head once the only photo of the match is spent;
    /// - a prank medallion (<see cref="PrankMedallion"/>: the camper's face, angrier the more rage the prank is worth) over each
    ///   prank the local gnome can do right now: the horn, the campfire, stealing the honey, the honey on the engine, the cone.
    /// Presentation only (LateUpdate): reads the replicated values of <see cref="CampistaBot"/>, <see cref="CarRepair"/> and
    /// <see cref="FireplaceManager"/>. Added at runtime by CampistaBot, so it needs no prefab or scene change; its sprites are drawn in
    /// code. Late joiner and master change: nothing to replay, every frame shows the current state. No allocation per frame.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(0)] // After CampistaV2Animator (-10): the torch follows the hand of this frame's pose, seated too.
    public sealed class CampistaRageView : MonoBehaviour
    {
        [Header("Flashlight")]
        [Tooltip("The flashlight warms toward the furious colour and pulses with his rage. Off (Bryan, 2026-12-17: \"no vamos a usar " +
                 "cambios de luz\"): it keeps the calm colour and a steady intensity.")]
        [SerializeField] private bool _rageTintsTorch;
        [Tooltip("The flashlight goes in his pocket (off) while he carries something. Off: it stays lit all the time.")]
        [SerializeField] private bool _pocketTorch;
        [Tooltip("Colour of the flashlight when he is calm.")]
        [SerializeField] private Color _lightCalm = new(1f, 0.88f, 0.4f);
        [Tooltip("Colour of the flashlight at full rage.")]
        [SerializeField] private Color _lightFurious = new(1f, 0.45f, 0.15f);
        [Tooltip("Intensity of the flashlight.")]
        [SerializeField, Min(0f)] private float _lightIntensity = 9f;
        [Tooltip("Shortest range (m) of the flashlight, whatever his sight is.")]
        [SerializeField, Min(1f)] private float _lightMinRange = 12f;
        [Tooltip("Degrees the flashlight points down from his eyes.")]
        [SerializeField, Range(0f, 45f)] private float _lightPitch = 12f;
        [Tooltip("Shadows of the flashlight (soft shadows cost more).")]
        [SerializeField] private LightShadows _lightShadows = LightShadows.None;
        [Tooltip("Length (m) of the visible beam; it is cut shorter where it hits something.")]
        [SerializeField, Min(0.5f)] private float _beamLength = 7f;
        [Tooltip("Half angle (degrees) of the bright core of the beam. Only the look: his sight keeps its own width.")]
        [SerializeField, Range(2f, 45f)] private float _beamHalfAngle = 8f;
        [Tooltip("Opacity of the core at the lens; it fades in steps to nothing at the far end.")]
        [SerializeField, Range(0f, 1f)] private float _beamOpacity = 0.55f;
        [Tooltip("Half angle (degrees) of the soft halo around the core.")]
        [SerializeField, Range(3f, 60f)] private float _haloHalfAngle = 17f;
        [Tooltip("Opacity of the halo at the lens.")]
        [SerializeField, Range(0f, 1f)] private float _haloOpacity = 0.2f;
        [Tooltip("Opacity of the pool of light where the beam hits something.")]
        [SerializeField, Range(0f, 1f)] private float _poolOpacity = 0.5f;
        [Tooltip("Farthest (m) the pool of light shows, as a multiple of the beam length.")]
        [SerializeField, Min(1f)] private float _poolReach = 1.6f;
        [Tooltip("Layers the pool of light lands on (his own colliders and triggers are always skipped).")]
        [SerializeField] private LayerMask _poolMask = ~0;
        [Tooltip("Size (m) of the glow on the lens.")]
        [SerializeField, Min(0f)] private float _flareSize = 0.35f;
        [Tooltip("Seconds the torch takes to fade in or out when he picks something up or puts it down.")]
        [SerializeField, Min(0f)] private float _torchFadeSeconds = 0.25f;
        [Tooltip("Seconds the torch's colour and pulse take to follow his rage. A prank raises his rage at once; his torch lights a big " +
                 "part of the scene, so without this the whole place changes colour the moment the prank lands.")]
        [SerializeField, Min(0f)] private float _torchRageSeconds = 2f;
        [Tooltip("How much the beam breathes at full rage (0 = steady).")]
        [SerializeField, Range(0f, 0.6f)] private float _furiousPulse = 0.25f;
        [Tooltip("Transparent shader with vertex colours for the beam (BetterTogether/Gaze Cone). Empty: found by name, then Sprites/Default.")]
        [SerializeField] private Shader _beamShader;
        [Tooltip("Length and thickness (m) of the torch model in his hand.")]
        [SerializeField] private Vector2 _torchSize = new(0.26f, 0.07f);
        [Tooltip("Offset (m) of the torch from the hand bone, along his facing (forward) and up.")]
        [SerializeField] private Vector2 _torchOffset = new(0.08f, 0.02f);

        [Header("Rage bar")]
        [Tooltip("Height (m) of the bar over his eyes.")]
        [SerializeField, Min(0f)] private float _barHeight = 0.8f;
        [Tooltip("Width and height (m) of the bar.")]
        [SerializeField] private Vector2 _barSize = new(1.2f, 0.12f);
        [Tooltip("Colours of the bar: calm, angry, furious.")]
        [SerializeField] private Color _barCalm = new(1f, 0.85f, 0.2f);
        [SerializeField] private Color _barAngry = new(1f, 0.5f, 0.1f);
        [SerializeField] private Color _barFurious = new(0.9f, 0.1f, 0.05f);
        [Tooltip("Seconds the bar keeps jumping after a tantrum.")]
        [SerializeField, Min(0f)] private float _tantrumPunch = 0.6f;

        [Header("Prank medallions")]
        [Tooltip("Diameter (m) of a prank medallion (the main-mission ones are a bit bigger).")]
        [SerializeField, Min(0.05f)] private float _beaconSize = 0.62f;
        [Tooltip("A medallion shows only while the local gnome is this close (m, flat) to the prank and can do it now.")]
        [SerializeField, Min(0.5f)] private float _medallionReach = 2.8f;
        [Tooltip("Sorting order of the medallions' screen canvas: below the HUD canvases so they never cover the HUD.")]
        [SerializeField] private int _medallionSortingOrder = -10;
        [Tooltip("Height (m) of the medallion over the honey jar on the side table.")]
        [SerializeField, Min(0f)] private float _jarHeight = 0.95f;
        [Tooltip("Height (m) of the medallion over a main-mission item (engine, exhaust): on top of the mission's light column.")]
        [SerializeField, Min(0f)] private float _mainHeight = 2.5f;
        [Tooltip("Height (m) of the face over the car's door (the horn).")]
        [SerializeField, Min(0f)] private float _hornHeight = 1.8f;
        [Tooltip("Height (m) of the face over the campfire.")]
        [SerializeField, Min(0f)] private float _fireHeight = 2f;

        private static Sprite _pixel;
        private static Sprite _pixelLeft;
        private static Sprite _noPhoto;
        private static Sprite _glow;
        private static readonly RaycastHit[] Hits = new RaycastHit[8];
        // Brightness stops along the cones and across the pool (0 at the lens or centre, 1 at the far end or edge): a stepped,
        // cartoon falloff instead of a smooth gradient, and a bright rim around the pool.
        private static readonly float[] CoreStops = { 0f, 0.3f, 0.65f, 1f };
        private static readonly float[] CoreAlpha = { 1f, 0.75f, 0.3f, 0f };
        private static readonly float[] HaloStops = { 0f, 0.5f, 1f };
        private static readonly float[] HaloAlpha = { 1f, 0.45f, 0f };
        private static readonly float[] PoolStops = { 0f, 0.6f, 0.84f, 0.92f, 1f };
        private static readonly float[] PoolAlpha = { 1f, 0.8f, 0.7f, 1f, 0f };

        private CampistaBot _bot;
        private Light _light;
        private Transform _torch;
        private float _torchLevel;
        private float _torchRage;
        private Transform _beam;
        private Material _beamMaterial;
        private Mesh _beamMesh;
        private Transform _halo;
        private Material _haloMaterial;
        private Mesh _haloMesh;
        private Transform _pool;
        private Material _poolMaterial;
        private Mesh _poolMesh;
        private SpriteRenderer _flare;
        private Animator _animator;
        private Transform _leftHand;
        private Transform _barRoot;
        private SpriteRenderer _barBack;
        private SpriteRenderer _barFill;
        private SpriteRenderer _tick1;
        private SpriteRenderer _tick2;
        private SpriteRenderer _noPhotoIcon;
        private PrankMedallion _hornBeacon;
        private PrankMedallion _fireBeacon;
        private PrankMedallion _stealBeacon;
        private PrankMedallion _honeyBeacon;
        private PrankMedallion _coneBeacon;
        private Canvas _medallionCanvas;
        private byte _shownTantrum;
        private float _punchUntil;
        private bool _primed;

        private void Awake()
        {
            _bot = GetComponent<CampistaBot>();
            BuildSprites();

            // The torch: everything hangs from one transform placed at the hand and aimed where he looks.
            _torch = new GameObject("Linterna").transform;
            _torch.SetParent(transform, false);
            BuildTorchModel(_torch);
            BuildBeam(_torch);
            _flare = MakeRenderer("Destello", _torch, _glow, Color.white, 4);
            _flare.transform.localPosition = Vector3.forward * (_torchSize.x * 0.35f + 0.02f);

            var lightObject = new GameObject("Luz");
            lightObject.transform.SetParent(_torch, false);
            _light = lightObject.AddComponent<Light>();
            _light.type = LightType.Spot;
            _light.shadows = _lightShadows;
            _light.enabled = false;

            _barRoot = new GameObject("BarraFuria").transform;
            _barRoot.SetParent(transform, false);
            _barBack = MakeRenderer("Fondo", _barRoot, _pixel, new Color(0f, 0f, 0f, 0.6f), 0);
            _barFill = MakeRenderer("Furia", _barRoot, _pixelLeft, _barCalm, 1);
            _tick1 = MakeRenderer("Hito1", _barRoot, _pixel, Color.white, 2);
            _tick2 = MakeRenderer("Hito2", _barRoot, _pixel, Color.white, 2);
            _noPhotoIcon = MakeRenderer("SinFoto", _barRoot, _noPhoto, Color.white, 2);
            // The medallions live on a screen overlay canvas, drawn after the post-processing, so the gnome lens never blurs them.
            // Below the HUD canvases (lower sorting order); nothing on it takes clicks.
            var canvasObject = new GameObject("MedallonesTravesura", typeof(RectTransform));
            _medallionCanvas = canvasObject.AddComponent<Canvas>();
            _medallionCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _medallionCanvas.sortingOrder = _medallionSortingOrder;
            var medallions = (RectTransform)canvasObject.transform;
            _hornBeacon = new PrankMedallion("MedallonBocina", medallions, _glow);
            _fireBeacon = new PrankMedallion("MedallonFogata", medallions, _glow);
            _stealBeacon = new PrankMedallion("MedallonRobaMiel", medallions, _glow);
            _honeyBeacon = new PrankMedallion("MedallonMielMotor", medallions, _glow);
            _coneBeacon = new PrankMedallion("MedallonPina", medallions, _glow);
            Show(false);
        }

        private void OnDestroy()
        {
            if (_beamMaterial != null)
                Destroy(_beamMaterial);
            if (_beamMesh != null)
                Destroy(_beamMesh);
            if (_haloMaterial != null)
                Destroy(_haloMaterial);
            if (_haloMesh != null)
                Destroy(_haloMesh);
            if (_poolMaterial != null)
                Destroy(_poolMaterial);
            if (_poolMesh != null)
                Destroy(_poolMesh);
            _hornBeacon?.Destroy();
            _fireBeacon?.Destroy();
            _stealBeacon?.Destroy();
            _honeyBeacon?.Destroy();
            _coneBeacon?.Destroy();
            if (_medallionCanvas != null)
                Destroy(_medallionCanvas.gameObject);
        }

        private void LateUpdate()
        {
            var match = MatchManager.Instance;
            var on = _bot != null && _bot.IsPresentable && match != null && match.Phase == MatchPhase.Playing;
            if (!on)
            {
                Show(false);
                _primed = false;
                return;
            }

            if (!_primed)
            {
                _primed = true;
                _shownTantrum = _bot.TantrumSeq;
            }

            var started = _bot.RoutineStarted;
            var rage = _bot.Rage01;
            var camera = Camera.main;
            var facing = camera != null ? camera.transform.rotation : Quaternion.identity;

            UpdateLight(rage, started);
            UpdateBar(rage, started, facing);
            UpdateMedallions(started);
        }

        private void UpdateLight(float rage, bool started)
        {
            // With _pocketTorch: anything in his hands (the engine, the oil, a gnome) and the torch goes in his pocket: light off. It also
            // reads as a window for the gnomes: while he carries, he is not searching.
            // The torch fades in and out instead of snapping, because he picks things up and puts them down often.
            var lit = started && (!_pocketTorch || _bot.Carry == CampistaCarga.Nada);
            _torchLevel = started
                ? Mathf.MoveTowards(_torchLevel, lit ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, _torchFadeSeconds))
                : 0f;
            var shown = _torchLevel > 0f;
            _torch.gameObject.SetActive(shown);
            _light.enabled = shown;
            if (!shown)
            {
                if (_pool != null)
                    _pool.gameObject.SetActive(false);
                return;
            }

            // In the left hand, aimed where he looks (from his eyes if the hand bone is missing).
            var eye = _bot.Eye;
            var yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            var aim = yaw * Quaternion.Euler(_lightPitch, 0f, 0f);
            var hand = LeftHand();
            var inHand = hand != null;
            var position = inHand
                ? hand.position + yaw * new Vector3(0f, _torchOffset.y, _torchOffset.x)
                : eye.position + yaw * Vector3.forward * 0.15f;
            _torch.SetPositionAndRotation(position, aim);
            for (var i = 0; i < _torch.childCount; i++)
            {
                var child = _torch.GetChild(i);
                if (child != _beam && child != _halo && child != _flare.transform && child != _light.transform)
                    child.gameObject.SetActive(inHand);
            }

            _light.range = Mathf.Max(_lightMinRange, _bot.SightRange + 2f);
            _light.spotAngle = Mathf.Clamp(_bot.SightHalfAngle * 2f, 10f, 170f);
            _light.innerSpotAngle = _light.spotAngle * 0.6f;
            _torchRage = _rageTintsTorch ? LightEase.Toward(_torchRage, rage, Time.deltaTime, _torchRageSeconds) : 0f;
            var color = Color.Lerp(_lightCalm, _lightFurious, _torchRage);
            var pulse = FlashlightShape.RagePulse(_torchRage, _furiousPulse, Mathf.Sin(Time.time * 6f)) * _torchLevel;
            _light.color = color;
            _light.intensity = _lightIntensity * pulse;
            Tint(_beamMaterial, color, _beamOpacity * pulse);
            Tint(_haloMaterial, color, _haloOpacity * pulse);

            // The beam stops where it hits something, and a pool of light lands there.
            var origin = _torch.position;
            var direction = _torch.forward;
            var reach = _beamLength * _poolReach;
            var hit = CastBeam(origin, direction, reach, out var surface);
            var scale = Vector3.one * FlashlightShape.BeamScale(hit && surface.distance < _beamLength, surface.distance, _beamLength, 0.15f);
            if (_beam != null)
                _beam.localScale = scale;
            if (_halo != null)
                _halo.localScale = scale;
            PlacePool(hit, surface, direction, reach, color, pulse);

            if (_flare != null)
            {
                var camera = Camera.main;
                if (camera != null)
                    _flare.transform.rotation = camera.transform.rotation;
                _flare.transform.localScale = Vector3.one * (_flareSize * (0.9f + 0.1f * pulse));
                var flare = Color.Lerp(Color.white, color, 0.35f);
                flare.a = Mathf.Clamp01(0.85f * pulse);
                _flare.color = flare;
            }
        }

        private static void Tint(Material material, Color color, float alpha)
        {
            if (material == null)
                return;
            color.a = Mathf.Clamp01(alpha);
            material.color = color;
        }

        // The nearest solid thing the beam hits, skipping his own colliders and triggers.
        private bool CastBeam(Vector3 origin, Vector3 direction, float reach, out RaycastHit nearest)
        {
            nearest = default;
            var count = Physics.RaycastNonAlloc(origin, direction, Hits, reach, _poolMask, QueryTriggerInteraction.Ignore);
            var found = false;
            for (var i = 0; i < count; i++)
            {
                var candidate = Hits[i];
                if (candidate.collider.transform.IsChildOf(transform) || (found && candidate.distance >= nearest.distance))
                    continue;
                nearest = candidate;
                found = true;
            }

            return found;
        }

        // The pool lies on the surface, stretched along the beam on a slant, with its rim drawn by the pool mesh.
        private void PlacePool(bool hit, RaycastHit surface, Vector3 direction, float reach, Color color, float pulse)
        {
            if (_pool == null)
                return;

            var fade = hit ? FlashlightShape.PoolFade(surface.distance, reach) : 0f;
            _pool.gameObject.SetActive(fade > 0f);
            if (fade <= 0f)
                return;

            var normal = surface.normal;
            var along = Vector3.ProjectOnPlane(direction, normal);
            if (along.sqrMagnitude < 1e-4f)
                along = Vector3.ProjectOnPlane(transform.forward, normal);
            if (along.sqrMagnitude < 1e-4f)
                along = Vector3.Cross(normal, Vector3.right);

            var width = FlashlightShape.PoolWidth(surface.distance, _haloHalfAngle * 0.75f, 0.2f);
            var length = width * FlashlightShape.Stretch(Vector3.Dot(direction, normal), 3f);
            _pool.SetPositionAndRotation(surface.point + normal * 0.03f, Quaternion.LookRotation(-normal, along));
            _pool.localScale = new Vector3(width * 0.5f, length * 0.5f, 1f);
            Tint(_poolMaterial, color, _poolOpacity * fade * pulse);
        }

        // The humanoid left hand of the V2 model (found once; the model may come in after Awake).
        private Transform LeftHand()
        {
            if (_leftHand != null)
                return _leftHand;
            if (_animator == null)
                _animator = GetComponentInChildren<Animator>();
            if (_animator == null || !_animator.isHuman)
                return null;
            _leftHand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
            return _leftHand;
        }

        // A test model built from primitives: a dark body, a yellow head and a bright lens, along +Z (the beam's axis).
        private void BuildTorchModel(Transform parent)
        {
            var length = _torchSize.x;
            var thick = _torchSize.y;
            MakePart(PrimitiveType.Cylinder, "Cuerpo", parent, new Vector3(0f, 0f, -length * 0.25f),
                new Vector3(thick, length * 0.35f, thick), new Color(0.18f, 0.18f, 0.2f));
            MakePart(PrimitiveType.Cylinder, "Cabeza", parent, new Vector3(0f, 0f, length * 0.2f),
                new Vector3(thick * 1.5f, length * 0.12f, thick * 1.5f), new Color(0.95f, 0.75f, 0.1f));
            MakePart(PrimitiveType.Sphere, "Lente", parent, new Vector3(0f, 0f, length * 0.33f),
                new Vector3(thick * 1.3f, thick * 1.3f, thick * 0.4f), new Color(1f, 0.97f, 0.8f));
        }

        private static GameObject MakePart(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            // Cylinders stand on Y; the torch points along Z.
            part.transform.localRotation = type == PrimitiveType.Cylinder ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            part.transform.localScale = scale;
            var renderer = part.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(block);
            return part;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Shader BeamShader()
        {
            if (_beamShader == null)
                _beamShader = Shader.Find("BetterTogether/Gaze Cone");
            if (_beamShader == null)
                _beamShader = Shader.Find("Sprites/Default");
            return _beamShader;
        }

        // The visible beam: a bright core cone inside a wider soft halo, both open cones along +Z from the lens, plus the pool of
        // light (a disc) that lands where they hit. Their vertex alpha falls off in steps (drawn on both sides, no depth write).
        private void BuildBeam(Transform parent)
        {
            var shader = BeamShader();
            if (shader == null)
                return;

            var lensZ = _torchSize.x * 0.35f;
            var nearRadius = _torchSize.y * 0.6f;
            _beamMesh = BuildCone("LinternaHaz", _beamHalfAngle, nearRadius, lensZ, CoreStops, CoreAlpha);
            _haloMesh = BuildCone("LinternaHalo", _haloHalfAngle, nearRadius * 1.4f, lensZ, HaloStops, HaloAlpha);
            _poolMesh = BuildDisc("LinternaCharco", PoolStops, PoolAlpha);
            _beamMaterial = new Material(shader) { name = "LinternaHaz" };
            _haloMaterial = new Material(shader) { name = "LinternaHalo" };
            _poolMaterial = new Material(shader) { name = "LinternaCharco" };
            _beam = MakeMeshObject("Haz", parent, _beamMesh, _beamMaterial);
            _halo = MakeMeshObject("Halo", parent, _haloMesh, _haloMaterial);
            // The pool lives in the world (placed every frame), under the bot so it goes away with him.
            _pool = MakeMeshObject("Charco", transform, _poolMesh, _poolMaterial);
            _pool.gameObject.SetActive(false);
        }

        private static Transform MakeMeshObject(string name, Transform parent, Mesh mesh, Material material)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return child.transform;
        }

        // An open cone along +Z: one ring of vertices per stop, its alpha from the matching value.
        private Mesh BuildCone(string name, float halfAngle, float nearRadius, float lensZ, float[] stops, float[] alpha)
        {
            const int sides = 24;
            var rings = stops.Length;
            var tan = Mathf.Tan(halfAngle * Mathf.Deg2Rad);
            var vertices = new Vector3[sides * rings];
            var colors = new Color[sides * rings];
            var triangles = new int[sides * 6 * (rings - 1)];
            for (var r = 0; r < rings; r++)
            {
                var z = stops[r] * _beamLength;
                var radius = nearRadius + tan * z;
                for (var i = 0; i < sides; i++)
                {
                    var angle = i * Mathf.PI * 2f / sides;
                    vertices[r * sides + i] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, lensZ + z);
                    colors[r * sides + i] = new Color(1f, 1f, 1f, alpha[r]);
                }
            }

            var t = 0;
            for (var r = 0; r < rings - 1; r++)
            {
                for (var i = 0; i < sides; i++)
                {
                    var next = (i + 1) % sides;
                    var a = r * sides + i;
                    var b = r * sides + next;
                    var c = (r + 1) * sides + i;
                    var d = (r + 1) * sides + next;
                    triangles[t++] = a;
                    triangles[t++] = c;
                    triangles[t++] = b;
                    triangles[t++] = b;
                    triangles[t++] = c;
                    triangles[t++] = d;
                }
            }

            var mesh = new Mesh { name = name, vertices = vertices, colors = colors, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        // A unit disc in the XY plane: a centre vertex and one ring per stop after the first, alpha from the matching value.
        private static Mesh BuildDisc(string name, float[] stops, float[] alpha)
        {
            const int sides = 32;
            var rings = stops.Length - 1;
            var vertices = new Vector3[1 + sides * rings];
            var colors = new Color[vertices.Length];
            var triangles = new int[sides * 3 + sides * 6 * (rings - 1)];
            vertices[0] = Vector3.zero;
            colors[0] = new Color(1f, 1f, 1f, alpha[0]);
            for (var r = 0; r < rings; r++)
            {
                for (var i = 0; i < sides; i++)
                {
                    var angle = i * Mathf.PI * 2f / sides;
                    vertices[1 + r * sides + i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * stops[r + 1];
                    colors[1 + r * sides + i] = new Color(1f, 1f, 1f, alpha[r + 1]);
                }
            }

            var t = 0;
            for (var i = 0; i < sides; i++)
            {
                triangles[t++] = 0;
                triangles[t++] = 1 + (i + 1) % sides;
                triangles[t++] = 1 + i;
            }

            for (var r = 0; r < rings - 1; r++)
            {
                for (var i = 0; i < sides; i++)
                {
                    var next = (i + 1) % sides;
                    var a = 1 + r * sides + i;
                    var b = 1 + r * sides + next;
                    var c = 1 + (r + 1) * sides + i;
                    var d = 1 + (r + 1) * sides + next;
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = c;
                    triangles[t++] = b;
                    triangles[t++] = d;
                    triangles[t++] = c;
                }
            }

            var mesh = new Mesh { name = name, vertices = vertices, colors = colors, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void UpdateBar(float rage, bool started, Quaternion facing)
        {
            _barRoot.gameObject.SetActive(started);
            if (!started)
                return;

            if (_bot.TantrumSeq != _shownTantrum)
            {
                _shownTantrum = _bot.TantrumSeq;
                _punchUntil = Time.time + _tantrumPunch;
                BetterTogether.UI.Rumble.Pulse(0.25f, 0.35f, 0.2f);
            }

            var punch = Time.time < _punchUntil ? 1f + 0.25f * Mathf.Abs(Mathf.Sin((_punchUntil - Time.time) * 25f)) : 1f;
            _barRoot.SetPositionAndRotation(_bot.Eye.position + _bot.PresentedOffset + Vector3.up * _barHeight, facing);
            _barRoot.localScale = Vector3.one * punch;

            var width = _barSize.x;
            var height = _barSize.y;
            _barBack.transform.localPosition = Vector3.zero;
            _barBack.transform.localScale = new Vector3(width + 0.04f, height + 0.04f, 1f);
            _barFill.transform.localPosition = new Vector3(-width * 0.5f, 0f, -0.001f);
            _barFill.transform.localScale = new Vector3(width * Mathf.Clamp01(rage), height, 1f);
            var tier = _bot.RageTier;
            _barFill.color = tier >= 2 ? _barFurious : tier == 1 ? _barAngry : _barCalm;
            PlaceTick(_tick1, _bot.StageEdge01(1), width, height);
            PlaceTick(_tick2, _bot.StageEdge01(2), width, height);

            var noPhoto = !_bot.PhotoLeft;
            _noPhotoIcon.gameObject.SetActive(noPhoto);
            if (noPhoto)
            {
                _noPhotoIcon.transform.localPosition = new Vector3(width * 0.5f + 0.25f, 0f, -0.002f);
                _noPhotoIcon.transform.localScale = Vector3.one * 0.35f;
            }
        }

        private static void PlaceTick(SpriteRenderer tick, float at01, float width, float height)
        {
            tick.transform.localPosition = new Vector3(-width * 0.5f + width * at01, 0f, -0.002f);
            tick.transform.localScale = new Vector3(0.02f, height + 0.06f, 1f);
        }

        // The prank medallions: each one only while the local gnome is next to that prank and can do it now (Bryan, 2026-12-17:
        // "justo cuando pueda interactuar"). The camper never sees them.
        private void UpdateMedallions(bool started)
        {
            var now = Time.time;
            var view = Camera.main;
            var local = PlayerInteractor.Local;
            var gnome = started && local != null && local.Role != PlayerRole.Camper;
            var at = gnome ? local.transform.position : Vector3.zero;
            var carried = gnome ? local.CarriedOrPredicted : null;
            var repair = CarRepair.Current;

            var horn = gnome && _bot.AnnoyanceAvailable(CamperAnnoyance.Horn) ? HornPoint() : null;
            Medallion(_hornBeacon, horn, at, _bot.HornRagePoints, "enojo.bocina", false, view, now);

            var fire = gnome && _bot.AnnoyanceAvailable(CamperAnnoyance.Campfire) ? FirePoint() : null;
            Medallion(_fireBeacon, fire, at, _bot.CampfireRagePoints, "enojo.fogata", false, view, now);

            // Stealing his honey from the side table: empty hands, the honey act on and the jar on the table.
            Vector3? steal = null;
            if (gnome && carried == null && repair != null && repair.IsReady && repair.HoneyRoutine && repair.HoneyActOn
                && repair.HoneyState == HoneyStage.OnTable)
            {
                var jar = repair.GetIngredient(TrapKind.Honey);
                if (jar != null)
                    steal = jar.transform.position + Vector3.up * _jarHeight;
            }
            Medallion(_stealBeacon, steal, at, _bot.HoneyRagePoints, "enojo.miel", false, view, now);

            // The big pranks (main mission): carrying the ingredient to its open spot.
            var honey = gnome && repair != null && carried != null && carried == repair.GetIngredient(TrapKind.Honey)
                ? TrapPoint(TrapKind.Honey) : null;
            Medallion(_honeyBeacon, honey, at, _bot.BigPrankRagePoints, "enojo.travesura", true, view, now);
            var cone = gnome && repair != null && carried != null && carried == repair.GetIngredient(TrapKind.Cone)
                ? TrapPoint(TrapKind.Cone) : null;
            Medallion(_coneBeacon, cone, at, _bot.BigPrankRagePoints, "enojo.travesura", true, view, now);
        }

        private void Medallion(PrankMedallion medallion, Vector3? point, Vector3 player, float points, string label, bool main,
            Camera view, float now)
        {
            var near = false;
            if (point.HasValue)
            {
                var dx = point.Value.x - player.x;
                var dz = point.Value.z - player.z;
                near = dx * dx + dz * dz <= _medallionReach * _medallionReach;
            }
            // Gone while still at the spot: the prank was just done (or the ingredient used), so it pops instead of shrinking.
            var done = !point.HasValue && medallion.Showing;
            if (done)
                BetterTogether.UI.Rumble.Pulse(main ? 0.3f : 0.15f, main ? 0.6f : 0.45f, main ? 0.15f : 0.1f);
            medallion.Tick(near, done, point ?? Vector3.zero, points, label, main, _beaconSize, view, now);
        }

        private Vector3? HornPoint()
        {
            var repair = CarRepair.Current;
            if (repair == null || !repair.IsReady || repair.Door == null || repair.HornUsed)
                return null;
            return repair.Door.Position + Vector3.up * _hornHeight;
        }

        private Vector3? TrapPoint(TrapKind trap)
        {
            var repair = CarRepair.Current;
            if (repair == null || !repair.IsReady || !repair.WindowOpen(trap))
                return null;
            // The honey is the camper's until a gnome takes it: the face over the engine shows once the gnomes can bring it.
            if (trap == TrapKind.Honey && repair.HoneyRoutine && (repair.HoneyState != HoneyStage.Taken || !repair.HoneyActOn))
                return null;
            var spot = trap == TrapKind.Honey ? repair.EngineSpot : repair.Exhaust;
            return spot != null ? spot.Position + Vector3.up * _mainHeight : null;
        }

        private Vector3? FirePoint()
        {
            var fire = FireplaceManager.Instance;
            if (fire == null || !fire.IsReady || !fire.IsLit)
                return null;
            return fire.transform.position + Vector3.up * _fireHeight;
        }

        private void Show(bool on)
        {
            if (!on)
                _torchLevel = 0f;
            if (_light != null)
                _light.enabled = on;
            if (_torch != null)
                _torch.gameObject.SetActive(on);
            if (_pool != null && !on)
                _pool.gameObject.SetActive(false);
            if (_barRoot != null)
                _barRoot.gameObject.SetActive(on);
            if (!on)
            {
                _hornBeacon?.Hide();
                _fireBeacon?.Hide();
                _stealBeacon?.Hide();
                _honeyBeacon?.Hide();
                _coneBeacon?.Hide();
            }
        }

        private static SpriteRenderer MakeRenderer(string name, Transform parent, Sprite sprite, Color color, int order)
        {
            var child = new GameObject(name);
            if (parent != null)
                child.transform.SetParent(parent, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        // ---- Sprites drawn in code (no art assets needed); made once and shared ----

        private static void BuildSprites()
        {
            if (_pixel != null)
                return;

            var white = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "RagePixel" };
            var pixels = new Color32[16];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(255, 255, 255, 255);
            white.SetPixels32(pixels);
            white.Apply();
            _pixel = Sprite.Create(white, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            _pixelLeft = Sprite.Create(white, new Rect(0, 0, 4, 4), new Vector2(0f, 0.5f), 4f);
            _noPhoto = Sprite.Create(DrawNoPhoto(64), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64f);
            _glow = Sprite.Create(DrawGlow(64), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64f);
        }

        // The lens glow: a solid white core and a soft halo that fades out (tinted at runtime).
        private static Texture2D DrawGlow(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "TorchGlow" };
            var c = (size - 1) * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = (x - c) / c;
                    var dy = (y - c) / c;
                    var d = Mathf.Sqrt(dx * dx + dy * dy);
                    var a = d <= 0.22f ? 1f : d >= 1f ? 0f : Mathf.Pow(1f - (d - 0.22f) / 0.78f, 2f) * 0.8f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }

            tex.Apply();
            return tex;
        }

        private static Texture2D DrawNoPhoto(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "RageNoPhoto" };
            var body = new Color(0.25f, 0.25f, 0.28f, 1f);
            var lens = new Color(0.75f, 0.85f, 0.95f, 1f);
            var slash = new Color(0.9f, 0.1f, 0.08f, 1f);
            var c = (size - 1) * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var u = (x - c) / c;
                    var v = (y - c) / c;
                    var color = Color.clear;
                    if (Mathf.Abs(u) < 0.8f && v > -0.5f && v < 0.45f)
                        color = body;
                    if (u > -0.3f && u < 0.1f && v >= 0.45f && v < 0.62f)
                        color = body;
                    if (Dot(u, v, 0f, -0.02f, 0.3f))
                        color = lens;
                    if (Line(u, v, -0.85f, 0.85f, 0.85f, -0.85f, 0.11f))
                        color = slash;
                    tex.SetPixel(x, y, color);
                }
            }

            tex.Apply();
            return tex;
        }

        private static bool Dot(float x, float y, float cx, float cy, float radius) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius;

        // Distance from (x, y) to the segment (ax, ay)-(bx, by) under the half width.
        private static bool Line(float x, float y, float ax, float ay, float bx, float by, float halfWidth)
        {
            var abx = bx - ax;
            var aby = by - ay;
            var t = Mathf.Clamp01(((x - ax) * abx + (y - ay) * aby) / (abx * abx + aby * aby));
            var px = ax + abx * t - x;
            var py = ay + aby * t - y;
            return px * px + py * py <= halfWidth * halfWidth;
        }
    }
}
