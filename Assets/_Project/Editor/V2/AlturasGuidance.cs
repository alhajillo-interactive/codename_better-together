// V2 editor tool: guiding the player in the heights level. Everything was equally saturated, so nothing stood out. Three layers:
// 1. Colour hierarchy: unreachable forest is calmed (less saturation, a touch lighter, toward the fog), so the clearing and its
//    props are the most vivid things on screen.
// 2. Beacons on the 8 prank spots: a warm glowing icon that bobs, a breathing ground ring and a soft light beam visible over the
//    forest. Warm gold is reserved for objectives: nothing else in the level uses it.
// 3. Wayfinding: glowing lantern mushrooms along the worn paths toward the prank areas, and a mint ring around every helper the
//    gnomes can use (puffballs, geysers, see-saw), so "you can use this" reads at a glance.
using System.Collections.Generic;
using System.IO;
using BetterTogether.Environment;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class AlturasDressing
    {
        private const string BeamTexturePath = "Assets/_Project/Materials/V2/T_Haz.png";
        private static Material _beamMaterial, _ringMaterial, _helperRingMaterial, _beaconIcon;
        private static Mesh _diamond;
        private static readonly Dictionary<Material, Material> _calm = new();

        // ---------------- 1. colour hierarchy ----------------

        /// <summary>Calmer copy of a decoration material for the far forest: 30% less saturation and a little lighter.</summary>
        private static Material Calm(Material source)
        {
            if (source == null || !source.HasProperty("_RootColor") && !source.HasProperty("_BaseColor"))
                return source;
            if (_calm.TryGetValue(source, out var calm) && calm != null)
                return calm;

            var path = $"{VariantFolder}/Calma_{source.name}.mat";
            calm = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (calm == null)
            {
                calm = new Material(source);
                AssetDatabase.CreateAsset(calm, path);
            }

            calm.CopyPropertiesFromMaterial(source);
            calm.shaderKeywords = source.shaderKeywords;
            foreach (var property in ColourProperties)
            {
                if (!calm.HasProperty(property))
                    continue;
                var colour = calm.GetColor(property);
                Color.RGBToHSV(colour, out var h, out var s, out var v);
                var calmer = Color.HSVToRGB(h, s * 0.7f, Mathf.Lerp(v, 1f, 0.12f), true);
                calmer.a = colour.a;
                calm.SetColor(property, calmer);
            }

            // Far plants do not glow: glow is for things that matter.
            if (calm.HasProperty("_GlowColor"))
                calm.SetColor("_GlowColor", Color.black);
            EditorUtility.SetDirty(calm);
            _calm[source] = calm;
            return calm;
        }

        // ---------------- 2. prank beacons ----------------

        private static void Guidance(Transform dressed)
        {
            var guide = new GameObject("Guia").transform;
            guide.SetParent(dressed);

            for (var n = 1; n <= 8; n++)
            {
                var marker = Find($"Travesura_{n}");
                if (marker != null)
                    Beacon(guide, marker.position, n);
            }

            HelperRings(guide);
            Breadcrumbs(guide);
        }

        private static void Beacon(Transform parent, Vector3 spot, int number)
        {
            var root = new GameObject($"Baliza_{number}").transform;
            root.SetParent(parent);
            root.position = spot;

            // Icon: a gold diamond floating 0.5 m above the spot, big enough to read across the clearing.
            var icon = S.Spawn(root, "Icono", _diamond, _beaconIcon, Vector3.up * 0.6f, Quaternion.identity, 0.4f, local: true);
            icon.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Ring on the floor under the spot (or on the surface the spot is on).
            var floor = new Vector3(spot.x, Mathf.Max(0.02f, spot.y - 0.12f), spot.z);
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Anillo";
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(root);
            ring.transform.position = floor;
            ring.transform.localScale = new Vector3(1.4f, 0.005f, 1.4f);
            ring.GetComponent<MeshRenderer>().sharedMaterial = _ringMaterial;
            ring.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Beam: a soft column fading upward, so high spots and spots behind the caravan show over everything.
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "Haz";
            Object.DestroyImmediate(beam.GetComponent<Collider>());
            beam.transform.SetParent(root);
            beam.transform.position = spot + Vector3.up * 3.2f;
            beam.transform.localScale = new Vector3(0.5f, 3.2f, 0.5f);
            beam.GetComponent<MeshRenderer>().sharedMaterial = _beamMaterial;
            beam.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Sparks drifting up the beam.
            S.Particles(root, "Chispas", Vector3.zero, "#FFE45C", "#FFB84D", new Vector2(0.05f, 0.1f), new Vector2(0.5f, 1.1f),
                new Vector2(1.2f, 2.2f), -0.05f, 6f, ParticleSystemShapeType.Circle, 0.35f, 0f, Vector3.one, 0.2f, 30, additive: true);

            root.gameObject.AddComponent<PrankBeacon>().Configure(icon.transform, ring.transform, beam);
        }

        // ---------------- 3. wayfinding ----------------

        // A mint ring at the foot of every gnome helper, so "usable" reads at a glance and differs from the gold objectives.
        private static void HelperRings(Transform parent)
        {
            foreach (var (name, radius) in new[] { ("Bejin", 1.1f), ("BejinEsporas", 1.0f), ("JarraGeiser", 0.75f), ("Balancin", 1.6f) })
            {
                for (var i = 0; ; i++)
                {
                    var helper = Find(name, i);
                    if (helper == null)
                        break;
                    var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    ring.name = "AnilloAyuda";
                    Object.DestroyImmediate(ring.GetComponent<Collider>());
                    ring.transform.SetParent(parent);
                    ring.transform.position = new Vector3(helper.position.x, 0.02f, helper.position.z);
                    ring.transform.localScale = new Vector3(radius * 2f, 0.004f, radius * 2f);
                    ring.GetComponent<MeshRenderer>().sharedMaterial = _helperRingMaterial;
                    ring.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        // Small glowing lanterns along the paths, every ~2 m on alternating sides: at dusk they draw the routes.
        private static void Breadcrumbs(Transform parent)
        {
            var crumbs = new GameObject("Migas").transform;
            crumbs.SetParent(parent);
            var side = 1f;
            foreach (var path in Paths)
            {
                for (var i = 0; i < path.Length - 1; i++)
                {
                    var a = path[i];
                    var b = path[i + 1];
                    var dir = (b - a).normalized;
                    var normal = new Vector2(-dir.y, dir.x);
                    var steps = Mathf.Max(1, Mathf.FloorToInt(Vector2.Distance(a, b) / 2f));
                    for (var s = 0; s < steps; s++)
                    {
                        var p = Vector2.Lerp(a, b, (s + 0.5f) / steps) + normal * side * 0.95f;
                        side = -side;
                        if (Blocked(p) && PathDistance(p) > 1.2f)
                            continue;
                        var height = 0.22f + Noise(new Vector3(p.x, 0f, p.y), 0.9f) * 0.12f;
                        var lantern = new GameObject("Miga");
                        lantern.transform.SetParent(crumbs);
                        lantern.transform.position = new Vector3(p.x, 0f, p.y);
                        var stem = S.Spawn(lantern.transform, "Pie", S._lanternStemMesh, S._lanternStem, Vector3.zero, Quaternion.identity, 1f, local: true);
                        stem.transform.localScale = new Vector3(0.6f, height, 0.6f);
                        S.Spawn(lantern.transform, "Sombrero", S._lanternCapMesh, S._lanternCap, new Vector3(0f, height - 0.02f, 0f), Quaternion.identity, 0.45f, local: true);
                    }
                }
            }
        }

        // ---------------- assets ----------------

        private static void PrepareGuidanceAssets()
        {
            _calm.Clear();
            var additive = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Feel/FeelAdd.mat");

            // Vertical alpha gradient for the beam: bright at the foot, gone at the top.
            var texture = new Texture2D(4, 64, TextureFormat.RGBA32, false);
            for (var y = 0; y < 64; y++)
            {
                var t = y / 63f;
                var alpha = Mathf.Pow(1f - t, 1.6f) * Mathf.SmoothStep(0f, 1f, t * 12f);
                for (var x = 0; x < 4; x++)
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }

            texture.Apply();
            File.WriteAllBytes(BeamTexturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(BeamTexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(BeamTexturePath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();

            _beamMaterial = Additive("M2_Haz", additive, new Color(1f, 0.55f, 0.08f, 0.9f), AssetDatabase.LoadAssetAtPath<Texture2D>(BeamTexturePath));
            _ringMaterial = Additive("M2_AnilloTravesura", additive, new Color(1f, 0.55f, 0.1f, 0.85f), null);
            _helperRingMaterial = Additive("M2_AnilloAyuda", additive, new Color(0.35f, 1f, 0.8f, 0.35f), null);

            // Gold, glowing icon: the only warm gold in the level.
            _beaconIcon = Mat("Baliza", "#FF5A1A", "#FFB81F", new Color(0f, 0f, 0f, 0f));
            _beaconIcon.SetColor("_GlowColor", new Color(1.4f, 0.5f, 0.05f));
            _beaconIcon.SetFloat("_GlowStart", -1f);
            _beaconIcon.SetFloat("_GlowBackOnly", 0f);
            _beaconIcon.SetFloat("_GlowPulse", 3f);
            _beaconIcon.SetColor("_SpotColor", new Color(0f, 0f, 0f, 0f));
            _beaconIcon.DisableKeyword("_LEAFLETS");

            // Octahedron: reads as a "quest marker" from any side.
            var b = new MeshBuilder();
            var top = b.Add(Vector3.up, new Vector2(0f, 1f), Color.white);
            var bottom = b.Add(Vector3.down, new Vector2(0f, 0f), Color.white);
            var ring = new int[4];
            for (var i = 0; i < 4; i++)
            {
                var a = i * Mathf.PI / 2f;
                ring[i] = b.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.6f, new Vector2(1f, 0.5f), Color.white);
            }

            for (var i = 0; i < 4; i++)
            {
                b.Tri(top, ring[(i + 1) % 4], ring[i]);
                b.Tri(bottom, ring[i], ring[(i + 1) % 4]);
            }

            _diamond = PlantMeshFactory.Save(b.ToMesh("IconoBaliza"));
        }

        private static Material Additive(string name, Material source, Color colour, Texture2D texture)
        {
            var path = $"Assets/_Project/Materials/V2/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }

            material.CopyPropertiesFromMaterial(source);
            material.shaderKeywords = source.shaderKeywords;
            material.SetColor("_BaseColor", colour);
            if (texture != null)
                material.SetTexture("_BaseMap", texture);
            material.renderQueue = 3000;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
