namespace BetterTogether.Bot.Logic
{
    /// <summary>
    /// The honey act in its new order (plain C#, unit tested; Bryan, 2026-12-17): the camper first takes his honey out and sits to eat
    /// it by his side table; the gnomes' mission is "roba la miel y ponla en un lugar seguro". One lures him off the chair, another
    /// steals the jar and hides it in the gnomes' hiding place. Back at his chair with no honey he gets angry and goes for the engine:
    /// out of the car, onto the bench, and he works at it. Then the gnomes lure him away from the engine, fetch the jar from the hiding
    /// place and pour it on the engine. These are the rules of that hiding place and of when the honey may go on the engine.
    /// </summary>
    public static class HoneyStash
    {
        /// <summary>
        /// Whether a jar lies in the hiding place: within <paramref name="radius"/> of its point on the ground plane and less than
        /// <paramref name="height"/> above or below it. (dx, dy, dz) is the jar's position minus the hiding place's.
        /// </summary>
        public static bool InHidingPlace(float dx, float dy, float dz, float radius, float height)
        {
            if (radius <= 0f)
                return false;
            if (dy > height || dy < -height)
                return false;
            return dx * dx + dz * dz <= radius * radius;
        }

        /// <summary>
        /// Whether the engine takes the honey where it rests now, before the camper's own work shuts it
        /// (<see cref="EngineWork.HoneyWindow"/>). With the honey break first (<paramref name="honeyFirst"/>) only the engine on the
        /// bench does: the honey comes out before the engine leaves the car, and pouring it on the engine still in the car would skip his
        /// work at the bench. A scene without the honey break keeps the old rule: in the car while he takes it out, or on the bench.
        /// </summary>
        public static bool EngineTakesHoney(bool honeyFirst, bool engineInCarStep, bool engineOnBenchStep) =>
            engineOnBenchStep || engineInCarStep && !honeyFirst;

        /// <summary>
        /// Whether a loose stolen jar goes back to his side table: it has rested <paramref name="restedSeconds"/> and it is not in the
        /// hiding place. A hidden jar stays there for the rest of the act.
        /// </summary>
        public static bool GoesBackToTable(bool hidden, float restedSeconds, float returnSeconds) => !hidden && restedSeconds >= returnSeconds;

        /// <summary>
        /// Whether a gnome bot should go for the jar now: it is out and the act is on, and it is not already hidden, unless the engine
        /// is on the bench (then it is fetched from the hiding place for the engine).
        /// </summary>
        public static bool WorthTaking(bool windowOpen, bool actOn, bool hidden, bool engineOnBench) =>
            windowOpen || actOn && (!hidden || engineOnBench);

        /// <summary>
        /// Where a gnome carrying the jar takes it: to the engine once it rests on the bench, else to the hiding place (when the level
        /// has one).
        /// </summary>
        public static bool CarryToHidingPlace(bool hasHidingPlace, bool windowOpen, bool engineOnBench) =>
            hasHidingPlace && !windowOpen && !engineOnBench;
    }
}
