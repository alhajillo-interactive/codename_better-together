using UnityEngine;

namespace BetterTogether.Diagnostics
{
    /// <summary>Runs first in LateUpdate to capture the pose CamperIK's LateUpdate starts from (floor / pin shift measurement).</summary>
    [DefaultExecutionOrder(-32000)]
    [RequireComponent(typeof(CamperFootProbe))]
    public sealed class CamperFootProbePre : MonoBehaviour
    {
        private CamperFootProbe _probe;

        private void Awake() => _probe = GetComponent<CamperFootProbe>();

        private void LateUpdate() => _probe.CapturePreLate();
    }
}
