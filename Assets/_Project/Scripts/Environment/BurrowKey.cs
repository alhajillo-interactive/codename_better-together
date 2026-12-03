using BetterTogether.Interaction;
using UnityEngine;

namespace BetterTogether.Environment
{
    /// <summary>
    /// Marks the burrow's key mushroom. In a match it sits on a scene <see cref="Carryable"/> (master client object) and
    /// <see cref="BurrowKeySlot"/> only accepts a carried item with this marker; in the look-dev scene it is a plain prop moved by the
    /// look-dev helper.
    /// <para>
    /// The gnome that places it is riding at the top of a tower, where the interactor focuses nothing and E only uses what is in the
    /// hands: so the key's own carried use is the way in. It asks the slot with the same <see cref="BurrowKeySlot.CanPlace"/> the
    /// prompt shows; false lets E do its default (let go), exactly as for any other item.
    /// </para>
    /// </summary>
    public sealed class BurrowKey : MonoBehaviour, ICarriedUse
    {
        public bool TryUse(PlayerInteractor who)
        {
            var slot = BurrowKeySlot.Current;
            if (slot == null || !slot.CanPlace(who))
                return false;

            slot.Interact(who);
            return true;
        }
    }
}
