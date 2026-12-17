using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Match;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// A gnome that breaks free from his hands gets room to run (Bryan, 2026-12-17: "no me gusta que cuando me captura, si yo me suelto,
    /// me patee y me vuelve a capturar; deberíamos darle un espacio al jugador para que pueda escapar"). When the gnome he carries
    /// gets loose (it was not put in the cage), he is flustered for a moment, and for a few seconds he neither chases anybody nor
    /// kicks, grabs or photographs that gnome. Master only, not replicated (a new master simply has no window running).
    /// </summary>
    public partial class CampistaBot
    {
        [Header("Escape window")]
        [Tooltip("A gnome that breaks free from his hands gets a few seconds to run before he can chase, kick, grab or photograph it.")]
        [SerializeField] private bool _escapeWindow = true;
        [Tooltip("Seconds the escaped gnome is left alone (no kick, grab or photo) and he chases nobody.")]
        [SerializeField, Min(0f)] private float _escapeWindowSeconds = 4f;
        [Tooltip("Seconds he stands flustered where the gnome slipped out of his hands.")]
        [SerializeField, Min(0f)] private float _escapeFlusterSeconds = 1.2f;

        // Master only: the gnome that just got loose and until when it is left alone.
        private Petrifiable _escapedGnome;
        private float _escapeUntil = -1f;

        // Authority, from UpdateCarriedCollision: the gnome he carried is no longer in his hands. Loose, not caged: its window opens.
        private void OnCarryEnded(GnomeCapture gnome)
        {
            // Rushing to the engine he let go himself (CampistaBot.HoneyRush): no fluster, the gnome is free anyway.
            if (!_escapeWindow || gnome == null || gnome.IsCaged || _honeyRushing)
                return;

            var match = MatchManager.Instance;
            if (match == null || match.Phase != MatchPhase.Playing)
                return;

            _escapedGnome = gnome.GetComponent<Petrifiable>();
            _escapeUntil = Time.time + _escapeWindowSeconds;
            _target = null;
            _chaseBlockedUntil = Mathf.Max(_chaseBlockedUntil, _escapeUntil);
            StopFor(_escapeFlusterSeconds);
        }

        // The gnome is in its escape window: no kick, grab or photo on it.
        private bool InEscapeWindow(Petrifiable gnome) =>
            gnome != null && gnome == _escapedGnome && Time.time < _escapeUntil;

        private void ResetEscapeWindow()
        {
            _escapedGnome = null;
            _escapeUntil = -1f;
        }
    }
}
