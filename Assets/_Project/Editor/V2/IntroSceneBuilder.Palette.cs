using S = BetterTogether.EditorTools.V2.StyleTestBuilder;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>Act 1 palette (Docs/v2/trailer, card C1.B): the Andean valley is the "normal world", so it uses the game's V2 candy palette
    /// desaturated by 30 %, the same coloured shadows (greens to teal, rocks to mauve) and no dark "realistic" greens.</summary>
    public static partial class IntroSceneBuilder
    {
        /// <summary>How much saturation the valley loses against the magic forest.</summary>
        private const float ValleyDesaturation = 0.3f;

        /// <summary>Lightest value a valley foliage colour may have at its root, so no tree reads as a dark realistic green.</summary>
        private const float ValleyFoliageFloor = 0.42f;

        /// <summary>The V2 colour, 30 % less saturated; dark greens are lifted and tilted toward blue-green.</summary>
        private static Color ValleyTone(Color c)
        {
            Color.RGBToHSV(c, out var h, out var s, out var v);
            var green = h > 0.15f && h < 0.45f && s > 0.2f;
            if (green)
            {
                h = Mathf.Lerp(h, 0.36f, 0.25f);
                v = Mathf.Max(v, ValleyFoliageFloor);
            }

            return Color.HSVToRGB(h, s * (1f - ValleyDesaturation), v);
        }

        /// <summary>Coloured shadow for a valley colour: greens fall toward blue-teal, everything else toward mauve (never grey).</summary>
        private static Color ValleyShade(Color c)
        {
            Color.RGBToHSV(c, out var h, out var s, out var v);
            if (h > 0.15f && h < 0.45f && s > 0.15f)
                return Color.HSVToRGB(Mathf.Lerp(h, 0.5f, 0.5f), Mathf.Clamp01(s * 0.9f + 0.12f), v * 0.68f);
            if (s < 0.2f)
                return Color.HSVToRGB(0.76f, 0.26f, v * 0.74f);
            return Color.HSVToRGB(Mathf.Lerp(h, 0.76f, 0.3f), Mathf.Clamp01(s * 0.95f + 0.1f), v * 0.66f);
        }

        /// <summary>A flat material for the valley, from a hex colour: desaturated, with a coloured shadow.</summary>
        private static Material ValleyMat(string name, string hex)
        {
            var tone = ValleyTone(S.Hex(hex));
            return S.Mat("Intro" + name, "#" + ColorUtility.ToHtmlStringRGB(tone), "#" + ColorUtility.ToHtmlStringRGB(ValleyShade(tone)));
        }

        /// <summary>Sets an existing material's light and shadow colours from a valley colour.</summary>
        private static void Retint(Material material, string hex, bool desaturate = true)
        {
            if (material == null)
                return;
            var c = S.Hex(hex);
            if (desaturate)
                c = ValleyTone(c);
            material.SetColor("_BaseColor", c);
            material.SetColor("_ShadowColor", ValleyShade(c));
            EditorUtility.SetDirty(material);
        }

        /// <summary>Called at the end of Materials(): retints the shared act 1 palette. Character and prop colours (red, yellow, orange,
        /// steel, black) stay as they are: they belong to the camper's city.</summary>
        static partial void RestyleMaterials()
        {
            Retint(_grass, "#A9C46C");
            Retint(_pine, "#5E9C62");
            Retint(_rock, "#9490B0");
            Retint(_snow, "#F7F4FF", false);
            _snow.SetColor("_ShadowColor", S.Hex("#C9C2E8"));
            Retint(_lake, "#5FA9DC");
            Retint(_green, "#6FB468");
            Retint(_brown, "#8A6040");
            // The asphalt is the camper's: neutral, but with a violet-grey shadow so it still sits in the game's light.
            Retint(_road, "#6A6876", false);
            _road.SetColor("_ShadowColor", S.Hex("#45405A"));
        }
    }
}
