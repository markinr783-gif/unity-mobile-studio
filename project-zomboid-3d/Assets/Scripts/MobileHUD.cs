using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace LastDays
{
    public sealed class MobileHUD : MonoBehaviour
    {
        public static Vector2 MoveInput { get; private set; }
        public static bool SprintHeld { get; private set; }
        private static Vector2 lookDelta;
        private static readonly string[] DirectionArrows = { "↑", "↗", "→", "↘", "↓", "↙", "←", "↖" };
        private Text statusText;
        private Text objectiveText;
        private Text messageText;
        private Text sprintLabel;
        private Text foodLabel;
        private Text waterLabel;
        private Text medkitLabel;
        private Text cameraModeLabel;
        private GameObject mainMenu;
        private Transform canvasRoot;

        public static Vector2 ConsumeLookDelta()
        {
            Vector2 value = lookDelta;
            lookDelta = Vector2.zero;
            return value;
        }

        public static void SetMove(Vector2 value) { MoveInput = Vector2.ClampMagnitude(value, 1f); }
        public static void AddLook(Vector2 value) { lookDelta += value; }

        public void Build()
        {
            MoveInput = Vector2.zero;
            SprintHeld = false;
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
            if (FindObjectOfType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            statusText = MakeText(canvas.transform, "STATUS", new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -25), new Vector2(560, 210), 28, TextAnchor.UpperLeft);
            objectiveText = MakeText(canvas.transform, "OBJECTIVE", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(900, 125), 28, TextAnchor.UpperCenter);
            messageText = MakeText(canvas.transform, "MESSAGE", new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(1000, 80), 34, TextAnchor.MiddleCenter);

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
            Button cameraMode = MakeButton(canvas.transform, "ИЗОМЕТРИЯ", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-155, -155), new Vector2(245, 90), ToggleCameraMode, new Color(0.12f, 0.20f, 0.24f, 0.9f), 22);
            cameraModeLabel = cameraMode.GetComponentInChildren<Text>();
            SetMessage("РИВЕРТОН • ДЕНЬ 1\nНайди припасы и выйди на связь.");
            BuildMainMenu();
        }

        private void Update()
        {
            if (GameBootstrap.Instance == null || statusText == null) return;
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
            objectiveText.text = objective;
            if (sprintLabel != null) sprintLabel.text = SprintHeld ? "WALK" : "RUN";
            if (foodLabel != null) foodLabel.text = $"ЕДА {s.FoodItems}";
            if (waterLabel != null) waterLabel.text = $"ВОДА {s.WaterBottles}";
            if (medkitLabel != null) medkitLabel.text = $"АПТЕЧКА {s.Medkits}";
            if (cameraModeLabel != null && GameBootstrap.Instance.Player != null)
                cameraModeLabel.text = GameBootstrap.Instance.Player.IsIsometric ? "КАМЕРА: ИЗОМЕТРИЯ" : "КАМЕРА: 3D";
        }

        public void SetMessage(string value)
        {
            if (messageText != null) messageText.text = value;
            CancelInvoke(nameof(ClearMessage));
            Invoke(nameof(ClearMessage), 4f);
        }
        private void ClearMessage() { if (messageText != null) messageText.text = ""; }
        private void ToggleSprint() { SprintHeld = !SprintHeld; }

        private void ToggleCameraMode()
        {
            GameBootstrap.Instance?.Player?.ToggleCameraMode();
        }

        private void BuildMainMenu()
        {
            Time.timeScale = 0f;

            // Full-screen overlay guarantees the menu is above the HUD and game world.
            RectTransform overlay = MakePanel(canvasRoot, "Main Menu Overlay",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.015f, 0.025f, 0.03f, 0.94f));
            overlay.offsetMin = Vector2.zero;
            overlay.offsetMax = Vector2.zero;
            mainMenu = overlay.gameObject;

            RectTransform panel = MakePanel(mainMenu.transform, "Main Menu Card",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(820, 560),
                new Color(0.035f, 0.055f, 0.06f, 1f));

            MakeText(panel, "GAME TITLE", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -85), new Vector2(740, 100), 52, TextAnchor.MiddleCenter).text = "ПОСЛЕДНИЕ ДНИ";
            MakeText(panel, "GAME SUBTITLE", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -175), new Vector2(740, 70), 25, TextAnchor.MiddleCenter).text = "ЭПИДЕМИЯ • РИВЕРТОН";
            MakeText(panel, "MENU DESCRIPTION", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 35), new Vector2(680, 100), 24, TextAnchor.MiddleCenter).text = "Собирай припасы. Избегай заражённых.\nНайди источник радиосигнала.";
            MakeButton(panel, "НАЧАТЬ ИГРУ", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 105), new Vector2(420, 105), StartGame, new Color(0.22f, 0.42f, 0.28f, 1f), 30);
            MakeText(panel, "MENU FOOTER", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 35), new Vector2(700, 45), 17, TextAnchor.MiddleCenter).text = "МОБИЛЬНАЯ ВЕРСИЯ • НАЖМИ, ЧТОБЫ НАЧАТЬ";

            Canvas.ForceUpdateCanvases();
            mainMenu.SetActive(true);
            mainMenu.transform.SetAsLastSibling();
        }

        private void StartGame()
        {
            if (mainMenu != null) mainMenu.SetActive(false);
            Time.timeScale = 1f;
            SetMessage("РИВЕРТОН • ДЕНЬ 1\nНайди припасы и выйди на связь.");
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
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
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
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); text.text = label;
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
        public void Initialize()
        {
            background = GetComponent<RectTransform>();
            GameObject knobObject = new GameObject("Knob");
            knobObject.transform.SetParent(transform, false);
            knob = knobObject.AddComponent<RectTransform>();
            knob.sizeDelta = new Vector2(105, 105);
            knob.anchorMin = knob.anchorMax = new Vector2(0.5f, 0.5f);
            Image image = knobObject.AddComponent<Image>(); image.color = new Color(0.8f, 0.86f, 0.88f, 0.72f);
        }
        public void OnPointerDown(PointerEventData eventData) { OnDrag(eventData); }
        public void OnDrag(PointerEventData eventData)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(background, eventData.position, eventData.pressEventCamera, out local);
            float radius = background.sizeDelta.x * 0.36f;
            Vector2 clamped = Vector2.ClampMagnitude(local, radius);
            knob.anchoredPosition = clamped;
            MobileHUD.SetMove(clamped / Mathf.Max(1f, radius));
        }
        public void OnPointerUp(PointerEventData eventData) { knob.anchoredPosition = Vector2.zero; MobileHUD.SetMove(Vector2.zero); }
    }

    public sealed class LookPad : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        private Vector2 last;
        public void OnPointerDown(PointerEventData eventData) { last = eventData.position; }
        public void OnDrag(PointerEventData eventData)
        {
            Vector2 current = eventData.position;
            MobileHUD.AddLook(current - last);
            last = current;
        }
    }
}
