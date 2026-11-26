using BetterTogether.Interaction;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>What a bot does in a carry job.</summary>
    public enum CarryRole : byte { Helper, Leader, Follower }

    /// <summary>
    /// A two-gnome carry run by bots (B2.4): either one bot helping a human with a heavy item (the bot never leads), or two bots carrying it
    /// to a destination (the leader is the bot with the lower seat). Plain C# state shared by the coordinator and the brains, pooled by the
    /// <see cref="BotCoordinator"/> (never allocated per tick), master-local and never networked: a new master starts with none and recovers
    /// the state of the bots from the replicated holders of the <see cref="Carryable"/>.
    /// </summary>
    public sealed class CarryJob
    {
        public enum CarryKind : byte { HelpHuman, BotPair }

        public enum CarryStatus : byte { Idle, Running, Succeeded, Cancelled }

        public CarryKind Kind { get; private set; }
        public CarryStatus Status { get; private set; }
        /// <summary>Changes every time the pooled object is started again, so a brain holding an old job notices.</summary>
        public int Generation { get; private set; }
        public Carryable Item { get; private set; }
        /// <summary>The human being helped (HelpHuman), or null.</summary>
        public PlayerCharacter Human { get; private set; }
        public PlayerInteractor HumanInteractor { get; private set; }
        public PlayerCharacter Leader { get; private set; }
        public PlayerInteractor LeaderInteractor { get; private set; }
        public PlayerCharacter Follower { get; private set; }
        public PlayerInteractor FollowerInteractor { get; private set; }
        public Vector3 Destination { get; private set; }
        /// <summary>Which end of the item (+1 / -1 along the axis of <see cref="CarryGeometry"/>) the leader takes (BotPair).</summary>
        public int LeaderSign { get; private set; }
        public float StartTime { get; private set; }
        public float EndTime { get; private set; }
        public string Reason { get; private set; }
        /// <summary>Brains that still hold this job (it goes back to the pool when they all left).</summary>
        public int BrainsInside;
        /// <summary>The coordinator already sent the telemetry of this job.</summary>
        public bool Reported;
        /// <summary>The job came from the recovery after a master change: the bot already holds the item.</summary>
        public bool Recovered { get; private set; }

        public void BeginHelp(Carryable item, PlayerCharacter human, PlayerInteractor humanInteractor, float now, bool recovered)
        {
            Reset(CarryKind.HelpHuman, item, now);
            Human = human;
            HumanInteractor = humanInteractor;
            Recovered = recovered;
        }

        public void BeginPair(Carryable item, PlayerCharacter leader, PlayerInteractor leaderInteractor, int leaderSign,
            PlayerCharacter follower, PlayerInteractor followerInteractor, Vector3 destination, float now)
        {
            Reset(CarryKind.BotPair, item, now);
            Leader = leader;
            LeaderInteractor = leaderInteractor;
            Follower = follower;
            FollowerInteractor = followerInteractor;
            LeaderSign = leaderSign;
            Destination = destination;
        }

        private void Reset(CarryKind kind, Carryable item, float now)
        {
            Generation++;
            Kind = kind;
            Status = CarryStatus.Running;
            Item = item;
            Human = null;
            HumanInteractor = null;
            Leader = null;
            LeaderInteractor = null;
            Follower = null;
            FollowerInteractor = null;
            Destination = default;
            LeaderSign = 1;
            StartTime = now;
            EndTime = 0f;
            Reason = null;
            BrainsInside = 0;
            Reported = false;
            Recovered = false;
        }

        public void Succeed(float now, string reason = "ok")
        {
            if (Status != CarryStatus.Running)
                return;

            Status = CarryStatus.Succeeded;
            EndTime = now;
            Reason = reason;
        }

        public void Cancel(string reason, float now)
        {
            if (Status != CarryStatus.Running)
                return;

            Status = CarryStatus.Cancelled;
            EndTime = now;
            Reason = reason;
        }

        public void Recycle()
        {
            Status = CarryStatus.Idle;
            Item = null;
            Human = null;
            HumanInteractor = null;
            Leader = null;
            LeaderInteractor = null;
            Follower = null;
            FollowerInteractor = null;
            BrainsInside = 0;
        }
    }

    /// <summary>Where the ends of a heavy item are, from its own geometry (never magic numbers). No allocation.</summary>
    public static class CarryGeometry
    {
        /// <summary>
        /// The item's longest horizontal axis: <paramref name="center"/> of its colliders, unit flat <paramref name="axis"/> and the
        /// <paramref name="half"/> length along it (m). Works for an item lying on any of its local axes.
        /// </summary>
        public static void GetAxis(Carryable item, out Vector3 center, out Vector3 axis, out float half)
        {
            var t = item.transform;
            var rotation = t.rotation;
            center = t.position + rotation * item.HoldCenter;
            var extents = item.HoldHalfExtents;
            axis = Vector3.forward;
            half = 0f;
            for (var i = 0; i < 3; i++)
            {
                var local = i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;
                var world = rotation * local;
                world.y = 0f;
                var flat = world.magnitude;
                if (flat < 0.01f)
                    continue;

                var reach = extents[i] * flat;
                if (reach > half)
                {
                    half = reach;
                    axis = world / flat;
                }
            }

            if (half <= 0f)
                half = item.HoldRadius;
        }

        /// <summary>+1 or -1: the end of the axis that is farther from <paramref name="from"/> (<paramref name="nearest"/>: the nearer one).</summary>
        public static int EndSign(Vector3 center, Vector3 axis, Vector3 from, bool nearest)
        {
            var side = Vector3.Dot(from - center, axis);
            var far = side >= 0f ? -1 : 1;
            return nearest ? -far : far;
        }

        /// <summary>The point beyond an end of the item (<paramref name="standoff"/> m past its edge).</summary>
        public static Vector3 EndPoint(Vector3 center, Vector3 axis, float half, int sign, float standoff) =>
            center + axis * (sign * (half + standoff));
    }
}
