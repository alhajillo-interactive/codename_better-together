using UnityEngine;

namespace BetterTogether.Repair
{
    /// <summary>What a repair item is for.</summary>
    public enum RepairItemKind : byte
    {
        /// <summary>The camper's oil can, for the repair on the bench.</summary>
        Oil,
        /// <summary>The camper's tool box, for the repair on the bench.</summary>
        Tools,
        /// <summary>The car's engine: heavy, carried in both arms from the car to the bench and back.</summary>
        Engine,
        /// <summary>Gnome ingredient of the honey trap: the camper's jar of honey (hidden in his caravan, then on his side table).</summary>
        Honey,
        /// <summary>Gnome ingredient of the exhaust trap: a giant pine cone (heavy).</summary>
        Cone,
        /// <summary>The camper's trousers: they fly off when a bullet gnome knocks him down (a molestia, no Disaster).</summary>
        Pants,
    }

    /// <summary>The gnomes' traps (Docs/campista-bot-secuencia.md). Each one is a bit of CarRepair's armed mask.</summary>
    public enum TrapKind : byte
    {
        /// <summary>Honey on the engine: it blows when the engine is repaired (oil in the camper's face).</summary>
        Honey,
        /// <summary>A pine cone in the exhaust: it blows when the car starts.</summary>
        Cone,
    }

    /// <summary>
    /// Marks a scene <c>Carryable</c> as one of the repair items: the camper's (engine, oil can, tool box, trousers) or a gnome's
    /// trap ingredient (honey, pine cone). The item itself is the usual
    /// networked Carryable (master client object); <see cref="CarRepair"/> reads this marker to know what the camper carries.
    /// </summary>
    public sealed class RepairItem : MonoBehaviour
    {
        [Tooltip("What this item is for in the repair.")]
        [SerializeField] private RepairItemKind _kind;

        [Tooltip("Speed of whoever carries it (1 = normal). The giant pine cone is heavy.")]
        [SerializeField, Range(0.2f, 1f)] private float _carrySpeed = 1f;
        [Tooltip("Whoever carries it cannot jump (the giant pine cone).")]
        [SerializeField] private bool _blocksJump;

        public RepairItemKind Kind => _kind;
        public float CarrySpeed => _carrySpeed;
        public bool BlocksJump => _blocksJump;

        /// <summary>Editor builder hook.</summary>
        public void Configure(RepairItemKind kind, float carrySpeed = 1f, bool blocksJump = false)
        {
            _kind = kind;
            _carrySpeed = carrySpeed;
            _blocksJump = blocksJump;
        }
    }
}
