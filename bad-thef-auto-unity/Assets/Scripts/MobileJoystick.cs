using UnityEngine;

namespace BadThefAuto
{
    /// <summary>On-screen movement and action controls for Android and Editor testing.</summary>
    public sealed class MobileJoystick : MonoBehaviour
    {
        [SerializeField] private float radius = 48f;
        [SerializeField] private float deadZone = 0.12f;
        [SerializeField] private bool showSprintButton = true;
        [SerializeField] private bool showInteractButton = true;
        [SerializeField] private bool showBrakeButton;
        private int activeFingerId = -1;
        private bool mouseActive;
        private bool interactPressed;
        private Vector2 value;

        public Vector2 Value => value;
        public bool IsSprinting { get; private set; }
        public bool IsBraking { get; private set; }

        public void SetBrakeButtonVisible(bool visible)
        {
            showBrakeButton = visible;
            if (!visible) IsBraking = false;
        }

        public void SetSprintButtonVisible(bool visible)
        {
            showSprintButton = visible;
            if (!visible) IsSprinting = false;
        }

        public void SetInteractButtonVisible(bool visible)
        {
            showInteractButton = visible;
            if (!visible) interactPressed = false;
        }

        public bool ConsumeInteractPressed()
        {
            bool pressed = interactPressed;
            interactPressed = false;
            return pressed;
        }

        private Rect StickRect => new Rect(18f, Screen.height - 130f, 112f, 112f);
        private Vector2 Center => new Vector2(74f, Screen.height - 74f);

        private void Update()
        {
            bool foundFinger = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                Vector2 guiPosition = new Vector2(touch.position.x, Screen.height - touch.position.y);
                if (activeFingerId == -1 && touch.phase == TouchPhase.Began && StickRect.Contains(guiPosition))
                    activeFingerId = touch.fingerId;

                if (touch.fingerId != activeFingerId) continue;
                foundFinger = true;
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                {
                    activeFingerId = -1;
                    value = Vector2.zero;
                }
                else SetValue(guiPosition);
                break;
            }

            if (activeFingerId != -1 && !foundFinger)
            {
                activeFingerId = -1;
                value = Vector2.zero;
            }

#if UNITY_EDITOR
            Vector2 mouseGui = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (Input.GetMouseButtonDown(0) && StickRect.Contains(mouseGui)) mouseActive = true;
            if (mouseActive && Input.GetMouseButton(0)) SetValue(mouseGui);
            if (Input.GetMouseButtonUp(0))
            {
                mouseActive = false;
                if (activeFingerId == -1) value = Vector2.zero;
            }
#endif
        }

        private void SetValue(Vector2 guiPosition)
        {
            value = Vector2.ClampMagnitude((guiPosition - Center) / radius, 1f);
            if (value.magnitude < deadZone) value = Vector2.zero;
        }

        private void OnGUI()
        {
            GUI.Box(StickRect, "MOVE");
            Vector2 knob = Center + value * radius;
            GUI.Box(new Rect(knob.x - 24f, knob.y - 24f, 48f, 48f), "");

            // Keep the touch controls compact so they do not cover the driving view.
            float buttonWidth = Mathf.Clamp(Screen.width * 0.13f, 92f, 142f);
            float buttonHeight = Mathf.Clamp(Screen.height * 0.065f, 42f, 56f);
            float buttonX = Screen.width - buttonWidth - 18f;

            if (showInteractButton)
            {
                var interactRect = new Rect(
                    buttonX, Screen.height - buttonHeight * 2f - 30f,
                    buttonWidth, buttonHeight);
                if (GUI.Button(interactRect, "ACTION"))
                    interactPressed = true;
            }

            IsSprinting = false;
            IsBraking = false;
            var lowerButtonRect = new Rect(
                buttonX, Screen.height - buttonHeight - 18f,
                buttonWidth, buttonHeight);
            if (showSprintButton)
                IsSprinting = GUI.RepeatButton(lowerButtonRect, "SPRINT");
            else if (showBrakeButton)
                IsBraking = GUI.RepeatButton(lowerButtonRect, "BRAKE");
        }
    }
}