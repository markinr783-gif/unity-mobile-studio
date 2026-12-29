using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.Build.Reporting;

public static class BuildScript
{
    public static void BuildAndroid()
    {
        Directory.CreateDirectory("Assets/Scenes");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "City Ground";
        ground.transform.localScale = new Vector3(12f, 1f, 12f);
        ground.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.20f, 0.23f, 0.25f));

        for (int i = 0; i < 12; i++)
        {
            GameObject building = GameObject.CreatePrimitive(PrimitiveType.Cube);
            building.name = "City Block " + i;
            building.transform.position = new Vector3((i % 4 - 1.5f) * 13f, 2.5f, (i / 4 - 1f) * 16f + 20f);
            building.transform.localScale = new Vector3(7f, Random.Range(5f, 16f), 7f);
            building.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.32f, 0.36f, 0.40f));
        }

        GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "Player";
        player.transform.position = new Vector3(0f, 1.1f, 0f);
        Object.DestroyImmediate(player.GetComponent<CapsuleCollider>());
        player.AddComponent<CharacterController>();
        player.AddComponent<CityPlayerController>();
        player.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.12f, 0.42f, 0.78f));

        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 65f;
        cameraObject.AddComponent<AudioListener>();
        cameraObject.transform.position = new Vector3(0f, 5f, -7f);
        cameraObject.transform.LookAt(player.transform.position);

        GameObject lightObject = new GameObject("Sun");
        Light sun = lightObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.15f;
        lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/CityPrototype.unity");
        PlayerSettings.companyName = "Bad Thef Auto Studio";
        PlayerSettings.productName = "Bad Thef Auto";
        PlayerSettings.applicationIdentifier = "com.markin.badthefauto.city";
        PlayerSettings.bundleVersion = "0.15.0";
        PlayerSettings.Android.bundleVersionCode = 21;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        EditorUserBuildSettings.buildAppBundle = false;

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/CityPrototype.unity" },
            locationPathName = "Build/BadThefAuto-Unity.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new System.Exception("Android build failed: " + report.summary.result);
        Debug.Log("BAD THEF AUTO APK: " + report.summary.outputPath);
    }

    private static Material MakeMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader);
        material.color = color;
        return material;
    }
}
