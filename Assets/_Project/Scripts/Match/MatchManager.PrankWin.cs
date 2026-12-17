using BetterTogether.Bot.Logic;
using BetterTogether.Cinematics;
using BetterTogether.Repair;
using UnityEngine;

namespace BetterTogether.Match
{
    /// <summary>
    /// The gnomes win with one big prank (Bryan, 2026-12-17: "si hago lo del motor, que ya después de la cinemática, que ya salga que
    /// ganamos los gnomos"). Off, the match ends by acts as before (ActRules). On, once <see cref="_winPrank"/> has happened the master
    /// waits for its cinematic to end (<see cref="PrankCinematic.OnPrankCinematicFinished"/>: the camera and the control are back) and
    /// ends the match for the gnomes with the usual end screen. A prank with no cinematic (the stolen honey) wins after a short pause.
    /// The wait is local to the master (the cinematic is presentation): it never waits past <see cref="_winPrankMaxWait"/>, and a new
    /// master starts its own short wait. Each peer's cinematic finishes on its own; the end screen follows the replicated phase.
    /// </summary>
    public partial class MatchManager
    {
        [Header("Win with a big prank")]
        [Tooltip("On: the gnomes win as soon as this big prank has happened and its cinematic has ended. Off: the match ends by acts.")]
        [SerializeField] private bool _winOnBigPrank = true;
        [Tooltip("The big prank that wins the match for the gnomes.")]
        [SerializeField] private BigPrank _winPrank = BigPrank.HoneyOnEngine;
        [Tooltip("Seconds after the prank before the win, at least (lets its cinematic start).")]
        [SerializeField, Min(0f)] private float _winPrankMinDelay = 1f;
        [Tooltip("Most seconds the win waits for the prank's cinematic to end.")]
        [SerializeField, Min(1f)] private float _winPrankMaxWait = 25f;

        // The finish of the cinematics on this peer, for the master's wait (static: the event is static and raised on every peer).
        private static readonly float[] CinematicFinishedAt = { -1f, -1f };

        private float _winPrankSeenAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ListenToCinematics()
        {
            CinematicFinishedAt[0] = CinematicFinishedAt[1] = -1f;
            PrankCinematic.OnPrankCinematicFinished -= OnCinematicFinished;
            PrankCinematic.OnPrankCinematicFinished += OnCinematicFinished;
        }

        private static void OnCinematicFinished(TrapKind prank)
        {
            var index = (int)prank;
            if (index >= 0 && index < CinematicFinishedAt.Length)
                CinematicFinishedAt[index] = Time.time;
        }

        /// <summary>Master, while playing by acts: true once the gnomes have won with the big prank.</summary>
        private bool UpdatePrankWin(CarRepair repair)
        {
            if (!_winOnBigPrank || !BigPrankHappened(repair, _winPrank))
            {
                _winPrankSeenAt = -1f;
                return false;
            }

            var now = Time.time;
            if (_winPrankSeenAt < 0f)
                _winPrankSeenAt = now;
            var waited = now - _winPrankSeenAt;
            if (waited >= _winPrankMaxWait)
                return true;
            if (waited < _winPrankMinDelay)
                return false;

            // Its cinematic ended on this peer since the prank (or just before we saw it: a cinematic that could not play ends at once).
            var trap = TrapFor(_winPrank, out var hasCinematic);
            if (hasCinematic && CinematicFinishedAt[(int)trap] >= _winPrankSeenAt - 0.5f)
                return true;

            var cinematic = PrankCinematic.Current;
            return cinematic == null || !cinematic.IsPlaying;
        }

        private static bool BigPrankHappened(CarRepair repair, BigPrank prank) => prank switch
        {
            BigPrank.HoneyStolen => repair.HoneyState == HoneyStage.Taken,
            BigPrank.HoneyOnEngine => repair.ActSabotaged(1),
            BigPrank.ConeInExhaust => repair.ActSabotaged(2),
            _ => false,
        };

        private static TrapKind TrapFor(BigPrank prank, out bool hasCinematic)
        {
            hasCinematic = prank != BigPrank.HoneyStolen;
            return prank == BigPrank.ConeInExhaust ? TrapKind.Cone : TrapKind.Honey;
        }
    }
}
