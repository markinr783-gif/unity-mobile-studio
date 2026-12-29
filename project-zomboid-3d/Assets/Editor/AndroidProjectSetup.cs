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
            PlayerSettings.companyName = "Riverton Studio";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.riverton.lastdays");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        }
    }
}
#endif
