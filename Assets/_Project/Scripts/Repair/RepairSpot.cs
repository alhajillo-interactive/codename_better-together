using BetterTogether.Interaction;
using UnityEngine;

namespace BetterTogether.Repair
{
    /// <summary>Where on the car or the bench a repair action happens.</summary>
    public enum RepairSpotKind : byte
    {
        Hood,
        Bench,
        Door,
        Tyre,
        /// <summary>The exhaust up on the roof snorkel: gnomes plug it with a pine cone (from a tower), the camper unplugs it.</summary>
        Exhaust,
    }

    /// <summary>
    /// One place where the camper does a repair step by holding the interact key (the hood, the bench, the driver's door, a tyre,
    /// the exhaust), and where a gnome plants a trap.
    /// Scene object without networking: the prompt, the hold time and the check all come from <see cref="CarRepair"/>, and the
    /// master validates the request with the same <see cref="CarRepair.CanAct"/> the prompt uses (mirror predicate).
    /// </summary>
    public sealed class RepairSpot : MonoBehaviour, IInteractable, IHoldInteractable
    {
        [Tooltip("Which repair action this spot is for.")]
        [SerializeField] private RepairSpotKind _kind;
        [Tooltip("Tyre index 0-3 (only for Tyre spots).")]
        [SerializeField, Range(0, 3)] private int _index;

        public RepairSpotKind Kind => _kind;
        public int Index => _index;
        public Vector3 Position => transform.position;

        /// <summary>Editor builder hook.</summary>
        public void Configure(RepairSpotKind kind, int index)
        {
            _kind = kind;
            _index = index;
        }

        public string GetPrompt(PlayerInteractor interactor)
        {
            var repair = CarRepair.Current;
            return repair != null ? repair.PromptFor(interactor, this) : string.Empty;
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            var repair = CarRepair.Current;
            return repair != null && repair.CanAct(interactor, this, 0f);
        }

        // The hold path does the work; a tap only starts the hold.
        public void Interact(PlayerInteractor interactor)
        {
        }

        public float GetHoldTime(PlayerInteractor interactor)
        {
            var repair = CarRepair.Current;
            return repair != null ? repair.HoldTimeFor(interactor, this) : 1f;
        }

        public void OnHoldComplete(PlayerInteractor interactor)
        {
            var repair = CarRepair.Current;
            if (repair != null)
                repair.RequestAct(interactor, this);
        }
    }
}
