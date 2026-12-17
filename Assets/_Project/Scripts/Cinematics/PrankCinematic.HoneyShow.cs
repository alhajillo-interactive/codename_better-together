using BetterTogether.Audio;
using BetterTogether.Bot;
using BetterTogether.Bot.Logic;
using UnityEngine;

namespace BetterTogether.Cinematics
{
    /// <summary>
    /// The honey prank's own show: a jet of honey flies from the engine into the camper's face, splashes off it and coats it, drips
    /// off his chin; then a swarm of bees flies in from behind him and chases his head for a while (lagging behind as he runs from side
    /// to side, CampistaBot.BeeFlee) before flying off. Built once from primitives (no prefab needed), shown on every peer
    /// from the same replicated burst, whether or not that peer's camera is taken. Presentation only; no allocations per frame.
    /// </summary>
    public sealed partial class PrankCinematic
    {
        [Header("Honey on his face")]
        [Tooltip("Material of the honey (glossy amber). Empty = a URP Lit amber made at runtime.")]
        [SerializeField] private Material _honeyMaterial;
        [Tooltip("Radius (m) of his face: the honey blobs are laid out and sized from it.")]
        [SerializeField, Min(0.02f)] private float _faceRadius = 0.13f;
        [Tooltip("Seconds each blob takes to splat on.")]
        [SerializeField, Min(0.01f)] private float _splatSeconds = 0.22f;
        [Tooltip("Seconds the honey stays on his face after the hit.")]
        [SerializeField, Min(0f)] private float _honeySeconds = 12f;
        [Tooltip("Longest drip (m) hanging off his chin.")]
        [SerializeField, Min(0f)] private float _dripLength = 0.16f;
        [Tooltip("Sound of the honey splatting on his face (optional).")]
        [SerializeField] private SoundCue _splatCue;

        [Header("Honey jet and splash")]
        [Tooltip("Drops of the jet that flies from the engine into his face.")]
        [SerializeField, Range(0, 16)] private int _jetDrops = 9;
        [Tooltip("Seconds the jet takes from the engine to his face (it lands at the hit).")]
        [SerializeField, Min(0.05f)] private float _jetSeconds = 0.32f;
        [Tooltip("Height (m) of the jet's arc above the straight line.")]
        [SerializeField, Min(0f)] private float _jetArc = 0.3f;
        [Tooltip("Drops that splash off his face at the hit.")]
        [SerializeField, Range(0, 16)] private int _splashDrops = 10;
        [Tooltip("Seconds a splash drop flies before it is gone.")]
        [SerializeField, Min(0.1f)] private float _splashSeconds = 0.7f;
        [Tooltip("Speed (m/s) of the splash drops off his face.")]
        [SerializeField, Min(0f)] private float _splashSpeed = 2.2f;

        [Header("Bees")]
        [Tooltip("How many bees come out of the honey.")]
        [SerializeField, Range(0, 24)] private int _beeCount = 12;
        [Tooltip("Size of each bee (1 = about 7 cm long, cartoon size).")]
        [SerializeField, Min(0.1f)] private float _beeSize = 1f;
        [Tooltip("Seconds after the hit when the first bee flies in (they arrive during the medium shot, before he runs).")]
        [SerializeField, Min(0f)] private float _beesAfterHit = 1.1f;
        [Tooltip("Seconds between the first and the last bee flying in.")]
        [SerializeField, Min(0f)] private float _beeStagger = 0.7f;
        [Tooltip("Seconds each bee takes to fly in to his head.")]
        [SerializeField, Min(0.05f)] private float _beeTravelSeconds = 0.9f;
        [Tooltip("Where the bees fly in from, from his face at the hit: metres behind him (x) and above (y), spread sideways (z).")]
        [SerializeField] private Vector3 _beeArriveFrom = new(5f, 2.5f, 1.6f);
        [Tooltip("How fast the swarm keeps up with his head (per second; lower = it trails further behind when he runs).")]
        [SerializeField, Min(0.1f)] private float _beeFollowRate = 3.5f;
        [Tooltip("Radius (m) of the swarm around his head (closest, farthest).")]
        [SerializeField] private Vector2 _beeOrbit = new(0.22f, 0.45f);
        [Tooltip("Seconds the bees chase him after the hit, before flying off.")]
        [SerializeField, Min(0f)] private float _beeChaseSeconds = 14f;
        [Tooltip("Seconds the bees take to fly off.")]
        [SerializeField, Min(0.1f)] private float _beeLeaveSeconds = 1.8f;
        [Tooltip("Body, stripes and wings of the bees. Empty = simple runtime materials.")]
        [SerializeField] private Material _beeBodyMaterial, _beeStripeMaterial, _beeWingMaterial;
        [Tooltip("Buzz of the swarm, looped while the bees are out (optional).")]
        [SerializeField] private AudioClip _buzzLoop;
        [SerializeField, Range(0f, 1f)] private float _buzzVolume = 0.6f;

