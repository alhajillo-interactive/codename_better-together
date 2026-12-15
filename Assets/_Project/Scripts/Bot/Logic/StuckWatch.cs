namespace BetterTogether.Bot.Logic
{
    /// <summary>
    /// Notices a bot that wants to walk but stays in place (furniture, another item in the way, a corner of the route it cannot reach). Pure:
    /// the caller passes the time and the flat position on every tick. Every <c>interval</c> seconds it compares the position with the last
    /// check; after <c>stuckSeconds</c> without moving <c>minMove</c> metres it reports once and counts a strike. A bot that stops on purpose
    /// (<c>wantsToMove</c> false) is never stuck.
    /// </summary>
    public sealed class StuckWatch
    {
        private float _checkAt = -1f;
        private float _x;
        private float _z;
        private float _stuckFor;

        /// <summary>How many times it got stuck since the last <see cref="Reset"/>.</summary>
        public int Strikes { get; private set; }

        /// <summary>Starts over (a new target, a new step).</summary>
        public void Reset()
        {
            _checkAt = -1f;
            _stuckFor = 0f;
            Strikes = 0;
        }

        /// <summary>True on the sample where the bot has been stuck for <paramref name="stuckSeconds"/>; the count then starts again.</summary>
        public bool Sample(float time, float x, float z, bool wantsToMove, float interval, float minMove, float stuckSeconds)
        {
            if (!wantsToMove)
            {
                _stuckFor = 0f;
                _checkAt = -1f;
                return false;
            }

            if (_checkAt < 0f)
            {
                _checkAt = time + interval;
                _x = x;
                _z = z;
                return false;
            }

            if (time < _checkAt)
                return false;

            var dx = x - _x;
            var dz = z - _z;
            var moved = dx * dx + dz * dz >= minMove * minMove;
            _x = x;
            _z = z;
            _checkAt = time + interval;
            _stuckFor = moved ? 0f : _stuckFor + interval;
            if (_stuckFor < stuckSeconds)
                return false;

            _stuckFor = 0f;
            Strikes++;
            return true;
        }
    }
}
