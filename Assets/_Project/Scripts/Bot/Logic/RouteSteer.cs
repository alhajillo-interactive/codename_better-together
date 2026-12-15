namespace BetterTogether.Bot.Logic
{
    /// <summary>What the camper bot steers at this tick.</summary>
    public enum SteerTarget : byte
    {
        /// <summary>Nothing: he has arrived or stands still on purpose.</summary>
        None,
        /// <summary>The current corner of the route.</summary>
        Corner,
        /// <summary>Straight at the destination: there is no route yet, or the route ends short of it.</summary>
        Destination,
    }

    /// <summary>
    /// Plain rules of the camper bot's walking (unit tested). The bot routes on the gnome's NavMesh, which keeps the top of every prop
    /// the camper can step onto (a mushroom, a rock, a crate) as an island of its own. From such a top the route is partial: it ends at
    /// the island's edge. Stopping there froze him on the prop (Bryan, 2026-12-15); he must walk on, off the edge, and drop back to the
    /// ground, where a full route exists again.
    /// </summary>
    public static class RouteSteer
    {
        /// <summary>
        /// Where to steer. <paramref name="cornerCount"/> corners, the current one at <paramref name="cornerIndex"/>; <paramref name="atCorner"/>:
        /// he stands on it; <paramref name="partial"/>: the route ends short of the destination; <paramref name="arrived"/>: he is at the
        /// destination.
        /// </summary>
        public static SteerTarget Choose(int cornerCount, int cornerIndex, bool atCorner, bool partial, bool arrived)
        {
            if (arrived)
                return SteerTarget.None;

            if (cornerCount <= 0)
                return SteerTarget.Destination;

            var last = cornerIndex >= cornerCount - 1;
            if (!last || !atCorner)
                return SteerTarget.Corner;

            // At the last corner: a full route ends at the destination, so he is there; a partial one does not, so he walks on.
            return partial ? SteerTarget.Destination : SteerTarget.None;
        }

        /// <summary>True when the body stands on something more than <paramref name="step"/> metres above the walkable ground found below it.</summary>
        public static bool AboveGround(float bodyY, float groundY, float step) => bodyY - groundY > step;
    }
}
