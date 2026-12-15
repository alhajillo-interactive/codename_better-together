using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// One humanoid reference avatar for every Mixamo source of the camper's animations (manual 1.1, stage 3 of
    /// Docs/animacion-ik). The Mixamo downloads carry no skin, so Unity built each avatar from the first frame of its own clip:
    /// every source had a different "T-pose" and its muscle curves were offset by it. This tool forces a real T-pose on the
    /// skeleton of the reference FBX (legs straight down, feet flat with the pitch they have in the standing idle, arms and
    /// fingers horizontal, hips/spine/neck/head upright) and points every other source at that avatar (Copy From Other Avatar).
    /// The unified avatar is kept as a separate, not-yet-applied step (it moves the approved poses); the import settings step
    /// (compression off, Loop Pose on the cycles, kick avatar) is applied. After either, rebuild the clips (Generar animaciones
    /// del campista final).
    /// </summary>
    public static class CampistaMixamoAvatarSetup
    {
        private const string Folder = "Assets/_Project/Models/CampistaAnimations/Mixamo/";
        private const string ReferencePath = Folder + "mx_reposo.fbx";

        // Kick: animated on the camper's own Blender rig (extra Armature root, other proportions), so it cannot copy the Mixamo
        // skeleton; it keeps its own stored human description, now owned by its own avatar instead of a missing one.
        private const string KickPath = "Assets/_Project/Models/CampistaAnimations/campista_kick.fbx";

        // Sources whose clip is a cycle (Loop Time already on): they also get Loop Pose.
        private static readonly HashSet<string> Cycles = new HashSet<string>
        {
            "mx_reposo", "mx_andar", "mx_correr_borracho", "mx_correr_lento", "mx_caida", "mx_cargar",
        };

        /// <summary>
        /// Import settings only (applied): compression off on every source, Loop Pose on the cycles, and the kick owning its
        /// avatar instead of copying one that no longer exists. Avatars and muscle curves of the Mixamo sources are unchanged.
        /// </summary>
        [MenuItem("GnoMore/V2/Campista/Ajustes de importación de Mixamo")]
        public static void ApplyImportSettings()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Folder.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is ModelImporter importer)
                {
                    Configure(importer, System.IO.Path.GetFileNameWithoutExtension(path));
                    importer.SaveAndReimport();
                }
            }

            FixKick();
            Debug.Log("[CampistaMixamoAvatar] Import settings applied to the Mixamo sources and the kick.");
        }

        /// <summary>
        /// One T-pose avatar for every Mixamo source (NOT applied yet): it shifts every approved pose, because the builder's
        /// pose tables were tuned on top of the per-file avatars (test 12: mean 5-18° per state, up to 119°). Run it only
        /// together with a retune of the tables in CampistaFinalAnimationBuilder.
        /// </summary>
        [MenuItem("GnoMore/V2/Campista/Unificar avatar de Mixamo (T-pose, cambia las poses)")]
        public static void Apply()
        {
            var reference = (ModelImporter)AssetImporter.GetAtPath(ReferencePath);
            if (reference == null)
            {
                Debug.LogError("[CampistaMixamoAvatar] No reference model at " + ReferencePath);
                return;
            }

            // 1. Reference: its own avatar, built from the forced T-pose.
            var description = reference.humanDescription;
            description.skeleton = EnforceTPose(description);
            reference.humanDescription = description;
            reference.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            Configure(reference, "mx_reposo");
            reference.SaveAndReimport();
            var avatar = AssetDatabase.LoadAssetAtPath<Avatar>(ReferencePath);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogError("[CampistaMixamoAvatar] The reference avatar is not a valid humanoid.");
                return;
            }

            // 2. Every other Mixamo source copies it.
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Folder.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path == ReferencePath || !(AssetImporter.GetAtPath(path) is ModelImporter importer))
                    continue;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatar;
                Configure(importer, System.IO.Path.GetFileNameWithoutExtension(path));
                importer.SaveAndReimport();
            }

            FixKick();
            Debug.Log("[CampistaMixamoAvatar] Reference avatar (T-pose) in " + ReferencePath + "; Mixamo sources copy it.");
        }

        // Kick: same human description it already had, but its own avatar (the copied one no longer exists).
        private static void FixKick()
        {
            if (!(AssetImporter.GetAtPath(KickPath) is ModelImporter kick))
                return;
            var kickDescription = kick.humanDescription;
            kick.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            kick.humanDescription = kickDescription;
            Configure(kick, "campista_kick");
            kick.SaveAndReimport();
        }

        private static void Configure(ModelImporter importer, string name)
        {
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                if (Cycles.Contains(name))
                {
                    clip.loopTime = true;
                    clip.loopPose = true;
                }
            }

            importer.clipAnimations = clips;
        }

        // ------------------------------------------------------------------ T-pose

        /// <summary>
        /// Returns the description's skeleton with a T-pose: the stored pose (the first frame of the standing idle) rebuilt as
        /// transforms, each limb turned by the smallest rotation that points it in its T-pose direction (so bone roll stays
        /// natural: knees forward, palms down), the body upright, and the hips lowered or raised so the toes stay where they
        /// touch the ground in the idle.
        /// </summary>
        private static SkeletonBone[] EnforceTPose(HumanDescription description)
        {
            var skeleton = description.skeleton;
            var bones = new Dictionary<string, Transform>();
            // The model's own node pose (the first frame of the idle, as Mixamo exports it without skin) is the starting point, so the
            // tool gives the same result however many times it runs.
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ReferencePath)).transform;
            try
            {
                root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    bones[t.name] = t;
                bones[skeleton[0].name] = root;
                for (var i = 1; i < skeleton.Length; i++)
                {
                    if (!bones.TryGetValue(skeleton[i].name, out var t))
                    {
                        Debug.LogError("[CampistaMixamoAvatar] Bone missing in the model: " + skeleton[i].name);
                        return skeleton;
                    }

                }

                Debug.Log("[CampistaMixamoAvatar] Source pose: hips " + bones["mixamorig:Hips"].localPosition.ToString("F4") + " "
                    + bones["mixamorig:Hips"].localRotation.ToString("F4"));

                var human = new Dictionary<string, Transform>();
                foreach (var h in description.human)
                {
                    if (bones.TryGetValue(h.boneName, out var t))
                        human[h.humanName] = t;
                }

                Transform H(string name) => human.TryGetValue(name, out var t) ? t : null;
                var toesBefore = (H("LeftToes").position.y + H("RightToes").position.y) * 0.5f;

                // Foot pitch in the standing idle (ankle above the ball of the foot): that is what "flat on the ground" means
                // for this skeleton.
                var pitch = 0f;
                foreach (var side in new[] { "Left", "Right" })
                {
                    var d = H(side + "Toes").position - H(side + "Foot").position;
                    pitch += Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) * 0.5f;
                }

                // Character side: +X or -X for the left limbs, read from the skeleton.
                var left = Mathf.Sign(H("LeftUpperLeg").position.x - H("RightUpperLeg").position.x) * Vector3.right;
                var footDir = new Vector3(0f, -Mathf.Sin(pitch), Mathf.Cos(pitch));

                // Body upright, facing +Z.
                foreach (var name in new[] { "Hips", "Spine", "Chest", "UpperChest", "Neck", "Head" })
                {
                    var t = H(name);
                    if (t != null)
                        t.rotation = Quaternion.identity;
                }

                foreach (var side in new[] { "Left", "Right" })
                {
                    var outward = side == "Left" ? left : -left;
                    Aim(H(side + "UpperLeg"), H(side + "LowerLeg"), Vector3.down);
                    Aim(H(side + "LowerLeg"), H(side + "Foot"), Vector3.down);
                    Aim(H(side + "Foot"), H(side + "Toes"), footDir);
                    var toes = H(side + "Toes");
                    if (toes != null && toes.childCount > 0)
                        Aim(toes, toes.GetChild(0), Vector3.forward);
                    Aim(H(side + "Shoulder"), H(side + "UpperArm"), outward);
                    Aim(H(side + "UpperArm"), H(side + "LowerArm"), outward);
                    Aim(H(side + "LowerArm"), H(side + "Hand"), outward);
                    Aim(H(side + "Hand"), H(side + " Middle Proximal"), outward);
                    foreach (var finger in new[] { "Index", "Middle", "Ring", "Little" })
                    {
                        Aim(H(side + " " + finger + " Proximal"), H(side + " " + finger + " Intermediate"), outward);
                        Aim(H(side + " " + finger + " Intermediate"), H(side + " " + finger + " Distal"), outward);
                    }
                }

                // Hips centred over the feet, at the height that keeps the toes on the idle's ground.
                var hips = H("Hips");
                var toesAfter = (H("LeftToes").position.y + H("RightToes").position.y) * 0.5f;
                var p = hips.position;
                hips.position = new Vector3(0f, p.y + toesBefore - toesAfter, 0f);

                var result = new SkeletonBone[skeleton.Length];
                for (var i = 0; i < skeleton.Length; i++)
                {
                    var t = bones[skeleton[i].name];
                    result[i] = skeleton[i];
                    if (i == 0)
                        continue;
                    result[i].position = t.localPosition;
                    result[i].rotation = t.localRotation;
                }

                return result;
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
            }
        }

        // Turns the bone by the smallest rotation that points it (toward its child) along the direction.
        private static void Aim(Transform bone, Transform child, Vector3 direction)
        {
            if (bone == null || child == null)
                return;
            var current = child.position - bone.position;
            if (current.sqrMagnitude < 1e-10f)
                return;
            bone.rotation = Quaternion.FromToRotation(current, direction) * bone.rotation;
        }
    }
}
