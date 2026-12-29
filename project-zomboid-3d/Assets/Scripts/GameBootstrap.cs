using UnityEngine;

namespace LastDays
{
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }
        public PlayerController Player { get; private set; }
        public SurvivalStats PlayerStats { get; private set; }
        public bool IsGameOver { get; private set; }
        public int Kills => kills;
        public bool RadioUnlocked => hasFood && hasWater && !radioReached;
        public Vector3 RadioStationPosition { get; private set; }
        public string CurrentObjective { get; private set; } = "Найдите консервы и воду (0/2).";
        private MobileHUD hud;
        private int supplies;
        private int kills;
        private bool radioReached;
        private bool hasFood;
        private bool hasWater;
        private Transform worldRoot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (FindObjectOfType<GameBootstrap>() == null)
                new GameObject("LastDays Game Bootstrap").AddComponent<GameBootstrap>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Application.targetFrameRate = 45;
            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = 0;
            QualitySettings.shadows = ShadowQuality.Disable;
            QualitySettings.pixelLightCount = 1;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.LandscapeLeft;

            // Create the start screen first so a later world-generation issue
            // cannot leave the player with a blank screen.
            hud = gameObject.AddComponent<MobileHUD>();
            hud.Build();

            worldRoot = new GameObject("Riverton World").transform;
            BuildLighting();
            BuildWorld();
            BuildPlayer();
            BuildZombies();
            BuildPickups();
            BuildRadioStation();
            Debug.Log("[LastDays] World initialization completed.");
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Time.timeScale = 1f;
            }
            foreach (Material material in materialCache.Values)
                if (material != null) Destroy(material);
            materialCache.Clear();
        }

        private void Update()
        {
            if (PlayerStats == null || IsGameOver) return;
            if (PlayerStats.Health <= 0f)
            {
                IsGameOver = true;
                Time.timeScale = 0f;
                MobileHUD.SetMove(Vector2.zero);
                MobileHUD.SetSprint(false);
                hud?.SetMessage("ТЫ ПОГИБ\nРивертон тебя не отпустил...");
                CurrentObjective = "КОНЕЦ ИГРЫ • Перезапусти сцену, чтобы попробовать снова.";
            }
        }

        private void BuildLighting()
        {
            RenderSettings.ambientLight = new Color(0.42f, 0.45f, 0.48f);
            GameObject lightObject = new GameObject("Late afternoon sun");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.0f;
            light.color = new Color(1f, 0.88f, 0.72f);
            lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            Camera camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.fieldOfView = 65f;
            camera.nearClipPlane = 0.08f;
            camera.gameObject.AddComponent<AudioListener>();
        }

        private void BuildWorld()
        {
            Material ground = Mat(new Color(0.22f, 0.27f, 0.20f));
            CreatePrimitive(PrimitiveType.Plane, "Overgrown asphalt ground", new Vector3(0, -0.12f, 0), new Vector3(14, 1, 14), ground, worldRoot);
            Material road = Mat(new Color(0.12f, 0.13f, 0.14f));
            CreatePrimitive(PrimitiveType.Cube, "Main road", new Vector3(0, -0.02f, 0), new Vector3(13f, 0.08f, 7f), road, worldRoot);
            Material concrete = Mat(new Color(0.38f, 0.39f, 0.36f));
            Material brick = Mat(new Color(0.42f, 0.24f, 0.18f));
            Material roof = Mat(new Color(0.16f, 0.18f, 0.19f));
            Material glass = Mat(new Color(0.10f, 0.23f, 0.27f));
            Vector3[] places = {
                new Vector3(-19,0,-18), new Vector3(18,0,-20), new Vector3(-23,0,17),
                new Vector3(22,0,19), new Vector3(-37,0,-2), new Vector3(38,0,3),
                new Vector3(0,0,38), new Vector3(0,0,-39)
            };
            for (int i = 0; i < places.Length; i++)
            {
                Vector3 p = places[i];
                Material wall = i % 2 == 0 ? concrete : brick;
                CreatePrimitive(PrimitiveType.Cube, "Abandoned house " + i, p + new Vector3(0, 2.1f, 0), new Vector3(10, 4.2f, 8), wall, worldRoot);
                CreatePrimitive(PrimitiveType.Cube, "Roof " + i, p + new Vector3(0, 4.35f, 0), new Vector3(10.8f, 0.45f, 8.8f), roof, worldRoot);
                CreatePrimitive(PrimitiveType.Cube, "Window " + i, p + new Vector3(5.04f, 2.5f, 1.5f), new Vector3(0.08f, 1.2f, 1.5f), glass, worldRoot);
                CreatePrimitive(PrimitiveType.Cube, "Door " + i, p + new Vector3(-2.2f, 1f, 4.06f), new Vector3(1.3f, 2f, 0.12f), roof, worldRoot);
            }
            Material treeTrunk = Mat(new Color(0.20f, 0.13f, 0.08f));
            Material leaves = Mat(new Color(0.12f, 0.22f, 0.12f));
            for (int i = 0; i < 36; i++)
            {
                float x = Mathf.Sin(i * 2.31f) * Random.Range(25f, 54f);
                float z = Mathf.Cos(i * 1.73f) * Random.Range(25f, 54f);
                CreatePrimitive(PrimitiveType.Cylinder, "Tree trunk", new Vector3(x, 1.2f, z), new Vector3(0.28f, 1.2f, 0.28f), treeTrunk, worldRoot);
                CreatePrimitive(PrimitiveType.Sphere, "Tree canopy", new Vector3(x, 3.2f, z), new Vector3(2f, 2.2f, 2f), leaves, worldRoot);
            }
            // Wrecked cars frame the road and create cover.
            Material carPaint = Mat(new Color(0.20f, 0.23f, 0.27f));
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = new Vector3(-6f + i * 4f, 0.65f, i % 2 == 0 ? -5.2f : 5.2f);
                CreatePrimitive(PrimitiveType.Cube, "Abandoned car", p, new Vector3(3.2f, 1.1f, 1.7f), carPaint, worldRoot);
                CreatePrimitive(PrimitiveType.Cube, "Car cabin", p + Vector3.up * 0.85f, new Vector3(1.8f, 0.75f, 1.5f), glass, worldRoot);
            }
        }

        private void BuildPlayer()
        {
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Alex - Survivor";
            player.transform.position = new Vector3(0, 1f, -1.5f);
            player.GetComponent<CapsuleCollider>().enabled = false;
            CharacterController cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.34f; cc.center = Vector3.zero;
            player.GetComponent<Renderer>().material = Mat(new Color(0.23f, 0.29f, 0.33f));
            Player = player.AddComponent<PlayerController>();
            PlayerStats = player.AddComponent<SurvivalStats>();
        }

        private void BuildZombies()
        {
            for (int i = 0; i < 14; i++)
            {
                Vector2 circle = Random.insideUnitCircle.normalized * Random.Range(11f, 43f);
                Vector3 position = new Vector3(circle.x, 1f, circle.y);
                GameObject zombie = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                zombie.name = "Infected";
                zombie.transform.position = position;
                zombie.transform.localScale = new Vector3(0.92f, 1.02f, 0.92f);
                zombie.GetComponent<CapsuleCollider>().enabled = false;
                CharacterController cc = zombie.AddComponent<CharacterController>();
                cc.height = 1.8f; cc.radius = 0.38f; cc.center = Vector3.zero;
                zombie.GetComponent<Renderer>().material = Mat(new Color(0.28f, 0.36f, 0.25f));
                zombie.AddComponent<ZombieAI>();
            }
        }

        private void BuildPickups()
        {
            CreatePickup(PickupType.Food, new Vector3(-10, 0.65f, 1), new Color(0.78f, 0.52f, 0.12f), "Canned food");
            CreatePickup(PickupType.Water, new Vector3(11, 0.65f, -2), new Color(0.12f, 0.55f, 0.85f), "Water bottle");
            CreatePickup(PickupType.Medkit, new Vector3(-26, 0.65f, 16), new Color(0.82f, 0.82f, 0.78f), "First aid kit");
            CreatePickup(PickupType.Ammo, new Vector3(26, 0.65f, -18), new Color(0.68f, 0.58f, 0.18f), "Ammo");
            CreatePickup(PickupType.Food, new Vector3(33, 0.65f, 22), new Color(0.78f, 0.52f, 0.12f), "Canned food");
        }

        private void CreatePickup(PickupType type, Vector3 position, Color color, string label)
        {
            GameObject item = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            item.name = label;
            item.transform.position = position;
            item.transform.localScale = Vector3.one * 0.55f;
            item.GetComponent<Collider>().isTrigger = true;
            Rigidbody pickupBody = item.AddComponent<Rigidbody>();
            pickupBody.isKinematic = true;
            pickupBody.useGravity = false;
            item.GetComponent<Renderer>().material = Mat(color);
            item.AddComponent<WorldPickup>().Type = type;
        }

        private void BuildRadioStation()
        {
            Material metal = Mat(new Color(0.24f, 0.27f, 0.28f));
            Vector3 basePosition = new Vector3(43, 0, 39);
            RadioStationPosition = basePosition + new Vector3(2f, 1.2f, 0f);
            CreatePrimitive(PrimitiveType.Cylinder, "Radio mast", basePosition + new Vector3(0, 6, 0), new Vector3(0.16f, 6f, 0.16f), metal, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Radio station cabin", basePosition + new Vector3(4, 1.4f, 0), new Vector3(5, 2.8f, 5), Mat(new Color(0.35f, 0.34f, 0.27f)), worldRoot);
            GameObject zone = new GameObject("Radio transmission zone");
            zone.transform.position = RadioStationPosition;
            SphereCollider trigger = zone.AddComponent<SphereCollider>();
            trigger.isTrigger = true; trigger.radius = 4f;
            Rigidbody zoneBody = zone.AddComponent<Rigidbody>();
            zoneBody.isKinematic = true;
            zoneBody.useGravity = false;
            zone.AddComponent<RadioStationTrigger>();
        }

        private GameObject CreatePrimitive(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material, Transform parent)
        {
            GameObject item = GameObject.CreatePrimitive(type);
            item.name = name; item.transform.SetParent(parent);
            item.transform.position = position; item.transform.localScale = scale;
            item.GetComponent<Renderer>().material = material;
            return item;
        }

        private readonly System.Collections.Generic.Dictionary<Color, Material> materialCache =
            new System.Collections.Generic.Dictionary<Color, Material>();

        private Material Mat(Color color)
        {
            if (materialCache.TryGetValue(color, out Material cached))
                return cached;

            Shader shader = Shader.Find("Standard");
            if (shader == null)
                shader = Shader.Find("Legacy Shaders/Diffuse");
            Material material = new Material(shader);
            material.color = color;
            materialCache.Add(color, material);
            return material;
        }

        public void Collect(PickupType type)
        {
            switch (type)
            {
                case PickupType.Food:
                    PlayerStats.AddFoodItem();
                    hasFood = true;
                    supplies++;
                    hud.SetMessage("Консервы убраны в рюкзак. Нажми ЕДА, чтобы поесть.");
                    break;
                case PickupType.Water:
                    PlayerStats.AddWaterItem();
                    hasWater = true;
                    supplies++;
                    hud.SetMessage("Бутылка воды в рюкзаке. Нажми ВОДА, чтобы пить.");
                    break;
                case PickupType.Medkit:
                    PlayerStats.AddMedkitItem();
                    hud.SetMessage("Аптечка добавлена в рюкзак.");
                    break;
                case PickupType.Ammo:
                    PlayerStats.AddAmmo();
                    hud.SetMessage("Патроны подобраны и сохранены.");
                    break;
            }

            if (radioReached) return;
            if (hasFood && hasWater)
                CurrentObjective = "Доберитесь до радиостанции на востоке (у высокой вышки).";
            else if (hasFood)
                CurrentObjective = "Найдите бутылку воды (1/2).";
            else if (hasWater)
                CurrentObjective = "Найдите консервы (1/2).";
            else
                CurrentObjective = "Найдите консервы и воду (0/2).";
        }

        public void ReachRadioStation()
        {
            if (radioReached) return;
            if (!hasFood || !hasWater)
            {
                hud.SetMessage("Для пути дальше нужны и еда, и вода.");
                return;
            }
            radioReached = true;
            CurrentObjective = "ГЛАВА 1 ЗАВЕРШЕНА • В эфире слышен голос: «Если ты меня слышишь — не приезжай в центр...»";
            hud.SetMessage("Сигнал пойман. Кто-то ещё жив.");
        }

        public void OnZombieKilled() { kills++; hud?.SetMessage("Заражённый устранён."); }
    }
}
