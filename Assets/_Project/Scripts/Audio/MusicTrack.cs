using UnityEngine;

namespace BetterTogether.Audio
{
    /// <summary>
    /// A long looping piece: music (<see cref="AudioManager.PlayMusic"/>) or a background ambience bed
    /// (<see cref="AudioManager.PlayAmbience"/>). Create with Create > Better Together > Audio > Music Track;
    /// switching tracks crossfades automatically.
    /// </summary>
    [CreateAssetMenu(fileName = "Music_", menuName = "Better Together/Audio/Music Track")]
    public class MusicTrack : ScriptableObject
    {
        [Tooltip("Optional first version that plays once before Clip (the song's first take); then Clip loops.")]
        public AudioClip Intro;
        public AudioClip Clip;
        [Tooltip("Relative volume of this track, before the player's music volume setting.")]
        [Range(0f, 1f)] public float Volume = 1f;
        public bool Loop = true;
    }
}
