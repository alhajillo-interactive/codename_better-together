using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.TextCore;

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
        [SerializeField] private Shader _spriteShader;
        private readonly Dictionary<int, string> _inlineTags = new();
        private readonly Dictionary<int, TMP_SpriteAsset> _inlineAssetBySprite = new();
        private readonly Dictionary<string, TMP_SpriteAsset> _inlineAssetByTag = new();
        // One sprite asset per glyph; every asset falls back to all the others, so a label that shows two glyphs finds both.
        private readonly List<TMP_SpriteAsset> _inlineAssets = new();

        public Sprite ForAction(InputAction action)
        {
            var control = ControlLabels.BoundControl(action);
            if (control == null || _glyphs == null) return null;
            var layout = control.device is Gamepad ? "<Gamepad>/" : control.device is Mouse ? "<Mouse>/" : "<Keyboard>/";
            var path = layout + control.path.Substring(control.device.path.Length + 1);
            return ForPath(path, control.device is DualShockGamepad);
        }

        private Sprite ForPath(string path, bool playStation = false)
        {
            if (_glyphs == null) return null;
            foreach (var glyph in _glyphs)
                if (string.Equals(glyph.controlPath, path, StringComparison.OrdinalIgnoreCase))
                    return playStation && glyph.playStation != null ? glyph.playStation : glyph.sprite;
            return null;
        }

        public string InlineAction(TMP_Text label, InputAction action) =>
            InlineSprite(label, ForAction(action)) ?? $"[{ControlLabels.KeyText(action)}]";

        public Sprite ForKeyboardKey(Key key) => key == Key.None ? null : ForPath("<Keyboard>/" + key);

        public string InlineKey(TMP_Text label, string key) => InlineSprite(label, ForPath("<Keyboard>/" + key));

        private string InlineSprite(TMP_Text label, Sprite sprite)
        {
            if (label == null || sprite == null) return null;
            var id = sprite.GetInstanceID();
            if (!_inlineTags.TryGetValue(id, out var tag))
            {
                var shader = _spriteShader != null ? _spriteShader : Shader.Find("TextMeshPro/Sprite");
                if (shader == null) return null;
                var asset = CreateInstance<TMP_SpriteAsset>();
                asset.name = "InputGlyph_" + id;
                asset.hideFlags = HideFlags.HideAndDontSave;
                // Use TMP's current serialized schema without invoking its legacy asset migration.
                JsonUtility.FromJsonOverwrite("{\"m_Version\":\"1.1.0\"}", asset);
                asset.spriteSheet = sprite.texture;
                asset.material = new Material(shader) { name = asset.name, hideFlags = HideFlags.HideAndDontSave, mainTexture = sprite.texture };
                var rect = sprite.textureRect;
                var height = rect.height;
                asset.faceInfo = new FaceInfo { pointSize = height, scale = 1f, lineHeight = height, ascentLine = height * 0.8f, capLine = height * 0.8f, descentLine = -height * 0.2f };
                var glyph = new TMP_SpriteGlyph(0, new GlyphMetrics(rect.width, height, 0f, height * 0.8f, rect.width), new GlyphRect(rect), 1f, 0, sprite);
                asset.spriteGlyphTable.Add(glyph);
                asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, asset, glyph) { name = asset.name });
                asset.UpdateLookupTables();
                asset.fallbackSpriteAssets = _inlineAssets;
                _inlineAssets.Add(asset);
                tag = $"<sprite name=\"{asset.name}\" tint=0>";
                _inlineTags.Add(id, tag);
                _inlineAssetBySprite.Add(id, asset);
                _inlineAssetByTag.Add(tag, asset);
            }
            // The label's own sprite asset is the glyph's: TMP then finds it in the label's asset, not through a fallback.
            // Before, every label used the first glyph ever built (usually E, from the controls hint) as its asset and
            // reached the rest through fallbacks; the minigame prompt showed an E where Space should be.
            label.spriteAsset = _inlineAssetBySprite[id];
            return tag;
        }

        /// <summary>
        /// Gives <paramref name="label"/> the sprite asset of the first glyph in <paramref name="text"/>, for a text built from
        /// several Inline calls (the last call would otherwise decide). Call it when the text changes, not per frame.
        /// </summary>
        public void BindFirstGlyph(TMP_Text label, string text)
        {
            if (label == null || string.IsNullOrEmpty(text))
                return;

            var start = text.IndexOf("<sprite", StringComparison.Ordinal);
            if (start < 0)
                return;

            var end = text.IndexOf('>', start);
            if (end < 0)
                return;

            if (_inlineAssetByTag.TryGetValue(text.Substring(start, end - start + 1), out var asset))
                label.spriteAsset = asset;
        }

        private void OnDisable()
        {
            foreach (var asset in _inlineAssets)
            {
                if (asset == null) continue;
                if (Application.isPlaying) { Destroy(asset.material); Destroy(asset); }
                else { DestroyImmediate(asset.material); DestroyImmediate(asset); }
            }
            _inlineAssets.Clear();
            _inlineTags.Clear();
            _inlineAssetBySprite.Clear();
            _inlineAssetByTag.Clear();
        }
    }
}
