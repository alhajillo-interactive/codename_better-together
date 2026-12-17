#if UNITY_EDITOR
using BetterTogether.Bot;
using BetterTogether.Repair;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Cinematics
{
    /// <summary>
    /// Editor only, never in a build (Bryan, 2026-12-17: "cuando esté en el editor, en Unity, con la M, se reproduzca ya esta
    /// cinemática"; then "ponle otra tecla ... en la tecla L", so it does not toggle PlayerVoice's mic on M): in Play Mode, the L key
    /// plays the honey cinematic on the engine (or on the camper when there is no engine),
    /// and the camper runs from the bees where this peer has his authority. Only the cinematic: no rage, barrier, disaster or win
    /// (the gnomes' win needs the honey really on the engine, MatchManager.PrankWin). Ignored while a cinematic plays.
    /// L is free in matches (only the look-dev HeightTestWalker uses it, for a laugh).
    /// </summary>
    internal sealed class PrankCinematicPreviewKey : MonoBehaviour
    {
        private const Key PreviewKey = Key.L;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var host = new GameObject(nameof(PrankCinematicPreviewKey)) { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            host.AddComponent<PrankCinematicPreviewKey>();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard[PreviewKey].wasPressedThisFrame)
                return;

            var current = PrankCinematic.Current;
            if (current != null && current.IsPlaying)
                return;

            var camper = CampistaBot.Instance;
            var repair = CarRepair.Current;
            Vector3 origin;
            if (repair != null && repair.EngineItem != null)
                origin = repair.EngineItem.transform.position;
            else if (camper != null)
                origin = camper.transform.position;
            else
            {
                Debug.Log("[Cinemática] L: no engine and no camper in this scene, nothing to show.");
                return;
            }

            Debug.Log("[Cinemática] L: preview of the honey cinematic (editor only, the match does not change).");
            if (camper != null)
                camper.EditorPreviewBeeFlee();
            PrankCinematic.OnPrankBurst(TrapKind.Honey, origin);
        }
    }
}
#endif
