using BetterTogether.Bot.Logic;
using Fusion;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>One barrier of the anger meter: where it stands and which big prank breaks it.</summary>
    [System.Serializable]
    public struct RageBarrierSetting
    {
        [Tooltip("Rage (0-100) the small annoyances cannot pass while this barrier stands. Kept under the annoyance ceiling.")]
        [Range(1f, 99f)] public float Rage;
        [Tooltip("The big prank that breaks it (and every barrier under it).")]
        public BigPrank BrokenBy;
    }

    /// <summary>
    /// The anger meter's barriers (Bryan, 2026-12-17: "no deberías poder pasar esta barrera lanzándole cosas", then "que la miel sea
    /// la primera barrera y el motor la segunda, pero que esto después lo podamos cambiar"). Throws, cans, dances, the horn and the
    /// campfire stop at the lowest barrier still standing; only the big prank tied to it breaks it (<see cref="CamperRage.Break"/>),
    /// with every barrier under it, and the rage goes up to it before the prank's own points. The list is free in the Inspector: add,
    /// remove or reorder (they are sorted by rage at spawn). Empty = no barriers.
    /// Every peer builds the same sorted list from the prefab; the broken ones are replicated as a byte (bit = sorted index).
    /// </summary>
    public partial class CampistaBot
    {
        [Header("Rage barriers")]
        [Tooltip("Barriers on the anger meter. The small annoyances stop at the lowest one standing; only its big prank breaks it. " +
                 "Order does not matter (sorted by rage). At most 8.")]
        [SerializeField] private RageBarrierSetting[] _rageBarriers =
        {
            new() { Rage = 40f, BrokenBy = BigPrank.HoneyStolen },
            new() { Rage = 70f, BrokenBy = BigPrank.HoneyOnEngine },
        };

        [Networked] private byte NetRageBarriersBroken { get; set; }

        // Sorted by rage, built once at spawn on every peer (the same prefab values): index = bit of NetRageBarriersBroken.
        private RageBarrierSetting[] _barriers = System.Array.Empty<RageBarrierSetting>();

        /// <summary>Presentation: how many barriers the meter has.</summary>
        public int RageBarrierCount => _barriers.Length;

        /// <summary>Presentation: where barrier <paramref name="index"/> stands on the meter, 0..1.</summary>
        public float RageBarrier01(int index) =>
            index >= 0 && index < _barriers.Length ? Mathf.Min(_barriers[index].Rage, _rageAnnoyanceCeiling) / CamperRage.Max : 0f;

        /// <summary>Presentation: the big prank that breaks barrier <paramref name="index"/>.</summary>
        public BigPrank RageBarrierBreaker(int index) => index >= 0 && index < _barriers.Length ? _barriers[index].BrokenBy : default;

        /// <summary>Presentation: true once barrier <paramref name="index"/> was broken (replicated).</summary>
        public bool RageBarrierBroken(int index) => _isSpawned && (NetRageBarriersBroken & (1 << index)) != 0;

        // Every peer, at spawn: the barriers sorted by rage (stable, as CamperRage sorts them), and their rages for the rules.
        private float[] BuildRageBarriers()
        {
            var count = 0;
            if (_rageBarriers != null)
                foreach (var b in _rageBarriers)
                    if (b.Rage > 0f && count < CamperRage.MaxBarriers)
                        count++;

            _barriers = new RageBarrierSetting[count];
            count = 0;
            if (_rageBarriers != null)
                foreach (var b in _rageBarriers)
                    if (b.Rage > 0f && count < CamperRage.MaxBarriers)
                        _barriers[count++] = b;
            for (var i = 1; i < _barriers.Length; i++)
            {
                var item = _barriers[i];
                var j = i - 1;
                while (j >= 0 && _barriers[j].Rage > item.Rage)
                {
                    _barriers[j + 1] = _barriers[j];
                    j--;
                }

                _barriers[j + 1] = item;
            }

            var rages = new float[_barriers.Length];
            for (var i = 0; i < rages.Length; i++)
                rages[i] = _barriers[i].Rage;
            return rages;
        }

        /// <summary>
        /// Authority: <paramref name="prank"/> happened. Breaks the highest barrier it is tied to (and every one under it). Returns the
        /// milestone reached by it, or 0.
        /// </summary>
        private int BreakRageBarriers(BigPrank prank)
        {
            if (_rage == null)
                return 0;

            var highest = -1;
            for (var i = 0; i < _barriers.Length; i++)
                if (_barriers[i].BrokenBy == prank && !_rage.IsBroken(i))
                    highest = i;

            var milestone = highest >= 0 ? _rage.Break(highest) : 0;
            NetRageBarriersBroken = (byte)_rage.BrokenMask;
            return milestone;
        }
    }
}
