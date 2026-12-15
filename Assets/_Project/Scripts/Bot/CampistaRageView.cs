using BetterTogether.Bot.Logic;
using BetterTogether.Fireplace;
using BetterTogether.Match;
using BetterTogether.Player;
using BetterTogether.Repair;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// What the players see of the camper's rage and senses (Docs/plan-bots-ia.md), the same on every peer:
    /// - the yellow flashlight: a torch in his left hand (a simple test model) with a soft beam that fades out, plus a spot light, aimed
    ///   where he looks, warmer (orange) as he gets angrier. The beam is a mesh because the V2 shaders ignore extra lights, so the spot
    ///   light alone does not show on the ground or the gnomes;
    /// - the rage bar over his head, with ticks at the stage edges, that jumps on a tantrum;
    /// - a crossed camera over his head once the only photo of the match is spent;
    /// - an angry face over each one-shot annoyance still available (the horn, the campfire).
    /// Presentation only (LateUpdate): reads the replicated values of <see cref="CampistaBot"/>, <see cref="CarRepair"/> and
    /// <see cref="FireplaceManager"/>. Added at runtime by CampistaBot, so it needs no prefab or scene change; its sprites are drawn in
    /// code. Late joiner and master change: nothing to replay, every frame shows the current state. No allocation per frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampistaRageView : MonoBehaviour
    {
        [Header("Flashlight")]
        [Tooltip("Colour of the flashlight when he is calm.")]
        [SerializeField] private Color _lightCalm = new(1f, 0.88f, 0.4f);
        [Tooltip("Colour of the flashlight at full rage.")]
        [SerializeField] private Color _lightFurious = new(1f, 0.45f, 0.15f);
        [Tooltip("Intensity of the flashlight.")]
        [SerializeField, Min(0f)] private float _lightIntensity = 6f;
        [Tooltip("Shortest range (m) of the flashlight, whatever his sight is.")]
        [SerializeField, Min(1f)] private float _lightMinRange = 12f;
        [Tooltip("Degrees the flashlight points down from his eyes.")]
        [SerializeField, Range(0f, 45f)] private float _lightPitch = 12f;
        [Tooltip("Shadows of the flashlight (soft shadows cost more).")]
        [SerializeField] private LightShadows _lightShadows = LightShadows.None;
        [Tooltip("Length (m) of the visible beam.")]
        [SerializeField, Min(0.5f)] private float _beamLength = 6f;
        [Tooltip("Half angle (degrees) of the visible beam. Only the look: his sight keeps its own width.")]
        [SerializeField, Range(3f, 45f)] private float _beamHalfAngle = 14f;
        [Tooltip("Opacity of the beam at the lens; it fades to nothing at the far end.")]
        [SerializeField, Range(0f, 1f)] private float _beamOpacity = 0.32f;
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

        [Header("Angry faces over the annoyances")]
        [Tooltip("Size (m) of the angry face.")]
        [SerializeField, Min(0.05f)] private float _beaconSize = 0.55f;
        [Tooltip("Height (m) of the face over the car's door (the horn).")]
        [SerializeField, Min(0f)] private float _hornHeight = 1.8f;
        [Tooltip("Height (m) of the face over the campfire.")]
        [SerializeField, Min(0f)] private float _fireHeight = 2f;

        private static Sprite _pixel;
        private static Sprite _pixelLeft;
        private static Sprite _angryFace;
        private static Sprite _noPhoto;

        private CampistaBot _bot;
        private Light _light;
        private Transform _torch;
        private Transform _beam;
        private Material _beamMaterial;
        private Mesh _beamMesh;
        private Animator _animator;
        private Transform _leftHand;
        private Transform _barRoot;
        private SpriteRenderer _barBack;
        private SpriteRenderer _barFill;
        private SpriteRenderer _tick1;
        private SpriteRenderer _tick2;
        private SpriteRenderer _noPhotoIcon;
        private SpriteRenderer _hornBeacon;
        private SpriteRenderer _fireBeacon;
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
            _beam = BuildBeam(_torch);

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
            _hornBeacon = MakeRenderer("MolestiaBocina", null, _angryFace, Color.white, 3);
            _fireBeacon = MakeRenderer("MolestiaFogata", null, _angryFace, Color.white, 3);
            Show(false);
        }

        private void OnDestroy()
        {
            if (_beamMaterial != null)
                Destroy(_beamMaterial);
            if (_beamMesh != null)
                Destroy(_beamMesh);
            if (_hornBeacon != null)
                Destroy(_hornBeacon.gameObject);
            if (_fireBeacon != null)
                Destroy(_fireBeacon.gameObject);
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
            UpdateBeacon(_hornBeacon, started && _bot.AnnoyanceAvailable(CamperAnnoyance.Horn), HornPoint(), facing);
            UpdateBeacon(_fireBeacon, started && _bot.AnnoyanceAvailable(CamperAnnoyance.Campfire), FirePoint(), facing);
        }

        private void UpdateLight(float rage, bool started)
        {
            _torch.gameObject.SetActive(started);
            _light.enabled = started;
            if (!started)
                return;

            // In the left hand, aimed where he looks; with a heavy load (both hands) it hangs from his eyes, model hidden.
            var eye = _bot.Eye;
            var yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            var aim = yaw * Quaternion.Euler(_lightPitch, 0f, 0f);
            var hand = LeftHand();
            var inHand = hand != null && _bot.Carry != CampistaCarga.Pesada;
            var position = inHand
                ? hand.position + yaw * new Vector3(0f, _torchOffset.y, _torchOffset.x)
                : eye.position + yaw * Vector3.forward * 0.15f;
            _torch.SetPositionAndRotation(position, aim);
            for (var i = 0; i < _torch.childCount; i++)
            {
                var child = _torch.GetChild(i);
                if (child != _beam && child != _light.transform)
                    child.gameObject.SetActive(inHand);
            }

            _light.range = Mathf.Max(_lightMinRange, _bot.SightRange + 2f);
            _light.spotAngle = Mathf.Clamp(_bot.SightHalfAngle * 2f, 10f, 170f);
            _light.innerSpotAngle = _light.spotAngle * 0.6f;
            var color = Color.Lerp(_lightCalm, _lightFurious, rage);
            _light.color = color;
            _light.intensity = _lightIntensity;
            if (_beamMaterial != null)
            {
                color.a = _beamOpacity;
                _beamMaterial.color = color;
            }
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

        private Material BeamMaterial(Shader shader)
        {
            if (_beamMaterial == null)
                _beamMaterial = new Material(shader) { name = "LinternaHaz", color = new Color(1f, 0.9f, 0.5f, _beamOpacity) };
            return _beamMaterial;
        }

        // The visible beam: an open cone along +Z whose vertex alpha fades from the lens to the far end (drawn on both sides).
        private Transform BuildBeam(Transform parent)
        {
            var shader = BeamShader();
            if (shader == null)
                return null;

            const int sides = 20;
            var far = _beamLength;
            var nearRadius = _torchSize.y * 0.6f;
            var farRadius = Mathf.Tan(_beamHalfAngle * Mathf.Deg2Rad) * far + nearRadius;
            var lensZ = _torchSize.x * 0.35f;
            var vertices = new Vector3[sides * 2];
            var colors = new Color[sides * 2];
            var triangles = new int[sides * 6];
            for (var i = 0; i < sides; i++)
            {
                var angle = i * Mathf.PI * 2f / sides;
                var dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                vertices[i] = dir * nearRadius + Vector3.forward * lensZ;
                vertices[sides + i] = dir * farRadius + Vector3.forward * (lensZ + far);
                colors[i] = Color.white;
                colors[sides + i] = new Color(1f, 1f, 1f, 0f);
                var next = (i + 1) % sides;
                var t = i * 6;
                triangles[t] = i;
                triangles[t + 1] = sides + i;
                triangles[t + 2] = next;
                triangles[t + 3] = next;
                triangles[t + 4] = sides + i;
                triangles[t + 5] = sides + next;
            }

            _beamMesh = new Mesh { name = "LinternaHaz", vertices = vertices, colors = colors, triangles = triangles };
            _beamMesh.RecalculateBounds();

            var beam = new GameObject("Haz");
            beam.transform.SetParent(parent, false);
            beam.AddComponent<MeshFilter>().sharedMesh = _beamMesh;
            var renderer = beam.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = BeamMaterial(shader);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return beam.transform;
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
            }

            var punch = Time.time < _punchUntil ? 1f + 0.25f * Mathf.Abs(Mathf.Sin((_punchUntil - Time.time) * 25f)) : 1f;
            _barRoot.SetPositionAndRotation(_bot.Eye.position + Vector3.up * _barHeight, facing);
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

        private void UpdateBeacon(SpriteRenderer beacon, bool visible, Vector3? point, Quaternion facing)
        {
            var show = visible && point.HasValue;
            beacon.gameObject.SetActive(show);
            if (!show)
                return;

            var bob = Mathf.Sin(Time.time * 3f) * 0.08f;
            beacon.transform.SetPositionAndRotation(point.Value + Vector3.up * bob, facing);
            beacon.transform.localScale = Vector3.one * (_beaconSize * (1f + 0.06f * Mathf.Sin(Time.time * 6f)));
        }

        private Vector3? HornPoint()
        {
            var repair = CarRepair.Current;
            if (repair == null || !repair.IsReady || repair.Door == null || repair.HornUsed)
                return null;
            return repair.Door.Position + Vector3.up * _hornHeight;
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
            if (_light != null)
                _light.enabled = on;
            if (_torch != null)
                _torch.gameObject.SetActive(on);
            if (_barRoot != null)
                _barRoot.gameObject.SetActive(on);
            if (_hornBeacon != null)
                _hornBeacon.gameObject.SetActive(on);
            if (_fireBeacon != null)
                _fireBeacon.gameObject.SetActive(on);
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
            _angryFace = Sprite.Create(DrawAngryFace(64), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64f);
            _noPhoto = Sprite.Create(DrawNoPhoto(64), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64f);
        }

        private static Texture2D DrawAngryFace(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "RageAngryFace" };
            var c = (size - 1) * 0.5f;
            var r = size * 0.46f;
            var face = new Color(1f, 0.42f, 0.12f, 1f);
            var rim = new Color(0.45f, 0.08f, 0.02f, 1f);
            var ink = new Color(0.15f, 0.03f, 0.01f, 1f);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = (x - c) / r;
                    var dy = (y - c) / r;
                    var d = Mathf.Sqrt(dx * dx + dy * dy);
                    var color = d > 1f ? Color.clear : d > 0.88f ? rim : face;
                    if (d <= 0.88f)
                    {
                        // Eyes.
                        if (Dot(dx, dy, -0.33f, 0.12f, 0.11f) || Dot(dx, dy, 0.33f, 0.12f, 0.11f))
                            color = ink;
                        // Brows: slanted down towards the nose.
                        if (Line(dx, dy, -0.6f, 0.5f, -0.12f, 0.3f, 0.07f) || Line(dx, dy, 0.6f, 0.5f, 0.12f, 0.3f, 0.07f))
                            color = ink;
                        // Frown: an arc that opens down.
                        var arc = Mathf.Sqrt(dx * dx + (dy + 0.75f) * (dy + 0.75f));
                        if (Mathf.Abs(arc - 0.45f) < 0.07f && dy > -0.45f && Mathf.Abs(dx) < 0.42f)
                            color = ink;
                    }

                    tex.SetPixel(x, y, color);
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
