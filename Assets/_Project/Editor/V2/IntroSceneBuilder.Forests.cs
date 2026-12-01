// The intro's forests with the game's final vegetation (pass 2 of the sets):
// - The clearing where the motorhome lands IS the Alturas level: its dressed forest and ground are copied from Alturas.unity,
//   placed so the motorhome's rest spot there (CamperIntroPath.Rest) is where it lands here. Gameplay is left out (borders,
//   camp, bounce pads, traps, player, references, the old intro) and so are colliders and scripts, except the plants' sway.
// - The magic forest he flies over is made of the same Alturas species, cloned from that copy and scattered.
// - The ordinary forest of the road valley uses the same plant language in plain greens: the gnome-hat fir without its hat
//   (a pine) and round leafy trees from the lollipop tree's trunk and ball.
using System.Collections.Generic;
using BetterTogether.Cinematics;
using BetterTogether.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Random = System.Random;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        private const string AlturasScene = "Assets/_Project/Scenes/V2/Alturas.unity";
        private const string GeneratedMeshes = "Assets/_Project/Models/V2/Generated";

        /// <summary>Level groups of Alturas copied into the intro (visual dressing only).</summary>
        private static readonly HashSet<string> AlturasKeep = new() { "Suelo", "ClaroFogata", "Vestido" };

        /// <summary>Parts of the Alturas dressing left out: its own camp (the parked motorhome and kit: ours arrives and unpacks),
        /// the prank props, and its post-processing (the level's lavender grade would tint the whole intro).</summary>
        private static readonly HashSet<string> AlturasDrop = new() { "Campamento", "ObjetosTravesura", "Postproceso", "IntroCampista" };

        /// <summary>Species of the Alturas forest used for the flight, by the names the level dresser gives them.</summary>
        private static readonly string[] CanopySpecies = { "AbetoGorro", "HelechoArboreo", "HelechoGemelo", "Parasol" };
        private static readonly string[] UnderstorySpecies = { "Helecho", "Farolillo", "Jarra", "Seta" };

        private static readonly Dictionary<string, List<GameObject>> _species = new();

        // ---------- The Alturas clearing ----------

        private static void AlturasClearing(Transform set)
        {
            _species.Clear();
            var scene = EditorSceneManager.OpenScene(AlturasScene, OpenSceneMode.Additive);
            try
            {
                GameObject level = null;
                foreach (var root in scene.GetRootGameObjects())
                    if (root.name == "Alturas")
                        level = root;
                if (level == null)
                {
                    Debug.LogError($"{LogPrefix} Alturas.unity has no 'Alturas' root: the clearing stays empty.");
                    return;
                }

                var copy = new GameObject("BosqueAlturas").transform;
                copy.SetParent(set, false);
                copy.position = Landing - CamperIntroPath.Rest;
                foreach (Transform child in level.transform)
                {
                    if (!AlturasKeep.Contains(child.name))
                        continue;
                    var clone = Object.Instantiate(child.gameObject, copy, false);
                    clone.name = child.name;
                }

                Strip(copy);
                CollectSpecies(copy);
                // Every plant of the copy can be cleared from a camera's line of sight like the rest of the forest.
                foreach (var plant in copy.GetComponentsInChildren<LivingPlant>(true))
                    _forest.Add((plant.transform, 0f, 0f));
                ClearingLife(set);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>Removes gameplay from the copy: the old intro, colliders and every script except the plants' sway.</summary>
        private static void Strip(Transform copy)
        {
            foreach (var t in copy.GetComponentsInChildren<Transform>(true))
                if (t != null && (AlturasDrop.Contains(t.name) || t.GetComponent<CamperIntro>() != null))
                    Object.DestroyImmediate(t.gameObject);

            // Two passes: a component another one requires can only go once the other is gone.
            for (var pass = 0; pass < 2; pass++)
            foreach (var component in copy.GetComponentsInChildren<Component>(true))
            {
                if (component == null || component is Transform || component is MeshFilter || component is Renderer || component is ParticleSystem
                    || component is Light || component is LivingPlant)
                    continue;
                if (component is Collider || component is MonoBehaviour || component is Animator || component is CharacterController)
                    Object.DestroyImmediate(component);
            }
        }

        /// <summary>Templates of each species, taken from the copied forest (one list per species name).</summary>
        private static void CollectSpecies(Transform copy)
        {
            foreach (var t in copy.GetComponentsInChildren<Transform>(true))
            {
                if (t.parent == null || (t.parent.name != "Bosque" && t.parent.name != "Jardin"))
                    continue;
                if (System.Array.IndexOf(CanopySpecies, t.name) < 0 && System.Array.IndexOf(UnderstorySpecies, t.name) < 0
                    && System.Array.IndexOf(FlowerSpecies, t.name) < 0)
                    continue;
                if (!_species.TryGetValue(t.name, out var list))
                    _species[t.name] = list = new List<GameObject>();
                list.Add(t.gameObject);
            }

            var report = new System.Text.StringBuilder();
            foreach (var kv in _species)
                report.Append(kv.Key).Append('=').Append(kv.Value.Count).Append(' ');
            Debug.Log($"{LogPrefix} Alturas species for the flight: {report}");
        }

        /// <summary>A clone of a species, standing on <paramref name="position"/>, scaled to <paramref name="height"/>.</summary>
        private static Transform Clone(string species, Transform parent, Vector3 position, float height, float yaw, Random random)
        {
            if (!_species.TryGetValue(species, out var list) || list.Count == 0)
                return null;
            var source = list[random.Next(list.Count)];
            var clone = Object.Instantiate(source, parent, false);
            clone.name = species;
            clone.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * source.transform.rotation;
            clone.transform.position = position;
            var bounds = S.MeasureBounds(clone);
            if (bounds.size.y > 0.01f)
                clone.transform.localScale *= height / bounds.size.y;
            bounds = S.MeasureBounds(clone);
            clone.transform.position += Vector3.up * (position.y - bounds.min.y);
            return clone.transform;
        }

        // ---------- The magic forest of the flight ----------

        private static void MagicForest(Transform set)
        {
            // The magic ground runs from the bend to the edge of the Alturas copy (its own terrain takes over there).
            var copyStart = CopyStart;
            Terrain(set, "SueloMagico", new Vector2(MagicStart, -200f), new Vector2(copyStart + 2f, 240f), 6f, _magicGround);
            var random = new Random(11);
            var placed = 0;
            for (var attempt = 0; attempt < 4000 && placed < 320; attempt++)
            {
                var p = new Vector3(Mathf.Lerp(MagicStart + 4f, copyStart - 4f, (float)random.NextDouble()), 0f, Mathf.Lerp(-130f, 170f, (float)random.NextDouble()));
                var toBend = new Vector3(p.x - BendCentre.x, 0f, p.z - BendCentre.z).magnitude;
                if (Mathf.Abs(toBend - BendRadius) < 7f && p.x < 50f)
                    continue;
                if (Mathf.Abs(p.z) < 6f && p.x < 30f)
                    continue;
                var canopy = random.NextDouble() < 0.6;
                var species = canopy ? CanopySpecies[random.Next(CanopySpecies.Length)] : UnderstorySpecies[random.Next(UnderstorySpecies.Length)];
                // The flight is at canopy height: big trees (a cartoon cheat over the level's sizes) and generous undergrowth.
                var height = canopy ? 9f + (float)random.NextDouble() * 8f : 2f + (float)random.NextDouble() * 3f;
                var tree = Clone(species, set, OnHills(p), height, (float)random.NextDouble() * 360f, random);
                if (tree == null)
                    continue;
                _forest.Add((tree, height, height * 0.35f));
                placed++;
            }

            // Canopy props of the flight montage (shot 29): a tree fern that bends and a giant parasol mushroom that squashes.
            _crownTree = Clone("HelechoArboreo", set, new Vector3(150f, 0f, -4f), 13f, 30f, random) ?? MagicTree(set, new Vector3(150f, 0f, -4f), 13f, _lilac, false);
            _crownTree.name = "CopaQueSeDobla";
            _giantMushroom = Clone("Parasol", set, new Vector3(190f, 0f, 3f), 12f, 0f, random) ?? MagicTree(set, new Vector3(190f, 0f, 3f), 12f, _coral, true);
            _giantMushroom.name = "SetaGigante";
            // Their pivots must be at the ground for the bend and the squash: wrap each in a clean pivot.
            _crownTree = GroundPivot(_crownTree);
            _giantMushroom = GroundPivot(_giantMushroom);
            MagicLife(set);
        }

        private static Transform GroundPivot(Transform plant)
        {
            var pivot = new GameObject(plant.name).transform;
            pivot.SetParent(plant.parent, false);
            pivot.position = new Vector3(plant.position.x, 0f, plant.position.z);
            plant.SetParent(pivot, true);
            return pivot;
        }

        // ---------- The ordinary forest of the road valley ----------

        private static Mesh[] _pineTrunks, _pineCrowns;
        private static readonly float[] PineCrownAt = { 0.9f, 0.75f, 1.0f };
        private static Mesh _roundTrunk, _roundBall;
        private static Material[] _pineGreens;
        private static Material _roundGreen, _brownBark;

        private static void PrepareNormalTrees()
        {
            var shapes = new[] { "Esbelto", "Rechoncho", "Torcido" };
            _pineTrunks = new Mesh[shapes.Length];
            _pineCrowns = new Mesh[shapes.Length];
            for (var i = 0; i < shapes.Length; i++)
            {
                _pineTrunks[i] = AssetDatabase.LoadAssetAtPath<Mesh>($"{GeneratedMeshes}/Abeto_{shapes[i]}_Tronco.asset");
                _pineCrowns[i] = AssetDatabase.LoadAssetAtPath<Mesh>($"{GeneratedMeshes}/Abeto_{shapes[i]}_Copa.asset");
            }

            _roundTrunk = AssetDatabase.LoadAssetAtPath<Mesh>($"{GeneratedMeshes}/Tronco_Recto.asset");
            // A crown of leaves in the forest's plant language (gradient leaves, warm edges), not a smooth ball.
            _roundBall = PlantMeshFactory.LeafCluster("Intro_CopaHojas", 211, 78, 0.6f, 0.28f);

            // Plain, believable greens in the game's plant shader: the valley is "normal", the colour comes after the bend.
            _pineGreens = new[]
            {
                Recolour("M2P_AbetoMenta", "IntroPinoOscuro", "#10301F", "#6FBF5A", "#2E7A45", "#E2F7D2"),
                Recolour("M2P_AbetoMenta", "IntroPinoClaro", "#173F22", "#9BD86A", "#3F9A4A", "#EEFFE0"),
            };
            _roundGreen = Recolour("M2P_ArbolPiruleta", "IntroCopaRedonda", "#2C6A2E", "#B4E36A", "#B4E36A", null, new Color(0.9f, 1f, 0.75f, 0.45f));
            _brownBark = Recolour("M2P_CortezaCoral", "IntroCortezaMarron", "#3E2619", "#8F6040", "#8F6040", null, new Color(0.22f, 0.13f, 0.08f, 0.9f));
        }

        private static Material Recolour(string source, string name, string root, string tip, string edge, string midrib, Color? spots = null, Color? shadow = null)
        {
            var original = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/V2/{source}.mat");
            var path = $"{Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = original != null ? new Material(original) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            if (original != null)
            {
                material.shader = original.shader;
                material.CopyPropertiesFromMaterial(original);
                material.shaderKeywords = original.shaderKeywords;
            }

            // The valley is the "normal world": desaturated and never dark. The rabbit (card C1.C) keeps its own colours.
            Color Tone(string hex) => name.StartsWith("IntroConejo") ? S.Hex(hex) : ValleyTone(S.Hex(hex));
            material.SetColor("_RootColor", Tone(root));
            material.SetColor("_TipColor", Tone(tip));
            material.SetColor("_EdgeColor", Tone(edge));
            if (midrib != null)
            {
                var rib = S.Hex(midrib);
                rib.a = 0.7f;
                material.SetColor("_MidribColor", rib);
            }

            if (spots.HasValue)
                material.SetColor("_SpotColor", spots.Value);
            // The fir's violet shadow multiplier turns pale leaves purple; pale plants pass their own.
            if (shadow.HasValue)
                material.SetColor("_ShadowTint", shadow.Value);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A pine (the gnome-hat fir without its hat, in greens) or a round leafy tree, standing on p.</summary>
        private static Transform NormalTree(Transform parent, Vector3 p, float height, Random random)
        {
            var yaw = (float)random.NextDouble() * 360f;
            GameObject root;
            if (random.NextDouble() < 0.68 && _pineTrunks[0] != null)
            {
                var shape = random.Next(_pineTrunks.Length);
                root = S.Spawn(parent, "Pino", _pineTrunks[shape], _brownBark, p, Quaternion.Euler((float)random.NextDouble() * 4f - 2f, yaw, 0f), 1f);
                S.Spawn(root.transform, "Copa", _pineCrowns[shape], _pineGreens[random.Next(_pineGreens.Length)], new Vector3(0f, PineCrownAt[shape], 0f),
                    Quaternion.identity, 1f, local: true);
            }
            else
            {
                root = S.Spawn(parent, "ArbolRedondo", _roundTrunk, _brownBark, p, Quaternion.Euler((float)random.NextDouble() * 6f - 3f, yaw, 0f), 1f);
                var ball = S.Spawn(root.transform, "Copa", _roundBall, _roundGreen, new Vector3(0f, 4.4f, 0f), Quaternion.identity, 1f, local: true);
                ball.transform.localScale = new Vector3(1.25f, 1.05f, 1.25f) * (0.85f + (float)random.NextDouble() * 0.3f);
            }

            var bounds = S.MeasureBounds(root);
            if (bounds.size.y > 0.01f)
                root.transform.localScale *= height / bounds.size.y;
            S.Alive(root, 1.2f, 0.1f, 0.008f);
            return root.transform;
        }
    }
}
