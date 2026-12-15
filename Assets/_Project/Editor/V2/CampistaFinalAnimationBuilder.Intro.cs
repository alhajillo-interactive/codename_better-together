using System.Collections.Generic;
using BetterTogether.Cinematics;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// The intro's old man made of the final camper: one clip per <see cref="PuppetPose"/> (hand-keyed cartoon poses over
    /// the Mixamo idle, in the same muscle tables as the game clips) and the puppet prefab that samples them
    /// (<see cref="CampistaPuppet"/>). Idle and Walk reuse the game's own clips. Tweak a table, run the menu again: clips
    /// and prefab are rewritten in place (GUIDs kept).
    /// </summary>
    public static partial class CampistaFinalAnimationBuilder
    {
        public const string IntroPuppetPath = "Assets/_Project/Prefabs/V2/Campista_Intro.prefab";
        private const string IntroGlassesMeshPath = "Assets/_Project/Models/V2/CampistaFinal/lentes_Intro.asset";
        private const string CamperPrefabPath = "Assets/_Project/Prefabs/Camper.prefab";
        private const string IntroPhoneMeshPath = "Assets/_Project/Models/V2/CampistaFinal/Movil_Intro.asset";
        private const string PhoneMaterialPath = "Assets/_Project/Materials/V2/M2_Caravana.mat";

        private enum Hold { Standing, Seated }

        [MenuItem("GnoMore/V2/Campista/Generar poses de la intro del campista")]
        public static void BuildIntro()
        {
            _groundIdle = AssetDatabase.LoadAssetAtPath<AnimationClip>(OutputFolder + "Campista_Idle.anim");
            var walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(OutputFolder + "Campista_Caminar.anim");
            if (_groundIdle == null || walk == null)
            {
                Debug.LogError("[CampistaFinal] Genera antes las animaciones del campista final (faltan Idle o Caminar).");
                return;
            }

            var clips = new AnimationClip[System.Enum.GetValues(typeof(PuppetPose)).Length];
            clips[(int)PuppetPose.Idle] = _groundIdle;
            clips[(int)PuppetPose.Walk] = walk;
            clips[(int)PuppetPose.Drive] = Intro("Drive", 1f, true, Hold.Seated, DrivePose());
            clips[(int)PuppetPose.ReadMap] = Intro("ReadMap", 2f, true, Hold.Seated, ReadMapPose());
            clips[(int)PuppetPose.Flail] = Intro("Flail", 0.5f, true, Hold.Seated, FlailPose());
            clips[(int)PuppetPose.Starfish] = Intro("Starfish", 0.4f, true, Hold.Seated, StarfishPose());
            clips[(int)PuppetPose.Lying] = Intro("Lying", 2f, false, Hold.Seated, LyingPose());
            clips[(int)PuppetPose.Throw] = Intro("Throw", 0.42f, true, Hold.Standing, ThrowPose());
            clips[(int)PuppetPose.FixGlasses] = Intro("FixGlasses", 0.45f, false, Hold.Standing, FixGlassesPose());
            clips[(int)PuppetPose.LookAround] = Intro("LookAround", 1.4f, true, Hold.Standing, LookAroundPose());
            clips[(int)PuppetPose.Sit] = Intro("Sit", 2f, true, Hold.Seated, SitPose());
            clips[(int)PuppetPose.Phone] = Intro("Phone", 2f, true, Hold.Seated, PhonePose());
            clips[(int)PuppetPose.PhoneUp] = Intro("PhoneUp", 2f, true, Hold.Standing, PhoneUpPose());
            clips[(int)PuppetPose.Menace] = Intro("Menace", 2f, true, Hold.Standing, MenacePose());
            clips[(int)PuppetPose.Rage] = Intro("Rage", 1.5f, false, Hold.Seated, RagePose());

            BuildIntroPuppet(clips);
            AssetDatabase.SaveAssets();
            Debug.Log("[CampistaFinal] Poses de la intro y marioneta generadas en " + IntroPuppetPath);
        }

        // Standing poses keep the feet on the ground (GroundFeet); the rest keep the body centre at standing height
        // (FlatRoot): seated, airborne and lying, the director places the whole puppet.
        private static AnimationClip Intro(string pose, float duration, bool loop, Hold hold, Dictionary<string, K[]> table)
        {
            var clip = Resample(Span("reposo", 0f, duration), duration, loop, pose: table);
            clip = hold == Hold.Standing ? GroundFeet(clip) : FlatRoot(clip);
            return Write("Campista_Intro_" + pose, clip);
        }

        // ---------------------------------------------------------------- intro pose tables

        // Seated in the cab, screaming: left fist out of the window shaking at the forest, right hand on the wheel.
        private static Dictionary<string, K[]> DrivePose()
        {
            var p = SitLegs();
            p["Spine Front-Back"] = Loop(0.15f, 0.08f, 0f, 4);
            p["Spine Left-Right"] = Loop(0f, 0.1f, 0f, 3);
            p["Head Nod Down-Up"] = Loop(0.3f, 0.1f, 0f, 4);
            p["Head Turn Left-Right"] = Loop(0f, 0.35f, 0f, 5);
            p["Head Tilt Left-Right"] = Loop(0f, 0.2f, 0.3f, 3);
            p["Left Arm Down-Up"] = Loop(0.85f, 0.15f, 0f, 6);
            p["Left Shoulder Down-Up"] = Loop(0.6f, 0.3f, 0f, 6);
            p["Left Arm Front-Back"] = Constant(0.1f);
            p["Left Forearm Stretch"] = Loop(-0.4f, 0.4f, 0.25f, 6);
            Wheel(p, "Right");
            Fist(p, "Left", Constant(-1f));
            return p;
        }

        // Leaning to the windshield, nose on the map, tracing the route with a pointing finger, muttering.
        private static Dictionary<string, K[]> ReadMapPose()
        {
            var p = SitLegs();
            p["Spine Front-Back"] = Constant(0.35f);
            p["Spine Twist Left-Right"] = Constant(-0.2f);
            p["Head Nod Down-Up"] = Loop(-0.1f, 0.1f, 0f, 2);
            p["Head Turn Left-Right"] = Loop(-0.35f, 0.15f, 0f, 1);
            p["Left Arm Down-Up"] = Loop(0.25f, 0.08f, 0f, 3);
            p["Left Arm Front-Back"] = Loop(0.9f, 0.06f, 0.25f, 2);
            p["Left Forearm Stretch"] = Constant(0.6f);
            Point(p, "Left");
            Wheel(p, "Right");
            return p;
        }

        // Shot out of the cab: arms windmilling out of phase, legs pedalling the air, head whipping.
        private static Dictionary<string, K[]> FlailPose()
        {
            var p = new Dictionary<string, K[]>
            {
                ["Spine Front-Back"] = Loop(-0.2f, 0.1f, 0f, 2),
                ["Head Nod Down-Up"] = Loop(0.2f, 0.2f, 0f, 2),
                ["Head Turn Left-Right"] = Loop(0f, 0.4f, 0f, 1),
                ["Left Arm Down-Up"] = Loop(0.3f, 0.7f, 0f, 1),
                ["Right Arm Down-Up"] = Loop(0.3f, 0.7f, 0.5f, 1),
                ["Left Arm Front-Back"] = Loop(0f, 0.8f, 0.25f, 1),
                ["Right Arm Front-Back"] = Loop(0f, 0.8f, 0.75f, 1),
                ["Left Forearm Stretch"] = Loop(0.3f, 0.6f, 0.1f, 1),
                ["Right Forearm Stretch"] = Loop(0.3f, 0.6f, 0.6f, 1),
                ["Left Upper Leg Front-Back"] = Loop(0.2f, 0.5f, 0f, 1),
                ["Right Upper Leg Front-Back"] = Loop(0.2f, 0.5f, 0.5f, 1),
                ["Left Lower Leg Stretch"] = Loop(-0.2f, 0.6f, 0.25f, 1),
                ["Right Lower Leg Stretch"] = Loop(-0.2f, 0.6f, 0.75f, 1),
            };
            return p;
        }

        // A star in the air: everything straight out, the arms vibrating.
        private static Dictionary<string, K[]> StarfishPose()
        {
            var p = new Dictionary<string, K[]>
            {
                ["Spine Front-Back"] = Constant(-0.25f),
                ["Head Nod Down-Up"] = Constant(0.3f),
                ["Left Arm Down-Up"] = Loop(0.85f, 0.1f, 0f, 2),
                ["Right Arm Down-Up"] = Loop(0.85f, 0.1f, 0.5f, 2),
                ["Left Shoulder Down-Up"] = Constant(0.5f), ["Right Shoulder Down-Up"] = Constant(0.5f),
                ["Left Arm Front-Back"] = Constant(0f), ["Right Arm Front-Back"] = Constant(0f),
                ["Left Forearm Stretch"] = Constant(1f), ["Right Forearm Stretch"] = Constant(1f),
                ["Left Upper Leg In-Out"] = Constant(0.8f), ["Right Upper Leg In-Out"] = Constant(0.8f),
                ["Left Upper Leg Front-Back"] = Constant(0f), ["Right Upper Leg Front-Back"] = Constant(0f),
                ["Left Lower Leg Stretch"] = Constant(1f), ["Right Lower Leg Stretch"] = Constant(1f),
                ["Left Foot Up-Down"] = Constant(-0.5f), ["Right Foot Up-Down"] = Constant(-0.5f),
            };
            Spread(p, "Left");
            Spread(p, "Right");
            return p;
        }

        // Face down (the director lays the whole puppet), arms flung over the head; after the splat only one finger moves,
        // once (0.5-0.62 s), and a leg twitches later.
        private static Dictionary<string, K[]> LyingPose()
        {
            var p = new Dictionary<string, K[]>
            {
                // As flat as the humanoid allows (measured: spine straight, thighs swung back give ~140 degrees between
                // torso and legs; the body's own tilt is fixed by the idle base, so the rump stays a little up).
                ["Spine Front-Back"] = Constant(0f),
                ["Chest Front-Back"] = Constant(0f),
                ["Head Nod Down-Up"] = Constant(0.2f),
                // Over the head: the arm muscle only reaches 64 degrees up, the shoulder and a forward swing do the rest.
                ["Left Arm Down-Up"] = Constant(1f), ["Right Arm Down-Up"] = Constant(1f),
                ["Left Shoulder Down-Up"] = Constant(1f), ["Right Shoulder Down-Up"] = Constant(0.8f),
                ["Left Arm Front-Back"] = Constant(0.6f), ["Right Arm Front-Back"] = Constant(0.7f),
                ["Left Forearm Stretch"] = Constant(0.8f), ["Right Forearm Stretch"] = Constant(0.6f),
                ["Left Upper Leg Front-Back"] = new[] { k(0, -0.5f), k(0.6f, -0.5f), snap(0.63f, -0.2f), snap(0.67f, -0.5f), k(1, -0.5f) },
                ["Left Lower Leg Stretch"] = new[] { k(0, 0.7f), k(0.6f, 0.7f), snap(0.63f, 0.2f), snap(0.67f, 0.7f), k(1, 0.7f) },
                ["Right Upper Leg Front-Back"] = Constant(-0.5f), ["Right Lower Leg Stretch"] = Constant(1f),
                ["Left Upper Leg In-Out"] = Constant(0.25f), ["Right Upper Leg In-Out"] = Constant(0.15f),
                ["Left Foot Up-Down"] = Constant(-0.6f), ["Right Foot Up-Down"] = Constant(-0.6f),
            };
            var twitch = new[] { k(0, 1f), k(0.25f, 1f), snap(0.28f, -0.6f), snap(0.31f, 1f), k(1, 1f) };
            foreach (var joint in new[] { "1", "2", "3" })
                p["RightHand.Index." + joint + " Stretched"] = twitch;
            return p;
        }

        // Over-arm windmill with the right arm, the whole body twisting through each throw (one throw per loop).
        private static Dictionary<string, K[]> ThrowPose()
        {
            var p = new Dictionary<string, K[]>
            {
                ["Right Arm Down-Up"] = new[] { k(0, 0.2f), k(0.35f, 0.9f), snap(0.55f, 1f), snap(0.7f, 0.2f), k(1, 0.2f) },
                ["Right Arm Front-Back"] = new[] { k(0, 0.3f), k(0.35f, -0.8f), snap(0.55f, 0f), snap(0.7f, 1f), k(1, 0.3f) },
                ["Right Forearm Stretch"] = new[] { k(0, 0.2f), k(0.35f, -0.5f), snap(0.6f, 1f), k(1, 0.2f) },
                ["Right Shoulder Down-Up"] = new[] { k(0, 0f), k(0.35f, 0.8f), snap(0.55f, 1f), snap(0.75f, 0f), k(1, 0f) },
                ["Spine Twist Left-Right"] = new[] { k(0, 0f), k(0.35f, -0.5f), snap(0.7f, 0.5f), k(1, 0f) },
                ["Spine Front-Back"] = new[] { k(0, 0.1f), k(0.35f, -0.2f), snap(0.7f, 0.5f), k(1, 0.1f) },
                ["Head Nod Down-Up"] = Constant(0.2f),
                ["Left Arm Down-Up"] = Constant(0.1f),
                ["Left Arm Front-Back"] = Constant(0.5f),
                ["Left Forearm Stretch"] = Constant(0.5f),
                ["Left Upper Leg Front-Back"] = Constant(0.2f),
                ["Right Upper Leg Front-Back"] = Constant(-0.15f),
            };
            return p;
        }

        // One finger pushes the huge glasses up the nose, chin up with it.
        private static Dictionary<string, K[]> FixGlassesPose()
        {
            var p = new Dictionary<string, K[]>
            {
                ["Right Arm Down-Up"] = new[] { k(0, -0.6f), snap(0.3f, 0.3f), k(1, 0.3f) },
                ["Right Arm Front-Back"] = new[] { k(0, 0.1f), snap(0.3f, 0.7f), k(1, 0.7f) },
                ["Right Forearm Stretch"] = new[] { k(0, 0.9f), snap(0.3f, -0.95f), k(1, -0.95f) },
                ["Right Hand Down-Up"] = new[] { k(0, 0f), k(0.3f, 0.3f), snap(0.4f, -0.2f), snap(0.5f, 0.3f), k(1, 0.3f) },
                ["Head Nod Down-Up"] = new[] { k(0, 0f), k(0.3f, 0.1f), snap(0.42f, 0.3f), k(1, 0.15f) },
            };
            Point(p, "Right");
            return p;
        }

        // Blind without his glasses: the head snaps left, holds, snaps right, holds; hands groping in front.
        private static Dictionary<string, K[]> LookAroundPose()
        {
            var p = new Dictionary<string, K[]>
            {
                ["Head Turn Left-Right"] = new[] { k(0, 0.95f), k(0.42f, 0.95f), snap(0.5f, -0.95f), k(0.92f, -0.95f), snap(1, 0.95f) },
                ["Chest Twist Left-Right"] = new[] { k(0, 0.3f), k(0.46f, 0.3f), k(0.56f, -0.3f), k(0.96f, -0.3f), k(1, 0.3f) },
                ["Head Nod Down-Up"] = Constant(0.1f),
                ["Spine Front-Back"] = Constant(0.25f),
                ["Left Arm Down-Up"] = Constant(-0.3f), ["Right Arm Down-Up"] = Constant(-0.3f),
                ["Left Arm Front-Back"] = Loop(0.3f, 0.08f, 0f, 2), ["Right Arm Front-Back"] = Loop(0.3f, 0.08f, 0.5f, 2),
                ["Left Forearm Stretch"] = Constant(0.2f), ["Right Forearm Stretch"] = Constant(0.2f),
            };
            Spread(p, "Left");
            Spread(p, "Right");
            return p;
        }

        // Dropped into the director's chair: thighs level, hands on the knees, a slow breath.
        private static Dictionary<string, K[]> SitPose()
        {
            var p = SitLegs();
            p["Spine Front-Back"] = Loop(-0.1f, 0.03f, 0f, 1);
            p["Head Nod Down-Up"] = Loop(0f, 0.04f, 0.2f, 1);
            foreach (var side in new[] { "Left", "Right" })
            {
                p[side + " Arm Down-Up"] = Constant(-0.55f);
                p[side + " Arm Front-Back"] = Constant(0.35f);
                p[side + " Forearm Stretch"] = Constant(0f);
            }

            return p;
        }

        // The selfie: the phone as far away as the arm goes (he cannot see it any closer), head pulled back.
        private static Dictionary<string, K[]> PhonePose()
        {
            var p = SitPose();
            p["Spine Front-Back"] = Constant(-0.3f);
            p["Head Nod Down-Up"] = Constant(0.25f);
            p["Neck Nod Down-Up"] = Constant(0.3f);
            p["Right Arm Down-Up"] = Loop(0.45f, 0.02f, 0f, 2);
            p["Right Arm Front-Back"] = Constant(0.75f);
            p["Right Forearm Stretch"] = Constant(1f);
            p["Right Hand Down-Up"] = Constant(0.3f);
            Fist(p, "Right", Constant(-0.6f));
            return p;
        }

        // Hunting for signal: the phone as high as the arm goes, on tiptoe, craning up at it.
        private static Dictionary<string, K[]> PhoneUpPose()
        {
            var p = new Dictionary<string, K[]>
            {
                ["Right Arm Down-Up"] = Loop(0.95f, 0.05f, 0f, 2),
                ["Right Shoulder Down-Up"] = Constant(1f),
                ["Right Arm Front-Back"] = Loop(0.3f, 0.1f, 0.3f, 1),
                ["Right Forearm Stretch"] = Constant(1f),
                ["Head Nod Down-Up"] = Constant(0.7f),
                ["Neck Nod Down-Up"] = Constant(0.4f),
                ["Spine Front-Back"] = Constant(-0.25f),
                ["Spine Left-Right"] = Loop(0.15f, 0.05f, 0f, 1),
                ["Left Arm Down-Up"] = Constant(-0.4f),
                ["Left Arm Front-Back"] = Constant(-0.1f),
                ["Left Foot Up-Down"] = Constant(-0.4f), ["Right Foot Up-Down"] = Constant(-0.4f),
            };
            Fist(p, "Right", Constant(-0.6f));
            return p;
        }

        // Backlit in the doorway: deep hunch, head pushed up and forward, one fist high, the other hand a claw, legs wide.
        private static Dictionary<string, K[]> MenacePose()
        {
            var p = Crouch(Constant(0.45f));
            // The hunch lives in the lower spine; the chest straightens so the raised fist goes up, not forward.
            p["Spine Front-Back"] = Loop(0.4f, 0.03f, 0f, 2);
            p["Chest Front-Back"] = Constant(-0.1f);
            p["Head Nod Down-Up"] = Constant(0.4f);
            p["Right Arm Down-Up"] = Loop(1f, 0.04f, 0f, 2);
            p["Right Shoulder Down-Up"] = Constant(1f);
            p["Right Arm Front-Back"] = Constant(-0.35f);
            p["Right Forearm Stretch"] = Constant(0.5f);
            p["Left Arm Down-Up"] = Loop(0.05f, 0.05f, 0.3f, 2);
            p["Left Arm Front-Back"] = Constant(0.35f);
            p["Left Forearm Stretch"] = Constant(-0.4f);
            p["Left Hand Down-Up"] = Constant(0.5f);
            p["Left Upper Leg In-Out"] = Constant(0.6f);
            p["Right Upper Leg In-Out"] = Constant(0.6f);
            Fist(p, "Right", Constant(-1f));
            Fist(p, "Left", Constant(-0.3f));
            return p;
        }

        // Seated: both fists snap up in front of his face in one frame, then tremble at 12 Hz, head down.
        private static Dictionary<string, K[]> RagePose()
        {
            const float duration = 1.5f, raise = 0.033f / duration;
            var p = SitPose();
            K[] Raised(float from, float to, float amplitude) => Shake(from, to, amplitude, 12f, duration, raise);
            p["Left Arm Down-Up"] = p["Right Arm Down-Up"] = Raised(-0.55f, 0.15f, 0.04f);
            p["Left Arm Front-Back"] = p["Right Arm Front-Back"] = Raised(0.35f, 0.75f, 0.03f);
            p["Left Forearm Stretch"] = p["Right Forearm Stretch"] = Raised(0f, -0.85f, 0.03f);
            p["Head Nod Down-Up"] = Raised(0f, -0.35f, 0.03f);
            p["Spine Front-Back"] = Raised(-0.1f, 0.2f, 0.02f);
            Fist(p, "Left", Raised(0f, -1f, 0f));
            Fist(p, "Right", Raised(0f, -1f, 0f));
            return p;
        }

        // ---------------------------------------------------------------- intro pose helpers

        private static Dictionary<string, K[]> SitLegs() => new()
        {
            // Measured on this rig: thigh level at 0.6, shin plumb at 0.
            ["Left Upper Leg Front-Back"] = Constant(0.6f), ["Right Upper Leg Front-Back"] = Constant(0.6f),
            ["Left Upper Leg In-Out"] = Constant(0.2f), ["Right Upper Leg In-Out"] = Constant(0.2f),
            ["Left Lower Leg Stretch"] = Constant(0f), ["Right Lower Leg Stretch"] = Constant(0f),
            ["Left Foot Up-Down"] = Constant(0f), ["Right Foot Up-Down"] = Constant(0f),
        };

        // Hand on the steering wheel, forearm trembling with the engine.
        private static void Wheel(Dictionary<string, K[]> p, string side)
        {
            p[side + " Arm Down-Up"] = Constant(-0.2f);
            p[side + " Arm Front-Back"] = Constant(0.7f);
            p[side + " Forearm Stretch"] = Loop(-0.2f, 0.03f, 0f, 8);
            Fist(p, side, Constant(-0.7f));
        }

        private static readonly string[] Fingers = { "Index", "Middle", "Ring", "Little" };

        // Curls the four fingers (-1 = fist) and half the thumb.
        private static void Fist(Dictionary<string, K[]> p, string side, K[] curl)
        {
            foreach (var finger in Fingers)
                foreach (var joint in new[] { "1", "2", "3" })
                    p[side + "Hand." + finger + "." + joint + " Stretched"] = curl;
            var thumb = new K[curl.Length];
            for (var i = 0; i < curl.Length; i++)
                thumb[i] = new K(curl[i].T, curl[i].V * 0.5f, curl[i].E);
            p[side + "Hand.Thumb.2 Stretched"] = p[side + "Hand.Thumb.3 Stretched"] = thumb;
        }

        // A fist with the index finger out straight.
        private static void Point(Dictionary<string, K[]> p, string side)
        {
            Fist(p, side, Constant(-1f));
            foreach (var joint in new[] { "1", "2", "3" })
                p[side + "Hand.Index." + joint + " Stretched"] = Constant(1f);
        }

        // Fingers straight and fanned.
        private static void Spread(Dictionary<string, K[]> p, string side)
        {
            foreach (var finger in Fingers)
                foreach (var joint in new[] { "1", "2", "3" })
                    p[side + "Hand." + finger + "." + joint + " Stretched"] = Constant(1f);
            p[side + "Hand.Index.Spread"] = Constant(-0.8f);
            p[side + "Hand.Ring.Spread"] = Constant(0.6f);
            p[side + "Hand.Little.Spread"] = Constant(1f);
        }

        // Holds <paramref name="from"/>, cuts to <paramref name="to"/> at <paramref name="at"/> (normalized) and trembles
        // around it at <paramref name="hertz"/> until the end.
        private static K[] Shake(float from, float to, float amplitude, float hertz, float duration, float at)
        {
            var list = new List<K> { k(0, from), snap(at, to) };
            var count = Mathf.FloorToInt((1f - at) * duration * hertz * 2f);
            for (var i = 1; i <= count; i++)
                list.Add(snap(at + i / (duration * hertz * 2f), to + (i % 2 == 0 ? amplitude : -amplitude)));
            list.Add(k(1, to));
            return list.ToArray();
        }

        // ---------------------------------------------------------------- the puppet prefab

        private static void BuildIntroPuppet(AnimationClip[] clips)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var camper = AssetDatabase.LoadAssetAtPath<GameObject>(CamperPrefabPath);
            var root = new GameObject("Campista_Intro");
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                instance.name = "Mesh";
                var animator = instance.GetComponent<Animator>();
                animator.runtimeAnimatorController = null;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                CopyCamperLook(camper, instance);

                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                var glasses = BakeGlassesBone(instance, head);
                var phone = AddPhone(animator);

                // Hip height when seated (the director puts the hips at the seat): measured on the Sit clip.
                // Sampling also places the model's root: it is put back where the puppet keeps it.
                var offset = instance.transform.localPosition;
                clips[(int)PuppetPose.Sit].SampleAnimation(instance, 0f);
                instance.transform.SetLocalPositionAndRotation(offset, Quaternion.identity);
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                var hipHeight = root.transform.InverseTransformPoint(hips.position).y;
                _groundIdle.SampleAnimation(instance, 0f);
                instance.transform.SetLocalPositionAndRotation(offset, Quaternion.identity);

                // Bottle-bottom swirl on the lenses: built on the head, then moved to the glasses bone so it follows
                // them when the puppet knocks them crooked, lifts or tosses them.
                CampistaGlassesSwirl.Attach(root);
                var swirl = head != null ? head.Find(CampistaGlassesSwirl.ChildName) : null;
                if (swirl != null && glasses != null)
                    swirl.SetParent(glasses, true);

                root.AddComponent<CampistaPuppet>().Configure(animator, clips, glasses, phone, hipHeight);
                PrefabUtility.SaveAsPrefabAsset(root, IntroPuppetPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // Same scale, offset and materials as the player's camper, so the intro shows exactly the character you play.
        private static void CopyCamperLook(GameObject camper, GameObject instance)
        {
            var source = camper != null ? camper.GetComponentInChildren<Animator>(true) : null;
            if (source == null)
                return;
            instance.transform.localScale = source.transform.localScale;
            instance.transform.localPosition = new Vector3(0f, source.transform.localPosition.y, 0f);
            var materials = new Dictionary<string, Material[]>();
            foreach (var renderer in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                materials[renderer.name] = renderer.sharedMaterials;
            foreach (var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (materials.TryGetValue(renderer.name, out var shared))
                    renderer.sharedMaterials = shared;
            }
        }

        // The glasses are their own skinned mesh weighted to the head: re-skinned (as CamperGlassesSpring does at runtime) to
        // a new bone at the centre of the lenses, saved as an asset so the prefab works in edit mode (Timeline preview).
        private static Transform BakeGlassesBone(GameObject instance, Transform head)
        {
            SkinnedMeshRenderer skin = null;
            foreach (var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.name == "lentes")
                    skin = renderer;
            }

            if (skin == null || head == null)
                return null;
            var bones = skin.bones;
            var headIndex = System.Array.IndexOf(bones, head);
            var source = skin.sharedMesh;
            if (headIndex < 0 || source == null)
                return null;

            var bindposes = source.bindposes;
            var weights = source.boneWeights;
            var vertices = source.vertices;
            var headFromBind = head.localToWorldMatrix * bindposes[headIndex];
            var center = Vector3.zero;
            var count = 0;
            for (var i = 0; i < vertices.Length; i++)
            {
                if (weights[i].boneIndex0 != headIndex)
                    continue;
                center += headFromBind.MultiplyPoint3x4(vertices[i]);
                count++;
            }

            if (count == 0)
                return null;
            var bone = new GameObject("Lentes").transform;
            bone.SetParent(head, false);
            bone.position = center / count;
            bone.localRotation = Quaternion.identity;

            var newIndex = bones.Length;
            System.Array.Resize(ref bones, newIndex + 1);
            bones[newIndex] = bone;
            System.Array.Resize(ref bindposes, newIndex + 1);
            bindposes[newIndex] = bone.worldToLocalMatrix * head.localToWorldMatrix * bindposes[headIndex];
            for (var i = 0; i < weights.Length; i++)
            {
                var w = weights[i];
                if (w.boneIndex0 == headIndex) w.boneIndex0 = newIndex;
                if (w.boneIndex1 == headIndex) w.boneIndex1 = newIndex;
                if (w.boneIndex2 == headIndex) w.boneIndex2 = newIndex;
                if (w.boneIndex3 == headIndex) w.boneIndex3 = newIndex;
                weights[i] = w;
            }

            var mesh = Object.Instantiate(source);
            mesh.name = "lentes_Intro";
            mesh.boneWeights = weights;
            mesh.bindposes = bindposes;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(IntroGlassesMeshPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, IntroGlassesMeshPath);
                existing = mesh;
            }
            else
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
            }

            skin.bones = bones;
            skin.sharedMesh = existing;
            return bone;
        }

        // The oversized phone (screen on its +Y, mesh kept in its own asset), held in the right hand with the screen toward him.
        private static Transform AddPhone(Animator animator)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(IntroPhoneMeshPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(PhoneMaterialPath);

            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (mesh == null || hand == null)
                return null;
            var phone = new GameObject("Movil").transform;
            phone.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            phone.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            // Placed with the arm out front (Phone pose): in the palm, long side along the fingers, screen facing back at him.
            var middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var along = middle != null ? (middle.position - hand.position).normalized : hand.forward;
            phone.SetParent(hand, false);
            phone.position = hand.position + along * 0.07f;
            phone.rotation = Quaternion.LookRotation(along, Vector3.Cross(along, hand.right).normalized);
            phone.localScale = Vector3.one;
            var lossy = phone.lossyScale;
            phone.localScale = new Vector3(0.75f / lossy.x, 0.75f / lossy.y, 0.75f / lossy.z);
            return phone;
        }
    }
}