        // Honey blobs on the face: x right, y up, z towards the camera side of the face (in face radii); w = size.
        private static readonly Vector4[] Blobs =
        {
            new(0f, 0.1f, 0.9f, 0.95f), new(-0.45f, 0.35f, 0.7f, 0.62f), new(0.5f, 0.25f, 0.72f, 0.66f),
            new(0.2f, -0.35f, 0.85f, 0.56f), new(-0.3f, -0.22f, 0.8f, 0.52f), new(0f, 0.72f, 0.5f, 0.7f),
            new(0.78f, -0.1f, 0.45f, 0.46f), new(-0.72f, 0.05f, 0.45f, 0.46f),
        };

        // Drips hanging off the chin: where they hang (same frame as the blobs); w = share of the longest drip.
        private static readonly Vector4[] Drips =
        {
            new(-0.22f, -0.62f, 0.72f, 0.8f), new(0.28f, -0.58f, 0.66f, 1f), new(0.02f, -0.78f, 0.55f, 0.6f),
        };

        private Transform _showRoot;
        private Transform[] _blobs, _drips;
        private Vector3[] _blobAnchor, _dripAnchor;
        private Transform[] _bees, _wingsLeft, _wingsRight;
        private Vector3[] _beePrevious, _beeStart;
        private Transform[] _jet, _splash;
        private Vector3[] _splashVelocity;
        private Vector3 _jetFrom;
        private Vector3 _swarmCentre;
        private Vector3 _splashFrom;
        private bool _splashSet;
        private AudioSource _buzz;
        private Material _ownHoney, _ownBody, _ownStripe, _ownWing;
        private Mesh _sphere, _quad;

        private bool _showOn;
        private float _showHitAt;
        private Transform _anchor;
        private Vector3 _faceAnchor;

