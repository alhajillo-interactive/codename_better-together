using S = BetterTogether.EditorTools.V2.StyleTestBuilder;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Timeline;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Trailer grade: one Volume look per act (valley, cabin, magic forest, golden dusk) whose weight the Timeline animates at the
    /// cuts, over a common layer (the Alturas grade from AlturasDressing.FillAlturasGrade plus thin film grain) and a chromatic-aberration pulse on impacts.
    /// The flat day profile built by <c>LightAndCamera</c> stays underneath as the neutral base. The ink and paper pass is the
    /// <c>PostProcessLook</c> already on the director, so it is not duplicated here.
    /// </summary>
    public static partial class IntroSceneBuilder
    {
        private const string CommonLookPath = Folder + "/IntroLookComun.asset";
        private const string ValleyLookPath = Folder + "/IntroLookValle.asset";
        private const string CabinLookPath = Folder + "/IntroLookCabina.asset";
        private const string MagicLookPath = Folder + "/IntroLookBosque.asset";
        private const string DuskLookPath = Folder + "/IntroLookAtardecer.asset";
        private const string ImpactLookPath = Folder + "/IntroLookImpacto.asset";

        // Cuts shot inside the cabin (more contrast, cooler shadows).
        private static readonly string[] CabinCutIds = { "3", "4", "5", "8", "11", "26a", "26" };
        // Cuts with an impact that gets a chromatic-aberration pulse.
        private static readonly string[] ImpactCutIds = { "25", "37", "39", "44" };
        private const float FrameStep = 1f / 60f;
        private const string ValleySkyPath = Folder + "/IntroCieloValle.mat";

        static partial void TrailerLook(Camera camera, Light sun)
        {
            if (_cuts.Count == 0)
                return;

            // Clean air: a near-neutral cool ambient (the lilac one tinted the white caravan pink) and fog that only acts far away.
            RenderSettings.ambientLight = S.Hex("#E8EAF2");
            RenderSettings.fogStartDistance = Mathf.Max(RenderSettings.fogStartDistance, 120f);

            // Common layer = the Alturas grade (single source: AlturasDressing.FillAlturasGrade, split toning, vignette, bloom)
            // at neutral exposure, plus thin film grain. The acts below only nudge exposure and color filter.
            var common = LookVolume("LookComun", CommonLookPath, 5f, p =>
            {
                AlturasDressing.FillAlturasGrade(p, 0f);
                var grain = p.Add<FilmGrain>(true);
                grain.type.Override(FilmGrainLookup.Thin1);
                grain.intensity.Override(0.16f);
                grain.response.Override(0.8f);
            });
            common.weight = 1f;

            // Valley: brighter and warmer (postcard). Cabin: a little more contrast, cool filter so the caravan stays white.
            // Forest: candy, saturation +5 at most. Dusk: golden hour.
            var valley = LookVolume("LookValle", ValleyLookPath, 10f, p => ActTweak(p, 0.3f, "#F6F9FF", saturation: 26f, daylight: 0.9f)); // a clean sunny postcard like the animatic: the Alturas grade is a dusk, so the day valley lifts it
            var cabin = LookVolume("LookCabina", CabinLookPath, 10f, p => ActTweak(p, 0.2f, "#F2EEFF", contrast: 16f, daylight: 0.7f));
            var magic = LookVolume("LookBosque", MagicLookPath, 10f, p => ActTweak(p, 0.2f, "#F6EEFF", saturation: 15f, daylight: 0.6f));
            var dusk = LookVolume("LookAtardecer", DuskLookPath, 11f, p => ActTweak(p, 0.15f, "#FFE6C8"));
            var impact = LookVolume("LookImpacto", ImpactLookPath, 20f, p =>
            {
                var aberration = p.Add<ChromaticAberration>(true);
                aberration.intensity.Override(0.55f);
            });

            // One Animator on a parent drives every look weight through a single animation clip.
            var holder = new GameObject("Looks");
            holder.transform.SetParent(_root, false);
            foreach (var volume in new[] { common, valley, cabin, magic, dusk, impact })
                volume.transform.SetParent(holder.transform, false);
            var animator = holder.AddComponent<Animator>();

            var clip = new AnimationClip { name = "IntroLookPesos", frameRate = 60f };
            var total = (float)_time;
            var cutIndex = new Dictionary<string, int>();
            for (var i = 0; i < _cuts.Count; i++)
                cutIndex[_cuts[i].Id] = i;
            float StartOf(string id) => cutIndex.TryGetValue(id, out var i) ? (float)_cuts[i].Start : total;
            float EndOf(string id) => cutIndex.TryGetValue(id, out var i) ? (float)_cuts[i].End : total;

            var cabinSet = new HashSet<string>(CabinCutIds);
            var valleyStart = StartOf(_cuts[0].Id);
            var magicStart = StartOf("27");
            var duskStart = StartOf("49");
            var duskEnd = EndOf("49");
            ValleySky(camera, valleyStart, magicStart);

            // Valley and cabin share the first act: a cabin cut switches the valley look off and the cabin look on.
            var valleyKeys = new List<(float, float)>();
            var cabinKeys = new List<(float, float)>();
            for (var i = 0; i < _cuts.Count; i++)
            {
                var cut = _cuts[i];
                var inValley = (float)cut.Start < magicStart - 0.001f;
                var inCabin = inValley && cabinSet.Contains(cut.Id);
                Step(valleyKeys, (float)cut.Start, inValley && !inCabin ? 1f : 0f);
                Step(cabinKeys, (float)cut.Start, inCabin ? 1f : 0f);
            }

            var magicKeys = new List<(float, float)> { (valleyStart, 0f) };
            Step(magicKeys, magicStart, 1f);
            magicKeys.Add((duskStart, 1f));
            magicKeys.Add((duskEnd, 0f));
            var duskKeys = new List<(float, float)> { (0f, 0f), (duskStart, 0f), (duskEnd, 1f), (total, 1f) };

            var impactKeys = new List<(float, float)> { (0f, 0f) };
            foreach (var id in ImpactCutIds)
            {
                if (!cutIndex.ContainsKey(id))
                    continue;
                var t = StartOf(id);
                impactKeys.Add((t, 0f));
                impactKeys.Add((t + FrameStep, 1f));
                impactKeys.Add((t + 0.45f, 0f));
            }

            impactKeys.Add((total, 0f));
            Curve(clip, magic, magicKeys);
            Curve(clip, valley, valleyKeys);
            Curve(clip, cabin, cabinKeys);
            Curve(clip, dusk, duskKeys);
            Curve(clip, impact, impactKeys);
            Curve(clip, common, new List<(float, float)> { (0f, 1f), (total, 1f) });

            AssetDatabase.AddObjectToAsset(clip, _timeline);
            var track = _timeline.CreateTrack<AnimationTrack>(null, "Looks de postproceso");
            _director.SetGenericBinding(track, animator);
            var timelineClip = track.CreateClip(clip);
            timelineClip.start = 0.0;
            timelineClip.duration = total;
            timelineClip.displayName = "Pesos de los looks";
            EditorUtility.SetDirty(_timeline);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Act 1 sky like the animatic: clean light blue with white clouds. A trailer-only copy of M2_Cielo (the shared one stays untouched)
        /// is put on the camera's Skybox component for the valley cuts; from the magic forest on the component is cleared so the scene sky returns.
        /// </summary>
        private static void ValleySky(Camera camera, float valleyStart, float magicStart)
        {
            var original = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/V2/M2_Cielo.mat");
            if (original == null)
                return;
            var valleySky = AssetDatabase.LoadAssetAtPath<Material>(ValleySkyPath);
            if (valleySky == null)
            {
                valleySky = new Material(original);
                AssetDatabase.CreateAsset(valleySky, ValleySkyPath);
            }

            valleySky.CopyPropertiesFromMaterial(original);
            valleySky.SetColor("_ZenithColor", S.Hex("#6FB6EE"));
            valleySky.SetColor("_HorizonColor", S.Hex("#D4E8F8"));
            valleySky.SetColor("_CloudColor", Color.white);
            valleySky.SetColor("_CloudShadeColor", S.Hex("#D3E3F5"));
            EditorUtility.SetDirty(valleySky);

            var skybox = camera.gameObject.AddComponent<Skybox>();
            skybox.material = valleySky;
            var animator = camera.gameObject.AddComponent<Animator>();
            var clip = new AnimationClip { name = "IntroCieloPorActo", frameRate = 60f };
            var binding = EditorCurveBinding.PPtrCurve("", typeof(Skybox), "m_CustomSkybox");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, new[]
            {
                new ObjectReferenceKeyframe { time = 0f, value = valleySky },
                new ObjectReferenceKeyframe { time = Mathf.Max(magicStart - FrameStep, 0.001f), value = valleySky },
                new ObjectReferenceKeyframe { time = magicStart, value = null },
            });
            AssetDatabase.AddObjectToAsset(clip, _timeline);
            var track = _timeline.CreateTrack<AnimationTrack>(null, "Cielo por acto");
            _director.SetGenericBinding(track, animator);
            var timelineClip = track.CreateClip(clip);
            timelineClip.start = 0.0;
            timelineClip.duration = (float)_time;
            timelineClip.displayName = "Cielo del valle";
        }

        /// <summary>Per-act nudge over the common Alturas grade: exposure and color filter only (plus optional contrast or saturation).</summary>
        /// <param name="daylight">0 keeps the Alturas dusk (lavender shadows); 1 is full day. The Alturas grade is built for a
        /// dark violet dusk: on a sunlit scene its periwinkle shadow toning turns roads and midtones purple, so daylight acts
        /// shift the split-toning balance towards the warm highlights and bring the SMH shadows back near neutral. Same family,
        /// lighter hand.</param>
        private static void ActTweak(VolumeProfile p, float exposure, string filter, float? contrast = null, float? saturation = null, float daylight = 0f)
        {
            if (daylight > 0f)
            {
                var split = p.Add<SplitToning>(true);
                split.shadows.Override(new Color(0.38f, 0.32f, 0.72f));
                split.highlights.Override(new Color(1f, 0.78f, 0.58f));
                split.balance.Override(Mathf.Lerp(-14f, 45f, daylight));
                var smh = p.Add<ShadowsMidtonesHighlights>(true);
                smh.shadows.Override(Vector4.Lerp(new Vector4(0.86f, 0.8f, 1.08f, -0.1f), new Vector4(0.98f, 0.96f, 1f, 0f), daylight));
            }

            var grade = p.Add<ColorAdjustments>(true);
            grade.postExposure.Override(exposure);
            grade.colorFilter.Override(S.Hex(filter));
            if (contrast.HasValue)
                grade.contrast.Override(contrast.Value);
            if (saturation.HasValue)
                grade.saturation.Override(saturation.Value);
        }

        private static Volume LookVolume(string name, string path, float priority, System.Action<VolumeProfile> fill)
        {
            var profile = FreshAsset<VolumeProfile>(path);
            fill(profile);
            SaveProfile(profile);
            var volume = new GameObject(name).AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = priority;
            volume.weight = 0f;
            volume.sharedProfile = profile;
            return volume;
        }

        /// <summary>Hard switch on a cut: the value changes inside one frame so no look bleeds across the cut.</summary>
        private static void Step(List<(float, float)> keys, float time, float value)
        {
            if (keys.Count > 0 && Mathf.Approximately(keys[keys.Count - 1].Item2, value))
                return;
            if (keys.Count > 0)
                keys.Add((time - FrameStep, keys[keys.Count - 1].Item2));
            keys.Add((time, value));
        }

        private static void Curve(AnimationClip clip, Volume volume, List<(float, float)> keys)
        {
            var curve = new AnimationCurve();
            var last = -1f;
            foreach (var (time, value) in keys)
            {
                var t = Mathf.Max(time, last + 0.0001f);
                curve.AddKey(new Keyframe(t, value));
                last = t;
            }

            for (var i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }

            clip.SetCurve(volume.transform.name, typeof(Volume), "weight", curve);
        }
    }
}
