using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// A place where "pull up from above" reaches higher than usual: the hatch of the mushroom house, where the gnomes already out hang
    /// over the rim and haul up the last one left on the pillar (a tower of three needs three, so without it the last gnome could not get
    /// out). Plain MonoBehaviour placed by the level builder, nothing networked: every peer reads the same serialized shape, so the
    /// mirror predicate <see cref="GnomeAssist.CanPullUp"/> gives the same answer on the prompt and on the authority. The zone is a
    /// vertical cylinder; the puller must stand inside it.
    /// </summary>
    public sealed class PullReachZone : MonoBehaviour
    {
        [Tooltip("Radius (m) of the zone around this transform, horizontally.")]
        [SerializeField, Min(0.1f)] private float _radius = 1.2f;
        [Tooltip("Lowest height (m, relative to this transform) a puller can stand at to use the zone.")]
        [SerializeField] private float _bottom = -0.3f;
        [Tooltip("Highest height (m, relative to this transform) a puller can stand at to use the zone.")]
        [SerializeField] private float _top = 0.6f;
        [Tooltip("Largest drop (m) between the puller and the pulled gnome inside the zone (the usual limit is 0.85 m).")]
        [SerializeField, Min(0f)] private float _maxHeight = 1.35f;

        private static readonly List<PullReachZone> _all = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _all.Clear();

        private void OnEnable() => _all.Add(this);

        private void OnDisable() => _all.Remove(this);

        /// <summary>Editor tool: fills the zone.</summary>
        public void Configure(float radius, float bottom, float top, float maxHeight)
        {
            _radius = radius;
            _bottom = bottom;
            _top = top;
            _maxHeight = maxHeight;
        }

        /// <summary>True when <paramref name="position"/> stands inside this zone.</summary>
        public bool Contains(Vector3 position)
        {
            var centre = transform.position;
            var dy = position.y - centre.y;
            if (dy < _bottom || dy > _top)
                return false;

            var dx = position.x - centre.x;
            var dz = position.z - centre.z;
            return dx * dx + dz * dz <= _radius * _radius;
        }

        public float MaxHeight => _maxHeight;

        /// <summary>
        /// The largest pull-up drop for a puller standing at <paramref name="position"/>: the highest zone that contains it, or
        /// <paramref name="fallback"/>. <paramref name="inZone"/> says whether a zone applied. No allocation.
        /// </summary>
        public static float MaxHeightAt(Vector3 position, float fallback, out bool inZone)
        {
            inZone = false;
            var best = fallback;
            for (var i = 0; i < _all.Count; i++)
            {
                var zone = _all[i];
                if (zone == null || !zone.Contains(position) || zone._maxHeight <= best)
                    continue;

                best = zone._maxHeight;
                inZone = true;
            }

            return best;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.5f);
            var c = transform.position;
            Gizmos.DrawWireCube(c + Vector3.up * (_bottom + _top) * 0.5f, new Vector3(_radius * 2f, _top - _bottom, _radius * 2f));
        }
    }
}
