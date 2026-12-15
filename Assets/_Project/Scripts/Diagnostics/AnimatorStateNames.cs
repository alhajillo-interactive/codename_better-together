using System.Collections.Generic;
using UnityEngine;

namespace BetterTogether.Diagnostics
{
    /// <summary>
    /// Readable names for Animator state hashes (the runtime Animator only exposes hashes). Knows the camper's states
    /// (CampistaFinalAnimationBuilder) and the gnome's common ones; tools may register more. Lookups do not allocate.
    /// </summary>
    public static class AnimatorStateNames
    {
        private static readonly Dictionary<int, string> Names = new Dictionary<int, string>();

        static AnimatorStateNames()
        {
            foreach (var name in new[]
                     {
                         // Camper, base layer "Cuerpo".
                         "Locomocion", "Salto", "Caida", "Aterrizaje", "Arranque", "Derrape", "Impaciencia", "Tropezon", "Patada",
                         "AlzarGnomo", "LevantarseEspalda", "LevantarseBarriga",
                         // Camper, upper-body layer "Brazos".
                         "Libre", "AlzarBrazos", "Cargando", "Apuntando", "Foto", "Interactuar",
                     })
                Register(name);
        }

        public static void Register(string name) => Names[Animator.StringToHash(name)] = name;

        /// <summary>The state's name, or "#hash" if unknown ("" for 0).</summary>
        public static string Name(int hash)
        {
            if (hash == 0)
                return string.Empty;
            if (Names.TryGetValue(hash, out var name))
                return name;
            name = "#" + hash;
            Names[hash] = name;
            return name;
        }
    }
}