        private void StartHoneyShow(CampistaBot camper, Transform head, Vector3 face, Vector3 facing, Vector3 origin)
        {
            BuildShow();

            _anchor = head != null ? head : camper.Eye;
            _faceAnchor = _anchor.InverseTransformPoint(face);
            _jetFrom = origin + Vector3.up * 0.3f;
            _swarmCentre = face;
            _splashSet = false;
            _showHitAt = Time.time + _hitAt;
            _showOn = true;
            _showRoot.gameObject.SetActive(true);

            // The camera's side of his face: the close-up looks at him from there, so the honey covers what we see.
            var toCamera = Quaternion.AngleAxis(_closeYaw * 0.7f, Vector3.up) * facing;
            var right = Vector3.Cross(Vector3.up, toCamera);
            for (var i = 0; i < Blobs.Length; i++)
            {
                var b = Blobs[i];
                _blobAnchor[i] = _anchor.InverseTransformPoint(face + (right * b.x + Vector3.up * b.y + toCamera * b.z) * _faceRadius);
                _blobs[i].localScale = Vector3.zero;
            }

            for (var i = 0; i < Drips.Length; i++)
            {
                var d = Drips[i];
                _dripAnchor[i] = _anchor.InverseTransformPoint(face + (right * d.x + Vector3.up * d.y + toCamera * d.z) * _faceRadius);
                _drips[i].localScale = Vector3.zero;
            }

            // The bees fly in from behind him, high and spread out (each its own lane, the same on every peer).
            for (var i = 0; i < _bees.Length; i++)
            {
                var spread = (Fraction(i * 0.618034f) - 0.5f) * 2f * _beeArriveFrom.z;
                _beeStart[i] = face - facing * _beeArriveFrom.x + Vector3.up * (_beeArriveFrom.y + Fraction(i * 0.37f) * 0.8f)
                               + right * spread;
                _bees[i].gameObject.SetActive(false);
                _beePrevious[i] = _beeStart[i];
            }

            // The splash flies off the face towards the camera's side and up, each drop its own way.
            for (var i = 0; i < _splash.Length; i++)
            {
                var angle = i * 2.39996f;
                var outward = right * Mathf.Cos(angle) + Vector3.up * (0.6f + 0.5f * Mathf.Sin(angle)) + toCamera * (0.5f + Fraction(i * 0.37f));
                _splashVelocity[i] = outward.normalized * (_splashSpeed * (0.7f + 0.6f * Fraction(i * 0.618034f)));
                _splash[i].gameObject.SetActive(false);
            }
            for (var i = 0; i < _jet.Length; i++)
                _jet[i].gameObject.SetActive(false);

            if (_buzz != null)
            {
                _buzz.volume = 0f;
                if (_buzz.clip != null && !_buzz.isPlaying)
                    _buzz.Play();
            }
        }

        private void StopHoneyShow()
        {
            _showOn = false;
            if (_showRoot != null)
                _showRoot.gameObject.SetActive(false);
            if (_buzz != null)
                _buzz.Stop();
        }

        private void LateUpdate()
        {
            if (!_showOn)
                return;

            var camper = CampistaBot.Instance;
            if (_anchor == null || camper == null || !camper.IsPresentable)
            {
                StopHoneyShow();
                return;
            }

            var now = Time.time;
            var sinceHit = now - _showHitAt;
            UpdateJet(sinceHit);
            UpdateSplash(sinceHit);
            var honeyOn = UpdateHoney(sinceHit);
            var beesOn = UpdateBees(sinceHit, now);
            if (!honeyOn && !beesOn && sinceHit > 0f)
                StopHoneyShow();
        }

        // The blobs splat on one after another, stay, then shrink away; the drips stretch down off his chin. Returns whether any shows.
        private bool UpdateHoney(float sinceHit)
        {
            if (sinceHit < 0f)
                return true;

            var fade = sinceHit < _honeySeconds ? 1f : 1f - (sinceHit - _honeySeconds) / 0.6f;
            if (fade <= 0f)
            {
                for (var i = 0; i < _blobs.Length; i++)
                    _blobs[i].localScale = Vector3.zero;
                for (var i = 0; i < _drips.Length; i++)
                    _drips[i].localScale = Vector3.zero;
                return false;
            }

            var diameter = _faceRadius * 1.15f;
            for (var i = 0; i < Blobs.Length; i++)
            {
                var splat = PrankCinematicPlan.Splat((sinceHit - i * 0.025f) / _splatSeconds) * fade;
                _blobs[i].position = _anchor.TransformPoint(_blobAnchor[i]);
                // Flattened against the face a little, so it reads as a coat and not as balls.
                _blobs[i].localScale = new Vector3(1.1f, 0.85f, 1f) * (Blobs[i].w * diameter * splat);
            }

            for (var i = 0; i < Drips.Length; i++)
            {
                var grow = Mathf.Clamp01((sinceHit - 0.2f) / 2.5f);
                var length = _dripLength * Drips[i].w * Mathf.Sqrt(grow) * fade;
                var width = _faceRadius * 0.28f * fade * Mathf.Clamp01(sinceHit / _splatSeconds);
                var hang = _anchor.TransformPoint(_dripAnchor[i]);
                _drips[i].SetPositionAndRotation(hang + Vector3.down * (length * 0.5f), Quaternion.identity);
                _drips[i].localScale = new Vector3(width, width + length, width);
            }

            return true;
        }

