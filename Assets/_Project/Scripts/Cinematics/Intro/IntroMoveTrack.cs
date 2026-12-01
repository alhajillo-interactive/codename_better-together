using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BetterTogether.Cinematics.Intro
{
    /// <summary>Track of <see cref="IntroMoveClip"/>s bound to a Transform. Every frame is a pure function of the timeline time.</summary>
    [TrackColor(0.95f, 0.55f, 0.2f)]
    [TrackClipType(typeof(IntroMoveClip))]
    [TrackBindingType(typeof(Transform))]
    public class IntroMoveTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            var mixer = ScriptPlayable<IntroMoveMixer>.Create(graph, inputCount);
            mixer.GetBehaviour().Picker = new IntroClipPicker(GetClips(), go != null ? go.GetComponent<PlayableDirector>() : null);
            return mixer;
        }

        public override void GatherProperties(PlayableDirector director, IPropertyCollector driver)
        {
            if (director.GetGenericBinding(this) is not Transform target)
                return;
            driver.AddFromName<Transform>(target.gameObject, "m_LocalPosition");
            driver.AddFromName<Transform>(target.gameObject, "m_LocalRotation");
            driver.AddFromName<Transform>(target.gameObject, "m_LocalScale");
            if (target.TryGetComponent<CinemachineCamera>(out var camera))
            {
                driver.AddFromName<CinemachineCamera>(camera.gameObject, "Lens.FieldOfView");
                driver.AddFromName<CinemachineCamera>(camera.gameObject, "Lens.Dutch");
            }
        }
    }

    public class IntroMoveMixer : PlayableBehaviour
    {
        public IntroClipPicker Picker;

        private Transform _target;
        private CinemachineCamera _camera;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (playerData is not Transform target || Picker == null)
                return;
            if (target != _target)
            {
                _target = target;
                _camera = target.GetComponent<CinemachineCamera>();
            }

            var time = Picker.Time(playable);
            var index = Picker.Pick(time, out var progress, out var seconds);
            if (index < 0 || Picker[index].asset is not IntroMoveClip clip)
                return;

            var k = IntroEasing.Evaluate(clip.Ease, progress);
            if (clip.Position)
            {
                var position = Vector3.LerpUnclamped(clip.FromPosition, clip.ToPosition, k);
                position.y += clip.Arc * 4f * progress * (1f - progress);
                if (clip.Shake > 0f && progress < 1f)
                {
                    var f = seconds * clip.ShakeFrequency;
                    var fade = 1f - progress;
                    position += new Vector3(Mathf.PerlinNoise(f, 0.1f) - 0.5f, Mathf.PerlinNoise(0.3f, f) - 0.5f, Mathf.PerlinNoise(f, 0.7f) - 0.5f)
                                * (2f * clip.Shake * fade);
                }

                target.localPosition = position;
            }

            if (clip.Rotation)
                target.localRotation = Quaternion.Euler(Vector3.LerpUnclamped(clip.FromEuler, clip.ToEuler, k));
            if (clip.Scale)
                target.localScale = Vector3.LerpUnclamped(clip.FromScale, clip.ToScale, k);
            if (clip.Lens && _camera != null)
            {
                var lens = _camera.Lens;
                lens.FieldOfView = Mathf.Clamp(Mathf.LerpUnclamped(clip.FromFov, clip.ToFov, k), 1f, 170f);
                lens.Dutch = Mathf.LerpUnclamped(clip.FromDutch, clip.ToDutch, k);
                _camera.Lens = lens;
            }
        }
    }
}
