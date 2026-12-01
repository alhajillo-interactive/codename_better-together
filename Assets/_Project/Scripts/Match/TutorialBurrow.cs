using UnityEngine;

namespace BetterTogether.Match
{
    /// <summary>What a tutorial station teaches (the cooperative verb a gnome needs to get on top of it).</summary>
    public enum TutorialStationKind : byte { Jump, Tower2, Boost, Exit }

    /// <summary>
    /// Scene marker of the gnomes' mushroom house when it is the tutorial (scene AlturasTutorial, built by AlturasTutorialBuilder).
    /// Plain MonoBehaviour, nothing networked: every peer reads the same serialized geometry. The <see cref="MatchManager"/> holds the
    /// match clock while any gnome is still inside (<see cref="IsInside"/>), up to <see cref="MaxHoldSeconds"/>; the bots' director
    /// uses the stations to show the moves. With no marker in the scene nothing changes (AlturasRed, CampClaro).
    /// </summary>
    public sealed class TutorialBurrow : MonoBehaviour
    {
        [System.Serializable]
        public struct Station
        {
            [Tooltip("What the station teaches.")]
            public TutorialStationKind kind;
            [Tooltip("Foot of the station, on the floor, on the side a gnome climbs from (world space).")]
            public Vector3 foot;
            [Tooltip("Top of the station where the climber ends up (world space).")]
            public Vector3 top;
        }

        [Tooltip("Centre of the house on the floor (world space).")]
        [SerializeField] private Vector3 _centre;
        [Tooltip("Inside the house: closer than this to the centre (horizontally), the outer face of the stalk wall plus a margin.")]
        [SerializeField, Min(1f)] private float _wallRadius = 5f;
        [Tooltip("On the cap: closer than this to the centre and higher than the cap height below; the rim of the cap plus a margin.")]
        [SerializeField, Min(1f)] private float _capRadius = 6.5f;
        [Tooltip("A gnome higher than this (m above the centre) within the cap radius is still on the cap, not out on the grass.")]
        [SerializeField, Min(0.1f)] private float _capHeight = 0.9f;
        [Tooltip("Seconds the match clock waits at most for the gnomes to get out (then it starts anyway).")]
        [SerializeField, Min(10f)] private float _maxHoldSeconds = 180f;
        [Tooltip("Practice stations and the steps of the way out, in the order the bots show them.")]
        [SerializeField] private Station[] _stations = System.Array.Empty<Station>();

        /// <summary>The marker of the open scene, or null when the scene has no tutorial.</summary>
        public static TutorialBurrow Current { get; private set; }

        public Vector3 Centre => _centre;
        public float WallRadius => _wallRadius;
        public float CapRadius => _capRadius;
        public float MaxHoldSeconds => _maxHoldSeconds;
        public Station[] Stations => _stations;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;

        private void OnEnable() => Current = this;

        private void OnDisable()
        {
            if (Current == this)
                Current = null;
        }

        /// <summary>True while <paramref name="position"/> is inside the house or still up on its cap (not yet down on the grass).</summary>
        public bool IsInside(Vector3 position)
        {
            var dx = position.x - _centre.x;
            var dz = position.z - _centre.z;
            var flat = dx * dx + dz * dz;
            if (flat < _wallRadius * _wallRadius)
                return true;

            return flat < _capRadius * _capRadius && position.y - _centre.y > _capHeight;
        }

        /// <summary>Editor tool (AlturasTutorialBuilder): fills the marker.</summary>
        public void Configure(Vector3 centre, float wallRadius, float capRadius, float capHeight, float maxHoldSeconds, Station[] stations)
        {
            _centre = centre;
            _wallRadius = wallRadius;
            _capRadius = capRadius;
            _capHeight = capHeight;
            _maxHoldSeconds = maxHoldSeconds;
            _stations = stations ?? System.Array.Empty<Station>();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.7f, 0.2f);
            Gizmos.DrawWireSphere(_centre, _wallRadius);
            Gizmos.DrawWireSphere(_centre + Vector3.up * _capHeight, _capRadius);
            foreach (var s in _stations)
            {
                Gizmos.DrawLine(s.foot, s.top);
                Gizmos.DrawWireSphere(s.top, 0.15f);
            }
        }
    }
}
