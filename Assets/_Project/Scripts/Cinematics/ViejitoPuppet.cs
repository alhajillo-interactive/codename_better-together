using UnityEngine;

namespace BetterTogether.Cinematics
{
    /// <summary>Poses of the provisional old-man puppet. Every pose is procedural (sines and springs), no Animator.</summary>
    public enum PuppetPose { Idle, Drive, ReadMap, Flail, Starfish, Lying, Walk, Throw, FixGlasses, LookAround, Sit, Phone, PhoneUp, Menace, Rage }

    /// <summary>
    /// Provisional puppet of the new camper (the old man with huge glasses) for the Alturas intro. Rigid parts (torso, head,
    /// arms, legs, glasses, mouth, phone) posed by code every frame from <see cref="Tick"/>, which the director calls with its
    /// own clock so slow motion slows the puppet too. Presentation only: no physics, no network.
    /// </summary>
    public class ViejitoPuppet : MonoBehaviour
    {
        [Tooltip("Torso, pivot at the hips.")]
        [SerializeField] private Transform _torso;
        [Tooltip("Head, pivot at the neck.")]
        [SerializeField] private Transform _head;
        [Tooltip("Right index finger, pivot at the knuckle (child of the right arm); it twitches alone while he lies face down.")]
        [SerializeField] private Transform _finger;
        [Tooltip("Left arm, pivot at the shoulder (hangs along -Y).")]
        [SerializeField] private Transform _armLeft;
        [Tooltip("Right arm, pivot at the shoulder (hangs along -Y).")]
        [SerializeField] private Transform _armRight;
        [Tooltip("Left leg, pivot at the hip (hangs along -Y).")]
        [SerializeField] private Transform _legLeft;
        [Tooltip("Right leg, pivot at the hip (hangs along -Y).")]
        [SerializeField] private Transform _legRight;
        [Tooltip("The huge glasses (child of the head).")]
        [SerializeField] private Transform _glasses;
        [Tooltip("Mouth disc (child of the head), scaled open and shut.")]
        [SerializeField] private Transform _mouth;
        [Tooltip("Phone in the right hand, shown only in the phone pose.")]
        [SerializeField] private Transform _phone;
        [Tooltip("Forward hunch of the torso at rest (degrees).")]
        [SerializeField] private float _hunch = 18f;

        private Vector3 _torsoPosition, _glassesPosition, _mouthScale;
        private Quaternion _glassesRotation;
        private float _t;
        private float _crooked;

        /// <summary>Current pose; the director changes it.</summary>
        public PuppetPose Pose { get; set; } = PuppetPose.Idle;

        /// <summary>Head transform, for cameras to look at.</summary>
        public Transform Head => _head;

        /// <summary>World position of the right hand (where thrown things leave from).</summary>
        public Vector3 Hand => _armRight != null ? _armRight.TransformPoint(new Vector3(0f, -0.63f, 0f)) : transform.position;

        /// <summary>Height of the hips over the feet (where he sits).</summary>
        public float HipHeight => _legLeft != null ? _legLeft.localPosition.y : 0.8f;

        /// <summary>0 = glasses straight, 1 = knocked crooked; eased back by the director.</summary>
        public float Crooked { get => _crooked; set => _crooked = Mathf.Clamp01(value); }

        /// <summary>How far the glasses jump off his nose (m, the cartoon take); 0 = on the nose. Set by the director.</summary>
        public float GlassesLift { get; set; }

        /// <summary>Glasses tossed off the head (shot 44): head-local offset (m) and extra rotation (euler). Set by the director.</summary>
        public Vector3 GlassesToss { get; set; }
        public Vector3 GlassesSpin { get; set; }

        private bool _initialised;

        private void Awake() => Init();

        // Lazy, because Timeline previews the puppet in edit mode, where Awake never ran.
        private void Init()
        {
            if (_initialised)
                return;
            _initialised = true;
            _torsoPosition = _torso.localPosition;
            _glassesPosition = _glasses.localPosition;
            _glassesRotation = _glasses.localRotation;
            _mouthScale = _mouth.localScale;
            if (Application.isPlaying)
                _phone.gameObject.SetActive(false);
        }

