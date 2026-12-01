using UnityEngine;

namespace BetterTogether.Cinematics
{
    /// <summary>
    /// Route of the motorhome in the Alturas intro, shared by the level dresser (which keeps the forest off the road and the
    /// meadow, and the plants along the rest unmerged so they can be knocked one by one) and by <see cref="CamperIntro"/>.
    /// World space, ground positions (y is filled from the terrain).
    /// Road (north, with a map over the windshield) → misses the left turn → hops into the meadow → through the forest →
    /// giant puffball → over the canopy → the clearing.
    /// </summary>
    public static class CamperIntroPath
    {
        /// <summary>Where the road shot starts, far south-west.</summary>
        public static readonly Vector3 RoadStart = new(-34.5f, 0f, -38f);
        /// <summary>The bend he never takes: the road turns left (west), he goes straight on.</summary>
        public static readonly Vector3 Curve = new(-34f, 0f, -25f);
        /// <summary>Bezier control and end of the road's left turn.</summary>
        public static readonly Vector3 RoadTurn = new(-34f, 0f, -19.5f);
        public static readonly Vector3 RoadEnd = new(-40f, 0f, -18.5f);
        /// <summary>Where he lands in the meadow and starts driving through the forest.</summary>
        public static readonly Vector3 DriveStart = new(-31.5f, 0f, -16f);
        /// <summary>The giant puffball that catapults him.</summary>
        public static readonly Vector3 Launch = new(-24f, 0f, 6f);
        /// <summary>First touchdown in the clearing.</summary>
        public static readonly Vector3 Touchdown = new(-3f, 0f, 5.2f);
        /// <summary>Where it ends up: the camp's design position (pivot under the body, facing +X).</summary>
        public static readonly Vector3 Rest = new(0f, 0f, 5f);

        /// <summary>Plants closer than this to the route (horizontally) stay separate objects so the intro can knock them.</summary>
        public const float Corridor = 7f;
        /// <summary>Half width of the road plus its verges, kept free of forest.</summary>
        public const float RoadClear = 3.4f;
        /// <summary>Radius of the meadow he lands in, kept free of trees.</summary>
        public const float MeadowClear = 6.5f;

        /// <summary>Point on the road's left turn, t from 0 (the bend) to 1 (the end).</summary>
        public static Vector3 Turn(float t)
        {
            var a = Vector3.Lerp(Curve, RoadTurn, t);
            var b = Vector3.Lerp(RoadTurn, RoadEnd, t);
            return Vector3.Lerp(a, b, t);
        }

        /// <summary>Horizontal distance from a ground point to the route.</summary>
        public static float Distance(Vector2 p)
        {
            var d = Mathf.Min(Segment(p, Flat(RoadStart), Flat(Curve)), Segment(p, Flat(Curve), Flat(DriveStart)));
            d = Mathf.Min(d, Segment(p, Flat(DriveStart), Flat(Launch)));
            d = Mathf.Min(d, Segment(p, Flat(Launch), Flat(Touchdown)));
            return Mathf.Min(d, Segment(p, Flat(Touchdown), Flat(Rest)));
        }

        /// <summary>True on the road (with its turn) or in the landing meadow: the forest leaves these open.</summary>
        public static bool Open(Vector2 p)
        {
            if (Vector2.Distance(p, Flat(DriveStart)) < MeadowClear || Segment(p, Flat(RoadStart), Flat(Curve)) < RoadClear)
                return true;
            for (var i = 0; i < 8; i++)
                if (Segment(p, Flat(Turn(i / 8f)), Flat(Turn((i + 1) / 8f))) < RoadClear)
                    return true;
            return false;
        }

        private static Vector2 Flat(Vector3 v) => new(v.x, v.z);

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
