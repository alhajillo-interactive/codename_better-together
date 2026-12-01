using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BetterTogether.Cinematics.Intro
{
    /// <summary>Which layer of <see cref="IntroScreen"/> a track drives. Each track clears its own layer every frame.</summary>
    public enum IntroScreenChannel { Slate, Words, Overlay }

    /// <summary>Track of <see cref="IntroScreenClip"/>s bound to the intro's screen (slate, comic words, overlays).</summary>
    [TrackColor(0.2f, 0.75f, 0.85f)]
    [TrackClipType(typeof(IntroScreenClip))]
    [TrackBindingType(typeof(IntroScreen))]
    public class IntroScreenTrack : TrackAsset
    {
        [Tooltip("Layer of the screen this track drives.")]
        public IntroScreenChannel Channel = IntroScreenChannel.Words;

        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            var mixer = ScriptPlayable<IntroScreenMixer>.Create(graph, inputCount);
            var behaviour = mixer.GetBehaviour();
            behaviour.Picker = new IntroClipPicker(GetClips(), go != null ? go.GetComponent<PlayableDirector>() : null);
            behaviour.Channel = Channel;
            return mixer;
        }
    }

    public class IntroScreenMixer : PlayableBehaviour
    {
        public IntroClipPicker Picker;
        public IntroScreenChannel Channel;

        private IntroScreen _screen;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (playerData is not IntroScreen screen || Picker == null)
                return;
            _screen = screen;
            screen.Clear(Channel);
            var time = Picker.Time(playable);
            var slot = 0;
            for (var i = 0; i < Picker.Count; i++)
            {
                if (!Picker.Active(i, time, out var progress, out var seconds) || Picker[i].asset is not IntroScreenClip clip)
                    continue;
                screen.Show(clip, slot++, progress, seconds, (float)Picker[i].duration);
            }
        }

        public override void OnPlayableDestroy(Playable playable)
        {
            if (_screen != null)
                _screen.Clear(Channel);
        }
    }
}
