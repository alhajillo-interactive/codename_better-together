using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

namespace BetterTogether.UI
{
    /// <summary>Button artwork from Rongu, selected using this project's existing bindings.</summary>
    public sealed class InputGlyphs : ScriptableObject
    {
        [Serializable]
        private struct Glyph
        {
            public string controlPath;
            public Sprite sprite;
            public Sprite playStation;
        }

        [SerializeField] private Glyph[] _glyphs;

        public Sprite ForAction(InputAction action)
        {
            var control = ControlLabels.BoundControl(action);
            if (control == null || _glyphs == null) return null;
            var layout = control.device is Gamepad ? "<Gamepad>/" : control.device is Mouse ? "<Mouse>/" : "<Keyboard>/";
            var path = layout + control.path.Substring(control.device.path.Length + 1);
            foreach (var glyph in _glyphs)
                if (string.Equals(glyph.controlPath, path, StringComparison.OrdinalIgnoreCase))
                    return control.device is DualShockGamepad && glyph.playStation != null ? glyph.playStation : glyph.sprite;
            return null;
        }
    }
}
