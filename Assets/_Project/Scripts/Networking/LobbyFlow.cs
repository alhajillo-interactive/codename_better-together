using BetterTogether.Match;
using BetterTogether.Player;
using BetterTogether.Environment;
using BetterTogether.Interaction;
using BetterTogether.Localization;
using Fusion;
using UnityEngine;

namespace BetterTogether.Networking
{
    /// <summary>Playable waiting room. The map and its match systems are loaded only on start.</summary>
    public class LobbyFlow : NetworkBehaviour
    {
        [SerializeField] private GameObject _presentation;
        [SerializeField] private BurrowDoor _door;
        [Networked] public NetworkBool Loading { get; private set; }
        [Networked] private TickTimer DoorTimer { get; set; }
        [Networked] private NetworkBool Started { get; set; }
        [Networked, Capacity(10)] private NetworkDictionary<PlayerRef, NetworkBool> Loaded => default;

        public static LobbyFlow Instance { get; private set; }
        private bool _spawned;
        private bool _prepared;
        private float _nextReady;
        public bool HasStarted => _spawned && Started;
        private MatchManager _waitingRoom;
        public bool UsesDoor => _door != null && _door.StartArea != null;
        public int PlayersAtDoor => CountPlayersAtDoor();

        public bool IsAtDoor(PlayerCharacter character) => character != null && !character.IsBot &&
            character.Runner == Runner && UsesDoor && _door.StartArea.bounds.Contains(character.transform.position);

        private int CountPlayersAtDoor()
        {
            if (!_spawned) return 0;
            var count = 0;
            foreach (var player in Runner.ActivePlayers)
                foreach (var character in PlayerCharacter.All)
                    if (character != null && character.Object != null && character.Object.IsValid &&
                        character.Object.StateAuthority == player && IsAtDoor(character))
                    {
                        count++;
                        break;
                    }
            return count;
        }

        public bool CanUseDoor(BurrowDoor door, PlayerInteractor who) => _spawned && !Loading && door == _door &&
            who != null && who.Runner == Runner && IsAtDoor(who.GetComponent<PlayerCharacter>());

        public IInteractable DoorInteraction(PlayerInteractor who) => CanUseDoor(_door, who) ? _door : null;

        public string DoorPrompt => Loc.T(_waitingRoom != null && PlayersAtDoor == _waitingRoom.PlayerCount ? "sala.puerta_abrir" : "sala.puerta_reunirse",
            PlayersAtDoor, _waitingRoom != null ? _waitingRoom.PlayerCount : 0);

        public void UseDoor(BurrowDoor door, PlayerInteractor who)
        {
            if (CanUseDoor(door, who)) RPC_UseDoor(who.Id);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_UseDoor(NetworkBehaviourId interactorId, RpcInfo info = default)
        {
            if (!Runner.TryFindBehaviour(interactorId, out PlayerInteractor who) || !CanUseDoor(_door, who) ||
                _waitingRoom == null || _waitingRoom.PlayerCount < _waitingRoom.MinPlayers ||
                PlayersAtDoor != _waitingRoom.PlayerCount)
                return;
            var owner = who.Object.StateAuthority;
            if (info.Source != owner && !(info.Source == PlayerRef.None && Runner.LocalPlayer == owner)) return;
            Loading = true;
            DoorTimer = TickTimer.CreateFromSeconds(Runner, _door.OpenDuration);
        }

        public bool CanBeginMatch
        {
            get
            {
                if (!_spawned || !Loading)
                    return false;
                foreach (var player in Runner.ActivePlayers)
                    if (!Loaded.TryGet(player, out var ready) || !ready)
                        return false;
                return true;
            }
        }

        public override void Spawned()
        {
            _spawned = true;
            Instance = this;
            foreach (var match in FindObjectsByType<MatchManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (match.IsWaitingRoom && match.gameObject.scene == gameObject.scene)
                    _waitingRoom = match;
            if (Loading && _door != null) _door.Open(false);
        }

        public override void Render()
        {
            if (Loading && _door != null && !_door.IsOpen) _door.Open(true);
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            _spawned = false;
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!_spawned) return;
            if (!Loading) return;

            var spawner = PlayerSpawner.Instance;
            var match = MatchManager.Instance;
            if (Runner.SceneManager.IsBusy || spawner == null || spawner.IsLobbySpawner || match == null ||
                match.IsWaitingRoom || match.Object == null || !match.Object.IsValid || PlayerCharacter.Local == null)
                return;

            if (!_prepared)
            {
                // Keep the network lobby loaded, but remove its floor, light and cameras from gameplay.
                if (_presentation != null)
                {
                    // Retire the practice key/socket so the map's bots cannot select the hidden lobby props.
                    foreach (var prop in _presentation.GetComponentsInChildren<NetworkObject>(true))
                        if (prop != null && prop.IsValid && prop.HasStateAuthority)
                            Runner.Despawn(prop);
                    _presentation.SetActive(false);
                }
                spawner.RespawnLocal(PlayerRole.Gnome);
                PlayerCharacter.Local.GetComponent<LocalPlayerView>()?.BindCamera();
                _prepared = true;
            }

            if ((!Loaded.TryGet(Runner.LocalPlayer, out var ready) || !ready) && Time.unscaledTime >= _nextReady)
            {
                _nextReady = Time.unscaledTime + 1f;
                RPC_MapLoaded();
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !Loading || Started) return;
            if (DoorTimer.IsRunning)
            {
                if (DoorTimer.Expired(Runner) && Runner.IsSceneAuthority && ConnectionManager.Instance != null &&
                    ConnectionManager.Instance.LoadGameplayAdditive())
                    DoorTimer = default;
                return;
            }
            var match = MatchManager.Instance;
            if (match == null || match.IsWaitingRoom || match.Object == null || !match.Object.IsValid) return;
            if (match.Phase == MatchPhase.Playing || match.Phase == MatchPhase.Ended)
            {
                Started = true;
                return;
            }
            if (match.Phase == MatchPhase.Waiting && CanBeginMatch && match.HasStateAuthority)
            {
                if (_waitingRoom != null) match.SetBotDifficulty(_waitingRoom.BotDifficultyLevel);
                match.StartMatch();
            }
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_MapLoaded(RpcInfo info = default)
        {
            if (!Loading) return;
            // Remove departed peers so repeated joins cannot exhaust the dictionary.
            var departed = new System.Collections.Generic.List<PlayerRef>();
            foreach (var entry in Loaded)
            {
                var active = false;
                foreach (var player in Runner.ActivePlayers)
                    if (entry.Key == player) { active = true; break; }
                if (!active) departed.Add(entry.Key);
            }
            foreach (var player in departed) Loaded.Remove(player);
            Loaded.Set(info.Source, true);
        }

    }
}
