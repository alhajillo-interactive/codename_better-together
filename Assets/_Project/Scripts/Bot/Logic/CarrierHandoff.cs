namespace BetterTogether.Bot.Logic
{
    /// <summary>Who carries a trap's ingredient.</summary>
    public enum CarrierVerdict : byte
    {
        /// <summary>Nothing to carry (the window is closed, the trap is armed, the item cannot be reached).</summary>
        Idle,
        /// <summary>The item is free: the humans get a moment to take it.</summary>
        WaitForHuman,
        /// <summary>A human carries it: the bots protect and bait.</summary>
        HumanCarries,
        /// <summary>Nobody took it in time (or no human plays): a bot takes it, the humans protect.</summary>
        BotTakes,
        /// <summary>A bot already carries it.</summary>
        BotCarries,
    }

    /// <summary>
    /// The flag carrier rule of the gnome team (plain C#, unit tested). A free ingredient waits <see cref="HumanGraceSeconds"/> for a
    /// human; then a bot takes it and the human becomes a protector. The clock starts again whenever the item is carried or unavailable.
    /// Master only, local, nothing networked: a new master simply gives the humans the grace again.
    /// </summary>
    public sealed class CarrierHandoff
    {
        public float HumanGraceSeconds = 10f;

        private float _freeSince = -1f;

        public float FreeSince => _freeSince;

        public CarrierVerdict Tick(float now, bool available, bool humanHolds, bool botHolds, bool anyHumanGnome)
        {
            if (!available)
            {
                _freeSince = -1f;
                return CarrierVerdict.Idle;
            }

            if (botHolds)
            {
                _freeSince = -1f;
                return CarrierVerdict.BotCarries;
            }

            if (humanHolds)
            {
                _freeSince = -1f;
                return CarrierVerdict.HumanCarries;
            }

            if (!anyHumanGnome)
                return CarrierVerdict.BotTakes;

            if (_freeSince < 0f)
                _freeSince = now;

            return now - _freeSince >= HumanGraceSeconds ? CarrierVerdict.BotTakes : CarrierVerdict.WaitForHuman;
        }

        public void Reset() => _freeSince = -1f;
    }

    /// <summary>
    /// Whether the carrier may walk up to the trap's spot now (plain C#, unit tested): not while the camper stands close to it, unless he
    /// is far enough and somebody keeps him busy. The carrier waits at a safe distance and asks for a bait meanwhile.
    /// </summary>
    public static class ApproachGate
    {
        public static bool MayApproach(bool camperKnown, float camperToSpot, float safeRadius, bool someoneBaiting)
        {
            if (!camperKnown || camperToSpot >= safeRadius)
                return true;

            return someoneBaiting && camperToSpot >= safeRadius * 0.5f;
        }
    }
}
