using BetterTogether.Audio;
using UnityEngine;

namespace BetterTogether.Cinematics
{
    /// <summary>
    /// Default sounds of the prank cinematic (PrankCinematic builds itself at runtime when the scene has none, so it had no sounds at
    /// all). Loaded from Resources/PrankCinematicSounds; a sound set on the PrankCinematic component itself wins over these. Every
    /// field may be empty: an empty cue is skipped, so the hooks can wait for the real audio (see Docs/cinematica-miel.md).
    /// </summary>
    [CreateAssetMenu(fileName = "PrankCinematicSounds", menuName = "Better Together/Audio/Prank Cinematic Sounds")]
    public sealed class PrankCinematicSounds : ScriptableObject
    {
        public const string ResourcePath = "PrankCinematicSounds";

        [Tooltip("The honey splatting on his face.")]
        public SoundCue Splat;
        [Tooltip("A drop of honey falling off his chin while he holds the reaction (a small 'plip').")]
        public SoundCue Drip;
        [Tooltip("His yelp when he bolts from the bees (placeholder until there is a real scream).")]
        public SoundCue Yelp;
        [Tooltip("The comic stamp slamming onto the screen at the end.")]
        public SoundCue Stamp;
        [Tooltip("Buzz of the swarm, looped while the bees are out (a seamless loop works best).")]
        public AudioClip BuzzLoop;

        [Tooltip("The jet of honey leaving the engine (a wet 'splort').")]
        public SoundCue Squirt;

        private static PrankCinematicSounds _loaded;
        private static bool _tried;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _loaded = null;
            _tried = false;
        }

        /// <summary>The project's defaults, or null if the asset is missing.</summary>
        public static PrankCinematicSounds Defaults
        {
            get
            {
                if (!_tried)
                {
                    _tried = true;
                    _loaded = Resources.Load<PrankCinematicSounds>(ResourcePath);
                }

                return _loaded;
            }
        }
    }
}
