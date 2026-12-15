using System;
using Fusion;

namespace BetterTogether.Player
{
    /// <summary>
    /// Stable identity of one participant of the match, human or bot. A human is its player (<c>PlayerRef.RawEncoded</c>, &gt; 0);
    /// a bot is 1000 + its seat (1..3). Unlike <c>Object.StateAuthority</c> it is not shared between the master and its bots,
    /// and it survives a master migration (a human keeps its player ref, a bot keeps its seat).
    /// </summary>
    public readonly struct ParticipantId : INetworkStruct, IEquatable<ParticipantId>, IComparable<ParticipantId>
    {
        public const int BotBase = 1000;

        public readonly int Raw;

        private ParticipantId(int raw) => Raw = raw;

        public static ParticipantId None => default;

        /// <summary>Identity of a human player. <see cref="PlayerRef.None"/> and the MasterClient placeholder give <see cref="None"/>.</summary>
        public static ParticipantId FromPlayer(PlayerRef player) => new(player.RawEncoded > 0 ? player.RawEncoded : 0);

        /// <summary>Identity of the bot in a seat (1..3).</summary>
        public static ParticipantId FromBot(byte seat) => seat == 0 ? default : new ParticipantId(BotBase + seat);

        public bool IsValid => Raw > 0;
        public bool IsBot => Raw >= BotBase;

        /// <summary>The player of a human participant; <see cref="PlayerRef.None"/> for a bot or <see cref="None"/>.</summary>
        public PlayerRef ToPlayer() => Raw > 0 && Raw < BotBase ? PlayerRef.FromEncoded(Raw) : PlayerRef.None;

        /// <summary>Bot seat (1..3), or 0 for a human.</summary>
        public byte BotSeat => IsBot ? (byte)(Raw - BotBase) : (byte)0;

        /// <summary>Humans first by player id, then bots by seat (the raw value already orders that way).</summary>
        public int CompareTo(ParticipantId other) => Raw.CompareTo(other.Raw);

        public bool Equals(ParticipantId other) => Raw == other.Raw;
        public override bool Equals(object obj) => obj is ParticipantId other && Raw == other.Raw;
        public override int GetHashCode() => Raw;
        public static bool operator ==(ParticipantId a, ParticipantId b) => a.Raw == b.Raw;
        public static bool operator !=(ParticipantId a, ParticipantId b) => a.Raw != b.Raw;

        public override string ToString() => Raw == 0 ? "None" : IsBot ? $"Bot{BotSeat}" : $"P{Raw}";
    }
}
