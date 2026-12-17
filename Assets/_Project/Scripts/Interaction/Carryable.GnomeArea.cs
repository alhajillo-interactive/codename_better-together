using UnityEngine;

namespace BetterTogether.Interaction
{
    /// <summary>
    /// Thrown items stay where the gnomes can go (Bryan, 2026-12-17: "No quiero que se puedan lanzar cosas fuera del espacio que pueden
    /// acceder los gnomos, ni que spawnen cosas fuera de ese espacio"). The space is the gnomes' NavMesh (<see cref="GnomeArea"/>).
    /// <list type="bullet">
    /// <item>In the air: a thrown item that flies past the edge of the gnomes' ground meets an invisible wall: it is put back over the
    /// last point it flew over inside, with no sideways speed, and drops there.</item>
    /// <item>At rest: once it settles, if no gnome can reach it (off the NavMesh, or higher than <see cref="_gnomeReachHeight"/> above
    /// it, as on a roof), it pops back, with the respawn sound, onto the nearest gnome ground.</item>
    /// <item>Spawn: a start pose that is not over the gnomes' ground (a scene spot or a match spot) is moved onto the nearest one.
    /// Only the ground plane counts here, so a spot placed high on purpose (a shelf, a pole) is kept.</item>
    /// </list>
    /// Authority only for moving items (the start pose is fixed on every peer, the same way). For throwable items with
    /// <see cref="_keepInGnomeArea"/> on. Nothing allocated; one NavMesh query per tick only while a thrown item flies.
    /// </summary>
    public partial class Carryable
    {
        private const float AreaRestSpeed = 0.3f;
        private const float AreaSettleLift = 0.05f;

        [Header("Gnome area")]
        [Tooltip("Thrown, it never leaves the space the gnomes can reach (their NavMesh), and it never starts outside it.")]
        [SerializeField] private bool _keepInGnomeArea = true;
        [Tooltip("How far (m, on the ground plane) past the gnomes' NavMesh it may rest or start and still count as inside. Covers the "
                 + "holes the NavMesh leaves under tables and boxes.")]
        [SerializeField, Min(0.1f)] private float _gnomeAreaMargin = 1.5f;
        [Tooltip("How far (m, on the ground plane) past the gnomes' NavMesh it may fly before the invisible wall stops it. Wider than "
                 + "the margin above, so it still flies over a car or a tent; where it lands is checked again once it stops.")]
        [SerializeField, Min(0.1f)] private float _gnomeWallMargin = 2.5f;
        [Tooltip("Highest (m) above the gnomes' NavMesh a thrown item may come to rest and still count as reachable (a table, a box).")]
        [SerializeField, Min(0f)] private float _gnomeReachHeight = 2f;
        [Tooltip("How far (m) it looks for the gnomes' NavMesh: for the wall in the air and to bring it back.")]
        [SerializeField, Min(1f)] private float _gnomeAreaSearch = 10f;
        [Tooltip("Seconds a thrown item lies still before it is checked.")]
        [SerializeField, Min(0f)] private float _gnomeAreaRestSeconds = 0.5f;

        private bool _areaFlight;
        private Vector3 _areaLastInside;
        private float _areaRestSince = -1f;
        private bool _areaStartChecked;

        private bool GuardsGnomeArea => _keepInGnomeArea && _throwable;

        /// <summary>Every peer: where the item may start for this spot: the spot itself, or the nearest gnome ground when the spot is
        /// outside the gnomes' area (only for items kept in it).</summary>
        public Vector3 SpawnPointFor(Vector3 spot) => IntoGnomeArea(spot);

        // A start pose (scene or match spot) over the gnomes' ground: moved onto the nearest one when it is not. Every peer.
        private Vector3 IntoGnomeArea(Vector3 position)
        {
            if (!GuardsGnomeArea || GnomeArea.IsOver(position, _gnomeAreaMargin, _gnomeAreaSearch, out var known) || !known)
                return position;

            if (!GnomeArea.Nearest(position, _gnomeAreaSearch, out var inside))
                return position;

            Debug.LogWarning($"{name}: start spot {position} is outside the gnomes' area; it starts at {inside} instead.", this);
            return inside + Vector3.up * AreaSettleLift;
        }

        // Authority, from BeginFlight.
        private void StartAreaFlight()
        {
            if (!GuardsGnomeArea)
                return;

            _areaFlight = true;
            _areaLastInside = transform.position;
            _areaRestSince = -1f;
        }

        // Authority, every tick after TickFlight.
        private void TickGnomeArea()
        {
            if (!GuardsGnomeArea)
                return;

            if (!_areaStartChecked)
                CheckStartInGnomeArea();
            if (!_areaFlight)
                return;

            if (HolderCount > 0 || IsPinned || Inert || _body.isKinematic)
            {
                _areaFlight = false;
                return;
            }

            var position = _body.position;
            var velocity = _body.linearVelocity;
            if (velocity.sqrMagnitude > AreaRestSpeed * AreaRestSpeed)
            {
                _areaRestSince = -1f;
                if (GnomeArea.IsOver(position, _gnomeWallMargin, _gnomeAreaSearch, out var known))
                    _areaLastInside = position;
                else if (known)
                    WallBack(position, velocity);
                return;
            }

            if (_areaRestSince < 0f)
            {
                _areaRestSince = Time.time;
                return;
            }

            if (Time.time - _areaRestSince < _gnomeAreaRestSeconds)
                return;

            _areaFlight = false;
            if (GnomeArea.Contains(position, _gnomeAreaMargin, _gnomeReachHeight))
                return;

            if (GnomeArea.Nearest(_areaLastInside, _gnomeAreaSearch, out var back) || GnomeArea.Nearest(position, _gnomeAreaSearch, out back))
                Relocate(back + Vector3.up * AreaSettleLift, transform.rotation, true);
            else if (StartPoseIsUsable())
                ReturnToStart(true);
        }

        // The invisible wall: back over the last point inside, straight down from there.
        private void WallBack(Vector3 position, Vector3 velocity)
        {
            var back = new Vector3(_areaLastInside.x, position.y, _areaLastInside.z);
            _body.position = back;
            transform.position = back;
            if (_networkTransform != null)
                _networkTransform.Teleport(back, transform.rotation);
            _body.linearVelocity = new Vector3(0f, Mathf.Min(velocity.y, 0f), 0f);
            _body.angularVelocity *= 0.5f;
        }

        // Authority, once (the NavMesh is loaded by the first tick): a scene spot outside the gnomes' ground moves, and the item with it.
        private void CheckStartInGnomeArea()
        {
            _areaStartChecked = true;
            var fixedStart = IntoGnomeArea(_startPosition);
            if (fixedStart == _startPosition)
                return;

            var atStart = (transform.position - _startPosition).sqrMagnitude < 0.25f;
            _startPosition = fixedStart;
            _startPoseValid = ComputeStartPoseValid();
            if (atStart && HolderCount == 0 && !IsPinned && !Inert)
                Relocate(fixedStart, transform.rotation, false);
        }
    }
}
