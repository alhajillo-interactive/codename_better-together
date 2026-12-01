using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace BetterTogether.Bot
{
    /// <summary>How a gnome gets from one NavMesh island to another (B5.1). Up-links are sorted by the height they climb.</summary>
    public enum HeightLinkKind : byte
    {
        /// <summary>Walk off the edge (any height; falling does no damage).</summary>
        Drop,
        /// <summary>A jump of one gnome (up to 0.45 m).</summary>
        Jump,
        /// <summary>Boost by a second gnome (up to 1.2 m).</summary>
        Boost,
        /// <summary>Tower of two (up to 0.85 m).</summary>
        Tower2,
        /// <summary>Pulled up by a gnome standing above (up to 0.85 m).</summary>
        PullUp,
        /// <summary>B6: two gnomes; the one below throws the one it carries up to a ledge of 2 m or more.</summary>
        Throw,
        /// <summary>B6: one gnome steps on a LaunchPad and is launched to another island.</summary>
        Pad,
        /// <summary>B6: tower of three with a human on top (two bots are the base and the middle). Never used by a route of the bots alone.</summary>
        Tower3Human,
    }

    /// <summary>A walkable island of the Gnomo NavMesh, as found by the editor tool.</summary>
    [Serializable]
    public struct HeightIsland
    {
        [Tooltip("A point on the NavMesh of the island (centre of its largest triangle).")] public Vector3 anchor;
        [Tooltip("Bounds of the island triangles.")] public Bounds bounds;
        [Tooltip("Area (m2).")] public float area;
    }

    /// <summary>A directed, validated way from one island to another (B5.1).</summary>
    [Serializable]
    public struct HeightLink
    {
        public int fromIsland;
        public int toIsland;
        [Tooltip("Where the gnome stands to start (on the origin island).")] public Vector3 origin;
        [Tooltip("Where the gnome ends up (on the destination island).")] public Vector3 destination;
        [Tooltip("Height climbed (up-links) or fallen (drops), in metres.")] public float height;
        public HeightLinkKind kind;
        [Tooltip("Pad links: index of the LaunchPad in the scene, ordered by hierarchy path. Older assets load 0 here, so 0 only counts when kind is Pad; -1 otherwise.")]
        public int padIndex;

        /// <summary>True when the link needs a second gnome.</summary>
        public bool NeedsPartner => kind == HeightLinkKind.Boost || kind == HeightLinkKind.Tower2 || kind == HeightLinkKind.PullUp || kind == HeightLinkKind.Throw;

        /// <summary>True when the link needs a human on top (B6): bots alone never route over it.</summary>
        public bool NeedsHuman => kind == HeightLinkKind.Tower3Human;

        /// <summary>Scene LaunchPad of a Pad link, or -1 (an asset saved before B6 has padIndex 0 on every link).</summary>
        public int PadIndex => kind == HeightLinkKind.Pad ? padIndex : -1;
    }

    /// <summary>
    /// The height graph (B5.1): islands of the Gnomo NavMesh and the validated links between them, written by the editor tool
    /// GnoMore/V2/Bots/Generar grafo de alturas into Resources/BotHeightGraph. Read-only at runtime. <see cref="TryRoute"/> is a shortest
    /// path over the islands (A* with a zero heuristic: there are a few dozen islands) and allocates nothing after the first call.
    /// </summary>
    public sealed class BotHeightGraph : ScriptableObject
    {
        /// <summary>PullUp links join the route search (B5.2 delivered the verb).</summary>
        public const bool PullUpEnabled = true;

        [SerializeField] private HeightIsland[] _islands = Array.Empty<HeightIsland>();
        [SerializeField] private HeightLink[] _links = Array.Empty<HeightLink>();
        [Tooltip("Scene the graph was generated for; the graph is ignored in any other active scene.")]
        [SerializeField] private string _sceneName;

        private static BotHeightGraph _current;
        private static int _loadedForScene = -1;
        private NavMeshPath _path; // Created on first use: a NavMeshPath cannot be built in a ScriptableObject initializer.
        private float[] _cost;
        private int[] _prevLink;
        private bool[] _done;
        private Vector3[] _arrive;

        public HeightIsland[] Islands => _islands;
        public HeightLink[] Links => _links;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _current = null;
            _loadedForScene = -1;
        }

        /// <summary>The graph in Resources when it was generated for the active scene, or null.</summary>
        public static BotHeightGraph Current
        {
            get
            {
                var scene = SceneManager.GetActiveScene();
                if (scene.handle != _loadedForScene)
                {
                    _loadedForScene = scene.handle;
                    // A scene with a graph of its own (AlturasTutorial) first; AlturasRed keeps the historical name.
                    var graph = Resources.Load<BotHeightGraph>(ResourceNameFor(scene.name));
                    if (graph == null)
                        graph = Resources.Load<BotHeightGraph>("BotHeightGraph");
                    _current = graph != null && graph._sceneName == scene.name ? graph : null;
                }

                return ReferenceEquals(_current, null) ? null : _current;
            }
        }

        public string SceneName => _sceneName;

        /// <summary>Resources name of the graph of a scene that has its own (every scene but AlturasRed).</summary>
        public static string ResourceNameFor(string sceneName) => "BotHeightGraph_" + sceneName;

        /// <summary>Editor tool: fills the graph.</summary>
        public void Configure(HeightIsland[] islands, HeightLink[] links, string sceneName)
        {
            _sceneName = sceneName;
            _islands = islands;
            _links = links;
        }

        /// <summary>The PullUp link between the same two islands as <paramref name="like"/> (a Tower2 or Boost sibling), or false.</summary>
        public bool TryFindPullUp(in HeightLink like, out int index)
        {
            index = -1;
            if (!PullUpEnabled)
                return false;

            for (var i = 0; i < _links.Length; i++)
            {
                var l = _links[i];
                if (l.kind == HeightLinkKind.PullUp && l.fromIsland == like.fromIsland && l.toIsland == like.toIsland)
                {
                    index = i;
                    return true;
                }
            }

            return false;
        }

        /// <summary>The Boost or Tower2 link between the same two islands as <paramref name="like"/> (a PullUp sibling), or false.</summary>
        public bool TryFindPartnerLink(in HeightLink like, out int index)
        {
            index = -1;
            for (var i = 0; i < _links.Length; i++)
            {
                var l = _links[i];
                if ((l.kind == HeightLinkKind.Tower2 || l.kind == HeightLinkKind.Boost) && l.fromIsland == like.fromIsland && l.toIsland == like.toIsland)
                {
                    index = i;
                    return true;
                }
            }

            return false;
        }

        private static float LinkCost(HeightLinkKind kind)
        {
            var b = BotBalance.Current;
            switch (kind)
            {
                case HeightLinkKind.Drop: return b.linkCostDrop;
                case HeightLinkKind.Jump: return b.linkCostJump;
                case HeightLinkKind.Boost: return b.linkCostBoost;
                case HeightLinkKind.Tower2: return b.linkCostTower;
                case HeightLinkKind.Pad: return b.linkCostJump + b.linkCostPadExtra;
                case HeightLinkKind.Throw: return b.linkCostBoost + b.linkCostThrowExtra;
                case HeightLinkKind.Tower3Human: return b.linkCostTower + b.linkCostTower3Extra;
                default: return b.linkCostPullUp;
            }
        }

        /// <summary>
        /// Island the NavMesh point <paramref name="point"/> belongs to, or -1. The island bounds narrow it down and a NavMesh path to the
        /// island anchor settles it.
        /// </summary>
        public int IslandAt(Vector3 point, NavMeshQueryFilter filter)
        {
            _path ??= new NavMeshPath();
            for (var i = 0; i < _islands.Length; i++)
            {
                var bounds = _islands[i].bounds;
                bounds.Expand(BotBalance.Current.islandBoundsMargin);
                if (!bounds.Contains(point))
                    continue;

                if (NavMesh.CalculatePath(point, _islands[i].anchor, filter, _path) && _path.status == NavMeshPathStatus.PathComplete)
                    return i;
            }

            return -1;
        }

        /// <summary>
        /// Cheapest chain of links from the island of <paramref name="from"/> to the island of <paramref name="to"/> (both NavMesh points).
        /// Returns the first link of the chain. False when they share an island, or no chain exists.
        /// </summary>
        /// <param name="allowHuman">B6: also search Tower3Human links (only the contract with a human asks for it).</param>
        /// <param name="blockedUntil">B6: optional per-link time (same clock as <paramref name="now"/>) until which a link is skipped (failed pads).</param>
        public bool TryRoute(Vector3 from, Vector3 to, NavMeshQueryFilter filter, out int firstLink, bool allowHuman = false, float[] blockedUntil = null, float now = 0f)
        {
            firstLink = -1;
            var count = _islands.Length;
            if (count == 0 || _links.Length == 0)
                return false;

            var start = IslandAt(from, filter);
            var goal = IslandAt(to, filter);
            if (start < 0 || goal < 0 || start == goal)
                return false;

            if (_cost == null || _cost.Length != count)
            {
                _cost = new float[count];
                _prevLink = new int[count];
                _done = new bool[count];
                _arrive = new Vector3[count];
            }

            for (var i = 0; i < count; i++)
            {
                _cost[i] = float.MaxValue;
                _prevLink[i] = -1;
                _done[i] = false;
            }

            _cost[start] = 0f;
            _arrive[start] = from;
            while (true)
            {
                var node = -1;
                var best = float.MaxValue;
                for (var i = 0; i < count; i++)
                {
                    if (!_done[i] && _cost[i] < best)
                    {
                        best = _cost[i];
                        node = i;
                    }
                }

                if (node < 0)
                    return false;

                if (node == goal)
                    break;

                _done[node] = true;
                for (var l = 0; l < _links.Length; l++)
                {
                    var link = _links[l];
                    if (link.fromIsland != node || _done[link.toIsland] || (!PullUpEnabled && link.kind == HeightLinkKind.PullUp)
                        || (link.NeedsHuman && !allowHuman) || (blockedUntil != null && l < blockedUntil.Length && blockedUntil[l] > now))
                        continue;

                    var cost = _cost[node] + Vector3.Distance(_arrive[node], link.origin) + LinkCost(link.kind);
                    if (cost < _cost[link.toIsland])
                    {
                        _cost[link.toIsland] = cost;
                        _prevLink[link.toIsland] = l;
                        _arrive[link.toIsland] = link.destination;
                    }
                }
            }

            var at = goal;
            var guard = count + 1;
            while (guard-- > 0)
            {
                var l = _prevLink[at];
                if (l < 0)
                    return false;

                if (_links[l].fromIsland == start)
                {
                    firstLink = l;
                    return true;
                }

                at = _links[l].fromIsland;
            }

            return false;
        }
    }
}
