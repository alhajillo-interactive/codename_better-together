using BetterTogether.Localization;
using System.Collections.Generic;
using BetterTogether.Match;
using BetterTogether.Networking;
using Fusion;
using UnityEngine;

namespace BetterTogether.Player
{
    /// <summary>
    /// Identity of a spawned player: its role (set on the prefab) and a handle to the local player's character.
    /// </summary>
    public class PlayerCharacter : NetworkBehaviour
    {
        [SerializeField] private PlayerRole _role;

        private static readonly List<PlayerCharacter> _all = new();

        private bool _isSpawned;

        public static PlayerCharacter Local { get; private set; }

        /// <summary>Every spawned player character, local and remote.</summary>
        public static IReadOnlyList<PlayerCharacter> All => _all;

        public PlayerRole Role => _role;

        // 0 = human; 1..3 = bot seat. Written once by the spawner (through MarkAsBot, inside onBeforeSpawned).
        [Networked] private byte NetBotSeat { get; set; }

        // What this bot offers to a human (B2.3): 0 nothing, 1 hands to boost from, 2 base of a tower, 3 carousel ride (B3.2). Always 0 for a human.
        // Written only by the bot's authority in FixedUpdateNetwork, from the wish set by SetBotOffer.
        [Networked] private byte NetBotOffer { get; set; }

        private byte _wantBotOffer;

        /// <summary>Offer of this bot (0 none, 1 hands to boost from, 2 tower base). 0 for a human or before Spawned. Late joiners read the replicated value.</summary>
        public byte BotOffer => _isSpawned && IsBot ? NetBotOffer : (byte)0;

        /// <summary>Bot authority only (brain): sets the offer; it is replicated on the next network tick. Ignored elsewhere.</summary>
        public void SetBotOffer(byte offer)
        {
            if (_isSpawned && IsBotSimulated)
                _wantBotOffer = offer > 3 ? (byte)0 : offer;
        }

        // Speech of a bot (B2.5). The bark is an event with no state of its own: NetBarkId is the last line and NetBarkSeq counts them, so
        // every peer shows a bubble when the counter changes and a late joiner (who sees a counter that is already > 0) takes it as the baseline
        // and shows no old bubble. NetJobIcon is the verb shown when somebody looks at the bot (0 none, 1 base, 2 bait, 3 rescue, 4 going).
        // All three are written only by the bot's authority in FixedUpdateNetwork, from the wishes set by SetBotBark and SetBotJobIcon.
        [Networked] private byte NetBarkId { get; set; }
        [Networked] private byte NetBarkSeq { get; set; }
        [Networked] private byte NetJobIcon { get; set; }
        // Who the last line answers: the human's participant (low byte of ParticipantId.Raw), 0 = nobody in particular. Written with the line.
        [Networked] private byte NetBarkTo { get; set; }

        private byte _wantBark;
        private byte _wantBarkTo;
        private byte _wantJobIcon;

        /// <summary>Last line this bot said (a <c>BotBark</c> value), 0 for a human or before Spawned.</summary>
        public byte BarkId => _isSpawned && IsBot ? NetBarkId : (byte)0;

        /// <summary>Counts the lines this bot has said (wraps at 255). Compare with the last value seen; the first value seen is a baseline, not an event.</summary>
        public byte BarkSeq => _isSpawned && IsBot ? NetBarkSeq : (byte)0;

        /// <summary>What the bot is doing, as a verb icon for whoever looks at it: 0 nothing, 1 base, 2 bait, 3 rescue, 4 going. 0 for a human.</summary>
        public byte JobIcon => _isSpawned && IsBot ? NetJobIcon : (byte)0;

        /// <summary>Participant (low byte of <see cref="ParticipantId.Raw"/>) the last line was said to, 0 if to nobody. 0 for a human.</summary>
        public byte BarkTo => _isSpawned && IsBot ? NetBarkTo : (byte)0;

        /// <summary>Bot authority only (brain): says a line, to a human participant (<paramref name="toRaw"/>, 0 for nobody). It is replicated on the next network tick; two lines in one tick keep the last. Ignored elsewhere.</summary>
        public void SetBotBark(byte id, int toRaw = 0)
        {
            if (_isSpawned && IsBotSimulated && id != 0)
            {
                _wantBark = id;
                _wantBarkTo = toRaw > 0 && toRaw < 256 ? (byte)toRaw : (byte)0;
            }
        }

