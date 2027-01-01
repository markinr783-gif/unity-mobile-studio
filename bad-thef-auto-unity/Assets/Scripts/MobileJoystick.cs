using UnityEngine;

namespace BadThefAuto
{
    /// <summary>On-screen movement stick for Android and mouse testing in the Editor.</summary>
    public sealed class MobileJoystick : MonoBehaviour
    {
        [SerializeField] private float radius = 48f;
        [SerializeField] private float deadZone = 0.12f;
        [SerializeField] private bool showSprintButton = true;
        private int activeFingerId = -1;
        private bool mouseActive;
        private Vector2 value;

        public Vector2 Value => value;
        public bool IsSprinting { get; private set; }

        public void SetSprintButtonVisible(bool visible)
        {
            showSprintButton = visible;
            if (!visible) IsSprinting = false;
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

            IsSprinting = false;
            if (showSprintButton)
            {
                float buttonWidth = Mathf.Clamp(Screen.width * 0.17f, 112f, 176f);
                float buttonHeight = Mathf.Clamp(Screen.height * 0.075f, 48f, 68f);
                var sprintRect = new Rect(
                    Screen.width - buttonWidth - 22f,
                    Screen.height - buttonHeight - 24f,
                    buttonWidth, buttonHeight);
                IsSprinting = GUI.RepeatButton(sprintRect, "SPRINT");
            }
        }
    }
}
