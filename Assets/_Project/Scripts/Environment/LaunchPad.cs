using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// A surface that throws whoever lands on it: puffball bounce, leaf see-saw, pitcher geyser. Holds the launch numbers and plays
    /// a squash on the visual. Blockout version: the height test walker reads it; the networked player will read the same values.
    /// </summary>
    public class LaunchPad : MonoBehaviour
    {
        [Tooltip("Apex of the launch above the landing point (m).")]
        [SerializeField, Min(0f)] private float _height = 2.5f;
        [Tooltip("Horizontal velocity added by the launch (world space, m/s).")]
        [SerializeField] private Vector3 _push;
        [Tooltip("Visual that squashes when used. Optional; defaults to this transform.")]
        [SerializeField] private Transform _visual;

        private Vector3 _baseScale;
        private float _popTime = -10f;

        public float Height => _height;
        public Vector3 Push => _push;

        private void Awake()
        {
            if (_visual == null)
                _visual = transform;
            _baseScale = _visual.localScale;
        }

        /// <summary>Plays the squash-and-stretch of a launch.</summary>
        public void Pop() => _popTime = Time.time;

        private void LateUpdate()
        {
            var t = Time.time - _popTime;
            if (t > 0.6f)
            {
                _visual.localScale = _baseScale;
                return;
            }

            var wobble = Mathf.Sin(t * 30f) * Mathf.Exp(-t * 7f) * 0.35f;
            _visual.localScale = new Vector3(_baseScale.x * (1f + wobble * 0.5f), _baseScale.y * (1f - wobble), _baseScale.z * (1f + wobble * 0.5f));
        }

#if UNITY_EDITOR
        /// <summary>Editor only: set by the blockout builder.</summary>
        public void Configure(float height, Vector3 push)
        {
            _height = height;
            _push = push;
        }
#endif
    }
}
