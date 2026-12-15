using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>Mischief between bots (B3.3): the coordinator owns the one <see cref="BotMischief"/> of the master and ticks it at 5 Hz.</summary>
    public sealed partial class BotCoordinator
    {
        private BotMischief _mischief;

        /// <summary>Balance values of the gags between bots; handed over by the MatchManager every tick.</summary>
        public BotMischiefSettings MischiefSettings { get; set; }

        /// <summary>The gag runner of this master (never null once the coordinator exists).</summary>
        public BotMischief Mischief => _mischief ??= new BotMischief(_brains, _rng.Next());

        private void UpdateMischief()
        {
            var mischief = Mischief;
            mischief.Settings = MischiefSettings;
            mischief.Tick(_runner, _now, _team);
        }

        private void CelebrateDone()
        {
            Mischief.Celebrate(_runner, _now, _team);
        }

        /// <summary>Debug key (F10, editor and development builds): forces the next gag between bots that can run now.</summary>
        public bool StartDebugMischief()
        {
            var mischief = Mischief;
            mischief.Settings = MischiefSettings;
            var ok = mischief.TryForce(_runner, _now, _team);
            Debug.Log($"[BotCoordinator] F10: gag {(ok ? mischief.Current.ToString() + " started" : "not started (needs two free bots, a human gnome and no threat)")}.");
            return ok;
        }
    }
}
