using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// Diegetic guidance: the magic forest is the gnomes' accomplice and points at the current prank. Flowers lean toward it,
    /// idle flytraps turn their heads to it, a swarm of fireflies circles it and a shaft of sunlight falls through the canopy on
    /// it. Local presentation only; the prank director (or a look-dev cycle) sets <see cref="Target"/>.
    /// </summary>
    public class PrankFocus : MonoBehaviour
    {
        /// <summary>The focus of the loaded scene, if any.</summary>
        public static PrankFocus Current { get; private set; }

        [Tooltip("Prank spots, in prank order.")]
        [SerializeField] private Transform[] _spots = System.Array.Empty<Transform>();
        [Tooltip("Spot index lit at start (-1 none).")]
        [SerializeField] private int _startSpot = 1;
        [Tooltip("Look-dev only: seconds between moving to the next spot (0 = never).")]
        [SerializeField, Min(0f)] private float _cycleSeconds;
        [Tooltip("Firefly swarm that circles the target.")]
        [SerializeField] private Transform _swarm;
        [Tooltip("Sunbeam that falls on the target.")]
        [SerializeField] private Transform _sunbeam;
        [Tooltip("Flowers that lean toward the target.")]
        [SerializeField] private Transform[] _flowers = System.Array.Empty<Transform>();
        [Tooltip("Lean of the flowers toward the target (degrees).")]
        [SerializeField] private float _flowerLean = 22f;
        [Tooltip("Flowers farther than this from the target do not lean (m).")]
        [SerializeField, Min(0f)] private float _flowerRange = 11f;

        private readonly List<Quaternion> _flowerRest = new();
        private float _nextCycle;
        private int _index = -1;

        /// <summary>Current target point, or null when no prank is lit.</summary>
        public Transform Target { get; private set; }

        private void OnEnable()
        {
            Current = this;
            _flowerRest.Clear();
            foreach (var flower in _flowers)
                _flowerRest.Add(flower != null ? flower.rotation : Quaternion.identity);
            Show(_startSpot);
            _nextCycle = Time.time + _cycleSeconds;
        }

        private void OnDisable()
        {
            if (Current == this)
                Current = null;
        }

        /// <summary>Lights the spot of prank <paramref name="index"/> (0-based); -1 turns the guidance off.</summary>
        public void Show(int index)
        {
            _index = index;
            Target = index >= 0 && index < _spots.Length ? _spots[index] : null;
            var active = Target != null;
            if (_swarm != null)
                _swarm.gameObject.SetActive(active);
            if (_sunbeam != null)
                _sunbeam.gameObject.SetActive(active);
            if (!active)
                return;
            if (_swarm != null)
                _swarm.position = Target.position;
            if (_sunbeam != null)
                _sunbeam.position = Target.position;
        }

        private void Update()
        {
            if (_cycleSeconds > 0f && Time.time >= _nextCycle && _spots.Length > 0)
            {
                _nextCycle = Time.time + _cycleSeconds;
                Show((_index + 1) % _spots.Length);
            }

            var dt = Time.deltaTime;
            for (var i = 0; i < _flowers.Length; i++)
            {
                var flower = _flowers[i];
                if (flower == null)
                    continue;

                var rest = _flowerRest[i];
                var wanted = rest;
                if (Target != null)
                {
                    var to = Target.position - flower.position;
                    to.y = 0f;
                    var distance = to.magnitude;
                    if (distance > 0.1f && distance < _flowerRange)
                    {
                        var axis = Vector3.Cross(Vector3.up, to / distance);
                        wanted = Quaternion.AngleAxis(_flowerLean * (1f - distance / _flowerRange * 0.5f), axis) * rest;
                    }
                }

                flower.rotation = Quaternion.Slerp(flower.rotation, wanted, 1f - Mathf.Exp(-1.5f * dt));
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor only: wiring from the level dressing.</summary>
        public void Configure(Transform[] spots, Transform swarm, Transform sunbeam, Transform[] flowers, float cycleSeconds)
        {
            _spots = spots;
            _swarm = swarm;
            _sunbeam = sunbeam;
            _flowers = flowers;
            _cycleSeconds = cycleSeconds;
        }
#endif
    }
}
