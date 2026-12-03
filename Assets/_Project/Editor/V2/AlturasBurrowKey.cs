// V2 editor tool: the burrow's key puzzle (Bryan 2026-12-01: "en el centro el tronco que requiere una torre de 3 gnomos; para abrir
// la puerta hay que subir el champiñón a lo alto del tronco, formando la torre y pasándoselo de mano en mano"). A tall trunk in the
// middle of the room, a tower of three high, with a cyan socket on top; the key mushroom waits on a moss cushion by the hearth side.
// Runtime: BurrowKeySlot (socket, master client object, opens the BurrowDoor), BurrowKey (marker) and, in look-dev, BurrowKeyLookDev.
// Collision: the trunk is a StraightStump in DoorColliders (AlturasBurrowDoor.cs); measure it with BurrowDoorTools.Route().
using BetterTogether.Diagnostics;
using BetterTogether.Environment;
using Fusion;
using UnityEditor;
using UnityEngine;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class BurrowLayout
    {
        /// <summary>Top of the key trunk: exactly a tower of three (a jump, a tower of two and a boost fall short).</summary>
        internal const float TrunkTop = TowerOfThree;
        /// <summary>Radius of the trunk's straight body (the collider is 4 % wider, the foot ring 25 %).</summary>
        internal const float TrunkRadius = 0.4f;
        internal const float TrunkFootRadius = TrunkRadius * 1.25f;
        internal const string TrunkColliderName = "TroncoLlave";
        /// <summary>How deep the key sits in the socket on top of the trunk.</summary>
        internal const float SocketDepth = 0.03f;

        /// <summary>The key mushroom's cushion: on the rug, on the far side of the trunk from the door (seen past the trunk).</summary>
        internal const float KeyAngle = 205f;
        internal const float KeyRadius = 1.35f;
        internal const float KeyCushionRadius = 0.2f;
        internal const float KeyCushionTop = 0.06f;
        internal static Vector3 KeyStart => At(KeyRadius, KeyAngle, 0f);
        /// <summary>Where the base of the key tower stands (bots): on the floor beside the trunk's foot, on the key's side.</summary>
        internal static Vector3 TowerFoot => Centre + (KeyStart - Centre).normalized * (TrunkFootRadius + 0.27f);
        /// <summary>On the clearing's grass outside the door (bots leave the burrow there once it is open).</summary>
        internal static Vector3 DoorOutside => At(OuterRadius + 1.4f, DoorAngle, 0f);
    }

    internal static partial class AlturasDressing
    {
        private static Material _keyStem;

        /// <summary>The central trunk with its socket, the gold tower marks and the key mushroom on its cushion (door layout).</summary>
        private static void BurrowKeyTrunk(Transform house, BurrowDoor door)
        {
            _keyStem ??= WarmMat("MadrigueraLlavePie", "#FFF3D6", "#D9B98C");
            var c = BurrowLayout.Centre;
            var r = BurrowLayout.TrunkRadius;
            var top = BurrowLayout.TrunkTop;
            var root = new GameObject("TroncoCentral").transform;
            root.SetParent(house);
            root.position = c;

            // The trunk: the same furrowed bark trunk as the stool and the stump (AlturasBurrowProps.StationsV2), rings on the cut.
            PropMaterials();
            _barkTrunk ??= EarthPlant("MadrigueraTroncoCorteza", "#6A4028", "#A2683E");
            BakeLight(S.Spawn(root, "Corteza", BarkTrunk("Madriguera_TroncoLlaveCorteza", r, top, 0.5f, 13), _barkTrunk, c, Quaternion.Euler(0f, 40f, 0f), 1f),
                BarkShade);
            CutFace(root, new Vector3(0f, top, 0f), Quaternion.identity, r * 0.95f);
            // The socket: a knotted root ring round a dark hollow, cyan while it waits for the key.
            var ring = RootRing(0.15f, 0.035f, 21);
            S.Spawn(root, "Engaste", PlantMeshFactory.Tube("Madriguera_EngasteLlave", ring.spine, ring.radii, 8), _inRoot,
                c + Vector3.up * (top + 0.01f), Quaternion.LookRotation(Vector3.up), 1f);
            Ball(root, "Hueco", c + Vector3.up * (top + 0.004f), 0.12f, _doorTunnel).localScale = new Vector3(0.24f, 0.012f, 0.24f);
            // Three gold pips up the side that faces the door: a tower of three (the paintings number their steps the same way).
            var towardsDoor = BurrowLayout.At(1f, BurrowLayout.DoorAngle, 0f) - c;
            towardsDoor.y = 0f;
            towardsDoor.Normalize();
            for (var i = 0; i < 3; i++)
                Ball(root, "Marca", c + towardsDoor * (r * 1.02f) + Vector3.up * (0.3f + i * 0.36f), 0.04f, _burrowGold);

            var empty = new GameObject("BrilloVacio").transform;
            empty.SetParent(root);
            HaloAt(empty, c + Vector3.up * (top + 0.12f), 0.42f, _haloButton);
            for (var i = 0; i < 5; i++)
            {
                var a = i * 72f * Mathf.Deg2Rad;
                Ball(empty, "Espora", c + new Vector3(Mathf.Cos(a) * 0.2f, top + 0.18f + (i % 2) * 0.12f, Mathf.Sin(a) * 0.2f), 0.018f, _buttonGlow);
            }

            var full = new GameObject("BrilloLleno").transform;
            full.SetParent(root);
            HaloAt(full, c + Vector3.up * (top + 0.2f), 0.75f, _haloHoney);
            full.gameObject.SetActive(false);   // lit by BurrowKeySlot once the key is in

            // The socket's logic lives on the trunk's collider, so the interactor's aim (collider -> parents) finds it.
            var collider = GameObject.Find(BurrowLayout.TrunkColliderName);
            if (collider == null)
            {
                Debug.LogWarning($"[AlturasBurrowKey] No {BurrowLayout.TrunkColliderName} collider: the socket goes on the visual trunk.");
                collider = root.gameObject;
            }

            var pin = new GameObject("PuntoLlave").transform;
            pin.SetParent(collider.transform);
            pin.SetPositionAndRotation(c + Vector3.up * (top - BurrowLayout.SocketDepth), Quaternion.LookRotation(towardsDoor));
            // For the bots: the base of the tower stands on the key's side of the trunk; outside the door is the way out.
            var foot = new GameObject("PieTorre").transform;
            foot.SetParent(collider.transform);
            foot.position = BurrowLayout.TowerFoot;
            var exit = new GameObject("SalidaPuerta").transform;
            exit.SetParent(collider.transform);
            exit.position = BurrowLayout.DoorOutside;
            MasterClientObject(collider);
            var slot = collider.TryGetComponent<BurrowKeySlot>(out var existing) ? existing : collider.AddComponent<BurrowKeySlot>();
            slot.Configure(pin, door, empty.gameObject, full.gameObject, foot, exit);

            // The key mushroom on its moss cushion.
            var start = BurrowLayout.KeyStart;
            Ball(root, "CojinMusgo", start + Vector3.up * (BurrowLayout.KeyCushionTop * 0.5f), BurrowLayout.KeyCushionRadius, _burrowMoss).localScale =
                new Vector3(BurrowLayout.KeyCushionRadius * 2f, BurrowLayout.KeyCushionTop, BurrowLayout.KeyCushionRadius * 2f);
            // In a match the key is a networked Carryable, made after the level is laid out (NetworkKey, from AlturasTutorialBuilder).
            if (BurrowLayout.ForceInNetwork)
                return;
            var key = KeyMushroom(new GameObject("LlaveChampinon").transform, house);
            key.position = start + Vector3.up * BurrowLayout.KeyCushionTop;
            key.rotation = Quaternion.LookRotation(-towardsDoor);
            key.gameObject.AddComponent<BurrowKey>();
            key.gameObject.AddComponent<BurrowKeyLookDev>().Configure(slot);
        }

        /// <summary>
        /// The match's key: a copy of the matches item (Prefabs/Items/Matches: NetworkObject, NetworkTransform, Carryable for one gnome,
        /// Rigidbody, box collider, Carryable layer) unpacked into the scene, its matchbox look and logic swapped for the mushroom and
        /// <see cref="BurrowKey"/>, flagged as a master client object like the slot (the same authority pins it). On its cushion. Called
        /// by AlturasTutorialBuilder after the level's layers are set (the Carryable layer stays out of the NavMesh bake).
        /// </summary>
        internal static GameObject NetworkKey(Transform parent)
        {
            const string prefabPath = "Assets/_Project/Prefabs/Items/Matches.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[AlturasBurrowKey] {prefabPath} not found: no key in the match.");
                return null;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "LlaveChampinon";
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var matches = go.GetComponent<BetterTogether.Fireplace.Matches>();
            if (matches != null)
                Object.DestroyImmediate(matches);
            for (var i = go.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(go.transform.GetChild(i).gameObject);

            var carryable = new SerializedObject(go.GetComponent<BetterTogether.Interaction.Carryable>());
            carryable.FindProperty("_displayName").stringValue = "champi\u00f1\u00f3n";
            carryable.ApplyModifiedPropertiesWithoutUndo();
            // The box round the mushroom (pivot at the foot of the stem): stem 0.1 m, cap 0.24 m wide and 0.09 m tall.
            var box = go.GetComponent<BoxCollider>();
            box.size = new Vector3(0.24f, 0.19f, 0.24f);
            box.center = new Vector3(0f, 0.095f, 0f);
            go.AddComponent<BurrowKey>();
            SetMasterClient(go.GetComponent<NetworkObject>());

            KeyMushroom(go.transform, parent);
            var towardsDoor = BurrowLayout.At(1f, BurrowLayout.DoorAngle, 0f) - BurrowLayout.Centre;
            towardsDoor.y = 0f;
            go.transform.SetPositionAndRotation(BurrowLayout.KeyStart + Vector3.up * BurrowLayout.KeyCushionTop, Quaternion.LookRotation(-towardsDoor.normalized));
            // The visuals take the item's layer (the interactor's aim and the camera treat the whole item alike).
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = go.layer;
            return go;
        }

        /// <summary>The key's look: a fat cyan mushroom with white spots (the old button's colours), its pivot at the foot of the stem.</summary>
        private static Transform KeyMushroom(Transform key, Transform parent)
        {
            if (key.parent == null)
                key.SetParent(parent);
            const float stem = 0.09f, capR = 0.11f, capH = 0.08f;
            S.Spawn(key, "Pie", PlantMeshFactory.Lathe("Madriguera_LlavePie", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.045f, 0f), new Vector2(0.036f, stem * 0.5f), new Vector2(0.032f, stem + 0.01f), new Vector2(0f, stem + 0.01f),
            }, 14), _keyStem, Vector3.zero, Quaternion.identity, 1f, local: true);
            S.Spawn(key, "Sombrero", PlantMeshFactory.Lathe("Madriguera_LlaveSombrero", new[]
            {
                new Vector2(0f, 0f), new Vector2(capR * 0.95f, 0f), new Vector2(capR * 1.08f, capH * 0.35f), new Vector2(capR * 0.95f, capH * 0.8f),
                new Vector2(capR * 0.6f, capH * 1.02f), new Vector2(0f, capH * 1.08f),
            }, 20), _buttonGlow, new Vector3(0f, stem, 0f), Quaternion.identity, 1f, local: true);
            foreach (var (x, y, z, s) in new[] { (0.05f, 0.06f, 0.03f, 0.02f), (-0.045f, 0.055f, 0.025f, 0.017f), (0.0f, 0.07f, -0.05f, 0.019f), (-0.02f, 0.085f, 0.0f, 0.014f) })
                Ball(key, "Mota", key.TransformPoint(new Vector3(x, stem + y, z)), s, _inStone);
            HaloAt(key, key.position + Vector3.up * (stem + 0.05f), 0.32f, _haloButton);
            return key;
        }

        /// <summary>A scene NetworkObject arbitrated by the master client (it migrates), like the hiding spots.</summary>
        private static void MasterClientObject(GameObject go)
        {
            if (go.GetComponent<NetworkObject>() != null)
                return;
            SetMasterClient(go.AddComponent<NetworkObject>());
        }

        /// <summary>Flags a NetworkObject as arbitrated by the master client (it migrates), never destroyed when its authority leaves.</summary>
        private static void SetMasterClient(NetworkObject networkObject)
        {
            if (networkObject == null)
                return;
            var flags = new SerializedObject(networkObject).FindProperty("Flags");
            if (flags == null)
                return;
            flags.intValue |= (int)NetworkObjectFlags.MasterClientObject;
            flags.intValue &= ~(int)NetworkObjectFlags.AllowStateAuthorityOverride;
            flags.intValue &= ~(int)NetworkObjectFlags.DestroyWhenStateAuthorityLeaves;
            flags.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    /// <summary>Checks and the review sheet of the key puzzle (unity command eval).</summary>
    public static class BurrowKeyTools
    {
        /// <summary>
        /// One sheet: the room round the trunk, the trunk and the key, the Tower, Pass and Place paintings and the painted door. Returns the
        /// route measurements (BurrowDoorTools.Route) and the sheet's path.
        /// </summary>
        public static string Sheet(string path)
        {
            var route = BurrowDoorTools.Route();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scene);
            Physics.SyncTransforms();
            var c = BurrowLayout.Centre;
            var g = BurrowLayout.Gallery;
            (Vector3, Vector3, float) Close(int i) =>
                (BurrowLayout.At(BurrowLayout.InnerRadius - 2.1f, g[i].angle, g[i].y - 0.1f), BurrowLayout.At(4.6f, g[i].angle, g[i].y), 48f);
            var views = new (Vector3 eye, Vector3 at, float fov)[]
            {
                (BurrowLayout.At(3.6f, 245f, 1.5f), c + Vector3.up * 0.9f, 74f),
                Close(0),
                Close(1),
                Close(2),
                Close(3),
                (BurrowLayout.At(2.6f, BurrowLayout.DoorAngle + 5f, 0.85f), BurrowLayout.At(4.5f, BurrowLayout.DoorAngle,
                    BurrowLayout.DoorCentreY), 46f),
            };
            // The look-dev walker would stand in front of the trunk: hide it for the sheet.
            var walker = Object.FindFirstObjectByType<BetterTogether.Diagnostics.HeightTestWalker>();
            if (walker != null)
                walker.gameObject.SetActive(false);
            var folder = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
                System.IO.Directory.CreateDirectory(folder);
            try
            {
                return route + "\n" + BurrowSculptTools.Render(path, views);
            }
            finally
            {
                if (walker != null)
                    walker.gameObject.SetActive(true);
            }
        }
    }
}
