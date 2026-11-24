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

        // ---------------- 2. diegetic guidance ----------------

        private static void Guidance(Transform dressed)
        {
            var guide = new GameObject("Guia").transform;
            guide.SetParent(dressed);
            CamperBelongings(dressed);
            Accomplice(guide, dressed);
            WornGround(guide);
            GnomeTraces(guide);
            Breadcrumbs(guide);
        }

        // Everything the camper owns wears his orange, and nothing else in the level does: orange is his, go mess with it.
        private static readonly string[] Belongings =
            { "BanderinAntena", "bucket", "Camisa", "Calcetin", "GorroCampista", "Bota", "Salchicha", "Cuenco", "SM_Lantern", "SM_Backpack", "SM_Cooler" };

        private static void CamperBelongings(Transform dressed)
        {
            var path = "Assets/_Project/Materials/V2/M2_PertenenciaCampista.mat";
            var orange = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (orange == null)
            {
                orange = new Material(S._coral);
                AssetDatabase.CreateAsset(orange, path);
            }

            orange.CopyPropertiesFromMaterial(S._coral);
            orange.SetColor("_BaseColor", Hex("#FF7A1A"));
            orange.SetColor("_ShadowColor", Hex("#B8402E"));
            orange.SetFloat("_MottleStrength", 0.1f);
            EditorUtility.SetDirty(orange);
            foreach (var renderer in dressed.GetComponentsInChildren<MeshRenderer>(true))
            {
                var root = renderer.transform;
                var owned = false;
                while (root != null && root != dressed)
                {
                    if (System.Array.IndexOf(Belongings, root.name) >= 0)
                    {
                        owned = true;
                        break;
                    }

                    root = root.parent;
                }

                if (!owned)
                    continue;
                var materials = renderer.sharedMaterials;
                for (var m = 0; m < materials.Length; m++)
                    materials[m] = orange;
                renderer.sharedMaterials = materials;
            }
        }

        // The forest points at the current prank: flowers lean to it, idle flytraps look at it, fireflies swarm it and a
        // sunbeam falls through the canopy on it (PrankFocus, at runtime).
        private static void Accomplice(Transform guide, Transform dressed)
        {
            var spots = new List<Transform>();
            for (var n = 1; n <= 8; n++)
            {
                var marker = Find($"Travesura_{n}");
                if (marker != null)
                    spots.Add(marker);
            }

            var swarm = S.Particles(guide, "EnjambreTravesura", Vector3.zero, "#FFF3A0", "#C8FF8A", new Vector2(0.06f, 0.12f), new Vector2(0.2f, 0.6f),
                new Vector2(2.5f, 4f), -0.02f, 22f, ParticleSystemShapeType.Sphere, 0.7f, 0f, Vector3.one, 1.1f, 90, up: false, additive: true);
            var orbit = swarm.velocityOverLifetime;
            orbit.enabled = true;
            orbit.space = ParticleSystemSimulationSpace.Local;
            // All orbital curves must share one mode (Unity errors otherwise): two constants on every axis.
            orbit.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            orbit.orbitalY = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            orbit.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            orbit.radial = new ParticleSystem.MinMaxCurve(-0.1f, -0.1f);

            // Sunbeam: two crossed soft quads leaning along the sun, as light through a gap in the leaves would.
            var beam = new GameObject("RayoDeSol").transform;
            beam.SetParent(guide);
            var sun = RenderSettings.sun != null ? RenderSettings.sun.transform.forward : new Vector3(0.4f, -0.8f, 0.4f);
            for (var k = 0; k < 2; k++)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Rayo";
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(beam, false);
                quad.transform.localPosition = -sun.normalized * 4.5f;
                var across = Quaternion.AngleAxis(k * 90f, -sun) * Vector3.Cross(-sun, Vector3.right).normalized;
                quad.transform.rotation = Quaternion.LookRotation(across, -sun);
                quad.transform.localScale = new Vector3(1.6f, 9f, 1f);
                var renderer = quad.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = _beamMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            var flowers = new List<Transform>();
            foreach (var t in dressed.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("SM_Flowers") && t.parent != null && !t.parent.name.StartsWith("SM_Flowers"))
                    flowers.Add(t);

            var focus = guide.gameObject.AddComponent<PrankFocus>();
            // The look-dev scene cycles the pranks so the guidance can be seen; the match scene waits for a prank director.
            focus.Configure(spots.ToArray(), swarm.transform, beam, flowers.ToArray(), _network ? 0f : 20f);
        }

        // Where gnomes use a helper the moss is worn: patches of trodden earth instead of a glowing marker.
        private static void WornGround(Transform parent)
        {
            foreach (var (name, radius) in new[] { ("Bejin", 1.2f), ("BejinEsporas", 1.1f), ("JarraGeiser", 0.85f), ("Balancin", 1.7f) })
            {
                for (var i = 0; ; i++)
                {
                    var helper = Find(name, i);
                    if (helper == null)
                        break;
                    for (var k = 0; k < 5; k++)
                    {
                        var angle = k * 1.26f + i;
                        var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius * 0.35f;
                        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        disc.name = "Pisado";
                        Object.DestroyImmediate(disc.GetComponent<Collider>());
                        disc.transform.SetParent(parent);
                        disc.transform.position = new Vector3(helper.position.x, 0.006f + k * 0.0005f, helper.position.z) + offset;
                        disc.transform.localScale = new Vector3(radius * 1.3f, 0.002f, radius * 1.1f);
                        disc.transform.rotation = Quaternion.Euler(0f, k * 47f, 0f);
                        disc.GetComponent<MeshRenderer>().sharedMaterial = S._soil;
                        disc.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }
        }

        // Tiny gnome footprints where veterans climbed: to the cooler and table, the see-saw run-up, the pitcher geysers.
        private static void GnomeTraces(Transform parent)
        {
            var traces = new GameObject("RastrosGnomo").transform;
            traces.SetParent(parent);
            void Trail(Vector3 from, Vector3 to)
            {
                var steps = Mathf.Max(2, Mathf.FloorToInt(Vector3.Distance(from, to) / 0.16f));
                var dir = (to - from).normalized;
                var side = Vector3.Cross(Vector3.up, dir);
                for (var i = 0; i < steps; i++)
                {
                    var p = Vector3.Lerp(from, to, i / (float)steps) + side * (i % 2 == 0 ? 0.05f : -0.05f);
                    var print = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    print.name = "Huella";
                    Object.DestroyImmediate(print.GetComponent<Collider>());
                    print.transform.SetParent(traces);
                    print.transform.SetPositionAndRotation(new Vector3(p.x, 0.012f, p.z), Quaternion.LookRotation(dir));
                    print.transform.localScale = new Vector3(0.045f, 0.006f, 0.08f);
                    print.GetComponent<MeshRenderer>().sharedMaterial = S._aubergine;
                    print.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            var cooler = Find("Hielera");
            if (cooler != null)
                Trail(new Vector3(-4.2f, 0f, -0.6f), new Vector3(cooler.position.x - 0.2f, 0f, cooler.position.z - 0.35f));
            Trail(new Vector3(2.6f, 0f, -2.6f), new Vector3(3.6f, 0f, -3.9f));
            Trail(new Vector3(-8.2f, 0f, 5.6f), new Vector3(-6.9f, 0f, 7.2f));
            Trail(new Vector3(7.2f, 0f, 0.4f), new Vector3(9.5f, 0f, 1.7f));
        }

        // ---------------- 3. wayfinding ----------------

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

            _beamMaterial = Additive("M2_Haz", additive, new Color(1f, 0.88f, 0.62f, 0.4f), AssetDatabase.LoadAssetAtPath<Texture2D>(BeamTexturePath));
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
