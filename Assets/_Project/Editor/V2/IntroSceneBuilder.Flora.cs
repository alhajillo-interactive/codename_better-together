// Andean flora of the valley, in the game's stylized plant language (generated trunk and crown meshes, plant shader gradients).
// Variety is what makes it alive: six tree species and two ground plants, grown in groves by patch noise (neighbours share a
// species), and every instance varied in height, girth, lean, crown size and colour, so no two trees are the same.
// - Pine: the fir without its hat, three silhouettes, four greens.
// - Aliso (alder): a cumulus crown of two to four balls on a straight or S trunk, three greens.
// - Polylepis (árbol de papel): a twisted, leaning red-barked trunk with small dark tufted crowns, in groves up on the páramo.
// - Cypress: the fir crown squeezed tall and narrow, very dark, in rows near the farm.
// - Penco (agave) and sigse (pampas grass) on the verges and field edges.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Random = System.Random;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        private static Mesh[] _trunks;
        private static Mesh _pencoMesh, _sigseMesh, _plumeMesh, _tuftCrown;
        private static Material[] _alisoGreens, _polylepisGreens, _cypressGreens, _pencoGreens, _barks;
        private static Material _polylepisBark, _sigse, _plume, _yellowing, _dry, _molleRed;
        private static Material[] _molleGreens;
        private static Mesh _weepingCrown;
        private static Mesh[] _leafCrowns;

        private static void PrepareFlora()
        {
            string[] trunkNames = { "Tronco_Recto", "Tronco_S", "Tronco_Inclinado", "Tronco_Bajo" };
            _trunks = new Mesh[trunkNames.Length];
            for (var i = 0; i < trunkNames.Length; i++)
                _trunks[i] = AssetDatabase.LoadAssetAtPath<Mesh>($"{GeneratedMeshes}/{trunkNames[i]}.asset");
            _tuftCrown = AssetDatabase.LoadAssetAtPath<Mesh>($"{GeneratedMeshes}/Copa_Pequena.asset");
            _weepingCrown = AssetDatabase.LoadAssetAtPath<Mesh>($"{GeneratedMeshes}/Copa_Llorona.asset");
            PrepareValleyShapes();
            // C7.C: the valley's crowns are round balls of leaves; flat umbrellas stay in the magic forest.
            _leafCrowns = new[]
            {
                PlantMeshFactory.LeafCluster("Valle_CopaHojasA", 311, 90, 0.6f, 0.28f),
                PlantMeshFactory.LeafCluster("Valle_CopaHojasB", 317, 80, 0.55f, 0.26f),
            };
            // C7.C: warm, dusty asphalt (the grade lavender-tints cool greys into a violet block). Set here because the road is built after.
            _road.SetColor("_BaseColor", S.Hex("#A89A80"));
            _road.SetColor("_ShadowColor", S.Hex("#7E6C5E"));
            _line.SetColor("_BaseColor", S.Hex("#F0E6C8"));
            EditorUtility.SetDirty(_road);
            EditorUtility.SetDirty(_line);
            _molleGreens = new[]
            {
                Recolour("M2P_ArbolPiruleta", "IntroMolle1", "#4E6E2A", "#D4E07A", "#D4E07A", null, new Color(1f, 1f, 0.8f, 0.35f)),
                Recolour("M2P_ArbolPiruleta", "IntroMolle2", "#3E5E30", "#BCD47A", "#BCD47A", null, new Color(0.95f, 1f, 0.8f, 0.35f)),
            };
            _molleRed = Recolour("M2P_ArbolPiruleta", "IntroMolleRojizo", "#5A4A22", "#E8A06A", "#E8A06A", null, new Color(1f, 0.6f, 0.4f, 0.6f));
            _yellowing = Recolour("M2P_ArbolPiruleta", "IntroAmarillento", "#6A6A2A", "#E2D46A", "#C2B04A", null, new Color(1f, 0.95f, 0.7f, 0.4f));
            _dry = Recolour("M2P_ArbolPiruleta", "IntroSeco", "#6A4A2A", "#C8A06A", "#B08A5A", null, new Color(0.95f, 0.85f, 0.7f, 0.4f));

            // Colour families: each species has a few siblings (lighter, darker, warmer) so a grove is never one flat tone.
            _pineGreens = new[]
            {
                Recolour("M2P_AbetoMenta", "IntroPinoOscuro", "#10301F", "#6FBF5A", "#2E7A45", "#E2F7D2"),
                Recolour("M2P_AbetoMenta", "IntroPinoClaro", "#173F22", "#9BD86A", "#3F9A4A", "#EEFFE0"),
                Recolour("M2P_AbetoMenta", "IntroPinoAzulado", "#12322E", "#7FC79A", "#2F7A66", "#E0FFF2"),
                Recolour("M2P_AbetoMenta", "IntroPinoCalido", "#24361A", "#B4D66A", "#5E9A3A", "#F6FFD8"),
            };
            _alisoGreens = new[]
            {
                Recolour("M2P_ArbolPiruleta", "IntroAliso1", "#2C6A2E", "#B4E36A", "#B4E36A", null, new Color(0.9f, 1f, 0.75f, 0.45f)),
                Recolour("M2P_ArbolPiruleta", "IntroAliso2", "#24583A", "#8FD47A", "#8FD47A", null, new Color(0.85f, 1f, 0.85f, 0.4f)),
                Recolour("M2P_ArbolPiruleta", "IntroAliso3", "#4A6A22", "#D2E870", "#D2E870", null, new Color(1f, 1f, 0.7f, 0.45f)),
            };
            _polylepisGreens = new[]
            {
                Recolour("M2P_ArbolPiruleta", "IntroPolylepis1", "#22402A", "#6E9A5A", "#6E9A5A", null, new Color(0.8f, 0.9f, 0.7f, 0.3f)),
                Recolour("M2P_ArbolPiruleta", "IntroPolylepis2", "#2E4A24", "#8AA85E", "#8AA85E", null, new Color(0.85f, 0.95f, 0.7f, 0.3f)),
            };
            _cypressGreens = new[]
            {
                Recolour("M2P_AbetoMenta", "IntroCiprES1", "#0C2418", "#3E7A4A", "#1F5A36", "#C8E8C8"),
                Recolour("M2P_AbetoMenta", "IntroCipres2", "#102A1C", "#4E8A50", "#285E3A", "#D0ECD0"),
            };
            _pencoGreens = new[]
            {
                Recolour("M2P_AbetoMenta", "IntroPenco1", "#2E5A56", "#A6D2C0", "#5E9A8E", "#E8FFF6"),
                Recolour("M2P_AbetoMenta", "IntroPenco2", "#3A5A3E", "#B8D49A", "#6E9A5E", "#F2FFE6"),
            };
            _barks = new[]
            {
                _brownBark,
                Recolour("M2P_CortezaCoral", "IntroCortezaGris", "#4A4038", "#A89A86", "#A89A86", null, new Color(0.25f, 0.2f, 0.16f, 0.9f)),
                Recolour("M2P_CortezaCoral", "IntroCortezaOscura", "#2E2018", "#6E4E36", "#6E4E36", null, new Color(0.18f, 0.1f, 0.06f, 0.9f)),
            };
            _polylepisBark = Recolour("M2P_CortezaCoral", "IntroCortezaPapel", "#7A2E1A", "#E89A6A", "#F2B88A", null, new Color(1f, 0.85f, 0.7f, 0.9f));
            _sigse = Recolour("M2P_AbetoMenta", "IntroSigse", "#5E6A3A", "#D8DCA0", "#A8B070", "#FFFFF0");
            _plume = Recolour("M2P_AbetoMenta", "IntroPenacho", "#C8BFA0", "#FFF8E6", "#F2E8C8", "#FFFFFF");

            // Ground plants: stiff wide agave leaves; thin tall pampas blades with a feathery plume.
            _pencoMesh = PlantMeshFactory.Rosette("Intro_Penco", 97, 11, 1f, 0.2f, 0.05f, 62f, 18f, 8);
            _sigseMesh = PlantMeshFactory.Rosette("Intro_Sigse", 101, 26, 1f, 0.04f, 0.1f, 82f, 40f, 8);
            _plumeMesh = PlantMeshFactory.Rosette("Intro_Penacho", 103, 7, 0.45f, 0.09f, 0.2f, 85f, 70f, 6);
        }

        private enum Species { Pine, Aliso, Molle, Polylepis, Cypress, Eucalyptus }

        /// <summary>Species by patch (groves): polylepis up on the páramo, cypresses near the farm, pines and alders elsewhere.</summary>
        private static Species SpeciesAt(Vector3 p, Random random)
        {
            if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(Farm.x, Farm.z)) < 45f && random.NextDouble() < 0.6)
                return Species.Cypress;
            if (p.y > 6f && random.NextDouble() < 0.7)
                return Species.Polylepis;
            // C10.C: dark pine plantations on the far low slopes, Polylepis groves in the ravines; alders only now and then.
            if (DistanceToRoute(p.x, p.z) > 250f && p.y < 6f && random.NextDouble() < 0.4)
                return Species.Pine;
            if (random.NextDouble() < 0.6)
                return Species.Polylepis;
            // Pines are planted aliens here: a minority. Alders and molles are the valley's own.
            var n = Mathf.PerlinNoise(p.x * 0.018f + 40f, p.z * 0.018f + 9f) + ((float)random.NextDouble() - 0.5f) * 0.25f;
            return n < 0.6f ? Species.Aliso : n < 0.85f && _eucalyptus != null ? Species.Eucalyptus : Species.Polylepis;
        }

        /// <summary>An Andean tree on p, its species by grove, everything about it varied.</summary>
        private static Transform AndeanTree(Transform parent, Vector3 p, float height, Random random, Species? only = null)
        {
            float R() => (float)random.NextDouble();
            var yaw = R() * 360f;
            var species = only ?? SpeciesAt(p, random);
            // C10.C: open páramo: within 120 m of the road there are no trees (cypress windbreaks at the farm aside),
            // only chuquiraguas and cushion plants.
            if (species != Species.Cypress && DistanceToRoute(p.x, p.z) < 120f)
                return ParamoPlant(parent, p, R() < 0.45f ? 1.3f + R() * 0.5f : 0.5f + R() * 0.5f, random);
            // Tall, narrow eucalyptus: the valley's vertical accent.
            if (species == Species.Eucalyptus && _eucalyptus != null)
                return Eucalyptus(parent, p, height * 1.1f, random);
            // A few trees are yellowing or dry: a living valley is not one perfect green.
            var age = R();
            GameObject root;
            switch (species)
            {
                case Species.Pine:
                {
                    var shape = random.Next(_pineTrunks.Length);
                    root = S.Spawn(parent, "Pino", _pineTrunks[shape], _barks[random.Next(_barks.Length)], p, Quaternion.identity, 1f);
                    var crown = S.Spawn(root.transform, "Copa", _pineCrowns[shape], age < 0.08f ? _yellowing : _pineGreens[random.Next(_pineGreens.Length)], new Vector3(0f, PineCrownAt[shape], 0f),
                        Quaternion.Euler(0f, R() * 360f, 0f), 1f, local: true);
                    crown.transform.localScale = new Vector3(0.85f + R() * 0.35f, 0.9f + R() * 0.25f, 0.85f + R() * 0.35f);
                    break;
                }
                case Species.Cypress:
                {
                    var shape = _cypressShapes[random.Next(_cypressShapes.Length)];
                    var crown = _cypressGreens[random.Next(_cypressGreens.Length)];
                    root = Soft(parent, "Cipres", shape, _barks[2], crown, p, random);
                    height *= 1.15f;
                    break;
                }
                case Species.Molle:
                {
                    // Molle (pepper tree): short, crooked, a broad drooping umbrella of soft lobes, now and then a reddish tint.
                    var shape = _molleShapes[random.Next(_molleShapes.Length)];
                    root = Leafy(parent, "Molle", shape, _barks[random.Next(_barks.Length)], R() < 0.1f ? _yellowing : _molleGreens[random.Next(_molleGreens.Length)], p, random, 1.5f, 3);
                    height *= 0.7f;
                    break;
                }
                case Species.Polylepis:
                {
                    // Twisted, leaning red paper bark; a few small dark tufts at the ends.
                    var shape = _polylepisShapes[random.Next(_polylepisShapes.Length)];
                    root = Leafy(parent, "Polylepis", shape, _polylepisBark, _polylepisGreens[random.Next(_polylepisGreens.Length)], p, random, 0.95f, 2);
                    height *= 0.5f;
                    break;
                }
                default:
                {
                    // Aliso: a cumulus crown of overlapping lobes on a slim, stout or crooked trunk.
                    var shape = _alisoShapes[random.Next(_alisoShapes.Length)];
                    var green = age < 0.08f ? _yellowing : age < 0.13f ? _dry : _alisoGreens[random.Next(_alisoGreens.Length)];
                    root = Leafy(parent, "Aliso", shape, _barks[random.Next(_barks.Length)], green, p, random, 1.35f, 3);
                    break;
                }
            }

            // Every instance its own: height (by species range), girth, lean and turn.
            var bounds = S.MeasureBounds(root);
            var scale = bounds.size.y > 0.01f ? height / bounds.size.y : 1f;
            var girth = 0.8f + R() * 0.45f;
            root.transform.localScale = new Vector3(scale * girth, scale, scale * girth);
            root.transform.rotation = Quaternion.Euler((R() - 0.5f) * 7f, yaw, (R() - 0.5f) * 7f);
            S.Alive(root, 1.2f + R(), 0.08f + R() * 0.06f, 0.008f);
            return root.transform;
        }

        /// <summary>A soft-shaped tree: flared curved trunk plus a crown of round lobes (the crown a little different each time).</summary>
        private static GameObject Soft(Transform parent, string name, TreeShape shape, Material bark, Material leaves, Vector3 p, Random random)
        {
            var root = S.Spawn(parent, name, shape.Trunk, bark, p, Quaternion.identity, 1f);
            var crown = S.Spawn(root.transform, "Copa", shape.Crown, leaves, shape.CrownAt, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), 1f, local: true);
            var k = 0.88f + (float)random.NextDouble() * 0.28f;
            crown.transform.localScale = new Vector3(k, 0.9f + (float)random.NextDouble() * 0.22f, k);
            return root;
        }

        /// <summary>A valley tree: the shape's trunk under a few round balls of leaves (a main one and smaller ones around it).</summary>
        private static GameObject Leafy(Transform parent, string name, TreeShape shape, Material bark, Material leaves, Vector3 p, Random random, float radius, int balls)
        {
            float R() => (float)random.NextDouble();
            var root = S.Spawn(parent, name, shape.Trunk, bark, p, Quaternion.identity, 1f);
            for (var i = 0; i < balls; i++)
            {
                var r = radius * (i == 0 ? 1f : 0.6f + R() * 0.2f);
                var a = (i * 2.4f + R()) ;
                var offset = i == 0 ? Vector3.zero : new Vector3(Mathf.Cos(a), 0.15f + R() * 0.35f, Mathf.Sin(a)) * radius * 0.8f;
                var ball = S.Spawn(root.transform, "Copa", _leafCrowns[random.Next(_leafCrowns.Length)], leaves, shape.CrownAt + Vector3.up * radius * 0.7f + offset,
                    Quaternion.Euler(0f, R() * 360f, 0f), 1f, local: true);
                ball.transform.localScale = new Vector3(r, r * 0.92f, r);
            }

            return root;
        }

        /// <summary>A penco (agave) or a clump of sigse with plumes, varied in size and colour.</summary>
        private static Transform GroundPlant(Transform parent, Vector3 p, Random random)
        {
            float R() => (float)random.NextDouble();
            if (R() < 0.5f)
            {
                var size = 0.8f + R() * 1.1f;
                var penco = S.Spawn(parent, "Penco", _pencoMesh, _pencoGreens[random.Next(_pencoGreens.Length)], p, Quaternion.Euler(0f, R() * 360f, 0f), size);
                return penco.transform;
            }

            var height = 1.2f + R() * 1.4f;
            var sigse = S.Spawn(parent, "Sigse", _sigseMesh, _sigse, p, Quaternion.Euler(0f, R() * 360f, 0f), height);
            S.Alive(sigse, 4f, 0.35f, 0.02f);
            var plumes = 3 + random.Next(4);
            for (var i = 0; i < plumes; i++)
            {
                var plume = S.Spawn(sigse.transform, "Penacho", _plumeMesh, _plume, new Vector3((R() - 0.5f) * 0.3f, 0.9f + R() * 0.3f, (R() - 0.5f) * 0.3f),
                    Quaternion.Euler((R() - 0.5f) * 30f, R() * 360f, (R() - 0.5f) * 30f), 0.6f + R() * 0.4f, local: true);
                plume.name = "Penacho";
            }

            return sigse.transform;
        }
    }
}
