using BetterTogether.Bot.Logic;
using BetterTogether.Repair;

namespace BetterTogether.Match
{
    /// <summary>
    /// The act being played, from the camper's repair step. It is derived, never replicated (like <see cref="MatchStage"/>): every
    /// peer reads the same networked step, so late joiners and a new master agree by construction. What each act ended with is
    /// networked in <see cref="CarRepair.Sabotage"/>.
    /// </summary>
    public static class MatchAct
    {
        public enum Act
        {
            /// <summary>Not playing, no car repair, or the car is gone.</summary>
            None,

            /// <summary>Act 1: take the engine out and repair it. Open prank: honey on the engine.</summary>
            Engine,

            /// <summary>Act 2: mount the engine and start. Open prank: pine cone in the exhaust.</summary>
            Exhaust,
        }

        public static Act Current
        {
            get
            {
                if (!MatchManager.AllowsInteraction)
                    return Act.None;

                var repair = CarRepair.Current;
                if (repair == null || !repair.IsReady)
                    return Act.None;

                return ActRules.ActForStep((int)repair.Step) switch
                {
                    1 => Act.Engine,
                    2 => Act.Exhaust,
                    _ => Act.None,
                };
            }
        }
    }
}
