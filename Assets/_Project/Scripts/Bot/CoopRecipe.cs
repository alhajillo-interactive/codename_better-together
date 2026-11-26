using System;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>Which of the two places of a job a step belongs to.</summary>
    public enum CoopSlot : byte { A, B }

    /// <summary>What a bot does in one step of a recipe (executed by GnomeBotBrain with the public verbs of B2.1).</summary>
    public enum CoopVerb : byte
    {
        /// <summary>Walk to the spot and stand on it (within 0.1 m).</summary>
        GoTo,
        /// <summary>Turn towards the spot.</summary>
        Face,
        /// <summary>Rendezvous: wait until the partner reaches its own matching WaitPartner step, both still and in place.</summary>
        WaitPartner,
        /// <summary>Slot A boosts the partner towards the spot (TryBoost).</summary>
        Boost,
        /// <summary>Climb onto the partner's tower (TryClimbOnto).</summary>
        Climb,
        /// <summary>Hop off the tower towards the spot (RequestDismount with jump).</summary>
        DismountJump,
        /// <summary>The gnome below throws its rider towards the spot (ThrowRider).</summary>
        Throw,
        /// <summary>Use a mischief point (TravesuraPoint of the recipe's prank): hold the interact key on the point nearest to the spot.</summary>
        UsePoint,
        /// <summary>Stand still facing the spot until the partner has done its part (boost landed, or the rider left).</summary>
        Hold,
        /// <summary>Slot A, standing on the ledge, pulls the partner below up onto it (TryPullUp).</summary>
        PullUp,
    }

    /// <summary>
    /// A hand-written cooperative route for two bots (B2.2): a list of steps, each owned by slot A or B. Each slot walks its own steps in
    /// order; <see cref="CoopVerb.WaitPartner"/> steps synchronise the two. Plain data, one asset per route.
    /// </summary>
    [CreateAssetMenu(menuName = "GnoMore/V2/Bots/Coop Recipe", fileName = "Receta")]
    public sealed class CoopRecipe : ScriptableObject
    {
        /// <summary>One step of a recipe.</summary>
        [Serializable]
        public struct Step
        {
            public CoopSlot slot;
            public CoopVerb verb;
            public string spotId;
            [Tooltip("Seconds before the step is given up (the whole job is then cancelled).")]
            public float timeout;
            [Tooltip("A human may skip this step (B2.3).")]
            public bool optionalForHuman;
        }

        [Tooltip("Stable id of the recipe, used in telemetry.")]
        [SerializeField] private string _id;
        [Tooltip("Index of the prank (TravesuraLayout entry) this recipe plays, or -1 for a plain cooperative route (B3.4).")]
        [SerializeField] private int _travesura = -1;
        [SerializeField] private Step[] _steps = Array.Empty<Step>();

        public string Id => _id;
        public Step[] Steps => _steps;
        /// <summary>Index of the prank of the TravesuraLayout this recipe plays, or -1 when it is a plain route.</summary>
        public int Travesura => _travesura;

        /// <summary>Editor tool: fills the recipe.</summary>
        public void Configure(string id, Step[] steps)
        {
            _id = id;
            _steps = steps;
        }

        /// <summary>Editor tool: fills a recipe that plays the prank <paramref name="travesura"/> of the level.</summary>
        public void Configure(string id, Step[] steps, int travesura)
        {
            Configure(id, steps);
            _travesura = travesura;
        }
    }
}