        // The jet: drops leave the engine one after another and arc into his face, the first landing at the hit.
        private void UpdateJet(float sinceHit)
        {
            if (_jet.Length == 0)
                return;

            var face = _anchor.TransformPoint(_faceAnchor);
            var spacing = 0.035f;
            for (var i = 0; i < _jet.Length; i++)
            {
                // Drop i lands i * spacing after the hit; it left the engine _jetSeconds before that.
                var k = (sinceHit - i * spacing + _jetSeconds) / _jetSeconds;
                var flying = k > 0f && k < 1f;
                var drop = _jet[i];
                if (drop.gameObject.activeSelf != flying)
                    drop.gameObject.SetActive(flying);
                if (!flying)
                    continue;

                var position = Vector3.Lerp(_jetFrom, face, k) + Vector3.up * PrankCinematicPlan.Arc(k, _jetArc);
                var size = _faceRadius * (0.55f - 0.03f * i) * (0.6f + 0.4f * k);
                drop.position = position;
                // Stretched along its flight, like a thick string of honey.
                var along = face - _jetFrom;
                drop.rotation = along.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(along, Vector3.up) : drop.rotation;
                drop.localScale = new Vector3(size, size, size * 2.2f);
            }
        }

        // The splash: drops burst off his face at the hit, fall under gravity and shrink away.
        private void UpdateSplash(float sinceHit)
        {
            // Where his face was when it hit: the drops fly on from there, whatever he does next.
            if (!_splashSet && sinceHit >= 0f)
            {
                _splashSet = true;
                _splashFrom = _anchor.TransformPoint(_faceAnchor);
                if (_splatCue != null)
                    _splatCue.PlayAt(_splashFrom);
            }
            for (var i = 0; i < _splash.Length; i++)
            {
                var age = sinceHit - i * 0.01f;
                var flying = age >= 0f && age < _splashSeconds;
                var drop = _splash[i];
                if (drop.gameObject.activeSelf != flying)
                    drop.gameObject.SetActive(flying);
                if (!flying)
                    continue;

                drop.position = _splashFrom + _splashVelocity[i] * age + Vector3.down * (4.9f * age * age);
                var size = _faceRadius * 0.32f * (1f - age / _splashSeconds) * (0.7f + 0.6f * Fraction(i * 0.37f));
                drop.localScale = new Vector3(size, size, size);
            }
        }

