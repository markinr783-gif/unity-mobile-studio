using UnityEngine;

namespace BadThefAuto
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 5.2f;
        [SerializeField] private float sprintMultiplier = 1.48f;
        [SerializeField] private float turnSpeed = 540f;
        [SerializeField] private float acceleration = 20f;

        private Rigidbody body;
        private MobileJoystick mobileJoystick;
        private Vector3 desiredDirection;
        private Transform leftLeg, rightLeg, leftArm, rightArm;
        private float animationPhase;
        private float animationBlend;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            mobileJoystick = GetComponent<MobileJoystick>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                switch (child.name)
                {
                    case "Left leg": leftLeg = child; break;
                    case "Right leg": rightLeg = child; break;
                    case "Left arm": leftArm = child; break;
                    case "Right arm": rightArm = child; break;
                }
            }
        }

        private void Update()
        {
            Vector2 input = mobileJoystick != null ? mobileJoystick.Value : Vector2.zero;
            if (input.sqrMagnitude < 0.001f)
            {
                input = Vector2.zero;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) input.x -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) input.x += 1f;
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) input.y += 1f;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) input.y -= 1f;
            }

            input = Vector2.ClampMagnitude(input, 1f);
            Transform cameraTransform = Camera.main != null ? Camera.main.transform : null;
            Vector3 forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
            Vector3 right = cameraTransform != null ? cameraTransform.right : Vector3.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();

            desiredDirection = (forward * input.y + right * input.x).normalized;
            if (desiredDirection.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(desiredDirection, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, target, turnSpeed * Time.deltaTime);
            }
        }

        private void LateUpdate()
        {
            float movement = Mathf.Clamp01(desiredDirection.magnitude);
            animationBlend = Mathf.MoveTowards(animationBlend, movement, Time.deltaTime * 7f);
            animationPhase += Time.deltaTime * (Input.GetKey(KeyCode.LeftShift) ? 11f : 7.5f);
            float swing = Mathf.Sin(animationPhase) * 34f * animationBlend;
            ApplyLimbSwing(leftLeg, swing);
            ApplyLimbSwing(rightLeg, -swing);
            ApplyLimbSwing(leftArm, -swing * 0.72f);
            ApplyLimbSwing(rightArm, swing * 0.72f);
        }

        private void ApplyLimbSwing(Transform limb, float angle)
        {
            if (limb == null) return;
            Quaternion target = Quaternion.Euler(angle, 0f, 0f);
            limb.localRotation = Quaternion.Slerp(
                limb.localRotation, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
        }

        private void FixedUpdate()
        {
            float speed = moveSpeed;
            if (Input.GetKey(KeyCode.LeftShift) ||
                (mobileJoystick != null && mobileJoystick.IsSprinting))
                speed *= sprintMultiplier;
            Vector3 targetVelocity = desiredDirection * speed;
            Vector3 currentVelocity = body.linearVelocity;
            Vector3 horizontal = Vector3.MoveTowards(
                new Vector3(currentVelocity.x, 0f, currentVelocity.z),
                targetVelocity, acceleration * Time.fixedDeltaTime);
            body.linearVelocity = new Vector3(horizontal.x, currentVelocity.y, horizontal.z);
        }
    }

    public sealed class FollowCamera : MonoBehaviour
    {
        public Transform Target { get; set; }
        [SerializeField] private Vector3 offset = new Vector3(0f, 5.2f, -7.5f);
        [SerializeField] private float followSharpness = 7f;
        [SerializeField] private float collisionPadding = 0.28f;

        public void SetOffset(Vector3 newOffset)
        {
            offset = newOffset;
        }

        private void LateUpdate()
        {
            if (Target == null) return;
            Vector3 focus = Target.position + Vector3.up * 1.15f;
            Vector3 desired = Target.TransformPoint(offset);
            Vector3 direction = desired - focus;
            float distance = direction.magnitude;

            if (distance > 0.01f && Physics.SphereCast(
                focus, 0.22f, direction.normalized, out RaycastHit hit,
                distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                desired = focus + direction.normalized *
                    Mathf.Max(0.65f, hit.distance - collisionPadding);
            }

            transform.position = Vector3.Lerp(
                transform.position, desired,
                1f - Mathf.Exp(-followSharpness * Time.deltaTime));
            transform.LookAt(focus);
        }
    }
}
