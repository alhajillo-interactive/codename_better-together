// V2 editor tool: the mother roots of the root-and-earth burrow as guides Bryan can move (2026-11-30: "una herramienta para
// que yo mueva las raíces y las distribuya a mi gusto"). Each guide is a line of points on the wall (u along the bay 0..1, y in
// metres) and a thickness; the generator (AlturasBurrowRootGrowth) grows each mother along its guide, in the list's order (the
// first lies at the back, the later ones over or under it), and branches them procedurally. The data lives in an asset, never
// in the scene, so the burrow stays rebuildable. Window: GnoMore/V2/Raíces de la madriguera.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    public sealed class BurrowRootGuides : ScriptableObject
    {
        [Serializable]
        public sealed class Guide
        {
            [Tooltip("Points on the wall: x = 0..1 along the bay (left to right seen from the room), y = metres above the floor.")]
            public List<Vector2> Points = new();
            [Tooltip("Thickness (radius, metres) where it starts.")]
            public float Radius = 0.12f;
            [Tooltip("Comes over the eaves from the knot in the vault (else it comes out of the earth at its first point).")]
            public bool FromVault;
            [Tooltip("The wall bay it belongs to (BurrowRoots.Bays, 0 the stump bay).")]
            public int Bay;
        }

        [Tooltip("Mother roots, grown in this order: the first lies at the back.")]
        public List<Guide> Guides = new();

        internal const string AssetPath = "Assets/_Project/Editor/V2/Data/BurrowRootGuides.asset";

        /// <summary>The guides asset, created with the default layout (the first approved tangle) when missing.</summary>
        internal static BurrowRootGuides Load()
        {
            var asset = AssetDatabase.LoadAssetAtPath<BurrowRootGuides>(AssetPath);
            if (asset != null)
            {
                // Bays added after the asset was made get their default layout.
                var added = false;
                for (var bay = 1; bay < BurrowRoots.Bays.Length; bay++)
                    if (!asset.Guides.Exists(x => x.Bay == bay))
                    {
                        asset.Guides.AddRange(DefaultBay(bay));
                        added = true;
                    }

                if (added)
                {
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssetIfDirty(asset);
                }

                return asset;
            }
            asset = CreateInstance<BurrowRootGuides>();
            asset.ResetToDefault();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(AssetPath)!);
            AssetDatabase.CreateAsset(asset, AssetPath);
            AssetDatabase.SaveAssets();
            return asset;
        }

        internal void ResetToDefault()
        {
            var top = BurrowLayout.WallTop - 0.06f;
            Guide G(float radius, bool vault, params float[] uy)
            {
                var g = new Guide { Radius = radius, FromVault = vault };
                for (var i = 0; i + 1 < uy.Length; i += 2)
                    g.Points.Add(new Vector2(uy[i], uy[i + 1] < 0f ? top : uy[i + 1]));
                return g;
            }

            Guides = new List<Guide>
            {
                G(0.135f, true, 0.14f, -1f, 0.28f, 1.6f, 0.42f, 0.9f, 0.52f, 0.0f),
                G(0.11f, false, 0.0f, 1.45f, 0.35f, 1.25f, 0.7f, 1.1f, 0.97f, 0.9f),
                G(0.15f, true, 0.52f, -1f, 0.47f, 1.5f, 0.36f, 0.7f, 0.3f, 0.0f),
                G(0.12f, false, 1.0f, 0.8f, 0.65f, 0.6f, 0.3f, 0.45f, 0.03f, 0.35f),
                G(0.095f, false, 0.3f, 0.0f, 0.45f, 0.6f, 0.6f, 1.2f, 0.72f, 1.7f),
                G(0.125f, true, 0.86f, -1f, 0.74f, 1.5f, 0.64f, 0.8f, 0.68f, 0.0f),
                G(0.085f, false, 1.0f, 1.95f, 0.75f, 2.0f, 0.5f, 2.1f),
            };
            for (var bay = 1; bay < BurrowRoots.Bays.Length; bay++)
                Guides.AddRange(DefaultBay(bay));
        }

        /// <summary>
        /// A bay's default mothers: long diagonals that cross each other both ways (the motif of the old painted wall, now
        /// modelled), out of the vault and out of the earth, one nearly level, each with its own slope, thickness and bend so
        /// no two repeat.
        /// </summary>
        internal static List<Guide> DefaultBay(int bay)
        {
            var random = new System.Random(7100 + bay * 31);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var (from, to) = BurrowRoots.Bays[bay];
            var length = Mathf.Max(0.5f, BurrowRock.STo(to) - BurrowRock.SFrom(from));
            var top = BurrowLayout.WallTop - 0.06f;
            var list = new List<Guide>();
            var count = Mathf.Max(2, Mathf.RoundToInt(length / R(1.6f, 2.0f)));
            for (var k = 0; k < count; k++)
            {
                var vault = k % 3 != 1;
                var dir = (k + bay) % 2 == 0 ? 1f : -1f;
                var u0 = (k + R(0.25f, 0.75f)) / count;
                var g = new Guide { Bay = bay, FromVault = vault, Radius = vault ? R(0.16f, 0.21f) : R(0.12f, 0.17f) };
                var y0 = vault ? top : R(0f, 0.5f) < 0.25f ? 0f : R(0.9f, 1.7f);
                var drift = R(1.2f, 2.2f) / length * dir;
                var y1 = vault ? 0f : y0 < 0.1f ? R(1.6f, 2.2f) : Mathf.Clamp(y0 + R(-0.7f, 0.5f), 0.2f, 2.1f);
                const int points = 4;
                for (var i = 0; i < points; i++)
                {
                    var t = i / (float)(points - 1);
                    // A slow bend along the run, its own each time.
                    var bend = Mathf.Sin(t * Mathf.PI) * R(-0.12f, 0.12f) / length;
                    g.Points.Add(new Vector2(Mathf.Clamp01(u0 + drift * t + bend), Mathf.Lerp(y0, y1, t)));
                }

                list.Add(g);
            }

            // One nearly level mother across the bay, at its own height.
            var level = new Guide { Bay = bay, Radius = R(0.13f, 0.17f) };
            var yl = R(0.9f, 1.7f);
            var l2r = random.NextDouble() < 0.5;
            for (var i = 0; i < 4; i++)
            {
                var t = i / 3f;
                level.Points.Add(new Vector2(l2r ? t : 1f - t, yl + R(-0.25f, 0.25f)));
            }

            list.Insert(Mathf.Min(1, list.Count), level);
            return list;
        }
    }
}
