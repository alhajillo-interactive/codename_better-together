using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Part of the coordinator for the tutorial of the mushroom house (<see cref="BetterTogether.Match.TutorialBurrow"/>), called by the
    /// <see cref="BotDirector"/> while the match clock is held: (1) a demonstration, two free bots climb a practice station with the
    /// generic route of its height link (the same job a stranded bot gets), and (2) an offer, a bot offers its hands or its back to the
    /// human standing at the foot of a two-gnome link ("¿Te aúpo?"), through the usual contract with humans. Master only, plain C#,
    /// nothing networked, no allocation. Late joiner / new master: nothing to replay, the director asks again a second later.
    /// </summary>
    public sealed partial class BotCoordinator
    {
        /// <summary>
        /// Two free bots climb onto the station whose top is near <paramref name="top"/>, by a link of <paramref name="kind"/> (Tower2
        /// or Boost). <paramref name="helper"/> is the bot that stays below. False when no link, no route or not two free bots.
        /// </summary>
        public bool TryTutorialDemo(Vector3 top, HeightLinkKind kind, float dwell, out GnomeBotBrain helper)
        {
            helper = null;
            if (ActiveJobs >= MaxJobs || !TryLinkTo(top, kind, out var index, out var link))
                return false;

            GnomeBotBrain first = null;
            GnomeBotBrain second = null;
            var firstDistance = float.MaxValue;
            var secondDistance = float.MaxValue;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || brain.Character == null || !brain.IsFreeForJob(_now))
                    continue;

                if (_team != null && _team.ThreatFor(brain.Character, brain.Stone) >= StartThreatMax)
                    continue;

                var distance = (brain.Character.transform.position - link.origin).sqrMagnitude;
                if (distance < firstDistance)
                {
                    second = first;
                    secondDistance = firstDistance;
                    first = brain;
                    firstDistance = distance;
                }
                else if (distance < secondDistance)
                {
                    second = brain;
                    secondDistance = distance;
                }
            }

            if (first == null || second == null)
                return false;

            var recipe = BotLinkRecipes.Get(index, link);
            if (recipe == null || !Launch(recipe, first, second, dwell, index))
                return false;

            helper = first;
            return true;
        }

        /// <summary>
        /// A free bot offers <paramref name="human"/>, standing within <paramref name="footRadius"/> of the foot of a Tower2 or Boost link,
        /// to take them up (the human answers with the usual prompt). False when the human is not at such a foot or no bot is free.
        /// </summary>
        public bool TryTutorialOffer(PlayerCharacter human, float footRadius, float dwell)
        {
            var graph = BotHeightGraph.Current;
            if (graph == null || human == null || ActiveJobs >= MaxJobs || HasHumanJob())
                return false;

            var position = human.transform.position;
            var links = graph.Links;
            var best = -1;
            var bestDistance = footRadius * footRadius;
            for (var i = 0; i < links.Length; i++)
            {
                var l = links[i];
                if (l.kind != HeightLinkKind.Tower2 && l.kind != HeightLinkKind.Boost)
                    continue;

                var offset = l.origin - position;
                if (Mathf.Abs(offset.y) > 0.35f)
                    continue;

                offset.y = 0f;
                var distance = offset.sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            if (best < 0 || !FreeBotNear(links[best].origin, 4f))
                return false; // No bot stands where the link starts: offering would send one to a place it cannot reach.

            var recipe = BotLinkRecipes.Get(best, links[best]);
            return recipe != null && TryStartHumanOffer(recipe, dwell, human);
        }

        // A free bot within range (flat) of the point and at its height (same floor or ledge).
        private bool FreeBotNear(Vector3 point, float range)
        {
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || brain.Character == null || !brain.IsFreeForJob(_now))
                    continue;

                var offset = brain.Character.transform.position - point;
                if (Mathf.Abs(offset.y) > 0.3f)
                    continue;

                offset.y = 0f;
                if (offset.sqrMagnitude <= range * range)
                    return true;
            }

            return false;
        }

        // The link of the given kind that ends closest to top (within 0.9 m), starting from a lower island.
        private static bool TryLinkTo(Vector3 top, HeightLinkKind kind, out int index, out HeightLink link)
        {
            index = -1;
            link = default;
            var graph = BotHeightGraph.Current;
            if (graph == null)
                return false;

            var links = graph.Links;
            var bestDistance = 0.9f * 0.9f;
            for (var i = 0; i < links.Length; i++)
            {
                if (links[i].kind != kind)
                    continue;

                var distance = (links[i].destination - top).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    index = i;
                }
            }

            if (index < 0)
                return false;

            link = links[index];
            return true;
        }
    }
}
