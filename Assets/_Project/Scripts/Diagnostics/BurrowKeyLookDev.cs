using BetterTogether.Environment;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Diagnostics
{
    /// <summary>
    /// Look-dev only (Scenes/V2/Alturas, no network): lets the <see cref="HeightTestWalker"/> try the burrow's key puzzle alone.
    /// C picks up the key mushroom next to it; from the top of the trunk (reached with 2, the tower-of-three jump) C puts it in the
    /// socket and the door opens. P near the door opens it straight away (test shortcut, Bryan 2026-12-05: look-dev only, never in
    /// the game). In a match the key is a Carryable passed up the tower and <see cref="BurrowKeySlot"/> decides.
    /// </summary>
    public sealed class BurrowKeyLookDev : MonoBehaviour
    {
        [Tooltip("The trunk's socket.")]
        [SerializeField] private BurrowKeySlot _slot;
        [Tooltip("Horizontal distance from the walker to the key to pick it up, in metres.")]
        [SerializeField] private float _pickRadius = 0.8f;
        [Tooltip("Height of the carried key over the walker's feet, in metres.")]
        [SerializeField] private float _carryHeight = 0.55f;
        [Tooltip("Horizontal reach from the walker to the socket to put the key in, in metres.")]
        [SerializeField] private float _placeReach = 0.95f;
        [Tooltip("How far under the socket the walker's feet may be and still put the key in (it must stand on the trunk), in metres.")]
        [SerializeField] private float _placeBelow = 0.1f;
        [Tooltip("Distance from the walker to the centre of the closed door within which P opens it (test shortcut), in metres.")]
        [SerializeField] private float _doorKeyReach = 2.5f;

        private HeightTestWalker _walker;
        private BurrowDoor _door;
        private bool _carried;

        /// <summary>Editor builder hook.</summary>
        public void Configure(BurrowKeySlot slot) => _slot = slot;

        private void Start()
        {
            _walker = FindFirstObjectByType<HeightTestWalker>();
            _door = FindFirstObjectByType<BurrowDoor>();
        }

        private void Update()
        {
            if (_slot == null || _walker == null || _slot.IsOpen)
                return;

            var keyboard = Keyboard.current;
            // Test shortcut: P near the door opens it (the key stays where it is).
            if (keyboard != null && keyboard.pKey.wasPressedThisFrame && _door != null
                && (_walker.transform.position - _door.Centre).sqrMagnitude <= _doorKeyReach * _doorKeyReach)
            {
                _slot.OpenLocal();
                return;
            }

            var pressed = keyboard != null && keyboard.cKey.wasPressedThisFrame;
            var feet = _walker.transform.position;
            if (!_carried)
            {
                if (pressed && Flat(feet - transform.position) <= _pickRadius)
                    _carried = true;
                return;
            }

            transform.position = feet + Vector3.up * _carryHeight;
            var pin = _slot.PinPoint;
            if (!pressed || pin == null || Flat(feet - pin.position) > _placeReach || feet.y < pin.position.y - _placeBelow)
                return;

            _carried = false;
            transform.SetPositionAndRotation(pin.position, pin.rotation);
            _slot.OpenLocal();
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
