using UnityEngine;

namespace BetterTogether.Interaction
{
    /// <summary>
    /// The one rule for what the crosshair dot means (interactions with E and climbing onto a gnome): what is exactly under the dot
    /// wins; if nothing usable is, the usable thing within reach that is closest to the dot, inside a small margin around it.
    /// The margin is an angle (what the screen shows, at any distance) with a minimum in metres, so something big and close is not
    /// lost because a few centimetres off the dot are many degrees. Pure maths, no allocation.
    /// </summary>
    public static class AimMargin
    {
        /// <summary>
        /// How far a target is from the dot: the angle (degrees) between the crosshair ray and the target's point nearest to it, and
        /// that point's distance (m) from the ray. <paramref name="nearest"/> is the point.
        /// </summary>
        public static float OffDot(Vector3 camera, Vector3 forward, Collider target, out float lateral, out Vector3 nearest)
        {
            // Two rounds of "nearest point on the ray -> nearest point on the collider" converge well enough for boxes and capsules.
            var bounds = target.bounds;
            var along = Mathf.Max(0f, Vector3.Dot(bounds.center - camera, forward));
            nearest = Closest(target, camera + forward * along);
            along = Mathf.Max(0f, Vector3.Dot(nearest - camera, forward));
            nearest = Closest(target, camera + forward * along);
            return Measure(camera, forward, nearest, out lateral);
        }

        /// <summary>Same measure for a body seen as a vertical segment (a gnome from its feet to the top of its head).</summary>
        public static float OffDot(Vector3 camera, Vector3 forward, Vector3 feet, float height, out float lateral, out Vector3 nearest)
        {
            var top = feet + Vector3.up * height;
            // Nearest point of the segment to the ray line (closest points of two lines, clamped to the segment).
            var u = top - feet;
            var w = feet - camera;
            var b = Vector3.Dot(forward, u);
            var c = Vector3.Dot(u, u);
            var d = Vector3.Dot(forward, w);
            var e = Vector3.Dot(u, w);
            var denominator = c - b * b;
            var t = denominator > 1e-6f ? Mathf.Clamp01((b * d - e) / denominator) : 0f;
            nearest = feet + u * t;
            return Measure(camera, forward, nearest, out lateral);
        }

        /// <summary>Inside the margin: within <paramref name="angle"/> degrees of the dot, or within <paramref name="radius"/> metres of the ray.</summary>
        public static bool Within(float offAngle, float lateral, float angle, float radius) => offAngle <= angle || lateral <= radius;

        private static float Measure(Vector3 camera, Vector3 forward, Vector3 point, out float lateral)
        {
            var to = point - camera;
            var along = Vector3.Dot(to, forward);
            if (along <= 0f)
            {
                lateral = float.MaxValue;
                return 180f;
            }

            lateral = (to - forward * along).magnitude;
            return Mathf.Atan2(lateral, along) * Mathf.Rad2Deg;
        }

        // Collider.ClosestPoint only works on primitives and convex meshes; anything else uses its bounds.
        private static Vector3 Closest(Collider c, Vector3 p) =>
            c is BoxCollider || c is SphereCollider || c is CapsuleCollider || (c is MeshCollider mesh && mesh.convex)
                ? c.ClosestPoint(p)
                : c.ClosestPointOnBounds(p);
    }
}
