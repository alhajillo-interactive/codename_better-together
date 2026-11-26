using System.Collections.Generic;
using UnityEditor.Animations;
using UnityEngine;
using T = BetterTogether.Player.GnomeAnimationTimings;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Social gestures of card B4.3 (high five, nod and point, face in hands, fist shake, stiff as a board, finger wag, shrug,
    /// giddy-up). One-shots on a trigger from Any State, played through PlayerMovement.CoopGesture. Same rules as the rest of
    /// the repertoire: the hat and torso carry the reading at 8 m, tremors on the two-frame grid, a hold before the punchline.
    /// </summary>
    public static partial class GnomeCoopAnimations
    {
        /// <summary>Trigger, state and clip of each gesture, in PlayerMovement.CoopGesture order (after Taunt).</summary>
        private static readonly (string Trigger, string State, string Clip)[] Gestures =
        {
            ("HighFive", "ChocaCinco", "Gnomo_ChocaCinco"),
            ("NodPoint", "AsentirSenalar", "Gnomo_AsentirSenalar"),
            ("CoverFace", "TaparseCara", "Gnomo_TaparseCara"),
            ("ShakeFist", "AgitarPuno", "Gnomo_AgitarPuno"),
            ("Stiff", "Tieso", "Gnomo_Tieso"),
            ("WagFinger", "RenirDedo", "Gnomo_RenirDedo"),
            ("Shrug", "EncogerHombros", "Gnomo_EncogerHombros"),
            ("Giddyup", "Arre", "Gnomo_Arre"),
            ("PullUp", "TirarArriba", "Gnomo_TirarArriba"),
            ("PulledUp", "Aupado", "Gnomo_Aupado"),
        };

        // The body is moved by the game while these play (the pull), so moving must not cut them short.
        private static readonly HashSet<string> Uncancellable = new() { "PullUp", "PulledUp" };

        private const string GiddyupTrigger = "Giddyup";

        private static void AddGestureClips(Rig rig, Dictionary<string, AnimationClip> clips)
        {
            clips["ChocaCinco"] = Save(rig, "Gnomo_ChocaCinco", HighFiveKeys(), false);
            clips["AsentirSenalar"] = Save(rig, "Gnomo_AsentirSenalar", NodPointKeys(), false);
            clips["TaparseCara"] = Save(rig, "Gnomo_TaparseCara", CoverFaceKeys(), false);
            clips["AgitarPuno"] = Save(rig, "Gnomo_AgitarPuno", ShakeFistKeys(), false);
            clips["Tieso"] = Save(rig, "Gnomo_Tieso", StiffKeys(), false);
            clips["RenirDedo"] = Save(rig, "Gnomo_RenirDedo", WagFingerKeys(), false);
            clips["EncogerHombros"] = Save(rig, "Gnomo_EncogerHombros", ShrugKeys(), false);
            clips["Arre"] = Save(rig, "Gnomo_Arre", GiddyupKeys(), false);
            clips["TirarArriba"] = Save(rig, "Gnomo_TirarArriba", PullUpKeys(), false);
            clips["Aupado"] = Save(rig, "Gnomo_Aupado", PulledUpKeys(), false);
        }

        // Hand on the hip, elbow out: the "well then" arm that frames the other one.
        private static void HandOnHip(ref Pose pose)
        {
            pose.LeftArm = new Vector3(0.75f, -0.55f, -0.15f);
            pose.LeftFore = new Vector3(-0.6f, -0.35f, 0.25f);
        }

        // ---------------- Gestures ----------------

        // High five (Ramón says hello): winds the arm down and back crouching, springs onto the toes with the arm stretched up
        // and holds the slap; then shakes the stinging hand on the two-frame grid and settles.
        private static Key[] HighFiveKeys()
        {
            var wind = new Pose { Drop = 0.4f * _leg, Squash = 0.18f, Roll = -10f, Pitch = 10f, Head = 12f };
            wind.RightArm = new Vector3(0.55f, -0.45f, -0.7f);
            wind.RightFore = new Vector3(0.4f, -0.2f, -1f);
            wind.LeftArm = new Vector3(0.5f, -0.8f, 0.3f);
            wind.LeftFore = new Vector3(0.3f, -0.6f, 0.7f);
            var slap = new Pose { Drop = -0.3f * _leg, Squash = -0.3f, Roll = 14f, Head = -22f, HeadRoll = -8f, ArmStretch = 0.45f, HeadGrow = 0.12f };
            slap.RightArm = new Vector3(0.45f, 0.95f, 0.3f);
            slap.RightFore = new Vector3(0.15f, 1f, 0.3f);
            slap.LeftArm = new Vector3(0.8f, -0.5f, 0f);
            slap.LeftFore = new Vector3(0.8f, -0.2f, 0.1f);
            var keys = new List<Key> { new(0f, default), new(0.18f, wind, 0.06f), new(T.HighFiveSlap, slap, 0.14f, Ease.Hit) };
            for (var i = 0; i < 6; i++)
            {
                var sting = new Pose
                {
                    Squash = 0.05f, Head = 10f, HeadGrow = 0.18f, Roll = i % 2 == 0 ? 3f : -3f, HeadRoll = i % 2 == 0 ? -6f : 6f,
                    HandFlap = i % 2 == 0 ? 70f : -70f,
                };
                sting.RightArm = new Vector3(0.85f, 0.25f, 0.3f);
                sting.RightFore = new Vector3(i % 2 == 0 ? 0.5f : 0.1f, 0.7f, 0.5f);
                keys.Add(new Key(0.55f + i * T.Grid, sting, 0f, Ease.Step));
            }

            keys.Add(new Key(1.05f, new Pose { Squash = 0.08f, Drop = 0.15f * _leg }));
            keys.Add(new Key(1.2f, default));
            return keys.ToArray();
        }

        // Nod and point (Tina says hello): two knowing nods in snaps, then the finger shoots out at you with the chin up and
        // the other hand on the hip, held long enough to read.
        private static Key[] NodPointKeys()
        {
            var down = new Pose { Head = 28f, Squash = 0.08f, Pitch = 6f };
            var up = new Pose { Head = -8f, Squash = -0.04f };
            var cock = new Pose { Pitch = -10f, Yaw = 20f, Head = -12f, Squash = -0.05f };
            cock.RightArm = new Vector3(0.75f, 0.5f, -0.35f);
            cock.RightFore = new Vector3(-0.3f, 0.6f, 0.4f);
            HandOnHip(ref cock);
            var point = new Pose { Pitch = 12f, Yaw = -22f, Head = -12f, HeadRoll = 12f, Squash = -0.1f, ArmStretch = 0.55f, HeadGrow = 0.08f };
            point.RightArm = new Vector3(0.45f, 0.4f, 0.85f);
            point.RightFore = new Vector3(0.3f, 0.3f, 1f);
            HandOnHip(ref point);
            return new[]
            {
                new Key(0f, default), new Key(0.1f, down, 0f, Ease.Snap), new Key(0.22f, up, 0.04f, Ease.Snap),
                new Key(0.32f, down, 0f, Ease.Snap), new Key(0.44f, up, 0.04f, Ease.Snap), new Key(0.56f, cock, 0.08f),
                new Key(T.NodPointJab, point, 0.4f, Ease.Hit), new Key(1.3f, new Pose { Squash = 0.05f }), new Key(1.45f, default),
            };
        }

        // Face in the hands (Pipo overwhelmed): a two-frame take, the hands slap onto the face and the body folds; the head shakes
        // "no, no, no" inside the hands on the grid, a long sag, and it comes back out.
        private static Key[] CoverFaceKeys()
        {
            var take = new Pose { Squash = -0.2f, HeadGrow = 0.25f, Head = -12f, ArmStretch = 0.2f, HandFlap = 60f }
                .Arms(new Vector3(0.6f, 0.4f, 0.4f), new Vector3(0.4f, 0.8f, 0.3f));
            var cover = new Pose { Drop = 0.35f * _leg, Pitch = 25f, Head = 28f, Squash = 0.15f }
                .Arms(new Vector3(0.25f, -0.25f, 1f), new Vector3(-0.55f, 0.75f, 0.35f));
            var keys = new List<Key> { new(0f, default), new(0.06f, take, T.Grid, Ease.Step), new(T.CoverFaceSlap, cover, 0.12f, Ease.Hit) };
            for (var i = 0; i < 6; i++)
            {
                var no = cover;
                no.HeadYaw = i % 2 == 0 ? 14f : -14f;
                no.Yaw = i % 2 == 0 ? 5f : -5f;
                keys.Add(new Key(0.42f + i * T.Grid, no, 0f, Ease.Step));
            }

            var sag = cover;
            sag.Drop = 0.6f * _leg;
            sag.Squash = 0.28f;
            sag.Pitch = 38f;
            sag.Head = 32f;
            keys.Add(new Key(0.9f, sag, 0.35f));
            keys.Add(new Key(1.45f, new Pose { Squash = -0.05f, Head = -5f }));
            keys.Add(new Key(1.6f, default));
            return keys.ToArray();
        }

        // Fist shake (prank victim): rears back, then leans in with the fist over the head and the head swollen with rage;
        // fist and body shake against each other on the grid with a stamp every other beat, and it huffs off.
        private static Key[] ShakeFistKeys()
        {
            var rear = new Pose { Pitch = -15f, Head = -15f, Squash = -0.12f, HeadGrow = 0.15f };
            rear.RightArm = new Vector3(0.5f, 0.3f, -0.8f);
            rear.RightFore = new Vector3(0.2f, 0.9f, -0.3f);
            rear.LeftArm = new Vector3(0.5f, -0.7f, -0.4f);
            rear.LeftFore = new Vector3(0.4f, -0.5f, -0.6f);
            Pose Rage(float sign)
            {
                var pose = new Pose
                {
                    Pitch = 24f, Head = -12f, HeadGrow = 0.28f, Squash = 0.06f + 0.06f * sign, Roll = 5f * sign, HeadRoll = -7f * sign,
                    Shift = 0.02f * sign, Drop = (sign > 0f ? 0.25f : 0.1f) * _leg, ArmStretch = 0.4f,
                };
                // Out past the brim of the hat, or the hat hides the fist.
                pose.RightArm = new Vector3(0.7f, 0.7f, 0.35f);
                pose.RightFore = new Vector3(sign > 0f ? 0.6f : 0.05f, 1f, sign > 0f ? 0.5f : 0.15f);
                pose.LeftArm = new Vector3(0.55f, -0.7f, -0.35f);
                pose.LeftFore = new Vector3(0.4f, -0.6f, -0.5f);
                pose.LeftToe = sign > 0f ? 0f : -25f;
                return pose;
            }

            var keys = new List<Key> { new(0f, default), new(0.16f, rear, 0.08f), new(T.ShakeFistStart, Rage(1f), 0.06f, Ease.Hit) };
            for (var i = 1; i <= 10; i++)
                keys.Add(new Key(T.ShakeFistStart + 0.1f + i * T.Grid, Rage(i % 2 == 0 ? 1f : -1f), 0f, Ease.Step));
            var huff = new Pose { Squash = 0.12f, Drop = 0.2f * _leg, Head = 15f, Yaw = 25f };
            HandOnHip(ref huff);
            keys.Add(new Key(1.25f, huff, 0.1f, Ease.Snap));
            keys.Add(new Key(1.5f, default));
            return keys.ToArray();
        }

        // Stiff as a board (lands after a throw, or the copycat caught): cuts to a ramrod pose with no ease, holds frozen, then
        // tips like a plank and back, shivers on the grid and goes limp.
        private static Key[] StiffKeys()
        {
            var board = new Pose { Squash = -0.32f, LegStretch = 0.18f, HeadGrow = 0.3f, Head = -12f, Pitch = -4f }
                .Arms(new Vector3(0.06f, -1f, 0f), new Vector3(0.04f, -1f, 0.02f));
            board.LeftFoot = board.RightFoot = new Vector3(-0.03f, 0f, 0f);
            var tip = board;
            tip.Body = 32f;
            var back = board;
            back.Body = -14f;
            var keys = new List<Key>
            {
                new(0f, default), new(T.Grid, board, 0.5f, Ease.Step), new(0.78f, tip, 0.1f, Ease.Snap), new(0.96f, back, 0f, Ease.Snap),
                new(1.04f, board),
            };
            for (var i = 0; i < 4; i++)
            {
                var shiver = board;
                shiver.Roll = i % 2 == 0 ? 3f : -3f;
                shiver.HeadRoll = -shiver.Roll;
                keys.Add(new Key(1.08f + i * T.Grid, shiver, 0f, Ease.Step));
            }

            var limp = new Pose { Squash = 0.25f, Drop = 0.45f * _leg, Head = 25f, Pitch = 15f, ArmStretch = 0.15f }
                .Arms(new Vector3(0.3f, -1f, 0.2f), new Vector3(0.2f, -1f, 0.25f));
            keys.Add(new Key(1.4f, limp, 0.1f, Ease.Snap));
            keys.Add(new Key(1.7f, default));
            return keys.ToArray();
        }

        // Finger wag (Tina tells someone off): leans back drawing breath, then leans in with the finger up and wags it on the
        // grid while the head tilts against it; ends on a firm nod.
        private static Key[] WagFingerKeys()
        {
            var breath = new Pose { Pitch = -10f, Head = -14f, Squash = -0.12f, HeadGrow = 0.1f };
            breath.RightArm = new Vector3(0.5f, -0.3f, 0.3f);
            breath.RightFore = new Vector3(0.2f, 0.9f, 0.2f);
            HandOnHip(ref breath);
            Pose Wag(float sign)
            {
                var pose = new Pose { Pitch = 22f, Head = 6f, HeadRoll = -14f * sign, Roll = 3f * sign, Squash = 0.04f, ArmStretch = 0.2f };
                // Hand up beside the hat, clear of the beard; the wag is wide enough to read at 8 m.
                pose.RightArm = new Vector3(0.6f, 0.35f, 0.7f);
                pose.RightFore = new Vector3(0.6f * sign, 1f, 0.1f);
                HandOnHip(ref pose);
                return pose;
            }

            var keys = new List<Key> { new(0f, default), new(0.16f, breath, 0.1f), new(T.WagFingerStart, Wag(1f), 0.12f, Ease.Hit) };
            for (var i = 1; i <= 8; i++)
                keys.Add(new Key(T.WagFingerStart + 0.12f + i * T.Grid, Wag(i % 2 == 0 ? 1f : -1f), 0f, Ease.Step));
            var nod = Wag(0f);
            nod.Head = 25f;
            nod.Squash = 0.1f;
            keys.Add(new Key(1.12f, nod, 0.15f, Ease.Snap));
            keys.Add(new Key(1.45f, default));
            return keys.ToArray();
        }

        // Shrug (an offer turned down): a quick sink, then everything pops up at once (palms up, head tilted, neck gone into
        // the shoulders) and holds; then the arms flop down with a little "meh" squash.
        private static Key[] ShrugKeys()
        {
            var sink = new Pose { Drop = 0.2f * _leg, Squash = 0.1f }.Arms(new Vector3(0.3f, -1f, 0.1f), new Vector3(0.3f, -1f, 0.2f));
            // No shoulder bones: the squash is what sinks the neck into the shoulders.
            var shrug = new Pose { Drop = -0.22f * _leg, Squash = 0.22f, HeadRoll = 28f, Head = -4f, Roll = -6f, Pitch = -6f, HandFlap = -35f, ArmStretch = 0.15f }
                .Arms(new Vector3(1f, -0.2f, 0.25f), new Vector3(0.85f, 0.55f, 0.35f));
            var flop = new Pose { Squash = 0.14f, Drop = 0.25f * _leg, Head = 14f, HeadRoll = 6f }
                .Arms(new Vector3(0.2f, -1f, 0f), new Vector3(0.15f, -1f, 0.05f));
            return new[]
            {
                new Key(0f, default), new Key(0.12f, sink), new Key(T.ShrugPop, shrug, 0.42f, Ease.Hit), new Key(0.82f, flop, 0f, Ease.Snap),
                new Key(0.95f, new Pose { Squash = -0.04f }), new Key(1.1f, default),
            };
        }

        // "¡Arre!" (riding another gnome's head, the living hat): crouches like a jockey, yells with the arm up and the head
        // swollen, then swings a lasso overhead on the grid while bouncing on the mount; ends back in the balance pose of
        // TorreArriba so it hands back to it without a pop. The feet stay planted (IK) on the head below.
        private static Key[] GiddyupKeys()
        {
            var crouch = Balanced();
            crouch.Drop = 0.5f * _leg;
            crouch.Squash = 0.15f;
            crouch.Pitch = 15f;
            var yell = new Pose { Drop = 0.2f * _leg, Squash = -0.25f, Pitch = -6f, Head = -25f, HeadGrow = 0.25f, ArmStretch = 0.5f };
            yell.RightArm = new Vector3(0.55f, 0.85f, 0.1f);
            yell.RightFore = new Vector3(0.1f, 1f, 0.05f);
            yell.LeftArm = new Vector3(0.3f, -0.3f, 1f);
            yell.LeftFore = new Vector3(0.1f, -0.15f, 1f);
            var keys = new List<Key> { new(0f, Balanced()), new(0.14f, crouch, 0.05f), new(T.GiddyupYell, yell, 0.12f, Ease.Hit) };
            for (var i = 0; i < 10; i++)
            {
                var a = Tau * i / 4f;
                var ride = new Pose
                {
                    Drop = (i % 2 == 0 ? 0.45f : 0.25f) * _leg, Squash = i % 2 == 0 ? 0.1f : -0.06f, Pitch = 18f, Head = -12f,
                    HeadRoll = i % 2 == 0 ? 5f : -5f, ArmStretch = 0.45f,
                };
                // The lasso circles outside the hat's silhouette.
                ride.RightArm = new Vector3(0.55f, 0.85f, 0.1f);
                ride.RightFore = new Vector3(1.3f * Mathf.Cos(a), 0.6f, 1.3f * Mathf.Sin(a));
                ride.LeftArm = new Vector3(0.3f, -0.35f, 1f);
                ride.LeftFore = new Vector3(0.1f, i % 2 == 0 ? -0.3f : 0f, 1f);
                keys.Add(new Key(0.5f + i * T.Grid, ride, 0f, Ease.Step));
            }

            keys.Add(new Key(1.3f, Balanced()));
            return keys.ToArray();
        }

        // Pull up from a ledge (the gnome above): kneels at the edge reaching down, hauls back trembling on the grid with the
        // head swollen, then yanks in one snap (on PullUpYank, the same moment as PulledUp) and nearly falls on its back.
        private static Key[] PullUpKeys()
        {
            var reach = new Pose { Drop = 0.6f * _leg, Pitch = 50f, Head = 10f, Squash = 0.25f, ArmStretch = 0.4f }
                .Arms(new Vector3(0.2f, -0.7f, 0.7f), new Vector3(0.1f, -0.9f, 0.4f));
            Pose Strain(float sign)
            {
                var pose = new Pose
                {
                    Drop = 0.55f * _leg, Pitch = 20f, Body = -12f, Head = -20f, HeadGrow = 0.22f, Squash = 0.2f, ArmStretch = 0.3f,
                    Roll = 4f * sign, HeadRoll = -6f * sign,
                }.Arms(new Vector3(0.2f, -0.4f, 0.9f), new Vector3(0.1f, -0.2f, 1f));
                pose.LeftToe = pose.RightToe = -20f;
                return pose;
            }

            var keys = new List<Key> { new(0f, default), new(0.14f, reach, 0.08f) };
            for (var i = 0; i < 5; i++)
                keys.Add(new Key(0.28f + i * T.Grid, Strain(i % 2 == 0 ? 1f : -1f), 0f, Ease.Step));
            var yank = new Pose { Drop = 0.1f * _leg, Body = -24f, Pitch = -15f, Head = -25f, Squash = -0.22f, ArmStretch = 0.25f, HeadGrow = 0.1f }
                .Arms(new Vector3(0.35f, 0.6f, 0.5f), new Vector3(0.25f, 0.9f, 0.2f));
            keys.Add(new Key(T.PullUpYank, yank, 0.12f, Ease.Hit));
            keys.Add(new Key(0.95f, new Pose { Squash = 0.12f, Drop = 0.25f * _leg, Head = 12f }));
            keys.Add(new Key(1.1f, default));
            return keys.ToArray();
        }

        // Pulled up (the gnome below): stretches up on the toes with the arms reaching, dangles kicking on the grid, shoots up
        // as a long rubber stretch on PullUpYank and tucks onto the ledge.
        private static Key[] PulledUpKeys()
        {
            var reach = new Pose { Drop = -0.3f * _leg, Squash = -0.25f, ArmStretch = 0.5f, Head = -30f }
                .Arms(new Vector3(0.15f, 1f, 0.2f), new Vector3(0.1f, 1f, 0.15f));
            reach.LeftToe = reach.RightToe = 40f;
            Pose Dangle(float sign)
            {
                var pose = new Pose { Squash = -0.3f, ArmStretch = 0.55f, Head = -25f, HeadGrow = 0.15f, Roll = 3f * sign }
                    .Arms(new Vector3(0.12f, 1f, 0.15f), new Vector3(0.08f, 1f, 0.1f));
                pose.LeftThigh = new Vector3(0.1f, -0.8f, 0.5f * sign);
                pose.RightThigh = new Vector3(0.1f, -0.8f, -0.5f * sign);
                pose.LeftShin = new Vector3(0f, -1f, -0.4f * sign);
                pose.RightShin = new Vector3(0f, -1f, 0.4f * sign);
                return pose;
            }

            var keys = new List<Key> { new(0f, default), new(0.12f, reach, 0.06f, Ease.Snap) };
            for (var i = 0; i < 7; i++)
                keys.Add(new Key(0.24f + i * T.Grid, Dangle(i % 2 == 0 ? 1f : -1f), 0f, Ease.Step));
            var shoot = new Pose { Squash = -0.45f, ArmStretch = 0.6f, LegStretch = 0.25f, Head = -20f, HeadGrow = 0.2f }
                .Arms(new Vector3(0.1f, 1f, 0.1f), new Vector3(0.05f, 1f, 0.05f))
                .Legs(new Vector3(0.05f, -1f, -0.2f), new Vector3(0f, -1f, -0.3f));
            keys.Add(new Key(T.PullUpYank, shoot, 0.06f, Ease.Hit));
            var tuck = new Pose { Squash = 0.3f, Drop = 0.5f * _leg, Head = 15f }.Arms(new Vector3(0.45f, 0.3f, 0.6f), new Vector3(0.3f, 0.5f, 0.6f));
            keys.Add(new Key(0.88f, tuck, 0.06f, Ease.Snap));
            keys.Add(new Key(1.1f, default));
            return keys.ToArray();
        }

        // ---------------- Graph ----------------

        /// <summary>
        /// Any State → gesture on its trigger. Back to locomotion at the end, cut short by moving or jumping like the taunt.
        /// The giddy-up only fires on top of a tower and goes back to TorreArriba (or to locomotion if the rider got off).
        /// </summary>
        private static void WireGestures(AnimatorStateMachine machine, Dictionary<string, AnimationClip> clips, AnimatorState locomotion,
            AnimatorState towerTop, System.Func<string, Motion, AnimatorState> add)
        {
            foreach (var (trigger, stateName, _) in Gestures)
            {
                var state = add(stateName, clips[stateName]);
                if (trigger == GiddyupTrigger)
                {
                    var onTop = machine.AddAnyStateTransition(state);
                    onTop.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                    onTop.AddCondition(AnimatorConditionMode.If, 0f, "TowerTop");
                    onTop.hasExitTime = false;
                    onTop.duration = 0.06f;
                    onTop.canTransitionToSelf = false;
                    Exit(state, towerTop, 0.95f, 0.15f).AddCondition(AnimatorConditionMode.If, 0f, "TowerTop");
                    To(state, locomotion, "TowerTop", false, 0.1f);
                    continue;
                }

                AnyTo(machine, state, trigger, trigger == "Stiff" ? 0.02f : 0.06f);
                Exit(state, locomotion, 0.95f);
                if (Uncancellable.Contains(trigger))
                    continue;
                When(state, locomotion, "Movement", AnimatorConditionMode.Greater, 0.05f, 0.1f);
                To(state, locomotion, "IsJump", true, 0.05f);
            }
        }
    }
}
