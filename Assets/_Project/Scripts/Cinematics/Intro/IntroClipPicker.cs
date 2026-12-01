using System.Collections.Generic;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BetterTogether.Cinematics.Intro
{
    /// <summary>
    /// Picks the clip of a track that owns a timeline time, so every frame is fully determined by the time alone (scrubbing
    /// backwards or jumping to a shot gives the same pose as playing through). Inside a clip that clip wins; in a gap the last
    /// clip that ended holds its end pose; before the first clip, the first one holds its start pose. Clips are cached once
    /// when the track builds its mixer, so picking allocates nothing.
    /// </summary>
    public sealed class IntroClipPicker
    {
        private readonly TimelineClip[] _clips;
        private readonly PlayableDirector _director;

        public IntroClipPicker(IEnumerable<TimelineClip> clips, PlayableDirector director)
        {
            var list = new List<TimelineClip>(clips);
            list.Sort((a, b) => a.start.CompareTo(b.start));
            _clips = list.ToArray();
            _director = director;
        }

        public int Count => _clips.Length;

        public TimelineClip this[int i] => _clips[i];

        /// <summary>Current timeline time (the director's, which also drives preview scrubbing in the editor).</summary>
        public double Time(Playable playable) => _director != null ? _director.time : playable.GetTime();

        /// <summary>Index of the clip that owns <paramref name="time"/>, and how far through it (0..1) and in seconds.</summary>
        public int Pick(double time, out float progress, out float seconds)
        {
            progress = 0f;
            seconds = 0f;
            if (_clips.Length == 0)
                return -1;

            var held = -1;
            for (var i = 0; i < _clips.Length; i++)
            {
                var clip = _clips[i];
                if (time < clip.start)
                    break;
                if (time < clip.end)
                {
                    seconds = (float)(time - clip.start);
                    progress = clip.duration > 0.0001 ? (float)((time - clip.start) / clip.duration) : 1f;
                    return i;
                }

                held = i;
            }

            if (held < 0)
                return 0;
            progress = 1f;
            seconds = (float)_clips[held].duration;
            return held;
        }

        /// <summary>Every clip active at <paramref name="time"/> (for tracks whose clips may overlap, such as comic words).</summary>
        public bool Active(int i, double time, out float progress, out float seconds)
        {
            var clip = _clips[i];
            seconds = (float)(time - clip.start);
            progress = clip.duration > 0.0001 ? seconds / (float)clip.duration : 1f;
            return time >= clip.start && time < clip.end;
        }
    }
}
