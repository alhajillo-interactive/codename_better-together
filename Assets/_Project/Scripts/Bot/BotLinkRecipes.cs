using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace BetterTogether.Bot
{
    /// <summary>The places a two-gnome <see cref="HeightLink"/> uses, derived from the link (shared by the runtime route and the editor validation).</summary>
    public struct LinkPlaces
    {
        /// <summary>Boost: where the helper stands. Tower2: where the base of the tower stands.</summary>
        public Vector3 helper;
        /// <summary>Boost: where the boosted gnome stands. Tower2: where the climber waits.</summary>
        public Vector3 flyer;
        /// <summary>Tower2: where the base steps aside to once its rider is up.</summary>
        public Vector3 clear;
        /// <summary>Where the gnome ends up (the link destination).</summary>
        public Vector3 landing;
        /// <summary>Flat direction from the origin to the destination.</summary>
        public Vector3 direction;
        public float yaw;
    }

    /// <summary>
    /// Builds, at runtime, the generic cooperative route of a two-gnome <see cref="HeightLink"/> (B5.1): a <see cref="CoopRecipe"/> and its
    /// <see cref="CoopSpot"/>s derived from the link (Boost like the hood, Tower2 like the grill), with no hand-written asset. Master only.
    /// Slot A is the helper (stays on the lower island), slot B the stranded bot (ends up on the higher one). Routes are cached by link
    /// index; the spots live under one DontDestroyOnLoad root that <see cref="Clear"/> destroys when the match machinery shuts down.
    /// </summary>
    public static class BotLinkRecipes
    {
        private static readonly Dictionary<int, CoopRecipe> _recipes = new();
        private static GameObject _root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _recipes.Clear();
            _root = null;
        }

        private static string Id(int index, string part) => "link." + index + "." + part;

        /// <summary>Destroys every generated spot and route (the runner shuts down, or the match ends).</summary>
        public static void Clear()
        {
            foreach (var recipe in _recipes.Values)
            {
                if (recipe != null)
                    Object.Destroy(recipe);
            }

            _recipes.Clear();
            if (_root != null)
                Object.Destroy(_root);

            _root = null;
        }

        /// <summary>
        /// The places of <paramref name="link"/>. False when the link needs no partner, or a place is not on the Gnomo NavMesh (within 0.1 m).
        /// The editor tool validates the link from these same places.
        /// </summary>
        public static bool TryPlaces(in HeightLink link, NavMeshQueryFilter filter, out LinkPlaces places)
        {
            places = default;
            if (link.kind != HeightLinkKind.Boost && link.kind != HeightLinkKind.Tower2 && link.kind != HeightLinkKind.PullUp)
                return false;

            var dir = link.destination - link.origin;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                return false;

            dir.Normalize();
            places.direction = dir;
            places.yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            places.landing = link.destination;
            var b = BotBalance.Current;
            if (link.kind == HeightLinkKind.PullUp)
            {
                // The helper stands on the ledge at the link destination; the stranded gnome waits at the link origin below; it lands
                // past the helper (GnomeAssist's pull-up arc).
                places.helper = link.destination;
                places.flyer = link.origin;
                places.landing = link.destination + dir * b.linkPullInset;
                return OnMesh(places.helper, filter) && OnMesh(places.flyer, filter) && OnMesh(places.landing, filter);
            }

            if (link.kind == HeightLinkKind.Boost)
            {
                places.flyer = link.origin - dir * b.linkFlyerBack;
                places.helper = places.flyer - dir * b.linkBaseToFlyer;
                return OnMesh(places.flyer, filter) && OnMesh(places.helper, filter);
            }

            places.helper = link.origin - dir * b.linkTowerBase;
            places.flyer = places.helper - dir * b.linkClimbBehind;
            var side = Vector3.Cross(Vector3.up, dir);
            places.clear = places.helper + side * b.linkClearOffset;
            if (!OnMesh(places.clear, filter))
                places.clear = places.helper - side * b.linkClearOffset;

            return OnMesh(places.helper, filter) && OnMesh(places.flyer, filter) && OnMesh(places.clear, filter);
        }

        private static bool OnMesh(Vector3 point, NavMeshQueryFilter filter) => NavMesh.SamplePosition(point, out _, 0.1f, filter);

        /// <summary>The route of <paramref name="link"/> (graph link number <paramref name="index"/>), or null when it cannot be built.</summary>
        public static CoopRecipe Get(int index, in HeightLink link)
        {
            if (_recipes.TryGetValue(index, out var cached) && cached != null && CoopSpot.Find(Id(index, "landing")) != null)
                return cached;

            if (cached != null)
                Object.Destroy(cached);

            _recipes.Remove(index);
            var recipe = Build(index, link);
            if (recipe != null)
                _recipes[index] = recipe;

            return recipe;
        }

        private static CoopRecipe.Step S(CoopSlot slot, CoopVerb verb, string spot, float timeout) =>
            new CoopRecipe.Step { slot = slot, verb = verb, spotId = spot, timeout = timeout };

        private static CoopRecipe Build(int index, in HeightLink link)
        {
            if (!BotNavigator.AgentFound)
                return null;

            var filter = new NavMeshQueryFilter { agentTypeID = BotNavigator.AgentTypeId, areaMask = NavMesh.AllAreas };
            if (!TryPlaces(link, filter, out var p))
                return null;

            var boost = link.kind == HeightLinkKind.Boost;
            var pull = link.kind == HeightLinkKind.PullUp;
            var ledge = link.destination.y;
            var linkKind = boost ? CoopLink.Boost : pull ? CoopLink.PullUp : CoopLink.Tower2;
            if (_root == null)
            {
                _root = new GameObject("BotLinkSpots") { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(_root);
            }

            // Spots of an earlier build of this link go first, so ids never register twice.
            for (var i = _root.transform.childCount - 1; i >= 0; i--)
            {
                var child = _root.transform.GetChild(i);
                if (child.name.StartsWith("link." + index + "."))
                {
                    child.gameObject.SetActive(false);
                    Object.Destroy(child.gameObject);
                }
            }

            if (pull)
            {
                // A (already up) waits on the ledge; B (below) waits at the foot of it; A pulls, B hangs on and then walks onto the ledge.
                MakeSpot(index, "base", p.helper, p.yaw, CoopSpotKind.Base, linkKind, ledge);
                MakeSpot(index, "flyer", p.flyer, p.yaw, CoopSpotKind.Flyer, linkKind, ledge);
                MakeSpot(index, "landing", p.landing, p.yaw, CoopSpotKind.Landing, linkKind, ledge);
                return Recipe(index, new[]
                {
                    S(CoopSlot.A, CoopVerb.GoTo, Id(index, "base"), 30f),
                    S(CoopSlot.B, CoopVerb.GoTo, Id(index, "flyer"), 30f),
                    S(CoopSlot.A, CoopVerb.Face, Id(index, "flyer"), 5f),
                    S(CoopSlot.B, CoopVerb.Face, Id(index, "base"), 5f),
                    S(CoopSlot.A, CoopVerb.WaitPartner, "", 40f),
                    S(CoopSlot.B, CoopVerb.WaitPartner, "", 40f),
                    S(CoopSlot.A, CoopVerb.PullUp, Id(index, "landing"), 12f),
                    S(CoopSlot.B, CoopVerb.Hold, Id(index, "landing"), 14f),
                    S(CoopSlot.B, CoopVerb.GoTo, Id(index, "landing"), 8f),
                });
            }

            if (boost)
            {
                MakeSpot(index, "base", p.helper, p.yaw, CoopSpotKind.Base, linkKind, ledge);
                MakeSpot(index, "flyer", p.flyer, p.yaw, CoopSpotKind.Flyer, linkKind, ledge);
                MakeSpot(index, "landing", p.landing, p.yaw, CoopSpotKind.Landing, linkKind, ledge);
                return Recipe(index, new[]
                {
                    S(CoopSlot.A, CoopVerb.GoTo, Id(index, "base"), 30f),
                    S(CoopSlot.B, CoopVerb.GoTo, Id(index, "flyer"), 30f),
                    S(CoopSlot.A, CoopVerb.Face, Id(index, "landing"), 5f),
                    S(CoopSlot.B, CoopVerb.Face, Id(index, "landing"), 5f),
                    S(CoopSlot.A, CoopVerb.WaitPartner, "", 40f),
                    S(CoopSlot.B, CoopVerb.WaitPartner, "", 40f),
                    S(CoopSlot.A, CoopVerb.Boost, Id(index, "landing"), 12f),
                    S(CoopSlot.B, CoopVerb.Hold, Id(index, "landing"), 14f),
                    S(CoopSlot.B, CoopVerb.GoTo, Id(index, "landing"), 8f),
                });
            }

            MakeSpot(index, "base", p.helper, p.yaw, CoopSpotKind.Base, linkKind, ledge);
            MakeSpot(index, "climb", p.flyer, p.yaw, CoopSpotKind.Flyer, linkKind, ledge);
            MakeSpot(index, "clear", p.clear, p.yaw, CoopSpotKind.Approach, linkKind, 0f);
            MakeSpot(index, "landing", p.landing, p.yaw, CoopSpotKind.Landing, linkKind, ledge);
            return Recipe(index, new[]
            {
                S(CoopSlot.A, CoopVerb.GoTo, Id(index, "base"), 30f),
                S(CoopSlot.B, CoopVerb.GoTo, Id(index, "climb"), 30f),
                S(CoopSlot.A, CoopVerb.Face, Id(index, "landing"), 5f),
                S(CoopSlot.B, CoopVerb.Face, Id(index, "base"), 5f),
                S(CoopSlot.A, CoopVerb.WaitPartner, "", 40f),
                S(CoopSlot.B, CoopVerb.WaitPartner, "", 40f),
                S(CoopSlot.A, CoopVerb.Hold, Id(index, "landing"), 20f),
                S(CoopSlot.A, CoopVerb.GoTo, Id(index, "clear"), 10f),
                S(CoopSlot.B, CoopVerb.Climb, Id(index, "base"), 8f),
                S(CoopSlot.B, CoopVerb.DismountJump, Id(index, "landing"), 8f),
                S(CoopSlot.B, CoopVerb.GoTo, Id(index, "landing"), 8f),
            });
        }

        private static CoopRecipe Recipe(int index, CoopRecipe.Step[] steps)
        {
            var recipe = ScriptableObject.CreateInstance<CoopRecipe>();
            recipe.hideFlags = HideFlags.HideAndDontSave;
            recipe.Configure("link" + index, steps);
            return recipe;
        }

        // The spot is created inactive, configured, then enabled, so it registers under its id.
        private static void MakeSpot(int index, string part, Vector3 position, float yaw, CoopSpotKind kind, CoopLink link, float ledge)
        {
            var go = new GameObject(Id(index, part));
            go.SetActive(false);
            go.transform.SetParent(_root.transform, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<CoopSpot>().Configure(Id(index, part), kind, link, ledge);
            go.SetActive(true);
        }
    }
}