        // The bees fly in from behind him one after another and circle his head, the swarm lagging behind as he runs; then they fly
        // off. Returns whether any shows.
        private bool UpdateBees(float sinceHit, float now)
        {
            var count = _bees.Length;
            if (count == 0)
                return false;

            var head = _anchor.TransformPoint(_faceAnchor);
            _swarmCentre = Vector3.Lerp(_swarmCentre, head, PrankCinematicPlan.FollowFactor(Time.deltaTime, _beeFollowRate));
            var face = _swarmCentre;
            var leave = (sinceHit - _beeChaseSeconds) / _beeLeaveSeconds;
            if (leave >= 1f)
            {
                for (var i = 0; i < count; i++)
                    if (_bees[i].gameObject.activeSelf)
                        _bees[i].gameObject.SetActive(false);
                if (_buzz != null)
                    _buzz.volume = 0f;
                return false;
            }

            var any = false;
            for (var i = 0; i < count; i++)
            {
                var bee = _bees[i];
                var age = sinceHit - _beesAfterHit - PrankCinematicPlan.LaunchDelay(i, count, _beeStagger);
                if (age < 0f)
                    continue;

                if (!bee.gameObject.activeSelf)
                    bee.gameObject.SetActive(true);
                any = true;

                // A fixed lane per bee (golden-angle phases): the swarm looks busy, and is the same on every peer.
                var phase = i * 2.39996f;
                var lane = Fraction(i * 0.618034f);
                var speed = (1.7f + (i % 3) * 0.4f) * (i % 2 == 0 ? 1f : -1f);
                var radius = Mathf.Lerp(_beeOrbit.x, _beeOrbit.y, lane);
                var angle = phase + now * speed;
                var height = Mathf.Sin(now * 2.3f + phase) * 0.12f + (Fraction(i * 0.37f) - 0.4f) * 0.2f;
                var jitter = new Vector3(Mathf.PerlinNoise(now * 3f, phase) - 0.5f, Mathf.PerlinNoise(phase, now * 3f) - 0.5f,
                    Mathf.PerlinNoise(now * 3f + 7f, phase) - 0.5f) * 0.12f;
                var circling = face + new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius) + jitter;

                var k = Mathf.SmoothStep(0f, 1f, age / _beeTravelSeconds);
                var position = Vector3.Lerp(_beeStart[i], circling, k) + Vector3.up * PrankCinematicPlan.Arc(k, 0.3f);
                var size = _beeSize * Mathf.Clamp01(age / 0.15f);
                if (leave > 0f)
                {
                    // Flying off: up and out, each its own way, shrinking into the distance.
                    var outward = new Vector3(Mathf.Cos(phase), 0f, Mathf.Sin(phase));
                    position += (outward * 3f + Vector3.up * 2f) * (leave * leave);
                    size *= 1f - leave;
                }

                var velocity = position - _beePrevious[i];
                _beePrevious[i] = position;
                var rotation = velocity.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(velocity, Vector3.up) : bee.rotation;
                bee.SetPositionAndRotation(position, rotation);
                bee.localScale = new Vector3(size, size, size);

                var flap = Mathf.Sin(now * 70f + phase) * 55f;
                _wingsLeft[i].localRotation = Quaternion.Euler(0f, 0f, 20f + flap);
                _wingsRight[i].localRotation = Quaternion.Euler(0f, 0f, -20f - flap);
            }

            if (_buzz != null)
            {
                _buzz.transform.position = face;
                _buzz.volume = any ? _buzzVolume * (leave > 0f ? 1f - leave : 1f) : 0f;
            }

            return any || sinceHit < _beesAfterHit + _beeStagger;
        }

        private static float Fraction(float value) => value - Mathf.Floor(value);

