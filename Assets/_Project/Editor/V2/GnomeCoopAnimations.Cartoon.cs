using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using T = BetterTogether.Player.GnomeAnimationTimings;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// The gnome's whole repertoire, in the spirit of 1930s–50s cartoons (review in Docs/v2/revision-animacion-cartoon.md):
    /// strong squash and stretch, holds before the fall, snaps instead of eases on the hits, takes with a growing head and
    /// rubber-hose arms. Also wires the complete GnomeController graph, so the controller is fully defined here.
    /// Reactions that need no network of their own (kicked take, statue freeze, skid, dash, laugh, fidget, landing weight)
    /// are fired by GnomeCartoonCues from the parameters PlayerMovement already drives.
    /// </summary>
    public static partial class GnomeCoopAnimations
    {
        // World height of the gnome in a match (m) and its speeds (PlayerMovement: walk 2, sprint 3.5).
        private const float GameHeight = 0.4f;
        private const float WalkSpeed = 2f;
        private const float RunSpeed = 3.5f;

        private static float _leg; // leg length as a fraction of the height, set per build

        // States this builder owns (created fresh on every build). The others keep their names and get new motions.
        private static readonly string[] OwnedStates =
        {
            "CaidaInicio", "AterrizajeSuave", "Arranque", "Derrape", "Impaciencia", "Carcajada", "DobleMirada", "Aupar", "Lanzar",
            "TorreBase", "TorreArriba", "LanzadoBala", "Lanzado", "DeCara", "Burla", "BurlaEspejo",
        };

        private struct Gait
        {
            public float Stride, Lift, BaseDrop, Bounce, SquashContact, SquashPass, Lean, Swing, Elbow, Roll, Yaw, Sway, HeadBob,
                HeadDelay, Head, ArmsOut, MinCycle;
            public bool ArmsBack;
        }

        private static Dictionary<string, AnimationClip> BuildRepertoire(Rig rig)
        {
            _leg = rig.LegLength / rig.Height;
            var strut = new Gait
            {
                Stride = 0.95f * _leg, Lift = 0.6f * _leg, BaseDrop = 0.1f * _leg, Bounce = 0.25f * _leg, SquashContact = 0.15f,
                SquashPass = 0.08f, Lean = 6f, Swing = 60f, Elbow = 55f, Roll = 16f, Yaw = 30f, Sway = 0.06f, HeadBob = 14f,
                HeadDelay = 0.28f, ArmsOut = 0.6f, MinCycle = 0.42f,
            };
            var scurry = new Gait
            {
                Stride = 1.4f * _leg, Lift = 0.9f * _leg, BaseDrop = 0f, Bounce = 0.2f * _leg, SquashContact = 0.05f, SquashPass = 0.05f,
                Lean = 40f, Swing = 10f, Elbow = 20f, Roll = 6f, Yaw = 8f, Sway = 0.01f, HeadBob = 10f, HeadDelay = 0.1f, Head = -15f,
                ArmsOut = 0.6f, MinCycle = 0.2f, ArmsBack = true,
            };

            var clips = new Dictionary<string, AnimationClip>
            {
                ["Reposo"] = Save(rig, "Gnomo_Reposo", IdleKeys(), true),
                ["Andar"] = Save(rig, "Gnomo_Andar", Cycle(strut, WalkSpeed, 16), true),
                ["Correr"] = Save(rig, "Gnomo_Correr", Cycle(scurry, RunSpeed, 8), true),
                ["Arranque"] = Save(rig, "Gnomo_Arranque", DashKeys(), false),
                ["Derrape"] = Save(rig, "Gnomo_Derrape", SkidKeys(), false),
                ["Impaciencia"] = Save(rig, "Gnomo_Impaciencia", FidgetKeys(), false),
                ["JumpUp"] = Save(rig, "Gnomo_Salto", JumpKeys(), false),
                ["CaidaInicio"] = Save(rig, "Gnomo_CaidaInicio", FallStartKeys(), false),
                ["Fall"] = Save(rig, "Gnomo_Caida", FallKeys(), true),
                ["Land"] = Save(rig, "Gnomo_Aterrizaje", LandKeys(), false),
                ["AterrizajeSuave"] = Save(rig, "Gnomo_AterrizajeSuave", SoftLandKeys(), false),
                ["Burla"] = Save(rig, "Gnomo_Burla", TauntKeys(false), false),
                ["BurlaEspejo"] = Save(rig, "Gnomo_BurlaEspejo", TauntKeys(true), false),
                ["Aupar"] = Save(rig, "Gnomo_Aupar", BoostKeys(), false),
                ["Lanzar"] = Save(rig, "Gnomo_Lanzar", ThrowKeys(), false),
                ["TorreBase"] = Save(rig, "Gnomo_TorreBase", TowerBaseKeys(1f), true),
                ["TorreBasePesada"] = Save(rig, "Gnomo_TorreBasePesada", TowerBaseKeys(1.5f), true),
                ["TorreArriba"] = Save(rig, "Gnomo_TorreArriba", TowerTopKeys(), true),
                ["LanzadoBala"] = Save(rig, "Gnomo_LanzadoBala", BulletKeys(), false),
                ["Lanzado"] = Save(rig, "Gnomo_Lanzado", FlipKeys(), true),
                ["DeCara"] = Save(rig, "Gnomo_DeCara", FaceplantKeys(), false),
                ["StunInit"] = Save(rig, "Gnomo_Patada", KickedKeys(), false),
                ["stunned"] = Save(rig, "Gnomo_Aturdido", DizzyKeys(), true),
                ["DobleMirada"] = Save(rig, "Gnomo_DobleMirada", DoubleTakeKeys(), false),
                ["Carcajada"] = Save(rig, "Gnomo_Carcajada", LaughKeys(), false),
                ["Baile"] = Save(rig, "Gnomo_Baile", DanceKeys(), true),
            };
            AddGestureClips(rig, clips);
            return clips;
        }

        private static float Tau => Mathf.PI * 2f;

        // ---------------- Idle and fidget ----------------

        // Breathes like a bellows; the head drifts a little. 2.4 s so it doesn't read as a metronome.
        private static Key[] IdleKeys()
        {
            const int samples = 12;
            const float length = 2.4f;
            var keys = new Key[samples + 1];
            for (var i = 0; i <= samples; i++)
            {
                var t = length * i / samples;
                var breath = Mathf.Cos(Tau * t / 1.2f);
                keys[i] = new Key(t, new Pose { Squash = 0.07f * breath, Pitch = 3f * breath, HeadRoll = 3f * Mathf.Sin(Tau * t / length) });
            }

            return keys;
        }

        // Left alone: looks left, looks right (snapping, with holds), folds the arms and taps a foot, then sighs.
        private static Key[] FidgetKeys()
        {
            var crossed = new Pose { Head = 10f };
            crossed.LeftArm = crossed.RightArm = new Vector3(0.2f, -0.3f, 0.6f);
            crossed.LeftFore = crossed.RightFore = new Vector3(-1f, 0.1f, 0.2f);
            var keys = new List<Key>
            {
                new(0f, default),
                new(0.15f, new Pose { HeadYaw = 50f, Squash = -0.04f }, 0.4f, Ease.Snap),
                new(0.7f, new Pose { HeadYaw = -50f, Squash = -0.04f }, 0.4f, Ease.Snap),
                new(1.25f, crossed, 0f, Ease.Snap),
            };
            for (var i = 0; i < T.FidgetTaps; i++)
            {
                var tap = crossed;
                tap.RightToe = i % 2 == 0 ? -25f : 20f;
                tap.Drop = (i % 2 == 0 ? -0.15f : 0.15f) * _leg;
                tap.Squash = i % 2 == 0 ? -0.06f : 0.06f;
                keys.Add(new Key(T.FidgetTapStart + i * T.FidgetTapStep, tap, 0f, Ease.Snap));
            }

            var sigh = crossed;
            sigh.Squash = 0.1f;
            sigh.Drop = 0.2f * _leg;
            sigh.Head = 18f;
            keys.Add(new Key(T.FidgetSigh, sigh));
            keys.Add(new Key(2.45f, default));
            return keys.ToArray();
        }

        // ---------------- Walk and run ----------------

        private static Key[] Cycle(Gait gait, float speed, int samples)
        {
            // The planted foot sweeps 2 strides per half cycle: speed = 4 * stride * height / cycle. Short legs can't keep up,
            // so the cycle is clamped to a readable length and the feet slide: at 40 cm nobody watches the feet, the rhythm reads.
            var cycle = Mathf.Max(4f * gait.Stride * GameHeight / speed, gait.MinCycle);
            var keys = new Key[samples + 1];
            for (var i = 0; i <= samples; i++)
            {
                var phase = (float)i / samples;
                keys[i] = new Key(phase * cycle, Step(gait, phase % 1f));
            }

            return keys;
        }

        private static Pose Step(Gait gait, float phase)
        {
            // Double bounce: a big drop on each step plus a smaller one in between, so it isn't a uniform spring.
            var contact = 0.7f * Mathf.Cos(2f * Tau * phase) + 0.3f * Mathf.Cos(4f * Tau * phase);
            var late = Mathf.Cos(2f * Tau * (phase - gait.HeadDelay));
            var side = Mathf.Sin(Tau * phase);
            var pose = new Pose
            {
                Drop = gait.BaseDrop + gait.Bounce * contact,
                Squash = contact > 0f ? gait.SquashContact * contact : gait.SquashPass * contact,
                Pitch = gait.Lean + 4f * contact,
                Roll = gait.Roll * side,
                Yaw = gait.Yaw * Mathf.Cos(Tau * phase),
                Shift = -gait.Sway * side,
                Head = gait.HeadBob * late - gait.Lean * 0.6f + gait.Head,
                HeadRoll = -gait.Roll * 0.8f * Mathf.Sin(Tau * (phase - gait.HeadDelay)),
            };

            FootPath(gait, phase, out pose.LeftFoot, out pose.LeftToe);
            FootPath(gait, (phase + 0.5f) % 1f, out pose.RightFoot, out pose.RightToe);

            // Arms swing against the legs; when running they trail behind like a little plane.
            var swing = -gait.Swing * Mathf.Cos(Tau * phase);
            if (gait.ArmsBack)
            {
                var flutter = 0.15f * Mathf.Sin(2f * Tau * phase);
                pose.LeftArm = new Vector3(gait.ArmsOut, -0.2f + flutter, -1f);
                pose.RightArm = new Vector3(gait.ArmsOut, -0.2f - flutter, -1f);
                pose.LeftFore = pose.LeftArm + new Vector3(0f, 0.2f, 0f);
                pose.RightFore = pose.RightArm + new Vector3(0f, 0.2f, 0f);
            }
            else
            {
                ArmSwing(gait, swing, out pose.LeftArm, out pose.LeftFore);
                ArmSwing(gait, -swing, out pose.RightArm, out pose.RightFore);
            }

            return pose;
        }

        // Ellipse: the foot slides back on the ground for half the cycle and arcs forward through the air for the other half.
        private static void FootPath(Gait gait, float a, out Vector3 offset, out float toe)
        {
            var z = gait.Stride * Mathf.Cos(Tau * a);
            var y = a < 0.5f ? 0f : gait.Lift * Mathf.Sin(Tau * (a - 0.5f));
            offset = new Vector3(0f, y, z);
            toe = a < 0.5f ? Mathf.Lerp(-25f, 40f, a * 2f) : Mathf.Lerp(40f, -25f, (a - 0.5f) * 2f);
        }

        private static void ArmSwing(Gait gait, float degrees, out Vector3 arm, out Vector3 fore)
        {
            var r = degrees * Mathf.Deg2Rad;
            var e = (degrees + gait.Elbow) * Mathf.Deg2Rad;
            arm = new Vector3(gait.ArmsOut, -Mathf.Cos(r), Mathf.Sin(r));
            fore = new Vector3(gait.ArmsOut * 0.5f, -Mathf.Cos(e), Mathf.Sin(e));
        }

        // Dash: the body is left behind for a beat (hat thrown back, held), then it shoots off leaning into the run. Read
        // from the hat and the torso: at play distance the legs are a few pixels.
        private static Key[] DashKeys()
        {
            var left = new Pose { Head = -35f, Body = -15f, Squash = 0.12f, Drop = 0.3f * _leg }
                .Arms(new Vector3(0.3f, 0.2f, 1f), new Vector3(0.3f, 0.3f, 1f));
            var off = new Pose { Pitch = 35f, Head = -10f, Squash = -0.25f, ArmStretch = 0.2f }
                .Arms(new Vector3(0.6f, -0.2f, -1f), new Vector3(0.6f, 0f, -1f));
            return new[] { new Key(0f, left, 0.1f, Ease.Step), new Key(0.14f, off, 0f, Ease.Snap), new Key(0.2f, off) };
        }

        // Skid: heels dug in, body thrown back, then the hat nods forward past the stop and settles.
        private static Key[] SkidKeys()
        {
            var brake = new Pose { Body = -25f, Head = -10f, Squash = -0.05f }
                .Arms(new Vector3(0.5f, 0.3f, -1f), new Vector3(0.5f, 0.5f, -1f))
                .Legs(new Vector3(0.1f, -0.5f, 0.8f), new Vector3(0f, -0.6f, 1f));
            brake.LeftToe = brake.RightToe = -35f;
            var overshoot = new Pose { Pitch = 30f, Head = 25f, Squash = 0.1f };
            var back = new Pose { Pitch = -8f, Head = -5f };
            return new[] { new Key(0f, brake, 0.12f, Ease.Snap), new Key(0.2f, overshoot, 0f, Ease.Snap), new Key(0.32f, back), new Key(0.45f, default) };
        }

        // ---------------- Jump, fall, land ----------------

        // Squashed for a frame, then snaps into a long rubber stretch with the arms reaching, then tucks.
        private static Key[] JumpKeys()
        {
            var squash = new Pose { Squash = 0.35f, Drop = 0.6f * _leg }.Arms(new Vector3(0.3f, -1f, 0f), new Vector3(0.3f, -1f, 0.2f));
            var launch = new Pose { Squash = -0.4f, Head = -18f, Pitch = -4f, ArmStretch = 0.3f, LegStretch = 0.2f }
                .Arms(new Vector3(0.15f, 1f, 0.15f), new Vector3(0.1f, 1f, 0.1f))
                .Legs(new Vector3(0.05f, -1f, -0.1f), new Vector3(0f, -1f, -0.25f));
            launch.LeftToe = launch.RightToe = 40f;
            var rise = launch;
            rise.Squash = -0.2f;
            rise.ArmStretch = 0.1f;
            rise.LegStretch = 0f;
            var tuck = new Pose { Squash = -0.04f, Head = -8f }
                .Arms(new Vector3(0.45f, 0.8f, 0.15f), new Vector3(0.3f, 0.9f, 0.3f))
                .Legs(new Vector3(0.1f, -0.3f, 1f), new Vector3(0f, -1f, -0.15f));
            return new[] { new Key(0f, squash), new Key(0.05f, launch, 0f, Ease.Snap), new Key(0.2f, rise), new Key(0.45f, tuck) };
        }

        // The cartoon fall (only over a big drop): it hangs in the air looking down, swells with a gulp, and only then drops,
        // stretched, into the flail. The hang is visual: while the body really falls, the model rises by exactly ½·g·t² so it
        // stays put on screen; the gulp lets it go.
        private static Key[] FallStartKeys()
        {
            var look = new Pose { Head = 40f, HeadGrow = 0.3f }
                .Arms(new Vector3(0.4f, 0.3f, 0.3f), new Vector3(0.4f, 0.3f, 0.3f))
                .Legs(new Vector3(0.05f, -1f, 0.05f), new Vector3(0f, -1f, 0f));
            var keys = new List<Key>();
            const int steps = 4;
            for (var i = 0; i <= steps; i++)
            {
                var t = T.FallHang * i / steps;
                var hang = look;
                hang.Drop = -0.5f * T.Gravity * t * t / GameHeight;
                keys.Add(new Key(t, hang));
            }

            var gulp = look;
            gulp.Drop = -0.5f * T.Gravity * T.FallHang * T.FallHang / GameHeight;
            gulp.Squash = 0.12f;
            gulp.HeadGrow = 0.35f;
            keys.Add(new Key(T.FallHang + 0.02f, gulp, 0f, Ease.Snap));
            var drop = Flail(0f);
            drop.Squash = -0.25f;
            keys.Add(new Key(T.FallHang + 0.02f + T.Grid, drop, 0f, Ease.Snap));
            return keys.ToArray();
        }

        private static Pose Flail(float phase)
        {
            var s = Mathf.Sin(Tau * phase);
            var c = Mathf.Cos(Tau * phase);
            var pose = new Pose { Squash = -0.15f, Head = 22f, Body = -8f, HandFlap = 70f * s, HeadRoll = 8f * s, ArmStretch = 0.15f };
            pose.LeftArm = new Vector3(0.6f, 0.85f, 0.25f + 0.8f * s);
            pose.RightArm = new Vector3(0.6f, 0.85f, 0.25f - 0.8f * s);
            pose.LeftFore = pose.LeftArm + new Vector3(-0.1f, 0.4f, 0f);
            pose.RightFore = pose.RightArm + new Vector3(-0.1f, 0.4f, 0f);
            pose.LeftThigh = new Vector3(0.1f, -0.6f, 0.9f * s);
            pose.RightThigh = new Vector3(0.1f, -0.6f, -0.9f * s);
            pose.LeftShin = new Vector3(0f, -1f, -0.6f * c);
            pose.RightShin = new Vector3(0f, -1f, 0.6f * c);
            return pose;
        }

        private static Key[] FallKeys()
        {
            const int samples = 8;
            const float cycle = 0.24f;
            var keys = new Key[samples + 1];
            for (var i = 0; i <= samples; i++)
                keys[i] = new Key(cycle * i / samples, Flail((float)i / samples % 1f));
            return keys;
        }

        // Splat: flattens with the arms flung out and holds it, springs up into a stretch, bounces twice and settles.
        private static Key[] LandKeys()
        {
            var touch = new Pose { Squash = -0.1f, Head = 15f }
                .Arms(new Vector3(0.7f, 0.6f, 0.2f), new Vector3(0.5f, 0.8f, 0.2f))
                .Legs(new Vector3(0.1f, -1f, 0.2f), new Vector3(0f, -1f, 0f));
            // Vertical pancake (upright, unlike the faceplant), arms flung out in a T; the hat lands a frame after the body.
            var splat = new Pose { Drop = 0.9f * _leg, Squash = 0.45f, Pitch = 0f, Head = -8f, ArmStretch = 0.55f, HeadGrow = 0.1f }
                .Arms(new Vector3(1f, 0f, 0f), new Vector3(1f, 0.05f, 0f));
            splat.LeftFoot = splat.RightFoot = new Vector3(0.06f, 0f, 0f);
            var hatLands = splat;
            hatLands.Head = 18f; // positive nods forward: the hat flops down a frame after the body
            hatLands.HeadGrow = 0.18f;
            var spring = new Pose { Drop = -0.3f * _leg, Squash = -0.25f, Head = 8f }
                .Arms(new Vector3(0.6f, 0.4f, 0f), new Vector3(0.4f, 0.7f, 0f));
            var rebound = new Pose { Squash = 0.1f, Drop = 0.2f * _leg };
            var tick = new Pose { Squash = -0.04f };
            return new[]
            {
                new Key(0f, touch), new Key(0.04f, splat, 0f, Ease.Snap), new Key(0.04f + 1f / 30f, hatLands, 0.09f, Ease.Step),
                new Key(0.22f, spring, 0f, Ease.Snap), new Key(0.3f, rebound), new Key(0.36f, tick), new Key(0.42f, default),
            };
        }

        // An ordinary hop: a quick, small squash.
        private static Key[] SoftLandKeys()
        {
            var touch = new Pose { Squash = -0.05f };
            var squash = new Pose { Squash = 0.2f, Drop = 0.4f * _leg }.Arms(new Vector3(0.6f, -0.6f, 0.1f), new Vector3(0.6f, -0.3f, 0.2f));
            var up = new Pose { Squash = -0.05f };
            return new[] { new Key(0f, touch), new Key(0.05f, squash, 0f, Ease.Snap), new Key(0.15f, up), new Key(0.25f, default) };
        }

        // ---------------- Emote ----------------

        // Taunt: furtive looks, bends over with thumbs at the ears and wiggles in hard snaps, then pops up blowing a raspberry.
        private static Key[] TauntKeys(bool mirrored)
        {
            var ears = new Pose { Head = -5f }.Arms(new Vector3(0.9f, 0.6f, -0.1f), new Vector3(-0.45f, 0.9f, 0.1f));
            var bent = new Pose { Body = 40f, Pitch = 20f, Squash = 0.1f, Head = -25f }
                .Arms(new Vector3(0.9f, 0.35f, 0.45f), new Vector3(-0.4f, 0.4f, 0.8f));
            var keys = new List<Key>
            {
                new(0f, default),
                new(0.05f, new Pose { HeadYaw = 45f, Squash = -0.05f }, 0.12f, Ease.Step),
                new(0.22f, new Pose { HeadYaw = -45f, Squash = -0.05f }, 0.12f, Ease.Step),
                new(0.4f, bent, 0f, Ease.Snap),
            };
            for (var i = 0; i < 6; i++)
            {
                var sign = i % 2 == 0 ? 1f : -1f;
                var wiggle = bent;
                wiggle.Shift = 0.09f * sign;
                wiggle.Roll = -14f * sign;
                wiggle.HandFlap = 70f * sign;
                keys.Add(new Key(0.5f + i * 0.13f, wiggle, 0f, Ease.Hit));
            }

            // Chin up, face pushed at the rival, hands flapping at the ears.
            var raspberry = ears;
            raspberry.Squash = -0.3f;
            raspberry.Pitch = 18f;
            raspberry.Head = -15f;
            raspberry.HeadGrow = 0.25f;
            raspberry.ArmStretch = 0.3f;
            for (var i = 0; i < 6; i++)
            {
                var flap = raspberry;
                flap.HandFlap = i % 2 == 0 ? 80f : -80f;
                keys.Add(new Key(T.TauntRaspberry + i * T.Grid, flap, 0f, Ease.Step));
            }
            keys.Add(new Key(1.95f, new Pose { Squash = 0.1f, Drop = 0.2f * _leg }));
            keys.Add(new Key(2.1f, default));

            if (!mirrored)
                return keys.ToArray();

            // A second gnome joining in: mirrored and one beat late, so the two wiggle against each other.
            var echo = new List<Key> { new(0f, default) };
            foreach (var key in keys)
            {
                var copy = key;
                copy.Time += T.TauntEchoDelay;
                copy.Pose = key.Pose.Mirrored();
                echo.Add(copy);
            }

            return echo.ToArray();
        }

        // ---------------- Cooperation ----------------

        private static Pose Cup => new Pose { Drop = 0.7f * _leg, Pitch = 40f, Head = -22f, Squash = 0.35f }
            .Arms(new Vector3(0.12f, -0.55f, 0.85f), new Vector3(-0.15f, -0.05f, 1f));

        // R: crouches under the weight, trembling, then snaps up onto the toes with stretched arms and wobbles there.
        private static Key[] BoostKeys()
        {
            var cup = Cup;
            var keys = new List<Key> { new(0f, default), new(0.22f, cup) };
            for (var i = 0; i < 2; i++)
            {
                var shake = cup;
                shake.Roll = i % 2 == 0 ? 6f : -6f;
                shake.HeadRoll = -shake.Roll;
                keys.Add(new Key(0.22f + (i + 1) * T.Grid, shake, 0f, Ease.Step));
            }

            var lift = new Pose { Drop = -0.6f * _leg, Pitch = -14f, Head = -25f, Squash = -0.35f, ArmStretch = 0.4f }
                .Arms(new Vector3(0.35f, 1f, 0.25f), new Vector3(0.25f, 1f, 0.05f));
            keys.Add(new Key(T.BoostPush, lift, 0f, Ease.Snap));
            var roll = 6f;
            for (var t = 0.5f; t < 0.7f; t += 0.08f)
            {
                var wobble = lift;
                wobble.Squash = -0.2f;
                wobble.ArmStretch = 0.2f;
                wobble.Roll = roll;
                roll = -roll * 0.7f;
                keys.Add(new Key(t, wobble));
            }

            keys.Add(new Key(0.78f, new Pose { Squash = 0.15f, Drop = 0.3f * _leg }));
            keys.Add(new Key(0.9f, new Pose { Squash = -0.04f }));
            keys.Add(new Key(1.05f, default));
            return keys.ToArray();
        }

        // T: winds back and holds the charge, shoves in a single snap with stretched arms, overshoots and recovers.
        private static Key[] ThrowKeys()
        {
            var wind = new Pose { Drop = 0.5f * _leg, Pitch = -38f, Yaw = 28f, Head = -20f, Squash = 0.25f }
                .Arms(new Vector3(0.25f, 0.9f, -0.35f), new Vector3(0.05f, 1f, -0.25f));
            var shove = new Pose { Drop = -0.3f * _leg, Pitch = 55f, Head = 5f, Yaw = -8f, Squash = -0.3f, ArmStretch = 0.5f }
                .Arms(new Vector3(0.12f, 0.55f, 1f), new Vector3(0.02f, 0.25f, 1f));
            var overshoot = shove;
            overshoot.Pitch = 65f;
            overshoot.ArmStretch = 0.3f;
            var recover = new Pose { Pitch = 10f, Squash = 0.1f, Drop = 0.2f * _leg };
            return new[]
            {
                new Key(0f, TowerBasePose(0f, 1f)), new Key(0.22f, wind, 0.12f), new Key(T.ThrowShove, shove, 0f, Ease.Snap),
                new Key(0.46f, overshoot), new Key(0.58f, recover), new Key(0.7f, new Pose { Pitch = 20f, Squash = -0.05f }), new Key(0.9f, default),
            };
        }

        // Someone stands on this gnome's head: hands up steadying the feet above; the body sinks under the weight.
        private static Pose TowerBasePose(float sink, float load) =>
            new Pose
            {
                Drop = (0.2f + 0.5f * sink * load) * _leg, Squash = 0.06f + 0.22f * sink * load, Head = 8f + 17f * sink * load,
                Pitch = -3f + 6f * sink,
            }.Arms(new Vector3(0.5f, 0.85f, 0.08f), new Vector3(-0.55f, 0.8f, 0.05f));

        // Sinks slowly, trembling, then pops back up in one snap and holds, as if the weight were too much and then wasn't.
        private static Key[] TowerBaseKeys(float load)
        {
            var keys = new List<Key> { new(0f, TowerBasePose(0f, load)) };
            var side = 1f;
            for (var t = T.Grid; t < 1.2f; t += T.Grid)
            {
                var sink = t / 1.2f;
                var pose = TowerBasePose(sink * sink, load);
                pose.Roll = (3f + 5f * sink) * side * (load > 1f ? 1.25f : 1f);
                pose.HeadRoll = -1.8f * pose.Roll;
                side = -side;
                keys.Add(new Key(t, pose, 0f, Ease.Step));
            }

            var pop = TowerBasePose(0f, load);
            pop.Squash = -0.05f;
            pop.Drop = 0.1f * _leg;
            pop.Head = 0f;
            keys.Add(new Key(1.28f, pop, 0.22f, Ease.Snap));
            keys.Add(new Key(1.6f, TowerBasePose(0f, load)));
            return keys.ToArray();
        }

        // Nearly falls off: leans further and further, windmills the arms on one leg, snaps back and sighs; then the other side.
        private static Key[] TowerTopKeys()
        {
            var keys = new List<Key>();
            AddWobble(keys, 0f, 1f);
            AddWobble(keys, 1.4f, -1f);
            keys.Add(new Key(2.8f, Balanced()));
            return keys.ToArray();
        }

        private static Pose Balanced()
        {
            var pose = new Pose { Drop = 0.3f * _leg, Head = -6f };
            pose.LeftArm = pose.RightArm = new Vector3(1f, 0.15f, 0.05f);
            pose.LeftFore = pose.RightFore = new Vector3(1f, 0.3f, 0.15f);
            return pose;
        }

        private static void AddWobble(List<Key> keys, float start, float side)
        {
            keys.Add(new Key(start, Balanced()));
            var lean = Balanced();
            lean.Roll = 32f * side;
            lean.Shift = -0.03f * side;
            lean.HeadGrow = 0.1f;
            keys.Add(new Key(start + 0.4f, lean, 0.15f));
            for (var i = 0; i < 4; i++)
            {
                var a = Tau * i / 4f;
                var windmill = lean;
                windmill.LeftArm = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.1f);
                windmill.RightArm = new Vector3(Mathf.Cos(a + Mathf.PI), Mathf.Sin(a + Mathf.PI), 0.1f);
                windmill.LeftFore = windmill.LeftArm;
                windmill.RightFore = windmill.RightArm;
                windmill.HandFlap = i % 2 == 0 ? 60f : -60f;
                windmill.HeadGrow = 0.1f;
                if (side > 0f)
                {
                    windmill.RightThigh = new Vector3(0.4f, -0.5f, 0.3f);
                    windmill.RightShin = new Vector3(0.3f, -1f, 0f);
                }
                else
                {
                    windmill.LeftThigh = new Vector3(0.4f, -0.5f, 0.3f);
                    windmill.LeftShin = new Vector3(0.3f, -1f, 0f);
                }

                keys.Add(new Key(start + 0.58f + i * T.Grid, windmill, 0f, Ease.Step));
            }

            var saved = Balanced();
            saved.Roll = -6f * side;
            saved.Head = -15f;
            saved.Squash = 0.08f;
            keys.Add(new Key(start + 0.85f, saved, 0.45f, Ease.Snap));
        }

        // Thrown: leaves as a stretched bullet, then tucks into a cannonball and somersaults until it lands.
        private static Key[] BulletKeys()
        {
            var bullet = new Pose { Body = 85f, Squash = -0.4f, ArmStretch = 0.4f, Head = -20f }
                .Arms(new Vector3(0.15f, 1f, 0.1f), new Vector3(0.1f, 1f, 0.05f))
                .Legs(new Vector3(0.05f, -0.2f, -1f), new Vector3(0f, -0.2f, -1f));
            return new[] { new Key(0f, bullet), new Key(0.12f, bullet) };
        }

        private static Key[] FlipKeys()
        {
            var keys = new Key[9];
            for (var i = 0; i <= 8; i++)
            {
                var ball = new Pose { Body = 85f + 45f * i, Squash = 0.25f, Head = 20f }
                    .Arms(new Vector3(0.3f, -0.6f, 0.8f), new Vector3(0.2f, -0.8f, 0.5f))
                    .Legs(new Vector3(0.1f, 0.2f, 1f), new Vector3(0.05f, -1f, -0.6f));
                keys[i] = new Key(i * 0.05f, ball, 0f, Ease.Snap);
            }

            return keys;
        }

        // Lands on the face with the legs up in the air, stays there a beat, then peels off the ground with a stretch.
        private static Key[] FaceplantKeys()
        {
            // Squash runs along the body, so lying down it must stretch (longer and thinner reads as flat on the ground).
            var flat = new Pose { Body = 92f, Squash = -0.3f, Drop = 0.5f * _leg, Head = -10f, LegStretch = 0.3f }
                .Arms(new Vector3(1f, 0f, 0.3f), new Vector3(1f, 0.1f, 0.4f))
                .Legs(new Vector3(0f, 1f, -0.1f), new Vector3(0f, 1f, 0f));
            var twitch = flat;
            twitch.RightToe = 30f;
            var twitchBack = flat;
            twitchBack.RightToe = -30f;
            var peel = new Pose { Squash = -0.35f, Head = -10f };
            return new[]
            {
                new Key(0f, flat, 0.18f, Ease.Step), new Key(0.2f, twitch, 0.04f, Ease.Snap), new Key(0.28f, twitchBack, 0f, Ease.Snap),
                new Key(0.32f, twitch, 0.04f, Ease.Snap), new Key(0.4f, flat, 0.1f, Ease.Snap), new Key(0.6f, peel, 0f, Ease.Snap),
                new Key(0.72f, new Pose { Squash = 0.1f }), new Key(0.85f, default),
            };
        }

        // ---------------- Kicked, dizzy, double take, laugh, dance ----------------

        private static Pose Sitting(float wobble, float head, float roll) =>
            new Pose { Drop = 0.95f * _leg, Head = head, HeadRoll = roll, Roll = -8f * wobble, Squash = 0.05f }
                .Arms(new Vector3(0.5f, -1f, 0.1f), new Vector3(0.3f, -1f, 0.2f))
                .Legs(new Vector3(0.5f, -0.2f, 1f), new Vector3(0.4f, -0.3f, 1f));

        // Kicked: two frames of extreme take (stretched, head swollen, arms up), an accordion squash held, then sits down dazed.
        private static Key[] KickedKeys()
        {
            var take = new Pose { Squash = -0.45f, HeadGrow = 0.35f, ArmStretch = 0.4f, LegStretch = 0.3f, HandFlap = 80f, Head = -15f }
                .Arms(new Vector3(0.3f, 1f, 0f), new Vector3(0.3f, 1f, 0f));
            var accordion = new Pose { Squash = 0.45f, Drop = 0.6f * _leg, HeadGrow = 0.1f, Head = 15f, ArmStretch = 0.3f }
                .Arms(new Vector3(1f, 0.1f, 0f), new Vector3(1f, 0.2f, 0f));
            return new[]
            {
                new Key(0f, take, 0.066f, Ease.Step), new Key(0.1f, accordion, 0.15f, Ease.Snap), new Key(0.45f, Sitting(0f, 20f, 0f)),
                new Key(0.7f, Sitting(0f, 20f, 0f)),
            };
        }

        // Dizzy: the head rolls in a drunken circle while the body sways against it.
        private static Key[] DizzyKeys()
        {
            const int samples = 8;
            const float cycle = 0.6f;
            var keys = new Key[samples + 1];
            for (var i = 0; i <= samples; i++)
            {
                var a = Tau * i / samples;
                keys[i] = new Key(cycle * i / samples, Sitting(Mathf.Sin(a), 20f * Mathf.Sin(a), 20f * Mathf.Cos(a)));
            }

            return keys;
        }

        // Back from stone: looks, looks away, then snaps back with a swollen head as it sinks in.
        private static Key[] DoubleTakeKeys()
        {
            var look = new Pose { HeadYaw = 60f };
            var take = new Pose { HeadYaw = 60f, HeadGrow = 0.25f, Squash = -0.15f };
            return new[]
            {
                new Key(0f, default), new Key(0.08f, look, 0.1f, Ease.Step), new Key(0.2f, default, 0.15f, Ease.Step),
                new Key(T.DoubleTake, take, 0.12f, Ease.Snap), new Key(0.6f, default), new Key(0.75f, default),
            };
        }

        // A partner got kicked: doubles over laughing, slapping a knee and pointing.
        private static Key[] LaughKeys()
        {
            // "HA!": throws the head back first, then doubles over and shakes, with a hiccup near the end.
            // The shaking speeds up (0.1 → 0.067 s, cut on a two-frame grid), stops dead for 0.2 s, then a hiccup.
            var ha = new Pose { Pitch = -20f, Head = -30f, Squash = -0.2f, HeadGrow = 0.15f };
            var keys = new List<Key> { new(0f, default), new(T.LaughHa, ha, 0.1f, Ease.Snap) };
            var intervals = new[] { 0.1f, 0.1f, 2.5f / 30f, 2.5f / 30f, T.Grid, T.Grid, T.Grid, T.Grid, T.Grid };
            var time = 0.22f;
            Pose Shake(float sign) => new Pose
            {
                Pitch = 45f, Squash = 0.15f + 0.12f * sign, Roll = 8f * sign, HeadRoll = 14f * sign, Head = -10f, ArmStretch = 0.35f,
                LeftArm = new Vector3(0.7f, -0.5f, 0.5f), LeftFore = new Vector3(0.4f, -1f, 0.3f + 0.3f * sign),
                RightArm = new Vector3(0.55f, 0.35f, 0.75f), RightFore = new Vector3(0.5f, 0.4f, 0.8f),
            };
            for (var i = 0; i <= intervals.Length; i++)
            {
                keys.Add(new Key(time, Shake(i % 2 == 0 ? 1f : -1f), 0f, Ease.Step));
                if (i < intervals.Length)
                    time += intervals[i];
            }

            var hiccup = Shake(1f);
            hiccup.Drop = 0.3f * _leg;
            hiccup.Squash = -0.15f;
            hiccup.HeadGrow = 0.1f;
            keys.Add(new Key(T.LaughHiccup, hiccup, 0.06f, Ease.Step));

            keys.Add(new Key(1.4f, default));
            return keys.ToArray();
        }

        // Dance: knees knocking in and out on the beat, jazz hands, hips and head against each other.
        private static Key[] DanceKeys()
        {
            // Three quick knocks and a held pose, twice: the hold is what makes the rhythm read.
            var times = new[] { 0f, 0.1f, 0.2f, 0.3f, 0.5f, 0.6f, 0.7f, 0.8f, 1f };
            const int beats = 8;
            var keys = new Key[beats + 1];
            for (var i = 0; i <= beats; i++)
            {
                var sign = i % 2 == 0 ? 1f : -1f;
                var pose = new Pose
                {
                    Drop = (i % 2 == 0 ? 0.35f : 0.1f) * _leg, KneeOut = 1.2f * sign, Roll = 8f * sign, HeadRoll = -10f * sign,
                    Shift = 0.03f * sign, HandFlap = 50f * sign, Squash = i % 2 == 0 ? 0.1f : -0.08f,
                };
                pose.LeftArm = pose.RightArm = new Vector3(0.8f, 0.8f, 0.2f);
                pose.LeftFore = pose.RightFore = new Vector3(0.6f, 1f, 0f);
                keys[i] = new Key(times[i], pose, i == 3 || i == 7 ? 0.12f : 0f, i == beats ? Ease.Snap : Ease.Hit);
            }

            return keys;
        }

        // ---------------- Controller graph ----------------

        private static void WireGraph(Dictionary<string, AnimationClip> clips)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            foreach (var trigger in new[] { "Boost", "Throw", "Thrown", "Taunt", "TauntMirror", "Fidget", "Skid", "Dash", "Laugh", "Unfreeze", "Kicked", "BigFall" })
                EnsureParameter(controller, trigger, AnimatorControllerParameterType.Trigger);
            foreach (var gesture in Gestures)
                EnsureParameter(controller, gesture.Trigger, AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "TowerBase", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "TowerTop", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "FallHeight", AnimatorControllerParameterType.Float);
            RemoveParameter(controller, "FallSpeed");
            EnsureParameter(controller, "TowerLoad", AnimatorControllerParameterType.Float);

            var machine = controller.layers[0].stateMachine;
            foreach (var any in machine.anyStateTransitions)
                machine.RemoveAnyStateTransition(any);

            var owned = new HashSet<string>(OwnedStates);
            foreach (var gesture in Gestures)
                owned.Add(gesture.State);
            var states = new Dictionary<string, AnimatorState>();
            foreach (var child in machine.states)
            {
                if (owned.Contains(child.state.name))
                {
                    machine.RemoveState(child.state);
                    continue;
                }

                foreach (var transition in child.state.transitions)
                    child.state.RemoveTransition(transition);
                states[child.state.name] = child.state;
            }

            // Existing states keep their names (code and other tools refer to them); they get the new motions.
            var locomotion = states["Locomotion"];
            if (locomotion.motion is BlendTree tree)
            {
                tree.children = new[]
                {
                    new ChildMotion { motion = clips["Reposo"], threshold = 0f, timeScale = 1f },
                    new ChildMotion { motion = clips["Andar"], threshold = 0.25f, timeScale = 1f },
                    new ChildMotion { motion = clips["Correr"], threshold = 0.5f, timeScale = 1f },
                };
                tree.useAutomaticThresholds = false;
                EditorUtility.SetDirty(tree);
            }

            foreach (var name in new[] { "JumpUp", "Fall", "Land", "StunInit", "stunned", "Baile" })
            {
                states[name].motion = clips[name];
                states[name].speed = 1f;
            }

            var y = -120f;
            AnimatorState Add(string name, Motion motion)
            {
                y += 60f;
                return AddState(machine, name, motion, new Vector3(620f, y));
            }

            RemoveLoadTrees();
            var fallStart = Add("CaidaInicio", clips["CaidaInicio"]);
            var softLand = Add("AterrizajeSuave", clips["AterrizajeSuave"]);
            var dash = Add("Arranque", clips["Arranque"]);
            var skid = Add("Derrape", clips["Derrape"]);
            var fidget = Add("Impaciencia", clips["Impaciencia"]);
            var laugh = Add("Carcajada", clips["Carcajada"]);
            var doubleTake = Add("DobleMirada", clips["DobleMirada"]);
            var boost = Add("Aupar", clips["Aupar"]);
            var throwing = Add("Lanzar", clips["Lanzar"]);
            var load = new BlendTree { name = "TorreBaseCarga", blendParameter = "TowerLoad", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(load, controller);
            load.AddChild(clips["TorreBase"], 1f);
            load.AddChild(clips["TorreBasePesada"], 2f);
            var towerBase = Add("TorreBase", load);
            var towerTop = Add("TorreArriba", clips["TorreArriba"]);
            var bullet = Add("LanzadoBala", clips["LanzadoBala"]);
            var thrown = Add("Lanzado", clips["Lanzado"]);
            var faceplant = Add("DeCara", clips["DeCara"]);
            var taunt = Add("Burla", clips["Burla"]);
            var tauntEcho = Add("BurlaEspejo", clips["BurlaEspejo"]);

            var jumpUp = states["JumpUp"];
            var fall = states["Fall"];
            var land = states["Land"];
            var kicked = states["StunInit"];
            var dizzy = states["stunned"];
            var dance = states["Baile"];

            // Any state: one-shot gestures (triggers are consumed) and the kicked take.
            AnyTo(machine, kicked, "Kicked", 0.03f);
            AnyTo(machine, boost, "Boost", 0.06f);
            AnyTo(machine, throwing, "Throw", 0.05f);
            AnyTo(machine, bullet, "Thrown", 0.05f);
            AnyTo(machine, taunt, "Taunt", 0.08f);
            AnyTo(machine, tauntEcho, "TauntMirror", 0.08f);
            AnyTo(machine, doubleTake, "Unfreeze", 0.04f);

            // Locomotion and its little reactions.
            To(locomotion, dance, "IsDancing", true, 0.2f);
            To(dance, locomotion, "IsDancing", false, 0.2f);
            To(locomotion, skid, "Skid", true, 0.04f);
            To(locomotion, dash, "Dash", true, 0.04f);
            To(locomotion, fidget, "Fidget", true, 0.15f);
            To(locomotion, laugh, "Laugh", true, 0.08f);
            Exit(dash, locomotion, 1f, 0.05f);
            Exit(skid, locomotion, 0.95f);
            // A jump never waits for a one-shot to finish: these hand straight back to locomotion, which takes off.
            foreach (var oneShot in new[] { dash, skid, dance })
                To(oneShot, locomotion, "IsJump", true, 0.04f);
            foreach (var cancellable in new[] { fidget, laugh, doubleTake, taunt, tauntEcho })
            {
                Exit(cancellable, locomotion, 0.95f);
                When(cancellable, locomotion, "Movement", AnimatorConditionMode.Greater, 0.05f, 0.1f);
                To(cancellable, locomotion, "IsJump", true, 0.05f);
            }

            // Airborne: jump and plain fall. The cartoon hang (CaidaInicio) only plays over a big drop, when GnomeCartoonCues fires
            // BigFall once per airborne phase; landing weight depends on how far it fell from the top of the arc.
            var takeOff = To(locomotion, jumpUp, "IsJump", true, 0.04f);
            takeOff.AddCondition(AnimatorConditionMode.Greater, 0.1f, "VerticalSpeed");
            var walkOff = To(locomotion, fall, "IsJump", true, 0.08f);
            walkOff.AddCondition(AnimatorConditionMode.Less, 0.1f, "VerticalSpeed");
            To(jumpUp, fallStart, "BigFall", true, 0.04f);
            When(jumpUp, fall, "VerticalSpeed", AnimatorConditionMode.Less, 0f, 0.06f);
            To(fall, fallStart, "BigFall", true, 0.04f);
            Exit(fallStart, fall, 1f, 0.04f);
            foreach (var air in new[] { jumpUp, fallStart, fall })
            {
                Landing(air, land, softLand);
                if (air != jumpUp)
                {
                    var bounce = To(air, jumpUp, "IsJump", true, 0.04f);
                    bounce.AddCondition(AnimatorConditionMode.Greater, 0.5f, "VerticalSpeed");
                }
            }

            foreach (var ground in new[] { land, softLand })
            {
                Exit(ground, locomotion, ground == land ? 0.85f : 0.8f, 0.08f);
                var bounce = To(ground, jumpUp, "IsJump", true, 0.04f);
                bounce.AddCondition(AnimatorConditionMode.Greater, 0.5f, "VerticalSpeed");
            }

            // Kicked → dizzy until the stun ends.
            // The take always plays out (a predicted kick starts it before the stun replicates); the dizzy loop then leaves as
            // soon as the stun is over.
            Exit(kicked, dizzy, 1f, 0.08f);
            To(dizzy, locomotion, "IsStun", false, 0.2f);

            // Cooperation.
            Exit(boost, locomotion, 0.92f);
            Exit(throwing, locomotion, 0.92f);
            To(boost, locomotion, "IsJump", true, 0.04f);
            // Walking away after the push: the gesture has read by then, so movement may cut the wobble short.
            var walkAway = Exit(boost, locomotion, 0.45f, 0.1f);
            walkAway.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Movement");
            To(throwing, locomotion, "IsJump", true, 0.04f);
            To(locomotion, towerBase, "TowerBase", true, 0.2f);
            To(locomotion, towerTop, "TowerTop", true, 0.2f);
            To(towerBase, locomotion, "TowerBase", false, 0.2f);
            To(towerBase, towerTop, "TowerTop", true, 0.2f);
            To(towerTop, locomotion, "TowerTop", false, 0.2f);
            To(towerTop, towerBase, "TowerBase", true, 0.2f);
            Exit(bullet, thrown, 1f, 0.03f);
            To(bullet, faceplant, "IsJump", false, 0.03f);
            To(thrown, faceplant, "IsJump", false, 0.03f);
            Exit(faceplant, locomotion, 0.95f);

            WireGestures(machine, clips, locomotion, towerTop, Add);

            EditorUtility.SetDirty(controller);
        }

        // Transitions are evaluated in order: the splat first, then the soft landing as the catch-all (no gap at the threshold).
        private static void Landing(AnimatorState from, AnimatorState hard, AnimatorState soft)
        {
            var splat = To(from, hard, "IsJump", false, 0.03f);
            splat.AddCondition(AnimatorConditionMode.Greater, T.BigFallHeight, "FallHeight");
            To(from, soft, "IsJump", false, 0.03f);
        }

        private static void RemoveParameter(AnimatorController controller, string name)
        {
            var parameters = controller.parameters;
            for (var i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].name == name)
                {
                    controller.RemoveParameter(i);
                    return;
                }
            }
        }

        // Each build adds a new load tree to the controller asset; drop the previous ones first.
        private static void RemoveLoadTrees()
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
            {
                if (asset is BlendTree tree && tree.name == "TorreBaseCarga")
                    Object.DestroyImmediate(tree, true);
            }
        }
    }
}
