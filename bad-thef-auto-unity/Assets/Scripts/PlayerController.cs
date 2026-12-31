using UnityEngine;

namespace BadThefAuto
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 5.5f;
        [SerializeField] private float turnSpeed = 540f;
        private Rigidbody body;
        private MobileJoystick mobileJoystick;
        private Vector3 movement;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            mobileJoystick = GetComponent<MobileJoystick>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        private void Update()
        {
            Vector2 input = mobileJoystick != null ? mobileJoystick.Value : Vector2.zero;
            if (input.sqrMagnitude < 0.001f)
                input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

            input = Vector2.ClampMagnitude(input, 1f);
            movement = new Vector3(input.x, 0f, input.y);
            if (movement.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(movement, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, target, turnSpeed * Time.deltaTime);
            }
        }

        private void FixedUpdate()
        {
            Vector3 velocity = movement * moveSpeed;
            body.velocity = new Vector3(velocity.x, body.velocity.y, velocity.z);
        }
    }

    public sealed class FollowCamera : MonoBehaviour
    {
        public Transform Target { get; set; }
        [SerializeField] private Vector3 offset = new Vector3(0f, 5f, -7f);
        [SerializeField] private float followSharpness = 7f;
        [SerializeField] private float collisionPadding = 0.25f;

        private void LateUpdate()
        {
            if (Target == null) return;
            Vector3 focus = Target.position + Vector3.up * 0.8f;
            Vector3 desired = Target.position + offset;
            Vector3 direction = desired - focus;
            float distance = direction.magnitude;

            if (distance > 0.01f && Physics.SphereCast(
                focus, 0.2f, direction.normalized, out RaycastHit hit,
                distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                desired = focus + direction.normalized * Mathf.Max(0.5f, hit.distance - collisionPadding);

            transform.position = Vector3.Lerp(
                transform.position, desired, 1f - Mathf.Exp(-followSharpness * Time.deltaTime));
            transform.LookAt(focus);
        }
    }
}
