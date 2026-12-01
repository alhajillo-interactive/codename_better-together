// V2 editor tool: the provisional puppet of the new camper, the old man who cannot see (Docs/v2/intro-campista.md), for the
// Alturas intro until his model sheet is done. Silhouette first: a question mark. A hunched back, a long neck pushed forward,
// a tall bald egg of a head with a long droopy nose, short bowed legs and long skinny arms with big hands. His glasses are
// bottle bottoms (thick glass cylinders with rings), so his eyes swim huge behind them, and even so he sees nothing: he thinks
// the gnomes are squirrels. City tourist clothes in the camper's palette: white shirt, grey trousers hitched up to the chest
// with orange braces, white socks with sandals, orange fanny pack and an orange-brimmed visor.
// Rigid parts built with the motorhome's Kit plus one skin material, pivots at the joints so ViejitoPuppet can pose him.
// About 1.75 m tall with his hunch. Visual only.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BetterTogether.Cinematics;
using UnityEditor;
using UnityEngine;
using C = BetterTogether.EditorTools.V2.CaravanCartoonBuilder.C;
using Kit = BetterTogether.EditorTools.V2.CaravanCartoonBuilder.Kit;

namespace BetterTogether.EditorTools.V2
{
    public static class ViejitoPuppetBuilder
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/V2/Viejito_Provisional.prefab";
        private const string MeshPath = "Assets/_Project/Models/V2/Caravana/Viejito_Mallas.asset";
        private const string SkinPath = "Assets/_Project/Materials/V2/M2_PielViejito.mat";

        private const float Hip = 0.78f;
        // C2.C: 15 % bigger head so he reads from far away (shots 47-51).
        private const float HeadScale = 1.15f;

        [MenuItem("GnoMore/V2/Construir viejito provisional")]
        public static void BuildMenu() => Build();

