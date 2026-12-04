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
        private static readonly int GrassStartsId = Shader.PropertyToID("_GnoGrassTrailStarts");
        private static readonly int GrassEndsId = Shader.PropertyToID("_GnoGrassTrailEnds");
        private static readonly int GrassWeightsId = Shader.PropertyToID("_GnoGrassTrailWeights");
        private static readonly int GrassCountId = Shader.PropertyToID("_GnoGrassTrailCount");

        [Tooltip("Seconds for grass to recover after a character passes.")]
        [SerializeField, Min(0.1f)] private float _grassRecoveryTime = 0.85f;

        private readonly Vector4[] _buffer = new Vector4[PlantToucher.MaxTouchers];
        private readonly GrassTrail[] _grassTrails = new GrassTrail[PlantToucher.MaxTouchers];
        private readonly Vector4[] _grassStarts = new Vector4[PlantToucher.MaxTouchers * 2];
        private readonly Vector4[] _grassEnds = new Vector4[PlantToucher.MaxTouchers * 2];
        private readonly Vector4[] _grassWeights = new Vector4[PlantToucher.MaxTouchers * 2];

        private sealed class GrassTrail
        {
            private const int Capacity = 4;
            private readonly Vector3[] _points = new Vector3[Capacity];
            private readonly float[] _times = new float[Capacity];
            private int _head = -1, _count;
            public PlantToucher Owner;
            public Vector3 Point;
            public float Radius, LastSeen;

            public void Capture(PlantToucher owner, float now, float interval)
            {
                if (Owner != owner || now - LastSeen > interval * 2f || (Point - owner.Point).sqrMagnitude > 16f)
                {
                    _head = -1; _count = 0;
                }
                Owner = owner; Point = owner.Point; Radius = owner.Radius; LastSeen = now;
                if (_count > 0 && now - _times[_head] < interval) return;
                _head = (_head + 1) % Capacity;
                _points[_head] = Point; _times[_head] = now;
                _count = Mathf.Min(_count + 1, Capacity);
            }

            public Vector4 Sample(float target, float now, float recovery)
            {
                var point = Point;
                var time = LastSeen;
                if (target < time)
                {
                    for (var i = 0; i < _count; i++)
                    {
                        var index = (_head - i + Capacity) % Capacity;
                        var olderTime = _times[index];
                        if (olderTime <= target)
                        {
                            var blend = time > olderTime ? Mathf.Clamp01((target - olderTime) / (time - olderTime)) : 1f;
                            point = Vector3.Lerp(_points[index], point, blend);
                            time = Mathf.Lerp(olderTime, time, blend);
                            break;
                        }
                        point = _points[index]; time = olderTime;
                    }
                }
                return new Vector4(point.x, point.y, point.z, Mathf.Clamp01(1f - (now - time) / recovery));
            }
        }

        private GrassTrail FindGrassTrail(PlantToucher owner, float now)
        {
            for (var i = 0; i < _grassTrails.Length; i++)
                if (_grassTrails[i] != null && _grassTrails[i].Owner == owner) return _grassTrails[i];
            for (var i = 0; i < _grassTrails.Length; i++)
            {
                var trail = _grassTrails[i];
                if (trail != null && now - trail.LastSeen < _grassRecoveryTime) continue;
                if (trail == null) _grassTrails[i] = trail = new GrassTrail();
                return trail;
            }
            for (var i = 0; i < _grassTrails.Length; i++)
                if (_grassTrails[i].Owner == null || !_grassTrails[i].Owner.isActiveAndEnabled) return _grassTrails[i];
            return null;
        }

        private void LateUpdate()
        {
            var touchers = PlantToucher.All;
            var count = Mathf.Min(touchers.Count, _buffer.Length);
            var now = Time.time;
            var recovery = Mathf.Max(0.1f, _grassRecoveryTime);
            for (var i = 0; i < count; i++)
            {
                var point = touchers[i].Point;
                _buffer[i] = new Vector4(point.x, point.y, point.z, touchers[i].Radius);
                FindGrassTrail(touchers[i], now)?.Capture(touchers[i], now, recovery * 0.5f);
            }

            Shader.SetGlobalVectorArray(TouchersId, _buffer);
            Shader.SetGlobalInt(CountId, count);

            var segments = 0;
            for (var i = 0; i < _grassTrails.Length; i++)
            {
                var trail = _grassTrails[i];
                if (trail == null || now - trail.LastSeen >= recovery) continue;
                var current = trail.Sample(now, now, recovery);
                var middle = trail.Sample(now - recovery * 0.5f, now, recovery);
                var oldest = trail.Sample(now - recovery, now, recovery);
                StoreSegment(segments++, middle, current, trail.Radius);
                StoreSegment(segments++, oldest, middle, trail.Radius);
            }
            Shader.SetGlobalVectorArray(GrassStartsId, _grassStarts);
            Shader.SetGlobalVectorArray(GrassEndsId, _grassEnds);
            Shader.SetGlobalVectorArray(GrassWeightsId, _grassWeights);
            Shader.SetGlobalInt(GrassCountId, segments);
        }

        private void StoreSegment(int index, Vector4 start, Vector4 end, float radius)
        {
            _grassWeights[index] = new Vector4(start.w, end.w, 0, 0);
            start.w = radius;
            _grassStarts[index] = start;
            _grassEnds[index] = end;
        }

        private void OnDisable()
        {
            Shader.SetGlobalInt(CountId, 0);
            Shader.SetGlobalInt(GrassCountId, 0);
        }
    }
}
