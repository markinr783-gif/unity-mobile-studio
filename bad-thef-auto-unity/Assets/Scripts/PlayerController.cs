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
        private Quaternion desiredRotation;
        private Transform leftLeg, rightLeg, leftArm, rightArm;
        private Quaternion leftLegRest, rightLegRest, leftArmRest, rightArmRest;
        private float animationPhase;
        private float animationBlend;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            mobileJoystick = GetComponent<MobileJoystick>();
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            desiredRotation = body.rotation;
        }

        // GameWorld calls this after constructing the character hierarchy.
        // Awake runs when PlayerController is added, before the limb pivots exist.
        public void InitializeAnimationRig()
        {
            leftLeg = FindLimb("Left leg");
            rightLeg = FindLimb("Right leg");
            leftArm = FindLimb("Left arm");
            rightArm = FindLimb("Right arm");

            leftLegRest = leftLeg != null ? leftLeg.localRotation : Quaternion.identity;
            rightLegRest = rightLeg != null ? rightLeg.localRotation : Quaternion.identity;
            leftArmRest = leftArm != null ? leftArm.localRotation : Quaternion.identity;
            rightArmRest = rightArm != null ? rightArm.localRotation : Quaternion.identity;
        }

        private Transform FindLimb(string limbName)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child != transform && child.name == limbName)
                    return child;
            }
            return null;
        }

        // Keep the physics body and the controller's cached facing direction in
        // sync when a saved checkpoint is restored.
        public void SetFacingRotation(Quaternion rotation)
        {
            desiredRotation = rotation;
            if (body == null) body = GetComponent<Rigidbody>();
            transform.rotation = rotation;
            if (body != null)
            {
                body.rotation = rotation;
                body.angularVelocity = Vector3.zero;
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
            Vector3 forward = cameraTransform != null ? cameraTransform.forward : transform.forward;
            Vector3 right = cameraTransform != null ? cameraTransform.right : transform.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();

            // Preserve the joystick's analog magnitude. Normalizing here made even
            // a tiny touch produce full-speed movement on mobile.
            desiredDirection = Vector3.ClampMagnitude(
                forward * input.y + right * input.x, 1f);
            if (desiredDirection.sqrMagnitude > 0.001f)
                desiredRotation = Quaternion.LookRotation(
                    desiredDirection.normalized, Vector3.up);
        }

        private void LateUpdate()
        {
            bool sprinting = Input.GetKey(KeyCode.LeftShift) ||
                (mobileJoystick != null && mobileJoystick.IsSprinting);
            float movement = Mathf.Clamp01(desiredDirection.magnitude);
            animationBlend = Mathf.MoveTowards(animationBlend, movement, Time.deltaTime * 7f);
            animationPhase += Time.deltaTime * (sprinting ? 12.5f : 8.2f);

            float stride = (sprinting ? 43f : 31f) * animationBlend;
            float swing = Mathf.Sin(animationPhase) * stride;
            ApplyLimbSwing(leftLeg, leftLegRest, swing);
            ApplyLimbSwing(rightLeg, rightLegRest, -swing);
            ApplyLimbSwing(leftArm, leftArmRest, -swing * 0.72f);
            ApplyLimbSwing(rightArm, rightArmRest, swing * 0.72f);
        }

        private void ApplyLimbSwing(Transform limb, Quaternion restRotation, float angle)
        {
            if (limb == null) return;
            Quaternion target = restRotation * Quaternion.Euler(angle, 0f, 0f);
            limb.localRotation = Quaternion.Slerp(
                limb.localRotation, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
        }

        private void FixedUpdate()
        {
            body.MoveRotation(Quaternion.RotateTowards(
                body.rotation, desiredRotation, turnSpeed * Time.fixedDeltaTime));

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
        // Reused non-alloc buffer prevents per-frame camera collision garbage.
        // This declaration is required by SphereCastNonAlloc below.
        private readonly RaycastHit[] cameraHits = new RaycastHit[16];

        public Transform Target { get; set; }
        [SerializeField] private Vector3 offset = new Vector3(0f, 5.2f, -7.5f);
        [SerializeField] private float followSharpness = 7f;
        [SerializeField] private float collisionPadding = 0.28f;
        [SerializeField] private float vehicleFovBoost = 5f;

        private Camera viewCamera;
        private float defaultFieldOfView = 64f;

        private void Awake()
        {
            viewCamera = GetComponent<Camera>();
            if (viewCamera != null) defaultFieldOfView = viewCamera.fieldOfView;
        }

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

            if (distance > 0.01f)
            {
                int hitCount = Physics.SphereCastNonAlloc(
                    focus, 0.22f, direction.normalized, cameraHits,
                    distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float nearestDistance = distance;
                bool blocked = false;

                for (int i = 0; i < hitCount; i++)
                {
                    Transform hitTransform = cameraHits[i].transform;
                    // Ignore the player and all of its visual/physics child objects.
                    // Otherwise the camera can collide with its own character capsule.
                    if (hitTransform == Target || hitTransform.IsChildOf(Target))
                        continue;

                    if (cameraHits[i].distance < nearestDistance)
                    {
                        nearestDistance = cameraHits[i].distance;
                        blocked = true;
                    }
                }

                if (blocked)
                {
                    desired = focus + direction.normalized *
                        Mathf.Max(0.65f, nearestDistance - collisionPadding);
                }
            }

            transform.position = Vector3.Lerp(
                transform.position, desired,
                1f - Mathf.Exp(-followSharpness * Time.deltaTime));
            transform.LookAt(focus);

            if (viewCamera != null)
            {
                CarController vehicle = Target.GetComponent<CarController>();
                float speedBlend = vehicle != null
                    ? Mathf.Clamp01(vehicle.SpeedKmh / 110f)
                    : 0f;
                float targetFov = defaultFieldOfView + speedBlend * vehicleFovBoost;
                viewCamera.fieldOfView = Mathf.Lerp(
                    viewCamera.fieldOfView, targetFov,
                    1f - Mathf.Exp(-3.5f * Time.deltaTime));
            }
        }
    }
}