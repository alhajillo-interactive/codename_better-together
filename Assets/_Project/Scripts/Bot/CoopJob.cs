using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// A cooperative job (B2.2): a recipe with two places filled by bots. Plain C# state shared by the coordinator and the two brains;
    /// pooled by the <see cref="BotCoordinator"/> (never allocated per tick), master-local, never networked.
    /// </summary>
    public sealed class CoopJob
    {
        public enum JobStatus : byte { Idle, Running, Succeeded, Cancelled }

        private readonly PlayerCharacter[] _slots = new PlayerCharacter[2];

        public CoopRecipe Recipe { get; private set; }
        public JobStatus Status { get; private set; }
        /// <summary>Changes every time the pooled object is started again, so a brain holding an old job notices.</summary>
        public int Generation { get; private set; }
        public float StartTime { get; private set; }
        public float EndTime { get; private set; }
        public string Reason { get; private set; }

        /// <summary>Barrier counters per slot: how many WaitPartner steps each slot has reached.</summary>
        public readonly int[] Barrier = new int[2];
        public readonly bool[] SlotDone = new bool[2];
        public readonly float[] SlotSince = new float[2];
        /// <summary>Simulation time the booster launched its partner; negative when it has not.</summary>
        public float BoostSentAt = -1f;
        /// <summary>The slot that ends on the ledge (the one whose last GoTo targets a Landing spot), or -1.</summary>
        public int UpSlot = -1;
        public Vector3 LandingPosition;
        public float LedgeY;
        /// <summary>Flat direction from the landing back to the approach side (the way down).</summary>
        public Vector3 DescentDirection;
        public float DwellSeconds;
        public float LedgeSince = -1f;
        public float AllDoneSince = -1f;
        /// <summary>Brains that still hold this job (it goes back to the pool when they all left).</summary>
        public int BrainsInside;
        /// <summary>The coordinator already sent the telemetry row of this job.</summary>
        public bool Reported;
        /// <summary>B6: the tower of three of a human (two bots hold it for the human on top). A human near its spots is expected, not a reservation.</summary>
        public bool ForHuman;
        /// <summary>B6: graph link number of the job started by a link (stranded bot, tower of three), or -1.</summary>
        public int LinkIndex = -1;

        // ---- Contract with a human (B2.3): one place may belong to a human gnome, who is never moved without their key ----

        /// <summary>The slot held by a human, or -1 when both places are bots.</summary>
        public int HumanSlot = -1;
        /// <summary>The human stands at the spot of its place and the bot waits for its action (R or the climb click).</summary>
        public bool HumanAssumed;
        public float AssumedSince = -1f;
        /// <summary>Simulation time the bot stood at its spot with the offer up; negative until then.</summary>
        public float OfferStart = -1f;
        /// <summary>Seconds the bot waits for the human after <see cref="OfferStart"/>.</summary>
        public float OfferWait;
        /// <summary>The bot is late for a human who is waiting: it says "Ya voy" (state for the speech bubble of B2.5).</summary>
        /// <summary>A human reserves a point of the prank this job plays (set by the coordinator at 5 Hz; the bot waits, B3.4).</summary>
        public bool PointReserved;
        public float PointReservedSince = -1f;
        public bool ComingSaid;
        public float ComingSince = -1f;

        public PlayerCharacter GetSlot(int slot) => _slots[slot];

        public void SetSlot(int slot, PlayerCharacter character, float now)
        {
            _slots[slot] = character;
            SlotSince[slot] = now;
        }

        public void Begin(CoopRecipe recipe, PlayerCharacter a, PlayerCharacter b, float now, float dwellSeconds)
        {
            Generation++;
            Recipe = recipe;
            Status = JobStatus.Running;
            StartTime = now;
            EndTime = 0f;
            Reason = null;
            _slots[0] = a;
            _slots[1] = b;
            SlotSince[0] = now;
            SlotSince[1] = now;
            Barrier[0] = 0;
            Barrier[1] = 0;
            SlotDone[0] = false;
            SlotDone[1] = false;
            BoostSentAt = -1f;
            UpSlot = -1;
            LedgeSince = -1f;
            AllDoneSince = -1f;
            BrainsInside = 0;
            Reported = false;
            ForHuman = false;
            LinkIndex = -1;
            HumanSlot = -1;
            HumanAssumed = false;
            AssumedSince = -1f;
            OfferStart = -1f;
            OfferWait = 0f;
            ComingSaid = false;
            ComingSince = -1f;
            PointReserved = false;
            PointReservedSince = -1f;
            DwellSeconds = dwellSeconds;
        }

        public void Succeed(float now)
        {
            if (Status != JobStatus.Running)
                return;

            Status = JobStatus.Succeeded;
            EndTime = now;
            Reason = "ok";
        }

        /// <summary>Cancels a running job (any slot may call it: a step timed out, a place became invalid...).</summary>
        public void Cancel(string reason, float now)
        {
            if (Status != JobStatus.Running)
                return;

            Status = JobStatus.Cancelled;
            EndTime = now;
            Reason = reason;
        }

        public void Recycle()
        {
            Status = JobStatus.Idle;
            Recipe = null;
            _slots[0] = null;
            _slots[1] = null;
            BrainsInside = 0;
        }
    }
}
