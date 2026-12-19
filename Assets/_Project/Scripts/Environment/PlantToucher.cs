using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// Anything that pushes vegetation aside (players, a thrown object): grass and leaves bend away from it in the shader and
    /// big plants (<see cref="LivingPlant"/>, <see cref="CarnivoreTrap"/>) react when it comes close. Local presentation only:
    /// every peer registers the proxies it sees, so everyone sees the same plants move.
    /// </summary>
    public class PlantToucher : MonoBehaviour
    {
        /// <summary>The shader reads at most this many touchers (StylizedPlant: _GnoTouchers).</summary>
        public const int MaxTouchers = 8;

        private static readonly List<PlantToucher> _all = new();

        /// <summary>Active touchers, in registration order.</summary>
        public static IReadOnlyList<PlantToucher> All => _all;

        [Tooltip("Radius (m) inside which grass and leaves bend away.")]
        [SerializeField, Min(0.1f)] private float _radius = 0.8f;
        [Tooltip("Height of the touch point above this transform (m): roughly the hips.")]
        [SerializeField] private float _height = 0.4f;

        private Vector3 _lastPosition;

        public float Radius => _radius;

        /// <summary>The player this toucher belongs to, or null (a thrown object).</summary>
        public Player.PlayerCharacter Character { get; private set; }

        private void Awake() => Character = GetComponentInParent<Player.PlayerCharacter>();

        /// <summary>Resizes the touch to the body (a gnome parts a much smaller patch than the camper).</summary>
        public void SetSize(float radius, float height)
        {
            _radius = Mathf.Max(0.1f, radius);
            _height = height;
        }
        public Vector3 Point => transform.position + Vector3.up * _height;

        /// <summary>Horizontal speed (m/s), measured from the last frame; plants react harder to someone running through them.</summary>
        public float Speed { get; private set; }

        private void OnEnable()
        {
            _all.Add(this);
            _lastPosition = transform.position;
        }

        private void OnDisable() => _all.Remove(this);

        private void LateUpdate()
        {
            var position = transform.position;
            var delta = position - _lastPosition;
            delta.y = 0f;
            Speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
            _lastPosition = position;
        }

        /// <summary>Nearest active toucher to a point and its horizontal distance; null when there is none.</summary>
        public static PlantToucher Nearest(Vector3 point, out float distance)
        {
            PlantToucher best = null;
            distance = float.MaxValue;
            for (var i = 0; i < _all.Count; i++)
            {
                var offset = _all[i].Point - point;
                offset.y = 0f;
                var d = offset.magnitude;
                if (d < distance)
                {
                    distance = d;
                    best = _all[i];
                }
            }

            return best;
        }
    }
}
