using System.Collections.Generic;
using System.IO;
using BetterTogether.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BetterTogether.EditorTools
{
    /// <summary>
    /// Android test builds: the mobile settings (package id, landscape, ASTC, IL2CPP ARM64, the Mobile URP asset with the ink-and-paper
    /// pass) and a development .apk in the git-ignored Builds/Android folder. Every step can be run again; it only changes what differs.
    /// Also toggles the touch controls in the editor, to try them with the mouse.
    /// </summary>
    public static class AndroidBuild
    {
        private const string MenuRoot = "GnoMore/Android/";
        private const string SimulateMenu = MenuRoot + "Simular controles táctiles";
        private const string ApplicationId = "com.gnomore.campers";
        private const string OutputPath = "Builds/Android/GnoMoreCampers-dev.apk";
        private const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string MobileRendererPath = "Assets/Settings/Mobile_Renderer.asset";
        private const string MobilePipelinePath = "Assets/Settings/Mobile_RPAsset.asset";
        // The stylised post-process (FullScreenPassRendererFeature) that gives Alturas its look; SSAO stays PC-only.
        private const string InkFeatureName = "GnoMore Ink And Paper";
        private const float MobileShadowDistance = 30f;

        [MenuItem(SimulateMenu)]
        private static void ToggleSimulation()
        {
            var on = !EditorPrefs.GetBool(TouchControls.SimulatePrefsKey, false);
            EditorPrefs.SetBool(TouchControls.SimulatePrefsKey, on);
            Debug.Log($"[AndroidBuild] Touch controls in the editor: {(on ? "on" : "off")} (applies from the next Play).");
        }

        [MenuItem(SimulateMenu, true)]
        private static bool ToggleSimulationValidate()
        {
            Menu.SetChecked(SimulateMenu, EditorPrefs.GetBool(TouchControls.SimulatePrefsKey, false));
            return true;
        }

        [MenuItem(MenuRoot + "Aplicar ajustes de Android")]
        public static void ApplySettings()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, ApplicationId);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.Android.textureCompressionFormats = new[] { TextureCompressionFormat.ASTC };
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobilePipelinePath);
            if (pipeline != null)
            {
                pipeline.shadowDistance = MobileShadowDistance;
                pipeline.shadowCascadeCount = 1;
                EditorUtility.SetDirty(pipeline);
            }
            else
                Debug.LogError($"[AndroidBuild] {MobilePipelinePath} not found.");

            CopyInkFeatureToMobile();
            AssetDatabase.SaveAssets();
            Debug.Log($"[AndroidBuild] Android settings applied: {ApplicationId}, IL2CPP ARM64, ASTC, landscape, mobile shadows {MobileShadowDistance} m, ink pass.");
        }

        [MenuItem(MenuRoot + "Generar APK de desarrollo")]
        public static void BuildDevelopmentApk()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                // The switch reimports every texture for Android (ASTC): run the menu again once it has finished.
                Debug.LogWarning("[AndroidBuild] Switching the editor to Android. Run «Generar APK de desarrollo» again when the import finishes.");
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                return;
            }

            ApplySettings();
            EditorUserBuildSettings.buildAppBundle = false;

            var scenes = new List<string>();
            foreach (var scene in EditorBuildSettings.scenes)
                if (scene.enabled)
                    scenes.Add(scene.path);

            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath)!);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development,
            });

            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
                Debug.Log($"[AndroidBuild] APK ready: {Path.GetFullPath(OutputPath)} ({summary.totalSize / (1024f * 1024f):0.0} MB, {summary.totalTime.TotalMinutes:0.0} min).");
            else
                Debug.LogError($"[AndroidBuild] Build {summary.result}: {summary.totalErrors} errors. See the console above.");
        }

        // Copies the ink-and-paper full-screen pass from the PC renderer into the mobile one, once, with the same material and settings.
        private static void CopyInkFeatureToMobile()
        {
            var pc = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
            var mobile = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(MobileRendererPath);
            if (pc == null || mobile == null)
            {
                Debug.LogError("[AndroidBuild] PC or Mobile renderer not found.");
                return;
            }

            ScriptableRendererFeature source = null;
            foreach (var feature in pc.rendererFeatures)
                if (feature != null && feature.name == InkFeatureName)
                    source = feature;
            foreach (var feature in mobile.rendererFeatures)
                if (feature != null && feature.name == InkFeatureName)
                    return;
            if (source == null)
            {
                Debug.LogError($"[AndroidBuild] «{InkFeatureName}» not found on the PC renderer.");
                return;
            }

            var copy = Object.Instantiate(source);
            copy.name = source.name;
            AssetDatabase.AddObjectToAsset(copy, mobile);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(copy, out _, out long localId);

            var serialized = new SerializedObject(mobile);
            var features = serialized.FindProperty("m_RendererFeatures");
            var map = serialized.FindProperty("m_RendererFeatureMap");
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = copy;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(mobile);
        }
    }
}
