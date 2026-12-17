#if UNITY_EDITOR
namespace BetterTogether.Bot
{
    public partial class CampistaBot
    {
        /// <summary>
        /// Editor only (PrankCinematicPreviewKey, key L): he runs from the bees as if the honey had hit him, so the wide shot of the
        /// honey cinematic has him running. No rage, no barrier, no disaster: nothing of the match changes. Authority only.
        /// </summary>
        public void EditorPreviewBeeFlee()
        {
            if (_isSpawned && HasStateAuthority)
                StartBeeFlee();
        }
    }
}
#endif
