#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LastDays.Editor
{
    /// <summary>
    /// Reproducible Android APK build entry point for CI.
    /// </summary>
    public static class AndroidBuild
    {
        public static void PerformBuild()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outputDirectory = Path.Combine(projectRoot, "Build", "Android");
            string outputPath = Path.Combine(outputDirectory, "LastDays-Android.apk");

            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length == 0)
                throw new BuildFailedException("No enabled scenes are configured in Editor Build Settings.");

            foreach (string scene in scenes)
            {
                string absoluteScenePath = Path.Combine(projectRoot, scene);
                if (!File.Exists(absoluteScenePath))
                    throw new BuildFailedException("Configured build scene does not exist: " + absoluteScenePath);
            }

            Directory.CreateDirectory(outputDirectory);

            // Never let a previous successful APK survive a failed build and
            // accidentally get uploaded as if it were produced by this run.
            if (File.Exists(outputPath))
                File.Delete(outputPath);

            bool switchedToAndroid = EditorUserBuildSettings.SwitchActiveBuildTarget(
                BuildTargetGroup.Android,
                BuildTarget.Android);
            if (!switchedToAndroid || EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new BuildFailedException("Unity could not switch the active build target to Android.");

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildType = AndroidBuildType.Release;

            PlayerSettings.SetScriptingBackend(
                BuildTargetGroup.Android,
                ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(
                BuildTargetGroup.Android,
                Il2CppCompilerConfiguration.Release);
            // Low stripping is a conservative size optimization until all
            // reflection-driven gameplay systems have explicit preservation rules.
            PlayerSettings.SetManagedStrippingLevel(
                BuildTargetGroup.Android,
                ManagedStrippingLevel.Low);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.Android.useAPKExpansionFiles = false;

            string applicationId = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android);
            if (string.IsNullOrWhiteSpace(applicationId) ||
                applicationId.IndexOf('.') <= 0 ||
                applicationId.EndsWith(".", StringComparison.Ordinal))
                throw new BuildFailedException("Android application identifier is missing or invalid: " + applicationId);

            if (PlayerSettings.Android.bundleVersionCode < 1)
                throw new BuildFailedException("Android version code must be a positive integer.");

            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.bundleVersion = string.IsNullOrWhiteSpace(PlayerSettings.bundleVersion)
                ? "0.1.0"
                : PlayerSettings.bundleVersion;

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded || !File.Exists(outputPath))
            {
                throw new BuildFailedException(
                    "Android APK build failed. Result: " + summary.result +
                    ", errors: " + summary.totalErrors +
                    ", warnings: " + summary.totalWarnings);
            }

            var apkInfo = new FileInfo(outputPath);
            if (apkInfo.Length <= 0)
                throw new BuildFailedException("Unity reported success but the generated APK is empty.");

            Debug.Log(
                "[LastDays] Android APK created: " + outputPath +
                " (" + apkInfo.Length + " bytes, " + summary.totalWarnings + " warnings).");
        }
    }
}
#endif
