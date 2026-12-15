using System.Collections.Generic;
using BetterTogether.Player;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// V2 camper animations, keyed from scratch (no Mixamo underneath), Looney Tunes style: strong key poses, anticipation the
    /// opposite way, accents that snap in a couple of frames, holds long enough to read (the take hangs; he stays in the air
    /// until he notices), squash and stretch on contacts, and a tantrum that grows with every prank (Berrinche1 → 2 → Final).
    /// The flow they are made for (the bot camper): walk to the engine, lift it, carry it to the table, fetch the oil and the
    /// tools, repair (oil in the face if the gnomes pranked it: take + tantrum, then he walks angry), carry the engine to the car,
    /// start it (exhaust plugged: explosion and the final tantrum on the floor, end of the match).
    /// Every number that shapes a clip is in this file: keys are frames at 24 fps; muscle values are Unity humanoid muscle space.
    /// Run the menu again after a change: clips, mask and controller are rewritten in place (GUIDs kept).
    /// </summary>
    public static partial class CampistaV2AnimationBuilder
    {
        [MenuItem("GnoMore/V2/Campista/V2: Generar animaciones del campista")]
        public static void BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(OutputFolder.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/_Project/Models/V2/CampistaFinal", "AnimacionesV2");

            var clips = new Dictionary<string, AnimationClip>();
            var speeds = new Dictionary<string, float>();
            using (var rig = OpenRig())
            {
                foreach (var spec in Specs())
                {
                    var clip = Build(rig, spec, out var speed);
                    clips[spec.Name] = Save(clip, "CampistaV2_" + spec.Name);
                    if (spec.Locomotion)
                        speeds[spec.Name] = speed;
                }
            }

            var s = new Speeds
            {
                Walk = speeds["Caminar"], Angry = speeds["CaminarEnojado"], Furious = speeds["CaminarFurioso"],
                Run = speeds["Correr"], Carry = speeds["CaminarCargando"],
            };
            BuildController(clips, s);
            AssetDatabase.SaveAssets();
            ApplyToBot(s);
            Debug.Log($"[CampistaV2] {clips.Count} clips. Ground speeds (m/s): walk {s.Walk:0.00}, angry {s.Angry:0.00}, furious {s.Furious:0.00}, run {s.Run:0.00}, carry {s.Carry:0.00}");
        }

        // ---------------------------------------------------------------- base poses

        /// <summary>Standing: the hunched old man, a little more eager (chest ahead), hands half open.</summary>
        private static P St() => new P().Lean(0.08f).Head(0.3f).Fist(Left, 0.3f).Fist(Right, 0.3f);

        /// <summary>The engine in both arms: leaning back against the weight, knees bent and wide, shoulders up with the strain.</summary>
        private static P Heavy() => new P().Lean(-0.22f).Crouch(0.28f).Wide(0.12f).Shoulders(0.35f)
            .Arms(-0.22f, 0.72f, -0.15f).Hand(Left, -0.3f).Hand(Right, -0.3f).Fists(0.75f).Head(0.18f).Jaw(0.3f);

        /// <summary>A light item (oil can, tools) held out in the right hand like a trophy.</summary>
        private static P Light() => St().Arm(Right, 0.05f, 0.6f, -0.55f).Fist(Right, 0.85f).Hand(Right, 0f);

        /// <summary>Proud: chest out, chin up, hands on the hips.</summary>
        private static P Proud() => new P().Lean(-0.2f).Head(0.22f).Arms(-0.28f, -0.35f, -0.75f).Hand(Left, 0.3f).Hand(Right, 0.3f).Fists(0.6f);

        /// <summary>Angry stand: fists, shoulders up, leaning in.</summary>
        private static P Fuming() => St().Fists(1f).Shoulders(0.45f).Lean(0.2f).Arms(-0.35f, 0.25f, -0.7f).Head(-0.15f);

        /// <summary>Working at the table with the wrench (phase 0..1 of a two-crank loop).</summary>
        private static P Repair(float ph) => St().Lean(0.38f + 0.06f * Wave(ph * 4f), 0f, 0.1f * Wave(ph * 2f)).Crouch(0.1f)
            .Arm(Left, -0.08f, 0.62f, 0.05f).Fist(Left, 0.8f)
            .Arm(Right, -0.05f + 0.22f * Wave(ph * 2f), 0.62f + 0.16f * Wave(ph * 2f, 0.25f), -0.2f + 0.45f * Wave(ph * 2f, 0.5f)).Fist(Right, 1f)
            .Head(-0.15f + 0.06f * Wave(ph * 4f, 0.2f), 0.12f * Wave(ph), 0f).Sq(0.03f * Wave(ph * 4f));

        // ---------------------------------------------------------------- locomotion

        /// <summary>
        /// One leg over its own stride (p 0..1: stance 0..0.5, swing 0.5..1). reach = how far the thigh swings each way, lift = how
        /// high the knee comes up in the swing, slam = how much the foot falls late and fast (stomps), point = toes pointed in the air.
        /// </summary>
        private static void Stride(P pose, int side, float p, float reach, float lift, float slam, float point)
        {
            float thigh, knee, foot;
            if (p < 0.5f)
            {
                var u = p / 0.5f;
                thigh = 0.34f + reach * (1f - 2f * u);
                knee = 1f - 0.12f * Mathf.Sin(u * Mathf.PI) * 0.5f;
                foot = 0.26f + 0.22f * (1f - u) * (1f - u) - 0.35f * Mathf.Pow(u, 4f);
            }
            else
            {
                var s = (p - 0.5f) / 0.5f;
                // Stomps hang the knee up and drop late: time warped toward the end.
                var w = Mathf.Lerp(s, s < 0.7f ? s / 0.7f * 0.85f : 0.85f + (s - 0.7f) / 0.3f * 0.15f, slam);
                var arc = Mathf.Sin(w * Mathf.PI);
                thigh = 0.34f - reach + 2f * reach * (w * w * (3f - 2f * w)) + lift * 1.6f * arc;
                knee = 1f - (0.35f + lift * 1.6f) * Mathf.Pow(arc, 0.8f);
                foot = 0.26f - point * arc + 0.15f * w * w;
            }

            pose.Leg(side, thigh, Mathf.Clamp(knee, -1f, 1f), foot);
        }

        /// <summary>Walk family: four steps a loop, each a little different (the erratic, slightly crazy gait).</summary>
        private static Spec Walk(string name, float length, float reach, float lift, float slam, float lean, float armSwing,
            float squash, bool angry, bool furious)
        {
            // Per-step amplitude: two normal, one too big, one small. Rule of three with a hiccup.
            var steps = new[] { 1f, 0.8f, 1.3f, 0.9f };
            return Cycle(name, length, ph =>
            {
                var step = Mathf.Min(3, (int)(ph * 4f));
                var amp = steps[step];
                var pose = St().Lean(lean, 0.07f * Wave(ph * 2f, 0.25f), -0.16f * Wave(ph * 2f, 0.25f));
                Stride(pose, Left, Mathf.Repeat(ph * 2f, 1f), reach * amp, lift * amp, slam, angry ? 0.25f : 0.5f);
                Stride(pose, Right, Mathf.Repeat(ph * 2f + 0.5f, 1f), reach * amp, lift * amp, slam, angry ? 0.25f : 0.5f);
                // Arms opposite to the legs; at the extremes they fly up (zany) or pump bent (angry).
                var c = Mathf.Cos(ph * 2f * Mathf.PI * 2f);
                if (!angry)
                {
                    // In this rig an arm comes forward by rising (Down-Up), and goes back with Front-Back.
                    pose.Arm(Right, -0.45f + 0.55f * Mathf.Max(0f, c) + 0.1f * Mathf.Abs(c), 0.2f + armSwing * c, -0.05f - 0.3f * Mathf.Abs(c));
                    pose.Arm(Left, -0.45f + 0.55f * Mathf.Max(0f, -c) + 0.1f * Mathf.Abs(c), 0.2f - armSwing * c, -0.05f - 0.3f * Mathf.Abs(c));
                    pose.Hand(Right, 0.1f - 0.45f * Mathf.Cos((ph * 2f - 0.08f) * Mathf.PI * 2f));
                    pose.Hand(Left, 0.1f + 0.45f * Mathf.Cos((ph * 2f - 0.08f) * Mathf.PI * 2f));
                    pose.Splays(0.55f);
                    // Head bob after the step, and a sudden suspicious glance on the big step.
                    var glance = Bump(ph, 0.5f, 0.56f, 0.7f, 0.76f);
                    pose.Head(0.12f + 0.16f * Wave(ph * 4f, -0.12f), 0.2f * glance, 0.8f * glance);
                }
                else if (!furious)
                {
                    pose.Shoulders(0.3f);
                    pose.Arm(Right, -0.4f + 0.4f * Mathf.Max(0f, c), 0.2f + armSwing * c, -0.65f);
                    pose.Arm(Left, -0.4f + 0.4f * Mathf.Max(0f, -c), 0.2f - armSwing * c, -0.65f);
                    pose.Fists(1f);
                    pose.Head(-0.25f + 0.08f * Wave(ph * 4f, -0.1f));
                }
                else
                {
                    // Furious: punches the air over his head on the big steps, head shaking, mouth open (yelling).
                    pose.Shoulders(0.5f);
                    var up = Mathf.Max(0f, c);
                    var down = Mathf.Max(0f, -c);
                    pose.Arm(Right, -0.3f + 1.15f * up, 0.25f + 0.3f * up - armSwing * down, -0.6f + 1.4f * up);
                    pose.Arm(Left, -0.3f + 1.15f * down, 0.25f + 0.3f * down - armSwing * up, -0.6f + 1.4f * down);
                    pose.Fists(1f);
                    pose.Head(-0.1f, 0f, 0.28f * Wave(ph * 8f)).Jaw(0.55f);
                }

                // Squash on each contact (4 a loop), stretch at the passing position.
                var contact = Mathf.Cos(ph * 4f * Mathf.PI * 2f);
                pose.Sq(-squash * Mathf.Pow(Mathf.Max(0f, contact), 6f) * amp + squash * 0.35f * Mathf.Pow(Mathf.Max(0f, -contact), 2f));
                // Cartoon bounce: the body springs up at every passing position (a little hop on the big step).
                return pose.Up(squash * 0.5f * amp * Mathf.Pow(Mathf.Max(0f, -contact), 1.5f));
            }, locomotion: true);
        }

        /// <summary>0 outside [a, d], 1 inside [b, c], smooth ramps between.</summary>
        private static float Bump(float x, float a, float b, float c, float d)
        {
            if (x <= a || x >= d)
                return 0f;
            if (x < b)
                return Mathf.SmoothStep(0f, 1f, (x - a) / (b - a));
            if (x > c)
                return Mathf.SmoothStep(1f, 0f, (x - c) / (d - c));
            return 1f;
        }

        private static IEnumerable<Spec> Specs()
        {
            // ---- Locomotion (in place, loops). Cycle length = four steps. Cadence: about 2.2 steps/s walking and 4 running at
            // speed 1 (the runtime plays them at most 1.4x faster), with longer strides so the big model covers ground.
            yield return Walk("Caminar", 1.8f, reach: 0.5f, lift: 0.62f, slam: 0f, lean: 0.14f, armSwing: 0.75f, squash: 0.09f, angry: false, furious: false);
            yield return Walk("CaminarEnojado", 1.65f, reach: 0.52f, lift: 0.7f, slam: 0.9f, lean: 0.32f, armSwing: 0.55f, squash: 0.15f, angry: true, furious: false);
            yield return Walk("CaminarFurioso", 1.45f, reach: 0.55f, lift: 0.85f, slam: 1f, lean: 0.4f, armSwing: 0.5f, squash: 0.2f, angry: true, furious: true);

            // Cartoon dash: leaning far ahead, knees wheeling, both feet off the ground between steps, elbows pumping.
            yield return Cycle("Correr", 1f, ph =>
            {
                var pose = St().Lean(0.45f, 0f, -0.12f * Wave(ph * 2f, 0.25f)).Head(0.28f).Jaw(0.35f).Fists(0.9f);
                Stride(pose, Left, Mathf.Repeat(ph * 2f, 1f), 0.62f, 0.9f, 0f, 0.4f);
                Stride(pose, Right, Mathf.Repeat(ph * 2f + 0.5f, 1f), 0.62f, 0.9f, 0f, 0.4f);
                var c = Mathf.Cos(ph * 2f * Mathf.PI * 2f);
                pose.Arm(Right, -0.35f + 0.5f * Mathf.Max(0f, c), 0.25f + 0.7f * c, -0.75f).Arm(Left, -0.35f + 0.5f * Mathf.Max(0f, -c), 0.25f - 0.7f * c, -0.75f);
                var flight = Mathf.Max(0f, Mathf.Sin(ph * 4f * Mathf.PI * 2f - 0.6f));
                return pose.Up(0.06f * flight).Sq(0.08f * flight - 0.06f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ph * 4f * Mathf.PI * 2f)), 6f));
            }, locomotion: true);

            // Heavy waddle with the engine: short wide steps, the body rolling side to side, arms trembling.
            yield return Cycle("CaminarCargando", 1.2f, ph =>
            {
                var pose = Heavy().Lean(0f, 0.2f * Wave(ph * 2f, 0.25f), 0f);
                Stride(pose, Left, Mathf.Repeat(ph * 2f, 1f), 0.3f, 0.25f, 0f, 0.15f);
                Stride(pose, Right, Mathf.Repeat(ph * 2f + 0.5f, 1f), 0.3f, 0.25f, 0f, 0.15f);
                pose.Crouch(0.2f).Wide(0.12f).Head(0.04f * Wave(ph * 4f), 0.15f * Wave(ph * 2f, 0.25f));
                return pose.Sq(-0.06f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ph * 4f * Mathf.PI * 2f)), 6f));
            }, locomotion: true).Shake(0f, 27f, 0.04f, 13f, "Left Arm Down-Up", "Right Arm Down-Up", "Head Nod Down-Up");

            yield return Cycle("CargandoQuieto", 1f, ph => Heavy().Lean(0.04f * Wave(ph)).Head(0.05f * Wave(ph, 0.3f)).Sq(0.025f * Wave(ph * 2f)), plant: true)
                .Shake(0f, 24f, 0.05f, 12f, "Left Arm Down-Up", "Right Arm Down-Up", "Left Lower Leg Stretch", "Right Lower Leg Stretch", "Head Turn Left-Right");

            yield return Cycle("SostenerLigero", 1f, ph => Light().Arm(Right, 0.05f + 0.06f * Wave(ph), 0.6f, -0.55f + 0.08f * Wave(ph, 0.2f)), plant: true);

            // ---- Idles.
            // Zany: snaps his head left and right, sure somebody is there, then rubs his hands plotting. Breathing on top.
            yield return Keys("Idle", true,
                K(0, St()),
                K(10, St().Lean(0.05f, 0f, 0.15f).Head(0.05f, 0.12f, 0.6f).Splays(0.4f), E.Snap),
                K(24, St().Lean(0.05f, 0f, 0.17f).Head(0.05f, 0.15f, 0.62f).Splays(0.4f)),
                K(27, St().Lean(0.05f, 0f, -0.15f).Head(0.1f, -0.15f, -0.6f).Splays(0.4f), E.Snap),
                K(40, St().Lean(0.05f, 0f, -0.17f).Head(0.1f, -0.15f, -0.62f).Splays(0.4f)),
                K(47, St().Lean(0.28f).Head(-0.08f).Arms(-0.25f, 0.55f, -0.8f).Splays(0.3f).Sq(-0.03f)),
                K(62, St().Lean(0.3f).Head(-0.08f, 0.1f).Arms(-0.25f, 0.55f, -0.8f).Splays(0.3f).Sq(-0.03f)),
                K(72, St()))
                .Shake(47, 62, 0.12f, 5f, "Left Forearm Stretch", "Right Forearm Stretch")
                .Breath(72, 0.06f, 2);

            // Angry: fists, glaring, shoulders heaving, the right foot tapping.
            yield return Cycle("IdleEnojado", 2f, ph =>
            {
                var tap = Mathf.Pow(Mathf.Max(0f, Wave(ph * 4f)), 2f);
                return Fuming().Lean(0.05f * Wave(ph * 2f)).Shoulders(0.4f + 0.15f * Wave(ph * 2f))
                    .Leg(Right, 0.38f, 0.95f, 0.26f + 0.45f * tap).Sq(0.03f * Wave(ph * 2f));
            }, plant: true);

            // Furious: shaking all over, fists at the chest, stamping every second.
            yield return Cycle("IdleFurioso", 1.5f, ph =>
            {
                var stamp = Bump(ph, 0.6f, 0.75f, 0.78f, 0.84f);
                return Fuming().Shoulders(0.6f).Arms(-0.1f, 0.5f, -0.9f).Jaw(0.2f).Leg(Right, 0.34f + 0.6f * stamp, 1f - 0.9f * stamp, 0.26f)
                    .Sq(-0.1f * Bump(ph, 0.82f, 0.85f, 0.88f, 0.95f));
            }, plant: true).Shake(0f, 36f, 0.05f, 11f, "Spine Twist Left-Right", "Left Arm Down-Up", "Right Arm Down-Up", "Head Turn Left-Right", "Head Nod Down-Up");

            // ---- Actions.
            // Skid to a stop: front heel planted and toes up, leaning back, arms windmilling; wobbles forward and settles.
            yield return Keys(nameof(CampistaAccion.Frenar), false,
                K(0, St().Lean(0.25f)),
                K(3, St().Lean(-0.4f).Leg(Left, 0.95f, 1f, 0.65f).Leg(Right, 0.2f, -0.3f, 0.4f).Arms(0.45f, 0.8f, 0.4f).Splays(1f).Head(0.25f).Sq(-0.06f), E.Snap),
                K(11, St().Lean(-0.45f).Leg(Left, 0.95f, 1f, 0.65f).Leg(Right, 0.22f, -0.3f, 0.4f).Arms(0.5f, 0.8f, 0.4f).Splays(1f).Head(0.28f).Sq(-0.04f)),
                K(15, St().Lean(0.22f).Arms(0.1f, 0.6f, 0f).Splays(0.6f).Sq(0.05f), E.Over),
                K(19, St()))
                .Shake(3, 13, 0.3f, 6f, "Left Arm Down-Up", "Right Arm Down-Up");

            // Kick (he stops first): the leg drawn far back with the body folded over it, then the snap, a held follow-through
            // with the kicking leg straight up, and back down with a little hop.
            yield return Keys(nameof(CampistaAccion.Patada), false,
                K(0, St()),
                K(5, St().Lean(0.32f).Crouch(0.25f).Leg(Right, -0.45f, -0.3f, 0f).Arm(Right, 0.3f, -0.5f, -0.2f).Arm(Left, 0.35f, 0.6f, -0.3f).Fists(1f).Head(-0.1f).Sq(-0.08f)),
                K(6, St().Lean(0.34f).Crouch(0.27f).Leg(Right, -0.5f, -0.3f, 0f).Arm(Right, 0.32f, -0.55f, -0.2f).Arm(Left, 0.35f, 0.6f, -0.3f).Fists(1f).Head(-0.12f).Sq(-0.09f), E.Linear),
                K(8, St().Lean(-0.45f).Leg(Right, 1.05f, 1f, -0.6f).Leg(Left, 0.25f, 0.85f, 0.3f).Arm(Right, 0.5f, -0.6f, 0.6f).Arm(Left, 0.55f, 0.9f, 0.5f).Splays(1f).Head(0.35f).Jaw(0.6f).Sq(0.12f), E.Snap),
                K(17, St().Lean(-0.48f).Leg(Right, 1f, 1f, -0.55f).Leg(Left, 0.25f, 0.85f, 0.3f).Arm(Right, 0.5f, -0.6f, 0.6f).Arm(Left, 0.55f, 0.9f, 0.5f).Splays(1f).Head(0.38f).Jaw(0.6f).Sq(0.08f), E.Linear),
                K(22, St().Lean(0.1f).Leg(Right, 0.6f, 0.2f, 0.1f).Arms(-0.3f, 0.3f, -0.3f).Sq(-0.05f)),
                K(26, St().Sq(0.06f).Up(0.09f), E.Over),
                K(28, St().Sq(-0.05f), E.Slow),
                K(32, St()));

            // Grab something light: rubs his hands, dives for it with a leg out behind, snatches it and holds it up like a prize.
            yield return Keys(nameof(CampistaAccion.Agarrar), false,
                K(0, St()),
                K(4, St().Lean(-0.1f).Head(0.12f).Arms(-0.2f, 0.5f, -0.8f).Splays(0.4f)),
                K(9, St().Lean(0.75f).Crouch(0.2f).Arm(Right, -0.25f, 0.85f, 0.9f).Arm(Left, 0.25f, -0.45f, 0.3f).Leg(Left, 0.05f, 0.9f, 0.2f).Head(0.15f).Splay(Right, 1f)),
                K(11, St().Lean(0.75f).Crouch(0.22f).Arm(Right, -0.27f, 0.85f, 0.85f).Arm(Left, 0.25f, -0.45f, 0.3f).Leg(Left, 0.05f, 0.9f, 0.2f).Head(0.15f).Fist(Right, 1f).Sq(-0.04f), E.Snap),
                K(15, St().Lean(-0.2f).Arm(Right, 0.7f, 0.55f, 0.6f).Fist(Right, 1f).Head(0.3f).Sq(0.1f), E.Snap),
                K(22, Light(), E.Over));

            // Put a light thing down: places it, lets go with a flourish, dusts his hands, hands on the hips.
            yield return Keys(nameof(CampistaAccion.Dejar), false,
                K(0, Light()),
                K(5, St().Lean(0.45f).Arm(Right, -0.1f, 0.9f, 0.7f).Fist(Right, 1f).Head(-0.1f)),
                K(7, St().Lean(0.45f).Arm(Right, -0.08f, 0.9f, 0.75f).Splay(Right, 1f).Head(-0.05f), E.Snap),
                K(11, St().Arms(-0.2f, 0.6f, -0.7f)),
                K(15, St().Arms(-0.2f, 0.62f, -0.7f)),
                K(22, Proud(), E.Over))
                .Shake(11, 15, 0.2f, 8f, "Left Forearm Stretch", "Right Forearm Stretch");

            // Lift the engine: spits on his hands, squats, strains (nothing moves, he shakes), then it pops up and he wobbles
            // back and forth under the weight before he finds his balance.
            yield return Keys(nameof(CampistaAccion.AgarrarPesado), false,
                K(0, St()),
                K(5, St().Lean(0.12f).Arms(-0.1f, 0.55f, -0.9f).Splays(0.6f).Head(-0.25f)),
                K(9, St().Lean(0.1f).Arms(-0.12f, 0.55f, -0.85f).Splays(0.6f).Head(0.05f)),
                K(14, St().Crouch(0.75f).Lean(0.55f).Wide(0.15f).Arms(-0.45f, 0.75f, 0.7f).Fists(0.8f).Head(0.2f).Sq(-0.1f)),
                K(26, St().Crouch(0.72f).Lean(0.5f).Wide(0.15f).Arms(-0.43f, 0.75f, 0.7f).Fists(1f).Head(0.3f).Jaw(-0.3f).Sq(-0.12f)),
                K(29, Heavy().Lean(-0.4f).Up(0.04f).Sq(0.12f), E.Snap),
                K(34, Heavy().Lean(0.12f).Sq(-0.05f)),
                K(39, Heavy().Lean(-0.3f)),
                K(46, Heavy(), E.Over))
                .Shake(9, 13, 0.18f, 7f, "Left Forearm Stretch", "Right Forearm Stretch")
                .Shake(15, 27, 0.06f, 14f, "Spine Front-Back", "Left Arm Down-Up", "Right Arm Down-Up", "Head Turn Left-Right", "Left Lower Leg Stretch", "Right Lower Leg Stretch");

            // Put the engine down: staggers forward, THUMP, straightens up holding his back, wipes his brow.
            yield return Keys(nameof(CampistaAccion.DejarPesado), false,
                K(0, Heavy()),
                K(6, Heavy().Lean(0.48f).Arms(-0.3f, 0.82f, 0.4f)),
                K(9, St().Lean(0.55f).Crouch(0.25f).Arms(-0.45f, 0.8f, 0.6f).Splays(1f).Sq(-0.1f), E.Slow),
                K(13, St().Lean(-0.35f).Arms(-0.3f, -0.5f, -0.9f).Head(0.3f).Jaw(0.5f), E.Snap),
                K(20, St().Lean(-0.38f).Arms(-0.3f, -0.52f, -0.9f).Head(0.32f).Jaw(0.45f)),
                K(27, St().Arm(Right, 0.55f, 0.7f, -0.95f).Head(0.12f)),
                K(34, St()))
                .Shake(13, 20, 0.05f, 10f, "Spine Front-Back", "Head Nod Down-Up");

            // Photo: crouches into a sneaky stance with the camera at his face, holds, FLASH (recoil), lowers it with a grin.
            yield return Keys(nameof(CampistaAccion.Foto), false,
                K(0, St()),
                K(5, St().Crouch(0.25f).Wide(0.1f).Lean(0.2f).Arms(-0.05f, 0.6f, -0.85f).Head(-0.05f)),
                K(8, St().Crouch(0.27f).Wide(0.1f).Lean(0.24f).Arms(-0.05f, 0.62f, -0.85f).Head(-0.08f).Sq(-0.04f)),
                K(18, St().Crouch(0.3f).Wide(0.1f).Lean(0.32f).Arms(-0.03f, 0.64f, -0.85f).Head(-0.1f, 0.15f).Sq(-0.04f)),
                K(20, St().Crouch(0.1f).Wide(0.1f).Lean(-0.15f).Arms(0.2f, 0.55f, -0.7f).Head(0.2f).Splays(0.8f).Sq(0.1f).Up(0.07f), E.Snap),
                K(23, St().Crouch(0.1f).Wide(0.1f).Lean(-0.17f).Arms(0.22f, 0.55f, -0.7f).Head(0.22f).Splays(0.8f).Sq(0.08f)),
                K(28, St().Arms(-0.3f, 0.4f, -0.5f).Head(0.15f).Lean(-0.1f)),
                K(36, St()));

            // Pour the oil: can over the engine, his other hand on the hip, glug glug, satisfied nod.
            yield return Keys(nameof(CampistaAccion.EcharAceite), false,
                K(0, Light()),
                K(5, St().Lean(0.25f).Arm(Right, 0.2f, 0.75f, 0.2f).Fist(Right, 1f).Arm(Left, -0.35f, -0.3f, -0.75f).Head(-0.1f)),
                K(10, St().Lean(0.28f).Arm(Right, 0.2f, 0.75f, 0.2f).Hand(Right, -0.85f, 0.04f, -0.4f).Fist(Right, 1f).Arm(Left, -0.35f, -0.3f, -0.75f).Head(-0.15f, 0.2f)),
                K(30, St().Lean(0.3f).Arm(Right, 0.25f, 0.75f, 0.2f).Hand(Right, -0.9f, 0.04f, -0.45f).Fist(Right, 1f).Arm(Left, -0.35f, -0.3f, -0.75f).Head(-0.15f, 0.22f)),
                K(34, St().Lean(0.1f).Arm(Right, 0.1f, 0.65f, 0f).Fist(Right, 1f).Arm(Left, -0.35f, -0.3f, -0.75f).Head(0.15f)),
                K(40, Light()))
                .Shake(10, 30, 0.05f, 4f, "Right Arm Down-Up", "Head Nod Down-Up");

            // Repair loop at the table: two cranks of the wrench a second, the whole body bouncing with them.
            yield return Cycle(nameof(CampistaAccion.Reparar), 1f, Repair, plant: true);

            // Oil in the face (the first prank): peers in closer... SPLASH, thrown back and frozen (the hold is the gag), the head
            // drops slowly, frantic wiping, then the fists close (his tantrum follows).
            yield return Keys(nameof(CampistaAccion.ChorroEnCara), false,
                K(0, Repair(0f)),
                K(5, St().Lean(0.6f).Head(-0.25f).Arms(-0.1f, 0.6f, -0.2f).Sq(-0.03f)),
                K(8, St().Lean(0.62f).Head(-0.27f).Arms(-0.1f, 0.6f, -0.2f).Sq(-0.03f)),
                K(10, St().Lean(-0.55f).Head(0.8f).Arms(0.85f, -0.3f, 0.7f).Splays(1f).Jaw(0.8f).Sq(0.15f).Up(0.12f), E.Snap),
                K(12, St().Lean(-0.6f).Head(0.82f).Arms(0.87f, -0.32f, 0.7f).Splays(1f).Jaw(0.8f).Sq(0.12f), E.Linear),
                K(30, St().Lean(-0.6f).Head(0.82f).Arms(0.85f, -0.32f, 0.7f).Splays(1f).Jaw(0.8f).Sq(0.12f)),
                K(36, St().Lean(0.05f).Head(-0.25f).Arms(-0.6f, 0.1f, 0.2f).Sq(-0.05f)),
                K(40, St().Lean(0.06f).Head(-0.28f).Arms(-0.6f, 0.1f, 0.2f).Sq(-0.05f)),
                K(42, St().Arms(0.25f, 0.65f, -0.95f).Head(-0.1f).Splays(0.6f), E.Snap),
                K(54, St().Arms(0.25f, 0.65f, -0.95f).Head(-0.1f).Splays(0.6f)),
                K(60, Fuming().Shoulders(0.55f).Sq(-0.05f), E.Over))
                .Shake(12, 30, 0.03f, 16f, "Left Arm Down-Up", "Right Arm Down-Up", "Head Nod Down-Up")
                .Shake(42, 54, 0.35f, 6f, "Left Arm Down-Up", "Right Arm Down-Up", "Head Turn Left-Right");

            // Tantrum 1: three stomps (the third the biggest), fists shaking at the sky, arms crossed and head turned away. Huff.
            yield return Keys(nameof(CampistaAccion.Berrinche1), false,
                K(0, Fuming()),
                K(4, Fuming().Crouch(0.2f).Shoulders(0.55f).Arms(-0.2f, 0.3f, -0.9f).Head(-0.3f).Sq(-0.06f)),
                K(8, Fuming().Leg(Right, 0.95f, -0.4f, 0.1f).Arms(0.3f, 0.4f, -0.9f).Sq(0.05f), E.Snap),
                K(10, Fuming().Crouch(0.15f).Arms(-0.5f, 0.1f, -0.6f).Sq(-0.12f), E.Slow),
                K(13, Fuming()),
                K(16, Fuming().Leg(Left, 0.95f, -0.4f, 0.1f).Arms(0.3f, 0.4f, -0.9f).Sq(0.05f), E.Snap),
                K(18, Fuming().Crouch(0.15f).Arms(-0.5f, 0.1f, -0.6f).Sq(-0.12f), E.Slow),
                K(21, Fuming()),
                K(24, Fuming().Leg(Right, 1.1f, -0.6f, 0.1f).Arms(0.45f, 0.4f, -0.9f).Head(0.2f).Sq(0.08f), E.Snap),
                K(26, Fuming().Crouch(0.25f).Arms(-0.55f, 0.1f, -0.6f).Head(-0.35f).Sq(-0.18f), E.Slow),
                K(29, Fuming()),
                K(34, St().Fists(1f).Arms(0.85f, 0.2f, 0.3f).Head(0.45f).Jaw(0.8f).Lean(-0.2f), E.Over),
                K(42, St().Fists(1f).Arms(0.87f, 0.2f, 0.3f).Head(0.47f).Jaw(0.8f).Lean(-0.22f)),
                K(48, St().Arm(Left, -0.15f, 0.75f, -0.95f).Arm(Right, -0.1f, 0.8f, -0.95f).Head(0.15f, 0.15f, 0.35f).Lean(-0.1f).Fists(0.5f), E.Over))
                .Shake(34, 42, 0.2f, 7f, "Left Arm Down-Up", "Right Arm Down-Up", "Head Turn Left-Right");

            // Tantrum 2: three jumps in place (the third the highest), pulls at his own head, a last stomp.
            yield return Keys(nameof(CampistaAccion.Berrinche2), false,
                K(0, Fuming()),
                K(4, Fuming().Crouch(0.4f).Arms(-0.5f, -0.2f, -0.4f).Sq(-0.12f)),
                K(8, Tuck(Fuming()).Arms(0.9f, 0.1f, 0.2f).Head(0.4f).Jaw(0.9f).Up(0.3f).Sq(0.12f), E.Snap),
                K(11, Tuck(Fuming()).Arms(0.9f, 0.1f, 0.2f).Head(0.42f).Jaw(0.9f).Up(0.32f).Sq(0.08f)),
                K(14, Fuming().Crouch(0.35f).Arms(-0.1f, 0.4f, -0.8f).Sq(-0.15f), E.Slow),
                K(17, Tuck(Fuming()).Arms(0.85f, 0.3f, 0.2f).Head(0.35f).Jaw(0.9f).Up(0.25f).Sq(0.1f), E.Snap),
                K(20, Fuming().Crouch(0.35f).Arms(-0.1f, 0.4f, -0.8f).Sq(-0.15f), E.Slow),
                K(23, Tuck(Fuming()).Arms(1f, 0f, 0.5f).Splays(1f).Head(0.5f).Jaw(1f).Up(0.38f).Sq(0.14f), E.Snap),
                K(27, Fuming().Crouch(0.4f).Arms(-0.1f, 0.4f, -0.8f).Sq(-0.18f), E.Slow),
                K(32, Fuming().Crouch(0.15f).Arms(0.62f, 0.32f, -1f).Splays(0.6f).Head(-0.3f), E.Snap),
                K(48, Fuming().Crouch(0.15f).Arms(0.62f, 0.32f, -1f).Splays(0.6f).Head(-0.32f)),
                K(52, Fuming().Leg(Right, 1f, -0.5f, 0.1f).Sq(0.06f), E.Snap),
                K(54, Fuming().Crouch(0.2f).Sq(-0.16f), E.Slow),
                K(60, Fuming()))
                .Shake(32, 48, 0.15f, 7f, "Left Arm Down-Up", "Right Arm Down-Up", "Head Turn Left-Right", "Head Tilt Left-Right");

            // Start the car: leans in and turns the key, the car sputters and he shakes with it, listens... it starts!
            // Victory hop, hip wiggle. (If the exhaust was plugged the explosion cuts in from here.)
            yield return Keys(nameof(CampistaAccion.Arrancar), false,
                K(0, St()),
                K(4, St().Lean(0.35f).Arm(Right, 0f, 0.75f, 0.3f).Arm(Left, -0.3f, 0.5f, -0.4f).Head(-0.1f)),
                K(8, St().Lean(0.36f).Arm(Right, 0f, 0.75f, 0.3f).Hand(Right, 0.1f, 0.04f, -0.6f).Arm(Left, -0.3f, 0.5f, -0.4f).Head(-0.1f).Sq(-0.03f), E.Snap),
                K(20, St().Lean(0.36f).Arm(Right, 0f, 0.75f, 0.3f).Hand(Right, 0.1f, 0.04f, -0.6f).Arm(Left, -0.3f, 0.5f, -0.4f).Head(-0.1f)),
                K(24, St().Lean(-0.1f).Head(0.1f, 0.25f).Arm(Left, 0.3f, 0.2f, -0.95f).Splay(Left, 0.6f)),
                K(28, St().Lean(-0.12f).Head(0.12f, 0.28f).Arm(Left, 0.3f, 0.2f, -0.95f).Splay(Left, 0.6f)),
                K(31, Proud().Arm(Right, 0.85f, 0.4f, 0.9f).Fist(Right, 1f).Head(0.3f).Jaw(0.6f).Sq(0.1f).Up(0.12f), E.Over),
                K(35, Proud().Arm(Right, 0.8f, 0.4f, 0.9f).Fist(Right, 1f).Sq(-0.06f), E.Slow),
                K(39, Proud().Lean(0f, 0.22f)),
                K(43, Proud().Lean(0f, -0.22f)),
                K(48, Proud()))
                .Shake(12, 20, 0.07f, 9f, "Spine Front-Back", "Head Nod Down-Up", "Right Arm Down-Up");

            // Explosion: blown into the air as a starfish, hangs there until he looks down, falls on his backside, dazed head
            // circles, then pops up on his feet, furious.
            yield return Keys(nameof(CampistaAccion.Explosion), false,
                K(0, Proud()),
                K(2, Starfish().Tilt(-25f).Up(0.7f).Sq(0.25f), E.Snap),
                K(8, Starfish().Tilt(-28f).Up(0.8f).Sq(0.12f)),
                K(11, Starfish().Tilt(-28f).Head(-0.9f).Up(0.8f).Sq(0.08f), E.Snap),
                K(15, Starfish().Tilt(-28f).Head(-0.9f).Up(0.8f).Sq(0.08f)),
                K(20, Sitting().Sq(-0.2f), E.Slow),
                K(24, Sitting().Up(0.05f).Sq(0.05f)),
                K(27, Sitting()),
                K(42, Sitting().Head(-0.05f)),
                K(46, Fuming().Sq(0.1f), E.Over),
                K(52, Fuming().Shoulders(0.55f)))
                .Shake(27, 42, 0.35f, 1.6f, "Head Turn Left-Right", "Head Tilt Left-Right");

            // Final tantrum (his limit): a long gathering crouch, a huge starfish jump with a hang, landing stomp, a second jump,
            // and he throws himself on his back. The floor loop (BerrincheSuelo) follows and never ends.
            yield return Keys(nameof(CampistaAccion.BerrincheFinal), false,
                K(0, Fuming()),
                K(6, Fuming().Crouch(0.55f).Lean(0.4f).Arms(-0.6f, -0.5f, -0.3f).Head(-0.4f).Sq(-0.18f), E.Slow),
                K(9, Starfish().Lean(-0.1f).Up(0.55f).Sq(0.2f), E.Snap),
                K(15, Starfish().Lean(-0.12f).Up(0.6f).Sq(0.12f)),
                K(19, Fuming().Crouch(0.45f).Arms(-0.2f, 0.4f, -0.9f).Sq(-0.2f), E.Slow),
                K(22, Tuck(Fuming()).Arms(0.8f, 0.6f, -0.2f).Head(0.4f).Jaw(1f).Up(0.3f).Sq(0.1f), E.Snap),
                K(26, Fuming().Crouch(0.4f).Sq(-0.15f), E.Slow),
                K(30, Floor(0f).Tilt(-55f).Up(0.3f).Sq(0.1f), E.Snap),
                K(36, Floor(0f).Sq(-0.12f), E.Slow),
                K(40, Floor(0f).Up(0.06f).Sq(0.05f)),
                K(44, Floor(0f)),
                K(48, Floor(0f)));

            yield return Cycle(nameof(CampistaAccion.BerrincheSuelo), 1f, Floor, plant: true);
        }

        /// <summary>In the air with the legs tucked.</summary>
        private static P Tuck(P p) => p.Leg(Left, 0.95f, -0.45f, -0.2f).Leg(Right, 0.95f, -0.45f, -0.2f).Loose();

        /// <summary>Blown up: arms and legs spread, head back, mouth open.</summary>
        private static P Starfish() => new P().Lean(-0.35f).Leg(Left, 0.15f, 1f, -0.5f, 0.85f).Leg(Right, 0.7f, 0.25f, -0.3f, 0.6f)
            .Arms(0.95f, -0.1f, 0.9f).Splays(1f).Head(0.5f).Jaw(1f).Loose();

        /// <summary>On his backside after the blast, legs out in front, hands on the ground behind.</summary>
        private static P Sitting() => new P().Tilt(-18f).Lean(0.15f).Leg(Left, 1f, 0.6f, 0.4f, 0.35f).Leg(Right, 1f, 0.7f, 0.5f, 0.4f)
            .Arms(-0.45f, -0.45f, 0.6f).Splays(0.8f).Head(-0.15f).Loose();

        /// <summary>The toddler tantrum on his back (phase 0..1): legs kicking, fists pounding the floor, head shaking, wailing.</summary>
        private static P Floor(float ph)
        {
            var p = new P().Tilt(-90f, 8f * Wave(ph * 2f)).Loose().Jaw(0.85f).Fists(1f)
                .Head(0.15f, 0f, 0.5f * Wave(ph * 4f));
            p.Leg(Left, 0.85f + 0.35f * Wave(ph * 2f), 0.2f + 0.6f * Wave(ph * 2f, 0.25f), 0f);
            p.Leg(Right, 0.85f + 0.35f * Wave(ph * 2f, 0.5f), 0.2f + 0.6f * Wave(ph * 2f, 0.75f), 0f);
            p.Arm(Left, 0.05f, -0.25f + 0.5f * Mathf.Max(0f, Wave(ph * 2f)), -0.3f);
            p.Arm(Right, 0.05f, -0.25f + 0.5f * Mathf.Max(0f, Wave(ph * 2f, 0.5f)), -0.3f);
            return p.Sq(0.04f * Wave(ph * 4f));
        }

        /// <summary>Breathing on a keyed loop: the chest rises and falls <paramref name="cycles"/> times.</summary>
        private static Spec Breath(this Spec spec, float lengthFrames, float amount, int cycles)
        {
            var length = lengthFrames / Fps;
            spec.Mods.Add((t, p) =>
            {
                var w = Mathf.Sin(t / length * cycles * Mathf.PI * 2f);
                p["Chest Front-Back"] -= w * amount;
                p["Left Shoulder Down-Up"] += w * amount;
                p["Right Shoulder Down-Up"] += w * amount;
            });
            return spec;
        }
    }
}