        /// <summary>Bot authority only (brain): sets the verb icon (0..4). Ignored elsewhere.</summary>
        public void SetBotJobIcon(byte icon)
        {
            if (_isSpawned && IsBotSimulated)
                _wantJobIcon = icon > 4 ? (byte)0 : icon;
        }

        // Set before Spawned on the peer that spawns the bot (see MarkAsBot).
        private bool _spawnAsBot;
        private byte _spawnSeat;

        /// <summary>
        /// Only call from the onBeforeSpawned callback of Runner.Spawn. Marks this character as a bot in the given seat (1..3).
        /// </summary>
        public void MarkAsBot(byte seat)
        {
            _spawnAsBot = seat != 0;
            _spawnSeat = seat;
            NetBotSeat = seat;
        }

        /// <summary>
        /// Only call from the onBeforeSpawned callback of Runner.Spawn: writes the replicated display name of a bot.
        /// </summary>
        public void SetBotName(string value) => NetName = LocalPlayerProfile.Sanitize(value);

        /// <summary>
        /// True when this character is driven by a bot, not by a person. Safe to read from the Spawned() of sibling
        /// components: on the peer that spawns it the local flag is already set; on every other peer HasStateAuthority is
        /// false, so IsLocalHuman is false without reading state; after a master migration the state is already replicated.
        /// </summary>
        public bool IsBot => _isSpawned ? _spawnAsBot || NetBotSeat != 0 : _spawnAsBot;

        /// <summary>Bot seat (1..3), or 0 for a human. Same guard as <see cref="IsBot"/>.</summary>
        public byte BotSeat => _isSpawned && NetBotSeat != 0 ? NetBotSeat : _spawnSeat;

        /// <summary>True when this peer owns this character and a person (not a bot) plays it: input, camera, HUD and voice belong to it.</summary>
        public bool IsLocalHuman => Object != null && Object.IsValid && HasStateAuthority && !IsBot;

        /// <summary>True when this peer owns this character and a bot (not a person) plays it: only then may a brain call the bot verbs (BotPress, BotHold).</summary>
        public bool IsBotSimulated => Object != null && Object.IsValid && HasStateAuthority && IsBot;

        /// <summary>True when the sibling/parent PlayerCharacter of <paramref name="c"/> is the local human. Use from Spawned and rare paths (it does a GetComponent).</summary>
        public static bool IsLocalHumanObject(Component c)
        {
            if (c == null)
                return false;

            var character = c.GetComponentInParent<PlayerCharacter>();
            return character != null && character.IsLocalHuman;
        }

        /// <summary>
        /// Stable identity of this participant: the bot seat for a bot, the owner's player for a human. Derived (nothing new is
        /// replicated): a human never changes owner and a bot carries its replicated seat. Valid once <see cref="Spawned"/> ran.
        /// </summary>
        public ParticipantId Participant
        {
            get
            {
                if (IsBot)
                    return ParticipantId.FromBot(BotSeat);

                return Object != null && Object.IsValid ? ParticipantId.FromPlayer(Object.StateAuthority) : ParticipantId.None;
            }
        }

        /// <summary>Participant of the character that owns <paramref name="c"/> (itself, a sibling or a parent), or None. Rare paths only (it does a GetComponent).</summary>
        public static ParticipantId ParticipantOf(Component c)
        {
            if (c == null)
                return ParticipantId.None;

            var character = c as PlayerCharacter ?? c.GetComponentInParent<PlayerCharacter>();
            return character != null ? character.Participant : ParticipantId.None;
        }

        /// <summary>The character of <paramref name="id"/> in <paramref name="runner"/>, or null. No allocations.</summary>
        public static PlayerCharacter Find(NetworkRunner runner, ParticipantId id)
        {
            if (!id.IsValid)
                return null;

            for (var i = 0; i < _all.Count; i++)
            {
                var character = _all[i];
                if (character != null && character.Runner == runner && character.Participant == id)
                    return character;
            }

            return null;
        }

        [Networked] private NetworkString<_16> NetName { get; set; }

        // Lobby "ready" flag. Written only by the owner (in FixedUpdateNetwork, from the local request below); changes on
        // player input only, so it costs nothing per tick. Cleared by the owner as soon as the match leaves the lobby.
        [Networked] private NetworkBool Ready { get; set; }

        private bool _wantReady;

        // Lobby "I want to be the camper" flag (the coat rack's glasses in the burrow). Same pattern as Ready: written only by
        // the owner in FixedUpdateNetwork from the local request, changes on input only, cleared when the lobby ends. The master
        // reads it once when it picks the camper (MatchManager.ChooseCamper). Bots never volunteer.
        [Networked] private NetworkBool Volunteer { get; set; }

