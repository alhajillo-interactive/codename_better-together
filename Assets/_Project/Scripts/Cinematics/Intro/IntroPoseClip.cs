using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BetterTogether.Cinematics.Intro
{
    /// <summary>A pose of the provisional old-man puppet held for the length of the clip.</summary>
    [Serializable]
    public class IntroPoseClip : PlayableAsset, ITimelineClipAsset
    {
        [Tooltip("Puppet pose during the clip.")]
        public PuppetPose Pose = PuppetPose.Idle;
        [Tooltip("Glasses knocked crooked (0 straight, 1 crooked).")]
        [Range(0f, 1f)] public float Crooked;
        [Tooltip("Peak height (m) the glasses jump off his nose during the clip: up and back down in one arc. 0 = they stay put.")]
        public float GlassesLift;
        [Tooltip("If set, the glasses height goes from LiftFrom to LiftTo (m) with LiftEase over the clip, instead of the up-and-down arc.")]
        public bool LiftRange;
        public float LiftFrom;
        public float LiftTo;
        public IntroEase LiftEase = IntroEase.Linear;
        [Tooltip("If set, the glasses are tossed off the head: offset (head-local, m) and extra rotation (euler) go From -> To with LiftEase.")]
        public bool TossRange;
        public Vector3 TossFrom;
        public Vector3 TossTo;
        public Vector3 SpinFrom;
        public Vector3 SpinTo;
        [Tooltip("Show the legs (hidden while he sits inside the cab).")]
        public bool Legs = true;
        [Tooltip("Speed of the pose's own motion (the slow-motion shot slows it down).")]
        public float Speed = 1f;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);
    }
}
