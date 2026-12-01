using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BetterTogether.Cinematics.Intro
{
    /// <summary>Track of <see cref="IntroPoseClip"/>s bound to the old-man puppet.</summary>
    [TrackColor(0.95f, 0.95f, 0.95f)]
    [TrackClipType(typeof(IntroPoseClip))]
    [TrackBindingType(typeof(ViejitoPuppet))]
    public class IntroPoseTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            var mixer = ScriptPlayable<IntroPoseMixer>.Create(graph, inputCount);
            mixer.GetBehaviour().Picker = new IntroClipPicker(GetClips(), go != null ? go.GetComponent<PlayableDirector>() : null);
            return mixer;
        }

        public override void GatherProperties(PlayableDirector director, IPropertyCollector driver)
        {
            if (director.GetGenericBinding(this) is not ViejitoPuppet puppet)
                return;
            // Editor-time only (preview bookkeeping), never per frame.
            foreach (var part in puppet.GetComponentsInChildren<Transform>(true))
            {
                driver.AddFromName<Transform>(part.gameObject, "m_LocalPosition");
                driver.AddFromName<Transform>(part.gameObject, "m_LocalRotation");
                driver.AddFromName<Transform>(part.gameObject, "m_LocalScale");
                driver.AddFromName(part.gameObject, "m_IsActive");
            }
        }
    }

    public class IntroPoseMixer : PlayableBehaviour
    {
        public IntroClipPicker Picker;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (playerData is not ViejitoPuppet puppet || Picker == null)
                return;
            var index = Picker.Pick(Picker.Time(playable), out _, out var seconds);
            if (index < 0 || Picker[index].asset is not IntroPoseClip clip)
                return;
            puppet.ShowLegs(clip.Legs);
            puppet.Crooked = clip.Crooked;
            var length = (float)Picker[index].duration;
            if (clip.LiftRange)
                puppet.GlassesLift = Mathf.LerpUnclamped(clip.LiftFrom, clip.LiftTo, IntroEasing.Evaluate(clip.LiftEase, length > 0f ? seconds / length : 1f));
            else
                puppet.GlassesLift = clip.GlassesLift > 0f && length > 0f ? clip.GlassesLift * Mathf.Sin(Mathf.Clamp01(seconds / length) * Mathf.PI) : 0f;
            if (clip.TossRange)
            {
                var k = IntroEasing.Evaluate(clip.LiftEase, length > 0f ? seconds / length : 1f);
                puppet.GlassesToss = Vector3.LerpUnclamped(clip.TossFrom, clip.TossTo, k);
                puppet.GlassesSpin = Vector3.LerpUnclamped(clip.SpinFrom, clip.SpinTo, k);
            }
            else
            {
                puppet.GlassesToss = Vector3.zero;
                puppet.GlassesSpin = Vector3.zero;
            }

            puppet.Evaluate(clip.Pose, seconds * clip.Speed);
        }
    }
}
