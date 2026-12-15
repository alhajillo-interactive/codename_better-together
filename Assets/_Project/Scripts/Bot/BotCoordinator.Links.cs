using UnityEngine;
using UnityEngine.AI;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Part of the coordinator (B5.1): a bot that found no way to its goal except a height link of two gnomes (the navigator remembers it)
    /// gets the closest free bot as helper, and a generic job built from the link (<see cref="BotLinkRecipes"/>) starts. Runs at 5 Hz.
    /// Late joiner / new master: nothing is replicated, the new master's navigators ask again. A job cancelled by the usual rules is
    /// simply asked for again after the cooldown.
    /// </summary>
    public sealed partial class BotCoordinator
    {
        private float[] _linkNext;

        private void UpdateStranded()
        {
            if (ActiveJobs >= MaxJobs)
                return;

            if (_linkNext == null || _linkNext.Length != _brains.Length)
                _linkNext = new float[_brains.Length];

            var settings = BotBalance.Current;
            var graph = BotHeightGraph.Current;
            var filter = new NavMeshQueryFilter { agentTypeID = BotNavigator.AgentTypeId, areaMask = NavMesh.AllAreas };
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var stranded = _brains[seat];
                if (stranded == null || stranded.Character == null || _now < _linkNext[seat]
                    || !stranded.Navigator.TryGetNeededLink(_now, out var link, out var index) || !stranded.IsFreeForJob(_now))
                    continue;

                // A pull-up needs its helper already on the higher island; a boost or tower needs one on the lower island. When the
                // only free bots are up there (the last gnome left below), the pull-up sibling of the link is used instead.
                var pulling = link.kind == HeightLinkKind.PullUp;
                var pullIndex = -1;
                var canPull = !pulling && graph != null && graph.TryFindPullUp(link, out pullIndex);
                var siblingIndex = -1;
                var hasSibling = pulling && graph != null && graph.TryFindPartnerLink(link, out siblingIndex);
                GnomeBotBrain helper = null;
                GnomeBotBrain upHelper = null;
                var best = float.MaxValue;
                var upBest = float.MaxValue;
                for (var other = 1; other < _brains.Length; other++)
                {
                    var candidate = _brains[other];
                    if (other == seat || candidate == null || candidate.Character == null || !candidate.IsFreeForJob(_now))
                        continue;

                    if (_team != null && _team.ThreatFor(candidate.Character, candidate.Stone) >= StartThreatMax)
                        continue;

                    // The helper must stand on the island the link starts from (preferred); one elsewhere is only taken when nobody else is free.
                    var position = candidate.Character.transform.position;
                    var distance = (position - link.origin).magnitude;
                    var upDistance = (position - link.destination).magnitude;
                    var near = distance <= settings.linkHelperMaxDistance && (!pulling || hasSibling);
                    var nearUp = (pulling || canPull) && upDistance <= settings.linkHelperMaxDistance;
                    if (!near && !nearUp)
                        continue;

                    var island = graph != null && NavMesh.SamplePosition(position, out var hit, 0.5f, filter) ? graph.IslandAt(hit.position, filter) : -1;
                    if (nearUp && island == link.toIsland && upDistance < upBest)
                    {
                        upBest = upDistance;
                        upHelper = candidate;
                    }

                    if (!near)
                        continue;

                    var score = distance + (island == link.fromIsland ? 0f : 1000f);
                    if (score < best)
                    {
                        best = score;
                        helper = candidate;
                    }
                }

                if (pulling)
                {
                    // Nobody up there: the Tower2/Boost sibling between the same islands, with a helper on the lower island.
                    if (upHelper != null)
                    {
                        helper = upHelper;
                    }
                    else if (hasSibling && helper != null && best < 1000f)
                    {
                        link = graph.Links[siblingIndex];
                        index = siblingIndex;
                    }
                    else
                    {
                        helper = null;
                    }
                }
                else if (upHelper != null && (helper == null || best >= 1000f))
                {
                    helper = upHelper;
                    link = graph.Links[pullIndex];
                    index = pullIndex;
                }

                _linkNext[seat] = _now + (helper == null ? settings.linkNoHelperRetry : settings.linkCooldown);
                if (helper == null)
                    continue;

                var recipe = BotLinkRecipes.Get(index, link);
                if (recipe != null && Launch(recipe, helper, stranded, WatchDwellSeconds, index))
                    stranded.Navigator.ClearNeededLink();
            }
        }
    }
}
