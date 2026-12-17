using UnityEngine;
using UnityEngine.AI;

namespace BetterTogether.Interaction
{
    /// <summary>
    /// The space the gnomes can reach (Bryan, 2026-12-17: "No quiero que se puedan lanzar cosas fuera del espacio que pueden acceder
    /// los gnomos, ni que spawnen cosas fuera de ese espacio"): the NavMesh baked for the "Gnomo" agent (any NavMesh when that agent
    /// is not baked, as BotNavigator does). Plain queries, nothing allocated; the same baked data on every peer, so every peer gets the
    /// same answers. With no NavMesh near at all the queries say they know nothing, so a scene without one is never touched.
    /// </summary>
    public static class GnomeArea
    {
        private static bool _looked;
        private static bool _agentFound;
        private static int _agentTypeId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _looked = false;

        /// <summary>Nearest point of the gnomes' NavMesh within <paramref name="radius"/> of <paramref name="point"/>.</summary>
        public static bool Nearest(Vector3 point, float radius, out Vector3 nearest)
        {
            FindAgent();
            var found = _agentFound
                ? NavMesh.SamplePosition(point, out var hit, radius, new NavMeshQueryFilter { agentTypeID = _agentTypeId, areaMask = NavMesh.AllAreas })
                : NavMesh.SamplePosition(point, out hit, radius, NavMesh.AllAreas);
            nearest = found ? hit.position : point;
            return found;
        }

        /// <summary>
        /// Whether <paramref name="point"/> stands over the gnomes' NavMesh, whatever its height: the nearest NavMesh point within
        /// <paramref name="search"/> is at most <paramref name="margin"/> away on the ground plane. <paramref name="known"/> is false
        /// when no NavMesh is within <paramref name="search"/> at all (nothing to say then).
        /// </summary>
        public static bool IsOver(Vector3 point, float margin, float search, out bool known)
        {
            known = Nearest(point, search, out var nearest);
            return known && Flat(point, nearest) <= margin * margin;
        }

        /// <summary>
        /// Whether a gnome can reach an item resting at <paramref name="point"/>: over the NavMesh (within <paramref name="margin"/>
        /// on the ground plane) and at most <paramref name="reachHeight"/> above it. False when no NavMesh is near.
        /// </summary>
        public static bool Contains(Vector3 point, float margin, float reachHeight)
        {
            if (!Nearest(point, margin + reachHeight + 0.5f, out var nearest))
                return false;

            var rise = point.y - nearest.y;
            return Flat(point, nearest) <= margin * margin && rise <= reachHeight && rise >= -1f;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            var dx = a.x - b.x;
            var dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        private static void FindAgent()
        {
            if (_looked)
                return;

            _looked = true;
            _agentFound = false;
            var count = NavMesh.GetSettingsCount();
            for (var i = 0; i < count; i++)
            {
                var id = NavMesh.GetSettingsByIndex(i).agentTypeID;
                if (NavMesh.GetSettingsNameFromID(id) == "Gnomo")
                {
                    _agentTypeId = id;
                    _agentFound = true;
                    return;
                }
            }
        }
    }
}
