// Props and measurements added by the QA pass of the intro (Docs/v2/qa-intro-campista.md): readable gnome faces (eyes, ears,
// a sign per gnome), the acorn sitting on the real hat tip, a hubcap that reads as one, the monster silhouette cut from the old
// man's own shape, the anti-raccoon sticker, the flying fluffy dice, the suspension springs, the wrapped map and its cape.
// Everything is placed from a measured reference (a renderer's vertices or bounds, a puppet bone), never from a guessed height.
using BetterTogether.Cinematics;
using BetterTogether.Cinematics.Intro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        /// <summary>Gnome face rigs, per gnome: both eyes open, the left eye open (the right one shut), both shut, and the pivot
        /// that holds the eyes (squashed to squint).</summary>
        private static readonly GameObject[] _gnomeEyesOpen = new GameObject[3], _gnomeEyesShut = new GameObject[3], _gnomeWink = new GameObject[3];
        private static readonly Transform[] _gnomeEyes = new Transform[3], _gnomeEars = new Transform[3];
        /// <summary>Per gnome, the hat's tip on its own pivot (the gnome's eyebrow: it perks up, droops, curls and lags behind a
        /// turn). Rotate it with <c>Turn</c>; the sleeper's pompom and bump ride on it.</summary>
        private static readonly Transform[] _gnomeHat = new Transform[3];
        private static Transform _bump;
        /// <summary>Hat tip of a gnome in its pivot's space (measured from the hat mesh).</summary>
        private static Vector3 _hatTip = new(0f, 0.55f, 0f);
        private static Transform _sleepBubble, _raccoonMask, _flyingDice, _mapWrap, _rabbitHead, _rabbitCape, _angerVein, _realEyes;
        private static ViejitoPuppet _silhouettePuppet;

        // ---------- Gnomes ----------

        /// <summary>
        /// Highest vertex of the gnome's hat (the rose cone) in the gnome pivot's space, and the centres of the two goggle lenses
        /// (the sky-blue submesh). Falls back to the head's bounds when a mesh cannot be read.
        /// </summary>
        private static (Vector3 tip, Vector3 lensL, Vector3 lensR, Vector3 head) MeasureGnome(Transform pivot)
        {
            var tip = new Vector3(0f, float.MinValue, 0f);
            Vector3 left = default, right = default, head = new(0f, 0.31f, 0.06f);
            int nl = 0, nr = 0;
            var frontZ = float.MinValue;
            foreach (var filter in pivot.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (mesh == null || renderer == null)
                    continue;
                var materials = renderer.sharedMaterials;
                var vertices = mesh.vertices;
                for (var sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
                {
                    var name = materials[sub] != null ? materials[sub].name : string.Empty;
                    var hat = name.Contains("Rose");
                    var lens = name.Contains("Sky");
                    var skin = name.Contains("Skin") && filter.name.StartsWith("Cube");
                    if (!hat && !lens && !skin)
                        continue;
                    foreach (var index in mesh.GetIndices(sub))
                    {
                        var p = pivot.InverseTransformPoint(filter.transform.TransformPoint(vertices[index]));
                        if (hat && p.y > tip.y)
                            tip = p;
                        if (lens)
                        {
                            if (p.x < 0f) { left += p; nl++; }
                            else { right += p; nr++; }
                            frontZ = Mathf.Max(frontZ, p.z);
                        }

                        if (skin)
                            head = p.z > head.z ? new Vector3(0f, head.y, p.z) : head;
                    }
                }
            }

            if (tip.y < -1f)
                tip = new Vector3(0f, 0.55f, 0f);
            if (nl == 0 || nr == 0)
            {
                left = new Vector3(-0.06f, 0.3f, 0.13f);
                right = new Vector3(0.06f, 0.3f, 0.13f);
            }
            else
            {
                left /= nl;
                right /= nr;
                left.z = right.z = frontZ;
            }

            return (tip, left, right, head);
        }

        /// <summary>
        /// Cuts the top of the gnome's hat (the highest vertices of the skinned model, baked) into its own mesh on a pivot
        /// ("PuntaGorro"), so the tip can move like an eyebrow. The base mesh loses those triangles; both overlap by a band so a
        /// rotation never opens a crack. Returns the hat's material (null when the model could not be cut).
        /// </summary>
        private static Material SplitHatTip(int i)
        {
            const float tipLength = 0.1f, overlap = 0.03f;
            var pivot = _gnomes[i];
            var baked = new Mesh();
            SkinnedMeshRenderer hatSkin = null;
            var hatIndex = -1;
            var top = float.MinValue;
            var topPoint = Vector3.zero;
            foreach (var skin in pivot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.sharedMesh == null)
                    continue;
                skin.BakeMesh(baked, true);
                var vertices = baked.vertices;
                for (var v = 0; v < vertices.Length; v++)
                {
                    var p = pivot.InverseTransformPoint(skin.transform.TransformPoint(vertices[v]));
                    if (p.y > top)
                    {
                        top = p.y;
                        topPoint = p;
                        hatSkin = skin;
                        hatIndex = v;
                    }
                }
            }

            if (hatSkin == null)
            {
                Object.DestroyImmediate(baked);
                return null;
            }

            var source = hatSkin.sharedMesh;
            var hatSub = -1;
            for (var sub = 0; sub < source.subMeshCount && hatSub < 0; sub++)
                if (System.Array.IndexOf(source.GetIndices(sub), hatIndex) >= 0)
                    hatSub = sub;
            hatSkin.BakeMesh(baked, true);
            var verts = baked.vertices;
            var normals = baked.normals;
            var uvs = baked.uv;
            var colours = source.colors;
            var tipColours = new System.Collections.Generic.List<Color>();
            var world = new Vector3[verts.Length];
            for (var v = 0; v < verts.Length; v++)
                world[v] = pivot.InverseTransformPoint(hatSkin.transform.TransformPoint(verts[v]));
            var cut = top - tipLength;
            var triangles = source.GetTriangles(hatSub);
            var baseTriangles = new System.Collections.Generic.List<int>();
            var tipTriangles = new System.Collections.Generic.List<int>();
            for (var t = 0; t < triangles.Length; t += 3)
            {
                var y = (world[triangles[t]].y + world[triangles[t + 1]].y + world[triangles[t + 2]].y) / 3f;
                if (y <= cut + overlap)
                    baseTriangles.AddRange(new[] { triangles[t], triangles[t + 1], triangles[t + 2] });
                if (y > cut)
                    tipTriangles.AddRange(new[] { triangles[t], triangles[t + 1], triangles[t + 2] });
            }

            Debug.Log($"{LogPrefix} Gnome {i + 1} hat: top y={top:F3}, {tipTriangles.Count / 3} tip triangles of {triangles.Length / 3} (submesh {hatSub} of {hatSkin.name}).");
            if (tipTriangles.Count == 0 || baseTriangles.Count == 0)
            {
                Object.DestroyImmediate(baked);
                return null;
            }

            var centre = Vector3.zero;
            var count = 0;
            foreach (var index in tipTriangles)
                if (world[index].y < cut + 0.02f)
                {
                    centre += world[index];
                    count++;
                }

            centre = count > 0 ? centre / count : topPoint;
            centre.y = cut + overlap * 0.5f;

            var remap = new System.Collections.Generic.Dictionary<int, int>();
            var tipVertices = new System.Collections.Generic.List<Vector3>();
            var tipNormals = new System.Collections.Generic.List<Vector3>();
            var tipUvs = new System.Collections.Generic.List<Vector2>();
            var tipIndices = new int[tipTriangles.Count];
            for (var k = 0; k < tipTriangles.Count; k++)
            {
                var old = tipTriangles[k];
                if (!remap.TryGetValue(old, out var index))
                {
                    index = tipVertices.Count;
                    remap[old] = index;
                    tipVertices.Add(world[old] - centre);
                    tipNormals.Add(pivot.InverseTransformDirection(hatSkin.transform.TransformDirection(normals[old])).normalized);
                    tipUvs.Add(uvs.Length > old ? uvs[old] : Vector2.zero);
                    if (colours.Length > old)
                        tipColours.Add(colours[old]);
                }

                tipIndices[k] = index;
            }

            // A mirrored root flips the winding of the baked triangles: compare the face normals with the vertex normals.
            var disagree = 0;
            for (var k = 0; k < tipIndices.Length; k += 3)
            {
                var face = Vector3.Cross(tipVertices[tipIndices[k + 1]] - tipVertices[tipIndices[k]], tipVertices[tipIndices[k + 2]] - tipVertices[tipIndices[k]]);
                if (Vector3.Dot(face, tipNormals[tipIndices[k]] + tipNormals[tipIndices[k + 1]] + tipNormals[tipIndices[k + 2]]) < 0f)
                    disagree++;
            }

            if (disagree * 2 > tipIndices.Length / 3)
                for (var k = 0; k < tipIndices.Length; k += 3)
                    (tipIndices[k + 1], tipIndices[k + 2]) = (tipIndices[k + 2], tipIndices[k + 1]);
            Debug.Log($"{LogPrefix} Gnome {i + 1} tip winding disagreements: {disagree} of {tipIndices.Length / 3}.");
            var tipMesh = new Mesh { name = $"PuntaGorro{i + 1}" };
            tipMesh.SetVertices(tipVertices);
            tipMesh.SetNormals(tipNormals);
            tipMesh.SetUVs(0, tipUvs);
            if (tipColours.Count == tipVertices.Count)
                tipMesh.SetColors(tipColours);
            Debug.Log($"{LogPrefix} Gnome {i + 1} hat mesh: colours={colours.Length} uv={uvs.Length} tip vertices={tipVertices.Count}.");
            tipMesh.SetTriangles(tipIndices, 0);
            tipMesh.RecalculateBounds();

            var rest = Object.Instantiate(source);
            rest.name = source.name + "_sinPunta";
            rest.SetTriangles(baseTriangles, hatSub, false);
            hatSkin.sharedMesh = rest;

            var material = hatSkin.sharedMaterials[hatSub];
            var holder = Pivot(pivot, "PuntaGorro", centre);
            var go = new GameObject("Punta");
            go.transform.SetParent(holder, false);
            go.AddComponent<MeshFilter>().sharedMesh = tipMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = hatSkin.shadowCastingMode;
            renderer.receiveShadows = hatSkin.receiveShadows;
            go.layer = hatSkin.gameObject.layer;
            _gnomeHat[i] = holder;
            _hatTip = topPoint;
            Object.DestroyImmediate(baked);
            return material;
        }

        /// <summary>Lens glints on the goggle glass (awake, wink, asleep; squashed to squint), a big ear
        /// poking out under the hat on each side, and the sleeper's sign: a night-cap pompom on the hat tip.</summary>
        private static void GnomeFace(int i)
        {
            var pivot = _gnomes[i];
            var (tip, lensL, lensR, _) = MeasureGnome(pivot);
            _hatTip = tip;
            var skin = Mat("Piel", "#F3C9A8");
            var hatMaterial = SplitHatTip(i);
            if (_gnomeHat[i] != null)
                tip = _hatTip;
            var centre = (lensL + lensR) * 0.5f;
            var eyes = Pivot(pivot, "Ojos", centre);
            _gnomeEyes[i] = eyes;
            var open = Pivot(eyes, "Abiertos", Vector3.zero).gameObject;
            var wink = Pivot(eyes, "UnOjo", Vector3.zero).gameObject;
            var shut = Pivot(eyes, "Cerrados", Vector3.zero).gameObject;
            var radius = Mathf.Max(0.03f, Mathf.Abs(lensR.x - lensL.x) * 0.32f);
            // The gnome's canon face is the dark goggles: no painted eyes. Awake = a glint on each lens, wink = a glint on one lens
            // only, asleep = no glint (the "Cerrados" group stays empty). Squinting squashes the glints.
            foreach (var lens in new[] { lensL, lensR })
            {
                var at = lens - centre + new Vector3(0f, 0f, 0.012f);
                Glint(open.transform, at, radius);
                if (lens.x < 0f)
                    Glint(wink.transform, at, radius);
            }

            _gnomeEyesOpen[i] = open;
            _gnomeWink[i] = wink;
            _gnomeEyesShut[i] = shut;
            // Gags with their own activation clips are hidden by the Timeline outside them; an object saved inactive is never
            // switched on by the scrubbed preview. Only the eyes no clip ever asks for start hidden (the awake gnomes' wink and
            // shut eyes).
            if (i != 1)
            {
                wink.SetActive(false);
                shut.SetActive(false);
            }

            // Ears: just under the hat brim, at the sides of the head (the brim is where the hat's widest ring sits).
            var ear = Pivot(pivot, "Orejas", new Vector3(0f, centre.y + 0.03f, centre.z - 0.07f));
            _gnomeEars[i] = ear;
            foreach (var side in new[] { -1f, 1f })
                Prim(ear, side < 0f ? "OrejaI" : "OrejaD", PrimitiveType.Sphere, new Vector3(side * (Mathf.Abs(lensR.x) + radius * 0.55f), -0.01f, -0.01f),
                    new Vector3(0.022f, 0.045f, 0.03f), skin, new Vector3(0f, 0f, side * -25f));

            if (i == 1)
            {
                var owner = _gnomeHat[i] != null ? _gnomeHat[i] : pivot;
                Prim(owner, "Pompon", PrimitiveType.Sphere, tip + new Vector3(0f, 0.015f, 0f) - (owner == pivot ? Vector3.zero : owner.localPosition), Vector3.one * 0.07f, _white);
                if (hatMaterial != null)
                {
                    // The bump the hubcap raises (shot 39): a lump on the hat that pops out and stays.
                    _bump = Pivot(owner, "Chichon", new Vector3(0.01f, -0.05f, 0.03f));
                    Prim(_bump, "Bulto", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.085f, hatMaterial);
                }
            }
        }

        private static void Glint(Transform parent, Vector3 at, float radius)
        {
            Prim(parent, "Brillo", PrimitiveType.Sphere, at + new Vector3(-radius * 0.35f, radius * 0.35f, 0f), new Vector3(radius * 0.45f, radius * 0.3f, 0.004f), _white,
                new Vector3(0f, 0f, 35f));
            Prim(parent, "BrilloPunto", PrimitiveType.Sphere, at + new Vector3(radius * 0.05f, radius * 0.55f, 0f), Vector3.one * radius * 0.14f, _white);
        }

        /// <summary>Snore bubble on the sleeper's nose (grows on a Squash and pops with the music), and the mud raccoon mask
        /// the cheeky gnome paints on in the last shot. Both ride on the gnome, at its measured face.</summary>
        private static void GnomeGags()
        {
            var sleeperFace = _gnomeEyes[1].localPosition;
            _sleepBubble = Pivot(_gnomes[1], "Pompa", sleeperFace + new Vector3(0.05f, -0.06f, 0.1f));
            Prim(_sleepBubble, "Burbuja", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.12f, Translucent("Pompa", "#BFEFFF", 0.55f));
            var face = _gnomeEyes[1];
            _raccoonMask = Pivot(face, "AntifazBarro", new Vector3(0f, 0f, 0.02f));
            var mud = Mat("Barro", "#3B2A22");
            Prim(_raccoonMask, "Banda", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.26f, 0.08f, 0.015f), mud);
            foreach (var side in new[] { -1f, 1f })
                Prim(_raccoonMask, "Ojera", PrimitiveType.Sphere, new Vector3(side * 0.05f, -0.01f, 0.004f), new Vector3(0.07f, 0.07f, 0.012f), mud);
        }

        // ---------- Clearing props ----------

        /// <summary>A hubcap that reads as one at a glance: chrome disc, dark rim, five slots and a centre bolt.</summary>
        private static Transform Hubcap(Transform cast)
        {
            var hubcap = Pivot(cast, "Tapacubos", Clearing);
            Prim(hubcap, "Disco", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.36f, 0.012f, 0.36f), _steel);
            Prim(hubcap, "Aro", PrimitiveType.Cylinder, new Vector3(0f, -0.004f, 0f), new Vector3(0.4f, 0.008f, 0.4f), _black);
            Prim(hubcap, "Tuerca", PrimitiveType.Cylinder, new Vector3(0f, 0.012f, 0f), new Vector3(0.07f, 0.01f, 0.07f), _grey);
            for (var k = 0; k < 5; k++)
                Prim(hubcap, "Ranura", PrimitiveType.Cube, Quaternion.Euler(0f, k * 72f, 0f) * new Vector3(0.11f, 0.013f, 0f), new Vector3(0.07f, 0.004f, 0.03f), _black,
                    new Vector3(0f, k * 72f, 0f));
            return hubcap;
        }

        /// <summary>
        /// The "monster" in the doorway (shot 41) is the old man's own silhouette blown up by the backlight: a copy of the
        /// puppet flattened against the smoke and drawn in shadow colour, so it rhymes with him when he steps out.
        /// </summary>
        private static void MonsterSilhouette(Transform cast, GameObject puppetPrefab)
        {
            _silhouettePuppet = ((GameObject)PrefabUtility.InstantiatePrefab(puppetPrefab, cast)).GetComponent<ViejitoPuppet>();
            _silhouettePuppet.name = "SiluetaViejito";
            // C4.B: dark violet (never pure black) and lit, so the three shading bands give the hunched shoulders some volume.
            var shadow = Mat("SiluetaVioleta", "#2A2238");
            foreach (var renderer in _silhouettePuppet.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (var k = 0; k < materials.Length; k++)
                    materials[k] = shadow;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            _silhouette = _silhouettePuppet.transform;
            // C5.B: the old man exaggerated into a monster: wide shoulders (torso widened, head counter-scaled so it stays round
            // and small), glasses a bit bigger, and the two lenses as discs of light: the only thing in the silhouette that is not violet.
            var head = _silhouettePuppet.Head;
            var torso = head.parent;
            torso.localScale = new Vector3(1.1f, 1f, 1f);
            head.localScale = new Vector3(0.78f / 1.1f * 1.15f, 0.78f * 1.15f, 0.78f * 1.15f);
            var glasses = head.Find("Lentes");
            glasses.localScale = Vector3.one * 1.2f;
            var light = LedMaterial("SiluetaLente", new Color(2.4f, 3.2f, 3.4f, 1f));
            foreach (var x in new[] { -0.095f, 0.095f })
            {
                var disc = Prim(glasses, "LenteLuz", PrimitiveType.Cylinder, new Vector3(x, 0f, 0.09f + 0.012f), new Vector3(0.16f, 0.004f, 0.16f), light, new Vector3(90f, 0f, 0f));
                disc.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // The cane sits in the raised fist (right arm, hand at local -0.63 along the arm): its shaft continues the arm's line.
            var hand = torso.Find("BrazoD");
            var cane = Pivot(hand, "Baston", new Vector3(0f, -0.63f, 0.02f), new Vector3(0f, 0f, 180f));
            Prim(cane, "Vara", PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(0.05f, 0.34f, 0.05f), shadow); // C8: shorter, so the raised cane stays in frame
            Prim(cane, "Gancho", PrimitiveType.Sphere, new Vector3(0f, 0.56f, 0f), new Vector3(0.12f, 0.08f, 0.08f), shadow);

            // C8 (shot 41): readable as the grandpa against the light, measured from the puppet's own head and torso (profile reading:
            // big hunch on the back, a cap with a visor, a long nose). All in shadow colour so they only add to the silhouette.
            var hb = new Bounds();
            var first = true;
            foreach (var filter in head.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || filter.transform.IsChildOf(glasses))
                    continue;
                if (first) { hb = filter.sharedMesh.bounds; first = false; }
                else hb.Encapsulate(filter.sharedMesh.bounds);
            }

            var hs = hb.size;
            // Nose: an ellipsoid sticking out well past the face, tilted down.
            var nose = Prim(head, "NarizSiluetaC8", PrimitiveType.Sphere, new Vector3(0f, hb.center.y - hs.y * 0.02f, hb.max.z + hs.z * 0.08f),
                new Vector3(hs.x * 0.2f, hs.y * 0.2f, hs.z * 0.6f), shadow, new Vector3(18f, 0f, 0f));
            nose.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Cap: a dome over the top of the head and a flat visor in front.
            Prim(head, "GorraSiluetaC8", PrimitiveType.Sphere, new Vector3(0f, hb.max.y - hs.y * 0.18f, hb.center.z), new Vector3(hs.x * 1.12f, hs.y * 0.5f, hs.z * 1.12f), shadow);
            Prim(head, "VisearaSiluetaC8", PrimitiveType.Sphere, new Vector3(0f, hb.max.y - hs.y * 0.3f, hb.max.z + hs.z * 0.1f), new Vector3(hs.x * 0.75f, hs.y * 0.05f, hs.z * 0.6f), shadow,
                new Vector3(-8f, 0f, 0f));
            // Hump: a big mass on the upper back (behind the shoulders, rising above them), so the stoop reads even in shadow.
            Prim(torso, "JorobaSiluetaC8", PrimitiveType.Sphere, new Vector3(0f, 0.5f, -0.17f), new Vector3(0.4f, 0.36f, 0.34f), shadow);
        }

        private static Transform FindBone(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name)
                    return t;
            return null;
        }

        /// <summary>
        /// C6.B (55): folds a gnome's arms across its chest with Timeline rotation clips on the mixamo arm bones. Axis-agnostic: the
        /// target is given as world directions (down, across, forward) read from the shoulders, and converted to local rotations
        /// bone by bone. <paramref name="amount"/> scales how far across the forearms go (1 = crossed).
        /// </summary>
        private static void CrossArms(int gnome, Cut cut, float from, float to, float settle, IntroEase ease)
        {
            var root = _gnomes[gnome];
            var leftShoulder = FindBone(root, "mixamorig:LeftShoulder");
            var rightShoulder = FindBone(root, "mixamorig:RightShoulder");
            if (leftShoulder == null || rightShoulder == null)
                return;
            var sides = new[] { ("Left", -1f), ("Right", 1f) };
            var up = Vector3.up;
            var across = (rightShoulder.position - leftShoulder.position).normalized; // character's left-to-right
            var forward = Vector3.Cross(up, across).normalized;
            var parts = new System.Collections.Generic.List<(Transform bone, Quaternion rest, Quaternion target)>();
            foreach (var (side, sign) in sides)
            {
                var arm = FindBone(root, $"mixamorig:{side}Arm");
                var fore = FindBone(root, $"mixamorig:{side}ForeArm");
                var hand = FindBone(root, $"mixamorig:{side}Hand");
                if (arm == null || fore == null || hand == null)
                    continue;
                // sign: -1 for the character's left arm. Its forearm goes towards the opposite (+across for left, -across for right).
                var inward = -sign * across;
                var armRest = arm.localRotation;
                var foreRest = fore.localRotation;
                // Right forearm on top: a little further forward than the left one.
                var layer = sign > 0f ? 0.32f : 0.14f;
                var upperDir = (-up * 0.9f + forward * 0.3f - inward * 0.05f).normalized;
                var foreDir = (inward * 0.95f + forward * layer + up * 0.12f).normalized;
                arm.rotation = Quaternion.FromToRotation((fore.position - arm.position).normalized, upperDir) * arm.rotation;
                var armTarget = arm.localRotation;
                fore.rotation = Quaternion.FromToRotation((hand.position - fore.position).normalized, foreDir) * fore.rotation;
                var foreTarget = fore.localRotation;
                arm.localRotation = armRest;
                fore.localRotation = foreRest;
                parts.Add((arm, armRest, armTarget));
                parts.Add((fore, foreRest, foreTarget));
            }

            foreach (var (bone, rest, target) in parts)
            {
                var restEuler = rest.eulerAngles;
                var targetEuler = Unwrap(restEuler, target.eulerAngles);
                Turn(bone, cut, restEuler, restEuler, IntroEase.Linear, 0f, from);
                Turn(bone, cut, restEuler, targetEuler, ease, from, to);
                Turn(bone, cut, targetEuler, targetEuler, IntroEase.Linear, to, 1f);
            }
        }

        /// <summary>C6.B: an unlit translucent material with a feathered texture (radial glow or rounded box), so light quads have no straight edges.</summary>
        private static Material SoftLight(string name, string hex, float alpha, bool rounded)
        {
            var texturePath = $"{Folder}/IntroSuave_{(rounded ? "caja" : "radial")}.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath) == null)
            {
                const int size = 128;
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                    for (var x = 0; x < size; x++)
                    {
                        var u = (x + 0.5f) / size * 2f - 1f;
                        var v = (y + 0.5f) / size * 2f - 1f;
                        // Radial: smooth falloff to 0 at the rim. Box: flat core, feathered over the outer 35 % on every side.
                        var a = rounded
                            ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - Mathf.Abs(u)) / 0.35f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - Mathf.Abs(v)) / 0.35f))
                            : Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), 1.4f);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }

                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.SetPixels32(pixels);
                System.IO.File.WriteAllBytes(texturePath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(texturePath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            var material = Translucent(name, hex, alpha);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The lit doorway, sized and placed from the door's own closed bounds (so it never sticks out of the frame).</summary>
        private static void Doorway(Transform cast)
        {
            var bounds = _door.GetComponent<Renderer>().bounds;
            var centre = _caravan.InverseTransformPoint(bounds.center);
            var warm = SoftLight("PuertaSuave", "#FFC77A", 1f, true); // C6.B: feathered edges
            _doorway = Prim(cast, "HuecoPuerta", PrimitiveType.Quad, Landing + centre + new Vector3(0f, 0f, -bounds.extents.z - 0.005f),
                new Vector3(bounds.size.x * 1.0f, bounds.size.y * 1.03f, 1f), warm);
        }

        /// <summary>C4.B: comic speed lines radiating from the centre of a cut's lens (a child of the camera), drifting outwards
        /// while shown. Used where something rushes straight at the lens (shot 36).</summary>
        private static void SpeedLines(Cut cut, string hex, float from, float to, float startScale, float endScale)
        {
            var lines = Pivot(cut.Camera.transform, "LineasVelocidad", new Vector3(0f, 0f, 0.6f));
            var material = Translucent("LineaVelocidad_" + hex.TrimStart('#'), hex, 0.8f);
            const int count = 26;
            for (var i = 0; i < count; i++)
            {
                var angle = i * 360f / count + (i % 2) * 4f;
                var radius = 0.5f + (i % 3) * 0.07f;
                var length = 0.3f + (i % 4) * 0.08f;
                var quad = Prim(lines, "Linea", PrimitiveType.Quad, Quaternion.Euler(0f, 0f, angle) * new Vector3(0f, radius, 0f),
                    new Vector3(0.012f + (i % 2) * 0.01f, length, 1f), material, new Vector3(0f, 0f, angle));
                quad.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Show(lines.gameObject, cut, from, to);
            Squash(lines, cut, Vector3.one * startScale, Vector3.one * endScale, IntroEase.Out, from, to);
        }

        // ---------- Caravan extras ----------

        /// <summary>
        /// What a raised suspension looks like from the road (shot 20): an axle under each pair of wheels and a fat orange coil
        /// spring over each wheel, from the hub up to the floor. Built from the wheels' own positions.
        /// </summary>
        private static void Suspension()
        {
            var floor = S.MeasureBounds(_caravan.Find("Carroceria").gameObject);
            var floorY = _caravan.InverseTransformPoint(floor.min).y + 0.75f;
            var spring = Mat("Muelle", "#FF7A1A");
            var parent = Pivot(_caravan, "Suspension", Vector3.zero);
            foreach (var axleX in new[] { _caravan.Find("Rueda_DD").localPosition, _caravan.Find("Rueda_TD").localPosition })
            {
                var hub = axleX.y;
                Prim(parent, "Eje", PrimitiveType.Cylinder, new Vector3(axleX.x, hub, 0f), new Vector3(0.12f, Mathf.Abs(axleX.z), 0.12f), _black, new Vector3(90f, 0f, 0f));
                foreach (var side in new[] { -1f, 1f })
                {
                    var z = side * Mathf.Abs(axleX.z) * 0.62f;
                    var coils = 6;
                    for (var c = 0; c < coils; c++)
                    {
                        var y = Mathf.Lerp(hub + 0.08f, floorY, (c + 0.5f) / coils);
                        Prim(parent, "Espira", PrimitiveType.Cylinder, new Vector3(axleX.x, y, z), new Vector3(0.26f, 0.025f, 0.26f), spring, new Vector3(0f, 0f, c % 2 == 0 ? 8f : -8f));
                    }
                }
            }
        }

        /// <summary>
        /// The set-up of the punchline (QA G4): a "no raccoons" sticker on the van's door side, a raccoon face crossed by a red
        /// ring and bar. Seen in the side shots of the road (3) and again in the clearing (40, 41, 48).
        /// </summary>
        private static void RaccoonSticker()
        {
            var body = S.MeasureBounds(_caravan.Find("Carroceria").gameObject);
            var side = _caravan.InverseTransformPoint(body.min).z;
            // Just in front of the side skin (the decals end at z -1.23, see the doorway note).
            var sticker = Pivot(_caravan, "PegatinaMapache", new Vector3(-1.9f, 1.45f, Mathf.Max(side, -1.25f) - 0.01f));
            var red = _red;
            Prim(sticker, "Fondo", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.5f, 0.005f, 0.5f), _white, new Vector3(90f, 0f, 0f));
            Prim(sticker, "Cara", PrimitiveType.Sphere, new Vector3(0f, -0.01f, -0.006f), new Vector3(0.24f, 0.2f, 0.01f), _grey);
            Prim(sticker, "OrejaI", PrimitiveType.Sphere, new Vector3(-0.085f, 0.09f, -0.005f), new Vector3(0.07f, 0.07f, 0.01f), _grey);
            Prim(sticker, "OrejaD", PrimitiveType.Sphere, new Vector3(0.085f, 0.09f, -0.005f), new Vector3(0.07f, 0.07f, 0.01f), _grey);
            Prim(sticker, "Antifaz", PrimitiveType.Cube, new Vector3(0f, 0.01f, -0.012f), new Vector3(0.22f, 0.05f, 0.004f), _black);
            Prim(sticker, "Hocico", PrimitiveType.Sphere, new Vector3(0f, -0.06f, -0.012f), new Vector3(0.08f, 0.05f, 0.004f), _white);
            for (var k = 0; k < 20; k++)
            {
                var a = k * 18f;
                Prim(sticker, "Aro", PrimitiveType.Cube, Quaternion.Euler(0f, 0f, a) * new Vector3(0.21f, 0f, 0f) + new Vector3(0f, 0f, -0.016f),
                    new Vector3(0.04f, 0.075f, 0.004f), red, new Vector3(0f, 0f, a));
            }

            Prim(sticker, "Barra", PrimitiveType.Cube, new Vector3(0f, 0f, -0.018f), new Vector3(0.44f, 0.05f, 0.004f), red, new Vector3(0f, 0f, 45f));
        }

        /// <summary>The fluffy dice from the rear-view mirror, flying out of the window in the flight (27-28) instead of the map,
        /// which stayed with the rabbit.</summary>
        private static void FlyingDice(Transform cast)
        {
            _flyingDice = Pivot(cast, "DadosVolando", Vector3.zero);
            var pink = Mat("Dado", "#FF3D8A");
            Prim(_flyingDice, "Cordel", PrimitiveType.Cube, new Vector3(0f, 0.1f, 0f), new Vector3(0.01f, 0.3f, 0.01f), _ink);
            Prim(_flyingDice, "DadoA", PrimitiveType.Cube, new Vector3(-0.09f, -0.06f, 0f), Vector3.one * 0.22f, pink, new Vector3(20f, 30f, 10f));
            Prim(_flyingDice, "DadoB", PrimitiveType.Cube, new Vector3(0.12f, -0.12f, 0.05f), Vector3.one * 0.22f, pink, new Vector3(-15f, 60f, 25f));
            foreach (var (x, y, z) in new[] { (-0.09f, -0.06f, -0.112f), (0.04f, 0.02f, -0.112f), (0.12f, -0.12f, -0.062f) })
                Prim(_flyingDice, "Punto", PrimitiveType.Sphere, new Vector3(x, y, z), Vector3.one * 0.04f, _white);
        }

        /// <summary>The map once it has swallowed the rabbit (22): a crumpled ball of paper with the red route on it, and the
        /// same map worn as a cape when the rabbit comes back in the last shot (QA G5).</summary>
        private static void WrappedMap(Transform cast)
        {
            // Its printed face (local -Z) turned to -X, towards the camera of 21-22, and tall enough to swallow him up to the ears.
            _mapWrap = Pivot(cast, "MapaEnvuelto", Rabbit, new Vector3(0f, 90f, 0f));
            Prim(_mapWrap, "Bulto", PrimitiveType.Sphere, new Vector3(0f, 0.5f, 0f), new Vector3(0.9f, 1.05f, 0.75f), _paper);
            Prim(_mapWrap, "Pico", PrimitiveType.Cube, new Vector3(0.2f, 0.18f, -0.25f), new Vector3(0.42f, 0.32f, 0.02f), _paper, new Vector3(10f, 35f, -20f));
            Prim(_mapWrap, "PicoB", PrimitiveType.Cube, new Vector3(-0.25f, 0.2f, 0.18f), new Vector3(0.36f, 0.3f, 0.02f), _paper, new Vector3(-12f, -40f, 15f));
            Prim(_mapWrap, "Ruta", PrimitiveType.Cube, new Vector3(0f, 0.55f, -0.37f), new Vector3(0.55f, 0.035f, 0.01f), _red, new Vector3(0f, 0f, 20f));
            Prim(_mapWrap, "Lago", PrimitiveType.Sphere, new Vector3(0.2f, 0.38f, -0.34f), new Vector3(0.18f, 0.11f, 0.02f), _lake);
            Prim(_mapWrap, "Bosque", PrimitiveType.Sphere, new Vector3(-0.2f, 0.7f, -0.33f), new Vector3(0.1f, 0.1f, 0.02f), _green);
            Prim(_mapWrap, "Pliegue", PrimitiveType.Cube, new Vector3(-0.1f, 0.5f, -0.37f), new Vector3(0.008f, 0.7f, 0.01f), _brown, new Vector3(0f, 0f, 8f));
            Prim(_mapWrap, "PliegueH", PrimitiveType.Cube, new Vector3(0f, 0.45f, -0.375f), new Vector3(0.7f, 0.008f, 0.01f), _brown);

            // The cape hangs from his neck down his back (the head pivot sits on the body's top).
            _rabbitCape = Pivot(_rabbit, "CapaMapa", new Vector3(0f, 0.36f, -0.2f), new Vector3(-12f, 0f, 0f));
            Prim(_rabbitCape, "Papel", PrimitiveType.Cube, new Vector3(0f, -0.17f, 0f), new Vector3(0.42f, 0.36f, 0.012f), _paper);
            Prim(_rabbitCape, "Ruta", PrimitiveType.Cube, new Vector3(0.02f, -0.15f, -0.008f), new Vector3(0.3f, 0.015f, 0.004f), _red, new Vector3(0f, 0f, 25f));
            Prim(_rabbitCape, "Nudo", PrimitiveType.Sphere, new Vector3(0f, 0.01f, 0.06f), Vector3.one * 0.06f, _paper);
        }

        // ---------- Old man extras ----------

        /// <summary>His real eyes, two tiny dots behind the glasses (seen only when the glasses jump off in shot 26), and the
        /// cartoon anger vein on his temple for the raccoon rage (54). Both ride on the puppet's head.</summary>
        private static void OldManFace()
        {
            var lenses = _puppet.Head.Find("Lentes");
            var eyesAt = lenses != null ? lenses.localPosition : new Vector3(0f, 0.17f, 0.13f);
            _realEyes = Pivot(_puppet.Head, "OjosReales", eyesAt + new Vector3(0f, 0f, -0.01f));
            foreach (var x in new[] { -0.055f, 0.055f })
                Prim(_realEyes, "Puntito", PrimitiveType.Sphere, new Vector3(x, 0f, 0f), Vector3.one * 0.018f, _ink);

            _angerVein = Pivot(_puppet.Head, "Vena", eyesAt + new Vector3(0.1f, 0.1f, 0.02f), new Vector3(0f, 25f, 0f));
            var vein = Mat("Vena", "#E3121E");
            // The manga anger mark: four bent strokes round a centre, big enough to read in a close-up.
            for (var k = 0; k < 4; k++)
                Prim(_angerVein, "Trazo", PrimitiveType.Cube, Quaternion.Euler(0f, 0f, k * 90f + 45f) * new Vector3(0.05f, 0f, 0f), new Vector3(0.075f, 0.022f, 0.02f), vein,
                    new Vector3(0f, 0f, k * 90f + 45f + 30f));
        }

        /// <summary>First project material with exactly this name (the gnome's own hat material, wherever it lives).</summary>
        private static Material FindMaterial(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{name} t:Material", new[] { "Assets/_Project" }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (material != null && material.name == name)
                    return material;
            }

            return null;
        }

        // ---------- Valley ----------

        /// <summary>
        /// A hint of the impossible colours on the horizon of the normal valley (QA G9): a clump of giant lollipop trees, placed
        /// on the right of the frame of <paramref name="camera"/>, <paramref name="distance"/> metres away.
        /// </summary>
        private static void MagicHint(Transform parent, Vector3 camera, Vector3 look, float distance, float sideDegrees, float height)
        {
            var flat = look - camera;
            flat.y = 0f;
            var direction = Quaternion.Euler(0f, sideDegrees, 0f) * flat.normalized;
            var centre = camera + direction * distance;
            var hint = Pivot(parent, "HorizonteMagico", Vector3.zero);
            var crowns = new[] { _pink, _lilac, _teal, _coral, _lemon };
            var random = new System.Random(11);
            for (var k = 0; k < 7; k++)
            {
                var offset = new Vector3((float)random.NextDouble() * 2f - 1f, 0f, (float)random.NextDouble() * 2f - 1f) * height * 0.9f;
                var p = new Vector3(centre.x, 0f, centre.z) + offset;
                MagicTree(hint, OnHills(p), height * (0.7f + (float)random.NextDouble() * 0.6f), crowns[k % crowns.Length], k % 3 == 0);
            }
        }

        private static readonly System.Collections.Generic.List<(Cut cut, float limit)> _claroHides = new();

        /// <summary>C10.B: in this cut the loose plants and mushrooms of the clearing (Jardin, Plantas, Bosque, DetallesSuelo) that fall in the
        /// frame within <paramref name="limit"/> metres of the lens are switched off, so the subject sits on clear ground. Same pattern as
        /// ClearBehind: nothing is deleted, each object keeps an activation track that is off only during the listed cuts.</summary>
        private static void ClaroHide(Cut cut, float limit) => _claroHides.Add((cut, limit));

        private static void ApplyClaroHides()
        {
            var vestido = _root.Find("Set_Claro/BosqueAlturas/Vestido");
            if (vestido == null || _claroHides.Count == 0)
            {
                _claroHides.Clear();
                return;
            }

            var candidates = new System.Collections.Generic.List<(GameObject go, Bounds bounds)>();
            foreach (var group in new[] { "Plantas", "Jardin", "Bosque", "DetallesSuelo", "PuntosDeLuz" })
            {
                var parent = vestido.Find(group);
                if (parent == null)
                    continue;
                foreach (Transform child in parent)
                    candidates.Add((child.gameObject, S.MeasureBounds(child.gameObject)));
            }

            var meter = new GameObject("MedidorClaro").AddComponent<Camera>();
            meter.aspect = 16f / 9f;
            var hidden = new System.Collections.Generic.Dictionary<GameObject, System.Collections.Generic.List<Cut>>();
            foreach (var (cut, limit) in _claroHides)
            {
                meter.transform.SetPositionAndRotation(cut.Camera.transform.position, cut.Camera.transform.rotation);
                meter.fieldOfView = Mathf.Min(120f, cut.Camera.Lens.FieldOfView + 6f);
                var planes = GeometryUtility.CalculateFrustumPlanes(meter);
                foreach (var (go, bounds) in candidates)
                {
                    if (go == null || !GeometryUtility.TestPlanesAABB(planes, bounds) || Vector3.Distance(meter.transform.position, bounds.center) > limit)
                        continue;
                    if (!hidden.TryGetValue(go, out var cuts))
                        hidden[go] = cuts = new System.Collections.Generic.List<Cut>();
                    cuts.Add(cut);
                }
            }

            Object.DestroyImmediate(meter.gameObject);
            foreach (var (go, cuts) in hidden)
            {
                cuts.Sort((a, b) => a.Start.CompareTo(b.Start));
                var track = (UnityEngine.Timeline.ActivationTrack)Track<UnityEngine.Timeline.ActivationTrack>(go, "active", go, _castGroup, false);
                var from = 0.0;
                void Gap(double to)
                {
                    if (to - from < 1.0 / 120.0)
                        return;
                    var clip = track.CreateDefaultClip();
                    clip.start = from;
                    clip.duration = to - from;
                    clip.displayName = "visible";
                }

                foreach (var cut in cuts)
                {
                    Gap(cut.Start);
                    from = System.Math.Max(from, cut.End);
                }

                Gap(_time);
            }

            Debug.Log($"{LogPrefix} C10.B clearing clear: {hidden.Count} plants hidden in {_claroHides.Count} cuts");
            _claroHides.Clear();
        }
    }
}
