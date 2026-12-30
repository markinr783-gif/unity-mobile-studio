using UnityEngine;

namespace LastDays
{
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }
        public PlayerController Player { get; private set; }
        public SurvivalStats PlayerStats { get; private set; }
        public bool IsGameOver { get; private set; }
        public bool IsFreeRoam { get; private set; }
        public bool WorldReady { get; private set; }
        public bool AppearanceRebuildPending => appearanceRebuildPending;
        public string WorldStartupError { get; private set; }
        public int Kills => kills;
        public bool RadioUnlocked => hasFood && hasWater && !radioReached;
        public bool SchoolCampUnlocked => radioReached && !schoolCampReached && !IsFreeRoam;
        public Vector3 RadioStationPosition { get; private set; }
        public Vector3 SchoolCampPosition { get; private set; }
        public Vector3 PharmacyPosition { get; private set; }
        public Vector3 HospitalPosition { get; private set; }
        public bool HospitalAccessCardFound => hospitalAccessCardFound;
        public bool UndergroundPowerRestored => undergroundPowerRestored;
        public bool UndergroundAccessUnlocked => undergroundMissionStarted && undergroundPowerRestored && undergroundAccessCardFound;
        public bool IndustrialAlarmActive => industrialMissionStarted && !industrialAlarmDisabled;
        public Vector3 UndergroundEntrancePosition { get; private set; }
        public Vector3 IndustrialDepotEntrancePosition { get; private set; }
        public Vector3 BusStationPosition { get; private set; }
        public Vector3 RelayStationPosition { get; private set; }
        public Vector3 FinalCheckpointPosition { get; private set; }
        public bool FinalGeneratorRestored => finalGeneratorRestored;
        public bool CampaignCompleted => campaignCompleted;
        public string CurrentObjective { get; private set; } = "Найдите консервы и воду (0/2).";

        public void EmitNoise(Vector3 position, float radius, float duration)
        {
            if (IsGameOver || !IsFiniteNoiseValue(position.x) ||
                !IsFiniteNoiseValue(position.y) || !IsFiniteNoiseValue(position.z) ||
                !IsFiniteNoiseValue(radius) || !IsFiniteNoiseValue(duration) ||
                radius <= 0f || duration <= 0f) return;

            // Keep malformed or extreme callers from creating effectively global,
            // permanent sound events that overload infected perception.
            recentNoisePosition = position;
            recentNoiseRadius = Mathf.Min(radius, 200f);
            recentNoiseUntil = Time.time + Mathf.Min(duration, 30f);
        }

        private static bool IsFiniteNoiseValue(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        public bool TryGetActiveNoise(out Vector3 position, out float radius)
        {
            position = recentNoisePosition;
            radius = recentNoiseRadius;
            if (Time.time >= recentNoiseUntil)
            {
                radius = 0f;
                return false;
            }
            return recentNoiseRadius > 0f;
        }
        private MobileHUD hud;
        private int supplies;
        private int kills;
        private bool radioReached;
        private bool schoolCampReached;
        private int campGatePartsFound;
        private bool sashaClueFound;
        private bool campReturned;
        private bool pharmacySupplyFound;
        private bool lenaNoteFound;
        private bool pharmacyReturned;
        private int redZoneToolsFound;
        private bool hospitalAccessCardFound;
        private bool redZoneSecured;
        private bool hospitalRecordsFound;
        private bool lenaTraceFound;
        private bool hospitalMissionReturned;
        private bool undergroundMissionStarted;
        private bool undergroundPowerRestored;
        private bool undergroundAccessCardFound;
        private bool undergroundLenaRecordingFound;
        private bool undergroundMissionReturned;
        private bool industrialMissionStarted;
        private bool industrialAlarmDisabled;
        private int industrialFuelCanistersFound;
        private bool industrialDispatchNoteFound;
        private bool industrialMissionCompleted;
        private bool busMissionStarted;
        private bool busBatteryFound;
        private int busEnginePartsFound;
        private bool busRouteMapFound;
        private bool busMissionCompleted;
        private bool relayMissionStarted;
        private bool relayPowerRestored;
        private bool relaySignalRecovered;
        private bool relayCoordinatesFound;
        private bool relayMissionCompleted;
        private bool finalCheckpointReached;
        private bool finalGeneratorRestored;
        private bool finalSignalFired;
        private bool finalGateOpened;
        private bool campaignCompleted;
        private bool hasFood;
        private bool hasWater;
        private bool importedPlayerModel;
        private bool appearanceRebuildPending;
        private bool sessionStarted;
        private float saveTimer;
        private Vector3 recentNoisePosition;
        private float recentNoiseRadius;
        private float recentNoiseUntil;
        private Transform worldRoot;
        private Transform worldActorsRoot;
        private Transform worldLootRoot;
        private readonly System.Collections.Generic.HashSet<string> persistentWorldKeys =
            new System.Collections.Generic.HashSet<string>();

        public bool HasSavedGame => PlayerPrefs.GetInt("LastDays.SaveVersion", 0) > 0;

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

            try
            {
                worldRoot = new GameObject("Riverton World").transform;
                BuildLighting();
                BuildWorld();
                BuildPlayer();
                BuildZombies();
                BuildPickups();
                BuildSearchableContainers();
                BuildRadioStation();
                BuildSchoolCamp();
                BuildPharmacy();
                BuildHospital();
                BuildUndergroundTunnel();
                BuildIndustrialDistrict();
                BuildBusStation();
                BuildRelayStation();
                BuildFinalCheckpoint();
                Camera startupCamera = Camera.main;
                if (startupCamera == null) startupCamera = FindObjectOfType<Camera>();
                WorldReady = Player != null && PlayerStats != null &&
                    startupCamera != null && startupCamera.isActiveAndEnabled;
                if (!WorldReady)
                    throw new System.InvalidOperationException("Игрок или игровая камера не были созданы.");
                Debug.Log("[LastDays] World initialization completed. Player and camera are ready.");
            }
            catch (System.Exception exception)
            {
                WorldReady = false;
                WorldStartupError = exception.GetType().Name + ": " + exception.Message;
                Debug.LogError("[LastDays] World initialization failed: " + WorldStartupError);
                Debug.LogException(exception);
                hud?.SetMessage("ОШИБКА ЗАПУСКА МИРА\\n" + WorldStartupError);
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveGame();
        }

        private void OnApplicationQuit() { SaveGame(); }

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
            if (Time.timeScale > 0f && sessionStarted)
            {
                saveTimer += Time.deltaTime;
                if (saveTimer >= 20f) { saveTimer = 0f; SaveGame(); }
            }
            if (PlayerStats == null || IsGameOver) return;
            if (PlayerStats.Health <= 0f)
            {
                IsGameOver = true;
                Time.timeScale = 0f;
                MobileHUD.SetMove(Vector2.zero);
                MobileHUD.SetSprint(false);
                MobileHUD.SetSneak(false);
                MobileHUD.ResetLookInput();
                // Do not let Continue reload an older pre-death snapshot.
                PlayerPrefs.DeleteKey("LastDays.SaveVersion");
                PlayerPrefs.Save();
                hud?.SetMessage("ТЫ ПОГИБ\nРивертон тебя не отпустил...");
                CurrentObjective = "КОНЕЦ ИГРЫ • Начни новую попытку, чтобы выжить снова.";
                Debug.Log("[LastDays] Game over. The previous continue-save was invalidated.");
            }
        }

        private void BuildLighting()
        {
            RenderSettings.ambientLight = new Color(0.34f, 0.37f, 0.39f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.39f, 0.43f, 0.43f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 48f;
            RenderSettings.fogEndDistance = 115f;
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
            CreatePrimitive(PrimitiveType.Plane, "Overgrown asphalt ground", new Vector3(0, -0.12f, 0), new Vector3(14, 1, 22), ground, worldRoot);
            Material road = Mat(new Color(0.12f, 0.13f, 0.14f));
            CreatePrimitive(PrimitiveType.Cube, "Main road", new Vector3(0, -0.02f, 0), new Vector3(13f, 0.08f, 7f), road, worldRoot);
            BuildStreetDetails();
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
                if (i == 0)
                    BuildStarterHouseInterior(p, wall, concrete, roof);
                else if (i == 1 || i == 2)
                    BuildLootHouseInterior(p, wall, concrete, roof);
                else
                    CreatePrimitive(PrimitiveType.Cube, "Abandoned house " + i, p + new Vector3(0, 2.1f, 0), new Vector3(10, 4.2f, 8), wall, worldRoot);
                GameObject roofObject = CreatePrimitive(PrimitiveType.Cube, "Roof " + i, p + new Vector3(0, 4.35f, 0), new Vector3(10.8f, 0.45f, 8.8f), roof, worldRoot);
                IsometricRoofVisibility roofVisibility = roofObject.AddComponent<IsometricRoofVisibility>();
                roofVisibility.Initialize(8.5f);
                CreatePrimitive(PrimitiveType.Cube, "Side window " + i, p + new Vector3(5.04f, 2.5f, 1.5f), new Vector3(0.08f, 1.2f, 1.5f), glass, worldRoot);
                for (int w = 0; w < 3; w++)
                {
                    float wx = -3f + w * 3f;
                    CreatePrimitive(PrimitiveType.Cube, "Front window frame", p + new Vector3(wx, 2.55f, 4.07f), new Vector3(1.55f, 1.35f, 0.12f), roof, worldRoot);
                    CreatePrimitive(PrimitiveType.Cube, "Front window glass", p + new Vector3(wx, 2.55f, 4.15f), new Vector3(1.28f, 1.08f, 0.05f), glass, worldRoot);
                    CreatePrimitive(PrimitiveType.Cube, "Broken window divider", p + new Vector3(wx, 2.55f, 4.19f), new Vector3(0.06f, 1.08f, 0.04f), concrete, worldRoot);
                    if (i >= 3 && ((i + w) % 2 == 0))
                    {
                        CreateDecoration(PrimitiveType.Cube, "Boarded window upper plank",
                            p + new Vector3(wx, 2.86f, 4.23f), new Vector3(1.25f, 0.12f, 0.06f), Mat(new Color(0.25f, 0.17f, 0.11f)));
                        CreateDecoration(PrimitiveType.Cube, "Boarded window lower plank",
                            p + new Vector3(wx, 2.26f, 4.23f), new Vector3(1.25f, 0.12f, 0.06f), Mat(new Color(0.25f, 0.17f, 0.11f)));
                        CreateDecoration(PrimitiveType.Cube, "Boarded window diagonal plank",
                            p + new Vector3(wx, 2.55f, 4.25f), new Vector3(0.12f, 0.92f, 0.06f), Mat(new Color(0.31f, 0.21f, 0.13f))).transform.rotation =
                            Quaternion.Euler(0f, 0f, 36f);
                    }
                }
                if (i == 0 || i == 1)
                {
                    CreatePrimitive(PrimitiveType.Cube, "Door frame left post " + i, p + new Vector3(-2.94f, 1.05f, 4.08f), new Vector3(0.14f, 2.15f, 0.16f), concrete, worldRoot);
                    CreatePrimitive(PrimitiveType.Cube, "Door frame right post " + i, p + new Vector3(-1.46f, 1.05f, 4.08f), new Vector3(0.14f, 2.15f, 0.16f), concrete, worldRoot);
                    CreatePrimitive(PrimitiveType.Cube, "Door frame lintel " + i, p + new Vector3(-2.2f, 2.12f, 4.08f), new Vector3(1.55f, 0.16f, 0.16f), concrete, worldRoot);
                }
                else
                {
                    CreatePrimitive(PrimitiveType.Cube, "Door frame", p + new Vector3(-2.2f, 1.05f, 4.08f), new Vector3(1.55f, 2.15f, 0.16f), concrete, worldRoot);
                    CreatePrimitive(PrimitiveType.Cube, "Front door", p + new Vector3(-2.2f, 1f, 4.18f), new Vector3(1.3f, 2f, 0.12f), roof, worldRoot);
                    CreatePrimitive(PrimitiveType.Cube, "Door handle", p + new Vector3(-1.72f, 1f, 4.27f), new Vector3(0.07f, 0.07f, 0.06f), Mat(new Color(0.62f, 0.55f, 0.34f)), worldRoot);
                }
                CreatePrimitive(PrimitiveType.Cube, "Roof vent", p + new Vector3(2.8f, 4.72f, -1.8f), new Vector3(1.1f, 0.35f, 0.9f), roof, worldRoot);
            }
            Material treeTrunk = Mat(new Color(0.20f, 0.13f, 0.08f));
            Material leaves = Mat(new Color(0.12f, 0.22f, 0.12f));
            for (int i = 0; i < 36; i++)
            {
                float x = Mathf.Sin(i * 2.31f) * Random.Range(25f, 54f);
                float z = Mathf.Cos(i * 1.73f) * Random.Range(25f, 54f);
                // Keep the planned industrial warehouse footprint clear of random tree colliders.
                if ((Mathf.Abs(x - 49f) < 11f && Mathf.Abs(z + 50f) < 10f) ||
                    (Mathf.Abs(x - 49f) < 14f && Mathf.Abs(z - 65f) < 12f) ||
                    (Mathf.Abs(x - 49f) < 13f && Mathf.Abs(z + 11f) < 11f)) continue;
                CreatePrimitive(PrimitiveType.Cylinder, "Tree trunk", new Vector3(x, 1.2f, z), new Vector3(0.28f, 1.2f, 0.28f), treeTrunk, worldRoot);
                CreateDecoration(PrimitiveType.Sphere, "Tree canopy", new Vector3(x, 3.2f, z), new Vector3(2f, 2.2f, 2f), leaves);
            }
            // Wrecked cars frame the road and create cover.
            Material carPaint = Mat(new Color(0.20f, 0.23f, 0.27f));
            Material rubber = Mat(new Color(0.055f, 0.06f, 0.06f));
            Material hub = Mat(new Color(0.38f, 0.39f, 0.37f));
            Material rust = Mat(new Color(0.31f, 0.18f, 0.12f));
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = new Vector3(-6f + i * 4f, 0.65f, i % 2 == 0 ? -5.2f : 5.2f);
                GameObject body = CreatePrimitive(PrimitiveType.Cube, "Abandoned car body", p, new Vector3(3.2f, 1.1f, 1.7f), carPaint, worldRoot);
                body.transform.rotation = Quaternion.Euler(0f, (i % 2 == 0 ? -5f : 7f), 0f);
                CreatePrimitive(PrimitiveType.Cube, "Car cabin", p + Vector3.up * 0.85f, new Vector3(1.8f, 0.75f, 1.5f), glass, worldRoot);
                for (int axle = -1; axle <= 1; axle += 2)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 wheelPos = p + new Vector3(axle * 1.02f, -0.34f, side * 0.88f);
                        GameObject wheel = CreatePrimitive(PrimitiveType.Cylinder, "Wrecked car tyre", wheelPos, new Vector3(0.72f, 0.22f, 0.72f), rubber, worldRoot);
                        wheel.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                        GameObject hubCap = CreatePrimitive(PrimitiveType.Cylinder, "Damaged wheel hub", wheelPos + new Vector3(0f, 0f, side * 0.13f), new Vector3(0.32f, 0.08f, 0.32f), hub, worldRoot);
                        hubCap.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    }
                }
                CreatePrimitive(PrimitiveType.Cube, "Broken windshield", p + new Vector3(0f, 1.23f, -0.68f), new Vector3(1.45f, 0.035f, 0.62f), rust, worldRoot);
                CreatePrimitive(PrimitiveType.Cube, "Missing door panel", p + new Vector3(0f, 0.72f, 0.87f), new Vector3(1.05f, 0.62f, 0.045f), rust, worldRoot);
            }

            // Add low-cost environmental storytelling after the core street geometry.
            BuildTownAtmosphere();
        }

        private void BuildTownAtmosphere()
        {
            Material weatheredWood = Mat(new Color(0.25f, 0.18f, 0.12f));
            Material utilityMetal = Mat(new Color(0.16f, 0.19f, 0.20f));
            Material cableMaterial = Mat(new Color(0.055f, 0.065f, 0.07f));
            Material warningPaint = Mat(new Color(0.72f, 0.39f, 0.12f));
            Material stainedConcrete = Mat(new Color(0.29f, 0.30f, 0.28f));
            Material fadedSign = Mat(new Color(0.57f, 0.54f, 0.44f));
            Material grass = Mat(new Color(0.16f, 0.23f, 0.12f));

            // Four utility poles and sagging cables frame the street without crossing the player route.
            Vector3[] poleBases =
            {
                new Vector3(-8.1f, 0f, -7.8f),
                new Vector3(8.1f, 0f, -7.8f),
                new Vector3(-8.1f, 0f, 7.8f),
                new Vector3(8.1f, 0f, 7.8f)
            };
            for (int i = 0; i < poleBases.Length; i++)
            {
                Vector3 basePosition = poleBases[i];
                CreateDecoration(PrimitiveType.Cylinder, "Riverton utility pole " + i,
                    basePosition + Vector3.up * 2.65f, new Vector3(0.16f, 2.65f, 0.16f), utilityMetal);
                CreateDecoration(PrimitiveType.Cube, "Utility pole crossarm " + i,
                    basePosition + new Vector3(0f, 5.15f, 0f), new Vector3(1.05f, 0.12f, 0.16f), weatheredWood);
                for (int insulator = -1; insulator <= 1; insulator++)
                {
                    CreateDecoration(PrimitiveType.Sphere, "Utility pole insulator",
                        basePosition + new Vector3(insulator * 0.38f, 5.28f, 0f),
                        new Vector3(0.16f, 0.16f, 0.16f), stainedConcrete);
                }
            }

            CreateUtilityCable(new Vector3(-8.1f, 5.28f, -7.8f), new Vector3(8.1f, 5.28f, -7.8f), cableMaterial);
            CreateUtilityCable(new Vector3(-8.1f, 5.28f, 7.8f), new Vector3(8.1f, 5.28f, 7.8f), cableMaterial);

            // A damaged district sign gives the central street a recognizable location.
            CreateDecoration(PrimitiveType.Cube, "Riverton district sign post",
                new Vector3(8.35f, 1.7f, 0f), new Vector3(0.16f, 3.4f, 0.16f), utilityMetal);
            CreateDecoration(PrimitiveType.Cube, "Riverton district sign board",
                new Vector3(8.25f, 2.95f, 0f), new Vector3(0.18f, 1.45f, 3.9f), fadedSign);
            AddWorldLabel("Riverton district sign lettering", "РИВЕРТОН\nСЕВЕРНЫЙ РАЙОН",
                new Vector3(8.14f, 2.95f, 0f), 0.075f, new Color(0.13f, 0.15f, 0.14f), new Vector3(0f, -90f, 0f));

            // Roadside barricades and cones add believable cover but stay outside the main lane.
            CreateDecoration(PrimitiveType.Cube, "Damaged roadside barricade west",
                new Vector3(-7.9f, 0.48f, 10.1f), new Vector3(2.6f, 0.9f, 0.5f), stainedConcrete);
            CreateDecoration(PrimitiveType.Cube, "Damaged roadside barricade east",
                new Vector3(7.9f, 0.48f, -10.1f), new Vector3(2.6f, 0.9f, 0.5f), stainedConcrete);
            for (int i = 0; i < 3; i++)
            {
                Vector3 conePosition = new Vector3(6.6f + (i % 2) * 0.55f, 0.42f, 8.1f + i * 0.75f);
                CreateDecoration(PrimitiveType.Cylinder, "Abandoned road warning cone " + i,
                    conePosition, new Vector3(0.22f, 0.42f, 0.22f), warningPaint);
                CreateDecoration(PrimitiveType.Cylinder, "Cone reflective band " + i,
                    conePosition + Vector3.up * 0.22f, new Vector3(0.225f, 0.07f, 0.225f), fadedSign);
            }

            // Pallets, refuse and grass break up the empty edges of the street.
            CreateDecoration(PrimitiveType.Cube, "Collapsed wooden pallet base",
                new Vector3(-9.1f, 0.13f, 2.1f), new Vector3(1.45f, 0.18f, 0.9f), weatheredWood);
            for (int i = 0; i < 4; i++)
            {
                CreateDecoration(PrimitiveType.Cube, "Pallet slat " + i,
                    new Vector3(-9.1f, 0.25f, 1.78f + i * 0.21f), new Vector3(1.35f, 0.07f, 0.08f), fadedSign);
            }
            CreateDecoration(PrimitiveType.Cylinder, "Overturned street refuse drum",
                new Vector3(9.2f, 0.42f, -2.6f), new Vector3(0.52f, 0.42f, 0.52f), utilityMetal).transform.rotation =
                Quaternion.Euler(90f, 0f, 22f);

            for (int i = 0; i < 18; i++)
            {
                float x = Mathf.Sin(i * 2.17f) * 9.4f;
                float z = Mathf.Cos(i * 1.61f) * 10.6f;
                if (Mathf.Abs(x) < 6.8f && Mathf.Abs(z) < 5.6f) continue;
                float height = 0.18f + (i % 3) * 0.08f;
                GameObject tuft = CreateDecoration(PrimitiveType.Cube, "Cracked pavement grass " + i,
                    new Vector3(x, height * 0.5f, z), new Vector3(0.10f, height, 0.10f), grass);
                tuft.transform.rotation = Quaternion.Euler(0f, i * 37f, 18f);
            }
        }

        private void CreateUtilityCable(Vector3 start, Vector3 end, Material material)
        {
            GameObject cableObject = new GameObject("Sagging overhead utility cable");
            cableObject.transform.SetParent(worldRoot, true);
            LineRenderer cable = cableObject.AddComponent<LineRenderer>();
            cable.useWorldSpace = true;
            cable.positionCount = 3;
            cable.SetPosition(0, start);
            cable.SetPosition(1, Vector3.Lerp(start, end, 0.5f) + Vector3.down * 0.42f);
            cable.SetPosition(2, end);
            cable.startWidth = 0.045f;
            cable.endWidth = 0.045f;
            cable.sharedMaterial = material;
            cable.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cable.receiveShadows = false;
        }

        private GameObject CreateDecoration(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject item = CreatePrimitive(type, name, position, scale, material, worldRoot);
            Collider itemCollider = item.GetComponent<Collider>();
            if (itemCollider != null) itemCollider.enabled = false;
            return item;
        }

        private void AddWorldLabel(string objectName, string value, Vector3 position,
            float characterSize, Color color, Vector3 rotation)
        {
            GameObject labelObject = new GameObject(objectName);
            labelObject.transform.SetParent(worldRoot, true);
            labelObject.transform.position = position;
            labelObject.transform.rotation = Quaternion.Euler(rotation);

            TextMesh label = labelObject.AddComponent<TextMesh>();
            label.text = value;
            label.fontSize = 64;
            label.characterSize = characterSize;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = color;
            label.richText = false;

            MeshRenderer labelRenderer = labelObject.GetComponent<MeshRenderer>();
            if (labelRenderer != null)
            {
                labelRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                labelRenderer.receiveShadows = false;
            }
        }

        private void BuildStarterHouseInterior(Vector3 p, Material wall, Material concrete, Material roof)
        {
            Material floor = Mat(new Color(0.27f, 0.25f, 0.21f));
            Material furniture = Mat(new Color(0.25f, 0.18f, 0.13f));
            Material fabric = Mat(new Color(0.34f, 0.36f, 0.31f));

            // First house is now a real walk-in shell rather than a solid block.
            CreatePrimitive(PrimitiveType.Cube, "Starter house floor", p + new Vector3(0f, 0.02f, 0f),
                new Vector3(9.75f, 0.16f, 7.75f), floor, worldRoot);
            CreateIsometricOccluder(PrimitiveType.Cube, "Starter house rear wall", p + new Vector3(0f, 2.1f, -3.94f),
                new Vector3(10f, 4.2f, 0.12f), wall, worldRoot, 8.5f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Starter house left wall", p + new Vector3(-4.94f, 2.1f, 0f),
                new Vector3(0.12f, 4.2f, 8f), wall, worldRoot, 8.5f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Starter house right wall", p + new Vector3(4.94f, 2.1f, 0f),
                new Vector3(0.12f, 4.2f, 8f), wall, worldRoot, 8.5f);

            // Leave a 1.55 m doorway in the front wall.
            CreateIsometricOccluder(PrimitiveType.Cube, "Starter house front left wall", p + new Vector3(-4f, 2.1f, 3.94f),
                new Vector3(2f, 4.2f, 0.12f), wall, worldRoot, 8.5f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Starter house front right wall", p + new Vector3(1.8f, 2.1f, 3.94f),
                new Vector3(6.4f, 4.2f, 0.12f), wall, worldRoot, 8.5f);

            // Basic furniture gives the room readable scale and useful cover.
            CreatePrimitive(PrimitiveType.Cube, "Abandoned kitchen counter", p + new Vector3(2.7f, 0.62f, -2.65f),
                new Vector3(2.8f, 1.15f, 0.72f), furniture, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Kitchen worktop", p + new Vector3(2.7f, 1.22f, -2.65f),
                new Vector3(2.95f, 0.10f, 0.82f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Old dining table", p + new Vector3(1.2f, 0.82f, 0.45f),
                new Vector3(1.8f, 0.12f, 1.1f), furniture, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Old sofa", p + new Vector3(-3.1f, 0.48f, -1.8f),
                new Vector3(2.2f, 0.82f, 0.95f), fabric, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Bedroom mattress", p + new Vector3(-3.1f, 0.32f, 1.65f),
                new Vector3(2.2f, 0.35f, 1.15f), fabric, worldRoot);

            // Small layered props make the starter room read like a lived-in home from above.
            Material rug = Mat(new Color(0.31f, 0.25f, 0.19f));
            Material brass = Mat(new Color(0.48f, 0.39f, 0.23f));
            Material plantPot = Mat(new Color(0.34f, 0.24f, 0.17f));
            Material plantLeaves = Mat(new Color(0.18f, 0.29f, 0.16f));
            CreateDecoration(PrimitiveType.Cube, "Starter house woven floor rug",
                p + new Vector3(0.9f, 0.13f, 0.45f), new Vector3(3.0f, 0.06f, 2.1f), rug);
            CreateDecoration(PrimitiveType.Cube, "Starter house rug border",
                p + new Vector3(0.9f, 0.17f, 0.45f), new Vector3(2.7f, 0.025f, 1.8f), fabric);
            CreateDecoration(PrimitiveType.Cube, "Starter house framed wall picture",
                p + new Vector3(0.1f, 3.0f, -3.84f), new Vector3(1.65f, 1.05f, 0.06f), brass);
            CreateDecoration(PrimitiveType.Cube, "Starter house faded picture canvas",
                p + new Vector3(0.1f, 3.0f, -3.79f), new Vector3(1.42f, 0.82f, 0.025f), fabric);
            CreateDecoration(PrimitiveType.Cylinder, "Starter house floor lamp base",
                p + new Vector3(-4.0f, 0.12f, -2.6f), new Vector3(0.42f, 0.12f, 0.42f), brass);
            CreateDecoration(PrimitiveType.Cylinder, "Starter house floor lamp stem",
                p + new Vector3(-4.0f, 1.05f, -2.6f), new Vector3(0.075f, 0.95f, 0.075f), brass);
            CreateDecoration(PrimitiveType.Cylinder, "Starter house floor lamp shade",
                p + new Vector3(-4.0f, 1.95f, -2.6f), new Vector3(0.42f, 0.28f, 0.42f), fabric);
            CreateDecoration(PrimitiveType.Cylinder, "Starter house plant pot",
                p + new Vector3(4.0f, 0.34f, 1.8f), new Vector3(0.48f, 0.34f, 0.48f), plantPot);
            CreateDecoration(PrimitiveType.Sphere, "Starter house potted plant",
                p + new Vector3(4.0f, 0.95f, 1.8f), new Vector3(0.92f, 1.05f, 0.92f), plantLeaves);

            // A hinged door swings clear when the survivor approaches.
            GameObject hinge = new GameObject("Starter house hinged front door");
            hinge.transform.SetParent(worldRoot);
            hinge.transform.position = p + new Vector3(-2.85f, 0f, 4.02f);
            GameObject door = CreatePrimitive(PrimitiveType.Cube, "Wooden front door", Vector3.zero,
                new Vector3(1.3f, 2f, 0.12f), roof, hinge.transform);
            door.transform.localPosition = new Vector3(0.65f, 1f, 0.06f);
            GameObject handle = CreatePrimitive(PrimitiveType.Sphere, "Front door handle", Vector3.zero,
                new Vector3(0.10f, 0.10f, 0.10f), Mat(new Color(0.68f, 0.57f, 0.32f)), door.transform);
            handle.transform.localPosition = new Vector3(0.43f, 0f, 0.07f);

            BoxCollider proximity = hinge.AddComponent<BoxCollider>();
            proximity.isTrigger = true;
            proximity.size = new Vector3(2.5f, 2.5f, 3.2f);
            Rigidbody body = hinge.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            hinge.AddComponent<BuildingDoor>();
        }

        private void BuildLootHouseInterior(Vector3 p, Material wall, Material concrete, Material roof)
        {
            Material floor = Mat(new Color(0.24f, 0.23f, 0.20f));
            Material furniture = Mat(new Color(0.20f, 0.16f, 0.12f));
            Material fabric = Mat(new Color(0.30f, 0.28f, 0.24f));

            // Second accessible house: a compact living room and storage corner.
            CreatePrimitive(PrimitiveType.Cube, "Loot house floor", p + new Vector3(0f, 0.02f, 0f),
                new Vector3(9.75f, 0.16f, 7.75f), floor, worldRoot);
            CreateIsometricOccluder(PrimitiveType.Cube, "Loot house rear wall", p + new Vector3(0f, 2.1f, -3.94f),
                new Vector3(10f, 4.2f, 0.12f), wall, worldRoot, 8.5f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Loot house left wall", p + new Vector3(-4.94f, 2.1f, 0f),
                new Vector3(0.12f, 4.2f, 8f), wall, worldRoot, 8.5f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Loot house right wall", p + new Vector3(4.94f, 2.1f, 0f),
                new Vector3(0.12f, 4.2f, 8f), wall, worldRoot, 8.5f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Loot house front left wall", p + new Vector3(-4f, 2.1f, 3.94f),
                new Vector3(2f, 4.2f, 0.12f), wall, worldRoot, 8.5f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Loot house front right wall", p + new Vector3(1.8f, 2.1f, 3.94f),
                new Vector3(6.4f, 4.2f, 0.12f), wall, worldRoot, 8.5f);

            CreatePrimitive(PrimitiveType.Cube, "Loot house storage shelf", p + new Vector3(3.55f, 1.0f, -2.7f),
                new Vector3(1.8f, 1.9f, 0.55f), furniture, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Loot house dining table", p + new Vector3(0.9f, 0.78f, -0.2f),
                new Vector3(1.7f, 0.12f, 1.1f), furniture, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Loot house sofa", p + new Vector3(-3.2f, 0.48f, -1.7f),
                new Vector3(2.2f, 0.82f, 0.95f), fabric, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Loot house fallen cabinet", p + new Vector3(2.7f, 0.55f, 2.3f),
                new Vector3(1.25f, 1.0f, 0.65f), roof, worldRoot);

            // Lightweight interior partitions create separate living, kitchen,
            // and bedroom spaces while leaving clear walk-through openings.
            CreateIsometricOccluder(PrimitiveType.Cube, "Interior partition kitchen side", p + new Vector3(1.25f, 2.0f, -2.35f),
                new Vector3(0.12f, 4.0f, 2.9f), wall, worldRoot, 8.5f);
            // Split the bedroom partition and leave a 1.5 m passage aligned with the front entrance.
            CreateIsometricOccluder(PrimitiveType.Cube, "Interior partition bedroom left", p + new Vector3(-3.25f, 2.0f, 1.15f),
                new Vector3(1.5f, 4.0f, 0.12f), wall, worldRoot, 8.5f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Interior partition bedroom right", p + new Vector3(-0.5f, 2.0f, 1.15f),
                new Vector3(1.0f, 4.0f, 0.12f), wall, worldRoot, 8.5f);
            CreatePrimitive(PrimitiveType.Cube, "Bedroom bed frame", p + new Vector3(-3.35f, 0.34f, 2.65f),
                new Vector3(2.25f, 0.42f, 1.25f), furniture, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Bedroom mattress", p + new Vector3(-3.35f, 0.62f, 2.65f),
                new Vector3(2.12f, 0.18f, 1.12f), fabric, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Kitchen sink cabinet", p + new Vector3(3.35f, 0.58f, -0.15f),
                new Vector3(1.15f, 1.05f, 0.72f), furniture, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Kitchen sink basin", p + new Vector3(3.35f, 1.14f, -0.15f),
                new Vector3(0.72f, 0.10f, 0.52f), concrete, worldRoot);

            GameObject hinge = new GameObject("Loot house hinged front door");
            hinge.transform.SetParent(worldRoot);
            hinge.transform.position = p + new Vector3(-2.85f, 0f, 4.02f);
            GameObject door = CreatePrimitive(PrimitiveType.Cube, "Loot house wooden door", Vector3.zero,
                new Vector3(1.3f, 2f, 0.12f), roof, hinge.transform);
            door.transform.localPosition = new Vector3(0.65f, 1f, 0.06f);
            GameObject handle = CreatePrimitive(PrimitiveType.Sphere, "Loot house door handle", Vector3.zero,
                new Vector3(0.10f, 0.10f, 0.10f), Mat(new Color(0.68f, 0.57f, 0.32f)), door.transform);
            handle.transform.localPosition = new Vector3(0.43f, 0f, 0.07f);

            BoxCollider proximity = hinge.AddComponent<BoxCollider>();
            proximity.isTrigger = true;
            proximity.size = new Vector3(2.5f, 2.5f, 3.2f);
            Rigidbody body = hinge.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            hinge.AddComponent<BuildingDoor>();
        }

        private void BuildStreetDetails()
        {
            Material linePaint = Mat(new Color(0.72f, 0.68f, 0.48f));
            Material curb = Mat(new Color(0.43f, 0.43f, 0.39f));
            Material sidewalk = Mat(new Color(0.31f, 0.32f, 0.30f));
            Material lampMetal = Mat(new Color(0.13f, 0.15f, 0.16f));
            Material lampGlass = Mat(new Color(0.72f, 0.63f, 0.39f));

            // Broken lane markings and raised sidewalks.
            for (int i = 0; i < 7; i++)
            {
                float x = -5.7f + i * 1.9f;
                CreatePrimitive(PrimitiveType.Cube, "Faded road centre line", new Vector3(x, 0.035f, 0), new Vector3(0.85f, 0.012f, 0.10f), linePaint, worldRoot);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * 4.05f;
                CreatePrimitive(PrimitiveType.Cube, "Sidewalk", new Vector3(0, 0.02f, z), new Vector3(15f, 0.12f, 1.0f), sidewalk, worldRoot);
                CreatePrimitive(PrimitiveType.Cube, "Concrete curb", new Vector3(0, 0.10f, side * 3.55f), new Vector3(15f, 0.22f, 0.16f), curb, worldRoot);
            }

            // A small number of street lamps keeps the mobile scene inexpensive.
            for (int i = 0; i < 3; i++)
            {
                float x = -4.8f + i * 4.8f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 basePos = new Vector3(x, 0, side * 5.2f);
                    CreatePrimitive(PrimitiveType.Cylinder, "Street lamp pole", basePos + Vector3.up * 2.5f, new Vector3(0.09f, 2.5f, 0.09f), lampMetal, worldRoot);
                    CreatePrimitive(PrimitiveType.Cube, "Street lamp arm", basePos + new Vector3(0.35f, 4.85f, 0), new Vector3(0.8f, 0.08f, 0.08f), lampMetal, worldRoot);
                    CreatePrimitive(PrimitiveType.Cube, "Street lamp housing", basePos + new Vector3(0.72f, 4.78f, 0), new Vector3(0.42f, 0.16f, 0.24f), lampGlass, worldRoot);
                }
            }

            // Faded pedestrian crossing: worn paint, not bright clean stripes.
            Material crossingPaint = Mat(new Color(0.58f, 0.57f, 0.49f));
            for (int stripe = 0; stripe < 7; stripe++)
            {
                float x = -3.0f + stripe * 1.0f;
                CreateDecoration(PrimitiveType.Cube, "Worn pedestrian crossing stripe " + stripe,
                    new Vector3(x, 0.031f, 0f), new Vector3(0.52f, 0.018f, 5.35f), crossingPaint);
            }

            // Shallow potholes, branching cracks and a recessed storm drain.
            Material asphaltDamage = Mat(new Color(0.075f, 0.082f, 0.082f));
            Material wetAsphalt = Mat(new Color(0.10f, 0.14f, 0.15f));
            Material drainMetal = Mat(new Color(0.22f, 0.24f, 0.23f));
            for (int i = 0; i < 4; i++)
            {
                float x = -5.0f + i * 3.15f;
                float z = i % 2 == 0 ? -2.15f : 2.05f;
                CreateDecoration(PrimitiveType.Cylinder, "Road pothole " + i,
                    new Vector3(x, 0.027f, z), new Vector3(0.48f, 0.012f, 0.32f), asphaltDamage);
                CreateDecoration(PrimitiveType.Cube, "Road crack branch A " + i,
                    new Vector3(x + 0.42f, 0.034f, z + 0.10f), new Vector3(0.72f, 0.012f, 0.025f), asphaltDamage).transform.rotation =
                    Quaternion.Euler(0f, 11f, 0f);
                CreateDecoration(PrimitiveType.Cube, "Road crack branch B " + i,
                    new Vector3(x + 0.62f, 0.034f, z - 0.18f), new Vector3(0.42f, 0.012f, 0.022f), asphaltDamage).transform.rotation =
                    Quaternion.Euler(0f, -24f, 0f);
            }
            CreateDecoration(PrimitiveType.Cylinder, "Storm drain recessed frame",
                new Vector3(5.35f, 0.028f, -2.75f), new Vector3(0.62f, 0.014f, 0.42f), drainMetal);
            for (int slot = 0; slot < 5; slot++)
                CreateDecoration(PrimitiveType.Cube, "Storm drain slot " + slot,
                    new Vector3(5.35f, 0.044f, -3.08f + slot * 0.16f), new Vector3(0.48f, 0.012f, 0.035f), asphaltDamage);

            // Thin rainwater patches catch the muted afternoon light beside the kerb.
            for (int i = 0; i < 3; i++)
            {
                float x = -5.6f + i * 5.0f;
                CreateDecoration(PrimitiveType.Cylinder, "Roadside rain puddle " + i,
                    new Vector3(x, 0.027f, i % 2 == 0 ? 3.05f : -3.02f),
                    new Vector3(0.72f, 0.008f, 0.30f), wetAsphalt);
            }

            // Roadside clutter gives the street a lived-in, abandoned feel.
            Material rust = Mat(new Color(0.30f, 0.19f, 0.13f));
            Material bin = Mat(new Color(0.19f, 0.25f, 0.22f));
            for (int i = 0; i < 5; i++)
            {
                float x = -8f + i * 4f;
                float z = i % 2 == 0 ? -7.2f : 7.2f;
                CreatePrimitive(PrimitiveType.Cube, "Roadside debris", new Vector3(x, 0.22f, z), new Vector3(0.8f, 0.35f, 0.55f), rust, worldRoot);
                if (i % 2 == 0)
                    CreatePrimitive(PrimitiveType.Cylinder, "Abandoned trash bin", new Vector3(x + 1.1f, 0.55f, z), new Vector3(0.42f, 0.55f, 0.42f), bin, worldRoot);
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
            player.GetComponent<Renderer>().enabled = false;
            importedPlayerModel = TryAttachCharacterAsset(player.transform, "LastDays/Characters/Survivor");
            if (!importedPlayerModel) BuildSurvivorVisual(player.transform);
            Player = player.AddComponent<PlayerController>();
            PlayerStats = player.AddComponent<SurvivalStats>();
        }

        private void EnsureRuntimeRoots()
        {
            if (worldActorsRoot == null)
            {
                worldActorsRoot = new GameObject("Riverton Actors").transform;
                if (worldRoot != null) worldActorsRoot.SetParent(worldRoot, true);
            }
            if (worldLootRoot == null)
            {
                worldLootRoot = new GameObject("Riverton Searchable Loot").transform;
                if (worldRoot != null) worldLootRoot.SetParent(worldRoot, true);
            }
        }

        private void ClearPersistentWorldState()
        {
            foreach (string key in persistentWorldKeys) PlayerPrefs.DeleteKey(key);
            persistentWorldKeys.Clear();
            for (int i = 0; i < 46; i++)
                PlayerPrefs.DeleteKey("LastDays.KilledZombie." + i);
            PlayerPrefs.Save();
        }

        private void RebuildRuntimeEntities()
        {
            WorldPickup.ClearNearby();
            SearchableContainer.ClearNearby();
            if (worldActorsRoot != null) Destroy(worldActorsRoot.gameObject);
            if (worldLootRoot != null) Destroy(worldLootRoot.gameObject);
            worldActorsRoot = null;
            worldLootRoot = null;
            EnsureRuntimeRoots();
            BuildZombies();
            BuildPickups();
            BuildSearchableContainers();
        }

        private void BuildZombies()
        {
            EnsureRuntimeRoots();

            // Keep each infected ID tied to a stable world position. Saves can
            // then restore the same defeated enemies after the app is restarted.
            Vector3[] spawnPositions =
            {
                new Vector3(-7f, 1f, -16f), new Vector3(7f, 1f, -14f),
                new Vector3(10f, 1f, 4f), new Vector3(-9f, 1f, 8f),
                new Vector3(-31f, 1f, -12f), new Vector3(31f, 1f, -13f),
                new Vector3(-32f, 1f, 26f), new Vector3(32f, 1f, 27f),
                new Vector3(9f, 1f, 36f), new Vector3(-10f, 1f, 36f),
                new Vector3(9f, 1f, -32f), new Vector3(-10f, 1f, -32f),
                new Vector3(-47f, 1f, 18f), new Vector3(47f, 1f, -28f)
            };
            for (int i = 0; i < spawnPositions.Length; i++)
                CreateInfected(spawnPositions[i], i);

            // Two infected have settled inside abandoned homes. Their positions
            // are kept clear of the main furniture and near walkable room space.
            CreateInfected(new Vector3(17.2f, 1f, -18.1f), 14);
            CreateInfected(new Vector3(-21f, 1f, 15.4f), 15);
            // Four stable spawns guard the pharmacy approach and side entrance.
            CreateInfected(new Vector3(-54f, 1f, 46f), 16);
            CreateInfected(new Vector3(-32f, 1f, 45f), 17);
            CreateInfected(new Vector3(-51f, 1f, 60f), 18);
            CreateInfected(new Vector3(-35f, 1f, 60f), 19);
            // The hospital red zone has five persistent infected patrol points.
            CreateInfected(new Vector3(-65f, 1f, -36f), 20);
            CreateInfected(new Vector3(-45f, 1f, -38f), 21);
            CreateInfected(new Vector3(-55f, 1f, -45f), 22);
            CreateInfected(new Vector3(-48f, 1f, -25f), 23);
            CreateInfected(new Vector3(-57f, 1f, -33f), 24);
            // Tunnel entrance guards and one infected deeper in the service passage.
            CreateInfected(new Vector3(-67f, 1f, -54f), 25);
            CreateInfected(new Vector3(-43f, 1f, -55f), 26);
            CreateInfected(new Vector3(-58f, 1f, -66f), 27);
            // Warehouse infected stay inside the open floor plan so direct sound pursuit is not blocked by exterior walls.
            CreateInfected(new Vector3(46f, 1f, -44.8f), 28);
            CreateInfected(new Vector3(52f, 1f, -44.8f), 29);
            CreateInfected(new Vector3(45f, 1f, -54.5f), 30);
            CreateInfected(new Vector3(52f, 1f, -54.5f), 31);
            CreateInfected(new Vector3(49f, 1f, -50.5f), 32);
            // Bus-station perimeter and parking-lot infected use stable save IDs.
            CreateInfected(new Vector3(41f, 1f, 58f), 33);
            CreateInfected(new Vector3(57f, 1f, 58f), 34);
            CreateInfected(new Vector3(41f, 1f, 73f), 35);
            CreateInfected(new Vector3(57f, 1f, 73f), 36);
            CreateInfected(new Vector3(49f, 1f, 78f), 37);
            // Keep relay station infected off the three searchable objective positions.
            CreateInfected(new Vector3(42f, 1f, -8f), 38);
            CreateInfected(new Vector3(56f, 1f, -8f), 39);
            CreateInfected(new Vector3(42f, 1f, -17f), 40);
            CreateInfected(new Vector3(56f, 1f, -17f), 41);
            CreateInfected(new Vector3(49f, 1f, -13f), 42);
            // Final checkpoint perimeter guards use persistent IDs 43–45.
            CreateInfected(new Vector3(-16f, 1f, 84f), 43);
            CreateInfected(new Vector3(16f, 1f, 87f), 44);
            CreateInfected(new Vector3(0f, 1f, 101f), 45);
        }

        private void CreateInfected(Vector3 position, int variant)
        {
            if (PlayerPrefs.GetInt("LastDays.KilledZombie." + variant, 0) != 0) return;
            GameObject zombie = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            zombie.transform.SetParent(worldActorsRoot, false);
            zombie.name = variant >= 43 ? "Northern checkpoint infected" : (variant >= 38 ? "Relay station infected" : (variant >= 33 ? "Bus station infected" : (variant >= 28 ? "Industrial infected" : (variant >= 25 ? "Tunnel infected" : (variant >= 20 ? "Hospital infected" : (variant >= 16 ? "Pharmacy infected" : (variant >= 14 ? "House infected" : "Infected")))))));
            zombie.transform.position = position;
            zombie.transform.localScale = new Vector3(0.92f, 1.02f, 0.92f);
            zombie.GetComponent<CapsuleCollider>().enabled = false;
            CharacterController cc = zombie.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.38f;
            cc.center = Vector3.zero;

            Color[] infectedTones = {
                new Color(0.28f, 0.36f, 0.25f),
                new Color(0.34f, 0.31f, 0.25f),
                new Color(0.22f, 0.30f, 0.29f),
                new Color(0.39f, 0.34f, 0.29f)
            };
            zombie.GetComponent<Renderer>().enabled = false;
            if (!TryAttachCharacterAsset(zombie.transform, "LastDays/Characters/Zombie"))
                BuildInfectedVisual(zombie.transform, infectedTones[variant % infectedTones.Length], variant);

            GameObject threatRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            threatRing.name = "Isometric Threat Ring";
            threatRing.transform.SetParent(zombie.transform, false);
            threatRing.transform.localPosition = new Vector3(0f, -0.88f, 0f);
            threatRing.transform.localScale = new Vector3(1.08f, 0.018f, 1.08f);
            Collider ringCollider = threatRing.GetComponent<Collider>();
            if (ringCollider != null) ringCollider.enabled = false;
            threatRing.GetComponent<Renderer>().sharedMaterial = Mat(new Color(0.48f, 0.12f, 0.09f));
            threatRing.GetComponent<Renderer>().enabled = false;
            ZombieAI infectedAI = zombie.AddComponent<ZombieAI>();
            infectedAI.SetSpawnId(variant);
        }

        // Optional imported models live in Assets/Resources/LastDays/Characters/.
        // Expected prefab names: Survivor.prefab and Zombie.prefab. The primitive
        // characters remain as a safe fallback until the user imports the packs.
        private bool TryAttachCharacterAsset(Transform root, string resourcePath)
        {
            GameObject prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null)
            {
                Debug.Log("[LastDays] Optional character asset not found: Resources/" + resourcePath);
                return false;
            }

            GameObject model = Instantiate(prefab, root);
            model.name = prefab.name + " (Imported Asset)";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            // The gameplay root owns movement and collision. Prevent imported
            // model colliders from fighting the root CharacterController.
            Collider[] colliders = model.GetComponentsInChildren<Collider>(true);
            foreach (Collider importedCollider in colliders)
                importedCollider.enabled = false;

            Debug.Log("[LastDays] Imported character asset loaded: " + resourcePath);
            return true;
        }

        private void BuildSurvivorVisual(Transform root)
        {
            Color[] jacketTones = {
                new Color(0.28f, 0.34f, 0.20f), new Color(0.15f, 0.25f, 0.34f),
                new Color(0.36f, 0.22f, 0.15f), new Color(0.35f, 0.37f, 0.35f)
            };
            Color[] pantsTones = {
                new Color(0.12f, 0.15f, 0.16f), new Color(0.43f, 0.36f, 0.25f),
                new Color(0.29f, 0.30f, 0.30f)
            };
            Color[] skinTones = {
                new Color(0.78f, 0.62f, 0.50f), new Color(0.56f, 0.43f, 0.34f),
                new Color(0.35f, 0.25f, 0.20f), new Color(0.48f, 0.43f, 0.32f)
            };
            Color[] hairTones = {
                new Color(0.10f, 0.08f, 0.07f), new Color(0.39f, 0.27f, 0.16f),
                new Color(0.49f, 0.22f, 0.10f), new Color(0.53f, 0.53f, 0.48f)
            };
            int jacketIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.JacketColor", 0), 0, jacketTones.Length - 1);
            int pantsIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.PantsColor", 0), 0, pantsTones.Length - 1);
            int skinIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.SkinTone", 1), 0, skinTones.Length - 1);
            int hairIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.HairColor", 1), 0, hairTones.Length - 1);
            int hairStyle = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.HairStyle", 0), 0, 2);

            Material jacket = Mat(jacketTones[jacketIndex]);
            Material pants = Mat(pantsTones[pantsIndex]);
            Material skin = Mat(skinTones[skinIndex]);
            Material hair = Mat(hairTones[hairIndex]);
            Material pack = Mat(new Color(0.20f, 0.19f, 0.15f));
            CreateCharacterPart(root, PrimitiveType.Capsule, "Survivor jacket", new Vector3(0f, 0.05f, 0f), new Vector3(0.78f, 0.92f, 0.42f), jacket);
            CreateCharacterPart(root, PrimitiveType.Sphere, "Survivor head", new Vector3(0f, 0.83f, 0.02f), new Vector3(0.38f, 0.42f, 0.36f), skin);
            CreateCharacterPart(root, PrimitiveType.Sphere, "Survivor hair", new Vector3(0f, 1.02f, 0.015f), new Vector3(0.39f, 0.16f, 0.37f), hair);
            if (hairStyle == 1)
            {
                CreateCharacterPart(root, PrimitiveType.Capsule, "Survivor long hair", new Vector3(0f, 0.82f, -0.16f), new Vector3(0.35f, 0.34f, 0.25f), hair);
            }
            else if (hairStyle == 2)
            {
                CreateCharacterPart(root, PrimitiveType.Cylinder, "Survivor cap", new Vector3(0f, 1.08f, 0.02f), new Vector3(0.42f, 0.075f, 0.39f), hair);
                CreateCharacterPart(root, PrimitiveType.Cube, "Survivor cap brim", new Vector3(0f, 1.035f, 0.20f), new Vector3(0.38f, 0.035f, 0.18f), hair);
            }
            CreateCharacterPart(root, PrimitiveType.Cube, "Survivor backpack", new Vector3(0f, 0.12f, -0.29f), new Vector3(0.48f, 0.62f, 0.22f), pack);

            // Readable clothing and face accents for the angled top-down camera.
            Material jacketTrim = Mat(new Color(0.43f, 0.44f, 0.34f));
            Material darkDetail = Mat(new Color(0.075f, 0.08f, 0.075f));
            Material eyeWhite = Mat(new Color(0.78f, 0.73f, 0.62f));
            CreateCharacterPart(root, PrimitiveType.Cube, "Survivor jacket centre seam",
                new Vector3(0f, 0.08f, 0.218f), new Vector3(0.035f, 0.62f, 0.035f), jacketTrim);
            CreateCharacterPart(root, PrimitiveType.Cube, "Survivor jacket chest pocket left",
                new Vector3(-0.22f, 0.02f, 0.22f), new Vector3(0.18f, 0.20f, 0.045f), pack);
            CreateCharacterPart(root, PrimitiveType.Cube, "Survivor jacket chest pocket right",
                new Vector3(0.22f, 0.02f, 0.22f), new Vector3(0.18f, 0.20f, 0.045f), pack);
            CreateCharacterPart(root, PrimitiveType.Cube, "Survivor utility belt",
                new Vector3(0f, -0.34f, 0.19f), new Vector3(0.55f, 0.075f, 0.045f), darkDetail);
            CreateCharacterPart(root, PrimitiveType.Cube, "Survivor backpack shoulder strap left",
                new Vector3(-0.25f, 0.23f, 0.19f), new Vector3(0.085f, 0.67f, 0.05f), jacketTrim);
            CreateCharacterPart(root, PrimitiveType.Cube, "Survivor backpack shoulder strap right",
                new Vector3(0.25f, 0.23f, 0.19f), new Vector3(0.085f, 0.67f, 0.05f), jacketTrim);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateCharacterPart(root, PrimitiveType.Sphere, "Survivor eye",
                    new Vector3(side * 0.09f, 0.86f, 0.195f), new Vector3(0.055f, 0.045f, 0.035f), eyeWhite);
                CreateCharacterPart(root, PrimitiveType.Sphere, "Survivor pupil",
                    new Vector3(side * 0.09f, 0.86f, 0.222f), new Vector3(0.022f, 0.03f, 0.018f), darkDetail);
            }
            CreateCharacterPart(root, PrimitiveType.Cube, "Survivor mouth",
                new Vector3(0f, 0.73f, 0.195f), new Vector3(0.09f, 0.025f, 0.025f), darkDetail);

            for (int side = -1; side <= 1; side += 2)
            {
                bool left = side < 0;
                GameObject armPivot = new GameObject(left ? "Animated Left Arm" : "Animated Right Arm");
                armPivot.transform.SetParent(root, false);
                armPivot.transform.localPosition = new Vector3(side * 0.43f, 0.34f, 0f);
                CreateCharacterPart(armPivot.transform, PrimitiveType.Capsule, "Survivor arm", new Vector3(0f, -0.29f, 0f), new Vector3(0.22f, 0.62f, 0.22f), jacket);

                GameObject legPivot = new GameObject(left ? "Animated Left Leg" : "Animated Right Leg");
                legPivot.transform.SetParent(root, false);
                legPivot.transform.localPosition = new Vector3(side * 0.19f, -0.25f, 0f);
                CreateCharacterPart(legPivot.transform, PrimitiveType.Capsule, "Survivor leg", new Vector3(0f, -0.31f, 0f), new Vector3(0.25f, 0.66f, 0.27f), pants);
                CreateCharacterPart(legPivot.transform, PrimitiveType.Cube, "Survivor boot", new Vector3(0f, -0.62f, 0.08f), new Vector3(0.29f, 0.16f, 0.42f), pack);
            }
        }

        public void ApplyCharacterAppearance()
        {
            if (Player == null || importedPlayerModel || appearanceRebuildPending) return;
            StartCoroutine(RebuildPlayerAppearance());
        }

        private System.Collections.IEnumerator RebuildPlayerAppearance()
        {
            appearanceRebuildPending = true;
            Transform root = Player.transform;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                Destroy(child.gameObject);
            }

            // Destroy is deferred until the end of the frame. Wait before adding
            // the new model so PlayerController caches only the replacement rig.
            yield return null;
            if (Player == null)
            {
                appearanceRebuildPending = false;
                yield break;
            }

            BuildSurvivorVisual(root);
            Player.name = PlayerPrefs.GetString("LastDays.CharacterName", "Алекс Морозов") + " • Выживший";
            Player.RefreshAnimationRig();
            appearanceRebuildPending = false;
        }

        public void StartNewGame(bool freeRoam)
        {
            // A second New Game must restore supplies and infected removed during the previous run.
            ClearPersistentWorldState();
            RebuildRuntimeEntities();
            IsGameOver = false;
            radioReached = false;
            schoolCampReached = false;
            campGatePartsFound = 0;
            sashaClueFound = false;
            campReturned = false;
            pharmacySupplyFound = false;
            lenaNoteFound = false;
            pharmacyReturned = false;
            redZoneToolsFound = 0;
            hospitalAccessCardFound = false;
            redZoneSecured = false;
            hospitalRecordsFound = false;
            lenaTraceFound = false;
            hospitalMissionReturned = false;
            undergroundMissionStarted = false;
            undergroundPowerRestored = false;
            undergroundAccessCardFound = false;
            undergroundLenaRecordingFound = false;
            undergroundMissionReturned = false;
            industrialMissionStarted = false;
            industrialAlarmDisabled = false;
            industrialFuelCanistersFound = 0;
            industrialDispatchNoteFound = false;
            industrialMissionCompleted = false;
            busMissionStarted = false;
            busBatteryFound = false;
            busEnginePartsFound = 0;
            busRouteMapFound = false;
            busMissionCompleted = false;
            relayMissionStarted = false;
            relayPowerRestored = false;
            relaySignalRecovered = false;
            relayCoordinatesFound = false;
            relayMissionCompleted = false;
            finalCheckpointReached = false;
            finalGeneratorRestored = false;
            finalSignalFired = false;
            finalGateOpened = false;
            campaignCompleted = false;
            recentNoisePosition = Vector3.zero;
            recentNoiseRadius = 0f;
            recentNoiseUntil = 0f;
            MobileHUD.SetSneak(false);
            hasFood = false;
            hasWater = false;
            supplies = 0;
            kills = 0;
            sessionStarted = true;
            CurrentObjective = "Найдите консервы и воду (0/2).";
            if (Player != null)
            {
                Player.transform.position = new Vector3(0f, 1f, -1.5f);
                Player.transform.rotation = Quaternion.identity;
            }
            PlayerStats?.ResetForNewGame();
            if (freeRoam) EnableFreeRoam();
            else
            {
                BeginStoryMode();
                StartCoroutine(PlayOpeningPrologue());
            }
            SaveGame();
        }

        private System.Collections.IEnumerator PlayOpeningPrologue()
        {
            CurrentObjective = "ПРОЛОГ • ПЕРВЫЙ СИГНАЛ";
            hud?.SetSubtitle("РИВЕРТОН. 06:42. Три дня назад город ещё жил обычной жизнью.", 4.5f);
            yield return new WaitForSeconds(4.5f);
            hud?.SetSubtitle("ЭКСТРЕННОЕ СООБЩЕНИЕ: Всем жителям оставаться в помещениях. Не приближайтесь к заражённым.", 5f);
            yield return new WaitForSeconds(5f);
            hud?.SetSubtitle("ЛЕНА: Алекс, если ты слышишь меня… не верь объявлению об эвакуации. Найди радиостанцию.", 6f);
            yield return new WaitForSeconds(6f);
            CurrentObjective = "Найдите консервы и воду (0/2).";
            hud?.SetMessage("ПРОЛОГ ЗАВЕРШЁН • Доберитесь до радиостанции.");
        }

        public void SaveGame()
        {
            if (!sessionStarted || Player == null || PlayerStats == null || PlayerStats.Health <= 0f) return;
            Vector3 p = Player.transform.position;
            float yaw = Player.transform.eulerAngles.y;
            // Never overwrite a previously valid checkpoint with transient NaN,
            // infinity, or out-of-world physics state after a device resume.
            if (!IsFiniteSaveValue(p.x) || Mathf.Abs(p.x) > 180f ||
                !IsFiniteSaveValue(p.y) || p.y < -2f || p.y > 20f ||
                !IsFiniteSaveValue(p.z) || Mathf.Abs(p.z) > 180f ||
                !IsFiniteSaveValue(yaw) ||
                !IsFiniteSaveValue(PlayerStats.Health) || PlayerStats.Health <= 0f || PlayerStats.Health > 100f ||
                !IsFiniteSaveValue(PlayerStats.Hunger) || PlayerStats.Hunger < 0f || PlayerStats.Hunger > 100f ||
                !IsFiniteSaveValue(PlayerStats.Thirst) || PlayerStats.Thirst < 0f || PlayerStats.Thirst > 100f ||
                !IsFiniteSaveValue(PlayerStats.Stamina) || PlayerStats.Stamina < 0f || PlayerStats.Stamina > 100f)
            {
                Debug.LogWarning("[LastDays] Skipped an invalid runtime save; the previous checkpoint was preserved.");
                return;
            }
            PlayerPrefs.SetFloat("LastDays.SaveX", p.x);
            PlayerPrefs.SetFloat("LastDays.SaveY", p.y);
            PlayerPrefs.SetFloat("LastDays.SaveZ", p.z);
            PlayerPrefs.SetFloat("LastDays.SaveYaw", yaw);
            PlayerPrefs.SetFloat("LastDays.SaveHealth", PlayerStats.Health);
            PlayerPrefs.SetFloat("LastDays.SaveHunger", PlayerStats.Hunger);
            PlayerPrefs.SetFloat("LastDays.SaveThirst", PlayerStats.Thirst);
            PlayerPrefs.SetFloat("LastDays.SaveStamina", PlayerStats.Stamina);
            PlayerPrefs.SetInt("LastDays.SaveFood", PlayerStats.FoodItems);
            PlayerPrefs.SetInt("LastDays.SaveWater", PlayerStats.WaterBottles);
            PlayerPrefs.SetInt("LastDays.SaveMedkits", PlayerStats.Medkits);
            PlayerPrefs.SetInt("LastDays.SaveAmmo", PlayerStats.AmmoBoxes);
            PlayerPrefs.SetInt("LastDays.SaveKills", kills);
            PlayerPrefs.SetInt("LastDays.SaveHasFood", hasFood ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveHasWater", hasWater ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveRadioReached", radioReached ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveSchoolCampReached", schoolCampReached ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveCampGateParts", campGatePartsFound);
            PlayerPrefs.SetInt("LastDays.SaveSashaClueFound", sashaClueFound ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveCampReturned", campReturned ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SavePharmacySupplyFound", pharmacySupplyFound ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveLenaNoteFound", lenaNoteFound ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SavePharmacyReturned", pharmacyReturned ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveRedZoneToolsFound", redZoneToolsFound);
            PlayerPrefs.SetInt("LastDays.SaveHospitalAccessCardFound", hospitalAccessCardFound ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveRedZoneSecured", redZoneSecured ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveHospitalRecordsFound", hospitalRecordsFound ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveLenaTraceFound", lenaTraceFound ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveHospitalMissionReturned", hospitalMissionReturned ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveUndergroundMissionStarted", undergroundMissionStarted ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveUndergroundPowerRestored", undergroundPowerRestored ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveUndergroundAccessCardFound", undergroundAccessCardFound ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveUndergroundLenaRecordingFound", undergroundLenaRecordingFound ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveUndergroundMissionReturned", undergroundMissionReturned ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveIndustrialMissionStarted", industrialMissionStarted ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveIndustrialAlarmDisabled", industrialAlarmDisabled ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveIndustrialFuelCanistersFound", industrialFuelCanistersFound);
            PlayerPrefs.SetInt("LastDays.SaveIndustrialDispatchNoteFound", industrialDispatchNoteFound ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveIndustrialMissionCompleted", industrialMissionCompleted ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveBusMissionStarted", busMissionStarted ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveBusBatteryFound", busBatteryFound ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveBusEnginePartsFound", busEnginePartsFound);
            PlayerPrefs.SetInt("LastDays.SaveBusRouteMapFound", busRouteMapFound ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveBusMissionCompleted", busMissionCompleted ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveRelayMissionStarted", relayMissionStarted ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveRelayPowerRestored", relayPowerRestored ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveRelaySignalRecovered", relaySignalRecovered ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveRelayCoordinatesFound", relayCoordinatesFound ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveRelayMissionCompleted", relayMissionCompleted ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveFinalCheckpointReached", finalCheckpointReached ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveFinalGeneratorRestored", finalGeneratorRestored ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveFinalSignalFired", finalSignalFired ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveFinalGateOpened", finalGateOpened ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveCampaignCompleted", campaignCompleted ? 1 : 0);
            PlayerPrefs.SetInt("LastDays.SaveFreeRoam", IsFreeRoam ? 1 : 0);
            PlayerPrefs.SetString("LastDays.SaveObjective", CurrentObjective ?? "");
            // Write the version marker last so an interrupted save is not mistaken for a complete one.
            PlayerPrefs.SetInt("LastDays.SaveVersion", 2);
            PlayerPrefs.Save();
        }

        private static bool IsFiniteSaveValue(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private bool HasValidSavedPlayerState()
        {
            float x = PlayerPrefs.GetFloat("LastDays.SaveX", float.NaN);
            float y = PlayerPrefs.GetFloat("LastDays.SaveY", float.NaN);
            float z = PlayerPrefs.GetFloat("LastDays.SaveZ", float.NaN);
            float yaw = PlayerPrefs.GetFloat("LastDays.SaveYaw", float.NaN);
            float health = PlayerPrefs.GetFloat("LastDays.SaveHealth", float.NaN);
            float hunger = PlayerPrefs.GetFloat("LastDays.SaveHunger", float.NaN);
            float thirst = PlayerPrefs.GetFloat("LastDays.SaveThirst", float.NaN);
            float stamina = PlayerPrefs.GetFloat("LastDays.SaveStamina", float.NaN);

            return PlayerPrefs.GetInt("LastDays.SaveVersion", 0) == 2 &&
                IsFiniteSaveValue(x) && Mathf.Abs(x) <= 180f &&
                IsFiniteSaveValue(y) && y >= -2f && y <= 20f &&
                IsFiniteSaveValue(z) && Mathf.Abs(z) <= 180f &&
                IsFiniteSaveValue(yaw) &&
                IsFiniteSaveValue(health) && health > 0f && health <= 100f &&
                IsFiniteSaveValue(hunger) && hunger >= 0f && hunger <= 100f &&
                IsFiniteSaveValue(thirst) && thirst >= 0f && thirst <= 100f &&
                IsFiniteSaveValue(stamina) && stamina >= 0f && stamina <= 100f;
        }

        private void DiscardInvalidSave()
        {
            PlayerPrefs.DeleteKey("LastDays.SaveVersion");
            PlayerPrefs.Save();
            Debug.LogWarning("[LastDays] Invalid or incomplete save data was discarded. A new game can be started safely.");
        }

        public bool LoadSavedGame()
        {
            if (!HasSavedGame || Player == null || PlayerStats == null) return false;
            if (!HasValidSavedPlayerState())
            {
                DiscardInvalidSave();
                return false;
            }

            Player.transform.position = new Vector3(
                PlayerPrefs.GetFloat("LastDays.SaveX"),
                PlayerPrefs.GetFloat("LastDays.SaveY"),
                PlayerPrefs.GetFloat("LastDays.SaveZ"));
            Player.transform.rotation = Quaternion.Euler(0f, PlayerPrefs.GetFloat("LastDays.SaveYaw"), 0f);
            PlayerStats.Restore(
                PlayerPrefs.GetFloat("LastDays.SaveHealth"),
                PlayerPrefs.GetFloat("LastDays.SaveHunger"),
                PlayerPrefs.GetFloat("LastDays.SaveThirst"),
                PlayerPrefs.GetFloat("LastDays.SaveStamina"),
                PlayerPrefs.GetInt("LastDays.SaveFood", 0),
                PlayerPrefs.GetInt("LastDays.SaveWater", 0),
                PlayerPrefs.GetInt("LastDays.SaveMedkits", 0),
                PlayerPrefs.GetInt("LastDays.SaveAmmo", 0));
            kills = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.SaveKills", 0), 0, 999999);
            hasFood = PlayerPrefs.GetInt("LastDays.SaveHasFood", 0) != 0;
            hasWater = PlayerPrefs.GetInt("LastDays.SaveHasWater", 0) != 0;
            radioReached = PlayerPrefs.GetInt("LastDays.SaveRadioReached", 0) != 0;
            schoolCampReached = PlayerPrefs.GetInt("LastDays.SaveSchoolCampReached", 0) != 0;
            campGatePartsFound = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.SaveCampGateParts", 0), 0, 2);
            sashaClueFound = PlayerPrefs.GetInt("LastDays.SaveSashaClueFound", 0) != 0;
            campReturned = PlayerPrefs.GetInt("LastDays.SaveCampReturned", 0) != 0;
            pharmacySupplyFound = PlayerPrefs.GetInt("LastDays.SavePharmacySupplyFound", 0) != 0;
            lenaNoteFound = PlayerPrefs.GetInt("LastDays.SaveLenaNoteFound", 0) != 0;
            pharmacyReturned = PlayerPrefs.GetInt("LastDays.SavePharmacyReturned", 0) != 0;
            redZoneToolsFound = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.SaveRedZoneToolsFound", 0), 0, 2);
            hospitalAccessCardFound = PlayerPrefs.GetInt("LastDays.SaveHospitalAccessCardFound", 0) != 0;
            redZoneSecured = PlayerPrefs.GetInt("LastDays.SaveRedZoneSecured", 0) != 0;
            hospitalRecordsFound = PlayerPrefs.GetInt("LastDays.SaveHospitalRecordsFound", 0) != 0;
            lenaTraceFound = PlayerPrefs.GetInt("LastDays.SaveLenaTraceFound", 0) != 0;
            hospitalMissionReturned = PlayerPrefs.GetInt("LastDays.SaveHospitalMissionReturned", 0) != 0;
            undergroundMissionStarted = PlayerPrefs.GetInt("LastDays.SaveUndergroundMissionStarted", 0) != 0;
            undergroundPowerRestored = PlayerPrefs.GetInt("LastDays.SaveUndergroundPowerRestored", 0) != 0;
            undergroundAccessCardFound = PlayerPrefs.GetInt("LastDays.SaveUndergroundAccessCardFound", 0) != 0;
            undergroundLenaRecordingFound = PlayerPrefs.GetInt("LastDays.SaveUndergroundLenaRecordingFound", 0) != 0;
            undergroundMissionReturned = PlayerPrefs.GetInt("LastDays.SaveUndergroundMissionReturned", 0) != 0;
            industrialMissionStarted = PlayerPrefs.GetInt("LastDays.SaveIndustrialMissionStarted", 0) != 0;
            industrialAlarmDisabled = PlayerPrefs.GetInt("LastDays.SaveIndustrialAlarmDisabled", 0) != 0;
            industrialFuelCanistersFound = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.SaveIndustrialFuelCanistersFound", 0), 0, 3);
            industrialDispatchNoteFound = PlayerPrefs.GetInt("LastDays.SaveIndustrialDispatchNoteFound", 0) != 0;
            industrialMissionCompleted = PlayerPrefs.GetInt("LastDays.SaveIndustrialMissionCompleted", 0) != 0;
            busMissionStarted = PlayerPrefs.GetInt("LastDays.SaveBusMissionStarted", 0) != 0;
            busBatteryFound = PlayerPrefs.GetInt("LastDays.SaveBusBatteryFound", 0) != 0;
            busEnginePartsFound = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.SaveBusEnginePartsFound", 0), 0, 2);
            busRouteMapFound = PlayerPrefs.GetInt("LastDays.SaveBusRouteMapFound", 0) != 0;
            busMissionCompleted = PlayerPrefs.GetInt("LastDays.SaveBusMissionCompleted", 0) != 0;
            relayMissionStarted = PlayerPrefs.GetInt("LastDays.SaveRelayMissionStarted", 0) != 0;
            relayPowerRestored = PlayerPrefs.GetInt("LastDays.SaveRelayPowerRestored", 0) != 0;
            relaySignalRecovered = PlayerPrefs.GetInt("LastDays.SaveRelaySignalRecovered", 0) != 0;
            relayCoordinatesFound = PlayerPrefs.GetInt("LastDays.SaveRelayCoordinatesFound", 0) != 0;
            relayMissionCompleted = PlayerPrefs.GetInt("LastDays.SaveRelayMissionCompleted", 0) != 0;
            finalCheckpointReached = PlayerPrefs.GetInt("LastDays.SaveFinalCheckpointReached", 0) != 0;
            finalGeneratorRestored = PlayerPrefs.GetInt("LastDays.SaveFinalGeneratorRestored", 0) != 0;
            finalSignalFired = PlayerPrefs.GetInt("LastDays.SaveFinalSignalFired", 0) != 0;
            finalGateOpened = PlayerPrefs.GetInt("LastDays.SaveFinalGateOpened", 0) != 0;
            campaignCompleted = PlayerPrefs.GetInt("LastDays.SaveCampaignCompleted", 0) != 0;
            IsFreeRoam = PlayerPrefs.GetInt("LastDays.SaveFreeRoam", 0) != 0;
            IsGameOver = false;
            sessionStarted = true;
            CurrentObjective = PlayerPrefs.GetString("LastDays.SaveObjective", IsFreeRoam
                ? "СВОБОДНЫЙ РЕЖИМ • Исследуй Ривертон, собирай припасы и выживай."
                : "Найдите консервы и воду (0/2).");
            if (worldRoot != null) worldRoot.gameObject.SetActive(true);
            Player.gameObject.SetActive(true);
            Player.ActivateGameplay();
            Camera activeCamera = Camera.main;
            if (activeCamera == null) activeCamera = FindObjectOfType<Camera>();
            if (activeCamera != null) activeCamera.enabled = true;
            saveTimer = 0f;
            return true;
        }

        private void BuildInfectedVisual(Transform root, Color tone, int variation)
        {
            Material skin = Mat(tone);
            Material tornClothes = Mat(variation % 2 == 0 ? new Color(0.19f, 0.20f, 0.17f) : new Color(0.25f, 0.17f, 0.15f));
            Material dark = Mat(new Color(0.08f, 0.09f, 0.08f));
            CreateCharacterPart(root, PrimitiveType.Capsule, "Infected torso", new Vector3(0f, 0.02f, 0f), new Vector3(0.76f, 0.88f, 0.40f), tornClothes);
            CreateCharacterPart(root, PrimitiveType.Sphere, "Infected head", new Vector3(0f, 0.83f, 0.02f), new Vector3(0.43f, 0.45f, 0.40f), skin);
            Material infectedEye = Mat(new Color(0.36f, 0.055f, 0.045f));
            Material wound = Mat(new Color(0.28f, 0.075f, 0.06f));
            for (int side = -1; side <= 1; side += 2)
            {
                CreateCharacterPart(root, PrimitiveType.Sphere, "Infected dark eye",
                    new Vector3(side * 0.105f, 0.86f, 0.205f), new Vector3(0.065f, 0.05f, 0.035f), infectedEye);
            }
            CreateCharacterPart(root, PrimitiveType.Cube, "Infected facial wound",
                new Vector3(0.13f, 0.70f, 0.205f), new Vector3(0.12f, 0.07f, 0.03f), wound);
            CreateCharacterPart(root, PrimitiveType.Cube, "Infected torn shirt patch",
                new Vector3(-0.22f, 0.18f, 0.205f), new Vector3(0.17f, 0.24f, 0.035f), dark);
            for (int side = -1; side <= 1; side += 2)
            {
                bool left = side < 0;
                GameObject armPivot = new GameObject("Animated Infected Arm");
                armPivot.transform.SetParent(root, false);
                armPivot.transform.localPosition = new Vector3(side * 0.46f, 0.38f, 0.04f);
                CreateCharacterPart(armPivot.transform, PrimitiveType.Capsule, "Infected arm", new Vector3(0f, -0.28f, 0f), new Vector3(0.23f, 0.66f, 0.23f), skin);

                GameObject legPivot = new GameObject("Animated Infected Leg");
                legPivot.transform.SetParent(root, false);
                legPivot.transform.localPosition = new Vector3(side * 0.18f, -0.24f, 0f);
                CreateCharacterPart(legPivot.transform, PrimitiveType.Capsule, "Infected leg", new Vector3(0f, -0.31f, 0f), new Vector3(0.24f, 0.66f, 0.25f), dark);
            }
        }

        private GameObject CreateCharacterPart(Transform parent, PrimitiveType type, string partName, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            Collider partCollider = part.GetComponent<Collider>();
            if (partCollider != null) partCollider.enabled = false;
            Renderer partRenderer = part.GetComponent<Renderer>();
            if (partRenderer != null) partRenderer.sharedMaterial = material;
            return part;
        }

        private void BuildPickups()
        {
            EnsureRuntimeRoots();
            CreatePickup(PickupType.Food, new Vector3(-10, 0.65f, 1), new Color(0.78f, 0.52f, 0.12f), "Canned food");
            CreatePickup(PickupType.Water, new Vector3(11, 0.65f, -2), new Color(0.12f, 0.55f, 0.85f), "Water bottle");
            CreatePickup(PickupType.Medkit, new Vector3(-26, 0.65f, 16), new Color(0.82f, 0.82f, 0.78f), "First aid kit");
            CreatePickup(PickupType.Ammo, new Vector3(26, 0.65f, -18), new Color(0.68f, 0.58f, 0.18f), "Ammo");
            CreatePickup(PickupType.Food, new Vector3(33, 0.65f, 22), new Color(0.78f, 0.52f, 0.12f), "Canned food");
        }

        private void CreatePickup(PickupType type, Vector3 position, Color color, string label)
        {
            string persistenceKey = "LastDays.WorldPickup." + type + "." +
                Mathf.RoundToInt(position.x) + "." + Mathf.RoundToInt(position.z);
            persistentWorldKeys.Add(persistenceKey);
            if (PlayerPrefs.GetInt(persistenceKey, 0) != 0) return;
            GameObject item = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            item.name = label;
            item.transform.SetParent(worldActorsRoot, false);
            item.transform.position = position;
            item.transform.localScale = Vector3.one * 0.55f;
            SphereCollider pickupTrigger = item.GetComponent<SphereCollider>();
            pickupTrigger.isTrigger = true;
            pickupTrigger.radius = 5.5f; // About 3 m in world space after the pickup's 0.55 scale.
            Rigidbody pickupBody = item.AddComponent<Rigidbody>();
            pickupBody.isKinematic = true;
            pickupBody.useGravity = false;
            item.GetComponent<Renderer>().sharedMaterial = Mat(color);
            WorldPickup pickup = item.AddComponent<WorldPickup>();
            pickup.Type = type;
            pickup.Initialize(persistenceKey);
        }


        private void BuildPharmacy()
        {
            Vector3 p = new Vector3(-43f, 0f, 49f);
            PharmacyPosition = p + new Vector3(0f, 1.2f, 0f);

            Material wall = Mat(new Color(0.43f, 0.45f, 0.40f));
            Material floor = Mat(new Color(0.25f, 0.27f, 0.24f));
            Material roof = Mat(new Color(0.15f, 0.17f, 0.17f));
            Material shelf = Mat(new Color(0.22f, 0.25f, 0.23f));
            Material medicine = Mat(new Color(0.64f, 0.69f, 0.58f));
            Material sign = Mat(new Color(0.84f, 0.86f, 0.78f));
            Material cross = Mat(new Color(0.62f, 0.16f, 0.13f));

            CreatePrimitive(PrimitiveType.Cube, "Pharmacy floor", p + new Vector3(0f, 0.02f, 0f),
                new Vector3(13.8f, 0.16f, 11.8f), floor, worldRoot);
            CreateIsometricOccluder(PrimitiveType.Cube, "Pharmacy rear wall", p + new Vector3(0f, 2.1f, -5.9f),
                new Vector3(14f, 4.2f, 0.18f), wall, worldRoot, 10f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Pharmacy west wall", p + new Vector3(-6.9f, 2.1f, 0f),
                new Vector3(0.18f, 4.2f, 12f), wall, worldRoot, 10f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Pharmacy east wall", p + new Vector3(6.9f, 2.1f, 0f),
                new Vector3(0.18f, 4.2f, 12f), wall, worldRoot, 10f);

            // The front entrance is deliberately open so touch-controlled movement cannot get stuck on a door.
            CreateIsometricOccluder(PrimitiveType.Cube, "Pharmacy front west wall", p + new Vector3(-4.2f, 2.1f, 5.9f),
                new Vector3(5.6f, 4.2f, 0.18f), wall, worldRoot, 10f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Pharmacy front east wall", p + new Vector3(4.2f, 2.1f, 5.9f),
                new Vector3(5.6f, 4.2f, 0.18f), wall, worldRoot, 10f);
            CreatePrimitive(PrimitiveType.Cube, "Pharmacy entrance lintel", p + new Vector3(0f, 3.9f, 5.9f),
                new Vector3(2.8f, 0.6f, 0.18f), wall, worldRoot);

            GameObject roofObject = CreatePrimitive(PrimitiveType.Cube, "Pharmacy roof", p + new Vector3(0f, 4.35f, 0f),
                new Vector3(14.8f, 0.45f, 12.8f), roof, worldRoot);
            IsometricRoofVisibility roofVisibility = roofObject.AddComponent<IsometricRoofVisibility>();
            roofVisibility.Initialize(10f);

            // A visible medical cross marks the building from the street.
            CreatePrimitive(PrimitiveType.Cube, "Pharmacy sign board", p + new Vector3(0f, 3.15f, 6.08f),
                new Vector3(3.2f, 1.45f, 0.12f), sign, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Pharmacy sign cross vertical", p + new Vector3(0f, 3.15f, 6.17f),
                new Vector3(0.34f, 1.02f, 0.06f), cross, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Pharmacy sign cross horizontal", p + new Vector3(0f, 3.15f, 6.18f),
                new Vector3(1.02f, 0.34f, 0.06f), cross, worldRoot);
            AddWorldLabel("Pharmacy sign lettering", "АПТЕКА", p + new Vector3(0f, 3.98f, 6.18f),
                0.085f, new Color(0.38f, 0.09f, 0.08f), Vector3.zero);

            // Shelves leave a clear central aisle from the doorway to the back room.
            CreatePrimitive(PrimitiveType.Cube, "Pharmacy west medicine shelf", p + new Vector3(-4.9f, 1.05f, -1.6f),
                new Vector3(0.7f, 2.1f, 3.7f), shelf, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Pharmacy rear medicine shelf", p + new Vector3(-1.7f, 1.05f, -4.35f),
                new Vector3(3.2f, 2.1f, 0.7f), shelf, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Pharmacy east medicine shelf", p + new Vector3(4.9f, 1.05f, -1.6f),
                new Vector3(0.7f, 2.1f, 3.7f), shelf, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Pharmacy checkout counter", p + new Vector3(2.8f, 0.62f, 3.6f),
                new Vector3(3.3f, 1.15f, 0.9f), shelf, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Medicine boxes west shelf", p + new Vector3(-4.4f, 2.2f, -1.8f),
                new Vector3(0.35f, 0.28f, 2.4f), medicine, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Medicine bottles rear shelf", p + new Vector3(-1.7f, 2.2f, -4.25f),
                new Vector3(2.4f, 0.28f, 0.35f), medicine, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Medicine boxes east shelf", p + new Vector3(4.4f, 2.2f, -1.8f),
                new Vector3(0.35f, 0.28f, 2.4f), medicine, worldRoot);

            // Individual medicine cartons and bottles add readable detail without narrowing the aisle.
            Material cartonGreen = Mat(new Color(0.43f, 0.52f, 0.39f));
            Material cartonCream = Mat(new Color(0.72f, 0.68f, 0.52f));
            Material cartonRed = Mat(new Color(0.48f, 0.22f, 0.18f));
            for (int i = 0; i < 4; i++)
            {
                float z = -2.95f + i * 0.82f;
                CreateDecoration(PrimitiveType.Cube, "Pharmacy west shelf carton " + i,
                    p + new Vector3(-4.35f, 2.42f, z), new Vector3(0.42f, 0.38f, 0.48f),
                    i % 2 == 0 ? cartonGreen : cartonCream);
                CreateDecoration(PrimitiveType.Cube, "Pharmacy east shelf carton " + i,
                    p + new Vector3(4.35f, 2.42f, z), new Vector3(0.42f, 0.38f, 0.48f),
                    i % 2 == 0 ? cartonRed : cartonCream);
            }
            for (int i = 0; i < 3; i++)
            {
                CreateDecoration(PrimitiveType.Cylinder, "Pharmacy rear medicine bottle " + i,
                    p + new Vector3(-2.45f + i * 0.78f, 2.48f, -4.25f),
                    new Vector3(0.22f, 0.28f, 0.22f), cartonGreen);
                CreateDecoration(PrimitiveType.Cube, "Pharmacy checkout supply box " + i,
                    p + new Vector3(1.85f + i * 0.62f, 1.32f, 3.35f),
                    new Vector3(0.42f, 0.26f, 0.34f), i % 2 == 0 ? cartonCream : cartonRed);
            }

            // A toppled generator and fuel can tell the story of the noise that drew the infected here.
            Material generatorBody = Mat(new Color(0.19f, 0.21f, 0.20f));
            Material fuelCan = Mat(new Color(0.48f, 0.28f, 0.12f));
            CreatePrimitive(PrimitiveType.Cube, "Silent pharmacy generator", p + new Vector3(8.5f, 0.7f, -2.2f),
                new Vector3(1.6f, 1.3f, 1.1f), generatorBody, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Pharmacy fuel can", p + new Vector3(9.2f, 0.42f, -0.8f),
                new Vector3(0.45f, 0.75f, 0.32f), fuelCan, worldRoot);
        }

        private void BuildHospital()
        {
            Vector3 p = new Vector3(-55f, 0f, -35f);
            HospitalPosition = p + Vector3.up * 1.2f;

            Material concrete = Mat(new Color(0.39f, 0.41f, 0.39f));
            Material floor = Mat(new Color(0.25f, 0.27f, 0.26f));
            Material roof = Mat(new Color(0.15f, 0.17f, 0.18f));
            Material medical = Mat(new Color(0.70f, 0.72f, 0.66f));
            Material metal = Mat(new Color(0.28f, 0.31f, 0.31f));
            Material red = Mat(new Color(0.58f, 0.12f, 0.10f));
            Material glass = Mat(new Color(0.12f, 0.23f, 0.26f));

            CreatePrimitive(PrimitiveType.Cube, "Hospital floor", p + new Vector3(0f, 0.03f, 0f),
                new Vector3(15.8f, 0.18f, 13.8f), floor, worldRoot);
            CreateIsometricOccluder(PrimitiveType.Cube, "Hospital rear wall", p + new Vector3(0f, 2.45f, -6.9f),
                new Vector3(16f, 4.9f, 0.2f), concrete, worldRoot, 11f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Hospital west wall", p + new Vector3(-7.9f, 2.45f, 0f),
                new Vector3(0.2f, 4.9f, 14f), concrete, worldRoot, 11f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Hospital east wall", p + new Vector3(7.9f, 2.45f, 0f),
                new Vector3(0.2f, 4.9f, 14f), concrete, worldRoot, 11f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Hospital front west wall", p + new Vector3(-5.1f, 2.45f, 6.9f),
                new Vector3(5.8f, 4.9f, 0.2f), concrete, worldRoot, 11f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Hospital front east wall", p + new Vector3(5.1f, 2.45f, 6.9f),
                new Vector3(5.8f, 4.9f, 0.2f), concrete, worldRoot, 11f);
            CreatePrimitive(PrimitiveType.Cube, "Hospital entrance lintel", p + new Vector3(0f, 4.45f, 6.9f),
                new Vector3(4.4f, 0.9f, 0.2f), concrete, worldRoot);

            GameObject roofObject = CreatePrimitive(PrimitiveType.Cube, "Hospital roof", p + new Vector3(0f, 5f, 0f),
                new Vector3(16.8f, 0.5f, 14.8f), roof, worldRoot);
            IsometricRoofVisibility roofVisibility = roofObject.AddComponent<IsometricRoofVisibility>();
            roofVisibility.Initialize(11f);

            // The access door swings clear once the player finds the staff card.
            GameObject hinge = new GameObject("Hospital staff entrance hinge");
            hinge.transform.SetParent(worldRoot, true);
            hinge.transform.position = p + new Vector3(-2.1f, 0f, 7.02f);
            GameObject door = CreatePrimitive(PrimitiveType.Cube, "Locked hospital staff door", Vector3.zero,
                new Vector3(4.2f, 2.45f, 0.16f), metal, hinge.transform);
            door.transform.localPosition = new Vector3(2.1f, 1.225f, 0.05f);
            HospitalAccessDoor accessDoor = hinge.AddComponent<HospitalAccessDoor>();
            accessDoor.Initialize(door.transform);

            // Visible emergency cross and glass panels help players identify the hospital.
            CreatePrimitive(PrimitiveType.Cube, "Hospital sign board", p + new Vector3(0f, 3.75f, 7.04f),
                new Vector3(3.2f, 1.5f, 0.12f), medical, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Hospital sign cross vertical", p + new Vector3(0f, 3.75f, 7.13f),
                new Vector3(0.38f, 1.05f, 0.06f), red, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Hospital sign cross horizontal", p + new Vector3(0f, 3.75f, 7.14f),
                new Vector3(1.05f, 0.38f, 0.06f), red, worldRoot);
            AddWorldLabel("Hospital sign lettering", "БОЛЬНИЦА", p + new Vector3(0f, 4.45f, 7.15f),
                0.065f, new Color(0.15f, 0.18f, 0.18f), Vector3.zero);

            // Interior partitions create a corridor and two damaged treatment rooms.
            CreateIsometricOccluder(PrimitiveType.Cube, "Hospital corridor west divider", p + new Vector3(-3.3f, 1.65f, -1.2f),
                new Vector3(0.16f, 3.3f, 8.6f), concrete, worldRoot, 11f);
            CreateIsometricOccluder(PrimitiveType.Cube, "Hospital corridor east divider", p + new Vector3(3.3f, 1.65f, -1.2f),
                new Vector3(0.16f, 3.3f, 8.6f), concrete, worldRoot, 11f);
            CreatePrimitive(PrimitiveType.Cube, "Hospital reception counter", p + new Vector3(2.1f, 0.7f, 4.1f),
                new Vector3(2.8f, 1.3f, 0.85f), metal, worldRoot);

            for (int i = 0; i < 3; i++)
            {
                float z = 1.7f - i * 3.1f;
                CreatePrimitive(PrimitiveType.Cube, "Hospital patient bed " + i, p + new Vector3(-5.6f, 0.42f, z),
                    new Vector3(2.7f, 0.38f, 1.25f), medical, worldRoot);
                CreatePrimitive(PrimitiveType.Cube, "Hospital bed pillow " + i, p + new Vector3(-6.3f, 0.72f, z),
                    new Vector3(0.58f, 0.18f, 0.86f), glass, worldRoot);
                CreatePrimitive(PrimitiveType.Cube, "Hospital bedside cabinet " + i, p + new Vector3(-4.2f, 0.62f, z),
                    new Vector3(0.7f, 1.1f, 0.7f), metal, worldRoot);

                // Privacy curtains frame each treatment bay like a real emergency ward.
                Material curtainFabric = Mat(new Color(0.48f, 0.30f, 0.31f));
                Material curtainShade = Mat(new Color(0.58f, 0.39f, 0.39f));
                CreatePrivacyCurtain("Hospital bed bay " + i + " north curtain",
                    p + new Vector3(-5.6f, 1.42f, z + 0.93f), 2.55f, 2.05f,
                    curtainFabric, curtainShade, metal);
                CreatePrivacyCurtain("Hospital bed bay " + i + " south curtain",
                    p + new Vector3(-5.6f, 1.42f, z - 0.93f), 2.55f, 2.05f,
                    curtainShade, curtainFabric, metal);

                CreateDecoration(PrimitiveType.Cylinder, "Hospital IV stand pole " + i,
                    p + new Vector3(-7.15f, 1.05f, z + 0.52f),
                    new Vector3(0.045f, 0.95f, 0.045f), metal);
                CreateDecoration(PrimitiveType.Cube, "Hospital IV fluid bag " + i,
                    p + new Vector3(-7.15f, 1.9f, z + 0.52f),
                    new Vector3(0.28f, 0.42f, 0.12f), glass);
            }

            CreatePrimitive(PrimitiveType.Cube, "Hospital records desk", p + new Vector3(5.6f, 0.62f, -4.7f),
                new Vector3(2.8f, 1.1f, 1.1f), metal, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Hospital filing cabinets", p + new Vector3(5.7f, 1.2f, -6.1f),
                new Vector3(2.6f, 2.2f, 0.75f), medical, worldRoot);

            // An ambulance and concrete barriers frame the red-zone approach.
            Material ambulanceWhite = Mat(new Color(0.65f, 0.66f, 0.61f));
            Material ambulanceRed = Mat(new Color(0.54f, 0.12f, 0.10f));
            Vector3 ambulance = p + new Vector3(10.5f, 0.75f, 5.2f);
            CreatePrimitive(PrimitiveType.Cube, "Abandoned ambulance body", ambulance,
                new Vector3(4.8f, 1.35f, 2.2f), ambulanceWhite, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Abandoned ambulance cabin", ambulance + new Vector3(1.25f, 0.88f, 0f),
                new Vector3(2.0f, 0.75f, 2.05f), glass, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Ambulance red stripe", ambulance + new Vector3(-0.15f, 0.1f, 1.12f),
                new Vector3(3.1f, 0.22f, 0.08f), ambulanceRed, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Red zone concrete barrier west", p + new Vector3(-10f, 0.62f, 10f),
                new Vector3(5.5f, 1.24f, 0.6f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Red zone concrete barrier east", p + new Vector3(10f, 0.62f, -12.5f),
                new Vector3(5.5f, 1.24f, 0.6f), concrete, worldRoot);
        }

        private void CreatePrivacyCurtain(string label, Vector3 center, float width, float height,
            Material fabric, Material alternateFabric, Material railMaterial)
        {
            // Decorative pieces deliberately have no colliders so curtains never obstruct mobile navigation.
            float top = center.y + height * 0.5f;
            float bottom = center.y - height * 0.5f;
            CreateDecoration(PrimitiveType.Cube, label + " ceiling rail",
                new Vector3(center.x, top + 0.12f, center.z),
                new Vector3(width + 0.22f, 0.08f, 0.08f), railMaterial);
            CreateDecoration(PrimitiveType.Cube, label + " top valance",
                new Vector3(center.x, top - 0.08f, center.z),
                new Vector3(width + 0.12f, 0.22f, 0.12f), alternateFabric);

            const int folds = 7;
            float foldWidth = width / folds;
            for (int i = 0; i < folds; i++)
            {
                float x = center.x - width * 0.5f + foldWidth * (i + 0.5f);
                float depth = (i % 2 == 0) ? -0.035f : 0.035f;
                CreateDecoration(PrimitiveType.Cube, label + " fabric fold " + i,
                    new Vector3(x, center.y - 0.03f, center.z + depth),
                    new Vector3(foldWidth * 0.96f, height - 0.28f, 0.055f),
                    i % 2 == 0 ? fabric : alternateFabric);
            }

            CreateDecoration(PrimitiveType.Cube, label + " lower hem",
                new Vector3(center.x, bottom + 0.08f, center.z),
                new Vector3(width, 0.12f, 0.07f), fabric);
        }

        private void BuildUndergroundTunnel()
        {
            Vector3 p = new Vector3(-55f, 0f, -60f);
            UndergroundEntrancePosition = new Vector3(-55f, 1.2f, -50.2f);

            Material concrete = Mat(new Color(0.32f, 0.34f, 0.33f));
            Material floor = Mat(new Color(0.19f, 0.21f, 0.21f));
            Material ceiling = Mat(new Color(0.13f, 0.15f, 0.16f));
            Material pipe = Mat(new Color(0.28f, 0.32f, 0.33f));
            Material warning = Mat(new Color(0.62f, 0.34f, 0.08f));
            Material lamp = Mat(new Color(0.74f, 0.66f, 0.42f));
            Material gateMetal = Mat(new Color(0.18f, 0.21f, 0.22f));

            for (int i = 0; i < 3; i++)
            {
                CreatePrimitive(PrimitiveType.Cube, "Tunnel entrance step " + i,
                    new Vector3(-55f, 0.12f - i * 0.12f, -49.8f - i * 0.85f),
                    new Vector3(7.5f, 0.24f, 0.9f), concrete, worldRoot);
            }

            CreatePrimitive(PrimitiveType.Cube, "Underground tunnel floor", p + new Vector3(0f, 0.02f, 0f),
                new Vector3(16f, 0.18f, 19f), floor, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Underground tunnel west wall", p + new Vector3(-8f, 2.1f, 0f),
                new Vector3(0.25f, 4.2f, 19f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Underground tunnel east wall", p + new Vector3(8f, 2.1f, 0f),
                new Vector3(0.25f, 4.2f, 19f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Underground tunnel back wall", p + new Vector3(0f, 2.1f, -9.5f),
                new Vector3(16f, 4.2f, 0.25f), concrete, worldRoot);
            GameObject tunnelRoof = CreatePrimitive(PrimitiveType.Cube, "Underground tunnel ceiling", p + new Vector3(0f, 4.25f, 0f),
                new Vector3(16.2f, 0.35f, 19.2f), ceiling, worldRoot);
            IsometricRoofVisibility tunnelRoofVisibility = tunnelRoof.AddComponent<IsometricRoofVisibility>();
            tunnelRoofVisibility.Initialize(13f);

            CreatePrimitive(PrimitiveType.Cylinder, "Tunnel west utility pipe", p + new Vector3(-7.3f, 3.25f, 0f),
                new Vector3(0.16f, 9.2f, 0.16f), pipe, worldRoot);
            CreatePrimitive(PrimitiveType.Cylinder, "Tunnel east utility pipe", p + new Vector3(7.3f, 3.25f, 0f),
                new Vector3(0.16f, 9.2f, 0.16f), pipe, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Tunnel warning stripe west", p + new Vector3(-7.82f, 0.24f, 2.5f),
                new Vector3(0.08f, 0.12f, 4.5f), warning, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Tunnel warning stripe east", p + new Vector3(7.82f, 0.24f, 2.5f),
                new Vector3(0.08f, 0.12f, 4.5f), warning, worldRoot);

            for (int i = 0; i < 4; i++)
            {
                float z = -52.5f - i * 4.2f;
                CreatePrimitive(PrimitiveType.Cube, "Tunnel ceiling lamp " + i,
                    new Vector3(-55f, 4.02f, z), new Vector3(1.7f, 0.12f, 0.42f), lamp, worldRoot);
            }

            // One short-range point light keeps the tunnel readable on mobile and activates after power is restored.
            GameObject powerLightObject = new GameObject("Underground emergency power light");
            powerLightObject.transform.SetParent(worldRoot, true);
            powerLightObject.transform.position = new Vector3(-55f, 3.35f, -58.7f);
            Light emergencyLight = powerLightObject.AddComponent<Light>();
            emergencyLight.type = LightType.Point;
            emergencyLight.range = 15f;
            emergencyLight.intensity = 1.15f;
            emergencyLight.color = new Color(1f, 0.78f, 0.48f);
            emergencyLight.shadows = LightShadows.None;
            emergencyLight.enabled = false;
            powerLightObject.AddComponent<UndergroundPowerLight>().Initialize(emergencyLight);

            GameObject hinge = new GameObject("Underground access door hinge");
            hinge.transform.SetParent(worldRoot, true);
            hinge.transform.position = new Vector3(-62.25f, 0f, -62.2f);
            GameObject door = CreatePrimitive(PrimitiveType.Cube, "Locked underground service door", Vector3.zero,
                new Vector3(15.4f, 3.1f, 0.22f), gateMetal, hinge.transform);
            door.transform.localPosition = new Vector3(7.7f, 1.55f, 0f);
            UndergroundAccessDoor accessDoor = hinge.AddComponent<UndergroundAccessDoor>();
            accessDoor.Initialize(door.transform);

            CreatePrimitive(PrimitiveType.Cube, "Underground evidence platform", new Vector3(-55f, 0.08f, -66.5f),
                new Vector3(12f, 0.12f, 4.2f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Tunnel generator housing", new Vector3(-61f, 1.05f, -60.5f),
                new Vector3(1.8f, 2.1f, 1.4f), pipe, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Tunnel cable junction", new Vector3(-49f, 1.4f, -60.5f),
                new Vector3(1.2f, 1.7f, 0.65f), warning, worldRoot);

            GameObject zone = new GameObject("Underground tunnel entrance trigger");
            zone.transform.SetParent(worldRoot, true);
            zone.transform.position = UndergroundEntrancePosition;
            SphereCollider trigger = zone.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 3.8f;
            Rigidbody body = zone.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            zone.AddComponent<UndergroundEntranceTrigger>();
        }

        private void BuildIndustrialDistrict()
        {
            Vector3 p = new Vector3(49f, 0f, -50f);
            IndustrialDepotEntrancePosition = new Vector3(49f, 1.2f, -40.2f);

            Material concrete = Mat(new Color(0.31f, 0.33f, 0.32f));
            Material floor = Mat(new Color(0.20f, 0.22f, 0.21f));
            Material roof = Mat(new Color(0.13f, 0.15f, 0.16f));
            Material metal = Mat(new Color(0.23f, 0.26f, 0.26f));
            Material hazard = Mat(new Color(0.72f, 0.43f, 0.10f));
            Material fuel = Mat(new Color(0.48f, 0.24f, 0.12f));
            Material sign = Mat(new Color(0.72f, 0.68f, 0.53f));

            CreatePrimitive(PrimitiveType.Cube, "Industrial depot concrete floor",
                p + new Vector3(0f, 0.02f, 0f), new Vector3(18f, 0.16f, 15f), floor, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Industrial depot west wall",
                p + new Vector3(-9f, 2.2f, 0f), new Vector3(0.22f, 4.4f, 15f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Industrial depot east wall",
                p + new Vector3(9f, 2.2f, 0f), new Vector3(0.22f, 4.4f, 15f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Industrial depot rear wall",
                p + new Vector3(0f, 2.2f, -7.5f), new Vector3(18f, 4.4f, 0.22f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Industrial depot front west wall",
                p + new Vector3(-6.25f, 2.2f, 7.5f), new Vector3(5.5f, 4.4f, 0.22f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Industrial depot front east wall",
                p + new Vector3(6.25f, 2.2f, 7.5f), new Vector3(5.5f, 4.4f, 0.22f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Industrial depot entrance lintel",
                p + new Vector3(0f, 4.05f, 7.5f), new Vector3(7f, 0.7f, 0.22f), concrete, worldRoot);

            GameObject roofObject = CreatePrimitive(PrimitiveType.Cube, "Industrial depot roof",
                p + new Vector3(0f, 4.55f, 0f), new Vector3(18.8f, 0.4f, 15.8f), roof, worldRoot);
            roofObject.AddComponent<IsometricRoofVisibility>().Initialize(11f);

            CreatePrimitive(PrimitiveType.Cube, "Industrial depot sign",
                p + new Vector3(0f, 3.55f, 7.68f), new Vector3(4.5f, 0.75f, 0.12f), sign, worldRoot);
            AddWorldLabel("Industrial depot sign lettering", "ТОПЛИВНЫЙ СКЛАД",
                p + new Vector3(0f, 3.55f, 7.76f), 0.095f, new Color(0.17f, 0.19f, 0.18f), Vector3.zero);
            CreatePrimitive(PrimitiveType.Cube, "Industrial depot hazard stripe",
                p + new Vector3(-8.88f, 0.35f, 0f), new Vector3(0.06f, 0.14f, 9f), hazard, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Industrial generator housing",
                p + new Vector3(6.1f, 0.72f, 4.5f), new Vector3(1.7f, 1.4f, 1.5f), metal, worldRoot);
            GameObject alarmSpeaker = CreatePrimitive(PrimitiveType.Sphere, "Industrial alarm speaker",
                p + new Vector3(-7.1f, 3.25f, -5.5f), new Vector3(0.55f, 0.55f, 0.55f),
                Mat(new Color(0.62f, 0.12f, 0.08f)), worldRoot);
            alarmSpeaker.AddComponent<IndustrialAlarmEmitter>();
            for (int i = 0; i < 3; i++)
                CreatePrimitive(PrimitiveType.Cylinder, "Industrial fuel drum " + i,
                    p + new Vector3(-3.2f + i * 2.7f, 0.62f, -2.2f),
                    new Vector3(0.62f, 0.62f, 0.62f), fuel, worldRoot);

            GameObject zone = new GameObject("Industrial depot entrance trigger");
            zone.transform.SetParent(worldRoot, true);
            zone.transform.position = IndustrialDepotEntrancePosition;
            SphereCollider trigger = zone.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 4.3f;
            Rigidbody body = zone.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            zone.AddComponent<IndustrialDepotEntranceTrigger>();
        }

        private void BuildBusStation()
        {
            Vector3 p = new Vector3(49f, 0f, 66f);
            BusStationPosition = new Vector3(49f, 1.2f, 58.8f);

            Material concrete = Mat(new Color(0.28f, 0.30f, 0.29f));
            Material shelterMetal = Mat(new Color(0.19f, 0.22f, 0.23f));
            Material busPaint = Mat(new Color(0.25f, 0.31f, 0.29f));
            Material busGlass = Mat(new Color(0.12f, 0.22f, 0.25f));
            Material rubber = Mat(new Color(0.055f, 0.06f, 0.06f));
            Material warning = Mat(new Color(0.67f, 0.40f, 0.10f));
            Material sign = Mat(new Color(0.76f, 0.68f, 0.48f));

            CreatePrimitive(PrimitiveType.Cube, "Old bus station platform",
                p + new Vector3(0f, 0.04f, 0f), new Vector3(17f, 0.12f, 15f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Bus shelter roof",
                p + new Vector3(-1.5f, 4.2f, 0f), new Vector3(12f, 0.28f, 11f), shelterMetal, worldRoot);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    CreatePrimitive(PrimitiveType.Cube, "Bus shelter support",
                        p + new Vector3(-1.5f + x * 5.2f, 2.05f, z * 4.6f),
                        new Vector3(0.22f, 4.1f, 0.22f), shelterMetal, worldRoot);

            Vector3 bus = p + new Vector3(2.5f, 0f, 0.35f);
            CreatePrimitive(PrimitiveType.Cube, "Abandoned evacuation bus chassis",
                bus + new Vector3(0f, 1.15f, 0f), new Vector3(3.35f, 1.35f, 7.8f), busPaint, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Abandoned evacuation bus roof",
                bus + new Vector3(0f, 2.55f, 0f), new Vector3(3.25f, 0.22f, 7.4f), shelterMetal, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Bus front windshield",
                bus + new Vector3(0f, 2.0f, 4.0f), new Vector3(2.8f, 0.95f, 0.08f), busGlass, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Bus rear window",
                bus + new Vector3(0f, 2.0f, -4.0f), new Vector3(2.6f, 0.9f, 0.08f), busGlass, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Bus side window strip west",
                bus + new Vector3(-1.7f, 2.0f, 0f), new Vector3(0.06f, 0.82f, 5.4f), busGlass, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Bus side window strip east",
                bus + new Vector3(1.7f, 2.0f, 0f), new Vector3(0.06f, 0.82f, 5.4f), busGlass, worldRoot);
            for (int axle = -1; axle <= 1; axle += 2)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 wheelPosition = bus + new Vector3(side * 1.72f, 0.55f, axle * 2.55f);
                    GameObject wheel = CreatePrimitive(PrimitiveType.Cylinder, "Evacuation bus tyre",
                        wheelPosition, new Vector3(0.78f, 0.26f, 0.78f), rubber, worldRoot);
                    wheel.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                }
            }

            CreatePrimitive(PrimitiveType.Cube, "Bus station hazard stripe",
                p + new Vector3(-7.9f, 0.18f, 0f), new Vector3(0.08f, 0.08f, 12f), warning, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Bus station information sign",
                p + new Vector3(-7.2f, 2.6f, 5.2f), new Vector3(1.8f, 2.2f, 0.15f), sign, worldRoot);
            AddWorldLabel("Bus station sign lettering", "АВТО\nСТАНЦИЯ",
                p + new Vector3(-7.2f, 2.6f, 5.29f), 0.075f, new Color(0.16f, 0.18f, 0.17f), Vector3.zero);

            GameObject zone = new GameObject("Old bus station mission trigger");
            zone.transform.SetParent(worldRoot, true);
            zone.transform.position = BusStationPosition;
            SphereCollider trigger = zone.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 3.6f;
            Rigidbody body = zone.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            zone.AddComponent<BusStationTrigger>();
        }

        private void BuildRelayStation()
        {
            Vector3 p = new Vector3(49f, 0f, -11f);
            RelayStationPosition = new Vector3(49f, 1.2f, -1.6f);

            Material concrete = Mat(new Color(0.34f, 0.36f, 0.35f));
            Material floor = Mat(new Color(0.20f, 0.23f, 0.23f));
            Material roof = Mat(new Color(0.14f, 0.17f, 0.18f));
            Material metal = Mat(new Color(0.23f, 0.28f, 0.29f));
            Material panel = Mat(new Color(0.30f, 0.36f, 0.34f));
            Material warning = Mat(new Color(0.72f, 0.39f, 0.10f));
            Material glass = Mat(new Color(0.12f, 0.25f, 0.27f));

            CreatePrimitive(PrimitiveType.Cube, "Northern relay station floor",
                p + new Vector3(0f, 0.03f, 0f), new Vector3(16f, 0.16f, 15f), floor, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Relay station west wall",
                p + new Vector3(-8f, 2.15f, 0f), new Vector3(0.22f, 4.3f, 15f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Relay station east wall",
                p + new Vector3(8f, 2.15f, 0f), new Vector3(0.22f, 4.3f, 15f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Relay station rear wall",
                p + new Vector3(0f, 2.15f, -7.5f), new Vector3(16f, 4.3f, 0.22f), concrete, worldRoot);
            // The south-facing entrance stays open for reliable mobile navigation.
            CreatePrimitive(PrimitiveType.Cube, "Relay station front west wall",
                p + new Vector3(-5.3f, 2.15f, 7.5f), new Vector3(5.4f, 4.3f, 0.22f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Relay station front east wall",
                p + new Vector3(5.3f, 2.15f, 7.5f), new Vector3(5.4f, 4.3f, 0.22f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Relay station entrance lintel",
                p + new Vector3(0f, 4.0f, 7.5f), new Vector3(5.2f, 0.65f, 0.22f), concrete, worldRoot);

            GameObject roofObject = CreatePrimitive(PrimitiveType.Cube, "Relay station roof",
                p + new Vector3(0f, 4.45f, 0f), new Vector3(16.8f, 0.4f, 15.8f), roof, worldRoot);
            roofObject.AddComponent<IsometricRoofVisibility>().Initialize(10.5f);

            CreatePrimitive(PrimitiveType.Cube, "Relay station exterior antenna mast",
                p + new Vector3(6.6f, 5.2f, -4.8f), new Vector3(0.16f, 10.4f, 0.16f), metal, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Relay station antenna crossbar",
                p + new Vector3(6.6f, 8.6f, -4.8f), new Vector3(2.2f, 0.12f, 0.12f), warning, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Relay signal receiver console",
                p + new Vector3(3.9f, 1.0f, -1.9f), new Vector3(2.0f, 1.8f, 0.9f), panel, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Relay wall cable tray",
                p + new Vector3(-7.3f, 3.2f, 0f), new Vector3(0.12f, 0.22f, 11f), warning, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Relay observation window",
                p + new Vector3(7.88f, 2.7f, 1.4f), new Vector3(0.06f, 1.25f, 2.8f), glass, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Relay station exterior sign plate",
                p + new Vector3(8.16f, 2.8f, -3.2f), new Vector3(0.14f, 1.0f, 4.4f), warning, worldRoot);
            AddWorldLabel("Relay station sign lettering", "РАДИОУЗЕЛ",
                p + new Vector3(8.24f, 2.8f, -3.2f), 0.09f, new Color(0.14f, 0.17f, 0.17f), new Vector3(0f, -90f, 0f));

            GameObject relayLampObject = new GameObject("Relay station restored power light");
            relayLampObject.transform.SetParent(worldRoot, true);
            relayLampObject.transform.position = p + new Vector3(0f, 3.2f, -1.4f);
            Light relayLamp = relayLampObject.AddComponent<Light>();
            relayLamp.type = LightType.Point;
            relayLamp.range = 13f;
            relayLamp.intensity = 0.9f;
            relayLamp.color = new Color(0.48f, 0.76f, 0.82f);
            relayLamp.shadows = LightShadows.None;
            relayLamp.enabled = false;
            relayLampObject.AddComponent<RelayPowerLight>().Initialize(relayLamp);

            GameObject zone = new GameObject("Northern relay station entrance trigger");
            zone.transform.SetParent(worldRoot, true);
            zone.transform.position = RelayStationPosition;
            SphereCollider trigger = zone.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 3.9f;
            Rigidbody body = zone.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            zone.AddComponent<RelayStationTrigger>();
        }

        private void BuildFinalCheckpoint()
        {
            Vector3 p = new Vector3(0f, 0f, 86f);
            FinalCheckpointPosition = new Vector3(0f, 1.2f, 78f);

            Material concrete = Mat(new Color(0.35f, 0.37f, 0.36f));
            Material darkConcrete = Mat(new Color(0.20f, 0.23f, 0.23f));
            Material metal = Mat(new Color(0.22f, 0.27f, 0.29f));
            Material warning = Mat(new Color(0.78f, 0.35f, 0.10f));
            Material glass = Mat(new Color(0.10f, 0.22f, 0.24f));

            CreatePrimitive(PrimitiveType.Cube, "Northern checkpoint concrete apron",
                p + new Vector3(0f, 0.03f, 0f), new Vector3(28f, 0.16f, 22f), darkConcrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Northern checkpoint west wall",
                p + new Vector3(-14f, 2f, 0f), new Vector3(0.35f, 4f, 22f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Northern checkpoint east wall",
                p + new Vector3(14f, 2f, 0f), new Vector3(0.35f, 4f, 22f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Northern checkpoint rear wall",
                p + new Vector3(0f, 2f, 11f), new Vector3(28f, 4f, 0.35f), concrete, worldRoot);

            // Leave a wide, unobstructed central opening for touch-controlled movement.
            CreatePrimitive(PrimitiveType.Cube, "Checkpoint front west barricade",
                p + new Vector3(-10f, 1.8f, -11f), new Vector3(8f, 3.6f, 0.35f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Checkpoint front east barricade",
                p + new Vector3(10f, 1.8f, -11f), new Vector3(8f, 3.6f, 0.35f), concrete, worldRoot);

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 towerPosition = p + new Vector3(side * 11.6f, 3.2f, -9.5f);
                CreatePrimitive(PrimitiveType.Cube, "Checkpoint guard tower",
                    towerPosition, new Vector3(3f, 6.4f, 3f), metal, worldRoot);
                CreatePrimitive(PrimitiveType.Cube, "Checkpoint tower window",
                    towerPosition + new Vector3(-side * 1.55f, 0.8f, 0f),
                    new Vector3(0.08f, 1.1f, 1.25f), glass, worldRoot);
                CreatePrimitive(PrimitiveType.Cube, "Checkpoint warning stripe",
                    towerPosition + new Vector3(0f, -1.65f, -1.56f),
                    new Vector3(2.6f, 0.18f, 0.08f), warning, worldRoot);
            }

            CreatePrimitive(PrimitiveType.Cube, "Checkpoint command shelter",
                p + new Vector3(8.7f, 1.6f, 5.5f), new Vector3(8f, 3.2f, 7f), concrete, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Checkpoint north sector sign board",
                p + new Vector3(0f, 4.5f, 11.22f), new Vector3(6.5f, 1.0f, 0.16f), metal, worldRoot);
            AddWorldLabel("Checkpoint sign lettering", "СЕВЕРНЫЙ КПП • ЭВАКУАЦИЯ",
                p + new Vector3(0f, 4.5f, 11.32f), 0.085f, new Color(0.82f, 0.78f, 0.64f), new Vector3(0f, 180f, 0f));
            CreatePrimitive(PrimitiveType.Cube, "Checkpoint shelter window",
                p + new Vector3(4.65f, 2.1f, 5.5f), new Vector3(0.08f, 1.1f, 2.2f), glass, worldRoot);
            GameObject gateArm = CreatePrimitive(PrimitiveType.Cube, "Checkpoint gate arm",
                p + new Vector3(0f, 1.45f, -11.3f), new Vector3(7.5f, 0.18f, 0.18f), warning, worldRoot);
            gateArm.GetComponent<Collider>().enabled = false;
            gateArm.AddComponent<FinalCheckpointGate>().Initialize();

            GameObject beaconObject = new GameObject("Northern checkpoint beacon light");
            beaconObject.transform.SetParent(worldRoot, true);
            beaconObject.transform.position = p + new Vector3(0f, 5.2f, 2f);
            Light beacon = beaconObject.AddComponent<Light>();
            beacon.type = LightType.Point;
            beacon.range = 18f;
            beacon.intensity = 0.85f;
            beacon.color = new Color(0.92f, 0.48f, 0.20f);
            beacon.shadows = LightShadows.None;
            beacon.enabled = false;
            beaconObject.AddComponent<FinalCheckpointBeacon>().Initialize(beacon);

            GameObject zone = new GameObject("Northern checkpoint arrival trigger");
            zone.transform.SetParent(worldRoot, true);
            zone.transform.position = FinalCheckpointPosition;
            SphereCollider trigger = zone.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 5.5f;
            Rigidbody body = zone.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            zone.AddComponent<FinalCheckpointTrigger>();
        }

        private void BuildSearchableContainers()
        {
            EnsureRuntimeRoots();
            CreateSearchableContainer("Аптечный шкаф", new Vector3(-25.5f, 0.55f, -18f), PickupType.Medkit, new Color(0.55f, 0.64f, 0.56f));
            CreateSearchableContainer("Ящик с припасами", new Vector3(20.8f, 0.55f, -21.8f), PickupType.Food, new Color(0.48f, 0.34f, 0.19f));
            CreateSearchableContainer("Брошенный рюкзак", new Vector3(-29f, 0.55f, 17f), PickupType.Water, new Color(0.18f, 0.36f, 0.42f));
            // Supplies inside the first walk-in house reward exploring indoors.
            CreateSearchableContainer("Кухонный шкаф", new Vector3(-16.3f, 0.55f, -19.2f), PickupType.Food, new Color(0.42f, 0.31f, 0.20f));
            CreateSearchableContainer("Домашняя аптечка", new Vector3(-22.5f, 0.55f, -18f), PickupType.Medkit, new Color(0.58f, 0.63f, 0.54f));
            // The second and third houses now have their own indoor loot points.
            CreateSearchableContainer("Кладовка второго дома", new Vector3(15.1f, 0.55f, -22.6f), PickupType.Water, new Color(0.18f, 0.36f, 0.42f));
            CreateSearchableContainer("Аптечный ящик третьего дома", new Vector3(-19.6f, 0.55f, 14.2f), PickupType.Medkit, new Color(0.55f, 0.64f, 0.56f));
            // Rare ammunition cache hidden in the back room of the third house.
            CreateSearchableContainer("Оружейный тайник", new Vector3(-23.8f, 0.55f, 19.9f), PickupType.Ammo, new Color(0.38f, 0.32f, 0.16f));
            CreateSearchableContainer("Медицинский ящик лагеря", new Vector3(5.2f, 0.55f, 50.2f), PickupType.Medkit, new Color(0.55f, 0.64f, 0.56f));
            // Chapter two: two material crates unlock the search for Sasha's backpack.
            CreateSearchableContainer("Материалы для ворот • ящик 1", new Vector3(-12.2f, 0.55f, 49.5f), PickupType.Ammo, new Color(0.38f, 0.29f, 0.18f), "camp_gate_part");
            CreateSearchableContainer("Материалы для ворот • ящик 2", new Vector3(12.2f, 0.55f, 49.5f), PickupType.Ammo, new Color(0.38f, 0.29f, 0.18f), "camp_gate_part");
            CreateSearchableContainer("Рюкзак Саши", new Vector3(0f, 0.55f, 68f), PickupType.Ammo, new Color(0.18f, 0.28f, 0.22f), "sasha_backpack");
            // Chapter three supplies and Lena's note inside the walk-in pharmacy.
            CreateSearchableContainer("Шкаф с медикаментами", new Vector3(-45f, 0.55f, 47.5f), PickupType.Medkit, new Color(0.56f, 0.68f, 0.57f), "pharmacy_supply");
            CreateSearchableContainer("Записка Лены", new Vector3(-42f, 0.55f, 53f), PickupType.Ammo, new Color(0.36f, 0.34f, 0.25f), "lena_note");
            // Chapter four red-zone salvage and a staff access card outside the hospital.
            CreateSearchableContainer("Ящик с аварийным инструментом • запад", new Vector3(-65f, 0.55f, -44f), PickupType.Ammo, new Color(0.36f, 0.28f, 0.17f), "red_zone_tool");
            CreateSearchableContainer("Ящик с аварийным инструментом • восток", new Vector3(-44f, 0.55f, -40f), PickupType.Ammo, new Color(0.36f, 0.28f, 0.17f), "red_zone_tool");
            CreateSearchableContainer("Ключ-карта персонала", new Vector3(-49f, 0.55f, -26f), PickupType.Ammo, new Color(0.22f, 0.38f, 0.48f), "hospital_access_card");
            // The records and Lena's trail are only searchable after the staff door opens.
            CreateSearchableContainer("Журнал закрытого крыла", new Vector3(-55f, 0.55f, -37.5f), PickupType.Ammo, new Color(0.38f, 0.34f, 0.25f), "hospital_records");
            CreateSearchableContainer("Следы Лены • рация", new Vector3(-57f, 0.55f, -30.8f), PickupType.Ammo, new Color(0.20f, 0.34f, 0.38f), "lena_trace");
            // Chapter six: restore tunnel power, recover the service key, then find the final transmission.
            CreateSearchableContainer("Блок аварийного питания", new Vector3(-59.2f, 0.55f, -58.2f), PickupType.Ammo, new Color(0.35f, 0.38f, 0.32f), "underground_fuse");
            CreateSearchableContainer("Ключ технического сектора", new Vector3(-50.8f, 0.55f, -58.2f), PickupType.Ammo, new Color(0.22f, 0.36f, 0.40f), "underground_access_card");
            CreateSearchableContainer("Последняя запись Лены", new Vector3(-55f, 0.55f, -67f), PickupType.Ammo, new Color(0.20f, 0.32f, 0.36f), "underground_lena_recording");
            CreateSearchableContainer("Пульт аварийной сирены", new Vector3(42f, 0.55f, -54f), PickupType.Ammo, new Color(0.36f, 0.38f, 0.34f), "industrial_alarm_panel");
            CreateSearchableContainer("Канистра топлива • склад 1", new Vector3(46f, 0.55f, -48f), PickupType.Ammo, new Color(0.48f, 0.24f, 0.12f), "industrial_fuel_canister");
            CreateSearchableContainer("Канистра топлива • склад 2", new Vector3(50f, 0.55f, -48f), PickupType.Ammo, new Color(0.48f, 0.24f, 0.12f), "industrial_fuel_canister");
            CreateSearchableContainer("Канистра топлива • склад 3", new Vector3(54f, 0.55f, -52f), PickupType.Ammo, new Color(0.48f, 0.24f, 0.12f), "industrial_fuel_canister");
            CreateSearchableContainer("Журнал диспетчерской", new Vector3(55f, 0.55f, -56f), PickupType.Ammo, new Color(0.24f, 0.31f, 0.32f), "industrial_dispatch_log");
            CreateSearchableContainer("Аккумулятор автобуса", new Vector3(44f, 0.55f, 65f), PickupType.Ammo, new Color(0.28f, 0.34f, 0.30f), "bus_battery");
            CreateSearchableContainer("Деталь двигателя • левая сторона", new Vector3(54f, 0.55f, 63f), PickupType.Ammo, new Color(0.35f, 0.36f, 0.32f), "bus_engine_part");
            CreateSearchableContainer("Деталь двигателя • задний отсек", new Vector3(54f, 0.55f, 70f), PickupType.Ammo, new Color(0.35f, 0.36f, 0.32f), "bus_engine_part");
            CreateSearchableContainer("Маршрутный лист эвакуации", new Vector3(44f, 0.55f, 71f), PickupType.Ammo, new Color(0.42f, 0.38f, 0.27f), "bus_route_map");
            CreateSearchableContainer("Рубильник питания ретранслятора", new Vector3(44f, 0.55f, -15f), PickupType.Ammo, new Color(0.30f, 0.37f, 0.35f), "relay_power_switch");
            CreateSearchableContainer("Буфер входящего сигнала", new Vector3(54f, 0.55f, -11f), PickupType.Ammo, new Color(0.22f, 0.35f, 0.39f), "relay_signal_buffer");
            CreateSearchableContainer("Журнал частот и координат", new Vector3(52f, 0.55f, -6f), PickupType.Ammo, new Color(0.40f, 0.37f, 0.28f), "relay_frequency_log");
            // Chapter ten: restore checkpoint power, fire the beacon and open the gate.
            CreateSearchableContainer("Предохранитель генератора КПП", new Vector3(-8f, 0.55f, 85f), PickupType.Ammo, new Color(0.30f, 0.36f, 0.34f), "final_generator_fuse");
            CreateSearchableContainer("Ящик сигнальной ракеты", new Vector3(8f, 0.55f, 85f), PickupType.Ammo, new Color(0.56f, 0.25f, 0.14f), "final_signal_flare");
            CreateSearchableContainer("Пульт въездных ворот", new Vector3(0f, 0.55f, 78f), PickupType.Ammo, new Color(0.28f, 0.34f, 0.35f), "final_gate_control");
        }

        private void CreateSearchableContainer(string label, Vector3 position, PickupType loot, Color color, string missionKey = null)
        {
            string persistenceKey = "LastDays.WorldSearch." +
                Mathf.RoundToInt(position.x) + "." + Mathf.RoundToInt(position.z);
            persistentWorldKeys.Add(persistenceKey);
            if (PlayerPrefs.GetInt(persistenceKey, 0) != 0) return;
            GameObject container = GameObject.CreatePrimitive(PrimitiveType.Cube);
            container.name = label;
            container.transform.SetParent(worldLootRoot);
            container.transform.position = position;
            container.transform.localScale = new Vector3(1.25f, 0.85f, 0.8f);
            container.GetComponent<Renderer>().sharedMaterial = Mat(color);
            BoxCollider trigger = container.GetComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(2.6f, 2.4f, 2.6f);
            Rigidbody body = container.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            container.AddComponent<SearchableContainer>().Initialize(loot, persistenceKey, missionKey);
        }

        private void BuildRadioStation()
        {
            Material metal = Mat(new Color(0.24f, 0.27f, 0.28f));
            Vector3 basePosition = new Vector3(43, 0, 39);
            RadioStationPosition = basePosition + new Vector3(2f, 1.2f, 0f);
            CreatePrimitive(PrimitiveType.Cylinder, "Radio mast", basePosition + new Vector3(0, 6, 0), new Vector3(0.16f, 6f, 0.16f), metal, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Radio station cabin", basePosition + new Vector3(4, 1.4f, 0), new Vector3(5, 2.8f, 5), Mat(new Color(0.35f, 0.34f, 0.27f)), worldRoot);
            GameObject zone = new GameObject("Radio transmission zone");
            zone.transform.SetParent(worldRoot, true);
            zone.transform.position = RadioStationPosition;
            SphereCollider trigger = zone.AddComponent<SphereCollider>();
            trigger.isTrigger = true; trigger.radius = 4f;
            Rigidbody zoneBody = zone.AddComponent<Rigidbody>();
            zoneBody.isKinematic = true;
            zoneBody.useGravity = false;
            zone.AddComponent<RadioStationTrigger>();
        }

        private void BuildSchoolCamp()
        {
            SchoolCampPosition = new Vector3(0f, 1.2f, 49f);
            Material schoolWall = Mat(new Color(0.43f, 0.42f, 0.36f));
            Material roof = Mat(new Color(0.16f, 0.18f, 0.19f));
            Material tentFabric = Mat(new Color(0.25f, 0.32f, 0.25f));
            Material wood = Mat(new Color(0.28f, 0.19f, 0.12f));
            Material fireLight = Mat(new Color(0.92f, 0.34f, 0.08f));

            Vector3 school = new Vector3(0f, 0f, 59f);
            CreatePrimitive(PrimitiveType.Cube, "School camp floor", school + new Vector3(0f, 0.04f, 0f),
                new Vector3(18f, 0.12f, 12f), Mat(new Color(0.30f, 0.30f, 0.27f)), worldRoot);
            CreateIsometricOccluder(PrimitiveType.Cube, "School rear wall", school + new Vector3(0f, 2.2f, 6f),
                new Vector3(18f, 4.4f, 0.2f), schoolWall, worldRoot, 10f);
            CreateIsometricOccluder(PrimitiveType.Cube, "School left wall", school + new Vector3(-9f, 2.2f, 0f),
                new Vector3(0.2f, 4.4f, 12f), schoolWall, worldRoot, 10f);
            CreateIsometricOccluder(PrimitiveType.Cube, "School right wall", school + new Vector3(9f, 2.2f, 0f),
                new Vector3(0.2f, 4.4f, 12f), schoolWall, worldRoot, 10f);
            CreateIsometricOccluder(PrimitiveType.Cube, "School front left wall", school + new Vector3(-6f, 2.2f, -6f),
                new Vector3(6f, 4.4f, 0.2f), schoolWall, worldRoot, 10f);
            CreateIsometricOccluder(PrimitiveType.Cube, "School front right wall", school + new Vector3(6f, 2.2f, -6f),
                new Vector3(6f, 4.4f, 0.2f), schoolWall, worldRoot, 10f);
            CreatePrimitive(PrimitiveType.Cube, "School entrance lintel", school + new Vector3(0f, 4f, -6f),
                new Vector3(6f, 0.8f, 0.2f), schoolWall, worldRoot);
            CreateIsometricOccluder(PrimitiveType.Cube, "School roof", school + new Vector3(0f, 4.55f, 0f),
                new Vector3(18.8f, 0.35f, 12.8f), roof, worldRoot, 10.5f);

            // The school is a temporary shelter: cots line both sides while the centre aisle stays open.
            Material cotFrame = Mat(new Color(0.20f, 0.23f, 0.22f));
            Material cotMattress = Mat(new Color(0.47f, 0.45f, 0.38f));
            Material cotBlanket = Mat(new Color(0.25f, 0.34f, 0.29f));
            Material cotPillow = Mat(new Color(0.66f, 0.64f, 0.55f));
            Material lockerPaint = Mat(new Color(0.27f, 0.31f, 0.29f));
            Material supplyCrate = Mat(new Color(0.36f, 0.27f, 0.17f));
            Material noticeBoard = Mat(new Color(0.40f, 0.34f, 0.25f));
            for (int row = 0; row < 3; row++)
            {
                float z = 54.8f + row * 3.65f;
                BuildCampCot(new Vector3(-5.25f, 0f, z), true, row, cotFrame, cotMattress, cotBlanket, cotPillow);
                BuildCampCot(new Vector3(5.25f, 0f, z), false, row, cotFrame, cotMattress, cotBlanket, cotPillow);
            }

            // Storage stays against the rear wall, clear of the entrance and centre walkway.
            CreateDecoration(PrimitiveType.Cube, "School shelter supply locker west",
                school + new Vector3(-7.35f, 1.05f, 4.15f), new Vector3(1.35f, 2.1f, 1.0f), lockerPaint);
            CreateDecoration(PrimitiveType.Cube, "School shelter supply locker east",
                school + new Vector3(7.35f, 1.05f, 4.15f), new Vector3(1.35f, 2.1f, 1.0f), lockerPaint);
            CreateDecoration(PrimitiveType.Cube, "School shelter briefing table",
                school + new Vector3(0f, 0.55f, 4.25f), new Vector3(2.9f, 0.14f, 1.25f), wood);
            for (int i = 0; i < 3; i++)
            {
                CreateDecoration(PrimitiveType.Cube, "School ration crate " + i,
                    school + new Vector3(-0.75f + i * 0.75f, 0.86f, 4.2f),
                    new Vector3(0.58f, 0.48f, 0.55f), supplyCrate);
            }

            // Posters and a hand-marked evacuation board dress the back wall.
            CreateDecoration(PrimitiveType.Cube, "School shelter evacuation notice board",
                school + new Vector3(0f, 2.85f, 5.84f), new Vector3(3.8f, 1.65f, 0.10f), noticeBoard);
            CreateDecoration(PrimitiveType.Cube, "School shelter evacuation map sheet",
                school + new Vector3(0f, 2.88f, 5.77f), new Vector3(3.35f, 1.30f, 0.04f), cotPillow);
            AddWorldLabel("School shelter evacuation map label", "ПУНКТ СБОРА\nЭВАКУАЦИЯ",
                school + new Vector3(0f, 2.88f, 5.73f), 0.055f,
                new Color(0.16f, 0.18f, 0.16f), new Vector3(0f, 180f, 0f));

            // A single warm emergency lamp lights the common room without adding many mobile lights.
            GameObject shelterLampObject = new GameObject("School shelter warm ceiling lamp");
            shelterLampObject.transform.SetParent(worldRoot, true);
            shelterLampObject.transform.position = school + new Vector3(0f, 3.55f, 0.8f);
            Light shelterLamp = shelterLampObject.AddComponent<Light>();
            shelterLamp.type = LightType.Point;
            shelterLamp.range = 10f;
            shelterLamp.intensity = 0.42f;
            shelterLamp.color = new Color(1f, 0.78f, 0.55f);
            shelterLamp.shadows = LightShadows.None;

            BuildSurvivorTent(new Vector3(-7f, 0f, 47f), tentFabric,
                Mat(new Color(0.18f, 0.24f, 0.19f)), wood, "West survivor tent");
            BuildSurvivorTent(new Vector3(7f, 0f, 47f), tentFabric,
                Mat(new Color(0.20f, 0.26f, 0.21f)), wood, "East survivor tent");
            CreatePrimitive(PrimitiveType.Cube, "Camp barricade west", new Vector3(-11f, 0.65f, 51f),
                new Vector3(4.5f, 1.3f, 0.3f), wood, worldRoot);
            CreatePrimitive(PrimitiveType.Cube, "Camp barricade east", new Vector3(11f, 0.65f, 51f),
                new Vector3(4.5f, 1.3f, 0.3f), wood, worldRoot);
            // Layered campfire: a timber base, a ring of stones and three visible flame tongues.
            Material firewood = Mat(new Color(0.19f, 0.12f, 0.075f));
            Material fireStone = Mat(new Color(0.25f, 0.26f, 0.24f));
            Material flameOrange = Mat(new Color(0.88f, 0.24f, 0.055f));
            Material flameYellow = Mat(new Color(1f, 0.58f, 0.12f));
            Material flameCore = Mat(new Color(1f, 0.80f, 0.34f));
            GameObject campLogA = CreateDecoration(PrimitiveType.Cylinder, "Campfire timber log A",
                new Vector3(0f, 0.22f, 45f), new Vector3(0.14f, 0.72f, 0.14f), firewood);
            campLogA.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            GameObject campLogB = CreateDecoration(PrimitiveType.Cylinder, "Campfire timber log B",
                new Vector3(0f, 0.30f, 45f), new Vector3(0.13f, 0.64f, 0.13f), firewood);
            campLogB.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 7; i++)
            {
                float angle = i * (Mathf.PI * 2f / 7f);
                Vector3 stonePosition = new Vector3(Mathf.Cos(angle) * 0.78f, 0.18f, 45f + Mathf.Sin(angle) * 0.78f);
                CreateDecoration(PrimitiveType.Sphere, "Campfire stone " + i,
                    stonePosition, new Vector3(0.34f, 0.22f, 0.32f), fireStone);
            }
            CreateDecoration(PrimitiveType.Sphere, "Campfire outer flame",
                new Vector3(0f, 0.70f, 45f), new Vector3(0.62f, 0.92f, 0.54f), flameOrange);
            CreateDecoration(PrimitiveType.Sphere, "Campfire middle flame",
                new Vector3(0.04f, 0.76f, 45.02f), new Vector3(0.40f, 0.75f, 0.38f), flameYellow);
            CreateDecoration(PrimitiveType.Sphere, "Campfire bright core",
                new Vector3(-0.02f, 0.66f, 45.05f), new Vector3(0.22f, 0.50f, 0.24f), flameCore);
            GameObject fireLightObject = new GameObject("Campfire warm light");
            fireLightObject.transform.SetParent(worldRoot, true);
            fireLightObject.transform.position = new Vector3(0f, 1.0f, 45f);
            Light firePointLight = fireLightObject.AddComponent<Light>();
            firePointLight.type = LightType.Point;
            firePointLight.range = 8f;
            firePointLight.intensity = 0.65f;
            firePointLight.color = new Color(1f, 0.43f, 0.16f);
            firePointLight.shadows = LightShadows.None;

            Vector3[] survivorPositions =
            {
                new Vector3(-2.2f, 0f, 47.2f),
                new Vector3(2.4f, 0f, 47.8f)
            };
            for (int i = 0; i < survivorPositions.Length; i++)
            {
                GameObject survivor = new GameObject(i == 0 ? "Camp survivor Irina" : "Camp survivor Mark");
                survivor.transform.SetParent(worldRoot, true);
                survivor.transform.position = survivorPositions[i];
                survivor.transform.rotation = Quaternion.Euler(0f, i == 0 ? 188f : 172f, 0f);
                BuildCampSurvivorVisual(survivor.transform, i == 0,
                    i == 0 ? new Color(0.38f, 0.30f, 0.24f) : new Color(0.22f, 0.26f, 0.28f),
                    i == 0 ? new Color(0.16f, 0.18f, 0.17f) : new Color(0.24f, 0.22f, 0.17f));
            }

            GameObject zone = new GameObject("School survivor camp trigger");
            zone.transform.SetParent(worldRoot, true);
            zone.transform.position = SchoolCampPosition;
            SphereCollider trigger = zone.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 7f;
            Rigidbody body = zone.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            zone.AddComponent<SchoolCampTrigger>();
        }

        private void BuildCampSurvivorVisual(Transform root, bool isIrina, Color jacketColor, Color pantsColor)
        {
            Material jacket = Mat(jacketColor);
            Material pants = Mat(pantsColor);
            Material skin = Mat(isIrina ? new Color(0.70f, 0.52f, 0.41f) : new Color(0.55f, 0.42f, 0.33f));
            Material hair = Mat(isIrina ? new Color(0.22f, 0.13f, 0.09f) : new Color(0.12f, 0.10f, 0.08f));
            Material pack = Mat(isIrina ? new Color(0.23f, 0.27f, 0.19f) : new Color(0.18f, 0.21f, 0.22f));
            Material boot = Mat(new Color(0.075f, 0.08f, 0.075f));
            Material trim = Mat(new Color(0.43f, 0.40f, 0.30f));
            Material eye = Mat(new Color(0.10f, 0.085f, 0.07f));

            CreateCharacterPart(root, PrimitiveType.Capsule, "Camp survivor jacket",
                new Vector3(0f, 0.05f, 0f), new Vector3(0.72f, 0.86f, 0.40f), jacket);
            CreateCharacterPart(root, PrimitiveType.Sphere, "Camp survivor head",
                new Vector3(0f, 0.83f, 0.025f), new Vector3(0.36f, 0.39f, 0.34f), skin);
            CreateCharacterPart(root, PrimitiveType.Sphere, "Camp survivor hair",
                new Vector3(0f, 1.02f, -0.005f), new Vector3(0.37f, 0.15f, 0.35f), hair);
            CreateCharacterPart(root, PrimitiveType.Cube, "Camp survivor backpack",
                new Vector3(0f, 0.12f, -0.27f), new Vector3(0.46f, 0.58f, 0.20f), pack);
            CreateCharacterPart(root, PrimitiveType.Cube, "Camp survivor jacket trim",
                new Vector3(0f, 0.06f, 0.205f), new Vector3(0.035f, 0.62f, 0.035f), trim);
            CreateCharacterPart(root, PrimitiveType.Cube, "Camp survivor belt",
                new Vector3(0f, -0.34f, 0.17f), new Vector3(0.51f, 0.07f, 0.05f), boot);

            for (int side = -1; side <= 1; side += 2)
            {
                CreateCharacterPart(root, PrimitiveType.Sphere, "Camp survivor eye",
                    new Vector3(side * 0.085f, 0.86f, 0.19f), new Vector3(0.045f, 0.04f, 0.026f), eye);

                GameObject arm = new GameObject(side < 0 ? "Camp survivor left arm" : "Camp survivor right arm");
                arm.transform.SetParent(root, false);
                arm.transform.localPosition = new Vector3(side * 0.40f, 0.31f, 0f);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, side * -7f);
                CreateCharacterPart(arm.transform, PrimitiveType.Capsule, "Camp survivor sleeve",
                    new Vector3(0f, -0.24f, 0f), new Vector3(0.19f, 0.55f, 0.19f), jacket);
                CreateCharacterPart(root, PrimitiveType.Capsule, "Camp survivor trouser leg",
                    new Vector3(side * 0.17f, -0.37f, 0f), new Vector3(0.23f, 0.67f, 0.24f), pants);
                CreateCharacterPart(root, PrimitiveType.Cube, "Camp survivor boot",
                    new Vector3(side * 0.17f, -0.70f, 0.08f), new Vector3(0.27f, 0.16f, 0.38f), boot);
            }

            CreateCharacterPart(root, PrimitiveType.Cube, "Camp survivor scarf",
                new Vector3(0f, 0.55f, 0.18f), new Vector3(0.42f, 0.13f, 0.12f), trim);
        }

        private void BuildCampCot(Vector3 center, bool faceLeft, int index, Material frame,
            Material mattress, Material blanket, Material pillow)
        {
            string label = "School shelter cot " + index + (faceLeft ? " west" : " east");
            CreateDecoration(PrimitiveType.Cube, label + " frame",
                center + new Vector3(0f, 0.27f, 0f), new Vector3(2.75f, 0.18f, 1.22f), frame);
            CreateDecoration(PrimitiveType.Cube, label + " mattress",
                center + new Vector3(0f, 0.43f, 0f), new Vector3(2.58f, 0.18f, 1.12f), mattress);
            CreateDecoration(PrimitiveType.Cube, label + " blanket",
                center + new Vector3(faceLeft ? 0.25f : -0.25f, 0.55f, 0f),
                new Vector3(1.55f, 0.08f, 1.08f), blanket);
            CreateDecoration(PrimitiveType.Cube, label + " pillow",
                center + new Vector3(faceLeft ? -0.92f : 0.92f, 0.56f, 0f),
                new Vector3(0.48f, 0.15f, 0.78f), pillow);

            for (int x = -1; x <= 1; x += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    CreateDecoration(PrimitiveType.Cylinder, label + " leg",
                        center + new Vector3(x * 1.18f, 0.13f, z * 0.48f),
                        new Vector3(0.055f, 0.13f, 0.055f), frame);
                }
            }
        }

        private void BuildSurvivorTent(Vector3 center, Material canvas, Material shadowCanvas,
            Material supportMaterial, string label)
        {
            CreateDecoration(PrimitiveType.Cube, label + " ground mat",
                center + new Vector3(0f, 0.09f, 0f), new Vector3(4.45f, 0.12f, 3.85f), shadowCanvas);

            GameObject leftRoof = CreateDecoration(PrimitiveType.Cube, label + " left sloping canvas",
                center + new Vector3(-1.05f, 1.28f, 0f), new Vector3(3.0f, 0.14f, 4.0f), canvas);
            leftRoof.transform.rotation = Quaternion.Euler(0f, 0f, 35f);
            GameObject rightRoof = CreateDecoration(PrimitiveType.Cube, label + " right sloping canvas",
                center + new Vector3(1.05f, 1.28f, 0f), new Vector3(3.0f, 0.14f, 4.0f), shadowCanvas);
            rightRoof.transform.rotation = Quaternion.Euler(0f, 0f, -35f);

            // Leave a clear entrance opening at the front of the A-frame tent.
            CreateDecoration(PrimitiveType.Cube, label + " rear canvas panel",
                center + new Vector3(0f, 0.92f, 1.9f), new Vector3(4.1f, 1.62f, 0.12f), shadowCanvas);
            CreateDecoration(PrimitiveType.Cube, label + " front left entrance flap",
                center + new Vector3(-1.55f, 0.78f, -1.9f), new Vector3(1.45f, 1.35f, 0.10f), canvas);
            CreateDecoration(PrimitiveType.Cube, label + " front right entrance flap",
                center + new Vector3(1.55f, 0.78f, -1.9f), new Vector3(1.45f, 1.35f, 0.10f), canvas);

            for (int z = -1; z <= 1; z += 2)
            {
                CreateDecoration(PrimitiveType.Cylinder, label + " ridge support",
                    center + new Vector3(0f, 1.08f, z * 1.78f),
                    new Vector3(0.075f, 1.08f, 0.075f), supportMaterial);
                for (int side = -1; side <= 1; side += 2)
                {
                    CreateDecoration(PrimitiveType.Cylinder, label + " corner stake",
                        center + new Vector3(side * 1.9f, 0.38f, z * 1.72f),
                        new Vector3(0.045f, 0.38f, 0.045f), supportMaterial);
                }
            }
        }

        private GameObject CreateIsometricOccluder(PrimitiveType type, string name, Vector3 position,
            Vector3 scale, Material material, Transform parent, float hideRadius)
        {
            GameObject item = CreatePrimitive(type, name, position, scale, material, parent);
            // The same proximity rule used for roofs also reveals rooms by hiding nearby walls.
            IsometricRoofVisibility visibility = item.AddComponent<IsometricRoofVisibility>();
            visibility.Initialize(hideRadius);
            return item;
        }

        private GameObject CreatePrimitive(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material, Transform parent)
        {
            GameObject item = GameObject.CreatePrimitive(type);
            item.name = name; item.transform.SetParent(parent);
            item.transform.position = position; item.transform.localScale = scale;
            item.GetComponent<Renderer>().sharedMaterial = material;
            return item;
        }

        private readonly System.Collections.Generic.Dictionary<Color, Material> materialCache =
            new System.Collections.Generic.Dictionary<Color, Material>();

        private Material Mat(Color color)
        {
            if (materialCache.TryGetValue(color, out Material cached))
                return cached;

            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Legacy Shaders/Diffuse");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null)
                throw new System.InvalidOperationException("Не найден совместимый Shader (Standard/Unlit). Проверь настройки графики и сборки.");
            Material material = new Material(shader);
            material.color = color;
            materialCache.Add(color, material);
            return material;
        }

        public void BeginStoryMode()
        {
            IsFreeRoam = false;
            IsGameOver = false;
            CurrentObjective = "Найдите консервы и воду (0/2).";
            if (worldRoot != null) worldRoot.gameObject.SetActive(true);
            if (Player != null)
            {
                Player.gameObject.SetActive(true);
                Player.ActivateGameplay();
            }
            Camera activeCamera = Camera.main;
            if (activeCamera == null) activeCamera = FindObjectOfType<Camera>();
            if (activeCamera != null) activeCamera.enabled = true;
            Debug.Log("[LastDays] Story session started. World=" + (worldRoot != null) + ", player=" + (Player != null) + ", camera=" + (activeCamera != null));
        }

        public void EnableFreeRoam()
        {
            IsFreeRoam = true;
            IsGameOver = false;
            if (worldRoot != null) worldRoot.gameObject.SetActive(true);
            if (Player != null) { Player.gameObject.SetActive(true); Player.ActivateGameplay(); }
            CurrentObjective = "СВОБОДНЫЙ РЕЖИМ • Исследуй Ривертон, собирай припасы и выживай.";
            hud?.SetMessage("Связь с лагерем потеряна. Теперь ты сам себе хозяин.");
        }

        public void Collect(PickupType type)
        {
            if (PlayerStats == null) return;
            switch (type)
            {
                case PickupType.Food:
                    PlayerStats.AddFoodItem();
                    hasFood = true;
                    supplies++;
                    hud?.SetMessage("Консервы убраны в рюкзак. Нажми ЕДА, чтобы поесть.");
                    break;
                case PickupType.Water:
                    PlayerStats.AddWaterItem();
                    hasWater = true;
                    supplies++;
                    hud?.SetMessage("Бутылка воды в рюкзаке. Нажми ВОДА, чтобы пить.");
                    break;
                case PickupType.Medkit:
                    PlayerStats.AddMedkitItem();
                    hud?.SetMessage("Аптечка добавлена в рюкзак.");
                    break;
                case PickupType.Ammo:
                    PlayerStats.AddAmmo();
                    hud?.SetMessage("Патроны подобраны и сохранены.");
                    break;
            }

            if (IsFreeRoam)
                CurrentObjective = "СВОБОДНЫЙ РЕЖИМ • Исследуй Ривертон, собирай припасы и выживай.";
            else if (!radioReached)
            {
                if (hasFood && hasWater)
                    CurrentObjective = "Доберитесь до радиостанции на востоке (у высокой вышки).";
                else if (hasFood)
                    CurrentObjective = "Найдите бутылку воды (1/2).";
                else if (hasWater)
                    CurrentObjective = "Найдите консервы (1/2).";
                else
                    CurrentObjective = "Найдите консервы и воду (0/2).";
            }
            SaveGame();
        }

        public void ReachRadioStation()
        {
            if (radioReached) return;
            if (!hasFood || !hasWater)
            {
                hud?.SetMessage("Для пути дальше нужны и еда, и вода.");
                return;
            }
            radioReached = true;
            CurrentObjective = "ГЛАВА 1 ЗАВЕРШЕНА • Доберитесь до школьного лагеря на севере.";
            hud?.SetMessage("Сигнал пойман. Кто-то ещё жив.");
            hud?.SetSubtitle("ИРИНА: Меня зовут Ирина. Я слышу тебя. У школы на севере собираются выжившие. Держись главной дороги и не сворачивай в лес.", 8f);
            Debug.Log("[LastDays] Story chapter 1 completed: first radio contact with Irina.");
            SaveGame();
        }

        public void ReachUndergroundEntrance()
        {
            if (!hospitalMissionReturned || undergroundMissionReturned || undergroundMissionStarted) return;
            undergroundMissionStarted = true;
            CurrentObjective = "ГЛАВА 6 • Восстановите аварийное питание и найдите ключ технического сектора.";
            hud?.SetMessage("Ты спустился в старый подземный тоннель. Впереди мигает аварийный генератор.");
            hud?.SetSubtitle("АЛЕКС: Здесь темно и сыро. Если Лена прошла этим путём, она оставила следы.", 8f);
            Debug.Log("[LastDays] Chapter 6 started: restore tunnel power and recover the technical-sector key.");
            SaveGame();
        }

        public bool RelayPowerRestored => relayPowerRestored;

        public void ReachRelayStation()
        {
            if (!busMissionCompleted || relayMissionStarted || relayMissionCompleted) return;
            relayMissionStarted = true;
            CurrentObjective = "ГЛАВА 9 • Восстановите питание радиорелейной станции.";
            hud?.SetMessage("Старая релейная станция молчит. Внутри ещё может храниться последний сигнал Лены.");
            hud?.SetSubtitle("ИРИНА: Автобус готов, но маршрут закрыт. Восстанови питание ретранслятора, выгрузи входящий сигнал и найди координаты в журнале частот.", 10f);
            Debug.Log("[LastDays] Chapter 9 started: restore relay power and recover Lena's signal coordinates.");
            SaveGame();
        }

        public void ReachFinalCheckpoint()
        {
            if (!relayMissionCompleted || finalCheckpointReached || campaignCompleted || IsFreeRoam) return;
            finalCheckpointReached = true;
            CurrentObjective = "ГЛАВА 10 • Восстановите питание северного КПП.";
            hud?.SetMessage("Северный КПП найден. Ворота обесточены, а внутри ещё кто-то подаёт сигналы.");
            hud?.SetSubtitle("МАРК: Это последний рубеж. Запусти генератор, подай сигнальную ракету и открой ворота. Мы уже близко.", 10f);
            Debug.Log("[LastDays] Chapter 10 started: restore checkpoint power and open the evacuation gate.");
            SaveGame();
        }

        public void ReachBusStation()
        {
            if (!industrialMissionCompleted || busMissionStarted || busMissionCompleted) return;
            busMissionStarted = true;
            CurrentObjective = "ГЛАВА 8 • Найдите аккумулятор автобуса.";
            hud?.SetMessage("Старый автобус Марка всё ещё на стоянке, но двигатель разобран.");
            hud?.SetSubtitle("МАРК: Без аккумулятора и двух деталей мотор не запустить. Забери их вокруг автобуса, затем найди маршрутный лист — он покажет, где нас ждёт эвакуация.", 10f);
            Debug.Log("[LastDays] Chapter 8 started: recover bus battery, engine parts and evacuation route.");
            SaveGame();
        }

        public void ReachIndustrialDepot()
        {
            if (!undergroundMissionReturned || industrialMissionStarted || industrialMissionCompleted) return;
            industrialMissionStarted = true;
            CurrentObjective = "ГЛАВА 7 • Отключите аварийную сирену на топливном складе.";
            hud?.SetMessage("На складе воет аварийная сирена. Звук уже собирает заражённых.");
            hud?.SetSubtitle("ИРИНА: Пульт сирены должен быть у западной стены. Отключи её, а затем забери три канистры и журнал диспетчерской.", 10f);
            Debug.Log("[LastDays] Chapter 7 started: silence the depot alarm and recover fuel.");
            SaveGame();
        }

        public void ReachSchoolCamp()
        {
            if (!schoolCampReached)
            {
                if (!SchoolCampUnlocked) return;
                schoolCampReached = true;
                CurrentObjective = "ГЛАВА 2 • Найдите 2 ящика с материалами для ремонта ворот (0/2).";
                hud?.SetMessage("Ты добрался до лагеря. Марк просит укрепить ворота и найти Сашу.");
                hud?.SetSubtitle("МАРК: Саша ушёл за школьный корпус и не вернулся. Сначала укрепим ворота: найди два ящика с материалами. Потом проверим его следы.", 10f);
                Debug.Log("[LastDays] Chapter 2 started: collect two gate-repair supply crates.");
                SaveGame();
                return;
            }

            if (sashaClueFound && !campReturned)
            {
                campReturned = true;
                CurrentObjective = "ГЛАВА 3 • Отправляйтесь в аптеку за медикаментами для лагеря.";
                hud?.SetMessage("Марк узнаёт рюкзак Саши. Ирина просит срочно найти лекарства.");
                hud?.SetSubtitle("МАРК: Мы найдём Сашу. Но сначала помоги раненым — в аптеке к западу от школы ещё могут быть лекарства.", 9f);
                Debug.Log("[LastDays] Chapter 2 completed; chapter 3 pharmacy mission unlocked.");
                SaveGame();
                return;
            }

            if (campReturned && pharmacySupplyFound && lenaNoteFound && !pharmacyReturned)
            {
                pharmacyReturned = true;
                CurrentObjective = "ГЛАВА 4 • Доберитесь до красной зоны и найдите инструменты.";
                hud?.SetMessage("Лекарства доставлены. Марк отмечает опасный участок у больницы.");
                hud?.SetSubtitle("МАРК: Дорога к больнице завалена. Найди аварийные инструменты и служебную карту. Не поднимай лишний шум.", 9f);
                Debug.Log("[LastDays] Chapter 3 completed; chapter 4 red-zone mission unlocked.");
                SaveGame();
                return;
            }

            if (pharmacyReturned && !redZoneSecured && redZoneToolsFound >= 2 && hospitalAccessCardFound)
            {
                redZoneSecured = true;
                CurrentObjective = "ГЛАВА 5 • Войдите в больницу и найдите журнал закрытого крыла.";
                hud?.SetMessage("Красная зона пройдена. Ключ-карта открывает служебную дверь больницы.");
                hud?.SetSubtitle("ИРИНА: Карта должна подойти к боковому входу. Внутри ищи журнал закрытого отделения.", 8f);
                Debug.Log("[LastDays] Chapter 4 completed; hospital staff entrance unlocked.");
                SaveGame();
                return;
            }

            if (redZoneSecured && hospitalRecordsFound && lenaTraceFound && !hospitalMissionReturned)
            {
                hospitalMissionReturned = true;
                CurrentObjective = "ГЛАВА 6 • Найдите вход в старый подземный тоннель.";
                hud?.SetMessage("Данные больницы сохранены. Запись Лены указывает на подземный тоннель.");
                hud?.SetSubtitle("МАРК: Это уже не просто эвакуация. Найдём тоннель и попробуем выйти на связь с Леной.", 8f);
                Debug.Log("[LastDays] Chapter 5 completed; underground route discovered.");
                SaveGame();
            }
            if (hospitalMissionReturned && undergroundMissionStarted && undergroundPowerRestored &&
                undergroundAccessCardFound && undergroundLenaRecordingFound && !undergroundMissionReturned)
            {
                undergroundMissionReturned = true;
                CurrentObjective = "ГЛАВА 7 • Найдите склад топлива в промышленном районе.";
                hud?.SetMessage("Запись Лены сохранена. Ирина отмечает на карте промышленный район.");
                hud?.SetSubtitle("ИРИНА: Сигнал Лены указывает на старый диспетчерский узел. Но сначала нам понадобится топливо, чтобы добраться туда.", 9f);
                Debug.Log("[LastDays] Chapter 6 completed; industrial district route unlocked.");
                SaveGame();
                return;
            }

            if (undergroundMissionReturned && industrialMissionStarted && industrialAlarmDisabled &&
                industrialFuelCanistersFound >= 3 && industrialDispatchNoteFound && !industrialMissionCompleted)
            {
                industrialMissionCompleted = true;
                CurrentObjective = "ГЛАВА 8 • Найдите автобус Марка у старой автостанции.";
                hud?.SetMessage("Топливо найдено, сирена выключена. Маршрут к старой автостанции отмечен.");
                hud?.SetSubtitle("МАРК: Отличная работа. Теперь у нас есть шанс завести автобус. Возвращайся — обсудим маршрут.", 9f);
                Debug.Log("[LastDays] Chapter 7 completed; bus route unlocked.");
                SaveGame();
                return;
            }

            if (industrialMissionCompleted && busMissionStarted && busBatteryFound &&
                busEnginePartsFound >= 2 && busRouteMapFound && !busMissionCompleted)
            {
                busMissionCompleted = true;
                CurrentObjective = "ГЛАВА 9 • Найдите старую радиорелейную станцию.";
                hud?.SetMessage("Автобус снова на ходу. Марк готовит выживших к выезду.");
                hud?.SetSubtitle("МАРК: Ирина поймала повторяющийся сигнал Лены. Найди старую релейную станцию к востоку от школы и выясни, откуда он идёт.", 10f);
                Debug.Log("[LastDays] Chapter 8 completed; relay station route unlocked.");
                SaveGame();
                return;
            }

            if (busMissionCompleted && relayMissionStarted && relayPowerRestored &&
                relaySignalRecovered && relayCoordinatesFound && !relayMissionCompleted)
            {
                relayMissionCompleted = true;
                CurrentObjective = "ГЛАВА 10 • Вернитесь к северному КПП и подготовьте эвакуацию.";
                hud?.SetMessage("Координаты Лены найдены. Марк отмечает северный КПП как точку сбора.");
                hud?.SetSubtitle("ЛЕНА: Алекс, я на северном маршруте. Не запускайте автобус, пока не увидите сигнальную ракету.", 10f);
                Debug.Log("[LastDays] Chapter 9 completed; final checkpoint route unlocked.");
                SaveGame();
                return;
            }

        }

        public bool CanSearchCampObjective(string missionKey)
        {
            if (!schoolCampReached || string.IsNullOrEmpty(missionKey)) return false;
            if (relayMissionCompleted)
            {
                if (!finalCheckpointReached || campaignCompleted) return false;
                if (missionKey == "final_generator_fuse") return !finalGeneratorRestored;
                if (missionKey == "final_signal_flare") return finalGeneratorRestored && !finalSignalFired;
                if (missionKey == "final_gate_control") return finalSignalFired && !finalGateOpened;
                return false;
            }
            if (missionKey == "camp_gate_part") return !campReturned && campGatePartsFound < 2;
            if (missionKey == "sasha_backpack") return !campReturned && campGatePartsFound >= 2 && !sashaClueFound;
            if (missionKey == "pharmacy_supply") return campReturned && !pharmacyReturned && !pharmacySupplyFound;
            if (missionKey == "lena_note") return campReturned && !pharmacyReturned && pharmacySupplyFound && !lenaNoteFound;
            if (missionKey == "red_zone_tool") return pharmacyReturned && !redZoneSecured && redZoneToolsFound < 2;
            if (missionKey == "hospital_access_card") return pharmacyReturned && !redZoneSecured && redZoneToolsFound >= 2 && !hospitalAccessCardFound;
            if (missionKey == "hospital_records") return redZoneSecured && hospitalAccessCardFound && !hospitalRecordsFound;
            if (missionKey == "lena_trace") return redZoneSecured && hospitalAccessCardFound && hospitalRecordsFound && !lenaTraceFound;
            if (missionKey == "underground_fuse") return hospitalMissionReturned && undergroundMissionStarted && !undergroundPowerRestored;
            if (missionKey == "underground_access_card") return hospitalMissionReturned && undergroundMissionStarted && undergroundPowerRestored && !undergroundAccessCardFound;
            if (missionKey == "underground_lena_recording") return hospitalMissionReturned && undergroundMissionStarted &&
                undergroundPowerRestored && undergroundAccessCardFound && !undergroundLenaRecordingFound;
            if (missionKey == "industrial_alarm_panel") return undergroundMissionReturned && industrialMissionStarted && !industrialAlarmDisabled;
            if (missionKey == "industrial_fuel_canister") return undergroundMissionReturned && industrialMissionStarted &&
                industrialAlarmDisabled && industrialFuelCanistersFound < 3;
            if (missionKey == "industrial_dispatch_log") return undergroundMissionReturned && industrialMissionStarted &&
                industrialAlarmDisabled && industrialFuelCanistersFound >= 3 && !industrialDispatchNoteFound;
            if (missionKey == "bus_battery") return industrialMissionCompleted && busMissionStarted && !busBatteryFound;
            if (missionKey == "bus_engine_part") return industrialMissionCompleted && busMissionStarted &&
                busBatteryFound && busEnginePartsFound < 2;
            if (missionKey == "bus_route_map") return industrialMissionCompleted && busMissionStarted &&
                busBatteryFound && busEnginePartsFound >= 2 && !busRouteMapFound;
            if (missionKey == "relay_power_switch") return busMissionCompleted && relayMissionStarted && !relayPowerRestored;
            if (missionKey == "relay_signal_buffer") return busMissionCompleted && relayMissionStarted &&
                relayPowerRestored && !relaySignalRecovered;
            if (missionKey == "relay_frequency_log") return busMissionCompleted && relayMissionStarted &&
                relayPowerRestored && relaySignalRecovered && !relayCoordinatesFound;
            return false;
        }

        public bool TryGetCampObjectiveTarget(out Vector3 target, out string label)
        {
            target = Vector3.zero;
            label = "";
            if (!schoolCampReached || campaignCompleted) return false;

            if (!campReturned)
            {
                if (campGatePartsFound < 2)
                {
                    string westKey = "LastDays.WorldSearch." + Mathf.RoundToInt(-12.2f) + "." + Mathf.RoundToInt(49.5f);
                    string eastKey = "LastDays.WorldSearch." + Mathf.RoundToInt(12.2f) + "." + Mathf.RoundToInt(49.5f);
                    if (PlayerPrefs.GetInt(westKey, 0) == 0)
                        target = new Vector3(-12.2f, 0.55f, 49.5f);
                    else if (PlayerPrefs.GetInt(eastKey, 0) == 0)
                        target = new Vector3(12.2f, 0.55f, 49.5f);
                    else
                        return false;
                    label = "МАТЕРИАЛЫ ДЛЯ ВОРОТ";
                    return true;
                }
                if (!sashaClueFound)
                {
                    target = new Vector3(0f, 0.55f, 68f);
                    label = "РЮКЗАК САШИ";
                    return true;
                }
                target = SchoolCampPosition;
                label = "ВЕРНИТЕСЬ К МАРКУ";
                return true;
            }

            if (!pharmacyReturned)
            {
                if (!pharmacySupplyFound)
                {
                    target = new Vector3(-45f, 0.55f, 47.5f);
                    label = "МЕДИКАМЕНТЫ В АПТЕКЕ";
                    return true;
                }
                if (!lenaNoteFound)
                {
                    target = new Vector3(-42f, 0.55f, 53f);
                    label = "ЗАПИСКА ЛЕНЫ";
                    return true;
                }
                target = SchoolCampPosition;
                label = "ВЕРНИТЕСЬ В ЛАГЕРЬ";
                return true;
            }

            if (!redZoneSecured)
            {
                if (redZoneToolsFound < 2)
                {
                    string westKey = "LastDays.WorldSearch." + Mathf.RoundToInt(-65f) + "." + Mathf.RoundToInt(-44f);
                    string eastKey = "LastDays.WorldSearch." + Mathf.RoundToInt(-44f) + "." + Mathf.RoundToInt(-40f);
                    if (PlayerPrefs.GetInt(westKey, 0) == 0)
                        target = new Vector3(-65f, 0.55f, -44f);
                    else if (PlayerPrefs.GetInt(eastKey, 0) == 0)
                        target = new Vector3(-44f, 0.55f, -40f);
                    else
                        return false;
                    label = "ИНСТРУМЕНТЫ В КРАСНОЙ ЗОНЕ";
                    return true;
                }
                if (!hospitalAccessCardFound)
                {
                    target = new Vector3(-49f, 0.55f, -26f);
                    label = "КЛЮЧ-КАРТА ПЕРСОНАЛА";
                    return true;
                }
                target = SchoolCampPosition;
                label = "ВЕРНИТЕСЬ В ЛАГЕРЬ";
                return true;
            }

            if (!hospitalRecordsFound)
            {
                target = new Vector3(-55f, 0.55f, -37.5f);
                label = "ЖУРНАЛ ЗАКРЫТОГО КРЫЛА";
                return true;
            }
            if (!lenaTraceFound)
            {
                target = new Vector3(-57f, 0.55f, -30.8f);
                label = "СЛЕДЫ ЛЕНЫ";
                return true;
            }
            if (!hospitalMissionReturned)
            {
                target = SchoolCampPosition;
                label = "ВЕРНИТЕСЬ В ЛАГЕРЬ";
                return true;
            }
            if (!undergroundMissionStarted)
            {
                target = UndergroundEntrancePosition;
                label = "ВХОД В ПОДЗЕМНЫЙ ТОННЕЛЬ";
                return true;
            }
            if (!undergroundPowerRestored)
            {
                target = new Vector3(-59.2f, 0.55f, -58.2f);
                label = "БЛОК АВАРИЙНОГО ПИТАНИЯ";
                return true;
            }
            if (!undergroundAccessCardFound)
            {
                target = new Vector3(-50.8f, 0.55f, -58.2f);
                label = "КЛЮЧ ТЕХНИЧЕСКОГО СЕКТОРА";
                return true;
            }
            if (!undergroundLenaRecordingFound)
            {
                target = new Vector3(-55f, 0.55f, -67f);
                label = "ЗАПИСЬ ЛЕНЫ";
                return true;
            }
            if (!undergroundMissionReturned)
            {
                target = SchoolCampPosition;
                label = "ВЕРНИТЕСЬ В ЛАГЕРЬ";
                return true;
            }
            if (!industrialMissionStarted)
            {
                target = IndustrialDepotEntrancePosition;
                label = "ВХОД НА ТОПЛИВНЫЙ СКЛАД";
                return true;
            }
            if (!industrialAlarmDisabled)
            {
                target = new Vector3(42f, 0.55f, -54f);
                label = "ОТКЛЮЧИТЕ СИРЕНУ";
                return true;
            }
            if (industrialFuelCanistersFound < 3)
            {
                Vector3[] canisterPositions =
                {
                    new Vector3(46f, 0.55f, -48f),
                    new Vector3(50f, 0.55f, -48f),
                    new Vector3(54f, 0.55f, -52f)
                };
                for (int i = 0; i < canisterPositions.Length; i++)
                {
                    string key = "LastDays.WorldSearch." +
                        Mathf.RoundToInt(canisterPositions[i].x) + "." +
                        Mathf.RoundToInt(canisterPositions[i].z);
                    if (PlayerPrefs.GetInt(key, 0) == 0)
                    {
                        target = canisterPositions[i];
                        label = "КАНИСТРЫ ТОПЛИВА (" + industrialFuelCanistersFound + "/3)";
                        return true;
                    }
                }
                return false;
            }
            if (!industrialDispatchNoteFound)
            {
                target = new Vector3(55f, 0.55f, -56f);
                label = "ЖУРНАЛ ДИСПЕТЧЕРСКОЙ";
                return true;
            }
            if (!industrialMissionCompleted)
            {
                target = SchoolCampPosition;
                label = "ВЕРНИТЕСЬ В ЛАГЕРЬ С ТОПЛИВОМ";
                return true;
            }
            if (!busMissionStarted)
            {
                target = BusStationPosition;
                label = "СТАРАЯ АВТОСТАНЦИЯ • АВТОБУС МАРКА";
                return true;
            }
            if (!busBatteryFound)
            {
                target = new Vector3(44f, 0.55f, 65f);
                label = "АККУМУЛЯТОР АВТОБУСА";
                return true;
            }
            if (busEnginePartsFound < 2)
            {
                Vector3[] enginePartPositions =
                {
                    new Vector3(54f, 0.55f, 63f),
                    new Vector3(54f, 0.55f, 70f)
                };
                for (int i = 0; i < enginePartPositions.Length; i++)
                {
                    string key = "LastDays.WorldSearch." +
                        Mathf.RoundToInt(enginePartPositions[i].x) + "." +
                        Mathf.RoundToInt(enginePartPositions[i].z);
                    if (PlayerPrefs.GetInt(key, 0) == 0)
                    {
                        target = enginePartPositions[i];
                        label = "ДЕТАЛИ ДВИГАТЕЛЯ (" + busEnginePartsFound + "/2)";
                        return true;
                    }
                }
                return false;
            }
            if (!busRouteMapFound)
            {
                target = new Vector3(44f, 0.55f, 71f);
                label = "МАРШРУТНЫЙ ЛИСТ ЭВАКУАЦИИ";
                return true;
            }
            if (!busMissionCompleted)
            {
                target = SchoolCampPosition;
                label = "ВЕРНИТЕСЬ К МАРКУ • АВТОБУС ГОТОВ";
                return true;
            }
            if (!relayMissionStarted)
            {
                target = RelayStationPosition;
                label = "СТАРАЯ РАДИОРЕЛЕЙНАЯ СТАНЦИЯ";
                return true;
            }
            if (!relayPowerRestored)
            {
                target = new Vector3(44f, 0.55f, -15f);
                label = "РУБИЛЬНИК ПИТАНИЯ РЕТРАНСЛЯТОРА";
                return true;
            }
            if (!relaySignalRecovered)
            {
                target = new Vector3(54f, 0.55f, -11f);
                label = "БУФЕР ВХОДЯЩЕГО СИГНАЛА";
                return true;
            }
            if (!relayCoordinatesFound)
            {
                target = new Vector3(52f, 0.55f, -6f);
                label = "ЖУРНАЛ ЧАСТОТ И КООРДИНАТ";
                return true;
            }
            if (!relayMissionCompleted)
            {
                target = SchoolCampPosition;
                label = "ВЕРНИТЕСЬ К МАРКУ С КООРДИНАТАМИ ЛЕНЫ";
                return true;
            }
            if (!finalCheckpointReached)
            {
                target = FinalCheckpointPosition;
                label = "СЕВЕРНЫЙ КПП • ТОЧКА ЭВАКУАЦИИ";
                return true;
            }
            if (!finalGeneratorRestored)
            {
                target = new Vector3(-8f, 0.55f, 85f);
                label = "ПРЕДОХРАНИТЕЛЬ ГЕНЕРАТОРА КПП";
                return true;
            }
            if (!finalSignalFired)
            {
                target = new Vector3(8f, 0.55f, 85f);
                label = "СИГНАЛЬНАЯ РАКЕТА";
                return true;
            }
            if (!finalGateOpened)
            {
                target = new Vector3(0f, 0.55f, 78f);
                label = "ПУЛЬТ ВЪЕЗДНЫХ ВОРОТ";
                return true;
            }
            return false;
        }

        public void CompleteCampObjective(string missionKey)
        {
            if (!CanSearchCampObjective(missionKey)) return;
            if (missionKey == "camp_gate_part")
            {
                campGatePartsFound = Mathf.Clamp(campGatePartsFound + 1, 0, 2);
                if (campGatePartsFound < 2)
                {
                    CurrentObjective = "ГЛАВА 2 • Найдите ящик с материалами для ворот (" + campGatePartsFound + "/2).";
                    hud?.SetMessage("Материалы найдены. Остался ещё один ящик.");
                }
                else
                {
                    CurrentObjective = "ГЛАВА 2 • Ищите рюкзак Саши за школьным корпусом.";
                    hud?.SetMessage("Марк укрепил ворота. Теперь ищите следы Саши за школой.");
                    hud?.SetSubtitle("ИРИНА: За задней стеной школы мы нашли свежие следы. Проверь старый рюкзак у забора.", 7f);
                }
            }
            else if (missionKey == "sasha_backpack")
            {
                sashaClueFound = true;
                CurrentObjective = "ГЛАВА 2 • Вернитесь к Марку у ворот лагеря.";
                hud?.SetMessage("В рюкзаке нашлась записка Саши. Отнеси её Марку.");
                hud?.SetSubtitle("ЗАПИСКА САШИ: Я спрятался в старом корпусе. Не идите через главный вход — там заражённые.", 8f);
            }
            else if (missionKey == "pharmacy_supply")
            {
                pharmacySupplyFound = true;
                PlayerStats?.AddMedkitItem();
                CurrentObjective = "ГЛАВА 3 • Найдите в аптеке записку Лены.";
                hud?.SetMessage("Медикаменты найдены. В шкафу лежит записка, подписанная Леной.");
                hud?.SetSubtitle("АЛЕКС: Этот почерк... Лена была здесь. Нужно прочитать записку.", 7f);
            }
            else if (missionKey == "lena_note")
            {
                lenaNoteFound = true;
                CurrentObjective = "ГЛАВА 3 • Вернитесь в школьный лагерь и покажите записку Марку.";
                hud?.SetMessage("Записка Лены указывает на закрытое крыло больницы.");
                hud?.SetSubtitle("ЛЕНА: Если кто-то найдёт это — ищите меня в закрытом крыле. Ветров скрывает правду.", 9f);
            }
            else if (missionKey == "red_zone_tool")
            {
                redZoneToolsFound = Mathf.Clamp(redZoneToolsFound + 1, 0, 2);
                CurrentObjective = redZoneToolsFound < 2
                    ? "ГЛАВА 4 • Найдите второй ящик с аварийным инструментом (" + redZoneToolsFound + "/2)."
                    : "ГЛАВА 4 • Найдите ключ-карту персонала у разбитой машины.";
                hud?.SetMessage(redZoneToolsFound < 2
                    ? "Инструменты найдены. Красная зона ещё не расчищена."
                    : "Инструменты собраны. Теперь ищите пропуск в больницу.");
            }
            else if (missionKey == "hospital_access_card")
            {
                hospitalAccessCardFound = true;
                CurrentObjective = "ГЛАВА 4 • Вернитесь в лагерь. Ключ-карта откроет служебную дверь больницы.";
                hud?.SetMessage("Ключ-карта найдена. Служебная дверь больницы разблокирована.");
                hud?.SetSubtitle("АЛЕКС: Пропуск ещё действует. Теперь можно попасть внутрь, но сначала нужно предупредить Марка.", 7f);
            }
            else if (missionKey == "hospital_records")
            {
                hospitalRecordsFound = true;
                CurrentObjective = "ГЛАВА 5 • Проверьте рацию и следы Лены в закрытом крыле.";
                hud?.SetMessage("В журнале есть записи о первых заражённых и подпись Ветрова.");
                hud?.SetSubtitle("АЛЕКС: Они знали об инфекции заранее... Лена оставила здесь ещё что-то.", 8f);
            }
            else if (missionKey == "lena_trace")
            {
                lenaTraceFound = true;
                CurrentObjective = "ГЛАВА 5 • Вернитесь в лагерь с доказательствами.";
                hud?.SetMessage("В рации осталась запись Лены с координатами подземного перехода.");
                hud?.SetSubtitle("ЛЕНА: Алекс, если ты это слышишь — я ушла через технический тоннель. Ищи вход под старым корпусом.", 9f);
            }
            else if (missionKey == "underground_fuse")
            {
                undergroundPowerRestored = true;
                CurrentObjective = "ГЛАВА 6 • Найдите ключ технического сектора у двери генераторной.";
                hud?.SetMessage("Аварийное питание восстановлено. Система доступа снова работает.");
                hud?.SetSubtitle("АЛЕКС: Свет вернулся. Теперь можно запитать магнитный замок технической двери.", 7f);
            }
            else if (missionKey == "underground_access_card")
            {
                undergroundAccessCardFound = true;
                CurrentObjective = "ГЛАВА 6 • Пройдите через открывшуюся дверь и найдите запись Лены.";
                hud?.SetMessage("Ключ технического сектора найден. Внутренний замок разблокирован.");
            }
            else if (missionKey == "underground_lena_recording")
            {
                undergroundLenaRecordingFound = true;
                CurrentObjective = "ГЛАВА 6 • Вернитесь в лагерь и передайте запись Марку.";
                hud?.SetMessage("Ты нашёл последнюю запись Лены. На ней слышны координаты эвакуационного тоннеля.");
                hud?.SetSubtitle("ЛЕНА: Алекс, я прошла глубже в тоннель. Не доверяй Ветрову. Ищи старый диспетчерский узел.", 10f);
            }
            else if (missionKey == "industrial_alarm_panel")
            {
                industrialAlarmDisabled = true;
                CurrentObjective = "ГЛАВА 7 • Найдите три канистры топлива (0/3).";
                hud?.SetMessage("Сирена отключена. Заражённые больше не стягиваются к складу.");
                hud?.SetSubtitle("АЛЕКС: Теперь можно обыскать склад, не поднимая новый шум.", 7f);
            }
            else if (missionKey == "industrial_fuel_canister")
            {
                industrialFuelCanistersFound = Mathf.Clamp(industrialFuelCanistersFound + 1, 0, 3);
                CurrentObjective = industrialFuelCanistersFound < 3
                    ? "ГЛАВА 7 • Найдите канистры топлива (" + industrialFuelCanistersFound + "/3)."
                    : "ГЛАВА 7 • Найдите журнал диспетчерской.";
                hud?.SetMessage("Канистра топлива добавлена к запасам (" + industrialFuelCanistersFound + "/3).");
            }
            else if (missionKey == "industrial_dispatch_log")
            {
                industrialDispatchNoteFound = true;
                CurrentObjective = "ГЛАВА 7 • Вернитесь в школьный лагерь с топливом и журналом.";
                hud?.SetMessage("Журнал диспетчерской найден. В нём указан маршрут к старой автостанции.");
                hud?.SetSubtitle("АЛЕКС: Теперь понятно, куда направлялся автобус. Нужно показать журнал Марку.", 8f);
            }
            else if (missionKey == "bus_battery")
            {
                busBatteryFound = true;
                CurrentObjective = "ГЛАВА 8 • Найдите две детали двигателя (0/2).";
                hud?.SetMessage("Аккумулятор автобуса найден. Осталось восстановить двигатель.");
            }
            else if (missionKey == "bus_engine_part")
            {
                busEnginePartsFound = Mathf.Clamp(busEnginePartsFound + 1, 0, 2);
                CurrentObjective = busEnginePartsFound < 2
                    ? "ГЛАВА 8 • Найдите детали двигателя (" + busEnginePartsFound + "/2)."
                    : "ГЛАВА 8 • Найдите маршрутный лист эвакуации.";
                hud?.SetMessage("Деталь двигателя найдена (" + busEnginePartsFound + "/2).");
            }
            else if (missionKey == "bus_route_map")
            {
                busRouteMapFound = true;
                CurrentObjective = "ГЛАВА 8 • Вернитесь в школьный лагерь и сообщите Марку.";
                hud?.SetMessage("Маршрутный лист найден. В нём отмечен путь к северному КПП.");
                hud?.SetSubtitle("АЛЕКС: Автобус можно завести. Теперь нужно собрать людей и показать Марку маршрут.", 8f);
            }
            else if (missionKey == "relay_power_switch")
            {
                relayPowerRestored = true;
                CurrentObjective = "ГЛАВА 9 • Выгрузите входящий сигнал из буфера.";
                hud?.SetMessage("Питание релейной станции восстановлено. Приёмник снова работает.");
                hud?.SetSubtitle("АЛЕКС: Есть питание. Проверю очередь входящих сообщений.", 7f);
            }
            else if (missionKey == "relay_signal_buffer")
            {
                relaySignalRecovered = true;
                CurrentObjective = "ГЛАВА 9 • Найдите журнал частот и координат.";
                hud?.SetMessage("Сигнал Лены восстановлен, но координаты зашифрованы в журнале частот.");
                hud?.SetSubtitle("ЛЕНА: ...северный маршрут... маяк у КПП... Алекс, не верь старым эвакуационным указателям.", 9f);
            }
            else if (missionKey == "final_generator_fuse")
            {
                finalGeneratorRestored = true;
                CurrentObjective = "ГЛАВА 10 • Найдите сигнальную ракету на КПП.";
                hud?.SetMessage("Генератор запущен. На вышке загорелся аварийный маяк.");
                hud?.SetSubtitle("АЛЕКС: Питание вернулось. Теперь нужно дать Лене понять, что мы добрались.", 8f);
            }
            else if (missionKey == "final_signal_flare")
            {
                finalSignalFired = true;
                EmitNoise(new Vector3(0f, 1f, 86f), 65f, 8f);
                CurrentObjective = "ГЛАВА 10 • Откройте въездные ворота северного КПП.";
                hud?.SetMessage("Сигнальная ракета поднялась над КПП. Из-за ворот ответили тремя вспышками.");
                hud?.SetSubtitle("ЛЕНА ПО РАЦИИ: Я вижу огонь! Мы у северного ограждения. Открывайте ворота!", 9f);
            }
            else if (missionKey == "final_gate_control")
            {
                finalGateOpened = true;
                campaignCompleted = true;
                CurrentObjective = "КАМПАНИЯ ЗАВЕРШЕНА • Выжившие добрались до безопасной зоны.";
                hud?.SetMessage("Ворота открыты. Лена и остальные выжившие добрались до КПП.");
                hud?.SetSubtitle("ЛЕНА: Алекс... Ты всё-таки нашёл меня. Теперь мы можем начать всё заново.", 12f);
                Debug.Log("[LastDays] Main campaign completed at the northern checkpoint.");
            }
            else if (missionKey == "relay_frequency_log")
            {
                relayCoordinatesFound = true;
                CurrentObjective = "ГЛАВА 9 • Вернитесь в школьный лагерь с координатами Лены.";
                hud?.SetMessage("Координаты сигнального маяка найдены.");
                hud?.SetSubtitle("АЛЕКС: Теперь у нас есть точное направление. Нужно показать координаты Марку.", 8f);
            }
            SaveGame();
        }

        public void OnZombieKilled(int infectedId)
        {
            kills++;
            if (infectedId >= 0)
                PlayerPrefs.SetInt("LastDays.KilledZombie." + infectedId, 1);
            PlayerPrefs.Save();
            hud?.SetMessage("Заражённый устранён.");
            SaveGame();
        }

        public void OnZombieKilled() { OnZombieKilled(-1); }
    }

    /// <summary>
    /// Hides a building roof only while the survivor is close enough to be
    /// inside that building, keeping the player and nearby infected readable
    /// from the isometric camera without removing roofs across the whole town.
    /// </summary>
    public sealed class UndergroundEntranceTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                GameBootstrap.Instance?.ReachUndergroundEntrance();
        }

        private void OnTriggerStay(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                GameBootstrap.Instance?.ReachUndergroundEntrance();
        }
    }

    public sealed class RelayStationTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                GameBootstrap.Instance?.ReachRelayStation();
        }

        private void OnTriggerStay(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                GameBootstrap.Instance?.ReachRelayStation();
        }
    }

    public sealed class RelayPowerLight : MonoBehaviour
    {
        private Light targetLight;
        private bool lastPowerState;

        public void Initialize(Light source)
        {
            targetLight = source;
            ApplyPowerState();
        }

        private void Update()
        {
            if (targetLight == null || GameBootstrap.Instance == null) return;
            bool powered = GameBootstrap.Instance.RelayPowerRestored;
            if (powered != lastPowerState) ApplyPowerState();
        }

        private void ApplyPowerState()
        {
            if (targetLight == null) return;
            lastPowerState = GameBootstrap.Instance != null && GameBootstrap.Instance.RelayPowerRestored;
            targetLight.enabled = lastPowerState;
        }
    }

    public sealed class BusStationTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                GameBootstrap.Instance?.ReachBusStation();
        }

        private void OnTriggerStay(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                GameBootstrap.Instance?.ReachBusStation();
        }
    }

    public sealed class IndustrialDepotEntranceTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                GameBootstrap.Instance?.ReachIndustrialDepot();
        }

        private void OnTriggerStay(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                GameBootstrap.Instance?.ReachIndustrialDepot();
        }
    }

    public sealed class IndustrialAlarmEmitter : MonoBehaviour
    {
        private float nextPulseTime;

        private void Update()
        {
            GameBootstrap game = GameBootstrap.Instance;
            if (game == null || !game.IndustrialAlarmActive) return;
            if (Time.time < nextPulseTime) return;

            nextPulseTime = Time.time + 1.25f;
            game.EmitNoise(transform.position, 34f, 1.4f);
        }
    }

    public sealed class UndergroundPowerLight : MonoBehaviour
    {
        private Light targetLight;
        private bool lastPowerState;

        public void Initialize(Light source)
        {
            targetLight = source;
            ApplyPowerState();
        }

        private void Update()
        {
            if (targetLight == null || GameBootstrap.Instance == null) return;
            bool powered = GameBootstrap.Instance.UndergroundPowerRestored;
            if (powered != lastPowerState) ApplyPowerState();
        }

        private void ApplyPowerState()
        {
            if (targetLight == null) return;
            lastPowerState = GameBootstrap.Instance != null && GameBootstrap.Instance.UndergroundPowerRestored;
            targetLight.enabled = lastPowerState;
        }
    }

    public sealed class UndergroundAccessDoor : MonoBehaviour
    {
        private Transform movingDoor;
        private Quaternion closedRotation;
        private Quaternion openRotation;
        private bool initialized;

        public void Initialize(Transform door)
        {
            movingDoor = door;
            if (movingDoor == null) return;
            closedRotation = movingDoor.localRotation;
            openRotation = closedRotation * Quaternion.Euler(0f, 92f, 0f);
            initialized = true;
        }

        private void Update()
        {
            if (!initialized || movingDoor == null) return;
            GameBootstrap game = GameBootstrap.Instance;
            bool unlocked = game != null && game.UndergroundAccessUnlocked;
            Quaternion target = unlocked ? openRotation : closedRotation;
            movingDoor.localRotation = Quaternion.Slerp(
                movingDoor.localRotation, target, 1f - Mathf.Exp(-3.2f * Time.deltaTime));
        }
    }

    public sealed class HospitalAccessDoor : MonoBehaviour
    {
        private Transform movingDoor;
        private Quaternion closedRotation;
        private Quaternion openRotation;
        private bool initialized;

        public void Initialize(Transform door)
        {
            movingDoor = door;
            if (movingDoor == null) return;
            closedRotation = movingDoor.localRotation;
            openRotation = closedRotation * Quaternion.Euler(0f, 96f, 0f);
            initialized = true;
        }

        private void Update()
        {
            if (!initialized || movingDoor == null) return;
            GameBootstrap game = GameBootstrap.Instance;
            bool unlocked = game != null && game.HospitalAccessCardFound;
            Quaternion target = unlocked ? openRotation : closedRotation;
            movingDoor.localRotation = Quaternion.Slerp(
                movingDoor.localRotation, target, 1f - Mathf.Exp(-4f * Time.deltaTime));
        }
    }

    public sealed class IsometricRoofVisibility : MonoBehaviour
    {
        private const float VisibilityRefreshInterval = 0.10f;
        private Renderer roofRenderer;
        private float hideRadius = 8.5f;
        private float nextVisibilityCheckAt;

        public void Initialize(float radius)
        {
            hideRadius = Mathf.Max(1f, radius);
            roofRenderer = GetComponent<Renderer>();
            nextVisibilityCheckAt = 0f;
        }

        private void Update()
        {
            // These checks run for many roof and wall pieces. A 10 Hz refresh is
            // visually responsive while avoiding repeated lookups every frame.
            if (Time.time < nextVisibilityCheckAt) return;
            nextVisibilityCheckAt = Time.time + VisibilityRefreshInterval;

            if (roofRenderer == null) roofRenderer = GetComponent<Renderer>();
            if (roofRenderer == null) return;

            GameBootstrap game = GameBootstrap.Instance;
            PlayerController player = game != null ? game.Player : null;
            bool shouldHide = false;
            if (player != null && player.IsIsometric && player.gameObject.activeInHierarchy)
            {
                Vector3 delta = player.transform.position - transform.position;
                delta.y = 0f;
                shouldHide = delta.sqrMagnitude <= hideRadius * hideRadius;
            }

            bool shouldBeVisible = !shouldHide;
            if (roofRenderer.enabled != shouldBeVisible)
                roofRenderer.enabled = shouldBeVisible;
        }
    }
}
