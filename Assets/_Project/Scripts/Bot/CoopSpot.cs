using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>What a <see cref="CoopSpot"/> is for in a recipe.</summary>
    public enum CoopSpotKind : byte { Approach, Base, Flyer, Landing, Point, CarryEnd, SafeLanding }

    /// <summary>How the gnomes get from the floor to the ledge a spot belongs to.</summary>
    public enum CoopLink : byte { Jump, Boost, Tower2, Tower3, Throw, Pad, PullUp }

    /// <summary>
    /// A hand-placed marker of the level used by <see cref="CoopRecipe"/> (B2.2): where a bot stands, takes off or lands for a cooperative
    /// route. Scene-only data, nothing networked. The facing direction of the spot is its <c>transform.forward</c>.
    /// Registered while enabled, so a recipe finds its spots by id with no allocation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CoopSpot : MonoBehaviour
    {
        private static readonly List<CoopSpot> _all = new();
        private static readonly Dictionary<string, CoopSpot> _byId = new();

        [Tooltip("Stable id used by the recipes, e.g. \"capo.base\".")]
        [SerializeField] private string _id;
        [Tooltip("Role of the spot in a recipe.")]
        [SerializeField] private CoopSpotKind _kind;
        [Tooltip("How gnomes reach the ledge of this spot.")]
        [SerializeField] private CoopLink _link;
        [Tooltip("Height of the ledge (m, world Y of the surface) this route reaches; 0 for ground spots.")]
        [SerializeField, Min(0f)] private float _ledgeHeight;

        /// <summary>Every enabled spot.</summary>
        public static IReadOnlyList<CoopSpot> All => _all;

        public string Id => _id;
        public CoopSpotKind Kind => _kind;
        public CoopLink Link => _link;
        public float LedgeHeight => _ledgeHeight;

        /// <summary>Runtime spots (B5.1): sets the fields. Call on a GameObject that is still inactive, before it is enabled.</summary>
        public void Configure(string id, CoopSpotKind kind, CoopLink link, float ledgeHeight)
        {
            _id = id;
            _kind = kind;
            _link = link;
            _ledgeHeight = ledgeHeight;
        }

        /// <summary>The enabled spot with this id, or null. No allocation.</summary>
        public static CoopSpot Find(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;

            return _byId.TryGetValue(id, out var spot) && spot != null ? spot : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _all.Clear();
            _byId.Clear();
        }

        private void OnEnable()
        {
            _all.Add(this);
            if (!string.IsNullOrEmpty(_id))
                _byId[_id] = this;
        }

        private void OnDisable()
        {
            _all.Remove(this);
            if (!string.IsNullOrEmpty(_id) && _byId.TryGetValue(_id, out var registered) && registered == this)
                _byId.Remove(_id);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = _kind == CoopSpotKind.Landing ? Color.green : _kind == CoopSpotKind.Flyer ? Color.cyan : Color.yellow;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.05f, 0.15f);
            Gizmos.DrawLine(transform.position + Vector3.up * 0.05f, transform.position + Vector3.up * 0.05f + transform.forward * 0.4f);
            UnityEditor.Handles.Label(transform.position + Vector3.up * 0.3f, _id);
        }
#endif
    }
}
