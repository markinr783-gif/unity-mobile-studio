#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BadThefAuto.Editor
{
    public static class AndroidBuild
    {
        private const string ScenePath = "Assets/Scenes/BadThefAuto.unity";

        [MenuItem("Bad Theft Auto/Build Android APK")]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Install Android Build Support, Android SDK & NDK Tools, and OpenJDK in Unity Hub.");

            EnsureSceneIsIncluded();
            System.IO.Directory.CreateDirectory("Build");
            PlayerSettings.companyName = "BadThefAuto";
            PlayerSettings.productName = "Bad Theft Auto";
            PlayerSettings.SetApplicationIdentifier(
                BuildTargetGroup.Android, "com.markin.badthefauto.unity");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(
                BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes
                    .Where(scene => scene.enabled)
                    .Select(scene => scene.path)
                    .ToArray(),
                locationPathName = "Build/BadTheftAuto.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            if (options.scenes.Length == 0)
                throw new BuildFailedException("No enabled scenes are configured for Android.");

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException(
                    "Android build failed: " + report.summary.result +
                    ", errors: " + report.summary.totalErrors);
            Debug.Log("Bad Theft Auto APK created: " + options.locationPathName +
                " (" + report.summary.totalSize + " bytes)");
        }

        private static void EnsureSceneIsIncluded()
        {
            if (!System.IO.File.Exists(ScenePath))
            {
                if (!System.IO.Directory.Exists("Assets/Scenes"))
                    System.IO.Directory.CreateDirectory("Assets/Scenes");
                Scene scene = EditorSceneManager.NewScene(
                    NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(scene => scene.path == ScenePath))
                scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            else
            {
                for (int i = 0; i < scenes.Count; i++)
                    if (scenes[i].path == ScenePath)
                        scenes[i] = new EditorBuildSettingsScene(ScenePath, true);
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
