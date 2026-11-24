using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Rubber-hose locomotion for the gnome, in the spirit of 1930s cartoons: a bounce on every step (squash on contact,
    /// stretch while passing), feet drawing ellipses, windmill arms, a head that follows a beat late, plus a stretched jump,
    /// a flailing fall, a splat landing and a taunt emote. Built by the same pose solver as the cooperative moves.
    /// </summary>
    public static partial class GnomeCoopAnimations
    {
        private const string TauntState = "Burla";

        // World height of the gnome in a match (m) and its speeds (PlayerMovement: walk 2, sprint 3.5). The step length is
        // limited by the short legs, so the cycle is as fast as the cartoon allows without turning into a blur.
        private const float GameHeight = 0.4f;
        private const float WalkSpeed = 2f;
        private const float RunSpeed = 3.5f;

        private struct Gait
        {
            public float Stride, Lift, BaseDrop, Bounce, Squash, Lean, Swing, Elbow, Roll, Yaw, Sway, HeadBob, ArmsOut, MinCycle;
        }

        private static void BuildCartoon(Rig rig)
        {
            var leg = rig.LegLength / rig.Height;
            var walk = new Gait
            {
                Stride = 0.95f * leg, Lift = 0.6f * leg, BaseDrop = 0.1f * leg, Bounce = 0.3f * leg, Squash = 0.1f, Lean = 6f, Swing = 60f,
                Elbow = 55f, Roll = 7f, Yaw = 16f, Sway = 0.035f, HeadBob = 9f, ArmsOut = 0.6f, MinCycle = 0.24f,
            };
            var run = new Gait
            {
                Stride = 1.25f * leg, Lift = 0.9f * leg, BaseDrop = -0.05f * leg, Bounce = 0.38f * leg, Squash = 0.15f, Lean = 22f, Swing = 85f,
                Elbow = 85f, Roll = 4f, Yaw = 22f, Sway = 0.015f, HeadBob = 11f, ArmsOut = 0.45f, MinCycle = 0.17f,
            };

            var clips = new Dictionary<string, AnimationClip>
            {
                ["Walk"] = Save(rig, "Gnomo_Andar", Cycle(walk, WalkSpeed), true),
                ["Run"] = Save(rig, "Gnomo_Correr", Cycle(run, RunSpeed), true),
                ["JumpUp"] = Save(rig, "Gnomo_Salto", JumpKeys(), false),
                ["Fall"] = Save(rig, "Gnomo_Caida", FallKeys(), true),
                ["Land"] = Save(rig, "Gnomo_Aterrizaje", LandKeys(), false),
                [TauntState] = Save(rig, "Gnomo_Burla", TauntKeys(), false),
            };
            WireCartoon(clips);
            Debug.Log($"[GnomeCoopAnimations] leg {leg:0.00} of the height; walk {clips["Walk"].length:0.00} s, run {clips["Run"].length:0.00} s per cycle.");
        }

        // ---------------- Walk and run ----------------

        private static Key[] Cycle(Gait gait, float speed)
        {
            // The planted foot sweeps 2 strides per half cycle: speed = 4 * stride * height / cycle.
            var cycle = Mathf.Max(4f * gait.Stride * GameHeight / speed, gait.MinCycle);
            const int samples = 12;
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
            var tau = Mathf.PI * 2f;
            var contact = Mathf.Cos(2f * tau * phase); // 1 when a foot lands, -1 while passing
            var late = Mathf.Cos(2f * tau * (phase - 0.08f)); // the head follows a beat later
            var side = Mathf.Sin(tau * phase);
            var pose = new Pose
            {
                Drop = gait.BaseDrop + gait.Bounce * contact,
                Squash = gait.Squash * contact,
                Pitch = gait.Lean + 4f * contact,
                Roll = gait.Roll * side,
                Yaw = gait.Yaw * Mathf.Cos(tau * phase),
                Shift = -gait.Sway * side,
                Head = gait.HeadBob * late - gait.Lean * 0.6f,
                HeadRoll = -gait.Roll * 0.8f * side,
            };

            FootPath(gait, phase, out pose.LeftFoot, out pose.LeftToe);
            FootPath(gait, (phase + 0.5f) % 1f, out pose.RightFoot, out pose.RightToe);

            // Arms swing against the legs: the left arm is back when the left foot is forward.
            var swing = -gait.Swing * Mathf.Cos(tau * phase);
            ArmSwing(gait, swing, out pose.LeftArm, out pose.LeftFore);
            ArmSwing(gait, -swing, out pose.RightArm, out pose.RightFore);
            return pose;
        }

        // Ellipse: the foot slides back on the ground for half the cycle and arcs forward through the air for the other half.
        private static void FootPath(Gait gait, float a, out Vector3 offset, out float toe)
        {
            var tau = Mathf.PI * 2f;
            var z = gait.Stride * Mathf.Cos(tau * a);
            var y = a < 0.5f ? 0f : gait.Lift * Mathf.Sin(tau * (a - 0.5f));
            offset = new Vector3(0f, y, z);
            // Heel strike (toes up) on contact, push off with the toes at the end of the stance, toes trail in the swing.
            toe = a < 0.5f ? Mathf.Lerp(-25f, 40f, a * 2f) : Mathf.Lerp(40f, -25f, (a - 0.5f) * 2f);
        }

        private static void ArmSwing(Gait gait, float degrees, out Vector3 arm, out Vector3 fore)
        {
            var r = degrees * Mathf.Deg2Rad;
            var e = (degrees + gait.Elbow) * Mathf.Deg2Rad;
            arm = new Vector3(gait.ArmsOut, -Mathf.Cos(r), Mathf.Sin(r));
            fore = new Vector3(gait.ArmsOut * 0.5f, -Mathf.Cos(e), Mathf.Sin(e));
        }

        // ---------------- Jump, fall, land ----------------

        // Leaves the ground stretched like a rubber band, arms reaching up, then tucks the knees.
        private static Key[] JumpKeys()
        {
            var launch = new Pose { Squash = -0.22f, Head = -18f, Pitch = -4f }
                .Arms(new Vector3(0.15f, 1f, 0.15f), new Vector3(0.1f, 1f, 0.1f))
                .Legs(new Vector3(0.05f, -1f, -0.1f), new Vector3(0f, -1f, -0.25f));
            launch.LeftToe = launch.RightToe = 40f;
            var rise = launch;
            rise.Squash = -0.12f;
            var tuck = new Pose { Squash = -0.04f, Head = -8f }
                .Arms(new Vector3(0.45f, 0.8f, 0.15f), new Vector3(0.3f, 0.9f, 0.3f))
                .Legs(new Vector3(0.08f, -0.6f, 0.8f), new Vector3(0f, -1f, -0.15f));
            return new[] { new Key(0f, launch), new Key(0.16f, rise), new Key(0.42f, tuck) };
        }

        // Hangs in the air: arms flapping overhead, waggling hands, legs pedalling, looking down at the drop.
        private static Pose Flail(float phase)
        {
            var tau = Mathf.PI * 2f;
            var s = Mathf.Sin(tau * phase);
            var c = Mathf.Cos(tau * phase);
            var pose = new Pose { Squash = -0.06f, Head = 22f, Body = -8f, HandFlap = 35f * s, HeadRoll = 6f * s };
            pose.LeftArm = new Vector3(0.6f, 0.85f, 0.25f + 0.45f * s);
            pose.RightArm = new Vector3(0.6f, 0.85f, 0.25f - 0.45f * s);
            pose.LeftFore = pose.LeftArm + new Vector3(-0.1f, 0.4f, 0f);
            pose.RightFore = pose.RightArm + new Vector3(-0.1f, 0.4f, 0f);
            pose.LeftThigh = new Vector3(0.1f, -0.7f, 0.55f * s);
            pose.RightThigh = new Vector3(0.1f, -0.7f, -0.55f * s);
            pose.LeftShin = new Vector3(0f, -1f, -0.6f * c);
            pose.RightShin = new Vector3(0f, -1f, 0.6f * c);
            return pose;
        }

        private static Key[] FallKeys()
        {
            const int samples = 8;
            const float cycle = 0.36f;
            var keys = new Key[samples + 1];
            for (var i = 0; i <= samples; i++)
                keys[i] = new Key(cycle * i / samples, Flail((float)i / samples % 1f));
            return keys;
        }

        // Splat: the body flattens on impact with the arms flung out, overshoots into a stretch, then settles.
        private static Key[] LandKeys()
        {
            var touch = new Pose { Squash = -0.05f, Head = 15f }
                .Arms(new Vector3(0.7f, 0.6f, 0.2f), new Vector3(0.5f, 0.8f, 0.2f))
                .Legs(new Vector3(0.1f, -1f, 0.2f), new Vector3(0f, -1f, 0f));
            var splat = new Pose { Drop = 0.15f, Squash = 0.34f, Pitch = 14f, Head = 18f }
                .Arms(new Vector3(1f, 0.15f, 0.1f), new Vector3(1f, 0.35f, 0.1f));
            splat.LeftFoot = splat.RightFoot = new Vector3(0.06f, 0f, 0f);
            var spring = new Pose { Drop = -0.03f, Squash = -0.1f, Pitch = -5f, Head = -6f }
                .Arms(new Vector3(0.6f, 0.4f, 0f), new Vector3(0.4f, 0.7f, 0f));
            var settle = new Pose { Squash = 0.03f, Drop = 0.02f };
            return new[] { new Key(0f, touch), new Key(0.06f, splat), new Key(0.2f, spring), new Key(0.32f, settle), new Key(0.42f, default) };
        }

        // ---------------- Emote ----------------

        // Taunt: thumbs to the ears, waggle the hands, wiggle the hips with little hops, then stick the face out.
        private static Key[] TauntKeys()
        {
            var ears = new Pose { Head = -5f, Squash = 0.06f, Drop = 0.03f }
                .Arms(new Vector3(0.9f, 0.6f, -0.1f), new Vector3(-0.45f, 0.9f, 0.1f));
            var keys = new List<Key> { new(0f, default), new(0.2f, ears) };
            for (var i = 0; i < 10; i++)
            {
                var sign = i % 2 == 0 ? 1f : -1f;
                var wiggle = ears;
                wiggle.HandFlap = 45f * sign;
                wiggle.HeadRoll = 14f * sign;
                wiggle.HeadYaw = 10f * sign;
                wiggle.Shift = 0.045f * sign;
                wiggle.Roll = -7f * sign;
                wiggle.Drop = i % 4 == 1 ? -0.05f : 0.03f;
                wiggle.Squash = i % 4 == 1 ? -0.1f : 0.06f;
                keys.Add(new Key(0.3f + i * 0.1f, wiggle));
            }

            var raspberry = ears;
            raspberry.Pitch = 26f;
            raspberry.Head = 22f;
            raspberry.Squash = -0.1f;
            raspberry.Drop = 0f;
            keys.Add(new Key(1.45f, raspberry));
            keys.Add(new Key(1.7f, raspberry));
            keys.Add(new Key(1.95f, default));
            return keys.ToArray();
        }

        // ---------------- Controller ----------------

        private static void WireCartoon(Dictionary<string, AnimationClip> clips)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            EnsureParameter(controller, "Taunt", AnimatorControllerParameterType.Trigger);
            var machine = controller.layers[0].stateMachine;

            foreach (var any in machine.anyStateTransitions)
            {
                if (any.destinationState != null && any.destinationState.name == TauntState)
                    machine.RemoveAnyStateTransition(any);
            }

            AnimatorState locomotion = null;
            foreach (var child in machine.states)
            {
                var state = child.state;
                switch (state.name)
                {
                    case TauntState:
                        machine.RemoveState(state);
                        continue;
                    case "Locomotion":
                        locomotion = state;
                        if (state.motion is BlendTree tree)
                        {
                            // Idle stays; walk gets its own cycle at 0.25 instead of half idle, half run.
                            var idle = tree.children.Length > 0 ? tree.children[0].motion : null;
                            tree.children = new[]
                            {
                                new ChildMotion { motion = idle, threshold = 0f, timeScale = 1f },
                                new ChildMotion { motion = clips["Walk"], threshold = 0.25f, timeScale = 1f },
                                new ChildMotion { motion = clips["Run"], threshold = 0.5f, timeScale = 1f },
                            };
                            tree.useAutomaticThresholds = false;
                            EditorUtility.SetDirty(tree);
                        }
                        break;
                    case "JumpUp":
                        state.motion = clips["JumpUp"];
                        state.speed = 1f;
                        break;
                    case "Fall":
                        state.motion = clips["Fall"];
                        state.speed = 1f;
                        break;
                    case "Land":
                        state.motion = clips["Land"];
                        state.speed = 1f;
                        foreach (var transition in state.transitions)
                        {
                            if (transition.hasExitTime)
                                transition.exitTime = 0.72f;
                        }
                        break;
                }
            }

            var taunt = AddState(machine, TauntState, clips[TauntState], new Vector3(560f, 240f));
            AnyTo(machine, taunt, "Taunt", 0.1f);
            Exit(taunt, locomotion, 0.94f);
            // Walking or jumping cancels the taunt.
            var walkAway = taunt.AddTransition(locomotion);
            walkAway.AddCondition(AnimatorConditionMode.Greater, 0.05f, "Movement");
            walkAway.hasExitTime = false;
            walkAway.duration = 0.12f;
            To(taunt, locomotion, "IsJump", true, 0.08f);
            EditorUtility.SetDirty(controller);
        }
    }
}
