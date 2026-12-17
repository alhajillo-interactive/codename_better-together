using BetterTogether.Localization;
using System.Text;
using BetterTogether.Player;
using TMPro;
using UnityEngine.InputSystem;

namespace BetterTogether.UI
{
    /// <summary>
    /// Which controls each role is taught, and how to print the key of an Input System action.
    /// Keys are read from the action bindings (keyboard and mouse), never typed by hand, so the text stays correct if they change.
    /// </summary>
    public static class ControlLabels
    {
        /// <summary>Resolves only controls already bound to an action, on the last used device.</summary>
        public static InputControl BoundControl(InputAction action)
        {
            if (action == null) return null;
            foreach (var control in action.controls)
            {
                if (InputDeviceWatcher.UsingGamepad)
                {
                    if (control.device == InputDeviceWatcher.Device) return control;
                }
                else if (control.device is Keyboard or Mouse) return control;
            }
            return null;
        }

        public static string KeyText(InputAction action)
        {
            var control = BoundControl(action);
            if (control == null) return "?";
            if (control.device is Mouse)
            {
                if (control.name == "leftButton") return Loc.T("tecla.clic");
                if (control.name == "rightButton") return Loc.T("tecla.clic_der");
                if (control.name == "middleButton") return Loc.T("tecla.clic_central");
            }
            if (control.device is Keyboard && control.name == "space") return Loc.T("tecla.espacio");
            return control.shortDisplayName ?? control.displayName;
        }

        /// <summary>One taught control: an action of the Input System asset, or a bare key when it is not an action (mute).</summary>
        public readonly struct Entry
        {
            public readonly string Name;
            public readonly string Verb;
            public readonly string ActionPath;
            public readonly Key Key;

            public Entry(string name, string verb, string actionPath, Key key = Key.None)
            {
                Name = name;
                Verb = verb;
                ActionPath = actionPath;
                Key = key;
            }
        }

        // Reduced controls (Docs/diseno-partida.md §9): WASD + Shift + Space, E to use / grab / drop, the clicks, and F or the
        // middle click for the emote wheel. What each button does depends on the state and the aim (ClickIntent); the crosshair
        // prompt says it, so the role card only lists the keys.
        private static readonly Entry[] CamperEntries =
        {
            new("primary", "patear / foto", "Player/Primary"),
            new("interact", "usar / agarrar / soltar", "Player/Interact"),
            new("secondary", "cámara", "Player/Secondary"),
            new("jump", "saltar", "Player/Jump"),
            new("sprint", "correr", "Player/Sprint"),
        };

        private static readonly Entry[] GnomeEntries =
        {
            new("interact", "usar / agarrar / subirte", "Player/Interact"),
            new("secondary", "lanzar / aupar", "Player/GnomeSecondary"),
            new("emote", "emotes y órdenes", "Player/Emote"),
            new("jump", "saltar", "Player/Jump"),
            new("sprint", "correr", "Player/Sprint"),
        };

        /// <summary>Verb of the gnome's attack key while a water balloon is in the hands (it replaces "subirte").</summary>
        public const string ThrowVerb = "lanzar";

        /// <summary>Text of the camper's shutter key ("Clic"), read from the Primary action. Allocates: cache it.</summary>
        public static string FireKeyText() => KeyText(CamperEntries[0]);

        /// <summary>The longest list of any role (how many lines the HUD needs).</summary>
        public static int MaxEntries => System.Math.Max(GnomeEntries.Length, CamperEntries.Length);

        public static Entry[] For(PlayerRole role) => role == PlayerRole.Camper ? CamperEntries : GnomeEntries;

        /// <summary>The action of an entry, or null when it has none or the asset does not contain it.</summary>
        public static InputAction FindAction(in Entry entry) =>
            string.IsNullOrEmpty(entry.ActionPath) || InputSystem.actions == null ? null : InputSystem.actions.FindAction(entry.ActionPath);

        /// <summary>Text of the key, e.g. "E", "Clic", "Clic der.", "Espacio". Allocates: call it when building text, not per frame.</summary>
        public static string KeyText(in Entry entry)
        {
            if (entry.Key != Key.None)
                return entry.Key.ToString();

            var action = FindAction(entry);
            if (action == null)
                return "?";

            var bindings = action.bindings;
            for (var i = 0; i < bindings.Count; i++)
            {
                var binding = bindings[i];
                if (binding.isComposite || binding.isPartOfComposite)
                    continue;

                var path = binding.effectivePath;
                if (string.IsNullOrEmpty(path))
                    continue;

                if (path == "<Mouse>/leftButton")
                    return Loc.T("tecla.clic");
                if (path == "<Mouse>/rightButton")
                    return Loc.T("tecla.clic_der");
                if (path == "<Mouse>/middleButton")
                    return Loc.T("tecla.clic_central");
                if (path == "<Keyboard>/space")
                    return Loc.T("tecla.espacio");
                if (path.StartsWith("<Keyboard>/"))
                    return InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            }

            return "?";
        }

        /// <summary>"[E] usar".</summary>
        public static string Format(in Entry entry, InputGlyphs glyphs = null, TMP_Text label = null) => Format(entry, entry.Verb, glyphs, label);

        /// <summary>Same as <see cref="Format(in Entry)"/> with another verb (e.g. "[Clic] lanzar").</summary>
        public static string Format(in Entry entry, string verb, InputGlyphs glyphs = null, TMP_Text label = null)
        {
            var key = glyphs == null ? $"[{KeyText(entry)}]"
                : entry.Key != Key.None ? glyphs.InlineKey(label, entry.Key.ToString()) ?? $"[{KeyText(entry)}]"
                : glyphs.InlineAction(label, FindAction(entry));
            return $"{key} {Loc.FromSpanish(verb)}";
        }

        /// <summary>"[E] usar · [Clic] patear · ..." for a whole role, appended into a reusable builder.</summary>
        public static void AppendAll(StringBuilder builder, PlayerRole role, string separator, InputGlyphs glyphs = null, TMP_Text label = null)
        {
            var entries = For(role);
            for (var i = 0; i < entries.Length; i++)
            {
                if (i > 0)
                    builder.Append(separator);

                builder.Append(Format(entries[i], glyphs, label));
            }
        }
    }
}
