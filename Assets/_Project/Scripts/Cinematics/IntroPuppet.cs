using UnityEngine;

namespace BetterTogether.Cinematics
{
    /// <summary>Poses the old man takes in the intro. The director (and the intro Timeline) only ever asks for these.</summary>
    public enum PuppetPose { Idle, Drive, ReadMap, Flail, Starfish, Lying, Walk, Throw, FixGlasses, LookAround, Sit, Phone, PhoneUp, Menace, Rage }

    /// <summary>
    /// What the intro director needs from the old man, whatever he is made of (the provisional rigid puppet or the final
    /// camper model). The director owns the clock: it calls <see cref="Tick"/> with cinematic time (slow motion slows him
    /// too) and the Timeline calls <see cref="Evaluate"/> with an absolute time. Presentation only: no physics, no network.
    /// </summary>
    public abstract class IntroPuppet : MonoBehaviour
    {
        private float _crooked;

        /// <summary>Current pose; the director changes it.</summary>
        public PuppetPose Pose { get; set; } = PuppetPose.Idle;

        /// <summary>0 = glasses straight, 1 = knocked crooked; eased back by the director.</summary>
        public float Crooked { get => _crooked; set => _crooked = Mathf.Clamp01(value); }

        /// <summary>How far the glasses jump off his nose (m, the cartoon take); 0 = on the nose. Set by the director.</summary>
        public float GlassesLift { get; set; }

        /// <summary>Glasses tossed off the head (shot 44): head-oriented offset (m) and extra rotation (euler). Set by the director.</summary>
        public Vector3 GlassesToss { get; set; }
        public Vector3 GlassesSpin { get; set; }

        /// <summary>Head transform, for cameras to look at and for words over his head.</summary>
        public abstract Transform Head { get; }

        /// <summary>World position of the right hand (where thrown things leave from).</summary>
        public abstract Vector3 Hand { get; }

        /// <summary>Height of the hips over the feet (where he sits).</summary>
        public abstract float HipHeight { get; }

        /// <summary>Poses him at an absolute time of a pose (the intro Timeline scrubs it, so it must not accumulate).</summary>
        public abstract void Evaluate(PuppetPose pose, float time);

        /// <summary>Hides the legs (while he drives, his lower half is inside the cab).</summary>
        public abstract void ShowLegs(bool show);

        /// <summary>Advances him by <paramref name="dt"/> seconds of cinematic time and poses him.</summary>
        public abstract void Tick(float dt);
    }
}
