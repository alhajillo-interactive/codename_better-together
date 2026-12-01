// Small helpers for the animation "strikes" of acts 1-2 (C2.A1): anticipation, holds, vibration, per-eye blinks.
using BetterTogether.Cinematics.Intro;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        /// <summary>Scale of the rabbit's root (it is built at 1.4), as multipliers of that.</summary>
        private static Vector3 RabbitScale(float x, float y, float z) => new Vector3(x, y, z) * 1.4f;

        /// <summary>A part vibrating between two poses at <paramref name="hz"/> for part of a cut (fear, rigid holds).</summary>
        private static void Shiver(Transform part, Cut cut, Vector3 a, Vector3 b, float hz, float from, float to)
        {
            var swings = Mathf.Max(2, Mathf.RoundToInt(2f * hz * (to - from) * (float)cut.Duration));
            Wave(part, cut, a, b, swings, from, to);
        }

        private static Transform RabbitEye(string name) => _rabbitEyes.Find(name);

        private static Transform RabbitPupils(string name) => _rabbitPupils.transform.Find(name);

        /// <summary>The scale of an eye white (they carry their own size) with its height multiplied by <paramref name="open"/>.</summary>
        private static Vector3 EyeWhite(float open) => new(0.135f, 0.155f * open, 0.1f);

        /// <summary>One of the rabbit's eyes opens or closes on its own (white + pupil), 1 = open, <see cref="ShutEye"/> = shut.</summary>
        private static void OpenEye(bool right, Cut cut, float fromOpen, float toOpen, IntroEase ease, float from, float to)
        {
            Squash(RabbitEye(right ? "OjoD" : "OjoI"), cut, EyeWhite(fromOpen), EyeWhite(toOpen), ease, from, to);
            Squash(RabbitPupils(right ? "PupilasD" : "PupilasI"), cut, new Vector3(1f, fromOpen, 1f), new Vector3(1f, toOpen, 1f), ease, from, to);
        }

        /// <summary>Local Y of the rabbit jaw pivot when it rests on the asphalt (head pivot at 0.5, teeth 0.061 under the jaw pivot).</summary>
        private const float JawFloorY = -0.46f;

        /// <summary>Height of a shut eye (the whole pivot is 1.1 x 0.1 when he is "asleep").</summary>
        private const float ShutEye = 0.0909f;
    }
}
