using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BetterTogether.Cinematics.Intro
{
    /// <summary>What a screen clip draws over the picture.</summary>
    public enum IntroScreenKind
    {
        /// <summary>Animatic slate: shot number, framing, action and sound (review aid, hidden in the final cut).</summary>
        Slate,
        /// <summary>Comic sound effect (BOING!, SPLAT!...) or symbol (?, !?).</summary>
        Word,
        /// <summary>Point of view through his glasses: two-lens mask with bottle rings, far things blurred.</summary>
        Glasses,
        /// <summary>Classic cartoon iris closing on a point (From and To are the radius, in screen heights).</summary>
        Iris,
        /// <summary>Coloured tint over the picture (Colour; From and To are the opacity): golden slow motion, a falling shadow.</summary>
        Tint,
        /// <summary>Black fade (From and To are the opacity).</summary>
        Fade,
        /// <summary>White flash that fades out (camera flash, impact frame).</summary>
        Flash,
        /// <summary>The game title dropping in and bouncing.</summary>
        Title,
    }

    /// <summary>A 2D element of the intro drawn by <see cref="IntroScreen"/>.</summary>
    [Serializable]
    public class IntroScreenClip : PlayableAsset, ITimelineClipAsset
    {
        [Tooltip("What this clip draws.")]
        public IntroScreenKind Kind = IntroScreenKind.Word;
        [Tooltip("Text of the slate, the word or the title.")]
        [TextArea(2, 5)] public string Text;
        [Tooltip("Colour of the word.")]
        public Color Colour = new(1f, 0.6f, 0.1f, 1f);
        [Tooltip("Position on screen (0..1 from the bottom-left): the word's centre or the iris centre.")]
        public Vector2 Position = new(0.5f, 0.5f);
        [Tooltip("Draw the word on a jagged comic burst (loud sounds); off for small marks such as ?, ! or a whisper.")]
        public bool Burst = true;
        [Tooltip("Size of the word (1 = 140 px on a 1080 p canvas).")]
        public float Size = 1f;
        [Tooltip("Tilt of the word (degrees).")]
        public float Tilt = -8f;
        [Tooltip("Start value: iris radius (screen heights) or fade opacity.")]
        public float From = 1f;
        [Tooltip("End value: iris radius (screen heights) or fade opacity.")]
        public float To;
        [Tooltip("Easing between From and To.")]
        public IntroEase Ease = IntroEase.InOut;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);
    }
}
