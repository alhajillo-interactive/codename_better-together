// V2 editor tool: the burrow's big round door (Bryan 2026-12-01, "una gran puerta en vez de salir por el techo"), the room layout
// (practice circuit log -> stool -> stump towards the door, pantry by the hearth) and the illustrated signs with keyboard / gamepad keys.
// Built wherever the burrow is (BurrowLayout.DoorExit): the look-dev Alturas scene and the tutorial match (ForceInNetwork).
// The door opens with the key mushroom put on top of the central trunk (AlturasBurrowKey.cs, Bryan 2026-12-01).
using System.Collections.Generic;
using System.Linq;
using BetterTogether.Environment;
using BetterTogether.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>What a burrow sign shows.</summary>
    internal enum Pictogram { Jump, Climb, Boost, Mark, Squash }

    internal static partial class BurrowLayout
    {
        /// <summary>
        /// The door replaces the hatch as the way out, in the look-dev scene and in the tutorial match (Bryan 2026-12-01: the tutorial
        /// goes through the door too). Kept as a switch: false brings the old hatch route back everywhere.
        /// </summary>
        internal static bool DoorExit => true;

        internal const float DoorRadius = 0.9f;
        /// <summary>Centre of the round door: its circle dips 0.15 m under the floor, so the sill is 1 m wide and the top at 1.65 m.</summary>
        internal const float DoorCentreY = 0.75f;
        internal const float DoorTop = DoorCentreY + DoorRadius;
        /// <summary>Half the door's width seen from the axis, in degrees (11.5).</summary>
        internal static float DoorHalfAngle => DoorRadius / InnerRadius * Mathf.Rad2Deg;
        /// <summary>The door leaf sits near the outer face of the stalk, so it swings out clear of the wall.</summary>
        internal const float DoorPlaneRadius = 4.62f;

        /// <summary>The wall between the door and the buttress at 22 (it held the old ledge and button; now the "place the key" painting).</summary>
        internal const float LedgeAngle = 9f;

        // Practice circuit in order towards the door: log (112) -> stool under the lookout (82) -> stump under the window (52).
        internal static float StoolAngle => DoorExit ? 78.3f : WindowAngle;
        internal static float StumpAngle => DoorExit ? 39.2f : ShelfAngle;
        /// <summary>Sign angles: (SUBIRTE, MARCAR) beside the stool, AUPAR beside the stump.</summary>
        internal static float ClimbSignAngle => DoorExit ? StoolAngle : WindowAngle - 17f / Plan;
        internal static float MarkSignAngle => DoorExit ? 58.75f : WindowAngle + 17f / Plan;
        internal static float BoostSignAngle => DoorExit ? StumpAngle : ShelfAngle + 10f / Plan;

        /// <summary>Whether a world point is inside the doorway's opening (a horizontal cylinder through the wall) plus a margin.</summary>
        internal static bool InDoorway(Vector3 world, float margin = 0f, float inside = 0.45f, float outside = 0.7f)
        {
            if (!DoorExit)
                return false;
            var a = DoorAngle * Mathf.Deg2Rad;
            var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
            var d = world - At(InnerRadius, DoorAngle, DoorCentreY);
            var depth = Vector3.Dot(d, radial);
            if (depth < -inside || depth > outside)
                return false;
            var lateral = Vector3.Dot(d, tangent);
            var r = DoorRadius + margin;
            return lateral * lateral + d.y * d.y < r * r;
        }

        /// <summary>Same test from a wall angle and a height (on the wall's inner face).</summary>
        internal static bool InDoorway(float angle, float y, float margin = 0f) => InDoorway(At(InnerRadius, angle, y), margin);

        /// <summary>Frame on the wall at an angle: origin on the inner face at a height, +Z outward (into the wall), X along it.</summary>
        internal static Quaternion WallFrame(float angle) => Quaternion.Euler(0f, Outward(angle), 0f);

        /// <summary>
        /// A bracket fungus growing out of the wall (local frame of <see cref="WallFrame"/>, origin on the wall face at its top):
        /// a flat top for standing (y = 0), a rounded lip and a belly that thickens towards the wall. Look and collider share it.
        /// </summary>
        internal static Mesh FungusShelfMesh(string name, float width, float depth, float belly, int seed)
        {
            const int rim = 28;
            var outline = new List<Vector3>();
            for (var i = 0; i <= rim; i++)
            {
                var t = Mathf.PI * i / rim;
                // A hand-made wobble on the outline (never on the top, which stays flat for standing).
                var wobble = 1f + 0.05f * Mathf.Sin(t * 5f + seed) + 0.03f * Mathf.Sin(t * 11f + seed * 2.3f);
                outline.Add(new Vector3(Mathf.Cos(t) * width * 0.5f * wobble, 0f, -Mathf.Sin(t) * depth * wobble));
            }

            outline[0] = new Vector3(outline[0].x, 0f, 0.12f);
            outline[^1] = new Vector3(outline[^1].x, 0f, 0.12f);
            var vertices = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            // Rings from the top outline down the lip to the belly at the wall.
            float[] drop = { 0f, 0.035f, 0.08f, belly * 0.55f, belly };
            float[] shrink = { 1f, 0.97f, 0.9f, 0.55f, 0.12f };
            for (var k = 0; k < drop.Length; k++)
            {
                foreach (var p in outline)
                {
                    var q = new Vector3(p.x * Mathf.Lerp(0.85f, 1f, shrink[k]), -drop[k], Mathf.Lerp(0.12f, p.z, shrink[k]));
                    vertices.Add(q);
                    // Growth rings: light on the lip, darker towards the wall.
                    colours.Add(Color.Lerp(new Color(1f, 0.92f, 0.8f), new Color(0.7f, 0.52f, 0.4f), k / (float)(drop.Length - 1)));
                }
            }

            var n = outline.Count;
            for (var k = 0; k < drop.Length - 1; k++)
            for (var i = 0; i < n - 1; i++)
            {
                var a = k * n + i;
                var b = a + n;
                triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }

            // Top: a fan from a centre point.
            var centre = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, -depth * 0.35f));
            colours.Add(new Color(1f, 0.95f, 0.85f));
            for (var i = 0; i < n - 1; i++)
                triangles.AddRange(new[] { centre, i + 1, i });
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return PlantMeshFactory.Save(mesh);
        }

        /// <summary>The ledge's frame origin (wall face at its top) and rotation.</summary>
        /// <summary>The central key trunk (with room for the tower round it), the key's cushion and the doorway, as floor keep-clears.</summary>
        internal static (Vector2 a, Vector2 b, float radius, float top)[] DoorKeepClear()
        {
            Vector2 Xz(Vector3 p) => new(p.x, p.z);
            var trunk = Xz(Centre);
            var key = Xz(KeyStart);
            var doorIn = Xz(At(InnerRadius - 1.1f, DoorAngle, 0f));
            var doorOut = Xz(At(InnerRadius, DoorAngle, 0f));
            return new[]
            {
                (trunk, trunk, TrunkFootRadius + StationClear + 0.4f, TrunkTop), (key, key, KeyCushionRadius + 0.1f, 0.1f), (doorIn, doorOut, 0.95f, DoorTop),
            };
        }

        /// <summary>Wall prop spots for the door (rock / root keep-outs; the paintings bring their own).</summary>
        internal static IEnumerable<(float angle, float y, float radius)> DoorKeepOuts()
        {
            yield return (360f + DoorAngle, DoorCentreY, DoorRadius + 0.3f);
        }
        /// <summary>
        /// A station's collider with straight sides: the upper cylinder at the cut's radius up to the top, and a low ring for the
        /// root flare under the step height. A flared convex hull reads as ground on its sides, and spamming jump climbs it.
        /// </summary>
        private static void StraightStump(Transform parent, string name, Vector3 foot, float radius, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = foot;
            var upper = go.AddComponent<MeshCollider>();
            upper.sharedMesh = PlantMeshFactory.Lathe($"Madriguera_ColRecto_{Mathf.RoundToInt(radius * 100f)}_{Mathf.RoundToInt(height * 100f)}",
                new[] { new Vector2(0f, 0f), new Vector2(radius * 1.04f, 0f), new Vector2(radius * 1.04f, height), new Vector2(0f, height) }, 20);
            upper.convex = true;
            var flare = new GameObject(name + "Pie");
            flare.transform.SetParent(go.transform, false);
            var ring = flare.AddComponent<MeshCollider>();
            ring.sharedMesh = PlantMeshFactory.Lathe($"Madriguera_ColPie_{Mathf.RoundToInt(radius * 100f)}",
                new[] { new Vector2(0f, 0f), new Vector2(radius * 1.25f, 0f), new Vector2(radius * 1.25f, 0.08f), new Vector2(0f, 0.08f) }, 20);
            ring.convex = true;
        }

        internal const int WallSegments = 40;
        internal const float WallBoxHalfAngle = 180f / WallSegments * 1.08f;
        /// <summary>Ring boxes of the stalk wall left out for the doorway.</summary>
        internal static bool WallBoxSkipped(float angle) => DoorExit && Mathf.Abs(Mathf.DeltaAngle(angle, DoorAngle)) < DoorHalfAngle + 4.5f;

        // ---------------- colliders (called from BuildColliders) ----------------

        /// <summary>The door's collision: the north jamb and the lintel over the opening, the key trunk and the hatch plug.</summary>
        internal static void DoorColliders(Transform group)
        {
            var c = Centre;
            var wallOuter = OuterRadius + 0.3f;
            var top = CapHeight(OuterRadius) - CapThickness;
            var a = DoorAngle;
            var half = DoorHalfAngle;
            var depth = wallOuter - InnerRadius;
            // The wall ring leaves a gap of whole boxes; the jamb on the north side closes it back to the door's edge.
            // Edges of the gap the skipped ring boxes leave (each box spans its 9 degrees plus 8 %).
            var northTo = a + 180f;
            var southFrom = a - 180f;
            for (var i = 0; i < WallSegments; i++)
            {
                var delta = Mathf.DeltaAngle(a, i * 360f / WallSegments);
                if (WallBoxSkipped(i * 360f / WallSegments))
                    continue;
                if (delta > 0f)
                    northTo = Mathf.Min(northTo, a + delta - WallBoxHalfAngle);
                else
                    southFrom = Mathf.Max(southFrom, a + delta + WallBoxHalfAngle);
            }

            var northFrom = a + half;
            var mid = (northFrom + northTo) / 2f;
            var width = (northTo - northFrom) * Mathf.Deg2Rad * (InnerRadius + depth / 2f) + 0.1f;
            Box(group, "JambaPuerta", At(InnerRadius + depth / 2f, mid, top / 2f), new Vector3(width, top, depth), Outward(mid));
            var southTo = a - half;
            mid = (southFrom + southTo) / 2f;
            width = (southTo - southFrom) * Mathf.Deg2Rad * (InnerRadius + depth / 2f) + 0.1f;
            if (width > 0.12f)
                Box(group, "JambaPuertaSur", At(InnerRadius + depth / 2f, mid, top / 2f), new Vector3(width, top, depth), Outward(mid));
            var lintelWidth = 2f * DoorRadius + 0.3f;
            Box(group, "DintelPuerta", At(InnerRadius + depth / 2f, a, (DoorTop + top) / 2f),
                new Vector3(lintelWidth, top - DoorTop, depth), Outward(a));

            // Round the opening's lower corners: the ring boxes leave a square gap, the drawn door is round (1 m wide at the sill).
            var gapHalf = Mathf.Max(northTo - a, a - southFrom) * Mathf.Deg2Rad * InnerRadius + 0.05f;
            const int bands = 6;
            for (var k = 0; k < bands; k++)
            {
                var y0 = DoorCentreY * k / bands;
                var y1 = DoorCentreY * (k + 1) / bands;
                var dy = DoorCentreY - (y0 + y1) * 0.5f;
                var open = Mathf.Sqrt(Mathf.Max(0f, DoorRadius * DoorRadius - dy * dy));
                var span = gapHalf - open;
                if (span < 0.02f)
                    continue;
                foreach (var side in new[] { -1f, 1f })
                {
                    var lateral = side * (open + span * 0.5f);
                    var at = At(InnerRadius + depth / 2f, a, (y0 + y1) * 0.5f) + new Vector3(-Mathf.Sin(a * Mathf.Deg2Rad), 0f, Mathf.Cos(a * Mathf.Deg2Rad)) * lateral;
                    Box(group, "JambaEsquina", at, new Vector3(span, y1 - y0, depth), Outward(a));
                }
            }

            // The key trunk in the middle of the room: straight sides (no climbing by spamming jump), its top a tower of three high.
            StraightStump(group, TrunkColliderName, Centre, TrunkRadius, TrunkTop);

            // The hatch is sealed now: a plug under the hatch rim (the amber skylight is decoration).
            Box(group, "TapaTrampilla", c + Vector3.up * (HatchTop - 0.05f), new Vector3(HatchRadius * 2.4f, 0.25f, HatchRadius * 2.4f), 0f);
        }

    }

    internal static partial class AlturasDressing
    {
        private static Material _doorTunnel;
        private static Material _buttonGlow;
        private static Material _haloButton;
        private const string SignFolder = "Assets/_Project/Materials/V2/Carteles";

        // ---------------- visuals ----------------

        /// <summary>The door, its frame and tunnel, the sill, and the key trunk that opens it (called from Burrow when DoorExit).</summary>
        private static void BurrowDoor(Transform house)
        {
            _doorTunnel = WarmMat("MadrigueraTunelPuerta", "#9A6438", "#4A2A22");
            _buttonGlow = GlowPlant("MadrigueraSetaBoton", "#1E7A92", "#7AF0FF", new Color(0.15f, 0.9f, 1.1f), 0.35f, 0.7f, 0.25f);
            _haloButton = HaloMaterial("M2_HaloCian", new Color(0.25f, 0.9f, 1.2f, 1f));
            _haloDusk = HaloMaterial("M2_HaloCrepusculoPuerta", new Color(0.42f, 0.38f, 1.0f, 1f));

            var root = new GameObject("PuertaGrande").transform;
            root.SetParent(house);
            var a = BurrowLayout.DoorAngle;
            var rad = a * Mathf.Deg2Rad;
            var radial = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
            var tangent = new Vector3(-Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            var facing = BurrowLayout.WallFrame(a);                       // +Z outward
            var plane = BurrowLayout.At(BurrowLayout.DoorPlaneRadius, a, BurrowLayout.DoorCentreY);
            var r = BurrowLayout.DoorRadius;

            // Tunnel through the wall: an earth sleeve seen from inside, from in front of the roots to past the stalk.
            var sleeve = S.Spawn(root, "Tunel", Sleeve("Madriguera_TunelPuerta", r + 0.03f, -0.42f, 0.3f, 32), _doorTunnel,
                BurrowLayout.At(BurrowLayout.InnerRadius, a, BurrowLayout.DoorCentreY), facing, 1f);
            sleeve.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Thick root frame, knotted and uneven (hand-made), in front of the cut, and a smaller one on the outer face.
            var frame = RootRing(r + 0.08f, 0.13f, 3);
            BakeLight(S.Spawn(root, "MarcoRaiz", PlantMeshFactory.Tube("Madriguera_MarcoPuertaGrande", frame.spine, frame.radii, 12), _inBeam,
                BurrowLayout.At(BurrowLayout.InnerRadius - 0.38f, a, BurrowLayout.DoorCentreY), Quaternion.LookRotation(radial), 1f));
            var outer = RootRing(r + 0.06f, 0.1f, 9);
            S.Spawn(root, "MarcoFuera", PlantMeshFactory.Tube("Madriguera_MarcoPuertaFuera", outer.spine, outer.radii, 10), _burrowRoot,
                BurrowLayout.At(BurrowLayout.OuterRadius + 0.1f, a, BurrowLayout.DoorCentreY), Quaternion.LookRotation(radial), 1f);

            // Bryan 2026-12-02: the door needs glow too. A gilded ring that glows and breathes just inside the root frame, with the
            // gallery's glint running round it (FrameShine), so the way out reads from across the room like the paintings.
            // Hoja 8: in front of the root frame (its front face is about 0.51 m in from the wall), so the roots never cover it.
            DoorGlow(root, BurrowLayout.At(BurrowLayout.InnerRadius - 0.56f, a, BurrowLayout.DoorCentreY), Quaternion.LookRotation(-radial), r - 0.02f);

            // Bryan 2026-12-02: the three sill stones went (they read as grey discs under the open door).

            // The leaf: a big tree-ring slice, hinged on the north edge so it swings out towards the clearing.
            var hinge = new GameObject("Bisagra").transform;
            hinge.SetParent(root);
            hinge.SetPositionAndRotation(plane + tangent * r, facing);
            var leaf = Slice(hinge, "Hoja", r - 0.03f);
            leaf.localPosition = new Vector3(r, 0f, 0f);
            leaf.localRotation = Quaternion.Euler(-90f, 0f, 0f);       // ring face towards the room
            // The slice's two raised rings would sit over the mural (it paints its own growth rings): only on the room side.
            for (var i = leaf.childCount - 1; i >= 0; i--)
            {
                var child = leaf.GetChild(i);
                if (child.name == "Anillo" && child.localPosition.y > 0f)
                    Object.DestroyImmediate(child.gameObject);
            }
            // The knob, low on the free edge (the root straps went: the leaf's face is the mural now).
            Ball(hinge, "Pomo", hinge.TransformPoint(new Vector3(r * 1.7f, -0.45f, -0.16f)), 0.07f, _burrowBell);
            // Its collider moves with it (the runtime swings the hinge).
            var leafCollider = new GameObject("HojaColision");
            leafCollider.transform.SetParent(hinge, false);
            leafCollider.transform.localPosition = new Vector3(r, 0.05f, 0f);
            leafCollider.AddComponent<BoxCollider>().size = new Vector3(2f * r, 2f * r - 0.1f, 0.14f);
            // Bryan 2026-12-01: the way out painted on the door itself, straight on its wood (DeedPainter.DoorMural). It swings with it.
            DoorMural(hinge, hinge.TransformPoint(new Vector3(r, 0f, -0.103f)), hinge.rotation * Quaternion.Euler(0f, 180f, 0f), (r - 0.03f) * 0.92f);
            // Cool light on the floor in front of the door: the room's one cold note (no halo: it washed out the mural).
            FloorPool(root, plane - radial * 0.9f + Vector3.up * 0.03f, 0.8f, _poolDusk);

            // The door opens with the key mushroom on top of the central trunk (AlturasBurrowKey.cs).
            var door = root.gameObject.AddComponent<BurrowDoor>();
            door.Configure(hinge, -100f, AssetDatabase.LoadAssetAtPath<BetterTogether.Audio.SoundCue>(BurrowDoorOpenKeyTools.OpenSfxPath));
            BurrowKeyTrunk(house, door);
        }

        private static Material _haloDusk;
        private static Material _doorGlow;

        /// <summary>The glowing ring round the door (local +Z towards the room), with a glint that runs round it.</summary>
        private static void DoorGlow(Transform parent, Vector3 position, Quaternion rotation, float radius)
        {
            _doorGlow = GlowPlant("MadrigueraPuertaBrillo", "#E0861A", "#FFBE30", new Color(2.6f, 1.35f, 0.22f), -1f, 0.5f, 0.3f);   // deep gold, not cream (hoja 8)
            var glow = new GameObject("BrilloPuerta").transform;
            glow.SetParent(parent);
            glow.SetPositionAndRotation(position, rotation);
            var spine = new List<Vector3>();
            var radii = new List<float>();
            const int steps = 48;
            for (var i = 0; i <= steps; i++)
            {
                var t = i / (float)steps * Mathf.PI * 2f;
                spine.Add(new Vector3(Mathf.Cos(t) * radius, Mathf.Sin(t) * radius, 0f));
                radii.Add(0.03f + 0.006f * Mathf.Sin(t * 5f));
            }

            var ring = S.Spawn(glow, "Anillo", PlantMeshFactory.Tube("Madriguera_PuertaBrillo", spine, radii, 8), _doorGlow, Vector3.zero, Quaternion.identity, 1f, local: true);
            ring.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            FrameShine(glow, spine, radius * 2f, radius * 2f, 5);
        }

        /// <summary>The mural: a disc with planar UVs (local +Z towards the viewer) wearing the painted texture, on the leaf's face.</summary>
        private static void DoorMural(Transform parent, Vector3 position, Quaternion rotation, float radius)
        {
            const string path = SignFolder + "/T_PuertaMural.png";
            var texture = SignPainter.Save(path, DeedPainter.DoorMural());
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.maxTextureSize != 1024)
            {
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            var material = WarmMat("MadrigueraPuertaMural", "#FFFFFF", "#E2CCB8");
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_MottleStrength", 0.03f);
            material.SetFloat("_RimDarken", 0f);
            material.SetFloat("_LightInfluence", 0.2f);

            const int rim = 72;
            var vertices = new Vector3[rim + 1];
            var uvs = new Vector2[rim + 1];
            var triangles = new int[rim * 3];
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (var i = 0; i < rim; i++)
            {
                var a = i * Mathf.PI * 2f / rim;
                var (cos, sin) = (Mathf.Cos(a), Mathf.Sin(a));
                vertices[i + 1] = new Vector3(cos * radius, sin * radius, 0f);
                // Seen from +Z, local +X is on the viewer's left: mirror u so the picture reads the right way round.
                uvs[i + 1] = new Vector2(0.5f - 0.5f * cos, 0.5f + 0.5f * sin);
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 1 == rim ? 1 : i + 2;
            }

            var mesh = new Mesh { name = "Madriguera_PuertaMural", vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = S.Spawn(parent, "Mural", PlantMeshFactory.Save(mesh), material, position, rotation, 1f);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>A closed ring of root around local +Z (the door's axis), knotted: (spine, radii).</summary>
        private static (List<Vector3> spine, List<float> radii) RootRing(float radius, float thickness, int seed)
        {
            var spine = new List<Vector3>();
            var radii = new List<float>();
            const int steps = 40;
            for (var i = 0; i <= steps; i++)
            {
                var t = i / (float)steps * Mathf.PI * 2f;
                var wob = 1f + 0.025f * Mathf.Sin(t * 3f + seed) + 0.015f * Mathf.Sin(t * 7f + seed * 1.7f);
                spine.Add(new Vector3(Mathf.Cos(t) * radius * wob, Mathf.Sin(t) * radius * wob, 0.03f * Mathf.Sin(t * 4f + seed)));
                var knot = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 5f + seed * 0.7f)), 8f);
                radii.Add(thickness * (0.85f + 0.2f * Mathf.Sin(t * 2f + seed) + 0.45f * knot));
            }

            radii[^1] = radii[0];
            return (spine, radii);
        }

        /// <summary>An open cylinder around local +Z from z0 to z1, faces pointing at the axis (seen from inside).</summary>
        private static Mesh Sleeve(string name, float radius, float z0, float z1, int sides)
        {
            var vertices = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            const int rows = 4;
            for (var k = 0; k <= rows; k++)
            for (var i = 0; i <= sides; i++)
            {
                var t = i / (float)sides * Mathf.PI * 2f;
                var z = Mathf.Lerp(z0, z1, k / (float)rows);
                var wob = 1f + 0.03f * Mathf.Sin(t * 5f + k * 1.3f);
                vertices.Add(new Vector3(Mathf.Cos(t) * radius * wob, Mathf.Sin(t) * radius * wob, z));
                // Darker deep in the tunnel, lighter at the room's mouth.
                colours.Add(Color.Lerp(new Color(1f, 0.95f, 0.88f), new Color(0.55f, 0.45f, 0.5f), k / (float)rows));
            }

            for (var k = 0; k < rows; k++)
            for (var i = 0; i < sides; i++)
            {
                var a = k * (sides + 1) + i;
                var b = a + sides + 1;
                triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            // Make sure the faces look at the axis (flip if the winding came out facing away).
            var normals = mesh.normals;
            if (Vector3.Dot(normals[0], -new Vector3(vertices[0].x, vertices[0].y, 0f)) < 0f)
            {
                for (var i = 0; i < triangles.Count; i += 3)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
            }

            mesh.RecalculateBounds();
            return PlantMeshFactory.Save(mesh);
        }

        // ---------------- the doorway cut ----------------

        /// <summary>
        /// Opens the doorway through every wall layer (clay wall, stalk, earth, roots, moss, stones): the triangles whose centre falls
        /// inside the opening are dropped into a copy of the mesh ("_Hueco"). Idempotent: meshes already cut are left alone.
        /// </summary>
        internal static int CutDoorway(Transform house)
        {
            if (!BurrowLayout.DoorExit || house == null)
                return 0;
            var door = house.Find("PuertaGrande");
            var probe = new Bounds(BurrowLayout.At(BurrowLayout.InnerRadius + 0.1f, BurrowLayout.DoorAngle, BurrowLayout.DoorCentreY), Vector3.one * 2.6f);
            var cut = 0;
            var counter = new Dictionary<string, int>();
            foreach (var filter in house.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || (door != null && filter.transform.IsChildOf(door)) || mesh.name.Contains("_Hueco"))
                    continue;
                if (!filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.bounds.Intersects(probe))
                    continue;
                var matrix = filter.transform.localToWorldMatrix;
                var vertices = mesh.vertices;
                var world = new Vector3[vertices.Length];
                for (var i = 0; i < vertices.Length; i++)
                    world[i] = matrix.MultiplyPoint3x4(vertices[i]);
                var changed = false;
                var kept = new List<int>[mesh.subMeshCount];
                for (var s = 0; s < mesh.subMeshCount; s++)
                {
                    var tris = mesh.GetTriangles(s);
                    kept[s] = new List<int>(tris.Length);
                    for (var i = 0; i < tris.Length; i += 3)
                    {
                        var centre = (world[tris[i]] + world[tris[i + 1]] + world[tris[i + 2]]) / 3f;
                        if (centre.y > 0.015f && BurrowLayout.InDoorway(centre, 0.02f))
                        {
                            changed = true;
                            continue;
                        }

                        kept[s].Add(tris[i]);
                        kept[s].Add(tris[i + 1]);
                        kept[s].Add(tris[i + 2]);
                    }
                }

                if (!changed)
                    continue;
                var index = counter.TryGetValue(mesh.name, out var n) ? n : 0;
                counter[mesh.name] = index + 1;
                var copy = Object.Instantiate(mesh);
                copy.name = $"{mesh.name}_Hueco{index}";
                for (var s = 0; s < kept.Length; s++)
                    copy.SetTriangles(kept[s], s);
                copy.RecalculateBounds();
                filter.sharedMesh = SaveCopy(copy);
                cut++;
            }

            return cut;
        }

        /// <summary>Saves a cut copy as its own asset (delete and recreate, as a mesh asset must be refreshed).</summary>
        private static Mesh SaveCopy(Mesh mesh)
        {
            var path = $"Assets/_Project/Models/V2/Generated/{mesh.name}.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
                AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // ---------------- illustrated signs ----------------

        /// <summary>
        /// A hand-cut wooden board on the wall: a painted birch panel with what happens (pictogram), the word underneath and a key
        /// badge on the right that shows the keyboard or the gamepad key of <paramref name="action"/> (InputPromptSign).
        /// </summary>
        private static void IllustratedSign(Transform house, float angle, float height, string word, Pictogram picture, string action)
        {
            var at = BurrowLayout.At(BurrowLayout.WallSurface(angle, height) - 0.05f, angle, height);
            var sign = new GameObject($"Cartel_{picture}").transform;
            sign.SetParent(house);
            // Local +Z looks into the room (the reader's side).
            sign.SetPositionAndRotation(at, Quaternion.Euler(0f, BurrowLayout.Outward(angle) + 180f, 0f));
            const float w = 0.64f, h = 0.6f, t = 0.05f;
            var board = S.Spawn(sign, "Tabla", Plaque("Madriguera_CartelTabla", w, h, t, 0.06f, 5), _signBoard ??= WarmMat("MadrigueraCartelTabla", "#C98A4E", "#7A4630"),
                Vector3.zero, Quaternion.identity, 1f, local: true);
            BakeLight(board);
            // Two root pegs at the top corners, as if nailed to the earth.
            foreach (var x in new[] { -0.26f, 0.26f })
                Ball(sign, "Clavo", sign.TransformPoint(new Vector3(x, h * 0.5f - 0.05f, t * 0.5f + 0.01f)), 0.022f, _inRoot);
            // The painted panel.
            var panel = S.Spawn(sign, "Dibujo", Panel("Madriguera_CartelPanel", 0.54f, 0.34f), PictureMaterial(picture), new Vector3(0f, 0.085f, t * 0.5f + 0.004f),
                Quaternion.identity, 1f, local: true);
            panel.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var hasKey = !string.IsNullOrEmpty(action);
            Label(sign, word, new Vector3(hasKey ? -0.075f : 0f, -0.18f, t * 0.5f + 0.006f), new Vector2(hasKey ? 0.4f : 0.56f, 0.12f), "#2A2238");
            if (hasKey)
                KeyBadge(sign, action, new Vector3(0.2f, -0.18f, t * 0.5f + 0.006f));
        }

        private static Material _signBoard;

        /// <summary>The two key badges of an action (keyboard and mouse, gamepad), read from the project's input actions.</summary>
        private static void KeyBadge(Transform sign, string action, Vector3 local)
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            var input = asset != null ? asset.FindAction(action) : null;
            string Binding(string group)
            {
                if (input == null)
                    return null;
                foreach (var b in input.bindings)
                    if (!b.isComposite && !b.isPartOfComposite && b.groups != null && b.groups.Contains(group))
                        return b.effectivePath;
                return null;
            }

            var keyboardPath = Binding("Keyboard&Mouse");
            var gamepadPath = Binding("Gamepad");

            var keyboard = new GameObject("Teclado").transform;
            keyboard.SetParent(sign, false);
            keyboard.localPosition = local;
            if (keyboardPath != null && (keyboardPath.StartsWith("<Mouse>") || keyboardPath.EndsWith("/space")))
            {
                S.Spawn(keyboard, "Raton", Panel("Madriguera_CartelGlifo", 0.13f, 0.13f), GlyphMaterial(keyboardPath), Vector3.zero, Quaternion.identity, 1f, local: true);
                KeyGlow(keyboard, new Vector2(0.13f, 0.13f));
            }
            else
            {
                var text = KeyName(keyboardPath);
                var width = text.Length > 2 ? 0.2f : 0.12f;
                S.Spawn(keyboard, "Tecla", Plaque($"Madriguera_Tecla{Mathf.RoundToInt(width * 100f)}", width, 0.11f, 0.035f, 0.025f, 2),
                    _keyCap ??= WarmMat("MadrigueraTecla", "#FFF3D6", "#D9B98C"), Vector3.zero, Quaternion.identity, 1f, local: true);
                Label(keyboard, text, new Vector3(0f, 0f, 0.02f), new Vector2(width - 0.02f, 0.08f), "#2A2238");
                KeyGlow(keyboard, new Vector2(width, 0.11f));
            }

            var gamepad = new GameObject("Mando").transform;
            gamepad.SetParent(sign, false);
            gamepad.localPosition = local;
            S.Spawn(gamepad, "Glifo", Panel("Madriguera_CartelGlifo", 0.13f, 0.13f), GlyphMaterial(gamepadPath), Vector3.zero, Quaternion.identity, 1f, local: true);
            KeyGlow(gamepad, new Vector2(0.13f, 0.13f));
            var label = PadLabel(gamepadPath);
            if (label != null)
                Label(gamepad, label, new Vector3(0f, 0f, 0.003f), new Vector2(0.09f, 0.06f), "#FFF3D6");
            gamepad.gameObject.SetActive(false);

            sign.gameObject.AddComponent<InputPromptSign>().Configure(keyboard.gameObject, gamepad.gameObject);
        }

        private static Material _keyCap;
        private static Material _keyGlow;

        /// <summary>Quad size relative to the badge; must match the material's _Scale.</summary>
        private const float KeyGlowScale = 2.2f;

        /// <summary>
        /// Bryan 2026-12-02: the key to press must call for attention. A glowing quad just behind the badge (GnoMore/KeyGlow): a cyan
        /// glow hugging the key's outline that breathes, a bright rim, a ring that pings outwards and a sheen sweeping across.
        /// Cyan on purpose: the one cool note on the warm gold paintings, like the door's button.
        /// </summary>
        private static void KeyGlow(Transform badge, Vector2 size)
        {
            if (_keyGlow == null)
            {
                const string path = "Assets/_Project/Materials/V2/M2_BrilloTecla.mat";
                var shader = Shader.Find("GnoMore/KeyGlow");
                _keyGlow = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (_keyGlow == null)
                {
                    _keyGlow = new Material(shader);
                    AssetDatabase.CreateAsset(_keyGlow, path);
                }
                else if (_keyGlow.shader != shader)
                    _keyGlow.shader = shader;
                _keyGlow.SetFloat("_Scale", KeyGlowScale);
                EditorUtility.SetDirty(_keyGlow);
            }

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "BrilloTecla";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(badge, false);
            // Just behind the key's face, in front of the canvas or board: the key covers the glow's middle. The badge is scaled
            // up to 2.3x on the paintings, so the offset stays tiny (at -0.004 the Jump key's glow ended behind the canvas).
            quad.transform.localPosition = new Vector3(0f, 0f, -0.0012f);
            quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            quad.transform.localScale = new Vector3(size.x * KeyGlowScale, size.y * KeyGlowScale, 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _keyGlow;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static string KeyName(string path)
        {
            if (string.IsNullOrEmpty(path))
                return "?";
            var key = path.Substring(path.LastIndexOf('/') + 1);
            return key switch
            {
                "space" => "Espacio",
                "leftShift" => "Mayús",
                "enter" => "Intro",
                "tab" => "Tab",
                _ => key.ToUpperInvariant(),
            };
        }

        /// <summary>Text drawn on the gamepad badge for shoulder / trigger / stick buttons (the face buttons and the d-pad are drawn).</summary>
        private static string PadLabel(string path)
        {
            if (string.IsNullOrEmpty(path))
                return "?";
            var key = path.Substring(path.LastIndexOf('/') + 1);
            return key switch
            {
                "leftShoulder" => "LB",
                "rightShoulder" => "RB",
                "leftTrigger" => "LT",
                "rightTrigger" => "RT",
                "leftStickPress" => "L3",
                "rightStickPress" => "R3",
                _ => null,
            };
        }

        /// <summary>A rounded, slightly uneven board (front at +Z), extruded: thickness t, corner radius rc.</summary>
        private static Mesh Plaque(string name, float w, float h, float t, float rc, int seed)
        {
            var outline = new List<Vector2>();
            const int perCorner = 6;
            Vector2[] corners = { new(w / 2 - rc, h / 2 - rc), new(-w / 2 + rc, h / 2 - rc), new(-w / 2 + rc, -h / 2 + rc), new(w / 2 - rc, -h / 2 + rc) };
            for (var c = 0; c < 4; c++)
            for (var i = 0; i <= perCorner; i++)
            {
                var a = (c * 90f + i * 90f / perCorner) * Mathf.Deg2Rad;
                var wob = 1f + 0.18f * Mathf.Sin(c * 2.1f + i * 0.9f + seed);
                outline.Add(corners[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rc * wob);
            }

            // Hand-cut edges: a little wave on the long sides.
            for (var i = 0; i < outline.Count; i++)
                outline[i] += new Vector2(0f, 0.004f * Mathf.Sin(outline[i].x * 37f + seed));
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var colours = new List<Color>();
            var n = outline.Count;
            // Front and back caps (fans), then the side band.
            foreach (var z in new[] { t / 2f, -t / 2f })
            {
                var start = vertices.Count;
                vertices.Add(new Vector3(0f, 0f, z));
                colours.Add(Color.white);
                foreach (var p in outline)
                {
                    vertices.Add(new Vector3(p.x, p.y, z));
                    colours.Add(Color.white);
                }

                for (var i = 0; i < n; i++)
                {
                    var a = start + 1 + i;
                    var b = start + 1 + (i + 1) % n;
                    if (z > 0f)
                        triangles.AddRange(new[] { start, b, a });
                    else
                        triangles.AddRange(new[] { start, a, b });
                }
            }

            var band = vertices.Count;
            foreach (var p in outline)
            {
                vertices.Add(new Vector3(p.x, p.y, t / 2f));
                vertices.Add(new Vector3(p.x, p.y, -t / 2f));
                colours.Add(new Color(0.75f, 0.6f, 0.5f));
                colours.Add(new Color(0.75f, 0.6f, 0.5f));
            }

            for (var i = 0; i < n; i++)
            {
                var a = band + i * 2;
                var b = band + (i + 1) % n * 2;
                triangles.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            // The front must face +Z (the reader).
            if (mesh.normals[1].z < 0f)
            {
                for (var i = 0; i < triangles.Count; i += 3)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
            }

            mesh.RecalculateBounds();
            return PlantMeshFactory.Save(mesh);
        }

        /// <summary>A flat textured quad facing +Z, UV 0..1.</summary>
        private static Mesh Panel(string name, float w, float h)
        {
            var mesh = new Mesh { name = $"{name}{Mathf.RoundToInt(w * 100f)}x{Mathf.RoundToInt(h * 100f)}" };
            mesh.SetVertices(new[] { new Vector3(-w / 2, -h / 2, 0f), new Vector3(w / 2, -h / 2, 0f), new Vector3(w / 2, h / 2, 0f), new Vector3(-w / 2, h / 2, 0f) });
            mesh.SetUVs(0, new[] { new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) });
            mesh.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
            mesh.SetNormals(new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
            // Front faces +Z: clockwise as seen by the reader (who looks along -Z, so +X is on their left and U runs mirrored).
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            return PlantMeshFactory.Save(mesh);
        }

        private static Material PictureMaterial(Pictogram picture)
        {
            var texture = SignPainter.Save($"{SignFolder}/T_Cartel_{picture}.png", SignPainter.Picture(picture));
            var material = WarmMat($"MadrigueraCartel{picture}", "#FFFFFF", "#D8C8B8");
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_MottleStrength", 0.04f);
            material.SetFloat("_RimDarken", 0f);
            return material;
        }

        private static Material GlyphMaterial(string path)
        {
            var key = string.IsNullOrEmpty(path) ? "none" : path.Substring(path.LastIndexOf('/') + 1);
            var device = path != null && path.StartsWith("<Mouse>") ? "Raton" : path != null && path.StartsWith("<Keyboard>") ? "Teclado" : "Mando";
            var texture = SignPainter.Save($"{SignFolder}/T_Glifo_{device}_{key}.png", SignPainter.Glyph(path));
            var material = WarmMat($"MadrigueraGlifo_{device}_{key}", "#FFFFFF", "#E0D0C0");
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_MottleStrength", 0f);
            material.SetFloat("_RimDarken", 0f);
            return material;
        }
    }

    /// <summary>
    /// Paints the sign pictures with signed distances (anti-aliased, ligne claire: ink outline 1st, flat colour fill on top):
    /// gnomes (red hat, cream beard, blue coat), logs, arrows, the cyan button mushroom and the round door.
    /// </summary>
    internal static class SignPainter
    {
        private static readonly Color Ink = new(0.165f, 0.133f, 0.22f);
        private static readonly Color Birch = new(0.95f, 0.87f, 0.69f);
        private static readonly Color Hat = new(0.78f, 0.22f, 0.18f);
        private static readonly Color Coat = new(0.25f, 0.36f, 0.66f);
        private static readonly Color Beard = new(0.97f, 0.94f, 0.86f);
        private static readonly Color Skin = new(0.95f, 0.7f, 0.55f);
        private static readonly Color Wood = new(0.72f, 0.47f, 0.27f);
        private static readonly Color Accent = new(0.95f, 0.55f, 0.12f);
        private static readonly Color Cyan = new(0.3f, 0.85f, 0.95f);

        private sealed class Canvas
        {
            public readonly int W, H;
            public readonly Color[] Px;
            public Canvas(int w, int h, Color fill)
            {
                W = w;
                H = h;
                Px = new Color[w * h];
                for (var i = 0; i < Px.Length; i++)
                    Px[i] = fill;
            }

            /// <summary>Fills the shape given by a signed distance (pixels, negative inside), grown by <paramref name="grow"/>.</summary>
            public void Fill(System.Func<Vector2, float> sdf, Color colour, float grow = 0f, Rect? bounds = null)
            {
                var b = bounds ?? new Rect(0, 0, W, H);
                var x0 = Mathf.Max(0, (int)b.xMin - 8);
                var x1 = Mathf.Min(W, (int)b.xMax + 8);
                var y0 = Mathf.Max(0, (int)b.yMin - 8);
                var y1 = Mathf.Min(H, (int)b.yMax + 8);
                for (var y = y0; y < y1; y++)
                for (var x = x0; x < x1; x++)
                {
                    var d = sdf(new Vector2(x + 0.5f, y + 0.5f)) - grow;
                    var cover = Mathf.Clamp01(0.5f - d / 1.2f);
                    if (cover <= 0f)
                        continue;
                    var i = y * W + x;
                    Px[i] = Color.Lerp(Px[i], colour, cover * colour.a);
                }
            }

            /// <summary>Ink outline then fill (ligne claire).</summary>
            public void Shape(System.Func<Vector2, float> sdf, Color colour, float line = 5f)
            {
                Fill(sdf, Ink, line);
                Fill(sdf, colour);
            }
        }

        // Signed distances (y grows upwards in the texture, so pictures are drawn the right way up).
        private static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;
        private static float Ellipse(Vector2 p, Vector2 c, Vector2 r)
        {
            var q = new Vector2((p.x - c.x) / r.x, (p.y - c.y) / r.y);
            return (q.magnitude - 1f) * Mathf.Min(r.x, r.y);
        }

        private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude - r;
        }

        private static float Box(Vector2 p, Vector2 c, Vector2 half, float round)
        {
            var d = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + Vector2.one * round;
            return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - round;
        }

        private static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            var pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            var pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            var pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            var s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            var d = Mathf.Min(Mathf.Min(Vector2.Dot(pq0, pq0), Vector2.Dot(pq1, pq1)), Vector2.Dot(pq2, pq2));
            var sg = Mathf.Min(Mathf.Min(s * (v0.x * e0.y - v0.y * e0.x), s * (v1.x * e1.y - v1.y * e1.x)), s * (v2.x * e2.y - v2.y * e2.x));
            return -Mathf.Sqrt(d) * Mathf.Sign(sg);
        }

        /// <summary>A gnome standing at <paramref name="foot"/>, <paramref name="size"/> pixels tall; arms up or one arm pointing.</summary>
        private static void Gnome(Canvas c, Vector2 foot, float size, bool armsUp = false, Vector2? point = null, float lean = 0f)
        {
            var u = size / 100f;
            Vector2 P(float x, float y) => foot + new Vector2(x + lean * y / 100f, y) * u;
            var area = new Rect(foot.x - 60 * u, foot.y - 5 * u, 120 * u, 115 * u);
            // Feet, body, arms, beard, face, nose, hat.
            c.Shape(p => Mathf.Min(Ellipse(p, P(-12, 4), new Vector2(11, 6) * u), Ellipse(p, P(12, 4), new Vector2(11, 6) * u)), new Color(0.35f, 0.22f, 0.15f));
            c.Shape(p => Ellipse(p, P(0, 28), new Vector2(26, 25) * u), Coat);
            if (armsUp)
                c.Shape(p => Mathf.Min(Capsule(p, P(-20, 40), P(-30, 72), 6 * u), Capsule(p, P(20, 40), P(30, 72), 6 * u)), Coat);
            if (point.HasValue)
                c.Shape(p => Capsule(p, P(18, 38), point.Value, 6 * u), Coat);
            c.Shape(p => Mathf.Min(Ellipse(p, P(0, 40), new Vector2(18, 20) * u), Triangle(p, P(-16, 44), P(16, 44), P(0, 14))), Beard, 4f);
            c.Shape(p => Ellipse(p, P(0, 56), new Vector2(16, 11) * u), Skin, 4f);
            c.Shape(p => Circle(p, P(0, 52), 7 * u), new Color(0.93f, 0.55f, 0.45f), 3f);
            c.Shape(p => Mathf.Min(Triangle(p, P(-24, 60), P(24, 60), P(6, 108)), Ellipse(p, P(0, 62), new Vector2(25, 6) * u)), Hat);
        }

        private static void Arrow(Canvas c, Vector2 from, Vector2 to, Color colour, float width = 7f)
        {
            var dir = (to - from).normalized;
            var side = new Vector2(-dir.y, dir.x);
            var head = to - dir * width * 3.2f;
            c.Shape(p => Mathf.Min(Capsule(p, from, head, width), Triangle(p, to, head + side * width * 2.6f, head - side * width * 2.6f)), colour, 4f);
        }

        /// <summary>An arc arrow through three points (quadratic), dashed.</summary>
        private static void ArcArrow(Canvas c, Vector2 a, Vector2 control, Vector2 b, Color colour)
        {
            const int dashes = 7;
            for (var i = 0; i < dashes; i++)
            {
                float t0 = i / (float)dashes, t1 = (i + 0.55f) / dashes;
                Vector2 Q(float t) => (1 - t) * (1 - t) * a + 2 * (1 - t) * t * control + t * t * b;
                var p0 = Q(t0);
                var p1 = Q(t1);
                if (i == dashes - 1)
                    Arrow(c, p0, b, colour, 6f);
                else
                    c.Shape(p => Capsule(p, p0, p1, 5f), colour, 3.5f);
            }
        }

        private static void Log(Canvas c, Vector2 centre, float length, float radius)
        {
            c.Shape(p => Box(p, centre, new Vector2(length / 2, radius), radius * 0.9f), Wood);
            c.Shape(p => Ellipse(p, centre + new Vector2(length / 2 - radius * 0.4f, 0), new Vector2(radius * 0.55f, radius * 0.92f)), new Color(0.93f, 0.76f, 0.5f), 4f);
            c.Fill(p => Mathf.Abs(Ellipse(p, centre + new Vector2(length / 2 - radius * 0.4f, 0), new Vector2(radius * 0.28f, radius * 0.5f))) - 2f, Ink);
        }

        private static void Ground(Canvas c, float y) => c.Fill(p => Box(p, new Vector2(c.W / 2f, y - 10), new Vector2(c.W * 0.44f, 8), 8), new Color(0.55f, 0.38f, 0.25f, 0.55f));

        internal static Color[] PictureFor(Pictogram picture, out int width, out int height)
        {
            const int w = 512, h = 320;
            width = w;
            height = h;
            var c = new Canvas(w, h, Birch);
            // A painted frame inside the panel.
            c.Fill(p => Mathf.Abs(Box(p, new Vector2(w / 2f, h / 2f), new Vector2(w / 2f - 12, h / 2f - 12), 18)) - 3.5f, new Color(0.55f, 0.36f, 0.22f));
            switch (picture)
            {
                case Pictogram.Jump:
                    Ground(c, 60);
                    Log(c, new Vector2(256, 92), 150, 34);
                    ArcArrow(c, new Vector2(110, 80), new Vector2(256, 300), new Vector2(400, 80), Accent);
                    Gnome(c, new Vector2(256, 160), 95, armsUp: true);
                    break;
                case Pictogram.Climb:
                    Ground(c, 60);
                    Gnome(c, new Vector2(200, 52), 100, armsUp: true);
                    Gnome(c, new Vector2(200, 130), 95);
                    c.Shape(p => Box(p, new Vector2(390, 150), new Vector2(70, 12), 6), Wood);
                    Arrow(c, new Vector2(290, 160), new Vector2(345, 215), Accent);
                    break;
                case Pictogram.Boost:
                    Ground(c, 60);
                    Gnome(c, new Vector2(180, 52), 100, armsUp: true);
                    Gnome(c, new Vector2(230, 175), 90, lean: 12f);
                    for (var i = 0; i < 3; i++)
                    {
                        var x = 175 + i * 22;
                        c.Fill(p => Capsule(p, new Vector2(x, 150), new Vector2(x + 6, 172), 3f), Ink);
                    }

                    Arrow(c, new Vector2(350, 70), new Vector2(350, 270), Accent);
                    break;
                case Pictogram.Mark:
                    Ground(c, 60);
                    Gnome(c, new Vector2(170, 52), 110, point: new Vector2(300, 215));
                    c.Shape(p => Mathf.Min(Circle(p, new Vector2(380, 230), 46), Triangle(p, new Vector2(352, 200), new Vector2(408, 200), new Vector2(380, 140))), Accent);
                    c.Fill(p => Mathf.Min(Capsule(p, new Vector2(380, 222), new Vector2(380, 252), 7f), Circle(p, new Vector2(380, 206), 6f)), Ink);
                    break;
                case Pictogram.Squash:
                    // Tower on the ledge -> boost -> the button squashes -> the round door opens.
                    c.Shape(p => Box(p, new Vector2(115, 105), new Vector2(80, 10), 6), Accent);
                    Gnome(c, new Vector2(115, 115), 62, armsUp: true);
                    Arrow(c, new Vector2(170, 170), new Vector2(205, 230), Accent, 6f);
                    c.Shape(p => Box(p, new Vector2(275, 210), new Vector2(60, 9), 6), Accent);
                    c.Shape(p => Mathf.Min(Ellipse(p, new Vector2(275, 226), new Vector2(40, 16)), Box(p, new Vector2(275, 220), new Vector2(40, 6), 3)), Cyan);
                    Gnome(c, new Vector2(275, 240), 60);
                    for (var i = -1; i <= 1; i += 2)
                    {
                        var s = i;
                        c.Fill(p => Capsule(p, new Vector2(275 + s * 52, 232), new Vector2(275 + s * 72, 244), 3.5f), Ink);
                    }

                    Arrow(c, new Vector2(335, 150), new Vector2(370, 120), Accent, 6f);
                    c.Shape(p => Mathf.Max(Circle(p, new Vector2(430, 110), 52), 62 - p.y), new Color(0.35f, 0.25f, 0.5f));
                    c.Shape(p => Mathf.Max(Mathf.Abs(Circle(p, new Vector2(430, 110), 52)) - 5f, 62 - p.y), Wood, 2f);
                    Ground(c, 60);
                    break;
            }

            return c.Px;
        }

        internal static (Color[] px, int w, int h) Picture(Pictogram picture) => (PictureFor(picture, out var w, out var h), w, h);

        /// <summary>The gamepad / mouse glyph: four face buttons (the pressed one lit), a d-pad (one arm lit), a mouse, or a blank badge.</summary>
        internal static (Color[] px, int w, int h) Glyph(string path)
        {
            const int size = 256;
            var key = string.IsNullOrEmpty(path) ? "" : path.Substring(path.LastIndexOf('/') + 1);
            var mouse = path != null && path.StartsWith("<Mouse>");
            if (path != null && path.EndsWith("/space"))
            {
                // The space bar: a long keycap with the space mark.
                var bar = new Canvas(size, size, Birch);
                bar.Shape(p => Box(p, new Vector2(128, 128), new Vector2(118, 46), 18), new Color(1f, 0.95f, 0.84f), 7f);
                bar.Fill(p => Mathf.Min(Capsule(p, new Vector2(70, 118), new Vector2(186, 118), 6f),
                    Mathf.Min(Capsule(p, new Vector2(70, 118), new Vector2(70, 146), 6f), Capsule(p, new Vector2(186, 118), new Vector2(186, 146), 6f))), Ink);
                return (bar.Px, size, size);
            }

            var c = new Canvas(size, size, mouse ? Birch : new Color(0.3f, 0.22f, 0.3f));
            var o = new Vector2(128, 128);
            var cream = new Color(1f, 0.95f, 0.84f);
            if (mouse)
            {
                c.Shape(p => Box(p, o + new Vector2(0, -6), new Vector2(62, 92), 58), cream, 7f);
                var left = key == "leftButton";
                c.Shape(p => Mathf.Max(Box(p, o + new Vector2(left ? -31 : 31, 46), new Vector2(29, 42), 18), Box(p, o + new Vector2(0, -6), new Vector2(60, 90), 56)),
                    Accent, 4f);
                c.Fill(p => Capsule(p, o + new Vector2(0, 30), o + new Vector2(0, 80), 4f), Ink);
                return (c.Px, size, size);
            }

            // Dark round badge.
            c.Fill(p => Circle(p, o, 120), Ink);
            c.Fill(p => Circle(p, o, 112), new Color(0.36f, 0.27f, 0.36f));
            string[] faces = { "buttonSouth", "buttonEast", "buttonNorth", "buttonWest" };
            Vector2[] dirs = { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) };
            var face = System.Array.IndexOf(faces, key);
            var pad = key.StartsWith("dpad") ? System.Array.IndexOf(new[] { "down", "right", "up", "left" }, key.Substring(key.LastIndexOf('/') + 1)) : -1;
            if (path != null && path.Contains("/dpad/"))
                pad = System.Array.IndexOf(new[] { "down", "right", "up", "left" }, key);
            if (face >= 0)
            {
                for (var i = 0; i < 4; i++)
                {
                    var centre = o + dirs[i] * 56;
                    c.Shape(p => Circle(p, centre, 26), i == face ? Accent : cream, 5f);
                }
            }
            else if (pad >= 0)
            {
                c.Shape(p => Mathf.Min(Box(p, o, new Vector2(30, 86), 8), Box(p, o, new Vector2(86, 30), 8)), cream, 5f);
                c.Fill(p => Box(p, o + dirs[pad] * 56, new Vector2(24, 24), 6), Accent);
            }

            return (c.Px, size, size);
        }

        /// <summary>Writes the picture as a PNG asset (sRGB, clamped, mipmapped) and returns the imported texture.</summary>
        internal static Texture2D Save(string path, (Color[] px, int w, int h) image)
        {
            var folder = System.IO.Path.GetDirectoryName(path)!.Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(folder)!.Replace('\\', '/'), System.IO.Path.GetFileName(folder));
            var texture = new Texture2D(image.w, image.h, TextureFormat.RGBA32, false);
            texture.SetPixels(image.px);
            texture.Apply();
            PngFiles.Write(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.sRGBTexture = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
                importer.alphaIsTransparency = false;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.maxTextureSize = 512;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }

    /// <summary>Checks and contact sheets for the door layout (run with unity command eval).</summary>
    public static class BurrowDoorTools
    {
        /// <summary>A contact sheet of the practice stations (bark trunks) close up and from a gnome's height.</summary>
        public static string StationsSheet(string path)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scene);
            Physics.SyncTransforms();
            return BurrowSculptTools.Render(path, new[]
            {
                (BurrowLayout.At(2.3f, BurrowLayout.StumpAngle - 6f, 0.9f), BurrowLayout.At(3.45f, BurrowLayout.StumpAngle, 0.7f), 55f),
                (BurrowLayout.At(2.5f, BurrowLayout.StoolAngle + 8f, 0.7f), BurrowLayout.At(3.5f, BurrowLayout.StoolAngle, 0.45f), 55f),
                (BurrowLayout.At(2.2f, BurrowLayout.LogAngle + 10f, 0.6f), BurrowLayout.At(3.2f, BurrowLayout.LogAngle, 0.25f), 55f),
                (BurrowLayout.At(2.9f, BurrowLayout.StumpAngle + 4f, 1.6f), BurrowLayout.At(3.45f, BurrowLayout.StumpAngle, 1.2f), 50f),
                (BurrowLayout.At(1.3f, 250f, 0.45f), BurrowLayout.At(4.2f, 70f, 1.1f), 75f),
                (BurrowLayout.At(1.8f, 95f, 1.3f), BurrowLayout.At(3.4f, 80f, 0.4f), 60f),
            });
        }

        /// <summary>A contact sheet of the props: hearth, mantel, pantry shelves, table, hammocks and the room towards the hearth.</summary>
        public static string PropsSheet(string path)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scene);
            Physics.SyncTransforms();
            return BurrowSculptTools.Render(path, new[]
            {
                (BurrowLayout.At(2.4f, 182f, 0.95f), BurrowLayout.At(4.3f, 182f, 0.75f), 62f),
                (BurrowLayout.At(3.0f, 180f, 1.2f), BurrowLayout.At(4.2f, 182f, 1.1f), 42f),
                (BurrowLayout.At(3.0f, 218f, 1.25f), BurrowLayout.At(4.5f, 218f, 1.2f), 50f),
                (BurrowLayout.At(2.1f, 160f, 0.75f), BurrowLayout.At(3.1f, 150f, 0.3f), 55f),
                (BurrowLayout.At(2.5f, 285f, 1.05f), BurrowLayout.At(4.4f, 285f, 0.8f), 62f),
                (BurrowLayout.At(1.5f, 20f, 1.3f), BurrowLayout.At(4.4f, 190f, 1.0f), 75f),
            });
        }

        /// <summary>Paints every deed of the gallery to PNGs in a folder (outside the assets), for a quick look without rebuilding.</summary>
        public static string PaintPreview(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            foreach (var (deed, _, _, width, height, _) in BurrowLayout.Gallery)
            {
                var (px, w, h) = DeedPainter.Paint(deed, width / height);
                var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
                texture.SetPixels(px);
                texture.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, $"{deed}.png"), texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }

            return "ok";
        }

        /// <summary>Raycast checks of the way out: ledge and button heights, headroom, other steps near the button, the doorway.</summary>
        public static string Route()
        {
            var sb = new System.Text.StringBuilder();
            Physics.SyncTransforms();
            var hits = new RaycastHit[32];
            float Cast(Vector3 p, float from, Vector3 dir, out string name)
            {
                name = "-";
                var n = Physics.RaycastNonAlloc(new Vector3(p.x, from, p.z), dir, hits, 5f, ~0, QueryTriggerInteraction.Ignore);
                var best = dir.y < 0f ? -9f : 99f;
                for (var i = 0; i < n; i++)
                    if (dir.y < 0f ? hits[i].point.y > best : hits[i].point.y < best)
                    {
                        best = hits[i].point.y;
                        name = hits[i].collider.name;
                    }

                return best;
            }

            // The key trunk: its top must be out of reach of a jump, a tower of two and a boost, and exactly a tower of three.
            var c = BurrowLayout.Centre;
            var top = Cast(c + new Vector3(0.05f, 0f, 0.05f), 2.4f, Vector3.down, out var nm);
            sb.AppendLine($"trunk top: {top:0.000} m on {nm} (design {BurrowLayout.TrunkTop})");
            var rim = Cast(c + new Vector3(BurrowLayout.TrunkRadius * 0.9f, 0f, 0f), 2.4f, Vector3.down, out nm);
            sb.AppendLine($"trunk rim: {rim:0.000} m on {nm}");
            var outside = Cast(c + new Vector3(BurrowLayout.TrunkRadius * 1.04f + 0.03f, 0f, 0f), 2.4f, Vector3.down, out nm);
            sb.AppendLine($"just outside the trunk: {outside:0.000} m on {nm} (the floor, or the foot ring under the step height)");
            foreach (var (move, reach) in new[] { ("jump", BurrowLayout.Jump), ("tower of two", BurrowLayout.TowerOfTwo), ("boost", BurrowLayout.Boost),
                         ("tower of three", BurrowLayout.TowerOfThree) })
                sb.AppendLine($"  {move} ({reach:0.00} m) reaches the top: {(reach + 0.005f >= top ? "YES" : "no")}");
            sb.AppendLine($"headroom over the trunk: {Cast(c, top + 0.05f, Vector3.up, out nm):0.00} m ({nm}); a tower of three is about {BurrowLayout.TowerOfThree + 0.4f:0.00} m tall");
            var key = Cast(BurrowLayout.KeyStart, 1f, Vector3.down, out nm);
            sb.AppendLine($"key cushion floor: {key:0.000} m on {nm}");

            // Shortcut scan: walkable tops from jump height to the trunk top within 2 m of the trunk, other than the trunk itself
            // (a step there would let a shorter tower reach the socket).
            var steps = new SortedDictionary<string, string>();
            var axis = new Vector2(c.x, c.z);
            for (var a = 0f; a < 360f; a += 2f)
            for (var r = 0.3f; r <= 2.2f; r += 0.05f)
            {
                var p = BurrowLayout.At(r, a, 0f);
                var n = Physics.RaycastNonAlloc(new Vector3(p.x, 2.4f, p.z), Vector3.down, hits, 3f, ~0, QueryTriggerInteraction.Ignore);
                for (var i = 0; i < n; i++)
                {
                    var h = hits[i];
                    if (h.normal.y < 0.7f || h.point.y < BurrowLayout.Jump + 0.01f || h.point.y > BurrowLayout.TrunkTop + 0.05f
                        || h.collider.name == BurrowLayout.TrunkColliderName || h.collider is CharacterController)
                        continue;
                    var k = $"{h.collider.name} at {h.point.y:0.00} m";
                    if (!steps.ContainsKey(k))
                        steps[k] = $"angle {a:0}, {Vector2.Distance(new Vector2(p.x, p.z), axis):0.00} m from the trunk";
                }
            }

            sb.AppendLine($"other walkable tops above {BurrowLayout.Jump} m within 2.2 m of the trunk: {(steps.Count == 0 ? "none" : steps.Count.ToString())}");
            foreach (var pair in steps)
                sb.AppendLine($"  {pair.Key} ({pair.Value})");

            // The doorway: gnome and camper capsules walk out with the leaf open (collider off) and closed.
            var leaf = GameObject.Find("HojaColision");
            var from = BurrowLayout.At(3.4f, BurrowLayout.DoorAngle, 0f);
            var to = BurrowLayout.At(6.4f, BurrowLayout.DoorAngle, 0f);
            var dir = (to - from).normalized;
            foreach (var closed in new[] { false, true })
            {
                if (leaf != null)
                    leaf.GetComponent<Collider>().enabled = closed;
                Physics.SyncTransforms();
                foreach (var (radius, height, who) in new[] { (0.19f, 0.4f, "gnome"), (0.3f, 1.8f, "camper") })
                foreach (var lateral in new[] { -0.3f, 0f, 0.3f })
                {
                    var side = new Vector3(-dir.z, 0f, dir.x) * lateral;
                    var p0 = from + side + Vector3.up * (radius + 0.06f);
                    var p1 = from + side + Vector3.up * (height - radius);
                    var blocked = Physics.CapsuleCast(p0, p1, radius, dir, out var hit, (to - from).magnitude, ~0, QueryTriggerInteraction.Ignore);
                    sb.AppendLine($"door {(closed ? "closed" : "open")}: {who} {lateral:+0.0;-0.0;0.0} m -> " +
                        (blocked ? $"stopped by {hit.collider.name} after {hit.distance:0.00} m" : "out"));
                }
            }

            if (leaf != null)
                leaf.GetComponent<Collider>().enabled = true;
            Physics.SyncTransforms();
            return sb.ToString();
        }

        /// <summary>Two sheets: the room and the door (1), the signs on keyboard and gamepad and the open door (2).</summary>
        public static string Sheets(string pathRoom, string pathSigns)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scene);
            Physics.SyncTransforms();
            var d = BurrowLayout.DoorAngle;
            var room = new (Vector3 eye, Vector3 at, float fov)[]
            {
                (BurrowLayout.At(2.9f, 185f, 1.15f), BurrowLayout.At(4.4f, 345f, 1.1f), 72f),
                (BurrowLayout.At(2.0f, 215f, 1.35f), BurrowLayout.At(4.4f, 70f, 1.45f), 74f),
                (BurrowLayout.At(1.9f, 350f, 1.2f), BurrowLayout.At(4.4f, 352f, 1.7f), 74f),
                (BurrowLayout.At(2.6f, 200f, 0.5f), BurrowLayout.Centre + Vector3.up * 3.1f, 70f),
                (BurrowLayout.At(8.5f, d - 6f, 1.3f), BurrowLayout.At(4.7f, d, 0.85f), 55f),
                (BurrowLayout.At(2.2f, 290f, 1.3f), BurrowLayout.At(4.4f, 215f, 1.1f), 75f),
            };
            var first = BurrowSculptTools.Render(pathRoom, room);

            var signs = Object.FindObjectsByType<InputPromptSign>(FindObjectsSortMode.None);
            void Pad(bool on)
            {
                foreach (var sign in signs)
                {
                    sign.transform.Find("Teclado")?.gameObject.SetActive(!on);
                    sign.transform.Find("Mando")?.gameObject.SetActive(on);
                }
            }

            (Vector3, Vector3, float) Close(float angle, float height) =>
                (BurrowLayout.At(2.75f, angle, height + 0.05f), BurrowLayout.At(4.6f, angle, height), 38f);
            var hinge = GameObject.Find("Bisagra");
            var closed = hinge != null ? hinge.transform.localRotation : Quaternion.identity;
            var second = "";
            try
            {
                // Top row keyboard, bottom row gamepad (rendered in two passes into one sheet).
                Pad(false);
                var g = BurrowLayout.Gallery;
                BurrowSculptTools.Render(pathSigns + ".teclado.png", new[]
                {
                    Close(g[0].angle, g[0].y), Close(g[1].angle, g[1].y), Close(g[2].angle, g[2].y),
                    (BurrowLayout.At(3.3f, g[3].angle + 6f, 1.3f), BurrowLayout.At(4.6f, g[3].angle, g[3].y), 42f),
                    (BurrowLayout.At(2.7f, d + 4f, 0.8f), BurrowLayout.At(4.5f, d, BurrowLayout.DoorCentreY), 45f),
                });
                Pad(true);
                if (hinge != null)
                    hinge.transform.localRotation = closed * Quaternion.Euler(0f, -100f, 0f);
                Physics.SyncTransforms();
                second = BurrowSculptTools.Render(pathSigns, new[]
                {
                    Close(g[0].angle, g[0].y), Close(g[1].angle, g[1].y), Close(g[2].angle, g[2].y), Close(g[3].angle, g[3].y),
                    (BurrowLayout.At(2.2f, d + 8f, 1.1f), BurrowLayout.At(4.6f, d, 0.8f), 70f),
                    (BurrowLayout.At(8.5f, d + 4f, 1.3f), BurrowLayout.At(4.7f, d, 0.85f), 60f),
                });
            }
            finally
            {
                Pad(false);
                if (hinge != null)
                    hinge.transform.localRotation = closed;
            }

            return first + " | " + second;
        }
    }
}
