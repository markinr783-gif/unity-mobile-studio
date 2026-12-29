using UnityEngine;

namespace LastDays
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private float walkSpeed = 3.4f;
        [SerializeField] private float runSpeed = 5.2f;
        [SerializeField] private float turnSpeed = 14f;
        private CharacterController controller;
        private Camera playerCamera;
        private float yaw;
        private float pitch = 16f;
        private float verticalVelocity;
        private float attackCooldown;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
        }

        private void Start()
        {
            playerCamera = Camera.main;
            if (playerCamera != null)
            {
                Vector3 angles = playerCamera.transform.eulerAngles;
                yaw = angles.y;
            }
        }

        private void Update()
        {
            if (GameBootstrap.Instance == null || GameBootstrap.Instance.IsGameOver) return;

            Vector2 look = MobileHUD.ConsumeLookDelta();
            yaw += look.x * 0.12f;
            pitch = Mathf.Clamp(pitch - look.y * 0.10f, 5f, 55f);

#if UNITY_EDITOR || UNITY_STANDALONE
            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * 3f;
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 3f, 5f, 55f);
            }
#endif

            Vector2 input = MobileHUD.MoveInput;
#if UNITY_EDITOR || UNITY_STANDALONE
            if (input.sqrMagnitude < 0.01f)
                input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
            input = Vector2.ClampMagnitude(input, 1f);

            Quaternion cameraYaw = Quaternion.Euler(0f, yaw, 0f);
            Vector3 direction = cameraYaw * new Vector3(input.x, 0f, input.y);
            bool wantsSprint = MobileHUD.SprintHeld && GameBootstrap.Instance.PlayerStats.CanSprint && input.sqrMagnitude > 0.05f;
            float speed = wantsSprint ? runSpeed : walkSpeed;

            if (direction.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
            }

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += Physics.gravity.y * Time.deltaTime;
            Vector3 velocity = direction * speed;
            velocity.y = verticalVelocity;
            controller.Move(velocity * Time.deltaTime);

            if (attackCooldown > 0f) attackCooldown -= Time.deltaTime;
            UpdateCamera(cameraYaw);
        }

        private void UpdateCamera(Quaternion cameraYaw)
        {
            if (playerCamera == null) return;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 offset = rotation * new Vector3(0f, 2.15f, -4.7f);
            Vector3 target = transform.position + Vector3.up * 1.25f;
            playerCamera.transform.position = target + offset;
            playerCamera.transform.rotation = Quaternion.LookRotation(target - playerCamera.transform.position, Vector3.up);
        }

        public void Attack()
        {
            if (attackCooldown > 0f || GameBootstrap.Instance == null || GameBootstrap.Instance.IsGameOver) return;
            attackCooldown = 0.55f;
            Vector3 origin = transform.position + Vector3.up * 0.95f + transform.forward * 0.85f;
            Collider[] hits = Physics.OverlapSphere(origin, 1.35f);
            ZombieAI nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (Collider hit in hits)
            {
                ZombieAI zombie = hit.GetComponentInParent<ZombieAI>();
                if (zombie == null) continue;
                float distance = (zombie.transform.position - transform.position).sqrMagnitude;
                if (distance < nearestDistance) { nearestDistance = distance; nearest = zombie; }
            }
            if (nearest != null) nearest.TakeDamage(35f);
        }
    }
}
