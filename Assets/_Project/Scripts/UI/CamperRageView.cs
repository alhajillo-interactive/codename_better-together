using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    /// <summary>Authored anger meter in MatchHUD. RepairHUD drives its replicated state and presentation.</summary>
    public sealed class CamperRageView : MonoBehaviour
    {
        public RectTransform Plaque;
        public Slider RageSlider;
        public RectTransform BubbleArea;
        public RectTransform Head;
        public Image Face;
        public Image PreviousFace;
        public Image Heat;
        public TMP_Text Level;
        public Sprite[] Faces;
        public TMP_Text[] PopTexts;
        public Image[] Steam;
        public Image[] Bubbles;

        [System.NonSerialized] private bool _prepared;
        public bool IsReady { get; private set; }

        private void Awake()
        {
            // The prefab remains visible for editing. No meter appears in the lobby before RepairHUD binds it.
            if (!_prepared) gameObject.SetActive(false);
        }

        public bool Prepare()
        {
            if (_prepared) return IsReady;
            _prepared = true;
            IsReady = Plaque != null && RageSlider != null && RageSlider.fillRect != null && BubbleArea != null
                && Head != null && Face != null && PreviousFace != null && Heat != null
                && Level != null && HasEntries(Faces, 3) && HasEntries(PopTexts, 4)
                && HasEntries(Steam, 7) && HasEntries(Bubbles, 6);
            if (IsReady)
            {
                RageSlider.interactable = false;
                RageSlider.transition = Selectable.Transition.None;
                RageSlider.navigation = new Navigation { mode = Navigation.Mode.None };
            }
            else Debug.LogError("[CamperRageView] Assign the anger meter's slider, images and effects in MatchHUD.", this);
            return IsReady;
        }

        private static bool HasEntries<T>(T[] entries, int count) where T : Object
        {
            if (entries == null || entries.Length < count) return false;
            for (var i = 0; i < count; i++)
                if (entries[i] == null) return false;
            return true;
        }
    }
}
