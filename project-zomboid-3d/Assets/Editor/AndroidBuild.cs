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
            const string outputDirectory = "Build/Android";
            const string outputPath = outputDirectory + "/LastDays-Android.apk";

            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length == 0)
                throw new BuildFailedException("No enabled scenes are configured in Editor Build Settings.");

            foreach (string scene in scenes)
            {
                if (!File.Exists(scene))
                    throw new BuildFailedException("Configured build scene does not exist: " + scene);
            }

            Directory.CreateDirectory(outputDirectory);

            EditorUserBuildSettings.SwitchActiveBuildTarget(
                BuildTargetGroup.Android,
                BuildTarget.Android);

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
