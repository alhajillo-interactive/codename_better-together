using System.Collections.Generic;
using BetterTogether.Bot;
using BetterTogether.Interaction;
using BetterTogether.Player;
using BetterTogether.Repair;
using UnityEngine;

namespace BetterTogether.Cinematics
{
    /// <summary>
    /// The prank cinematic's clean frame (Bryan, 2026-12-17: "ten cuidado con la cámara y con los otros elementos que están en el
    /// juego"). Local presentation only; everything hidden here is shown again when the camera is back (or if the cinematic is cut
    /// short), exactly as it was.
    /// <list type="bullet">
    /// <item>Angles: each shot's angle is chosen once, at its start, among nearby angles on the same side, the first with nothing solid
    /// between him and the camera (characters and loose props don't count: they are hidden or small). If none is free the camera
    /// comes in front of the nearest blocker, once, so it never pumps in and out during a shot.</item>
    /// <item>Blends between shots only happen when the camera's path is clear; otherwise the shot change dips to black.</item>
    /// <item>The HUD: every canvas (HUD, medallions, mission notices, prompts) is turned off, and swept again a few times a second
    /// in case one turns on meanwhile; the mission beacon, his rage bar and the local aim arc are hidden too.</item>
    /// <item>Characters: a gnome or player that comes between the camera and him, or right in front of the lens, is hidden for the rest
    /// of the cinematic (no flicker). The local gnome's own body (normally hidden for the first person) is shown, so it is not
    /// a floating shadow if it is in the shot.</item>
    /// </list>
    /// </summary>
    public sealed partial class PrankCinematic
    {
        [Header("Clean frame")]
        [Tooltip("Layers that count as solid between him and the camera (walls, the bench, the car, trees).")]
        [SerializeField] private LayerMask _blockers = Physics.DefaultRaycastLayers;
        [Tooltip("Radius (m) of the camera when checking for blockers.")]
        [SerializeField, Min(0.01f)] private float _cameraRadius = 0.2f;
        [Tooltip("Closest (m) the camera comes to him when every angle is blocked.")]
        [SerializeField, Min(0.2f)] private float _minRoom = 0.6f;
        [Tooltip("A character closer than this (m) to the line between the camera and him is hidden for the rest of the cinematic.")]
        [SerializeField, Min(0f)] private float _occluderRadius = 0.55f;
        [Tooltip("A character closer than this (m) to the camera is hidden for the rest of the cinematic.")]
        [SerializeField, Min(0f)] private float _occluderNear = 1.2f;
        [Tooltip("Hide the HUD (every canvas but the cinematic's own), the mission beacon, his rage bar and the aim arc.")]
        [SerializeField] private bool _hideHud = true;

        private const float StageSweepSeconds = 0.4f;

        private readonly List<Canvas> _hiddenCanvases = new();
        private readonly List<GameObject> _hiddenObjects = new();
        private readonly List<Renderer> _hiddenRenderers = new();
        private readonly List<Occluder> _occluders = new();
        private readonly RaycastHit[] _castHits = new RaycastHit[16];
        private LocalPlayerView _localView;
        private bool _localBodyWasVisible;
        private float _nextSweep;
        private bool _staged;
        private Transform _camper;

        private struct Occluder
        {
            public Transform Root;
            public Renderer[] Renderers;
            public bool Hidden;
        }

        // At the start: off with the HUD and the world markers, and the characters that may step into the shot are listed.
        private void HideStage(CampistaBot camper)
        {
            RestoreStage();
            _staged = true;
            _camper = camper.transform;

            if (_hideHud)
            {
                SweepCanvases();
                var beacons = FindObjectsByType<MissionBeacon>(FindObjectsSortMode.None);
                for (var i = 0; i < beacons.Length; i++)
                {
                    if (beacons[i] != null && beacons[i].gameObject.activeSelf)
                    {
                        beacons[i].gameObject.SetActive(false);
                        _hiddenObjects.Add(beacons[i].gameObject);
                    }
                }

                // His rage bar over his head (CampistaRageView's "BarraFuria") and the local aim arc and target.
                var bar = camper.transform.Find("BarraFuria");
                if (bar != null)
                    HideRenderers(bar.GetComponentsInChildren<Renderer>(true));
                if (ThrowAim.Instance != null)
                    HideRenderers(ThrowAim.Instance.GetComponentsInChildren<Renderer>(true));
            }

            // The local gnome's body is hidden for the first person (a shadow only): show it while the camera is away.
            var local = PlayerCharacter.Local;
            _localView = local != null ? local.GetComponent<LocalPlayerView>() : null;
            if (_localView != null)
            {
                _localBodyWasVisible = _localView.BodyVisible;
                _localView.SetBodyVisible(true);
            }

            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character == null || IsCamper(character.transform))
                    continue;
                _occluders.Add(new Occluder { Root = character.transform, Renderers = character.GetComponentsInChildren<Renderer>(false) });
            }

