using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BetterTogether.Cinematics.Intro
{
    /// <summary>
    /// One move of an actor, prop or camera in the intro: from one local pose to another with an ease, an optional jump arc,
    /// squash, lens (FOV and dutch, for cameras) and a deterministic shake. Editable in the Timeline inspector.
    /// </summary>
    [Serializable]
    public class IntroMoveClip : PlayableAsset, ITimelineClipAsset
    {
        [Tooltip("Animate the local position.")]
        public bool Position = true;
        [Tooltip("Local position at the start of the clip.")]
        public Vector3 FromPosition;
        [Tooltip("Local position at the end of the clip.")]
        public Vector3 ToPosition;
        [Tooltip("Extra height at the middle of the move (a parabola, for jumps and flights).")]
        public float Arc;

        [Tooltip("Animate the local rotation (Euler angles are interpolated, so 720 spins twice).")]
        public bool Rotation = true;
        [Tooltip("Local Euler angles at the start.")]
        public Vector3 FromEuler;
        [Tooltip("Local Euler angles at the end.")]
        public Vector3 ToEuler;

        [Tooltip("Animate the local scale (squash and stretch).")]
        public bool Scale;
        [Tooltip("Local scale at the start.")]
        public Vector3 FromScale = Vector3.one;
        [Tooltip("Local scale at the end.")]
        public Vector3 ToScale = Vector3.one;

        [Tooltip("Animate the lens of a CinemachineCamera on the same object (field of view and dutch).")]
        public bool Lens;
        [Tooltip("Vertical field of view at the start (degrees).")]
        public float FromFov = 40f;
        [Tooltip("Vertical field of view at the end (degrees).")]
        public float ToFov = 40f;
        [Tooltip("Dutch roll at the start (degrees).")]
        public float FromDutch;
        [Tooltip("Dutch roll at the end (degrees).")]
        public float ToDutch;

        [Tooltip("Easing of the whole move.")]
        public IntroEase Ease = IntroEase.InOut;
        [Tooltip("Shake amplitude in metres (impacts, handheld chaos). Deterministic, so scrubbing repeats it.")]
        public float Shake;
        [Tooltip("Shake frequency (Hz).")]
        public float ShakeFrequency = 18f;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);
    }
}
