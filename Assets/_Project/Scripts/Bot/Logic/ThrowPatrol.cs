using System;

namespace BetterTogether.Bot.Logic
{
    /// <summary>
    /// The camper's short patrol after a thrown fruit hits him (Bryan, 2026-12-17: "si le lanzamos una fruta, debería patrullar un poquito
    /// antes de regresar a su lugar"). He first walks to where it came from; then he checks a few stops around that place, one after the
    /// other on a circle, and only then goes back to work. Pure: the bot asks for each stop's offset and keeps the count itself.
    /// </summary>
    public static class ThrowPatrol
    {
        /// <summary>
        /// Flat offset (x, z, metres) from the throw's origin of stop <paramref name="index"/> of <paramref name="count"/>: evenly spread on
        /// a circle of <paramref name="radius"/>, starting at <paramref name="startDegrees"/> (0 = +z, clockwise seen from above).
        /// </summary>
        public static void Offset(int index, int count, float radius, float startDegrees, out float x, out float z)
        {
            if (count < 1)
                count = 1;
            if (index < 0)
                index = 0;

            var degrees = startDegrees + 360f * (index % count) / count;
            var radians = degrees * (float)Math.PI / 180f;
            x = (float)Math.Sin(radians) * radius;
            z = (float)Math.Cos(radians) * radius;
        }
    }
}
