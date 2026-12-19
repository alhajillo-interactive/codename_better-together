using BetterTogether.Localization;
using BetterTogether.Match;
using BetterTogether.Networking;
using BetterTogether.Player;
using BetterTogether.Repair;
using TMPro;
using UnityEngine;

namespace BetterTogether.UI
{
    /// <summary>
    /// Makes the house lobby say what to do (playtest, 2026-12-18: players did not know they had to stand at the door to start).
    /// While the door is shut, the room panel's bottom line ("waiting for the game to start") becomes an instruction with how many
    /// gnomes already stand in the door's circle, and the mission beacon (beam, ring and light) stands on that circle until the
    /// local gnome is in it.
    /// Presentation only, read from replicated state (<see cref="LobbyFlow.LobbyGuideText"/>, the players' positions), so a late
    /// joiner, a new master or a player leaving needs nothing: the line and the beacon follow the next frame.
    /// Added at run time by the room panel (<see cref="StartMatchUI"/>); one beacon is shared by every panel, and it is built only once
    /// the door lobby is on. Nothing allocates per frame: the line is rebuilt by <see cref="LobbyFlow"/> only when it changes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LobbyDoorGuide : MonoBehaviour
    {
        private const string WaitingKey = "sala.esperando_empiece";

        [Tooltip("Colour of the beacon on the door's start circle (the same orange as the mission beacon).")]
        [SerializeField] private Color _beaconColor = new Color32(0xFF, 0x7A, 0x1A, 0xFF);

        // One beacon for every panel (the lobby and the level can each have one loaded at the same time); ticked once per frame.
        private static MissionBeacon _beacon;
        private static int _beaconFrame = -1;
        private static int _users;

        private LocalizedText _waitingLabel;
        private TMP_Text _waitingText;
        private bool _guiding;
        private string _shown;
        private LobbyFlow _groundFor;
        private Vector3 _ground;

        private void Awake()
        {
            foreach (var label in GetComponentsInChildren<LocalizedText>(true))
            {
                if (label.Key != WaitingKey) continue;
                _waitingLabel = label;
                _waitingText = label.GetComponent<TMP_Text>();
                break;
            }
        }

        private void OnEnable() => _users++;

        private void OnDisable()
        {
            _users--;
            StopGuiding();
            if (_users <= 0 && _beacon != null) _beacon.Clear();
        }

        private void OnDestroy()
        {
            if (_users <= 0 && _beacon != null)
            {
                Destroy(_beacon.gameObject);
                _beacon = null;
            }
        }

        private void LateUpdate()
        {
            var flow = LobbyFlow.Instance;
            var match = MatchManager.Instance;
            var local = PlayerCharacter.Local;
            var guiding = flow != null && flow.GuidesToDoor && local != null && (match == null || match.Phase == MatchPhase.Waiting);

            if (guiding) ShowLine(flow.LobbyGuideText);
            else StopGuiding();

            if (_beaconFrame == Time.frameCount) return;
            _beaconFrame = Time.frameCount;
            if (guiding && _beacon == null) _beacon = MissionBeacon.Create(_beaconColor);
            if (_beacon == null) return;
            var on = guiding && !flow.LocalAtDoor;
            _beacon.Tick(on, on ? GroundUnder(flow) : Vector3.zero, null, local != null ? local.transform.position : Vector3.zero,
                Time.deltaTime);
        }

        // The panel's own label is a fixed localized text: switched off while guiding so a language change does not overwrite the line.
        private void ShowLine(string line)
        {
            if (_waitingText == null) return;
            if (!_guiding)
            {
                _guiding = true;
                _shown = null;
                if (_waitingLabel != null) _waitingLabel.enabled = false;
            }
            if (ReferenceEquals(line, _shown)) return;
            _shown = line;
            _waitingText.text = line;
        }

        private void StopGuiding()
        {
            if (!_guiding) return;
            _guiding = false;
            _shown = null;
            // Back to "waiting for the game to start" (re-enabling the label applies its text again).
            if (_waitingLabel != null) _waitingLabel.enabled = true;
        }

        // The circle's centre dropped onto the floor once per lobby (the door does not move while it is shut).
        private Vector3 GroundUnder(LobbyFlow flow)
        {
            if (ReferenceEquals(flow, _groundFor)) return _ground;
            _groundFor = flow;
            var centre = flow.DoorAreaCentre;
            _ground = Physics.Raycast(centre + Vector3.up * 2f, Vector3.down, out var hit, 10f, LayerMask.GetMask("Environment"),
                QueryTriggerInteraction.Ignore)
                ? hit.point
                : centre;
            return _ground;
        }
    }
}
