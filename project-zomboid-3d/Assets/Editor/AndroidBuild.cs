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
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;

            // Keep the project's configured target SDK; it is deliberately not
            // silently raised here because that can require a newer Unity toolchain.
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
                    ", errors: " + summary.totalErrors);
            }

            Debug.Log(
                "[LastDays] Android APK created: " + outputPath +
                " (" + summary.totalSize + " bytes).");
        }
    }
}
#endif
