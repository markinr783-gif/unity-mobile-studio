using UnityEngine;
using UnityEngine.SceneManagement;

namespace BadThefAuto
{
    public static class BadThefAutoBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartGame()
        {
            if (Object.FindFirstObjectByType<GameWorld>() != null) return;
            var root = new GameObject("Bad Theft Auto - Runtime");
            root.AddComponent<GameWorld>();
        }
    }

    public sealed class GameWorld : MonoBehaviour
    {
        private void Start()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.64f);
            CreateLighting();
            CreateCityBlock();
            var player = CreatePlayer();
            var cameraObject = new GameObject("Gameplay Camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.fieldOfView = 62f;
            cameraObject.AddComponent<AudioListener>();
            var follow = cameraObject.AddComponent<FollowCamera>();
            follow.Target = player.transform;
            cameraObject.transform.position = player.transform.position + new Vector3(0, 5, -7);
            cameraObject.transform.LookAt(player.transform.position + Vector3.up);
            var mission = gameObject.AddComponent<MissionDirector>();
            mission.Initialize(player.transform);
            CreateHud(mission);
        }

        private static void CreateLighting()
        {
            var lightObject = new GameObject("Sun");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        }

        private static void CreateCityBlock()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "City asphalt";
            ground.transform.localScale = new Vector3(12, 1, 12);
            ground.GetComponent<Renderer>().material.color = new Color(0.16f, 0.18f, 0.2f);

            for (int x = -5; x <= 5; x++)
            for (int z = -5; z <= 5; z++)
            {
                if (Mathf.Abs(x) <= 1 || Mathf.Abs(z) <= 1) continue;
                float height = 3f + Mathf.Abs((x * 7 + z * 3) % 8);
                var building = GameObject.CreatePrimitive(PrimitiveType.Cube);
                building.name = "Procedural city building";
                building.transform.position = new Vector3(x * 8f, height * 0.5f, z * 8f);
                building.transform.localScale = new Vector3(5.5f, height, 5.5f);
                building.GetComponent<Renderer>().material.color =
                    Color.Lerp(new Color(0.22f, 0.25f, 0.29f), new Color(0.42f, 0.39f, 0.34f), Mathf.Abs(x + z) / 12f);
            }

            var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            road.name = "Main road";
            road.transform.position = new Vector3(0, 0.03f, 0);
            road.transform.localScale = new Vector3(9f, 0.08f, 150f);
            road.GetComponent<Renderer>().material.color = new Color(0.08f, 0.09f, 0.1f);
        }

        private static GameObject CreatePlayer()
        {
            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player - Prologue";
            player.transform.position = new Vector3(0, 1.1f, -5f);
            player.GetComponent<Renderer>().material.color = new Color(0.12f, 0.32f, 0.62f);
            var body = player.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            player.AddComponent<MobileJoystick>();
            player.AddComponent<PlayerController>();
            return player;
        }

        private static void CreateHud(MissionDirector mission)
        {
            var canvasObject = new GameObject("Game HUD");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            canvasObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            var labelObject = new GameObject("Mission objective");
            labelObject.transform.SetParent(canvasObject.transform, false);
            var label = labelObject.AddComponent<UnityEngine.UI.Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 25;
            label.color = Color.white;
            label.alignment = TextAnchor.UpperLeft;
            label.rectTransform.anchorMin = new Vector2(0.03f, 0.78f);
            label.rectTransform.anchorMax = new Vector2(0.75f, 0.97f);
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            mission.SetHud(label);
        }
    }
}
