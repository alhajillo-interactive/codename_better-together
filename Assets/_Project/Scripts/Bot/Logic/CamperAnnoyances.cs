using System;

namespace BetterTogether.Bot.Logic
{
    /// <summary>Things the gnomes can do once per match to anger the camper. Bit flags (they travel as a byte).</summary>
    [Flags]
    public enum CamperAnnoyance : byte
    {
        None = 0,
        /// <summary>Honk the car's horn.</summary>
        Horn = 1,
        /// <summary>Put the campfire out.</summary>
        Campfire = 2,
    }

    /// <summary>
    /// Which one-shot annoyances are still available this match, and how much rage each is worth (plain C#, unit tested). The owner
    /// replicates <see cref="UsedMask"/> so every peer can show the angry face over the ones that are left.
    /// </summary>
    public sealed class CamperAnnoyances
    {
        public float HornRage = 10f;
        public float CampfireRage = 8f;
        /// <summary>Rage of every tin can that hits him (not a one-shot: any can, any number of times).</summary>
        public float CanRage = 2f;
        /// <summary>Rage per second for each gnome dancing in his sight (at most <see cref="MaxDancers"/> count).</summary>
        public float DanceRagePerSecond = 3f;
        public int MaxDancers = 2;

        public byte UsedMask { get; private set; }

        public bool IsAvailable(CamperAnnoyance kind) => kind != CamperAnnoyance.None && (UsedMask & (byte)kind) == 0;

        /// <summary>Marks the annoyance as used. Returns the rage it is worth the first time, 0 after that.</summary>
        public float Use(CamperAnnoyance kind)
        {
            if (!IsAvailable(kind))
                return 0f;

            UsedMask |= (byte)kind;
            return kind switch
            {
                CamperAnnoyance.Horn => HornRage,
                CamperAnnoyance.Campfire => CampfireRage,
                _ => 0f,
            };
        }

        /// <summary>Rage of one tin can hitting him (it never runs out).</summary>
        public float Can() => CanRage;

        /// <summary>Rage earned by <paramref name="dancers"/> gnomes dancing in sight during <paramref name="seconds"/>.</summary>
        public float Dance(int dancers, float seconds)
        {
            if (dancers <= 0 || seconds <= 0f)
                return 0f;

            return Math.Min(dancers, Math.Max(0, MaxDancers)) * DanceRagePerSecond * seconds;
        }

        public void Reset() => UsedMask = 0;

        public void Restore(byte usedMask) => UsedMask = usedMask;
    }
}
