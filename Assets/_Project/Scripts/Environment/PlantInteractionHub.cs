using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// Sends the active <see cref="PlantToucher"/>s to the vegetation shader every frame (global array _GnoTouchers: xyz point,
    /// w radius; _GnoTouchCount). One per scene. No allocations: the buffer is reused.
    /// </summary>
    public class PlantInteractionHub : MonoBehaviour
    {
        private static readonly int TouchersId = Shader.PropertyToID("_GnoTouchers");
        private static readonly int CountId = Shader.PropertyToID("_GnoTouchCount");

        private readonly Vector4[] _buffer = new Vector4[PlantToucher.MaxTouchers];

        private void LateUpdate()
        {
            var touchers = PlantToucher.All;
            var count = Mathf.Min(touchers.Count, _buffer.Length);
            for (var i = 0; i < count; i++)
            {
                var point = touchers[i].Point;
                _buffer[i] = new Vector4(point.x, point.y, point.z, touchers[i].Radius);
            }

            Shader.SetGlobalVectorArray(TouchersId, _buffer);
            Shader.SetGlobalInt(CountId, count);
        }

        private void OnDisable() => Shader.SetGlobalInt(CountId, 0);
    }
}
