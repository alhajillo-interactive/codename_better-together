using BetterTogether.Diagnostics;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Networking
{
    /// <summary>
    /// Scene object that spawns the players. In Shared mode each client spawns its own character: a gnome (the lobby
    /// avatar) when it joins, then the role chosen by the match (see MatchManager) when the countdown starts.
    /// </summary>
    public class PlayerSpawner : NetworkBehaviour, IPlayerJoined
    {
        [SerializeField] private NetworkObject _gnomePrefab;
        [SerializeField] private NetworkObject _camperPrefab;
        [Tooltip("Children of this object. The player with PlayerId n starts at index n (wrapping around).")]
        [SerializeField] private Transform[] _spawnPoints;
        [Tooltip("Where the camper starts a match (next to the fireplace). Empty: falls back to the generic spawn points.")]
        [SerializeField] private Transform _camperSpawn;
        [Tooltip("Where gnomes start a match, ideally 12 m or more from the camper. The gnome at position i (gnomes sorted by PlayerId) uses index i. Empty array or entry: falls back to the generic spawn points.")]
        [SerializeField] private Transform[] _gnomeSpawns;
        [Tooltip("When there are more players than spawn points, each extra round is moved this far to the side of the point (m).")]
        [SerializeField, Min(0f)] private float _overflowSpacing = 0.9f;
        [Tooltip("The lobby is the burrow: while waiting, everybody appears at the gnome spawn points (when set) instead of the lobby points.")]
        [SerializeField] private bool _lobbyAtGnomeSpawns = true;

        private bool _localRequested;
        [SerializeField] private bool _isLobbySpawner;
        public bool IsLobbySpawner => _isLobbySpawner;

        public static PlayerSpawner Instance { get; private set; }

        public override void Spawned()
        {
            if (_isLobbySpawner && Instance != null && !Instance.IsLobbySpawner)
                return;
            Instance = this;
            SpawnLocalIfMissing();
            // The coat rack where gnomes volunteer as the camper: local presentation, placed by every peer next to the burrow spawns.
            if (_lobbyAtGnomeSpawns && TryGetGnomePoseByRank(0, out var first))
                BetterTogether.Match.CamperCoatRack.Place(first.position, first.rotation);
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _localRequested = false;
            if (Instance == this)
                Instance = null;
        }

        public void PlayerJoined(PlayerRef player)
        {
            if (player == Runner.LocalPlayer)
                SpawnLocalIfMissing();
        }

        /// <summary>Where this player starts a match; this object's own pose if no spawn points are set.</summary>
        public (Vector3 position, Quaternion rotation) GetSpawnPose(PlayerRef player) => GetSpawnPose(ParticipantId.FromPlayer(player));

        /// <summary>Lobby pose of a participant: humans by player id, bots after the highest player id (never equal to a human index).</summary>
        public (Vector3 position, Quaternion rotation) GetSpawnPose(ParticipantId participant)
        {
            // Lobby in the burrow: everybody is a gnome while waiting, so the gnome points (ranked with no camper yet).
            if (_lobbyAtGnomeSpawns && HasGnomeSpawns && GnomePointAt(GnomeRank(participant, PlayerRef.None), out var burrowPose) != null)
                return burrowPose;

            if (_spawnPoints is not { Length: > 0 })
                return (transform.position, transform.rotation);

            var index = participant.IsBot ? HighestActivePlayerId() + participant.BotSeat : Mathf.Abs(participant.ToPlayer().PlayerId);
            var point = _spawnPoints[index % _spawnPoints.Length];
            if (point == null)
                return (transform.position, transform.rotation);

            // Players past the last point reuse the points, shifted sideways so they don't spawn inside each other.
            var round = index / _spawnPoints.Length;
            var side = round % 2 == 0 ? 1f : -1f;
            var offset = point.right * (side * ((round + 1) / 2) * _overflowSpacing);
            return (point.position + offset, point.rotation);
        }

        /// <summary>
        /// Match start pose: camper at <c>_camperSpawn</c>, gnomes at <c>_gnomeSpawns[i]</c> with i = rank among the
        /// gnomes by ParticipantId (humans by PlayerId, then bots by seat; deterministic on every peer, no networked state). Falls back to <see cref="GetSpawnPose"/>.
        /// </summary>
        public (Vector3 position, Quaternion rotation) GetMatchSpawnPose(ParticipantId player, PlayerRole role)
        {
            var camper = MatchManager.Instance != null ? MatchManager.Instance.Camper : PlayerRef.None;
            var index = -1;
            Transform point = null;
            var pose = (position: Vector3.zero, rotation: Quaternion.identity);

            if (role == PlayerRole.Camper)
            {
                point = _camperSpawn;
                if (point != null)
                    pose = (point.position, point.rotation);
            }
            else if (_gnomeSpawns is { Length: > 0 })
            {
                index = GnomeRank(player, camper);
                point = GnomePointAt(index, out pose);
            }

            if (point == null)
                pose = GetSpawnPose(player);

            if (Telemetry.Enabled)
            {
                var distance = _camperSpawn != null ? Vector3.Distance(pose.position, _camperSpawn.position) : -1f;
                Telemetry.Begin("spawn").Str("role", role.ToString()).Int("index", index).Float("distance", distance).Send();
            }

            return pose;
        }

        /// <summary>True when the gnome spawn points are set; <see cref="TryGetGnomePoseByRank"/> needs it.</summary>
        public bool HasGnomeSpawns => _gnomeSpawns is { Length: > 0 };

        /// <summary>Match start pose of the gnome at <paramref name="rank"/> (same math as <see cref="GetMatchSpawnPose"/>). Needs <see cref="HasGnomeSpawns"/>.</summary>
        public bool TryGetGnomePoseByRank(int rank, out (Vector3 position, Quaternion rotation) pose) =>
            GnomePointAt(rank, out pose) != null; // An empty array entry has no pose: never the world origin.

        private Transform GnomePointAt(int index, out (Vector3 position, Quaternion rotation) pose)
        {
            pose = (Vector3.zero, Quaternion.identity);

            // With a seed only every other point is used, so the points run out twice as fast.
            var seeded = MatchManager.Instance != null && MatchManager.Instance.Seed != 0;
            var round = index / Mathf.Max(1, seeded ? _gnomeSpawns.Length / 2 : _gnomeSpawns.Length);
            var point = _gnomeSpawns[GnomeSpawnIndex(index)];
            if (point != null)
            {
                // Extra gnomes reuse the points, shifted sideways like GetSpawnPose does.
                var side = round % 2 == 0 ? 1f : -1f;
                pose = (point.position + point.right * (side * ((round + 1) / 2) * _overflowSpacing), point.rotation);
            }

            return point;
        }

        private int HighestActivePlayerId()
        {
            var highest = 0;
            foreach (var player in Runner.ActivePlayers)
                highest = Mathf.Max(highest, Mathf.Abs(player.PlayerId));

            return highest;
        }

        // Rank of a gnome among the match's gnomes. A human: how many connected humans (minus the camper) have a lower PlayerId.
        // A bot: all the human gnomes plus (seat - 1). Built only from the active players and the seat, never from which bot
        // characters exist, so every peer gets the same number even while a bot is being swapped for a human.
        private int GnomeRank(ParticipantId id, PlayerRef camper)
        {
            var humansBefore = 0;
            var humanGnomes = 0;
            foreach (var other in Runner.ActivePlayers)
            {
                if (other == camper)
                    continue;

                humanGnomes++;
                if (!id.IsBot && ParticipantId.FromPlayer(other).CompareTo(id) < 0)
                    humansBefore++;
            }

            return id.IsBot ? humanGnomes + Mathf.Max(0, id.BotSeat - 1) : humansBefore;
        }

        // With a match seed the set of points turns, and gnomes take every other one so they stay apart. Same on every peer.
        private int GnomeSpawnIndex(int rank)
        {
            var count = _gnomeSpawns.Length;
            var seed = MatchManager.Instance != null ? MatchManager.Instance.Seed : 0;
            if (seed == 0)
                return rank % count;

            return (rank * 2 + (seed & int.MaxValue) % count) % count;
        }

        /// <summary>
        /// Puts the local player at its spawn point as <paramref name="role"/>. Respawns only when the role differs;
        /// otherwise just teleports the current character.
        /// </summary>
        public void RespawnLocal(PlayerRole role)
        {
            var (position, rotation) = GetMatchSpawnPose(ParticipantId.FromPlayer(Runner.LocalPlayer), role);
            var current = FindLocalCharacter();
            if (current != null && current.Role == role)
            {
                if (current.TryGetComponent<PlayerMovement>(out var movement))
                    movement.Teleport(position, rotation);
                return;
            }

            Replace(current, role, position, rotation);
        }

        /// <summary>
        /// Replaces the local player's character with the prefab for <paramref name="role"/>, keeping its position.
        /// Must run on the character's owner.
        /// </summary>
        public void ChangeRole(PlayerCharacter current, PlayerRole role)
        {
            var currentTransform = current.transform;
            Replace(current, role, currentTransform.position, currentTransform.rotation);
        }

        // PlayerCharacter.Local is static, so with several peers in one process (multi-peer tests) it belongs to whichever
        // spawned last. Ask this runner's own characters instead.
        private PlayerCharacter FindLocalCharacter()
        {
            foreach (var character in PlayerCharacter.All)
                if (character != null && character.Runner == Runner && character.IsLocalHuman)
                    return character;

            return null;
        }

        private void SpawnLocalIfMissing()
        {
            if (_isLobbySpawner && Instance != this)
                return;
            if (_localRequested || FindLocalCharacter() != null)
                return;

            _localRequested = true;
            var (position, rotation) = GetSpawnPose(Runner.LocalPlayer);
            Replace(null, PlayerRole.Gnome, position, rotation);
        }

        private void Replace(PlayerCharacter current, PlayerRole role, Vector3 position, Quaternion rotation)
        {
            var prefab = role == PlayerRole.Camper ? _camperPrefab : _gnomePrefab;
            if (prefab == null)
            {
                Debug.LogWarning($"[PlayerSpawner] No prefab assigned for role {role}.", this);
                return;
            }

            if (current != null)
            {
                if (current.TryGetComponent<PlayerInteractor>(out var interactor) && interactor.Carried != null)
                    interactor.Carried.RequestRelease(interactor, DropReason.Respawn);

                Runner.Despawn(current.Object);
            }

            Runner.Spawn(prefab, position, rotation, Runner.LocalPlayer);
        }
    }
}
