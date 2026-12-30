using UnityEngine;

namespace LastDays
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private float walkSpeed = 3.4f;
        [SerializeField] private float runSpeed = 5.2f;
        [SerializeField] private float sneakSpeed = 1.65f;
        [SerializeField] private float turnSpeed = 14f;
        [Header("Isometric Camera")]
        [SerializeField] private bool startInIsometricView = true;
        [SerializeField, Range(25f, 65f)] private float isometricPitch = 52f;
        [SerializeField, Range(0f, 360f)] private float isometricYaw = 45f;
        [SerializeField, Range(6f, 20f)] private float isometricDistance = 17f;
        [SerializeField, Range(7f, 16f)] private float isometricZoom = 11.5f;
        [SerializeField, Range(0.02f, 0.3f)] private float cameraFollowSmoothTime = 0.09f;
        private Vector3 cameraFollowVelocity;
        private bool cameraPoseInitialized;
        private CharacterController controller;
        private Camera playerCamera;
        private float yaw;
        private float pitch = 16f;
        private float verticalVelocity;
        private float attackCooldown;
        private float attackAnimationTimer;
        private float nextSprintNoiseAt;
        private float nextWalkNoiseAt;
        private int movementFingerId = int.MinValue;
        private Vector2 movementFingerOrigin;
        private Transform leftLegPivot, rightLegPivot, leftArmPivot, rightArmPivot;
        private float animationPhase;
        private static readonly Collider[] attackHits = new Collider[16];
        public bool IsSprinting { get; private set; }
        public bool IsSneaking { get; private set; }
        public bool IsIsometric { get; private set; }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            SanitizeMovementSettings();
        }

        // Inspector attributes constrain editor input only. Prefab overrides,
        // scripted changes or damaged serialized data can still supply invalid
        // values, so normalize movement and camera tuning before the first frame.
        private void SanitizeMovementSettings()
        {
            walkSpeed = SafeClamp(walkSpeed, 0.1f, 8f, 3.4f);
            runSpeed = SafeClamp(runSpeed, walkSpeed, 12f, Mathf.Max(5.2f, walkSpeed));
            sneakSpeed = SafeClamp(sneakSpeed, 0.1f, walkSpeed, 1.65f);
            turnSpeed = SafeClamp(turnSpeed, 0.1f, 40f, 14f);
            isometricPitch = SafeClamp(isometricPitch, 25f, 65f, 52f);
            isometricYaw = SafeClamp(isometricYaw, 0f, 360f, 45f);
            isometricDistance = SafeClamp(isometricDistance, 6f, 20f, 17f);
            isometricZoom = SafeClamp(isometricZoom, 7f, 16f, 11.5f);
            cameraFollowSmoothTime = SafeClamp(cameraFollowSmoothTime, 0.02f, 0.3f, 0.09f);
        }

        private static float SafeClamp(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return fallback;
            return Mathf.Clamp(value, min, max);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ResetTouchState();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetTouchState();
        }

        private void ResetTouchState()
        {
            movementFingerId = int.MinValue;
            movementFingerOrigin = Vector2.zero;
            MobileHUD.SetMove(Vector2.zero);
            MobileHUD.SetSprint(false);
            MobileHUD.SetSneak(false);
            MobileHUD.ResetLookInput();
            IsSprinting = false;
            IsSneaking = false;
        }

        private void Start()
        {
            // The illustrated survival presentation uses a 3/4 isometric view by default.
            // Players can still switch to the classic third-person camera from the HUD.
            IsIsometric = startInIsometricView;
            cameraPoseInitialized = false;
            cameraFollowVelocity = Vector3.zero;
            ResolveCamera();
            if (playerCamera != null)
            {
                Vector3 angles = playerCamera.transform.eulerAngles;
                yaw = angles.y;
            }
            CacheAnimationRig();
            ApplyCameraMode();
            UpdateCamera();
        }

        private void Update()
        {
            if (GameBootstrap.Instance == null || GameBootstrap.Instance.IsGameOver) return;
            if (controller == null || !controller.enabled) return;

            // Android may deliver one unusually large deltaTime after the app
            // resumes from the background. Cap physics movement so the survivor
            // cannot jump through walls or across the map on the first frame back.
            float movementDelta = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            Vector2 look = MobileHUD.ConsumeLookDelta();
            if (!IsIsometric)
            {
                float dpiScale = Screen.dpi > 0f ? Mathf.Clamp(160f / Screen.dpi, 0.45f, 1.6f) : 1f;
                yaw += look.x * MobileHUD.LookSensitivity * dpiScale;
                pitch = Mathf.Clamp(pitch - look.y * 0.10f * dpiScale, 5f, 55f);
            }

#if UNITY_EDITOR || UNITY_STANDALONE
            if (!IsIsometric && Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * 3f;
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 3f, 5f, 55f);
            }