            _nextSweep = StageSweepSeconds;
        }

        // Every frame of the shots: hides a character that came into the way, and sweeps the canvases now and then.
        private void UpdateStage(float t, CampistaBot camper, Transform head)
        {
            if (_hideHud && t >= _nextSweep)
            {
                _nextSweep = t + StageSweepSeconds;
                SweepCanvases();
            }

            var view = Camera.main;
            if (view == null || camper == null)
                return;

            var lens = view.transform.position;
            var face = FacePointNow(camper, head);
            var chest = camper.transform.position + Vector3.up * 0.9f;
            for (var i = 0; i < _occluders.Count; i++)
            {
                var occluder = _occluders[i];
                if (occluder.Hidden || occluder.Root == null)
                    continue;

                // Gnomes are small: the middle of the body is about half a metre up.
                var body = occluder.Root.position + Vector3.up * 0.45f;
                var inTheWay = (body - lens).sqrMagnitude < _occluderNear * _occluderNear
                               || Between(lens, face, body, _occluderRadius) || Between(lens, chest, body, _occluderRadius);
                if (!inTheWay)
                    continue;

                occluder.Hidden = true;
                _occluders[i] = occluder;
                HideRenderers(occluder.Renderers);
            }
        }

        // Everything back as it was.
        private void RestoreStage()
        {
            if (!_staged)
                return;
            _staged = false;

            for (var i = 0; i < _hiddenCanvases.Count; i++)
                if (_hiddenCanvases[i] != null)
                    _hiddenCanvases[i].enabled = true;
            for (var i = 0; i < _hiddenObjects.Count; i++)
                if (_hiddenObjects[i] != null)
                    _hiddenObjects[i].SetActive(true);
            for (var i = 0; i < _hiddenRenderers.Count; i++)
                if (_hiddenRenderers[i] != null)
                    _hiddenRenderers[i].forceRenderingOff = false;
            _hiddenCanvases.Clear();
            _hiddenObjects.Clear();
            _hiddenRenderers.Clear();
            _occluders.Clear();

            if (_localView != null)
                _localView.SetBodyVisible(_localBodyWasVisible);
            _localView = null;
        }

        // Every canvas that is on, except the cinematic's own (a few times a second during the shots: a notice may pop up).
        private void SweepCanvases()
        {
            var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            for (var i = 0; i < canvases.Length; i++)
            {
                var canvas = canvases[i];
                if (canvas == null || !canvas.enabled || canvas.transform.IsChildOf(transform))
                    continue;
                canvas.enabled = false;
                _hiddenCanvases.Add(canvas);
            }
        }

        private void HideRenderers(Renderer[] renderers)
        {
            if (renderers == null)
                return;
            for (var i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null || renderer.forceRenderingOff)
                    continue;
                renderer.forceRenderingOff = true;
                _hiddenRenderers.Add(renderer);
            }
        }

        // Part of him, or what he is part of (his colliders, what he holds, the object he lives on).
        private bool IsCamper(Transform other) =>
            _camper != null && other != null && (other.IsChildOf(_camper) || _camper.IsChildOf(other));

        // Whether a point is within radius of the segment from the lens to the subject (not right at the subject: he is the shot).
        private static bool Between(Vector3 lens, Vector3 subject, Vector3 point, float radius)
        {
            var line = subject - lens;
            var length = line.magnitude;
            if (length < 1e-3f)
                return false;
            var along = Vector3.Dot(point - lens, line / length);
            if (along < 0.1f || along > length - 0.4f)
                return false;
            var closest = lens + line / length * along;
            return (point - closest).sqrMagnitude < radius * radius;
        }

        /// <summary>
        /// The direction (flat, from him) of a shot <paramref name="yaw"/> degrees around him from <paramref name="facing"/>: the
        /// first of the nearby angles with nothing solid in the way, else the one with the most room. <paramref name="room"/> is how far
        /// the camera can go (the wanted distance when the way is clear).
        /// </summary>
        private Vector3 ChooseDirection(Vector3 subject, Vector3 facing, float yaw, float distance, float height, CampistaBot camper,
            out float room)
        {
            var best = facing;
            var bestRoom = -1f;
            for (var i = 0; i < YawTries.Length; i++)
            {
                var direction = Quaternion.AngleAxis(yaw + YawTries[i], Vector3.up) * facing;
                var camera = subject + direction * distance + Vector3.up * height;
                var free = FreeDistance(subject, camera, camper);
                var wanted = (camera - subject).magnitude;
                if (free >= wanted - 1e-3f)
                {
                    room = distance;
                    return direction;
                }

                // How much of the flat distance is free (the height scales with it).
                var share = wanted > 1e-3f ? free / wanted : 0f;
                if (share * distance > bestRoom)
                {
                    bestRoom = share * distance;
                    best = direction;
                }
            }

            room = Mathf.Max(_minRoom, bestRoom - _cameraRadius);
            return best;
        }

        // Whether the camera can travel in a straight line from a to b (a blend between two shots) without passing through anything.
        private bool PathClear(Vector3 a, Vector3 b, CampistaBot camper) => FreeDistance(a, b, camper) >= (b - a).magnitude - 1e-3f;

        // How far from `from` towards `to` the camera's sphere goes before touching something solid. Characters, his own colliders,
        // triggers and loose props (non-kinematic bodies) don't count.
        private float FreeDistance(Vector3 from, Vector3 to, CampistaBot camper)
        {
            var ray = to - from;
            var length = ray.magnitude;
            if (length < 1e-3f)
                return 0f;

            var count = Physics.SphereCastNonAlloc(from, _cameraRadius, ray / length, _castHits, length, _blockers,
                QueryTriggerInteraction.Ignore);
            var free = length;
            for (var i = 0; i < count; i++)
            {
                var hit = _castHits[i];
                // A cast that starts inside a collider reports it at distance 0: that is him (or what he holds), not a wall.
                if (hit.distance <= 0f || hit.collider == null || hit.distance >= free)
                    continue;
                if (IsCamper(hit.collider.transform))
                    continue;
                if (hit.collider.GetComponentInParent<PlayerCharacter>() != null)
                    continue;
                var body = hit.rigidbody;
                if (body != null && !body.isKinematic)
                    continue;
                free = hit.distance;
            }

            return free;
        }
    }
}
