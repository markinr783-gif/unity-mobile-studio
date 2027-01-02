using UnityEngine;

namespace BadThefAuto
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CarController : MonoBehaviour
    {
        [SerializeField] private float acceleration = 12f;
        [SerializeField] private float reverseAcceleration = 7f;
        [SerializeField] private float maximumSpeed = 22f;
        [SerializeField] private float steeringRate = 58f;
        [SerializeField] private float coastDeceleration = 1.8f;
        [SerializeField] private float brakingDeceleration = 18f;

        private Rigidbody body;
        private MobileJoystick joystick;

        public float SpeedKmh => body != null ? body.linearVelocity.magnitude * 3.6f : 0f;

        private GUIStyle speedometerStyle;

        public void Initialize(MobileJoystick control)
        {
            joystick = control;
            if (joystick != null)
            {
                joystick.SetSprintButtonVisible(false);
                joystick.SetInteractButtonVisible(false);
                joystick.SetBrakeButtonVisible(true);
            }
            body = GetComponent<Rigidbody>();
            body.mass = 1350f;
            body.constraints = RigidbodyConstraints.FreezeRotationX |
                               RigidbodyConstraints.FreezeRotationZ;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void FixedUpdate()
        {
            if (body == null) body = GetComponent<Rigidbody>();
            Vector2 input = joystick != null ? joystick.Value : Vector2.zero;
            float throttle = input.y;
            float steering = input.x;

            if (Mathf.Abs(throttle) < 0.05f)
            {
                throttle = 0f;
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) throttle = 1f;
                else if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) throttle = -0.55f;
            }
            if (Mathf.Abs(steering) < 0.05f)
            {
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) steering = -1f;
                else if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) steering = 1f;
            }

            Vector3 planarVelocity = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
            float forwardSpeed = Vector3.Dot(planarVelocity, transform.forward);
            float newSpeed;
            bool braking = joystick != null && joystick.IsBraking;
            if (braking)
            {
                newSpeed = Mathf.MoveTowards(
                    forwardSpeed, 0f, brakingDeceleration * Time.fixedDeltaTime);
            }
            else if (Mathf.Abs(throttle) < 0.001f)
            {
                newSpeed = Mathf.MoveTowards(
                    forwardSpeed, 0f, coastDeceleration * Time.fixedDeltaTime);
            }
            else
            {
                float force = throttle >= 0f ? acceleration : reverseAcceleration;
                newSpeed = Mathf.Clamp(
                    forwardSpeed + throttle * force * Time.fixedDeltaTime,
                    -maximumSpeed * 0.35f, maximumSpeed);
            }

            float turnFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 2.2f);
            float reverseFactor = forwardSpeed < -0.1f ? -1f : 1f;
            Quaternion turn = Quaternion.Euler(0f,
                steering * steeringRate * turnFactor * reverseFactor * Time.fixedDeltaTime, 0f);
            body.MoveRotation(body.rotation * turn);
            Vector3 velocity = transform.forward * newSpeed;
            body.linearVelocity = new Vector3(velocity.x, body.linearVelocity.y, velocity.z);
        }

        private void OnGUI()
        {
            if (body == null) return;

            if (speedometerStyle == null)
            {
                speedometerStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                    fontSize = Mathf.Clamp(Screen.width / 72, 14, 24)
                };
                speedometerStyle.normal.textColor = Color.white;
            }

            float width = Mathf.Clamp(Screen.width * 0.16f, 122f, 170f);
            float height = Mathf.Clamp(Screen.height * 0.075f, 48f, 60f);
            Rect panel = new Rect(Screen.width - width - 18f, 18f, width, height);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(panel, Mathf.RoundToInt(SpeedKmh) + " KM/H", speedometerStyle);
        }
    }
}
