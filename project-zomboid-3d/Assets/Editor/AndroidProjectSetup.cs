#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LastDays.Editor
{
    [InitializeOnLoad]
    public static class AndroidProjectSetup
    {
        static AndroidProjectSetup()
        {
            PlayerSettings.productName = "Последние дни: Эпидемия";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.bundleVersionCode = 2;
            PlayerSettings.companyName = "Riverton Studio";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.riverton.lastdays");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.runInBackground = false;
        }
    }
}
#endif