        /// <summary>Poses the puppet at an absolute time of a pose (the intro Timeline scrubs it, so it must not accumulate).</summary>
        public void Evaluate(PuppetPose pose, float time)
        {
            Init();
            Pose = pose;
            _t = time;
            Tick(0f);
        }

        /// <summary>Hides the legs (while he drives, his lower half is inside the cab).</summary>
        public void ShowLegs(bool show)
        {
            _legLeft.gameObject.SetActive(show);
            _legRight.gameObject.SetActive(show);
        }

        /// <summary>Advances the puppet by <paramref name="dt"/> seconds of cinematic time and poses it.</summary>
        public void Tick(float dt)
        {
            _t += dt;
            var t = _t;
            Vector3 armL = default, armR = default, legL = default, legR = default, torso = new(_hunch, 0f, 0f), head = default;
            var mouth = 0.2f;
            var bob = 0f;
            var glassesJitter = 0f;
            var fingerCurl = 0f;

            switch (Pose)
            {
                case PuppetPose.Idle:
                    torso.x += Mathf.Sin(t * 1.6f) * 2f;
                    head = new Vector3(Mathf.Sin(t * 0.9f) * 4f, Mathf.Sin(t * 0.5f) * 10f, 0f);
                    armL = new Vector3(0f, 0f, -6f);
                    armR = new Vector3(0f, 0f, 6f);
                    break;
                case PuppetPose.Drive:
                    // Left fist out of the window shaking at the forest, right hand on the wheel, screaming.
                    armL = new Vector3(-40f + Mathf.Sin(t * 9f) * 25f, 0f, -125f + Mathf.Sin(t * 15f) * 22f);
                    armR = new Vector3(-75f + Mathf.Sin(t * 23f) * 6f, 0f, 8f);
                    head = new Vector3(-12f, Mathf.Sin(t * 17f) * 14f, Mathf.Sin(t * 11f) * 8f);
                    torso = new Vector3(_hunch + Mathf.Sin(t * 13f) * 4f, 0f, Mathf.Sin(t * 7f) * 5f);
                    mouth = 0.8f + Mathf.Sin(t * 20f) * 0.2f;
                    glassesJitter = 1f;
                    break;
                case PuppetPose.ReadMap:
                    // Leaning out of the window, nose to the map stuck on the windshield, tracing the route with a finger.
                    armL = new Vector3(-95f + Mathf.Sin(t * 3f) * 8f, 0f, -60f + Mathf.Sin(t * 5f) * 10f);
                    armR = new Vector3(-75f, 0f, 8f);
                    head = new Vector3(18f + Mathf.Sin(t * 2.3f) * 6f, -35f + Mathf.Sin(t * 1.3f) * 12f, 0f);
                    torso = new Vector3(_hunch + 6f, -10f, 0f);
                    mouth = 0.25f + Mathf.Max(0f, Mathf.Sin(t * 9f)) * 0.25f;
                    break;
                case PuppetPose.Flail:
                    armL = new Vector3(t * 900f, 0f, -40f);
                    armR = new Vector3(-t * 900f + 90f, 0f, 40f);
                    legL = new Vector3(Mathf.Sin(t * 18f) * 60f, 0f, -12f);
                    legR = new Vector3(-Mathf.Sin(t * 18f) * 60f, 0f, 12f);
                    head = new Vector3(-20f, Mathf.Sin(t * 9f) * 25f, 0f);
                    mouth = 1.2f;
                    glassesJitter = 1.5f;
                    break;
                case PuppetPose.Starfish:
                    armL = new Vector3(0f, 0f, -150f + Mathf.Sin(t * 30f) * 10f);
                    armR = new Vector3(0f, 0f, 150f - Mathf.Sin(t * 30f) * 10f);
                    legL = new Vector3(0f, 0f, -35f);
                    legR = new Vector3(0f, 0f, 35f);
                    torso = Vector3.zero;
                    mouth = 1.3f;
                    break;
                case PuppetPose.Menace:
                    // C5.B: backlit silhouette in the doorway (shot 41): deep hunch, small head pushed forward and down, one fist raised
                    // high with the cane, the other arm out wide like a claw. Legs apart so the stance reads wide.
                    torso = new Vector3(_hunch + 34f + Mathf.Sin(t * 3f) * 2f, 0f, 0f);
                    head = new Vector3(-30f, Mathf.Sin(t * 2f) * 4f, 0f);
                    armR = new Vector3(0f, 0f, 150f + Mathf.Sin(t * 7f) * 7f);
                    armL = new Vector3(-25f, 0f, -62f + Mathf.Sin(t * 5f) * 6f);
                    legL = new Vector3(0f, 0f, -22f);
                    legR = new Vector3(0f, 0f, 22f);
                    mouth = 0.9f;
                    break;
                case PuppetPose.Rage:
                {
                    // C13.B (shot 54): both fists snap up in front of his face in about 2 frames, then tremble at 12 Hz (+-3 degrees),
                    // head down, brows low, teeth bared. Seated: the legs are hidden by the caller.
                    var raise = Mathf.Clamp01(t / 0.033f);
                    var shake = Mathf.Sin(t * Mathf.PI * 2f * 12f) * 3f;
                    armL = new Vector3(Mathf.Lerp(-30f, -112f, raise) + shake, 0f, Mathf.Lerp(-14f, -16f, raise) + shake);
                    armR = new Vector3(Mathf.Lerp(-30f, -108f, raise) - shake, 0f, Mathf.Lerp(14f, 16f, raise) - shake);
                    head = new Vector3(Mathf.Lerp(0f, 12f, raise), shake * 0.8f, 0f);
                    torso = new Vector3(Mathf.Lerp(-8f, -2f, raise) + shake * 0.3f, 0f, 0f);
                    mouth = 0.7f;
                    break;
                }
                case PuppetPose.Lying:
                    // Face down, arms flung over the head, a twitch now and then.
                    var twitch = Mathf.Max(0f, Mathf.Sin(t * 5f)) * Mathf.Max(0f, Mathf.Sin(t * 1.7f));
                    armL = new Vector3(-165f + twitch * 15f, 0f, -20f);
                    armR = new Vector3(-170f, 0f, 25f + twitch * 10f);
                    legL = new Vector3(twitch * 20f, 0f, -8f);
                    legR = new Vector3(0f, 0f, 10f);
                    torso = Vector3.zero;
                    mouth = 0.4f;
                    // C3.C3: after the splat only one finger moves, once (clip-local 0.5-0.62 s, about 0.85 of shot 44).
                    fingerCurl = Mathf.Sin(Mathf.Clamp01((t - 0.5f) / 0.12f) * Mathf.PI) * 55f;
                    break;
                case PuppetPose.Walk:
                {
                    var step = Mathf.Sin(t * 11f);
                    legL = new Vector3(step * 34f, 0f, 0f);
                    legR = new Vector3(-step * 34f, 0f, 0f);
                    armL = new Vector3(-step * 28f, 0f, -8f);
                    armR = new Vector3(step * 28f, 0f, 8f);
                    torso.x += 6f;
                    torso.z = step * 4f;
                    bob = Mathf.Abs(step) * 0.035f;
                    head = new Vector3(4f, step * 5f, 0f);
                    break;
                }
                case PuppetPose.Throw:
                {
                    // Over-arm windmill with the right arm, the body twisting with it.
                    var swing = Mathf.Repeat(t * 2.4f, 1f);
                    armR = new Vector3(-swing * 340f, 0f, 12f);
                    armL = new Vector3(-30f, 0f, -35f);
                    torso = new Vector3(_hunch - 8f + swing * 16f, (swing - 0.5f) * 30f, 0f);
                    legL = new Vector3(-12f, 0f, -6f);
                    legR = new Vector3(10f, 0f, 6f);
                    mouth = 0.5f;
                    break;
                }
                case PuppetPose.FixGlasses:
                    armR = new Vector3(-140f, 0f, -30f);
                    armL = new Vector3(0f, 0f, -8f);
                    head = new Vector3(-6f, 0f, 0f);
                    mouth = 0.15f;
                    break;
                case PuppetPose.LookAround:
                    head = new Vector3(-4f, Mathf.Sin(t * 4.5f) * 55f, Mathf.Sin(t * 2.2f) * 10f);
                    torso = new Vector3(_hunch + 6f, Mathf.Sin(t * 4.5f) * 12f, 0f);
                    armL = new Vector3(-20f, 0f, -25f);
                    armR = new Vector3(-20f, 0f, 25f);
                    mouth = 0.3f;
                    break;
                case PuppetPose.PhoneUp:
                    // Standing, the phone held as high as the arm goes, hunting for signal; head craned up at it.
                    armR = new Vector3(-168f + Mathf.Sin(t * 3f) * 8f, 0f, 12f + Mathf.Sin(t * 5f) * 6f);
                    armL = new Vector3(-20f, 0f, -28f);
                    head = new Vector3(-28f, Mathf.Sin(t * 2.5f) * 12f, 0f);
                    torso = new Vector3(_hunch - 10f, 0f, 0f);
                    mouth = 0.35f;
                    break;
                case PuppetPose.Sit:
                case PuppetPose.Phone:
                    legL = new Vector3(-88f, 0f, -6f);
                    legR = new Vector3(-88f, 0f, 6f);
                    torso = new Vector3(-8f + Mathf.Sin(t * 1.4f) * 1.5f, 0f, 0f);
                    if (Pose == PuppetPose.Phone)
                    {
                        // The phone as far away as the arm goes: he cannot see it any closer. Head pulled back, squinting.
                        armR = new Vector3(-78f, 0f, 42f + Mathf.Sin(t * 2f) * 2f);
                        armL = new Vector3(-30f, 0f, -14f);
                        head = new Vector3(-16f, 8f, 4f);
                        mouth = 0.25f;
                    }
                    else
                    {
                        armL = new Vector3(-25f, 0f, -10f);
                        armR = new Vector3(-25f, 0f, 10f);
                    }

                    break;
            }

            _torso.localPosition = _torsoPosition + Vector3.up * bob;
            _torso.localRotation = Quaternion.Euler(torso);
            _head.localRotation = Quaternion.Euler(head);
            _armLeft.localRotation = Quaternion.Euler(armL);
            _armRight.localRotation = Quaternion.Euler(armR);
            _legLeft.localRotation = Quaternion.Euler(legL);
            _legRight.localRotation = Quaternion.Euler(legR);
            _mouth.localScale = new Vector3(_mouthScale.x * (0.8f + mouth * 0.3f), _mouthScale.y * Mathf.Max(0.12f, mouth), _mouthScale.z);

            var jitter = glassesJitter > 0f ? new Vector3(Mathf.Sin(t * 61f), Mathf.Sin(t * 47f), 0f) * 0.012f * glassesJitter : Vector3.zero;
            // Face down, the head's -Z is world up: the glasses bounce off the face and drop back (shot 44) instead of sliding sideways.
            var liftDirection = Pose == PuppetPose.Lying ? Vector3.back : Vector3.up;
            _glasses.localPosition = _glassesPosition + jitter + new Vector3(0.04f, -0.05f, 0f) * _crooked + liftDirection * GlassesLift + GlassesToss;
            if (_finger != null)
                _finger.localRotation = Quaternion.Euler(fingerCurl, 0f, 0f);
            _glasses.localRotation = _glassesRotation * Quaternion.Euler(0f, 0f, 22f * _crooked + jitter.x * 200f) * Quaternion.Euler(GlassesSpin);
            _phone.gameObject.SetActive(Pose == PuppetPose.Phone || Pose == PuppetPose.PhoneUp);
        }

#if UNITY_EDITOR
        /// <summary>Editor only: wiring from the puppet builder.</summary>
        public void Configure(Transform torso, Transform head, Transform armLeft, Transform armRight, Transform legLeft, Transform legRight,
            Transform glasses, Transform mouth, Transform phone, Transform finger = null)
        {
            _finger = finger;
            _torso = torso;
            _head = head;
            _armLeft = armLeft;
            _armRight = armRight;
            _legLeft = legLeft;
            _legRight = legRight;
            _glasses = glasses;
            _mouth = mouth;
            _phone = phone;
        }
#endif
    }
}
