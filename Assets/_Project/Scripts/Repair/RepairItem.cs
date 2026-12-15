using UnityEngine;

namespace BetterTogether.Repair
{
    /// <summary>What a repair item is for.</summary>
    public enum RepairItemKind : byte
    {
        Oil,
        Pump,
        /// <summary>Gnome ingredient of trap T1: a jar of honey from the hive up a tree (needs a tower).</summary>
        Honey,
        /// <summary>Gnome ingredient of trap T2: a giant pine cone (heavy) for the exhaust.</summary>
        Cone,
        /// <summary>Gnome ingredient of trap T3: a thistle for under a tyre (it pricks: the carrier yelps).</summary>
        Thistle,
        /// <summary>The camper's spare tyre, to replace one burst by a thistle.</summary>
        SpareTyre,
        /// <summary>The camper's trousers: they fly off when a bullet gnome knocks him down (a molestia, no Disaster).</summary>
        Pants,
    }

    /// <summary>The gnomes' traps (Docs/diseno-partida.md §6). Each one is a bit of CarRepair's armed mask.</summary>
    public enum TrapKind : byte
    {
        Honey,
        Cone,
        Thistle,
    }

    /// <summary>
    /// Marks a scene <c>Carryable</c> as one of the repair items: the camper's (oil drum, air pump, spare tyre) or a gnome's
    /// trap ingredient (honey, pine cone, thistle). The item itself is the usual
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