        // Built once, on the first honey prank: blobs, drips, bees, the buzz. Never per frame.
        private void BuildShow()
        {
            if (_showRoot != null)
                return;

            _showRoot = new GameObject("MielYAbejas").transform;
            _showRoot.SetParent(transform, false);
            _sphere = PrimitiveMesh(PrimitiveType.Sphere);
            _quad = PrimitiveMesh(PrimitiveType.Quad);

            var honey = _honeyMaterial != null ? _honeyMaterial : (_ownHoney = RuntimeMaterial(new Color(1f, 0.6f, 0.08f), 0.95f));
            _blobs = new Transform[Blobs.Length];
            _blobAnchor = new Vector3[Blobs.Length];
            for (var i = 0; i < _blobs.Length; i++)
                _blobs[i] = Part("Miel", _showRoot, _sphere, honey, Vector3.zero, Vector3.zero);
            _drips = new Transform[Drips.Length];
            _dripAnchor = new Vector3[Drips.Length];
            for (var i = 0; i < _drips.Length; i++)
                _drips[i] = Part("Gota", _showRoot, _sphere, honey, Vector3.zero, Vector3.zero);

            var body = _beeBodyMaterial != null ? _beeBodyMaterial : (_ownBody = RuntimeMaterial(new Color(1f, 0.78f, 0.1f), 0.4f));
            var stripe = _beeStripeMaterial != null ? _beeStripeMaterial : (_ownStripe = RuntimeMaterial(new Color(0.08f, 0.06f, 0.05f), 0.3f));
            var wing = _beeWingMaterial != null ? _beeWingMaterial : (_ownWing = RuntimeMaterial(new Color(0.85f, 0.93f, 1f), 0.8f));
            _jet = new Transform[_jetDrops];
            for (var i = 0; i < _jet.Length; i++)
            {
                _jet[i] = Part("Chorro", _showRoot, _sphere, honey, Vector3.zero, Vector3.zero);
                _jet[i].gameObject.SetActive(false);
            }
            _splash = new Transform[_splashDrops];
            _splashVelocity = new Vector3[_splashDrops];
            for (var i = 0; i < _splash.Length; i++)
            {
                _splash[i] = Part("Salpicadura", _showRoot, _sphere, honey, Vector3.zero, Vector3.zero);
                _splash[i].gameObject.SetActive(false);
            }

            _bees = new Transform[_beeCount];
            _wingsLeft = new Transform[_beeCount];
            _wingsRight = new Transform[_beeCount];
            _beePrevious = new Vector3[_beeCount];
            _beeStart = new Vector3[_beeCount];
            for (var i = 0; i < _beeCount; i++)
            {
                var bee = new GameObject("Abeja").transform;
                bee.SetParent(_showRoot, false);
                bee.gameObject.SetActive(false);
                // About 7 cm long, nose along +Z: a fat yellow body, two dark bands, a dark head, two wings on top.
                Part("Cuerpo", bee, _sphere, body, Vector3.zero, new Vector3(0.045f, 0.042f, 0.07f));
                Part("Raya", bee, _sphere, stripe, new Vector3(0f, 0f, 0.008f), new Vector3(0.047f, 0.044f, 0.012f));
                Part("Raya", bee, _sphere, stripe, new Vector3(0f, 0f, -0.015f), new Vector3(0.044f, 0.041f, 0.011f));
                Part("Cabeza", bee, _sphere, stripe, new Vector3(0f, 0.004f, 0.038f), new Vector3(0.026f, 0.026f, 0.026f));
                _wingsLeft[i] = Wing(bee, wing, -1f);
                _wingsRight[i] = Wing(bee, wing, 1f);
                _bees[i] = bee;
            }

            if (_buzzLoop != null)
            {
                _buzz = new GameObject("Zumbido").AddComponent<AudioSource>();
                _buzz.transform.SetParent(_showRoot, false);
                _buzz.clip = _buzzLoop;
                _buzz.loop = true;
                _buzz.playOnAwake = false;
                _buzz.spatialBlend = 1f;
                _buzz.minDistance = 1.5f;
                _buzz.maxDistance = 25f;
                _buzz.volume = 0f;
            }

            _showRoot.gameObject.SetActive(false);
        }

        // A wing hinged at the bee's back: the pivot sits at the root, the quad reaches out to the side.
        private Transform Wing(Transform bee, Material material, float side)
        {
            var hinge = new GameObject("Ala").transform;
            hinge.SetParent(bee, false);
            hinge.localPosition = new Vector3(side * 0.008f, 0.02f, 0.006f);
            var blade = Part("Hoja", hinge, _quad, material, new Vector3(side * 0.024f, 0f, 0f), new Vector3(0.05f, 0.03f, 1f));
            blade.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return hinge;
        }

        private static Transform Part(string partName, Transform parent, Mesh mesh, Material material, Vector3 position, Vector3 scale)
        {
            var go = new GameObject(partName);
            var part = go.transform;
            part.SetParent(parent, false);
            part.localPosition = position;
            part.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return part;
        }

        // The built-in primitive's mesh, without keeping the primitive (or its collider) around.
        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(go);
            return mesh;
        }

        private static Material RuntimeMaterial(Color color, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = "Cine_" + color };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Cull", 0f); // Both sides: the wings are single quads.
            return material;
        }

        private void DestroyShowAssets()
        {
            if (_ownHoney != null)
                Destroy(_ownHoney);
            if (_ownBody != null)
                Destroy(_ownBody);
            if (_ownStripe != null)
                Destroy(_ownStripe);
            if (_ownWing != null)
                Destroy(_ownWing);
        }
    }
}
