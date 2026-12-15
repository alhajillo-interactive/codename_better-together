using System;

namespace BetterTogether.Bot.Logic
{
    /// <summary>
    /// The camper's job comes before the gnomes (plain C#, unit tested): a gnome only pulls him off the job when it is messing with
    /// the job itself or is right in front of him; anything else (a gnome farther away, a noise, a new statue) scores just under the job,
    /// so he notices it but keeps working.
    /// </summary>
    public static class MissionPriority
    {
        /// <summary>
        /// True when a seen gnome may make him drop the job: it is at the job, or closer than <paramref name="nearDistance"/>. A chase
        /// already running keeps going out to <paramref name="nearDistance"/> times <paramref name="keepFactor"/>, so a gnome that
        /// steps back half a metre does not end it at once.
        /// </summary>
        public static bool ChaseAllowed(bool gnomeAtWork, float distance, float nearDistance, bool chasing, float keepFactor) =>
            gnomeAtWork || distance <= nearDistance * (chasing ? Math.Max(1f, keepFactor) : 1f);

        /// <summary>A distraction's score, held just under the job's unless it is allowed to win.</summary>
        public static float Cap(float distraction, float work, bool allowed, float margin) =>
            allowed ? distraction : Math.Max(0f, Math.Min(distraction, work - margin));
    }
}
