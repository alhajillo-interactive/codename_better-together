// V2 editor tool: the post-processing layer of the heights level.
// - Ink and paper: a full-screen pass on PC_Renderer (off in every scene except where PostProcessLook switches it on).
// - Grade: split toning (lavender shadows, peach highlights), a touch more contrast and saturation, cheap bloom for the magic
//   glows, a soft aubergine vignette.
// - Miniature lens: shallow gaussian depth of field blended in while the local player is a gnome.
// - Zones: local volumes give the camp a warm light and the carnivore corner a faint magenta air.
using BetterTogether.Environment;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using S = BetterTogether.EditorTools.V2.StyleTestBuilder;

namespace BetterTogether.EditorTools.V2
{
    internal static partial class AlturasDressing
    {
        private const string RendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string InkFeatureName = "GnoMore Ink And Paper";
        private const string InkMaterialPath = "Assets/_Project/Materials/V2/M2_TintaPapel.mat";
        private const string ProfileFolder = "Assets/_Project/Settings/V2";
        // Above the match scene's NightVolume (10), which AlturasRed copies from CampClaro: for the components the grade
        // sets, the heights look wins; the night still darkens through what it alone overrides.
        private const float GradePriority = 20f;
        private const float FarClip = 100f;

        private static void PostProcess(Transform dressed)
        {
            EnsureInkFeature();
            var root = new GameObject("Postproceso").transform;
            root.SetParent(dressed);

            // Global grade, above any volume the copied match scene brings (night, day cycle) for the components it sets.
            Volume(root, "Global", Profile("PP_Alturas", p => FillAlturasGrade(p, -0.75f)), true, GradePriority);

            // Miniature lens: weight driven by PostProcessLook (0 for the camper).
            var lens = Volume(root, "LenteGnomo", Profile("PP_LenteGnomo", p =>
            {
                var dof = p.Add<DepthOfField>(true);
                dof.mode.Override(DepthOfFieldMode.Gaussian);
                // Only far things blur (Bryan, 2026-12-17); PostProcessLook also keeps the camper sharp at runtime.
                dof.gaussianStart.Override(14f);
                dof.gaussianEnd.Override(44f);
                dof.gaussianMaxRadius.Override(1f);
                dof.highQualitySampling.Override(false);
            }), true, GradePriority + 1f);
            lens.weight = 0f;

            // Zones: the camp glows warm, the carnivore corner breathes magenta.
            LocalVolume(root, "ZonaCampamento", new Vector3(0f, 1.5f, 2f), new Vector3(10f, 5f, 10f), Profile("PP_ZonaCampamento", p =>
            {
                var adjust = p.Add<ColorAdjustments>(true);
                adjust.colorFilter.Override(new Color(1f, 0.96f, 0.9f));
                adjust.postExposure.Override(0.2f);
            }));
            LocalVolume(root, "ZonaCarnivoras", new Vector3(8.5f, 1.5f, -2f), new Vector3(7f, 5f, 14f), Profile("PP_ZonaCarnivoras", p =>
            {
                var adjust = p.Add<ColorAdjustments>(true);
                adjust.colorFilter.Override(new Color(1f, 0.92f, 0.98f));
                adjust.saturation.Override(8f);
            }));

            var look = root.gameObject.AddComponent<PostProcessLook>();
            look.Configure(lens);

            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                // The fog is opaque at 75 m: nothing beyond it is worth drawing (it was 400 m).
                camera.farClipPlane = Mathf.Min(camera.farClipPlane, FarClip);
            }
        }

        /// <summary>
        /// The Alturas grade (split toning, color adjustments, SMH, anti-flicker bloom, aubergine vignette). Single source: the
        /// trailer inherits it as its common layer and only tweaks exposure and color filter per act.
        /// </summary>
        internal static void FillAlturasGrade(VolumeProfile p, float postExposure)
        {
            var split = p.Add<SplitToning>(true);
            // Cool blue-violet air with warm sunlight: the shadows go to periwinkle, the lights stay peach.
            split.shadows.Override(new Color(0.38f, 0.32f, 0.72f));
            split.highlights.Override(new Color(1f, 0.78f, 0.58f));
            split.balance.Override(-14f);
            var adjust = p.Add<ColorAdjustments>(true);
            adjust.contrast.Override(12f);
            adjust.saturation.Override(10f);
            adjust.colorFilter.Override(new Color(0.93f, 0.88f, 1f));
            // Dark violet dusk so the points of light carry the frame (the glows are HDR, so they survive it).
            adjust.postExposure.Override(postExposure);
            var smh = p.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.86f, 0.8f, 1.08f, -0.1f));
            smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            var bloom = p.Add<Bloom>(true);
            // A light touch: only the brightest HDR spots (fire, fireflies) bloom. Each glowing plant carries its own halo
            // (GnoMore/GlowHalo), so the whole screen does not smear.
            bloom.threshold.Override(1.2f);
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.7f);
            // Anti-flicker: bicubic upsampling and a clamp, so small moving HDR specks (fireflies, thin neon edges)
            // do not pop in and out of the quarter-resolution bloom from one frame to the next.
            bloom.highQualityFiltering.Override(true);
            bloom.clamp.Override(4f);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(4);
            bloom.tint.Override(new Color(0.9f, 0.95f, 1f));
            var vignette = p.Add<Vignette>(true);
            vignette.color.Override(new Color(0.23f, 0.16f, 0.36f));
            vignette.intensity.Override(0.26f);
            vignette.smoothness.Override(0.5f);
        }

        private static void EnsureInkFeature()
        {
            var shader = Shader.Find("GnoMore/InkAndPaper");
            var material = AssetDatabase.LoadAssetAtPath<Material>(InkMaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, InkMaterialPath);
            }

            material.shader = shader;
            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
            FullScreenPassRendererFeature feature = null;
            foreach (var existing in data.rendererFeatures)
                if (existing is FullScreenPassRendererFeature f && existing.name == InkFeatureName)
                    feature = f;

            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = InkFeatureName;
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
                var so = new SerializedObject(data);
                var features = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedProperties();
            }

            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            feature.requirements = ScriptableRenderPassInput.Depth;
            feature.fetchColorBuffer = true;
            feature.passMaterial = material;
            feature.passIndex = 0;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(data);
            data.SetDirty();
            AssetDatabase.SaveAssetIfDirty(data);
        }

        private static VolumeProfile Profile(string name, System.Action<VolumeProfile> fill)
        {
            S.EnsureFolder(ProfileFolder);
            var path = $"{ProfileFolder}/{name}.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null)
                AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            fill(profile);
            foreach (var component in profile.components)
                AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static Volume Volume(Transform parent, string name, VolumeProfile profile, bool global, float priority)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = global;
            volume.priority = priority;
            volume.sharedProfile = profile;
            return volume;
        }

        private static Volume LocalVolume(Transform parent, string name, Vector3 centre, Vector3 size, VolumeProfile profile)
        {
            var volume = Volume(parent, name, profile, false, GradePriority + 2f);
            volume.blendDistance = 3f;
            volume.transform.position = centre;
            var box = volume.gameObject.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            volume.gameObject.layer = 2; // Ignore Raycast: never in the way of gameplay queries.
            return volume;
        }
    }
}
