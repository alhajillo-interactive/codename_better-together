using System.Collections.Generic;
using BetterTogether.Interaction;
using BetterTogether.Localization;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Match
{
    /// <summary>
    /// The old man's coat rack in the burrow, the lobby's way to volunteer as the camper: a gnome presses E and puts on the old
    /// man's huge glasses (<see cref="PlayerCharacter.SetWantsCamper"/>, the owner's own replicated flag; no RPC), presses E
    /// again to take them off. When the countdown starts the master draws the camper among the volunteers
    /// (<see cref="MatchManager"/>.ChooseCamper), or as before when nobody volunteered.
    /// <para>
    /// Local presentation object, not networked: every peer places its own copy next to the burrow spawns
    /// (<see cref="Place"/>, from PlayerSpawner.Spawned) and draws the glasses on every volunteer from the replicated flag, so a
    /// late joiner sees them at once. The master migrating changes nothing (the flags live on each player); a player leaving
    /// takes his flag with him. Usable only while waiting, by a human gnome.
    /// </para>
    /// </summary>
    public sealed class CamperCoatRack : MonoBehaviour, IInteractable
    {
        private const string RackResource = "PercheroCampista";
        private const string HeadBone = "mixamorig:Head";
        private const float GroundProbeHeight = 1.5f;

        [Tooltip("The glasses put on a volunteer's head (a prefab in Resources, built by GnoMore/V2/Construir perchero del campista).")]
        [SerializeField] private GameObject _glassesPrefab;
        [Tooltip("Metres in front of the first gnome spawn point where the rack stands.")]
        [SerializeField, Min(0f)] private float _distanceFromSpawn = 0.6f;
        [Tooltip("Metres to the side of the first gnome spawn point (negative = to its left), clear of the central trunk.")]
        [SerializeField] private float _sideFromSpawn = -1.4f;
        [Tooltip("Position of the glasses from the gnome's head bone, in the gnome's facing frame (m): up and forward of the face.")]
        [SerializeField] private Vector3 _glassesOffset = new(0f, 0.05f, 0.09f);
        [Tooltip("Size of the glasses on a gnome (1 = the old man's own size).")]
        [SerializeField, Min(0.05f)] private float _glassesScale = 0.45f;

        private static CamperCoatRack _instance;

        private readonly Dictionary<PlayerCharacter, GameObject> _worn = new();
        private readonly List<PlayerCharacter> _gone = new();

        /// <summary>Places this peer's rack in front of the first gnome spawn (once per scene). Local, not networked.</summary>
        public static void Place(Vector3 spawnPosition, Quaternion spawnRotation)
        {
            if (_instance != null)
                return;
            var prefab = Resources.Load<GameObject>(RackResource);
            if (prefab == null)
                return;

            var component = prefab.GetComponent<CamperCoatRack>();
            var distance = component != null ? component._distanceFromSpawn : 0.6f;
            var side = component != null ? component._sideFromSpawn : -1.4f;
            var forward = Vector3.ProjectOnPlane(spawnRotation * Vector3.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            // Beside the gnomes as they appear, turned towards the spawn so they see the hanging glasses.
            var position = spawnPosition + forward * distance + right * side;
            // Standing on the burrow floor, not at the spawn point's height (probed before the rack exists, so it can't hit itself).
            if (Physics.Raycast(position + Vector3.up * GroundProbeHeight, Vector3.down, out var hit, GroundProbeHeight * 2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                position.y = hit.point.y;
            var rack = Instantiate(prefab);
            rack.name = RackResource;
            var toSpawn = Vector3.ProjectOnPlane(spawnPosition - position, Vector3.up);
            rack.transform.SetPositionAndRotation(position, Quaternion.LookRotation(toSpawn.sqrMagnitude > 0.01f ? toSpawn.normalized : -forward, Vector3.up));
        }

        private GameObject _body;
        private Collider _collider;

        private void Awake()
        {
            _instance = this;
            _collider = GetComponent<Collider>();
            // The visible parts live under one child so the rack can hide without disabling this component.
            _body = new GameObject("Cuerpo");
            _body.transform.SetParent(transform, false);
            while (transform.childCount > 1)
                transform.GetChild(0).SetParent(_body.transform, false);
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
            foreach (var pair in _worn)
                if (pair.Value != null)
                    Destroy(pair.Value);
        }

        // ---- IInteractable (mirror predicate: what the prompt promises is what Interact does; the change is the player's own) ----

        public string GetPrompt(PlayerInteractor interactor)
        {
            var character = interactor != null ? interactor.GetComponent<PlayerCharacter>() : null;
            return Loc.T(character != null && character.WantsCamper ? "perchero.quitar" : "perchero.ponerse");
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            var match = MatchManager.Instance;
            if (match == null || match.HasBotCamper || match.Phase != MatchPhase.Waiting || interactor == null
                || interactor.Role != PlayerRole.Gnome)
                return false;
            var character = interactor.GetComponent<PlayerCharacter>();
            return character != null && !character.IsBot && character.HasStateAuthority;
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (!CanInteract(interactor))
                return;
            var character = interactor.GetComponent<PlayerCharacter>();
            character.SetWantsCamper(!character.WantsCamper);
        }

        // ---- Presentation: the glasses on every volunteer's head, from the replicated flag ----

        private void LateUpdate()
        {
            // A scene whose camper is always a bot (the tutorial) has nobody to volunteer: no rack there.
            var match = MatchManager.Instance;
            var shown = match == null || !match.HasBotCamper;
            if (_body.activeSelf != shown)
                _body.SetActive(shown);
            if (_collider != null && _collider.enabled != shown)
                _collider.enabled = shown;

            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var character = all[i];
                if (character == null)
                    continue;
                var wants = character.WantsCamper;
                if (!_worn.TryGetValue(character, out var glasses))
                {
                    if (!wants)
                        continue;
                    glasses = CreateGlasses(character); // once per character, the first time he volunteers
                    _worn[character] = glasses;
                }

                if (glasses != null && glasses.activeSelf != wants)
                    glasses.SetActive(wants);
            }

            // Characters despawned (left, respawned as the camper): their glasses went with them; forget the entries.
            _gone.Clear();
            foreach (var pair in _worn)
                if (pair.Key == null || pair.Value == null)
                    _gone.Add(pair.Key);
            for (var i = 0; i < _gone.Count; i++)
                _worn.Remove(_gone[i]);
        }

        private GameObject CreateGlasses(PlayerCharacter character)
        {
            if (_glassesPrefab == null)
                return null;
            Transform head = null;
            foreach (var t in character.GetComponentsInChildren<Transform>(true))
                if (t.name == HeadBone)
                {
                    head = t;
                    break;
                }

            // Placed in world space facing where the gnome faces (the rig's bone axes are not the body's), then parented to the
            // head so it follows every animation.
            var parent = head != null ? head : character.transform;
            var facing = character.transform.rotation;
            var glasses = Instantiate(_glassesPrefab, parent.position + facing * _glassesOffset, facing);
            glasses.transform.localScale = Vector3.one * _glassesScale;
            glasses.transform.SetParent(parent, true);
            foreach (var renderer in glasses.GetComponentsInChildren<Renderer>(true))
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return glasses;
        }
    }
}
