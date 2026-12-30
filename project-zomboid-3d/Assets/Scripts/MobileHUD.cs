using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace LastDays
{
    public sealed class MobileHUD : MonoBehaviour
    {
        public static Vector2 MoveInput { get; private set; }
        public static bool SprintHeld { get; private set; }
        public static bool SneakHeld { get; private set; }
        public static float LookSensitivity { get; private set; } = 0.12f;
        private static Vector2 lookDelta;
        private static Font runtimeUiFont;
        private static readonly string[] DirectionArrows = { "↑", "↗", "→", "↘", "↓", "↙", "←", "↖" };
        private Text statusText;
        private Text objectiveText;
        private Text messageText;
        private Text subtitleText;
        private Text sprintLabel;
        private Text stealthLabel;
        private Text foodLabel;
        private Text waterLabel;
        private Text medkitLabel;
        private Text cameraModeLabel;
        private bool menuVisible;
        private bool characterEditorVisible;
        private bool settingsVisible;
        private string startFailureMessage = "";
        private bool startInProgress;
        private bool minimapVisible = true;
        private bool inventoryVisible;
        private int graphicsPreset = 1;
        private bool graphicsShadows = true;
        private int graphicsFps = 45;
        private int renderScaleIndex = 0;
        private static readonly float[] RenderScales = { 1f, 0.85f, 0.70f };
        private Texture2D menuBackground;
        private string survivorName = "Алекс Морозов";
        private int skinToneIndex = 1;
        private int hairStyleIndex;
        private int hairColorIndex = 1;
        private int jacketColorIndex;
        private int pantsColorIndex;
        private static readonly string[] SkinToneNames = { "СВЕТЛАЯ", "СРЕДНЯЯ", "ТЁМНАЯ", "ОЛИВКОВАЯ" };
        private static readonly string[] HairStyleNames = { "КОРОТКАЯ", "ДЛИННАЯ", "ШАПКА" };
        private static readonly string[] HairColorNames = { "ТЁМНЫЙ", "РУСЫЙ", "РЫЖИЙ", "СЕДОЙ" };
        private static readonly string[] JacketColorNames = { "ОЛИВА", "СИНИЙ", "КОРИЧНЕВЫЙ", "СЕРЫЙ" };
        private static readonly string[] PantsColorNames = { "ТЁМНЫЕ", "ПЕСОЧНЫЕ", "СЕРЫЕ" };
        private Transform canvasRoot;

        public static Vector2 ConsumeLookDelta()
        {
            Vector2 value = lookDelta;
            lookDelta = Vector2.zero;
            return value;
        }

        public static void SetMove(Vector2 value) { MoveInput = Vector2.ClampMagnitude(value, 1f); }
        public static void SetSprint(bool value) { SprintHeld = value; }
        public static void SetSneak(bool value) { SneakHeld = value; if (value) SprintHeld = false; }
        public static void AddLook(Vector2 value) { lookDelta += value; }
        public static void ResetLookInput() { lookDelta = Vector2.zero; }

        private static void ResetTouchInput()
        {
            MoveInput = Vector2.zero;
            SprintHeld = false;
            SneakHeld = false;
            lookDelta = Vector2.zero;
        }

        // Android can suspend the app while a virtual button is held. Clear all
        // shared controls so movement, sprint and sneak never remain latched.
        private void OnApplicationPause(bool paused)
        {
            if (paused) ResetTouchInput();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetTouchInput();
        }

        public void Build()
        {
            menuVisible = true;
            Time.timeScale = 0f;
            if (runtimeUiFont == null) runtimeUiFont = Font.CreateDynamicFontFromOSFont(new[] { "Roboto", "Arial", "Noto Sans" }, 32);
            Debug.Log("[LastDays] Mobile HUD initializing; fallback main menu enabled.");
            MoveInput = Vector2.zero;
            SprintHeld = false;
            SneakHeld = false;
            float savedLookSensitivity = PlayerPrefs.GetFloat("LastDays.LookSensitivity", 0.12f);
            LookSensitivity = !float.IsNaN(savedLookSensitivity) && !float.IsInfinity(savedLookSensitivity)
                ? Mathf.Clamp(savedLookSensitivity, 0.04f, 0.30f) : 0.12f;
            float savedVolume = PlayerPrefs.GetFloat("LastDays.Volume", 1f);
            AudioListener.volume = !float.IsNaN(savedVolume) && !float.IsInfinity(savedVolume)
                ? Mathf.Clamp01(savedVolume) : 1f;
            graphicsPreset = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.GraphicsPreset", 1), 0, 2);
            graphicsShadows = PlayerPrefs.GetInt("LastDays.GraphicsShadows", 1) != 0;
            graphicsFps = PlayerPrefs.GetInt("LastDays.GraphicsFPS", 45);
            if (graphicsFps != 30 && graphicsFps != 45 && graphicsFps != 60)
                graphicsFps = 45;
            renderScaleIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.RenderScale", 0), 0, 2);
            LoadCharacterProfile();
            menuBackground = Resources.Load<Texture2D>("LastDays/Menu/menu_background");
            ApplyGraphicsSettings();
            lookDelta = Vector2.zero;
            GameObject canvasObject = new GameObject("Mobile HUD Canvas");
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvasRoot = canvas.transform;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;
            canvasObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasObject.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
            canvasObject.GetComponent<CanvasScaler>().matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();
            EventSystem eventSystem = FindObjectOfType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject es = new GameObject("EventSystem");
                eventSystem = es.AddComponent<EventSystem>();
            }

            // Always provide an enabled legacy touch module. The project does not
            // include the new Input System package, so this is the reliable Android path.
            StandaloneInputModule touchModule = eventSystem.GetComponent<StandaloneInputModule>();
            if (touchModule == null)
                touchModule = eventSystem.gameObject.AddComponent<StandaloneInputModule>();
            touchModule.enabled = true;

            statusText = MakeText(canvas.transform, "STATUS", new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -25), new Vector2(560, 210), 28, TextAnchor.UpperLeft);
            objectiveText = MakeText(canvas.transform, "OBJECTIVE", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(900, 125), 28, TextAnchor.UpperCenter);
            messageText = MakeText(canvas.transform, "MESSAGE", new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(1000, 80), 34, TextAnchor.MiddleCenter);
            subtitleText = MakeText(canvas.transform, "CINEMATIC SUBTITLES", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 105), new Vector2(1500, 118), 34, TextAnchor.MiddleCenter);
            subtitleText.color = new Color(1f, 0.96f, 0.84f, 1f);
            subtitleText.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.95f);
            subtitleText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            subtitleText.text = "";

            RectTransform stick = MakePanel(canvas.transform, "Movement Joystick", new Vector2(0, 0), new Vector2(0, 0), new Vector2(175, 170), new Vector2(280, 280), new Color(0.04f, 0.06f, 0.07f, 0.42f));
            VirtualJoystick joystick = stick.gameObject.AddComponent<VirtualJoystick>();
            joystick.Initialize();
            MakeButton(canvas.transform, "ATTACK", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-175, 180), new Vector2(230, 150), () => GameBootstrap.Instance?.Player?.Attack(), new Color(0.55f, 0.12f, 0.10f, 0.9f), 32);
            Button sprint = MakeButton(canvas.transform, "RUN", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-420, 150), new Vector2(180, 115), ToggleSprint, new Color(0.13f, 0.20f, 0.24f, 0.9f), 27);
            sprintLabel = sprint.GetComponentInChildren<Text>();
            Button eat = MakeButton(canvas.transform, "ЕДА 0", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-650, 150), new Vector2(145, 100), Eat, new Color(0.30f, 0.24f, 0.10f, 0.92f), 21);
            foodLabel = eat.GetComponentInChildren<Text>();
            Button drink = MakeButton(canvas.transform, "ВОДА 0", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-815, 150), new Vector2(145, 100), Drink, new Color(0.08f, 0.28f, 0.38f, 0.92f), 19);
            waterLabel = drink.GetComponentInChildren<Text>();
            Button medkit = MakeButton(canvas.transform, "АПТЕЧКА 0", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-980, 150), new Vector2(155, 100), UseMedkit, new Color(0.27f, 0.30f, 0.27f, 0.92f), 17);
            medkitLabel = medkit.GetComponentInChildren<Text>();
            MakeLookPad(canvas.transform);
            Button sneak = MakeButton(canvas.transform, "ТИХО", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-420, 300), new Vector2(180, 105), ToggleSneak, new Color(0.16f, 0.25f, 0.18f, 0.92f), 22);
            stealthLabel = sneak.GetComponentInChildren<Text>();
            Button cameraMode = MakeButton(canvas.transform, "ИЗОМЕТРИЯ", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-155, -265), new Vector2(245, 90), ToggleCameraMode, new Color(0.12f, 0.20f, 0.24f, 0.9f), 22);
            cameraModeLabel = cameraMode.GetComponentInChildren<Text>();
            SetMessage("РИВЕРТОН • ДЕНЬ 1\nНайди припасы и выйди на связь.");
            BuildMainMenu();
        }

        private void Update()
        {
            if (GameBootstrap.Instance == null || GameBootstrap.Instance.PlayerStats == null || statusText == null) return;
            SurvivalStats s = GameBootstrap.Instance.PlayerStats;
            statusText.text = $"ЗДОРОВЬЕ  {s.Health:0}\nГОЛОД       {s.Hunger:0}\nЖАЖДА      {s.Thirst:0}\nВЫНОСЛ.    {s.Stamina:0}\nУБИЙСТВА   {GameBootstrap.Instance.Kills}\nПАТРОНЫ    {s.AmmoBoxes}";
            string objective = GameBootstrap.Instance.CurrentObjective;
            if (GameBootstrap.Instance.RadioUnlocked && GameBootstrap.Instance.Player != null)
            {
                Vector3 toRadio = GameBootstrap.Instance.RadioStationPosition - GameBootstrap.Instance.Player.transform.position;
                toRadio.y = 0f;
                float angle = (Vector3.SignedAngle(GameBootstrap.Instance.Player.transform.forward, toRadio, Vector3.up) + 360f) % 360f;
                int sector = Mathf.RoundToInt(angle / 45f) % 8;
                objective += $"\nРАДИОСТАНЦИЯ  {toRadio.magnitude:0} м  {DirectionArrows[sector]}";
            }
            else if (GameBootstrap.Instance.SchoolCampUnlocked && GameBootstrap.Instance.Player != null)
            {
                Vector3 toCamp = GameBootstrap.Instance.SchoolCampPosition - GameBootstrap.Instance.Player.transform.position;
                toCamp.y = 0f;
                float angle = (Vector3.SignedAngle(GameBootstrap.Instance.Player.transform.forward, toCamp, Vector3.up) + 360f) % 360f;
                int sector = Mathf.RoundToInt(angle / 45f) % 8;
                objective += $"\nЛАГЕРЬ  {toCamp.magnitude:0} м  {DirectionArrows[sector]}";
            }
            else if (GameBootstrap.Instance.Player != null &&
                GameBootstrap.Instance.TryGetCampObjectiveTarget(out Vector3 missionTarget, out string missionLabel))
            {
                Vector3 toTarget = missionTarget - GameBootstrap.Instance.Player.transform.position;
                toTarget.y = 0f;
                float angle = (Vector3.SignedAngle(GameBootstrap.Instance.Player.transform.forward, toTarget, Vector3.up) + 360f) % 360f;
                int sector = Mathf.RoundToInt(angle / 45f) % 8;
                objective += $"\n{missionLabel}  {toTarget.magnitude:0} м  {DirectionArrows[sector]}";
            }
            objectiveText.text = objective;
            if (sprintLabel != null) sprintLabel.text = SprintHeld ? "WALK" : "RUN";
            if (stealthLabel != null) stealthLabel.text = SneakHeld ? "СКРЫТНО" : "ТИХО";
            if (foodLabel != null) foodLabel.text = $"ЕДА {s.FoodItems}";
            if (waterLabel != null) waterLabel.text = $"ВОДА {s.WaterBottles}";
            if (medkitLabel != null) medkitLabel.text = $"АПТЕЧКА {s.Medkits}";
            if (cameraModeLabel != null && GameBootstrap.Instance.Player != null)
                cameraModeLabel.text = GameBootstrap.Instance.Player.IsIsometric ? "КАМЕРА: ИЗОМЕТРИЯ" : "КАМЕРА: 3D";
        }

        public void SetSubtitle(string value, float duration = 4f)
        {
            if (subtitleText == null) return;
            subtitleText.text = value ?? "";
            CancelInvoke(nameof(ClearSubtitle));
            if (duration > 0f) Invoke(nameof(ClearSubtitle), duration);
        }
        private void ClearSubtitle() { if (subtitleText != null) subtitleText.text = ""; }

        public void SetMessage(string value)
        {
            if (messageText != null) messageText.text = value;
            CancelInvoke(nameof(ClearMessage));
            Invoke(nameof(ClearMessage), 4f);
        }
        private void ClearMessage() { if (messageText != null) messageText.text = ""; }
        private void ToggleSprint()
        {
            SprintHeld = !SprintHeld;
            if (SprintHeld) SneakHeld = false;
            SetMessage(SprintHeld
                ? "БЕГ СОЗДАЁТ ШУМ — ЗАРАЖЁННЫЕ МОГУТ УСЛЫШАТЬ ТЕБЯ."
                : "Ты сбавил темп и движешься тише.");
        }

        private void ToggleSneak()
        {
            SneakHeld = !SneakHeld;
            if (SneakHeld) SprintHeld = false;
            SetMessage(SneakHeld
                ? "СКРЫТНОСТЬ: двигайся медленно — заражённым труднее тебя заметить."
                : "Ты снова двигаешься обычным шагом.");
        }

        private void ToggleCameraMode()
        {
            GameBootstrap.Instance?.Player?.ToggleCameraMode();
        }

        private void BuildMainMenu()
        {
            // The start screen is drawn with IMGUI so it remains visible even if
            // Canvas construction or mobile UI raycasting fails.
            menuVisible = true;
            Time.timeScale = 0f;
        }

        private void OnGUI()
        {
            bool showGameOver = GameBootstrap.Instance != null && GameBootstrap.Instance.IsGameOver;
            if (!menuVisible && !showGameOver) { DrawGameplayOverlay(); return; }

            Color previousColor = GUI.color;
            int previousDepth = GUI.depth;
            GUI.depth = -100;
            if (runtimeUiFont != null) GUI.skin.font = runtimeUiFont;
            DrawMenuBackground();

            // A new attempt after death must still be able to open the character editor.
            if (characterEditorVisible) DrawCharacterEditor();
            else DrawMainMenu(showGameOver);

            GUI.color = previousColor;
            GUI.depth = previousDepth;
        }

        private void DrawMainMenu(bool showGameOver)
        {
            float scale = Mathf.Clamp(Screen.height / 900f, 0.55f, 1.15f);
            float panelWidth = Mathf.Min(Screen.width * 0.49f, 520f * scale);
            float panelHeight = Mathf.Min(Screen.height * 0.76f, 630f * scale);
            Rect panel = new Rect(Screen.width * 0.035f,
                Screen.height - panelHeight - Screen.height * 0.055f, panelWidth, panelHeight);

            GUI.color = new Color(0.018f, 0.028f, 0.03f, 0.84f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = new Color(0.72f, 0.31f, 0.14f, 0.92f);
            GUI.DrawTexture(new Rect(panel.x, panel.y, 5f * scale, panel.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUIStyle title = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.Clamp(Mathf.RoundToInt(43f * scale), 23, 50),
                wordWrap = true
            };
            title.normal.textColor = new Color(0.97f, 0.96f, 0.89f);
            GUIStyle subtitle = new GUIStyle(title)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(18f * scale), 13, 21),
                fontStyle = FontStyle.Normal
            };
            subtitle.normal.textColor = new Color(0.78f, 0.77f, 0.69f);
            GUIStyle buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(22f * scale), 15, 25),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(22, 12, 4, 4)
            };

            GUI.Label(new Rect(panel.x + 25f * scale, panel.y + 25f * scale,
                panel.width - 45f * scale, 65f * scale),
                showGameOver ? "ТЫ ПОГИБ" : "ПОСЛЕДНИЕ ДНИ", title);
            GUI.Label(new Rect(panel.x + 27f * scale, panel.y + 88f * scale,
                panel.width - 48f * scale, 36f * scale),
                showGameOver ? "РИВЕРТОН НЕ ОТПУСКАЕТ" : "ЭПИДЕМИЯ  •  РИВЕРТОН", subtitle);
            GUI.Label(new Rect(panel.x + 27f * scale, panel.y + 129f * scale,
                panel.width - 48f * scale, 50f * scale),
                "Выживай. Ищи припасы. Не доверяй тишине.", subtitle);

            float buttonHeight = Mathf.Max(44f, 55f * scale);
            float gap = Mathf.Max(7f, 10f * scale);
            float buttonWidth = panel.width - 52f * scale;
            float startY = panel.y + panel.height * 0.36f;

            Rect newRect = new Rect(panel.x + 25f * scale, startY, buttonWidth, buttonHeight);
            Rect continueRect = new Rect(panel.x + 25f * scale, startY + buttonHeight + gap, buttonWidth, buttonHeight);
            Rect freeRect = new Rect(panel.x + 25f * scale, startY + 2f * (buttonHeight + gap), buttonWidth, buttonHeight);
            Rect settingsRect = new Rect(panel.x + 25f * scale, startY + 3f * (buttonHeight + gap), buttonWidth, buttonHeight);

            GUI.color = new Color(0.12f, 0.16f, 0.15f, 0.96f);
            GUI.DrawTexture(newRect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (GUI.Button(newRect, showGameOver ? "НОВАЯ ПОПЫТКА" : "НОВАЯ ИГРА", buttonStyle))
            {
                LoadCharacterProfile();
                characterEditorVisible = true;
                settingsVisible = false;
                return;
            }

            bool hasSave = GameBootstrap.Instance != null && GameBootstrap.Instance.HasSavedGame;
            bool oldGuiEnabled = GUI.enabled;
            GUI.enabled = oldGuiEnabled && hasSave;
            GUI.color = hasSave ? new Color(0.10f, 0.13f, 0.13f, 0.94f) : new Color(0.09f, 0.10f, 0.10f, 0.68f);
            GUI.DrawTexture(continueRect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (GUI.Button(continueRect, hasSave ? "ПРОДОЛЖИТЬ" : "ПРОДОЛЖИТЬ  •  НЕТ СОХРАНЕНИЯ", buttonStyle))
            {
                ResumeSavedGame();
                GUI.enabled = oldGuiEnabled;
                return;
            }
            GUI.enabled = oldGuiEnabled;

            GUI.color = new Color(0.10f, 0.13f, 0.13f, 0.94f);
            GUI.DrawTexture(freeRect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (GUI.Button(freeRect, "ФРИ-РУМ", buttonStyle))
            {
                StartGame(true);
                return;
            }

            GUI.color = new Color(0.10f, 0.13f, 0.13f, 0.94f);
            GUI.DrawTexture(settingsRect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (GUI.Button(settingsRect, "НАСТРОЙКИ", buttonStyle))
            {
                settingsVisible = !settingsVisible;
                return;
            }

            GUI.Label(new Rect(panel.x + 26f * scale, panel.y + panel.height - 34f * scale,
                panel.width - 50f * scale, 22f * scale), "МОБИЛЬНАЯ ВЕРСИЯ  •  0.1", subtitle);
            if (settingsVisible) DrawGraphicsSettings();
        }

        private void DrawCharacterEditor()
        {
            float scale = Mathf.Clamp(Screen.height / 900f, 0.55f, 1.1f);
            float width = Mathf.Min(Screen.width * 0.91f, 920f * scale);
            float height = Mathf.Min(Screen.height * 0.89f, 740f * scale);
            Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            GUI.color = new Color(0.018f, 0.027f, 0.029f, 0.95f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUIStyle heading = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(32f * scale), 20, 36),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            heading.normal.textColor = Color.white;
            GUIStyle label = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(18f * scale), 13, 21),
                alignment = TextAnchor.MiddleLeft
            };
            label.normal.textColor = new Color(0.84f, 0.87f, 0.82f);
            GUIStyle field = new GUIStyle(GUI.skin.textField)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(20f * scale), 14, 22)
            };
            GUIStyle action = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(18f * scale), 13, 20),
                fontStyle = FontStyle.Bold
            };

            GUI.Label(new Rect(panel.x + 28f * scale, panel.y + 22f * scale,
                width - 56f * scale, 48f * scale), "СОЗДАНИЕ ВЫЖИВШЕГО", heading);
            GUI.Label(new Rect(panel.x + 30f * scale, panel.y + 82f * scale,
                width * 0.52f, 28f * scale), "ИМЯ ПЕРСОНАЖА", label);
            GUI.SetNextControlName("LastDaysSurvivorName");
            survivorName = GUI.TextField(new Rect(panel.x + 30f * scale, panel.y + 113f * scale,
                width * 0.53f, 43f * scale), survivorName, 22, field);

            float rowX = panel.x + 30f * scale;
            float rowWidth = width * 0.57f;
            float rowHeight = 48f * scale;
            float rowGap = 9f * scale;
            float rowY = panel.y + 178f * scale;
            skinToneIndex = DrawChoiceRow(new Rect(rowX, rowY, rowWidth, rowHeight), "ЦВЕТ КОЖИ", SkinToneNames, skinToneIndex, scale, label, action);
            rowY += rowHeight + rowGap;
            hairStyleIndex = DrawChoiceRow(new Rect(rowX, rowY, rowWidth, rowHeight), "ПРИЧЁСКА", HairStyleNames, hairStyleIndex, scale, label, action);
            rowY += rowHeight + rowGap;
            hairColorIndex = DrawChoiceRow(new Rect(rowX, rowY, rowWidth, rowHeight), "ЦВЕТ ВОЛОС", HairColorNames, hairColorIndex, scale, label, action);
            rowY += rowHeight + rowGap;
            jacketColorIndex = DrawChoiceRow(new Rect(rowX, rowY, rowWidth, rowHeight), "КУРТКА", JacketColorNames, jacketColorIndex, scale, label, action);
            rowY += rowHeight + rowGap;
            pantsColorIndex = DrawChoiceRow(new Rect(rowX, rowY, rowWidth, rowHeight), "БРЮКИ", PantsColorNames, pantsColorIndex, scale, label, action);

            DrawCharacterPreview(new Rect(panel.x + width * 0.67f, panel.y + height * 0.22f,
                width * 0.27f, height * 0.56f), scale, label);
            GUI.Label(new Rect(panel.x + 30f * scale, panel.y + height - 93f * scale,
                width - 60f * scale, 26f * scale), "Внешность сохранится и будет применена к игровому персонажу.", label);
            if (!string.IsNullOrEmpty(startFailureMessage))
            {
                GUIStyle errorStyle = new GUIStyle(label);
                errorStyle.normal.textColor = new Color(1f, 0.48f, 0.36f, 1f);
                errorStyle.wordWrap = true;
                GUI.Label(new Rect(panel.x + 30f * scale, panel.y + height - 128f * scale,
                    width - 60f * scale, 34f * scale), startFailureMessage, errorStyle);
            }

            float backWidth = width * 0.26f;
            float startWidth = width * 0.37f;
            float buttonY = panel.y + height - 58f * scale;
            if (GUI.Button(new Rect(panel.x + 28f * scale, buttonY, backWidth, 42f * scale), "НАЗАД", action))
            {
                startFailureMessage = "";
                characterEditorVisible = false;
                return;
            }
            if (GUI.Button(new Rect(panel.x + width - startWidth - 28f * scale, buttonY,
                startWidth, 42f * scale), "НАЧАТЬ ВЫЖИВАНИЕ", action))
            {
                SaveCharacterProfile();
                StartGame(false);
                return;
            }
        }

        private int DrawChoiceRow(Rect area, string caption, string[] options, int selected, float scale, GUIStyle label, GUIStyle button)
        {
            GUI.Label(new Rect(area.x, area.y, area.width * 0.38f, area.height), caption, label);
            float arrowWidth = Mathf.Max(32f, 42f * scale);
            Rect left = new Rect(area.x + area.width * 0.39f, area.y + 2f * scale, arrowWidth, area.height - 4f * scale);
            Rect right = new Rect(area.x + area.width - arrowWidth, left.y, arrowWidth, left.height);
            float valueX = left.xMax + 5f * scale;
            float valueWidth = Mathf.Max(55f, right.x - valueX - 5f * scale);
            if (GUI.Button(left, "‹", button)) selected = (selected - 1 + options.Length) % options.Length;
            GUI.Label(new Rect(valueX, area.y, valueWidth, area.height), options[selected], label);
            if (GUI.Button(right, "›", button)) selected = (selected + 1) % options.Length;
            return selected;
        }

        private void DrawCharacterPreview(Rect area, float scale, GUIStyle label)
        {
            // Portrait-style survivor icon: a compact, readable avatar instead of
            // the old blocky full-body placeholder.
            GUI.color = new Color(0.035f, 0.052f, 0.052f, 1f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = new Color(0.16f, 0.20f, 0.18f, 1f);
            GUI.DrawTexture(new Rect(area.x + 7f * scale, area.y + 38f * scale,
                area.width - 14f * scale, area.height - 46f * scale), Texture2D.whiteTexture);

            float cx = area.center.x;
            float headY = area.y + area.height * 0.39f;
            float headW = Mathf.Min(area.width * 0.43f, 112f * scale);
            float headH = headW * 1.18f;
            Color[] skin = {
                new Color(0.78f, 0.62f, 0.50f), new Color(0.56f, 0.43f, 0.34f),
                new Color(0.35f, 0.25f, 0.20f), new Color(0.48f, 0.43f, 0.32f)
            };
            Color[] hair = {
                new Color(0.10f, 0.08f, 0.07f), new Color(0.39f, 0.27f, 0.16f),
                new Color(0.49f, 0.22f, 0.10f), new Color(0.53f, 0.53f, 0.48f)
            };
            Color[] jackets = {
                new Color(0.28f, 0.34f, 0.20f), new Color(0.15f, 0.25f, 0.34f),
                new Color(0.36f, 0.22f, 0.15f), new Color(0.35f, 0.37f, 0.35f)
            };

            // Shoulders and jacket collar.
            GUI.color = jackets[jacketColorIndex];
            GUI.DrawTexture(new Rect(cx - headW * 0.92f, headY + headH * 0.88f,
                headW * 1.84f, area.yMax - (headY + headH * 0.88f) - 12f * scale), Texture2D.whiteTexture);
            GUI.color = new Color(0.09f, 0.12f, 0.11f, 1f);
            GUI.DrawTexture(new Rect(cx - headW * 0.34f, headY + headH * 0.88f,
                headW * 0.68f, 12f * scale), Texture2D.whiteTexture);

            // Neck and face.
            GUI.color = skin[skinToneIndex];
            GUI.DrawTexture(new Rect(cx - headW * 0.19f, headY + headH * 0.69f,
                headW * 0.38f, headH * 0.32f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - headW * 0.5f, headY,
                headW, headH), Texture2D.whiteTexture);

            // Hair silhouette and fringe.
            GUI.color = hair[hairColorIndex];
            GUI.DrawTexture(new Rect(cx - headW * 0.53f, headY - 5f * scale,
                headW * 1.06f, headH * 0.31f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - headW * 0.53f, headY + headH * 0.12f,
                headW * 0.16f, headH * 0.48f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx + headW * 0.37f, headY + headH * 0.12f,
                headW * 0.16f, headH * 0.48f), Texture2D.whiteTexture);
            if (hairStyleIndex == 1)
                GUI.DrawTexture(new Rect(cx - headW * 0.52f, headY + headH * 0.43f,
                    headW * 0.18f, headH * 0.53f), Texture2D.whiteTexture);
            else if (hairStyleIndex == 2)
                GUI.DrawTexture(new Rect(cx - headW * 0.58f, headY - 13f * scale,
                    headW * 1.16f, 13f * scale), Texture2D.whiteTexture);

            // Eyes and a subtle mouth mark make the avatar read as a face.
            GUI.color = new Color(0.10f, 0.09f, 0.08f, 1f);
            float eyeY = headY + headH * 0.48f;
            GUI.DrawTexture(new Rect(cx - headW * 0.27f, eyeY, 5f * scale, 3f * scale), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx + headW * 0.20f, eyeY, 5f * scale, 3f * scale), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 5f * scale, headY + headH * 0.72f,
                10f * scale, 2f * scale), Texture2D.whiteTexture);

            GUI.color = Color.white;
            GUI.Label(new Rect(area.x + 8f * scale, area.y + 8f * scale,
                area.width - 16f * scale, 28f * scale), "ПОРТРЕТ ВЫЖИВШЕГО", label);
            GUI.Label(new Rect(area.x + 8f * scale, area.yMax - 29f * scale,
                area.width - 16f * scale, 22f * scale), survivorName, label);
        }

        private void LoadCharacterProfile()
        {
            survivorName = PlayerPrefs.GetString("LastDays.CharacterName", "Алекс Морозов");
            skinToneIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.SkinTone", 1), 0, SkinToneNames.Length - 1);
            hairStyleIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.HairStyle", 0), 0, HairStyleNames.Length - 1);
            hairColorIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.HairColor", 1), 0, HairColorNames.Length - 1);
            jacketColorIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.JacketColor", 0), 0, JacketColorNames.Length - 1);
            pantsColorIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.PantsColor", 0), 0, PantsColorNames.Length - 1);
        }

        private void SaveCharacterProfile()
        {
            survivorName = string.IsNullOrWhiteSpace(survivorName) ? "Алекс Морозов" : survivorName.Trim();
            PlayerPrefs.SetString("LastDays.CharacterName", survivorName);
            PlayerPrefs.SetInt("LastDays.SkinTone", skinToneIndex);
            PlayerPrefs.SetInt("LastDays.HairStyle", hairStyleIndex);
            PlayerPrefs.SetInt("LastDays.HairColor", hairColorIndex);
            PlayerPrefs.SetInt("LastDays.JacketColor", jacketColorIndex);
            PlayerPrefs.SetInt("LastDays.PantsColor", pantsColorIndex);
            PlayerPrefs.Save();
        }

        private void ResumeSavedGame()
        {
            if (GameBootstrap.Instance == null || !GameBootstrap.Instance.LoadSavedGame())
            {
                SetMessage("СОХРАНЕНИЕ НЕ НАЙДЕНО");
                return;
            }
            menuVisible = false;
            characterEditorVisible = false;
            settingsVisible = false;
            Time.timeScale = 1f;
            ResetTouchInput();
            SetMessage("СОХРАНЕНИЕ ЗАГРУЖЕНО");
            SetSubtitle("", 0f);
        }

        private void DrawMenuBackground()
        {
            Rect fullScreen = new Rect(0, 0, Screen.width, Screen.height);
            if (menuBackground != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(fullScreen, menuBackground, ScaleMode.ScaleAndCrop, true);
                GUI.color = new Color(0.015f, 0.02f, 0.025f, 0.22f);
                GUI.DrawTexture(fullScreen, Texture2D.whiteTexture);
            }
            else
            {
                GUI.color = new Color(0.018f, 0.028f, 0.035f, 1f);
                GUI.DrawTexture(fullScreen, Texture2D.whiteTexture);
                GUI.color = new Color(0.12f, 0.17f, 0.17f, 0.55f);
                GUI.DrawTexture(new Rect(0, Screen.height * 0.52f, Screen.width, Screen.height * 0.48f), Texture2D.whiteTexture);
            }
            // Cinematic atmosphere: warm sunset haze, a layered dusk gradient,
            // and edge falloff keep the menu artwork readable without hiding it.
            float horizonY = Screen.height * 0.61f;
            GUI.color = new Color(0.82f, 0.34f, 0.16f, 0.075f);
            GUI.DrawTexture(new Rect(0f, horizonY - Screen.height * 0.07f,
                Screen.width, Screen.height * 0.14f), Texture2D.whiteTexture);

            const int duskBands = 12;
            for (int i = 0; i < duskBands; i++)
            {
                float t = (i + 1f) / duskBands;
                float bandHeight = Screen.height / (float)duskBands + 1f;
                GUI.color = new Color(0.008f, 0.014f, 0.018f, 0.018f + t * 0.17f);
                GUI.DrawTexture(new Rect(0f, Screen.height - (i + 1) * bandHeight,
                    Screen.width, bandHeight), Texture2D.whiteTexture);
            }

            GUI.color = new Color(0.01f, 0.018f, 0.024f, 0.28f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width * 0.12f, Screen.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(Screen.width * 0.88f, 0f,
                Screen.width * 0.12f, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(0f, 0f, 0f, 0.34f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width * 0.62f, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void DrawGameplayOverlay()
        {
            GUI.depth = 5;
            SearchableContainer nearbyContainer = SearchableContainer.Nearby;
            WorldPickup nearbyPickup = WorldPickup.Nearby;
            if (nearbyContainer != null)
            {
                GUIStyle searchHint = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.026f), 16, 25),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = Color.white }
                };
                GUI.Label(new Rect(Screen.width - 390f, Screen.height - 155f, 360f, 34f),
                    "ОБЫСКАТЬ: " + nearbyContainer.DisplayName, searchHint);
                if (GUI.Button(new Rect(Screen.width - 300f, Screen.height - 112f, 190f, 66f), "ОБЫСКАТЬ"))
                    SearchableContainer.TrySearchNearby();
            }
            else if (nearbyPickup != null)
            {
                GUIStyle pickupHint = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.026f), 16, 25),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = Color.white }
                };
                GUI.Label(new Rect(Screen.width - 390f, Screen.height - 155f, 360f, 34f),
                    "РЯДОМ: " + nearbyPickup.DisplayName, pickupHint);
                if (GUI.Button(new Rect(Screen.width - 300f, Screen.height - 112f, 190f, 66f), "ПОДОБРАТЬ"))
                    WorldPickup.TryCollectNearby();
            }
            if (GUI.Button(new Rect(Screen.width - 92f, 174f, 78f, 48f), "НАСТР.")) settingsVisible = !settingsVisible;
            if (GUI.Button(new Rect(Screen.width - 220f, 174f, 118f, 42f), "КАРТА")) minimapVisible = !minimapVisible;
            if (GUI.Button(new Rect(Screen.width - 340f, 174f, 108f, 42f), inventoryVisible ? "ЗАКРЫТЬ" : "РЮКЗАК")) inventoryVisible = !inventoryVisible;
            if (minimapVisible && GameBootstrap.Instance != null && GameBootstrap.Instance.Player != null)
            {
                Rect map = new Rect(Screen.width - 220f, 18f, 200f, 150f);
                GUI.color = new Color(0.025f, 0.04f, 0.04f, 0.88f); GUI.DrawTexture(map, Texture2D.whiteTexture);
                GUI.color = new Color(0.38f, 0.42f, 0.37f, 0.9f);
                GUI.DrawTexture(new Rect(map.x + 8, map.center.y - 2, map.width - 16, 4), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(map.center.x - 2, map.y + 8, 4, map.height - 16), Texture2D.whiteTexture);
                Vector2 dot = WorldToMap(GameBootstrap.Instance.Player.transform.position, map);
                GUI.color = Color.green; GUI.DrawTexture(new Rect(dot.x - 5, dot.y - 5, 10, 10), Texture2D.whiteTexture);
                Vector2 radio = WorldToMap(GameBootstrap.Instance.RadioStationPosition, map);
                GUI.color = new Color(1f, 0.72f, 0.18f, 1f); GUI.DrawTexture(new Rect(radio.x - 4, radio.y - 4, 8, 8), Texture2D.whiteTexture);
                GUI.color = Color.white; GUI.Label(new Rect(map.x + 8, map.y + 5, map.width - 16, 20), "РИВЕРТОН");
            }
            if (inventoryVisible)
            {
                SurvivalStats inventory = GameBootstrap.Instance != null ? GameBootstrap.Instance.PlayerStats : null;
                Rect panel = new Rect(Screen.width * 0.5f - 230f, Screen.height * 0.5f - 190f, 460f, 380f);
                GUI.color = new Color(0.025f, 0.04f, 0.045f, 0.97f);
                GUI.DrawTexture(panel, Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUIStyle heading = new GUIStyle(GUI.skin.label) { fontSize = 25, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
                GUIStyle row = new GUIStyle(GUI.skin.label) { fontSize = 20, normal = { textColor = new Color(0.82f, 0.88f, 0.84f) } };
                GUI.Label(new Rect(panel.x + 24f, panel.y + 18f, 410f, 36f), "РЮКЗАК • СНАРЯЖЕНИЕ", heading);
                if (inventory != null)
                {
                    GUI.Label(new Rect(panel.x + 28f, panel.y + 78f, 400f, 30f), "Консервы: " + inventory.FoodItems, row);
                    GUI.Label(new Rect(panel.x + 28f, panel.y + 118f, 400f, 30f), "Бутылки воды: " + inventory.WaterBottles, row);
                    GUI.Label(new Rect(panel.x + 28f, panel.y + 158f, 400f, 30f), "Аптечки: " + inventory.Medkits, row);
                    GUI.Label(new Rect(panel.x + 28f, panel.y + 198f, 400f, 30f), "Коробки патронов: " + inventory.AmmoBoxes, row);
                    GUI.Label(new Rect(panel.x + 28f, panel.y + 246f, 400f, 28f), "Предметов: " + (inventory.FoodItems + inventory.WaterBottles + inventory.Medkits + inventory.AmmoBoxes), row);
                }
                GUI.Label(new Rect(panel.x + 28f, panel.y + 286f, 400f, 46f), "Используй кнопки ЕДА, ВОДА и АПТЕЧКА на экране.", row);
                if (GUI.Button(new Rect(panel.x + 145f, panel.y + 330f, 170f, 38f), "ЗАКРЫТЬ")) inventoryVisible = false;
            }
            if (settingsVisible) DrawGraphicsSettings();
            GUI.color = Color.white;
        }
        private void DrawGraphicsSettings()
        {
            float scale = Mathf.Clamp(Screen.height / 900f, 0.58f, 1f);
            float width = Mathf.Min(Screen.width * 0.92f, 590f * scale);
            float height = Mathf.Min(Screen.height * 0.88f, 520f * scale);
            Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            GUI.color = new Color(0.018f, 0.03f, 0.035f, 0.98f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUIStyle heading = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(27f * scale), fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            GUIStyle label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(19f * scale), normal = { textColor = new Color(0.82f, 0.88f, 0.85f) } };
            GUI.Label(new Rect(panel.x + 22f, (panel.y + 15f * scale), width - 44f, 38f), "ГРАФИКА И УПРАВЛЕНИЕ", heading);

            GUI.Label(new Rect(panel.x + 24f, (panel.y + 65f * scale), width - 48f, 28f), "Качество графики", label);
            string[] presets = { "НИЗКОЕ", "СРЕДНЕЕ", "ВЫСОКОЕ" };
            float gap = 8f;
            float buttonWidth = (width - 64f - gap * 2f) / 3f;
            for (int i = 0; i < presets.Length; i++)
            {
                Rect r = new Rect(panel.x + 24f + i * (buttonWidth + gap), (panel.y + 98f * scale), buttonWidth, 43f * scale);
                string caption = graphicsPreset == i ? "✓ " + presets[i] : presets[i];
                if (GUI.Button(r, caption)) { graphicsPreset = i; ApplyGraphicsSettings(); }
            }

            GUI.Label(new Rect(panel.x + 24f, (panel.y + 158f * scale), width - 48f, 28f), "Тени: " + (graphicsShadows && graphicsPreset > 0 ? "ВКЛ" : "ВЫКЛ"), label);
            if (GUI.Button(new Rect(panel.x + width - 180f, (panel.y + 154f * scale), 150f, 38f * scale), graphicsShadows ? "ОТКЛЮЧИТЬ" : "ВКЛЮЧИТЬ"))
            {
                graphicsShadows = !graphicsShadows;
                PlayerPrefs.SetInt("LastDays.GraphicsShadows", graphicsShadows ? 1 : 0);
                ApplyGraphicsSettings();
            }

            GUI.Label(new Rect(panel.x + 24f, panel.y + height * 0.405f, width - 48f, 26f), "Разрешение рендера: " + Mathf.RoundToInt(RenderScales[renderScaleIndex] * 100f) + "%", label);
            if (GUI.Button(new Rect(panel.x + 24f, panel.y + height * 0.455f, width - 48f, 32f * scale), "ИЗМЕНИТЬ 100 / 85 / 70%"))
            {
                renderScaleIndex = (renderScaleIndex + 1) % RenderScales.Length;
                ApplyGraphicsSettings();
            }

            GUI.Label(new Rect(panel.x + 24f, panel.y + height * 0.555f, width - 48f, 26f), "Частота кадров: " + graphicsFps + " FPS", label);
            if (GUI.Button(new Rect(panel.x + 24f, panel.y + height * 0.605f, width - 48f, 32f * scale), "ИЗМЕНИТЬ 30 / 45 / 60"))
            {
                graphicsFps = graphicsFps == 30 ? 45 : graphicsFps == 45 ? 60 : 30;
                ApplyGraphicsSettings();
            }

            GUI.Label(new Rect(panel.x + 24f, panel.y + height * 0.675f, width - 48f, 26f), "Чувствительность камеры", label);
            float sensitivity = GUI.HorizontalSlider(new Rect(panel.x + 24f, panel.y + height * 0.725f, width - 48f, 22f), LookSensitivity, 0.04f, 0.30f);
            if (!Mathf.Approximately(sensitivity, LookSensitivity)) { LookSensitivity = sensitivity; PlayerPrefs.SetFloat("LastDays.LookSensitivity", sensitivity); }

            GUI.Label(new Rect(panel.x + 24f, panel.y + height * 0.775f, width - 48f, 26f), "Громкость", label);
            float volume = GUI.HorizontalSlider(new Rect(panel.x + 24f, panel.y + height * 0.825f, width - 48f, 22f), AudioListener.volume, 0f, 1f);
            AudioListener.volume = volume;
            PlayerPrefs.SetFloat("LastDays.Volume", volume);

            if (GUI.Button(new Rect(panel.center.x - 95f, panel.y + height - 48f * scale, 190f, 36f * scale), "ГОТОВО"))
            {
                PlayerPrefs.Save();
                settingsVisible = false;
            }
        }

        private void ApplyGraphicsSettings()
        {
            graphicsPreset = Mathf.Clamp(graphicsPreset, 0, 2);
            if (graphicsFps != 30 && graphicsFps != 45 && graphicsFps != 60)
                graphicsFps = 45;
            renderScaleIndex = Mathf.Clamp(renderScaleIndex, 0, RenderScales.Length - 1);
            LookSensitivity = !float.IsNaN(LookSensitivity) && !float.IsInfinity(LookSensitivity)
                ? Mathf.Clamp(LookSensitivity, 0.04f, 0.30f) : 0.12f;
            AudioListener.volume = !float.IsNaN(AudioListener.volume) && !float.IsInfinity(AudioListener.volume)
                ? Mathf.Clamp01(AudioListener.volume) : 1f;
            QualitySettings.shadows = graphicsPreset == 0 || !graphicsShadows ? ShadowQuality.Disable : ShadowQuality.HardOnly;
            QualitySettings.shadowResolution = graphicsPreset == 2 ? ShadowResolution.High : ShadowResolution.Low;
            QualitySettings.shadowDistance = graphicsPreset == 2 ? 55f : graphicsPreset == 1 ? 32f : 0f;
            QualitySettings.antiAliasing = graphicsPreset == 2 ? 2 : 0;
            QualitySettings.pixelLightCount = graphicsPreset == 2 ? 2 : 1;
            QualitySettings.lodBias = graphicsPreset == 0 ? 0.65f : graphicsPreset == 1 ? 1f : 1.35f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = graphicsFps;
            float renderScale = RenderScales[Mathf.Clamp(renderScaleIndex, 0, RenderScales.Length - 1)];
            ScalableBufferManager.ResizeBuffers(renderScale, renderScale);
            Camera[] cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++) cameras[i].allowDynamicResolution = true;
            PlayerPrefs.SetInt("LastDays.RenderScale", renderScaleIndex);
            PlayerPrefs.SetInt("LastDays.GraphicsPreset", graphicsPreset);
            PlayerPrefs.SetInt("LastDays.GraphicsFPS", graphicsFps);
            PlayerPrefs.SetInt("LastDays.GraphicsShadows", graphicsShadows ? 1 : 0);
            PlayerPrefs.Save();
        }

        private static GUIStyle ShadowStyle(GUIStyle source)
        {
            GUIStyle shadow = new GUIStyle(source);
            shadow.normal.textColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.contentOffset = new Vector2(2f, 3f);
            return shadow;
        }

        private static Vector2 WorldToMap(Vector3 world, Rect map)
        {
            float x = Mathf.InverseLerp(-60f, 60f, world.x); float z = Mathf.InverseLerp(-60f, 60f, world.z);
            return new Vector2(map.x + 8f + x * (map.width - 16f), map.y + map.height - 8f - z * (map.height - 16f));
        }

        private void StartGame(bool freeRoam)
        {
            if (startInProgress) return;

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap == null || !bootstrap.WorldReady)
            {
                string reason = bootstrap == null
                    ? "Контроллер игры не создан."
                    : (string.IsNullOrEmpty(bootstrap.WorldStartupError) ? "Игровой мир ещё не готов." : bootstrap.WorldStartupError);
                startFailureMessage = "ОШИБКА ЗАПУСКА: " + reason;
                SetMessage("НЕ УДАЛОСЬ ЗАПУСТИТЬ ИГРУ\n" + reason);
                Debug.LogError("[LastDays] Start request rejected: " + reason);
                characterEditorVisible = true;
                menuVisible = true;
                Time.timeScale = 0f;
                return;
            }

            try
            {
                SaveCharacterProfile();
                startInProgress = true;
                startFailureMessage = "";
                SetMessage("ПОДГОТОВКА ПЕРСОНАЖА...");
                StartCoroutine(CompleteStartGame(bootstrap, freeRoam));
            }
            catch (System.Exception exception)
            {
                startInProgress = false;
                ShowStartFailure(exception);
            }
        }

        private System.Collections.IEnumerator CompleteStartGame(GameBootstrap bootstrap, bool freeRoam)
        {
            System.Exception failure = null;
            try
            {
                // Finish rebuilding the survivor rig before resetting the world
                // and starting the prologue. Previously both operations ran in
                // parallel and could invalidate the player's cached animation rig.
                bootstrap.ApplyCharacterAppearance();
            }
            catch (System.Exception exception)
            {
                failure = exception;
            }

            if (failure != null)
            {
                startInProgress = false;
                ShowStartFailure(failure);
                yield break;
            }

            int waitFrames = 0;
            while (bootstrap.AppearanceRebuildPending && waitFrames < 120)
            {
                waitFrames++;
                yield return null;
            }

            try
            {
                if (bootstrap.AppearanceRebuildPending)
                    throw new System.TimeoutException("Не удалось подготовить модель персонажа за отведённое время.");

                if (GameBootstrap.Instance != bootstrap || !bootstrap.WorldReady)
                    throw new System.InvalidOperationException("Игровой мир перестал быть доступен во время запуска.");

                bootstrap.StartNewGame(freeRoam);

                startInProgress = false;
                startFailureMessage = "";
                ResetTouchInput();
                menuVisible = false;
                characterEditorVisible = false;
                settingsVisible = false;
                Time.timeScale = 1f;
                SetMessage(freeRoam ? "СВОБОДНЫЙ РЕЖИМ\nИсследуй Ривертон и выживай." : "РИВЕРТОН • ДЕНЬ 1\nНайди припасы и выйди на связь.");
                if (freeRoam) SetSubtitle("", 0f);
                else SetSubtitle("АЛЕКС: Ривертон молчит уже сутки. Нужно найти припасы и понять, кто ещё выжил.", 6f);
            }
            catch (System.Exception exception)
            {
                startInProgress = false;
                ShowStartFailure(exception);
            }
        }

        private void ShowStartFailure(System.Exception exception)
        {
            startFailureMessage = "ОШИБКА: " + exception.GetType().Name + " — " + exception.Message;
            Debug.LogError("[LastDays] New game startup failed: " + exception);
            characterEditorVisible = true;
            menuVisible = true;
            Time.timeScale = 0f;
            SetMessage(startFailureMessage);
        }

        private void Eat()
        {
            SurvivalStats stats = GameBootstrap.Instance != null ? GameBootstrap.Instance.PlayerStats : null;
            SetMessage(stats != null && stats.TryEat()
                ? "Ты поел. Голод немного отступил."
                : "Еды нет или ты пока не голоден.");
        }

        private void Drink()
        {
            SurvivalStats stats = GameBootstrap.Instance != null ? GameBootstrap.Instance.PlayerStats : null;
            SetMessage(stats != null && stats.TryDrink()
                ? "Ты сделал несколько глотков воды."
                : "Воды нет или жажда пока не мучает.");
        }

        private void UseMedkit()
        {
            SurvivalStats stats = GameBootstrap.Instance != null ? GameBootstrap.Instance.PlayerStats : null;
            SetMessage(stats != null && stats.TryUseMedkit()
                ? "Аптечка использована. Здоровье восстановлено."
                : "Аптечки нет или здоровье уже в норме.");
        }

        private static Text MakeText(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = new Vector2(anchorMin.x == 0.5f ? 0.5f : anchorMin.x, 1f);
            rt.anchoredPosition = position; rt.sizeDelta = size;
            Text text = go.AddComponent<Text>();
            text.font = runtimeUiFont != null ? runtimeUiFont : Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = fontSize; text.color = Color.white; text.alignment = alignment;
            text.fontStyle = FontStyle.Bold; text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static RectTransform MakePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position; rt.sizeDelta = size;
            Image image = go.AddComponent<Image>(); image.color = color;
            return rt;
        }

        private static Button MakeButton(Transform parent, string label, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction action, Color color, int fontSize)
        {
            RectTransform rt = MakePanel(parent, label + " Button", anchorMin, anchorMax, position, size, color);
            Button button = rt.gameObject.AddComponent<Button>();
            button.onClick.AddListener(action);
            GameObject textObject = new GameObject("Label");
            textObject.transform.SetParent(rt, false);
            RectTransform textRt = textObject.AddComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero; textRt.anchorMax = Vector2.one; textRt.offsetMin = Vector2.zero; textRt.offsetMax = Vector2.zero;
            Text text = textObject.AddComponent<Text>();
            text.font = runtimeUiFont != null ? runtimeUiFont : Resources.GetBuiltinResource<Font>("Arial.ttf"); text.text = label;
            text.fontSize = fontSize; text.fontStyle = FontStyle.Bold; text.alignment = TextAnchor.MiddleCenter; text.color = Color.white;
            return button;
        }

        private static void MakeLookPad(Transform parent)
        {
            RectTransform rt = MakePanel(parent, "Camera Look Pad", new Vector2(0.5f, 0), new Vector2(1, 1), new Vector2(0, 0), Vector2.zero, new Color(1, 1, 1, 0.001f));
            rt.SetAsFirstSibling();
            rt.offsetMin = new Vector2(0, 0); rt.offsetMax = new Vector2(0, 0);
            rt.gameObject.AddComponent<LookPad>();
        }
    }

    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private RectTransform background;
        private RectTransform knob;
        private int activePointerId = int.MinValue;
        public void Initialize()
        {
            background = GetComponent<RectTransform>();
            GameObject knobObject = new GameObject("Knob");
            knobObject.transform.SetParent(transform, false);
            knob = knobObject.AddComponent<RectTransform>();
            knob.sizeDelta = new Vector2(105, 105);
            knob.anchorMin = knob.anchorMax = new Vector2(0.5f, 0.5f);
            Image image = knobObject.AddComponent<Image>();
            image.color = new Color(0.8f, 0.86f, 0.88f, 0.72f);
            // The background owns pointer events; the knob is visual only.
            image.raycastTarget = false;
            Image backgroundImage = GetComponent<Image>();
            if (backgroundImage != null) backgroundImage.raycastTarget = true;
        }
        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != int.MinValue) return;
            activePointerId = eventData.pointerId;
            OnDrag(eventData);
        }
        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            ApplyScreenPosition(eventData.position, eventData.pressEventCamera);
        }

        private void Update()
        {
            if (background == null || knob == null) return;

            // Do not depend on EventSystem.OnPointerDown: acquire a finger directly
            // when it begins inside the joystick, then keep polling that same finger.
            if (activePointerId == int.MinValue)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.phase != TouchPhase.Began) continue;
                    if (!RectTransformUtility.RectangleContainsScreenPoint(background, touch.position, null)) continue;
                    activePointerId = touch.fingerId;
                    ApplyScreenPosition(touch.position, null);
                    return;
                }
                return;
            }

            // Negative pointer IDs are mouse pointers; let EventSystem drive them
            // in the Editor instead of clearing them through the touch-only poller.
            if (activePointerId < 0) return;

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.fingerId != activePointerId) continue;
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                {
                    ResetPointer();
                    return;
                }
                ApplyScreenPosition(touch.position, null);
                return;
            }

            // The finger disappeared without an Ended callback (for example after
            // an app focus change). Release the stick rather than leaving movement stuck.
            ResetPointer();
        }

        private void ApplyScreenPosition(Vector2 screenPosition, Camera eventCamera)
        {
            if (background == null || knob == null) return;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background, screenPosition, eventCamera, out local))
                return;
            float radius = Mathf.Min(background.rect.width, background.rect.height) * 0.36f;
            Vector2 clamped = Vector2.ClampMagnitude(local, radius);
            knob.anchoredPosition = clamped;
            MobileHUD.SetMove(clamped / Mathf.Max(1f, radius));
        }
        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            activePointerId = int.MinValue;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            MobileHUD.SetMove(Vector2.zero);
        }

        private void OnDisable()
        {
            ResetPointer();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ResetPointer();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetPointer();
        }

        private void ResetPointer()
        {
            activePointerId = int.MinValue;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            MobileHUD.SetMove(Vector2.zero);
        }
    }

    public sealed class LookPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private Vector2 last;
        private int activePointerId = int.MinValue;
        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != int.MinValue) return;
            activePointerId = eventData.pointerId;
            last = eventData.position;
        }
        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            Vector2 current = eventData.position;
            MobileHUD.AddLook(Vector2.ClampMagnitude(current - last, 120f));
            last = current;
        }
        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
                ResetPointer();
        }

        private void Update()
        {
            // Recover if Android drops PointerUp when a finger disappears or the
            // system briefly interrupts touch delivery. Keep mouse input in Editor.
            if (activePointerId < 0) return;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.fingerId != activePointerId) continue;
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    ResetPointer();
                return;
            }
            ResetPointer();
        }

        private void OnDisable() { ResetPointer(); }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ResetPointer();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetPointer();
        }

        private void ResetPointer()
        {
            activePointerId = int.MinValue;
            last = Vector2.zero;
            MobileHUD.ResetLookInput();
        }
    }
}