        public static GameObject LoadOrBuild()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            return prefab != null ? prefab : Build();
        }

        public static GameObject Build()
        {
            var cloth = CaravanCartoonBuilder.SharedMaterial();
            var skin = SkinMaterial();
            var meshes = new List<Mesh>();
            var root = new GameObject("Viejito");
            try
            {
                var torso = Part(root.transform, "Torso", new Vector3(0f, Hip + 0.02f, 0f), Torso, TorsoSkin, meshes, cloth, skin);
                var head = Part(torso, "Cabeza", new Vector3(0f, 0.66f, 0.25f), Head, HeadSkin, meshes, cloth, skin);
                head.localScale = Vector3.one * HeadScale;
                var glasses = Part(head, "Lentes", new Vector3(0f, 0.17f, 0.14f), Glasses, null, meshes, cloth, skin);
                var mouth = Part(head, "Boca", new Vector3(0f, -0.012f, 0.112f), Mouth, null, meshes, cloth, skin);
                var armLeft = Part(torso, "BrazoI", new Vector3(-0.2f, 0.5f, 0.02f), Sleeve, k => ArmSkin(k, -1f), meshes, cloth, skin);
                var armRight = Part(torso, "BrazoD", new Vector3(0.2f, 0.5f, 0.02f), Sleeve, k => ArmSkin(k, 1f), meshes, cloth, skin);
                var phone = Part(armRight, "Movil", new Vector3(0f, -0.7f, 0.07f), Phone, null, meshes, cloth, skin);
                // C3.C3: the right index (middle) finger is its own part so it can twitch alone; the arm mesh skips it.
                var finger = Part(armRight, "Dedo", new Vector3(0f, -0.64f - 0.04f, 0.01f), null, Finger, meshes, cloth, skin);
                var legLeft = Part(root.transform, "PiernaI", new Vector3(-0.1f, Hip, 0f), k => Leg(k, -1f), LegSkin, meshes, cloth, skin);
                var legRight = Part(root.transform, "PiernaD", new Vector3(0.1f, Hip, 0f), k => Leg(k, 1f), LegSkin, meshes, cloth, skin);

                foreach (var side in new[] { -1f, 1f })
                {
                    var handKit = new Kit();
                    Hand(handKit, side, Vector3.zero);
                    meshes.Add(handKit.Build(side < 0f ? "Viejito_ManoI" : "Viejito_ManoD"));
                }

                if (File.Exists(MeshPath))
                    AssetDatabase.DeleteAsset(MeshPath);
                AssetDatabase.CreateAsset(meshes[0], MeshPath);
                for (var i = 1; i < meshes.Count; i++)
                    AssetDatabase.AddObjectToAsset(meshes[i], MeshPath);
                AssetDatabase.SaveAssets();

                root.AddComponent<ViejitoPuppet>().Configure(torso, head, armLeft, armRight, legLeft, legRight, glasses, mouth, phone, finger);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[Viejito] Provisional puppet built at {PrefabPath} ({meshes.Count} meshes).");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Transform Part(Transform parent, string name, Vector3 localPosition, System.Action<Kit> cloth, System.Action<Kit> skin,
            List<Mesh> meshes, Material clothMaterial, Material skinMaterial)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            if (cloth != null)
                Attach(go, name, cloth, meshes, clothMaterial);
            if (skin != null)
            {
                var child = new GameObject(name + "_Piel");
                child.transform.SetParent(go.transform, false);
                Attach(child, name + "_Piel", skin, meshes, skinMaterial);
            }

            return go.transform;
        }

        private static void Attach(GameObject go, string name, System.Action<Kit> build, List<Mesh> meshes, Material material)
        {
            var kit = new Kit();
            build(kit);
            var mesh = kit.Build("Viejito_" + name);
            meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static Material SkinMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SkinPath);
            if (material == null)
            {
                material = new Material(Shader.Find("GnoMore/LigneClaire"));
                AssetDatabase.CreateAsset(material, SkinPath);
            }

            material.shader = Shader.Find("GnoMore/LigneClaire");
            material.SetTexture("_BaseMap", null);
            material.SetColor("_BaseColor", new Color(0.96f, 0.78f, 0.66f));
            material.SetColor("_ShadowColor", new Color(0.86f, 0.58f, 0.48f));
            material.SetFloat("_GroundGradient", 0.08f);
            material.SetFloat("_MottleStrength", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------------- shapes ----------------

        /// <summary>Ellipsoid: a full sphere squashed by the kit matrix.</summary>
        private static void Blob(Kit k, Vector3 centre, Vector3 radii, int around = 16, int rings = 8, Quaternion? rotation = null)
        {
            k.M = Matrix4x4.TRS(centre, rotation ?? Quaternion.identity, radii);
            k.SphereCap(Vector3.zero, Vector3.up, 1f, 179f, around, rings);
            k.M = Matrix4x4.identity;
        }

        private static void Torso(Kit k)
        {
            // Pear: a big pot belly inside grey shorts hitched up high, a small white shirt on top, a hump behind, orange braces,
            // an orange fanny pack on a belt. Chest narrow, belly wide, so the silhouette is a pear on skinny legs.
            k.Colour = C.Steel;
            Blob(k, new Vector3(0f, 0.14f, 0.04f), new Vector3(0.26f, 0.27f, 0.25f), 18, 9);
            k.Colour = C.Graphite;
            k.Ring(new Vector3(0f, 0.09f, 0.04f), Vector3.up, 0.253f, 0.016f, 22, 4);
            k.Colour = C.Body;
            Blob(k, new Vector3(0f, 0.45f, 0f), new Vector3(0.18f, 0.15f, 0.15f));
            Blob(k, new Vector3(0f, 0.5f, -0.15f), new Vector3(0.18f, 0.2f, 0.15f));
            k.Ring(new Vector3(0f, 0.575f, 0.06f), Vector3.up, 0.075f, 0.022f, 14, 4);
            k.Colour = C.Orange;
            foreach (var x in new[] { -0.085f, 0.085f })
                k.Tube(new[] { new Vector3(x, 0.3f, 0.245f), new Vector3(x * 1.15f, 0.45f, 0.175f), new Vector3(x * 1.3f, 0.59f, 0.01f), new Vector3(x * 1.1f, 0.5f, -0.24f), new Vector3(x, 0.3f, -0.2f) }, 0.02f, 5);
            // Fanny pack: a fat orange pouch with a zip and a buckle.
            Blob(k, new Vector3(0f, 0.03f, 0.27f), new Vector3(0.14f, 0.075f, 0.065f), 12, 6, Quaternion.Euler(-8f, 0f, 0f));
            k.Colour = C.Tyre;
            k.Box(new Vector3(0f, 0.045f, 0.332f), new Vector3(0.2f, 0.01f, 0.012f), Quaternion.Euler(-8f, 0f, 0f));
            k.Colour = C.Chrome;
            k.Box(new Vector3(0f, 0.09f, 0.3f), new Vector3(0.05f, 0.04f, 0.015f), Quaternion.identity);
        }

        // A long neck pushed forward out of the shirt: half the silhouette.
        private static void TorsoSkin(Kit k) => k.Capsule(new Vector3(0f, 0.5f, 0.0f), new Vector3(0f, 0.68f, 0.25f), 0.05f, 10);

        private const float HeadY = 0.19f;

        private static void HeadSkin(Kit k)
        {
            // A big egg of a head, a long droopy bulb of a nose and enormous ears.
            Blob(k, new Vector3(0f, HeadY, 0.01f), new Vector3(0.18f, 0.24f, 0.18f), 18, 9);
            k.Capsule(new Vector3(0f, 0.14f, 0.15f), new Vector3(0f, 0.06f, 0.29f), 0.045f, 10);
            Blob(k, new Vector3(0f, 0.04f, 0.3f), new Vector3(0.062f, 0.058f, 0.06f), 10, 6);
            foreach (var x in new[] { -0.18f, 0.18f })
                Blob(k, new Vector3(x, 0.18f, -0.01f), new Vector3(0.035f, 0.095f, 0.055f), 8, 5);
        }

        private static void Head(Kit k)
        {
            // Three sad hairs on top, white tufts over the ears, a white walrus moustache, grumpy eyebrows and the tourist visor.
            k.Colour = C.Chrome;
            k.Tube(new[] { new Vector3(-0.03f, 0.42f, 0.02f), new Vector3(-0.04f, 0.5f, 0.03f), new Vector3(0.0f, 0.54f, 0.05f) }, 0.006f, 4);
            k.Tube(new[] { new Vector3(0.005f, 0.43f, 0.01f), new Vector3(0.01f, 0.5f, 0.0f), new Vector3(0.05f, 0.52f, 0.02f) }, 0.006f, 4);
            k.Tube(new[] { new Vector3(0.035f, 0.42f, -0.01f), new Vector3(0.07f, 0.47f, -0.02f), new Vector3(0.09f, 0.46f, 0.01f) }, 0.006f, 4);
            // C3.C4: the ear tufts were one flat 8-sided blob that read as a grey octagonal stain on the scalp from above. Now three
            // round puffs per side (smooth, 14 segments) that stick out sideways like cotton, so they read as hair, not as a mark.
            k.Colour = C.Body;
            foreach (var x in new[] { -1f, 1f })
                for (var t = 0; t < 3; t++)
                    Blob(k, new Vector3(x * (0.185f + 0.012f * t), 0.255f - 0.04f * t, -0.075f - 0.01f * t), new Vector3(0.034f + 0.006f * t, 0.036f + 0.006f * t, 0.04f + 0.008f * t), 14, 7);
            foreach (var x in new[] { -0.05f, 0.05f })
                Blob(k, new Vector3(x, 0.015f, 0.155f), new Vector3(0.06f, 0.025f, 0.04f), 10, 5, Quaternion.Euler(0f, 0f, x > 0f ? 18f : -18f));
            foreach (var x in new[] { -0.085f, 0.085f })
                k.Box(new Vector3(x, 0.295f, 0.168f), new Vector3(0.11f, 0.026f, 0.03f), Quaternion.Euler(0f, 0f, x > 0f ? 16f : -16f));
            k.Colour = C.Body;
            k.Ring(new Vector3(0f, 0.36f, 0.01f), Vector3.up, 0.15f, 0.026f, 20, 4);
            k.Colour = C.Orange;
            // Raised and tilted up, short: from a high lens it must not hide the glasses (dolly zoom of shot 28).
            k.Box(new Vector3(0f, 0.385f, 0.19f), new Vector3(0.32f, 0.016f, 0.13f), Quaternion.Euler(-14f, 0f, 0f));
        }

        private static void Glasses(Kit k)
        {
            // Bottle bottoms, half his face: fat glass cylinders with rings on their faces and the eyes swimming huge behind them.
            const float radius = 0.088f;
            const float depth = 0.09f;
            const float s = radius / 0.068f;
            const float gap = 0.095f;
            foreach (var x in new[] { -gap, gap })
            {
                k.Colour = C.Reflection;
                k.Tube(new[] { new Vector3(x, 0f, 0f), new Vector3(x, 0f, depth) }, radius, 18);
                k.Colour = C.Body;
                k.Decal(null, new Vector3(x, 0f, depth + 0.002f), Vector3.right, Vector3.up, Vector3.forward, radius * 1.85f, radius * 1.85f, 2f, 0.001f);
                k.Colour = C.Tyre;
                k.Decal(null, new Vector3(x * 0.9f, -0.006f, depth + 0.005f), Vector3.right, Vector3.up, Vector3.forward, 0.05f * s, 0.056f * s, 2f, 0.001f);
                k.Colour = C.Led;
                k.Decal(null, new Vector3(x * 0.9f + 0.014f, 0.014f, depth + 0.007f), Vector3.right, Vector3.up, Vector3.forward, 0.026f * s, 0.026f * s, 2f, 0.001f);
                // Big white glint on the upper left of the glass, plus a small one: the lenses must sparkle from afar.
                k.Decal(null, new Vector3(x - 0.03f, 0.04f, depth + 0.011f), Vector3.right, Vector3.up, Vector3.forward, 0.04f, 0.022f, 2f, 0.001f);
                k.Colour = C.Chrome;
                k.Ring(new Vector3(x, 0f, depth + 0.009f), Vector3.forward, radius * 0.72f, 0.004f, 20, 3);
                k.Ring(new Vector3(x, 0f, depth + 0.009f), Vector3.forward, radius * 0.45f, 0.004f, 16, 3);
                k.Colour = C.Graphite;
                k.Ring(new Vector3(x, 0f, depth), Vector3.forward, radius, 0.028f, 22, 6);
                k.Ring(new Vector3(x, 0f, 0f), Vector3.forward, radius, 0.028f, 22, 6);
                k.Tube(new[] { new Vector3(x * 1.7f, 0.005f, 0.01f), new Vector3(x * 1.85f, 0f, -0.16f) }, 0.009f, 5);
            }

            k.Colour = C.Graphite;
            k.Tube(new[] { new Vector3(-gap + radius * 0.8f, 0.014f, 0.02f), new Vector3(gap - radius * 0.8f, 0.014f, 0.02f) }, 0.013f, 5);
        }

        private static void Mouth(Kit k)
        {
            k.Colour = C.Soot;
            k.Decal(null, Vector3.zero, Vector3.right, Vector3.up, Vector3.forward, 0.085f, 0.05f, 2.2f, 0.004f);
            k.Colour = C.Tail;
            k.Decal(null, new Vector3(0f, -0.008f, 0.002f), Vector3.right, Vector3.up, Vector3.forward, 0.045f, 0.018f, 2.2f, 0.004f);
        }

        private static void Sleeve(Kit k)
        {
            k.Colour = C.Body;
            Blob(k, new Vector3(0f, -0.06f, 0f), new Vector3(0.065f, 0.105f, 0.07f), 10, 5);
            // Smart watch on the wrist: orange strap, graphite case, a cold white screen.
            k.Colour = C.Orange;
            k.Ring(new Vector3(0f, -0.53f, 0.01f), Vector3.up, 0.04f, 0.014f, 12, 4);
            k.Colour = C.Graphite;
            k.Box(new Vector3(0f, -0.53f, 0.052f), new Vector3(0.06f, 0.05f, 0.02f), Quaternion.identity);
            k.Colour = C.Led;
            k.Box(new Vector3(0f, -0.53f, 0.064f), new Vector3(0.046f, 0.036f, 0.006f), Quaternion.identity);
        }

        private static void ArmSkin(Kit k, float side)
        {
            // Long skinny arms and big cartoon hands: a fat palm, three fat fingers fanned out and a thumb (four digits).
            k.Capsule(new Vector3(0f, -0.1f, 0f), new Vector3(0f, -0.58f, 0.01f), 0.032f, 8);
            Hand(k, side, new Vector3(0f, -0.64f, 0.01f), side > 0f);
        }

        /// <summary>The big cartoon hand (palm, three fat fingers, thumb), centred on <paramref name="c"/>. Shared with the map hands.</summary>
        private static void Hand(Kit k, float side, Vector3 c, bool skipMiddle = false)
        {
            Blob(k, c, new Vector3(0.07f, 0.075f, 0.05f), 10, 5);
            foreach (var (x, len) in new[] { (-0.04f, 0.12f), (0f, 0.135f), (0.04f, 0.12f) })
            {
                if (skipMiddle && x == 0f)
                    continue;
                k.Capsule(c + new Vector3(x, -0.04f, 0f), c + new Vector3(x * 1.8f, -0.04f - len, 0f), 0.022f, 7);
            }

            k.Capsule(c + new Vector3(-side * 0.05f, 0.02f, 0f), c + new Vector3(-side * 0.115f, -0.06f, 0.01f), 0.024f, 7);
        }

        /// <summary>A loose copy of his hand (skin material, origin at the palm) for props that show his hands: the map in shot 8.</summary>
        public static GameObject HandProp(Transform parent, string name, float side)
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>().FirstOrDefault(m => m.name == (side < 0f ? "Viejito_ManoI" : "Viejito_ManoD"));
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = SkinMaterial();
            return go;
        }

        /// <summary>The middle finger of the right hand as a separate part, pivot at its knuckle (relative to the palm centre).</summary>
        private static void Finger(Kit k) => k.Capsule(Vector3.zero, new Vector3(0f, -0.135f, 0f), 0.022f, 7);

        private static void Leg(Kit k, float side)
        {
            // Bermuda shorts, thin shins, long white socks with an orange band, huge dark sandals worn over them.
            k.Colour = C.Steel;
            k.Capsule(new Vector3(0f, -0.02f, 0f), new Vector3(side * 0.035f, -0.36f, 0.01f), 0.08f, 10);
            k.Colour = C.Body;
            k.Capsule(new Vector3(side * 0.03f, -0.52f, 0.01f), new Vector3(side * 0.01f, -0.71f, 0.01f), 0.045f, 10);
            k.Colour = C.Orange;
            k.Ring(new Vector3(side * 0.028f, -0.53f, 0.01f), Vector3.up, 0.046f, 0.01f, 12, 4);
            k.Colour = C.Body;
            Blob(k, new Vector3(0f, -0.735f, 0.1f), new Vector3(0.06f, 0.035f, 0.14f), 10, 5);
            // Sandal: a fat rounded sole (not a plank) with two chunky velcro straps over the sock; toes of the sock peek out.
            k.Colour = C.Rubber;
            Blob(k, new Vector3(0f, -0.775f, 0.1f), new Vector3(0.075f, 0.03f, 0.18f), 12, 6);
            k.Colour = C.Graphite;
            foreach (var z in new[] { 0.04f, 0.14f })
                k.Ring(new Vector3(0f, -0.745f, z), Vector3.forward, 0.065f, 0.016f, 12, 4);
        }

        private static void LegSkin(Kit k)
        {
            k.Capsule(new Vector3(0.0f, -0.34f, 0.01f), new Vector3(0f, -0.56f, 0.01f), 0.034f, 8);
        }

        private static void Phone(Kit k)
        {
            // Screen on local +Y: when the arm points forward, the screen faces him.
            // Oversized (an old man's phone with huge buttons) so it reads at a distance; the lit screen faces him.
            k.Colour = C.Orange;
            k.Box(Vector3.zero, new Vector3(0.15f, 0.024f, 0.26f), Quaternion.identity);
            k.Colour = C.Led;
            k.Box(new Vector3(0f, 0.013f, 0.02f), new Vector3(0.13f, 0.004f, 0.19f), Quaternion.identity);
            k.Colour = C.Tint;
            k.Box(new Vector3(0f, -0.013f, 0.07f), new Vector3(0.04f, 0.004f, 0.04f), Quaternion.identity);
        }
    }
}
