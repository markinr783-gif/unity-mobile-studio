using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BadThefAuto
{
    public sealed class GameWorld : MonoBehaviour
    {
        private Material snow, asphalt, concrete, brick, dark, glass, steel, wood;
        private Material michaelJacket, trevorJacket, bradJacket, pants, skin, hair, money, red, amber, pineDark, pineLight;
        private Material eyeWhite, eyeIris, eyePupil, facialHair, shirtFabric, jacketTrim, gloveLeather;
        private Material bradHair, bradPants, bradHoodie, bradJacketTrim;
        private Transform player, brad, trevor, vaultDoor, detonator, getawayCar;
        private Transform[] bags;
        private int collectedBagMask;
        private FollowCamera cameraRig;
        private Text objectiveText, dialogueText;
        private bool explosionPlayed;
        private Transform objectiveMarker, objectiveTarget, bankExitTarget, escapeRoadTarget;

        public Transform Player => player;
        public Transform Brad => brad;
        public Transform Trevor => trevor;
        public Transform Detonator => detonator;
        public Transform GetawayCar => getawayCar;
        public int CollectedCashBagMask => collectedBagMask;
        public Transform BankExitTarget => bankExitTarget;
        public Transform EscapeRoadTarget => escapeRoadTarget;

        public void SetObjectiveTarget(Transform target)
        {
            objectiveTarget = target;
            if (objectiveMarker != null)
                objectiveMarker.gameObject.SetActive(target != null);
        }

        private void Update()
        {
            if (objectiveMarker == null || objectiveTarget == null) return;
            float bob = Mathf.Sin(Time.time * 2.6f) * 0.08f;
            objectiveMarker.position = new Vector3(
                objectiveTarget.position.x, objectiveTarget.position.y + 0.04f + bob,
                objectiveTarget.position.z);
            objectiveMarker.rotation = Quaternion.Euler(0f, Time.time * 54f, 0f);
        }

        private void BuildObjectiveBeacon()
        {
            bankExitTarget = CreateMarkerTarget(
                "Bank exit objective", new Vector3(0f, 0.08f, 14.4f));
            escapeRoadTarget = CreateMarkerTarget(
                "Getaway road objective", new Vector3(0f, 0.08f, -73f));

            objectiveMarker = new GameObject("Active objective beacon").transform;
            Material markerMaterial = NewMaterial(new Color(1f, 0.55f, 0.08f), 0.82f);
            markerMaterial.EnableKeyword("_EMISSION");
            if (markerMaterial.HasProperty("_EmissionColor"))
                markerMaterial.SetColor("_EmissionColor", new Color(1f, 0.38f, 0.025f) * 1.8f);

            CreatePart(PrimitiveType.Cube, "Beacon ring north", objectiveMarker,
                new Vector3(0f, 0.03f, 0.68f), new Vector3(1.48f, 0.07f, 0.09f), markerMaterial);
            CreatePart(PrimitiveType.Cube, "Beacon ring south", objectiveMarker,
                new Vector3(0f, 0.03f, -0.68f), new Vector3(1.48f, 0.07f, 0.09f), markerMaterial);
            CreatePart(PrimitiveType.Cube, "Beacon ring east", objectiveMarker,
                new Vector3(0.68f, 0.03f, 0f), new Vector3(0.09f, 0.07f, 1.48f), markerMaterial);
            CreatePart(PrimitiveType.Cube, "Beacon ring west", objectiveMarker,
                new Vector3(-0.68f, 0.03f, 0f), new Vector3(0.09f, 0.07f, 1.48f), markerMaterial);
            GameObject gem = CreatePart(PrimitiveType.Cube, "Beacon floating diamond",
                objectiveMarker, new Vector3(0f, 1.02f, 0f),
                new Vector3(0.34f, 0.34f, 0.34f), markerMaterial);
            gem.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            objectiveMarker.gameObject.SetActive(false);
        }

        private Transform CreateMarkerTarget(string title, Vector3 position)
        {
            Transform target = new GameObject(title).transform;
            target.position = position;
            return target;
        }

        private void Start()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            CreateMaterials();
            ConfigureWinterLighting();
            BuildWinterTown();
            BuildBank();
            BuildStreetProps();
            BuildObjectiveBeacon();

            player = CreateCharacter("Michael", new Vector3(0f, 0.08f, 26f), michaelJacket, pants, true);
            brad = CreateCharacter("Brad", new Vector3(-3.2f, 0.08f, 28.2f), bradJacket, bradPants, false);
            trevor = CreateCharacter("Trevor", new Vector3(3.8f, 0.08f, 31.5f), trevorJacket, pants, false);
            CreateCharacter("Bank guard", new Vector3(7.2f, 0.08f, 27.2f), dark, pants, false);
            CreateCharacter("Hostage", new Vector3(-8.2f, 0.08f, 25.8f),
                NewMaterial(new Color(0.55f, 0.18f, 0.12f)), pants, false);
            CreateCharacter("Hostage", new Vector3(8.6f, 0.08f, 33f), concrete, pants, false);

            BuildCashBags();
            BuildDetonator();
            getawayCar = CreateVehicle("Getaway sedan", new Vector3(3f, 0.05f, -8.5f),
                Quaternion.Euler(0f, 180f, 0f), new Color(0.12f, 0.14f, 0.18f));

            CreateCamera();
            CreateHud();
            var mission = gameObject.AddComponent<MissionDirector>();
            mission.Initialize(this, objectiveText, dialogueText);
        }

        private Material NewMaterial(Color color, float smoothness = 0.12f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null)
                throw new System.InvalidOperationException(
                    "No supported material shader found. Check the active Unity render pipeline.");
            var material = new Material(shader);
            material.color = color;
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        private void CreateMaterials()
        {
            snow = NewMaterial(new Color(0.82f, 0.88f, 0.95f));
            asphalt = NewMaterial(new Color(0.11f, 0.14f, 0.18f));
            concrete = NewMaterial(new Color(0.42f, 0.48f, 0.55f));
            brick = NewMaterial(new Color(0.29f, 0.23f, 0.22f));
            dark = NewMaterial(new Color(0.055f, 0.07f, 0.09f));
            glass = NewMaterial(new Color(0.12f, 0.23f, 0.31f), 0.72f);
            steel = NewMaterial(new Color(0.22f, 0.27f, 0.32f), 0.65f);
            wood = NewMaterial(new Color(0.24f, 0.16f, 0.12f));
            michaelJacket = NewMaterial(new Color(0.12f, 0.24f, 0.39f));
            trevorJacket = NewMaterial(new Color(0.48f, 0.39f, 0.25f));
            bradJacket = NewMaterial(new Color(0.62f, 0.43f, 0.23f), 0.22f);
            bradHair = NewMaterial(new Color(0.72f, 0.55f, 0.29f), 0.2f);
            bradPants = NewMaterial(new Color(0.25f, 0.26f, 0.27f));
            bradHoodie = NewMaterial(new Color(0.68f, 0.69f, 0.66f));
            bradJacketTrim = NewMaterial(new Color(0.38f, 0.27f, 0.18f));
            pants = NewMaterial(new Color(0.12f, 0.14f, 0.18f));
            skin = NewMaterial(new Color(0.73f, 0.53f, 0.39f));
            hair = NewMaterial(new Color(0.17f, 0.14f, 0.12f));
            eyeWhite = NewMaterial(new Color(0.92f, 0.9f, 0.82f), 0.28f);
            eyeIris = NewMaterial(new Color(0.27f, 0.19f, 0.12f), 0.38f);
            eyePupil = NewMaterial(new Color(0.025f, 0.02f, 0.018f), 0.48f);
            facialHair = NewMaterial(new Color(0.12f, 0.105f, 0.09f));
            shirtFabric = NewMaterial(new Color(0.67f, 0.68f, 0.65f));
            jacketTrim = NewMaterial(new Color(0.27f, 0.3f, 0.33f));
            gloveLeather = NewMaterial(new Color(0.075f, 0.085f, 0.095f), 0.32f);
            money = NewMaterial(new Color(0.19f, 0.37f, 0.24f));
            red = NewMaterial(new Color(0.58f, 0.08f, 0.055f));
            amber = NewMaterial(new Color(0.95f, 0.78f, 0.45f), 0.8f);
            pineDark = NewMaterial(new Color(0.17f, 0.27f, 0.27f));
            pineLight = NewMaterial(new Color(0.2f, 0.31f, 0.3f));
        }

        private void ConfigureWinterLighting()
        {
            RenderSettings.ambientLight = new Color(0.48f, 0.56f, 0.68f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.66f, 0.75f, 0.84f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0038f;

            var sunObject = new GameObject("Cold winter sun");
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.9f;
            sun.color = new Color(0.78f, 0.86f, 1f);
            sun.shadows = LightShadows.Soft;
            sunObject.transform.rotation = Quaternion.Euler(28f, -35f, 0f);

            var fillObject = new GameObject("Bank interior fill");
            var fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = 22f;
            fill.intensity = 1.3f;
            fill.color = new Color(1f, 0.82f, 0.63f);
            fillObject.transform.position = new Vector3(0f, 7f, 29f);

            CreateSnowfall();
        }

        private void CreateSnowfall()
        {
            var particleObject = new GameObject("Falling snow");
            particleObject.transform.position = new Vector3(0f, 16f, 0f);
            var ps = particleObject.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 11f;
            main.startSpeed = 0.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.09f);
            main.maxParticles = 420;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.92f, 0.97f, 1f, 0.78f);
            var emission = ps.emission;
            emission.rateOverTime = 42f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(90f, 1f, 100f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            // Assign all three axes explicitly with the same TwoConstants mode.
            // Leaving Z untouched keeps its default Constant mode and can trigger:
            // "Particle Velocity curves must all be in the same mode".
            velocity.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.8f, -0.25f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var renderer = particleObject.GetComponent<ParticleSystemRenderer>();
            if (renderer == null)
            {
                ps.Stop();
                particleObject.SetActive(false);
                return;
            }

            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader == null) particleShader = Shader.Find("Particles/Standard Unlit");
            if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (particleShader == null) particleShader = Shader.Find("Unlit/Color");
            if (particleShader == null) particleShader = Shader.Find("Standard");

            if (particleShader == null)
            {
                // Snow is decorative; never prevent the playable scene from starting
                // just because a render pipeline does not expose a particle shader.
                renderer.enabled = false;
                ps.Stop();
                return;
            }

            renderer.sharedMaterial = new Material(particleShader);
            ps.Play();
        }

        private void BuildWinterTown()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Snow-covered North Yankton ground";
            ground.transform.position = new Vector3(0f, -0.14f, 0f);
            ground.transform.localScale = new Vector3(42f, 1f, 42f);
            ground.GetComponent<Renderer>().sharedMaterial = snow;

            CreateBox("Snowy main road", new Vector3(0f, 0.005f, -69.5f),
                new Vector3(13f, 0.12f, 171f), asphalt);
            for (int z = -143; z <= -13; z += 13)
                CreateBox("Road centre dash", new Vector3(0f, 0.075f, z),
                    new Vector3(0.16f, 0.025f, 5f), amber);

            CreateBox("West snow bank", new Vector3(-7.8f, 0.32f, -7f),
                new Vector3(2.1f, 0.65f, 235f), snow);
            CreateBox("East snow bank", new Vector3(7.8f, 0.32f, -7f),
                new Vector3(2.1f, 0.65f, 235f), snow);

            for (int z = -105; z <= 85; z += 19)
            {
                CreatePine(new Vector3(-17f, 0f, z), 1.0f + Mathf.Abs((z / 19) % 3) * 0.12f);
                CreatePine(new Vector3(17f, 0f, z + 7f), 0.95f + Mathf.Abs((z / 19 + 2) % 3) * 0.1f);
            }

            CreateTownHouse(new Vector3(-27f, 0f, -39f), new Vector3(13f, 8f, 13f), new Color(0.37f, 0.28f, 0.25f));
            CreateTownHouse(new Vector3(28f, 0f, -67f), new Vector3(15f, 9f, 15f), new Color(0.32f, 0.37f, 0.43f));
            CreateTownHouse(new Vector3(-29f, 0f, 42f), new Vector3(14f, 8f, 13f), new Color(0.38f, 0.34f, 0.28f));
            CreateTownHouse(new Vector3(29f, 0f, 54f), new Vector3(13f, 7f, 15f), new Color(0.34f, 0.29f, 0.31f));

            CreateStreetLight(-9f, -54f);
            CreateStreetLight(9f, -29f);
            CreateStreetLight(-9f, 9f);
            CreateStreetLight(9f, 62f);
            CreateStreetLight(-9f, 88f);

            CreateBox("Bank snowy driveway", new Vector3(0f, 0.025f, 8f),
                new Vector3(23f, 0.09f, 19f), concrete);
            CreateWorldSign("LUDENDORFF  |  NORTH YANKTON", new Vector3(0f, 2.1f, -91f),
                Quaternion.Euler(0f, 180f, 0f), 0.12f);
        }

        private void CreatePine(Vector3 position, float scale)
        {
            var root = new GameObject("Snow-covered pine").transform;
            root.position = position;
            CreatePart(PrimitiveType.Cylinder, "Pine trunk", root,
                new Vector3(0f, 1.4f * scale, 0f), new Vector3(0.22f, 1.5f, 0.22f), wood);
            CreatePart(PrimitiveType.Sphere, "Lower snow branches", root,
                new Vector3(0f, 2.2f * scale, 0f), new Vector3(1.9f, 1.7f, 1.9f) * scale, snow);
            CreatePart(PrimitiveType.Sphere, "Middle pine branches", root,
                new Vector3(0f, 3.25f * scale, 0f), new Vector3(1.5f, 1.65f, 1.5f) * scale,
                pineDark);
            CreatePart(PrimitiveType.Sphere, "Upper pine branches", root,
                new Vector3(0f, 4.25f * scale, 0f), new Vector3(1.05f, 1.4f, 1.05f) * scale,
                pineLight);
        }

        private void CreateTownHouse(Vector3 position, Vector3 size, Color color)
        {
            var mat = NewMaterial(color);
            CreateBox("North Yankton house", position + Vector3.up * (size.y * 0.5f), size, mat);
            CreateBox("House roof snow", position + Vector3.up * (size.y + 0.22f),
                new Vector3(size.x + 0.6f, 0.42f, size.z + 0.6f), snow);
            for (int side = -1; side <= 1; side += 2)
                CreateBox("House window", position + new Vector3(side * (size.x * 0.27f),
                    size.y * 0.58f, -size.z * 0.505f),
                    new Vector3(1.8f, 1.5f, 0.1f), glass);
        }

        private void CreateStreetLight(float x, float z)
        {
            CreateBox("Streetlight pole", new Vector3(x, 3.3f, z),
                new Vector3(0.18f, 6.6f, 0.18f), dark);
            CreateBox("Streetlight arm", new Vector3(x * 0.86f, 6.45f, z),
                new Vector3(1.05f, 0.15f, 0.15f), dark);
            var bulb = CreateBox("Street lamp", new Vector3(x * 0.78f, 6.15f, z),
                new Vector3(0.5f, 0.18f, 0.48f), amber);
            var light = bulb.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 9f;
            light.intensity = 0.75f;
            light.color = new Color(1f, 0.78f, 0.52f);
        }

        private void BuildBank()
        {
            CreateBox("Bank floor", new Vector3(0f, -0.08f, 29f),
                new Vector3(28f, 0.28f, 24f), concrete);
            CreateBox("Bank west wall", new Vector3(-14f, 4.5f, 29f),
                new Vector3(0.8f, 9f, 24f), brick);
            CreateBox("Bank east wall", new Vector3(14f, 4.5f, 29f),
                new Vector3(0.8f, 9f, 24f), brick);
            CreateBox("Bank rear wall", new Vector3(0f, 4.5f, 41f),
                new Vector3(28f, 9f, 0.8f), brick);
            CreateBox("Bank front west wing", new Vector3(-10.2f, 4.5f, 17f),
                new Vector3(7.6f, 9f, 0.8f), brick);
            CreateBox("Bank front east wing", new Vector3(10.2f, 4.5f, 17f),
                new Vector3(7.6f, 9f, 0.8f), brick);
            CreateBox("Bank entrance lintel", new Vector3(0f, 8.35f, 17f),
                new Vector3(13f, 1.3f, 0.9f), brick);
            CreateBox("Bank roof snow", new Vector3(0f, 9.15f, 29f),
                new Vector3(29f, 0.4f, 25f), snow);

            CreateBox("Entrance left pillar", new Vector3(-3.2f, 4.1f, 16.45f),
                new Vector3(0.55f, 8.2f, 0.75f), concrete);
            CreateBox("Entrance right pillar", new Vector3(3.2f, 4.1f, 16.45f),
                new Vector3(0.55f, 8.2f, 0.75f), concrete);
            var glassDoor = CreateBox("Bank glass entrance", new Vector3(0f, 2.45f, 17.2f),
                new Vector3(5.4f, 4.9f, 0.12f), glass);
            Destroy(glassDoor.GetComponent<Collider>());

            CreateBox("Bank counter", new Vector3(0f, 1.15f, 22.5f),
                new Vector3(16f, 1.45f, 1.1f), wood);
            CreateBox("Bank counter top", new Vector3(0f, 1.92f, 22.5f),
                new Vector3(16.4f, 0.12f, 1.35f), steel);
            for (int x = -10; x <= 10; x += 5)
                CreateBox("Bank ceiling beam", new Vector3(x, 8.25f, 29f),
                    new Vector3(0.22f, 0.25f, 22f), concrete);

            CreateWorldSign("FLECCA COUNTY BANK", new Vector3(0f, 7.6f, 16.45f),
                Quaternion.Euler(0f, 180f, 0f), 0.12f);

            var pivot = new GameObject("Vault door hinge").transform;
            pivot.position = new Vector3(-2.3f, 0.2f, 38.7f);
            vaultDoor = pivot;
            CreatePart(PrimitiveType.Cube, "Massive steel vault door", pivot,
                new Vector3(2.3f, 3.25f, 0f), new Vector3(4.5f, 6.5f, 0.48f), steel);
            for (int i = 0; i < 4; i++)
                CreatePart(PrimitiveType.Cylinder, "Vault locking wheel", pivot,
                    new Vector3(2.3f + (i % 2 == 0 ? -0.55f : 0.55f),
                        3.25f + (i < 2 ? -0.7f : 0.7f), -0.28f),
                    new Vector3(0.24f, 0.12f, 0.24f), amber);
            CreateBox("Vault interior shadow", new Vector3(0f, 4.4f, 40.5f),
                new Vector3(8f, 8.8f, 0.25f), dark);
        }

        private void BuildStreetProps()
        {
            CreateVehicle("Abandoned winter car", new Vector3(-4.8f, 0.05f, -48f),
                Quaternion.identity, new Color(0.25f, 0.28f, 0.31f));
            CreateVehicle("Old pickup", new Vector3(-4.4f, 0.05f, -76f),
                Quaternion.Euler(0f, 180f, 0f), new Color(0.34f, 0.25f, 0.18f));
        }

        private Transform CreateCharacter(string characterName, Vector3 position,
            Material jacket, Material trousers, bool controllable)
        {
            var root = new GameObject(characterName).transform;
            root.position = position;
            var capsule = root.gameObject.AddComponent<CapsuleCollider>();
            capsule.height = 1.85f;
            capsule.radius = characterName == "Brad" ? 0.41f : 0.34f;
            capsule.center = new Vector3(0f, 0.92f, 0f);

            if (controllable)
            {
                var body = root.gameObject.AddComponent<Rigidbody>();
                body.mass = 78f;
                body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                root.gameObject.AddComponent<MobileJoystick>();
                root.gameObject.AddComponent<PlayerController>();
            }
            else
            {
                var npcBody = root.gameObject.AddComponent<Rigidbody>();
                npcBody.isKinematic = true;
                npcBody.useGravity = false;
                npcBody.constraints = RigidbodyConstraints.FreezeRotation;
            }

            BuildHumanoid(root, jacket, trousers, characterName);
            if (controllable)
            {
                var playerController = root.GetComponent<PlayerController>();
                if (playerController != null) playerController.InitializeAnimationRig();
            }
            if (characterName == "Michael" || characterName == "Trevor" || characterName == "Brad")
                BuildHeistWeapon(root);
            CreateCharacterLabel(characterName, root);
            return root;
        }

        private void BuildHeistWeapon(Transform root)
        {
            CreatePart(PrimitiveType.Cube, "Rifle stock", root,
                new Vector3(0.53f, 1.02f, 0.16f), new Vector3(0.12f, 0.13f, 0.36f), dark);
            CreatePart(PrimitiveType.Cube, "Rifle receiver", root,
                new Vector3(0.53f, 1.02f, 0.47f), new Vector3(0.15f, 0.17f, 0.38f), steel);
            CreatePart(PrimitiveType.Cylinder, "Rifle barrel", root,
                new Vector3(0.53f, 1.04f, 0.83f), new Vector3(0.045f, 0.32f, 0.045f), dark)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePart(PrimitiveType.Cube, "Rifle magazine", root,
                new Vector3(0.53f, 0.84f, 0.47f), new Vector3(0.1f, 0.22f, 0.14f), dark);
            CreatePart(PrimitiveType.Cube, "Rifle handguard", root,
                new Vector3(0.53f, 1.02f, 0.72f), new Vector3(0.18f, 0.13f, 0.29f), dark);
        }

        private void BuildHumanoid(Transform root, Material jacket, Material trousers, string characterName)
        {
            bool isBrad = characterName == "Brad";
            Material characterHair = isBrad ? bradHair : hair;
            CreatePart(PrimitiveType.Capsule, "Torso", root,
                new Vector3(0f, 1.14f, 0f),
                isBrad ? new Vector3(0.84f, 0.62f, 0.49f) : new Vector3(0.69f, 0.58f, 0.42f), jacket);
            CreatePart(PrimitiveType.Sphere, "Head", root,
                new Vector3(0f, 1.94f, 0.02f),
                isBrad ? new Vector3(0.53f, 0.55f, 0.47f) : new Vector3(0.48f, 0.55f, 0.44f), skin);
            CreatePart(PrimitiveType.Sphere, "Hair", root,
                new Vector3(0f, 2.18f, -0.015f), new Vector3(0.51f, 0.22f, 0.46f), characterHair);

            // Move each limb mesh beneath a shoulder/hip pivot so walking animation
            // swings from the joints instead of rotating the capsule around its centre.
            Transform leftLeg = CreateLimbPivot("Left leg", root,
                new Vector3(isBrad ? -0.23f : -0.19f, 0.89f, 0f), Quaternion.identity);
            Transform rightLeg = CreateLimbPivot("Right leg", root,
                new Vector3(isBrad ? 0.23f : 0.19f, 0.89f, 0f), Quaternion.identity);
            Vector3 legScale = isBrad ? new Vector3(0.29f, 0.52f, 0.3f) : new Vector3(0.25f, 0.52f, 0.27f);
            CreatePart(PrimitiveType.Capsule, "Left leg mesh", leftLeg,
                new Vector3(0f, -0.39f, 0f), legScale, trousers);
            CreatePart(PrimitiveType.Capsule, "Right leg mesh", rightLeg,
                new Vector3(0f, -0.39f, 0f), legScale, trousers);
            CreatePart(PrimitiveType.Cube, "Left winter boot", leftLeg,
                new Vector3(0f, -0.76f, 0.12f), new Vector3(0.28f, 0.22f, 0.42f), dark);
            CreatePart(PrimitiveType.Cube, "Right winter boot", rightLeg,
                new Vector3(0f, -0.76f, 0.12f), new Vector3(0.28f, 0.22f, 0.42f), dark);

            Transform leftArm = CreateLimbPivot("Left arm", root,
                new Vector3(isBrad ? -0.4f : -0.35f, 1.42f, 0.02f), Quaternion.Euler(0f, 0f, -10f));
            Transform rightArm = CreateLimbPivot("Right arm", root,
                new Vector3(isBrad ? 0.4f : 0.35f, 1.42f, 0.02f), Quaternion.Euler(0f, 0f, 10f));
            Vector3 armScale = isBrad ? new Vector3(0.25f, 0.5f, 0.25f) : new Vector3(0.22f, 0.48f, 0.23f);
            CreatePart(PrimitiveType.Capsule, "Left arm mesh", leftArm,
                new Vector3(-0.12f, -0.29f, 0f), armScale, jacket);
            CreatePart(PrimitiveType.Capsule, "Right arm mesh", rightArm,
                new Vector3(0.12f, -0.29f, 0f), armScale, jacket);

            BuildCharacterFace(root, characterName);
            BuildOutfitDetails(root, characterName);
        }

        private void BuildCharacterFace(Transform root, string characterName)
        {
            // The face is deliberately built from small, low-cost meshes so it remains
            // compatible with the project's primitive-only mobile greybox renderer.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.115f;
                CreatePart(PrimitiveType.Sphere, "Eye white", root,
                    new Vector3(x, 2.005f, 0.235f),
                    new Vector3(0.105f, 0.072f, 0.043f), eyeWhite);
                CreatePart(PrimitiveType.Sphere, "Eye iris", root,
                    new Vector3(x, 2.005f, 0.274f),
                    new Vector3(0.048f, 0.051f, 0.022f), eyeIris);
                CreatePart(PrimitiveType.Sphere, "Eye pupil", root,
                    new Vector3(x, 2.005f, 0.292f),
                    new Vector3(0.021f, 0.03f, 0.012f), eyePupil);
                Material browMaterial = characterName == "Brad" ? bradJacketTrim : hair;
                var brow = CreatePart(PrimitiveType.Cube, "Eyebrow", root,
                    new Vector3(x, 2.105f, 0.238f),
                    new Vector3(0.135f, 0.027f, 0.045f), browMaterial);
                brow.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 7f);
                CreatePart(PrimitiveType.Sphere, "Ear", root,
                    new Vector3(side * 0.235f, 1.94f, 0.015f),
                    new Vector3(0.09f, 0.14f, 0.1f), skin);
            }

            CreatePart(PrimitiveType.Sphere, "Nose", root,
                new Vector3(0f, 1.89f, 0.278f),
                new Vector3(0.082f, 0.115f, 0.075f), skin);
            CreatePart(PrimitiveType.Cube, "Mouth", root,
                new Vector3(0f, 1.765f, 0.246f),
                new Vector3(0.13f, 0.022f, 0.026f), facialHair);

            if (characterName == "Trevor")
            {
                // Trevor has a rough stubble line and a small chin beard.
                CreatePart(PrimitiveType.Sphere, "Rugged chin stubble", root,
                    new Vector3(0f, 1.735f, 0.205f),
                    new Vector3(0.245f, 0.13f, 0.055f), facialHair);
                for (int side = -1; side <= 1; side += 2)
                    CreatePart(PrimitiveType.Sphere, "Sideburn", root,
                        new Vector3(side * 0.205f, 1.84f, 0.12f),
                        new Vector3(0.065f, 0.19f, 0.12f), facialHair);
                CreatePart(PrimitiveType.Sphere, "Rough hair tuft", root,
                    new Vector3(0.035f, 2.31f, -0.015f),
                    new Vector3(0.17f, 0.09f, 0.16f), hair);
            }
            else if (characterName == "Brad")
            {
                // Brad is clean-shaven in the reference look; keep the jaw visible.
                CreatePart(PrimitiveType.Sphere, "Brad short blonde side sweep", root,
                    new Vector3(0.02f, 2.27f, 0.02f),
                    new Vector3(0.27f, 0.09f, 0.31f), bradHair);
            }
            else if (characterName == "Michael")
            {
                // A slightly fuller front hairline distinguishes Michael's silhouette.
                CreatePart(PrimitiveType.Sphere, "Front hairline", root,
                    new Vector3(0f, 2.255f, 0.105f),
                    new Vector3(0.34f, 0.09f, 0.3f), hair);
            }
        }

        private void BuildOutfitDetails(Transform root, string characterName)
        {
            if (characterName == "Brad")
            {
                BuildBradOutfitDetails(root);
                return;
            }

            // Layered shirt, jacket fronts, pockets and cuffs provide depth without
            // replacing the current character controller or limb hierarchy.
            CreatePart(PrimitiveType.Cube, "Visible shirt panel", root,
                new Vector3(0f, 1.18f, 0.222f),
                new Vector3(0.29f, 0.43f, 0.035f), shirtFabric);

            for (int side = -1; side <= 1; side += 2)
            {
                var lapel = CreatePart(PrimitiveType.Cube, "Jacket lapel", root,
                    new Vector3(side * 0.17f, 1.31f, 0.244f),
                    new Vector3(0.12f, 0.31f, 0.055f), jacketTrim);
                lapel.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 13f);

                CreatePart(PrimitiveType.Cube, "Jacket pocket", root,
                    new Vector3(side * 0.22f, 1.12f, 0.247f),
                    new Vector3(0.14f, 0.12f, 0.045f), jacketTrim);
                CreatePart(PrimitiveType.Sphere, "Gloved hand", root,
                    new Vector3(side * 0.47f, 0.62f, 0.045f),
                    new Vector3(0.14f, 0.13f, 0.14f), gloveLeather);
                CreatePart(PrimitiveType.Cube, "Sleeve cuff", root,
                    new Vector3(side * 0.45f, 0.77f, 0.02f),
                    new Vector3(0.22f, 0.075f, 0.23f), jacketTrim);
            }

            for (int button = 0; button < 3; button++)
                CreatePart(PrimitiveType.Sphere, "Shirt button", root,
                    new Vector3(0f, 1.31f - button * 0.105f, 0.257f),
                    new Vector3(0.022f, 0.022f, 0.018f), steel);

            if (characterName == "Trevor")
            {
                CreatePart(PrimitiveType.Cylinder, "Worn jacket collar", root,
                    new Vector3(0f, 1.48f, 0.01f),
                    new Vector3(0.19f, 0.065f, 0.19f), jacketTrim);
            }
            else if (characterName == "Brad")
            {
                for (int side = -1; side <= 1; side += 2)
                    CreatePart(PrimitiveType.Cube, "Tactical vest strap", root,
                        new Vector3(side * 0.2f, 1.18f, 0.27f),
                        new Vector3(0.065f, 0.48f, 0.045f), dark);
            }
        }

        private void BuildBradOutfitDetails(Transform root)
        {
            // Brad's silhouette is broad and his outfit layers a pale hoodie
            // under a sand-coloured winter jacket, with no tactical vest.
            CreatePart(PrimitiveType.Sphere, "Brad hoodie hood", root,
                new Vector3(0f, 1.48f, -0.18f),
                new Vector3(0.46f, 0.36f, 0.22f), bradHoodie);
            CreatePart(PrimitiveType.Cube, "Brad pale hoodie front", root,
                new Vector3(0f, 1.17f, 0.246f),
                new Vector3(0.43f, 0.53f, 0.065f), bradHoodie);
            for (int side = -1; side <= 1; side += 2)
            {
                CreatePart(PrimitiveType.Cube, "Brad open jacket front", root,
                    new Vector3(side * 0.235f, 1.18f, 0.245f),
                    new Vector3(0.16f, 0.51f, 0.07f), bradJacketTrim);
                CreatePart(PrimitiveType.Cube, "Brad jacket pocket", root,
                    new Vector3(side * 0.28f, 1.1f, 0.29f),
                    new Vector3(0.15f, 0.14f, 0.035f), bradJacket);
                CreatePart(PrimitiveType.Cylinder, "Brad hoodie drawstring", root,
                    new Vector3(side * 0.075f, 1.39f, 0.29f),
                    new Vector3(0.012f, 0.1f, 0.012f), bradJacketTrim);
                CreatePart(PrimitiveType.Cube, "Brad dark glove", root,
                    new Vector3(side * 0.5f, 0.62f, 0.045f),
                    new Vector3(0.15f, 0.14f, 0.15f), gloveLeather);
                CreatePart(PrimitiveType.Cube, "Brad jacket cuff", root,
                    new Vector3(side * 0.47f, 0.77f, 0.02f),
                    new Vector3(0.25f, 0.08f, 0.24f), bradJacketTrim);
            }
        }

        private Transform CreateLimbPivot(string title, Transform parent,
            Vector3 localPosition, Quaternion localRotation)
        {
            var pivot = new GameObject(title).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPosition;
            pivot.localRotation = localRotation;
            return pivot;
        }

        private void CreateCharacterLabel(string value, Transform parent)
        {
            var labelObject = new GameObject("Character name");
            labelObject.transform.SetParent(parent, false);
            labelObject.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var label = labelObject.AddComponent<TextMesh>();
            label.text = value;
            label.fontSize = 34;
            label.characterSize = 0.065f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = new Color(0.12f, 0.16f, 0.2f);
        }

        private void BuildCashBags()
        {
            bags = new Transform[3];
            for (int i = 0; i < bags.Length; i++)
            {
                float x = (i - 1) * 1.55f;
                var root = new GameObject("Cash bag " + (i + 1)).transform;
                root.position = new Vector3(x, 0.08f, 34.6f + (i % 2) * 1.2f);
                CreatePart(PrimitiveType.Cube, "Canvas money bag", root,
                    new Vector3(0f, 0.32f, 0f), new Vector3(0.75f, 0.58f, 0.62f), money);
                CreatePart(PrimitiveType.Cylinder, "Bag neck", root,
                    new Vector3(0f, 0.68f, 0f), new Vector3(0.16f, 0.12f, 0.16f), wood);
                CreatePart(PrimitiveType.Cube, "Bag strap", root,
                    new Vector3(0f, 0.61f, -0.325f), new Vector3(0.78f, 0.07f, 0.06f), amber);
                root.gameObject.SetActive(false);
                bags[i] = root;
            }
        }

        private void BuildDetonator()
        {
            var root = new GameObject("Remote detonator").transform;
            root.position = new Vector3(4f, 0.08f, 26.7f);
            CreatePart(PrimitiveType.Cube, "Detonator casing", root,
                new Vector3(0f, 0.92f, 0f), new Vector3(0.42f, 0.22f, 0.32f), dark);
            CreatePart(PrimitiveType.Cylinder, "Detonator red button", root,
                new Vector3(0f, 1.09f, 0f), new Vector3(0.11f, 0.08f, 0.11f), red);
            CreatePart(PrimitiveType.Cylinder, "Detonator antenna", root,
                new Vector3(0.16f, 1.19f, -0.06f), new Vector3(0.025f, 0.25f, 0.025f), steel)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
            detonator = root;
        }

        private Transform CreateVehicle(string title, Vector3 position, Quaternion rotation, Color bodyColor)
        {
            var root = new GameObject(title).transform;
            root.position = position;
            root.rotation = rotation;
            var collider = root.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.86f, 0f);
            collider.size = new Vector3(2.25f, 1.45f, 4.45f);
            var rb = root.gameObject.AddComponent<Rigidbody>();
            rb.mass = 1350f;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            var bodyMaterial = NewMaterial(bodyColor, 0.62f);
            CreatePart(PrimitiveType.Cube, "Vehicle chassis", root,
                new Vector3(0f, 0.77f, 0f), new Vector3(2.15f, 0.62f, 4.25f), bodyMaterial);
            CreatePart(PrimitiveType.Cube, "Vehicle bonnet", root,
                new Vector3(0f, 1.05f, 1.35f), new Vector3(2.05f, 0.48f, 1.35f), bodyMaterial);
            CreatePart(PrimitiveType.Cube, "Vehicle trunk", root,
                new Vector3(0f, 1.02f, -1.45f), new Vector3(2.05f, 0.48f, 1.05f), bodyMaterial);
            CreatePart(PrimitiveType.Cube, "Vehicle roof", root,
                new Vector3(0f, 1.58f, -0.18f), new Vector3(1.68f, 0.72f, 2.15f), bodyMaterial);
            CreatePart(PrimitiveType.Cube, "Front windshield", root,
                new Vector3(0f, 1.54f, 0.91f), new Vector3(1.58f, 0.52f, 0.08f), glass)
                .transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            CreatePart(PrimitiveType.Cube, "Rear windshield", root,
                new Vector3(0f, 1.54f, -1.25f), new Vector3(1.58f, 0.52f, 0.08f), glass)
                .transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
            CreatePart(PrimitiveType.Cube, "Front bumper", root,
                new Vector3(0f, 0.47f, 2.14f), new Vector3(2.2f, 0.18f, 0.16f), steel);
            CreatePart(PrimitiveType.Cube, "Rear bumper", root,
                new Vector3(0f, 0.47f, -2.14f), new Vector3(2.2f, 0.18f, 0.16f), steel);
            CreatePart(PrimitiveType.Cube, "Left headlight", root,
                new Vector3(-0.72f, 0.99f, 2.14f), new Vector3(0.42f, 0.22f, 0.08f), amber);
            CreatePart(PrimitiveType.Cube, "Right headlight", root,
                new Vector3(0.72f, 0.99f, 2.14f), new Vector3(0.42f, 0.22f, 0.08f), amber);

            for (int side = -1; side <= 1; side += 2)
            for (int axle = -1; axle <= 1; axle += 2)
            {
                var wheel = CreatePart(PrimitiveType.Cylinder, "Winter tire", root,
                    new Vector3(side * 1.08f, 0.54f, axle * 1.42f),
                    new Vector3(0.42f, 0.18f, 0.42f), dark);
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            return root;
        }

        private GameObject CreateBox(string title, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = title;
            go.transform.position = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private GameObject CreatePart(PrimitiveType type, string title, Transform parent,
            Vector3 localPosition, Vector3 localScale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = title;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            var partCollider = go.GetComponent<Collider>();
            if (partCollider != null) Destroy(partCollider);
            return go;
        }

        private void CreateWorldSign(string text, Vector3 position, Quaternion rotation, float size)
        {
            var sign = new GameObject("Town sign");
            sign.transform.position = position;
            sign.transform.rotation = rotation;
            var mesh = sign.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.fontSize = 46;
            mesh.characterSize = size;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = new Color(0.12f, 0.2f, 0.28f);
        }

        private void CreateCamera()
        {
            var cameraObject = new GameObject("Third-person gameplay camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.fieldOfView = 64f;
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = 260f;
            cameraObject.AddComponent<AudioListener>();
            cameraRig = cameraObject.AddComponent<FollowCamera>();
            cameraRig.Target = player;
            cameraObject.transform.position = player.position + new Vector3(0f, 5.2f, -7.5f);
            cameraObject.transform.LookAt(player.position + Vector3.up * 1.2f);
        }

        private void CreateHud()
        {
            var canvasObject = new GameObject("North Yankton prologue HUD");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasObject.AddComponent<GraphicRaycaster>();

            var objectivePanel = new GameObject("Objective panel");
            objectivePanel.transform.SetParent(canvasObject.transform, false);
            var panelImage = objectivePanel.AddComponent<Image>();
            panelImage.color = new Color(0.015f, 0.025f, 0.04f, 0.72f);
            SetRect(panelImage.rectTransform, new Vector2(0.025f, 0.82f), new Vector2(0.55f, 0.98f));
            objectiveText = CreateHudText("Objective", objectivePanel.transform,
                new Vector2(0.045f, 0.12f), new Vector2(0.97f, 0.9f), 28,
                new Color(0.94f, 0.96f, 1f));

            var dialoguePanel = new GameObject("Dialogue panel");
            dialoguePanel.transform.SetParent(canvasObject.transform, false);
            var dialogueImage = dialoguePanel.AddComponent<Image>();
            dialogueImage.color = new Color(0.015f, 0.025f, 0.04f, 0.68f);
            SetRect(dialogueImage.rectTransform, new Vector2(0.025f, 0.035f), new Vector2(0.73f, 0.17f));
            dialogueText = CreateHudText("Dialogue", dialoguePanel.transform,
                new Vector2(0.025f, 0.08f), new Vector2(0.97f, 0.92f), 25,
                new Color(0.95f, 0.93f, 0.87f));
        }

        private void SetRect(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private Text CreateHudText(string title, Transform parent, Vector2 anchorMin,
            Vector2 anchorMax, int size, Color color)
        {
            var go = new GameObject(title);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            SetRect(text.rectTransform, anchorMin, anchorMax);
            return text;
        }

        public void OpenVault()
        {
            SetVaultOpen(true);
        }

        public void RestoreVaultOpen()
        {
            // Loading a checkpoint must restore the opened vault without replaying
            // the breach flash every time the player resumes the game.
            SetVaultOpen(false);
            explosionPlayed = true;
        }

        private void SetVaultOpen(bool playExplosion)
        {
            if (vaultDoor != null)
                vaultDoor.localRotation = Quaternion.Euler(0f, -104f, 0f);
            if (bags != null)
                foreach (var bag in bags)
                    if (bag != null) bag.gameObject.SetActive(true);

            if (playExplosion && !explosionPlayed)
            {
                explosionPlayed = true;
                StartCoroutine(ExplosionFlash());
            }
        }

        private IEnumerator ExplosionFlash()
        {
            var flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "Vault breaching blast";
            flash.transform.position = new Vector3(0f, 3.2f, 37.8f);
            flash.transform.localScale = Vector3.one * 0.7f;
            var collider = flash.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var mat = NewMaterial(new Color(1f, 0.42f, 0.08f));
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", new Color(1f, 0.28f, 0.04f) * 2.5f);
            flash.GetComponent<Renderer>().sharedMaterial = mat;
            var light = flash.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.35f, 0.08f);
            light.range = 18f;
            light.intensity = 5f;

            float elapsed = 0f;
            while (elapsed < 0.65f)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / 0.65f);
                flash.transform.localScale = Vector3.one * Mathf.Lerp(0.7f, 8f, t);
                light.intensity = Mathf.Lerp(5f, 0f, t);
                yield return null;
            }
            Destroy(flash);
            Destroy(mat);
        }

        public int CollectCashBags(Vector3 position)
        {
            int collected = 0;
            if (bags == null) return collected;

            for (int i = 0; i < bags.Length; i++)
            {
                Transform bag = bags[i];
                if (bag == null || !bag.gameObject.activeSelf) continue;
                if (Vector3.Distance(position, bag.position) > 1.8f) continue;

                bag.gameObject.SetActive(false);
                collectedBagMask |= 1 << i;
                collected++;
            }
            return collected;
        }

        public Transform GetNextCashBagTarget(Vector3 fromPosition)
        {
            if (bags == null) return null;
            Transform nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (Transform bag in bags)
            {
                if (bag == null || !bag.gameObject.activeSelf) continue;
                float distance = (bag.position - fromPosition).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = bag;
                }
            }
            return nearest;
        }

        public void RestoreCashBagMask(int mask)
        {
            if (bags == null) return;

            int validMask = (1 << bags.Length) - 1;
            collectedBagMask = mask & validMask;
            for (int i = 0; i < bags.Length; i++)
            {
                if (bags[i] == null) continue;
                bool wasCollected = (collectedBagMask & (1 << i)) != 0;
                bags[i].gameObject.SetActive(!wasCollected);
            }
        }

        // Compatibility helper for checkpoints written by older project versions.
        public void RestoreCashBagProgress(int collected)
        {
            int count = bags == null ? 0 : Mathf.Clamp(collected, 0, bags.Length);
            RestoreCashBagMask((1 << count) - 1);
        }

        public void RestorePlayerPosition(Vector3 position)
        {
            if (player == null) return;
            player.position = position;
            var body = player.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = position;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }

        public void RestorePlayerRotation(float yaw)
        {
            if (player == null) return;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            PlayerController controller = player.GetComponent<PlayerController>();
            if (controller != null)
            {
                // Update desiredRotation as well as the Rigidbody. Without this,
                // the next FixedUpdate would turn the player back to the old heading.
                controller.SetFacingRotation(rotation);
                return;
            }

            player.rotation = rotation;
            var body = player.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.rotation = rotation;
                body.angularVelocity = Vector3.zero;
            }
        }

        public void RestoreGetawayCarPosition(Vector3 position)
        {
            if (getawayCar == null) return;
            getawayCar.position = position;
            var body = getawayCar.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = position;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.rotation = getawayCar.rotation;
            }
        }

        public void RestoreGetawayCarRotation(float yaw)
        {
            if (getawayCar == null) return;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            getawayCar.rotation = rotation;
            var body = getawayCar.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.rotation = rotation;
                body.angularVelocity = Vector3.zero;
            }
        }

        public void PlaceTrevorAtCharge()
        {
            if (trevor != null) trevor.position = new Vector3(0f, 0.08f, 36.2f);
        }

        public void EnterGetawayCar()
        {
            var playerController = player.GetComponent<PlayerController>();
            if (playerController != null) playerController.enabled = false;
            var joystick = player.GetComponent<MobileJoystick>();
            if (joystick != null) joystick.enabled = false;
            var playerCollider = player.GetComponent<Collider>();
            if (playerCollider != null) playerCollider.enabled = false;
            var playerBody = player.GetComponent<Rigidbody>();
            if (playerBody != null)
            {
                playerBody.isKinematic = true;
                playerBody.linearVelocity = Vector3.zero;
            }
            foreach (var renderer in player.GetComponentsInChildren<Renderer>())
                renderer.enabled = false;

            if (getawayCar.GetComponent<CarController>() == null)
            {
                var carJoystick = getawayCar.gameObject.AddComponent<MobileJoystick>();
                var controller = getawayCar.gameObject.AddComponent<CarController>();
                controller.Initialize(carJoystick);
            }
            cameraRig.Target = getawayCar;
            cameraRig.SetOffset(new Vector3(0f, 5.3f, -8.5f));
        }
    }
}