        private bool _wantVolunteer;

        /// <summary>True while this player wears the old man's glasses in the lobby (wants to be the camper).</summary>
        public bool WantsCamper => _isSpawned && Volunteer;

        /// <summary>Owner only: offers or withdraws this player as the camper of the next match (applied on the next tick).</summary>
        public void SetWantsCamper(bool value)
        {
            if (_isSpawned && HasStateAuthority && !IsBot)
                _wantVolunteer = value;
        }

        /// <summary>True when this player marked itself ready in the lobby. Safe to read at any time.</summary>
        public bool IsReady => _isSpawned && Ready;

        /// <summary>Owner only: marks or unmarks this player as ready in the lobby (applied on the next network tick).</summary>
        public void SetReady(bool value)
        {
            if (_isSpawned && HasStateAuthority)
                _wantReady = value;
        }

        /// <summary>Name chosen by this player, or "Jugador N" when none is known. Safe to read at any time.</summary>
        public string DisplayName
        {
            get
            {
                if (!_isSpawned)
                    return "Jugador";

                var playerName = LocalPlayerProfile.Sanitize(NetName.ToString());
                if (!string.IsNullOrEmpty(playerName))
                    return playerName;

                return IsBot ? Loc.T("comun.gnomo_n", BotSeat) : Loc.T("comun.jugador_n", Object.StateAuthority.PlayerId);
            }
        }

        public override void Spawned()
        {
            _isSpawned = true;
            _wantBotOffer = 0;
            _wantBark = 0;
            _wantBarkTo = 0;
            _wantJobIcon = 0;
            _all.Add(this);

            if (IsLocalHuman)
            {
                NetName = LocalPlayerProfile.DisplayNameOrDefault(Object.StateAuthority.PlayerId);
                Local = this;
            }

            RefreshObjectName();
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority)
                return;

            // A new authority (master migration) starts with no wish, so a half-made offer goes back to 0 on its first tick.
            var offer = IsBot ? _wantBotOffer : (byte)0;
            if (NetBotOffer != offer)
                NetBotOffer = offer;

            // Speech (B2.5): only a bot's authority writes it. The counter only moves when a line is said, so it costs nothing per tick.
            if (IsBot)
            {
                if (_wantBark != 0)
                {
                    NetBarkId = _wantBark;
                    NetBarkTo = _wantBarkTo;
                    NetBarkSeq = (byte)(NetBarkSeq + 1);
                    _wantBark = 0;
                }

                if (NetJobIcon != _wantJobIcon)
                    NetJobIcon = _wantJobIcon;
            }

            // Ready only means something in the lobby; the next lobby (rematch) starts with everybody not ready.
            var match = MatchManager.Instance;
            if (match != null && match.Phase != MatchPhase.Waiting)
                _wantReady = false;

            if (Ready != _wantReady)
                Ready = _wantReady;

            if (match != null && match.Phase != MatchPhase.Waiting)
                _wantVolunteer = false;
            if (Volunteer != _wantVolunteer)
                Volunteer = _wantVolunteer;
        }

        /// <summary>Owner only: renames this player and saves the name for next sessions.</summary>
        public void SetDisplayName(string value)
        {
            LocalPlayerProfile.Name = value;

            if (!_isSpawned || !HasStateAuthority)
                return;

            NetName = LocalPlayerProfile.DisplayNameOrDefault(Object.StateAuthority.PlayerId);
            RefreshObjectName();
        }

        private void RefreshObjectName()
        {
            name = $"{_role} {Object.StateAuthority.PlayerId} {DisplayName}{(IsLocalHuman ? " (local)" : "")}{(IsBot ? $" (bot {BotSeat})" : "")}";
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _isSpawned = false;
            _all.Remove(this);

            if (Local == this)
                Local = null;
        }

        /// <summary>
        /// Asks this player's owner to respawn as <paramref name="role"/>. Anyone may call it (debug role panel);
        /// the owner does the respawn because in Shared mode only it controls its own character.
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_RequestRole(PlayerRole role)
        {
            // A bot is replaced by BotRoster, never by the debug panel: a plain respawn would turn it into a second "local human".
            if (role == _role || IsBot)
                return;

            var spawner = PlayerSpawner.Instance;
            if (spawner != null)
                spawner.ChangeRole(this, role);
        }
    }
}