#endif

            Vector2 input = ReadMovementInput();
            input = Vector2.ClampMagnitude(input, 1f);

            Vector3 direction;
            if (IsIsometric)
            {
                // In isometric mode, movement follows the visible screen axes.
                // Flatten the camera vectors so the player never moves vertically.
                ResolveCamera();
                Vector3 screenRight = playerCamera != null ? playerCamera.transform.right : Vector3.right;
                Vector3 screenForward = playerCamera != null ? playerCamera.transform.forward : Vector3.forward;
                screenRight.y = 0f;
                screenForward.y = 0f;
                screenRight.Normalize();
                screenForward.Normalize();
                direction = screenRight * input.x + screenForward * input.y;
            }
            else
            {
                Quaternion cameraYaw = Quaternion.Euler(0f, yaw, 0f);
                direction = cameraYaw * new Vector3(input.x, 0f, input.y);
            }
            direction = Vector3.ClampMagnitude(direction, 1f);
            SurvivalStats stats = GameBootstrap.Instance.PlayerStats;
            bool canSprint = stats != null && stats.CanSprint;
            bool wantsSprint = MobileHUD.SprintHeld && !MobileHUD.SneakHeld && canSprint && input.sqrMagnitude > 0.05f;
            IsSprinting = wantsSprint;
            IsSneaking = MobileHUD.SneakHeld && !wantsSprint;
            if (wantsSprint && Time.time >= nextSprintNoiseAt)
            {
                nextSprintNoiseAt = Time.time + 0.9f;
                GameBootstrap.Instance.EmitNoise(transform.position, 15f, 2.8f);
            }
            else if (!IsSneaking && !wantsSprint && input.sqrMagnitude > 0.05f &&
                Time.time >= nextWalkNoiseAt)
            {
                // Ordinary footsteps are faint and local; sneaking suppresses them.
                nextWalkNoiseAt = Time.time + 1.15f;
                GameBootstrap.Instance.EmitNoise(transform.position, 5.5f, 0.45f);
            }
            float speed = wantsSprint ? runSpeed : (IsSneaking ? sneakSpeed : walkSpeed);

            if (direction.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), turnSpeed * movementDelta);
            }

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += Physics.gravity.y * movementDelta;
            Vector3 velocity = direction * speed;
            velocity.y = verticalVelocity;
            CollisionFlags flags = controller.Move(velocity * movementDelta);
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
                verticalVelocity = 0f;

            if (attackCooldown > 0f) attackCooldown -= Time.deltaTime;
            UpdateCamera();
            UpdateLocomotionAnimation(input);
            UpdateAttackAnimation();
        }

        private Vector2 ReadMovementInput()
        {
            Vector2 input = MobileHUD.MoveInput;
            if (input.sqrMagnitude > 0.0025f) return input;
#if UNITY_EDITOR || UNITY_STANDALONE
            input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (input.sqrMagnitude > 0.0025f) return input;
#endif
            // Raw left-side touch fallback if the virtual joystick UI is interrupted.
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (movementFingerId == int.MinValue &&
                    touch.phase == TouchPhase.Began &&
                    touch.position.x <= Screen.width * 0.52f)
                {
                    movementFingerId = touch.fingerId;
                    movementFingerOrigin = touch.position;
                }

                if (touch.fingerId != movementFingerId) continue;
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                {
                    movementFingerId = int.MinValue;
                    movementFingerOrigin = Vector2.zero;
                    return Vector2.zero;
                }

                // Scale the drag threshold to the screen, not the device-reported DPI
                // (which is often incorrect or zero on Android devices).
                float dragRadius = Mathf.Max(70f, Screen.height * 0.10f);
                Vector2 delta = touch.position - movementFingerOrigin;
                return Vector2.ClampMagnitude(delta / dragRadius, 1f);
            }
            return Vector2.zero;
        }

        private void ResolveCamera()
        {
            if (playerCamera != null) return;
            playerCamera = Camera.main;
            if (playerCamera == null) playerCamera = FindObjectOfType<Camera>();
            if (playerCamera == null)
            {
                GameObject cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                playerCamera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
            }
        }

        public void ActivateGameplay()
        {
            if (!enabled) enabled = true;
            if (controller != null) controller.enabled = true;
            ResolveCamera();
            if (playerCamera != null)
            {
                playerCamera.enabled = true;
                playerCamera.gameObject.SetActive(true);
                playerCamera.clearFlags = CameraClearFlags.Skybox;
                playerCamera.cullingMask = ~0;
                playerCamera.targetDisplay = 0;
            }
            UpdateCamera();
            Debug.Log("[LastDays] Gameplay activated; camera=" + (playerCamera != null) + ", player=" + transform.position);
        }

        public void ToggleCameraMode()
        {
            IsIsometric = !IsIsometric;
            cameraPoseInitialized = false;
            cameraFollowVelocity = Vector3.zero;
            ResolveCamera();
            ApplyCameraMode();
            UpdateCamera();
            Debug.Log("[LastDays] Camera mode: " + (IsIsometric ? "Isometric" : "Third person"));
        }

        private void ApplyCameraMode()
        {
            if (playerCamera == null) return;
            playerCamera.orthographic = IsIsometric;
            if (IsIsometric) playerCamera.orthographicSize = isometricZoom;
            else playerCamera.fieldOfView = 65f;
        }

        public void RefreshAnimationRig() { CacheAnimationRig(); }

        private void CacheAnimationRig()
        {
            leftLegPivot = transform.Find("Animated Left Leg");
            rightLegPivot = transform.Find("Animated Right Leg");
            leftArmPivot = transform.Find("Animated Left Arm");
            rightArmPivot = transform.Find("Animated Right Arm");
        }

        private void UpdateLocomotionAnimation(Vector2 input)
        {
            if (leftLegPivot == null || rightLegPivot == null) return;
            float amount = Mathf.Clamp01(input.magnitude);
            if (amount > 0.02f) animationPhase += Time.deltaTime * (IsSprinting ? 11f : (IsSneaking ? 3.8f : 7f)) * amount;
            else animationPhase = Mathf.MoveTowards(animationPhase, 0f, Time.deltaTime * 5f);
            float swing = Mathf.Sin(animationPhase) * 34f * amount;
            leftLegPivot.localRotation = Quaternion.Euler(swing, 0f, 0f);
            rightLegPivot.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(-swing * 0.72f, 0f, 0f);
            if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(swing * 0.72f, 0f, 0f);
        }

        private void UpdateAttackAnimation()
        {
            if (attackAnimationTimer <= 0f) return;
            attackAnimationTimer = Mathf.Max(0f, attackAnimationTimer - Time.deltaTime);
            float progress = 1f - attackAnimationTimer / 0.28f;
            float strike = Mathf.Sin(progress * Mathf.PI) * 105f;
            if (rightArmPivot != null)
            {
                float locomotionSwing = Mathf.Sin(animationPhase) * 34f * (MobileHUD.MoveInput.sqrMagnitude > 0.01f ? 1f : 0.15f);
                rightArmPivot.localRotation = Quaternion.Euler(locomotionSwing * 0.72f - strike, 0f, 0f);
            }
        }

        private void UpdateCamera()
        {
            ResolveCamera();
            if (playerCamera == null) return;
            ApplyCameraMode();
            Vector3 target = transform.position + Vector3.up * 0.8f;
            if (IsIsometric)
            {
                // Keep a stable 3/4 top-down angle; only the player moves beneath it.
                Quaternion rotation = Quaternion.Euler(isometricPitch, isometricYaw, 0f);
                Vector3 offset = rotation * new Vector3(0f, 0f, -isometricDistance);
                Vector3 desiredPosition = target + offset;
                Quaternion desiredRotation = Quaternion.LookRotation(target - desiredPosition, Vector3.up);
                playerCamera.orthographic = true;
                playerCamera.orthographicSize = isometricZoom;
                if (!cameraPoseInitialized)
                {
                    playerCamera.transform.SetPositionAndRotation(desiredPosition, desiredRotation);
                    cameraPoseInitialized = true;
                }
                else
                {
                    playerCamera.transform.position = Vector3.SmoothDamp(
                        playerCamera.transform.position, desiredPosition, ref cameraFollowVelocity,
                        cameraFollowSmoothTime, Mathf.Infinity, Time.deltaTime);
                    playerCamera.transform.rotation = Quaternion.Slerp(
                        playerCamera.transform.rotation, desiredRotation, 1f - Mathf.Exp(-12f * Time.deltaTime));
                }
            }
            else
            {
                Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
                Vector3 offset = rotation * new Vector3(0f, 2.15f, -4.7f);
                playerCamera.orthographic = false;
                playerCamera.fieldOfView = 65f;
                Vector3 desiredPosition = target + offset + Vector3.up * 0.45f;
                Quaternion desiredRotation = Quaternion.LookRotation(target + Vector3.up * 0.45f - desiredPosition, Vector3.up);
                if (!cameraPoseInitialized)
                {
                    playerCamera.transform.SetPositionAndRotation(desiredPosition, desiredRotation);
                    cameraPoseInitialized = true;
                }
                else
                {
                    playerCamera.transform.position = Vector3.SmoothDamp(
                        playerCamera.transform.position, desiredPosition, ref cameraFollowVelocity,
                        cameraFollowSmoothTime, Mathf.Infinity, Time.deltaTime);
                    playerCamera.transform.rotation = Quaternion.Slerp(
                        playerCamera.transform.rotation, desiredRotation, 1f - Mathf.Exp(-12f * Time.deltaTime));
                }
            }
        }

        private bool HasMeleeLineOfSight(ZombieAI zombie)
        {
            if (zombie == null) return false;

            Vector3 origin = transform.position + Vector3.up * 0.95f;
            Vector3 targetPoint = zombie.transform.position + Vector3.up * 0.9f;
            Vector3 ray = targetPoint - origin;
            float distance = ray.magnitude;
            if (distance <= 0.01f) return true;

            if (!Physics.Raycast(origin, ray / distance, out RaycastHit hit, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return true;

            Transform hitTransform = hit.transform;
            return hitTransform == zombie.transform || hitTransform.IsChildOf(zombie.transform);
        }

        public void Attack()
        {
            if (attackCooldown > 0f || GameBootstrap.Instance == null || GameBootstrap.Instance.IsGameOver) return;
            attackCooldown = 0.55f;
            attackAnimationTimer = 0.28f;
            GameBootstrap.Instance.EmitNoise(transform.position, 12f, 2.4f);

            // Isometric controls need a broader melee arc because the survivor
            // faces the last movement direction, not necessarily the target.
            float overlapRadius = IsIsometric ? 2.05f : 1.35f;
            float maxDistanceSqr = IsIsometric ? 7.29f : 4.8f;
            float minFacingDot = IsIsometric ? -0.2f : 0.15f;
            Vector3 origin = transform.position + Vector3.up * 0.95f +
                transform.forward * (IsIsometric ? 0.35f : 0.85f);
            int hitCount = Physics.OverlapSphereNonAlloc(origin, overlapRadius, attackHits);
            ZombieAI nearest = null;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = attackHits[i];
                ZombieAI zombie = hit != null ? hit.GetComponentInParent<ZombieAI>() : null;
                if (zombie == null) continue;
                Vector3 toZombie = zombie.transform.position - transform.position;
                toZombie.y = 0f;
                float distance = toZombie.sqrMagnitude;
                if (distance > maxDistanceSqr ||
                    Vector3.Dot(transform.forward, toZombie.normalized) < minFacingDot) continue;
                if (!HasMeleeLineOfSight(zombie)) continue;
                if (distance < nearestDistance) { nearestDistance = distance; nearest = zombie; }
            }
            for (int i = 0; i < hitCount; i++) attackHits[i] = null;
            if (nearest != null) nearest.TakeDamage(35f);
        }
    }
}
