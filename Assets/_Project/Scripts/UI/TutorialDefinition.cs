using UnityEngine;

namespace BetterTogether.UI
{
    public enum TutorialControl
    {
        None = 0, Interact = 1, Secondary = 2,
        Jump = 5, Sprint = 6, Emote = 7,
    }

    [CreateAssetMenu(fileName = "Tutorial", menuName = "BetterTogether/Tutorial")]
    public sealed class TutorialDefinition : ScriptableObject
    {
        [SerializeField] private string _title;
        [SerializeField, TextArea(3, 8), Tooltip("Optional control icons: {move}, {look}, {jump}, {interact}, {secondary}, {sprint}, {emote}.")]
        private string _description;
        [SerializeField] private Sprite _illustration;
        [SerializeField] private TutorialControl _control;

        public string Title => _title;
        public string Description => _description;
        public Sprite Illustration => _illustration;
        public string ActionPath => _control switch
        {
            TutorialControl.Interact => "Player/Interact",
            TutorialControl.Secondary => "Player/GnomeSecondary",
            TutorialControl.Jump => "Player/Jump",
            TutorialControl.Sprint => "Player/Sprint",
            TutorialControl.Emote => "Player/Emote",
            _ => null,
        };
    }
}
