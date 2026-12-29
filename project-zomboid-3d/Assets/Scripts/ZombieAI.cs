using UnityEngine;

namespace LastDays
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ZombieAI : MonoBehaviour
    {
        [SerializeField] private float health = 70f;
        [SerializeField] private float moveSpeed = 1.35f;
        [SerializeField] private float detectionRange = 19f;
        private CharacterController controller;
        private Transform target;
        private Renderer bodyRenderer;
        private MaterialPropertyBlock propertyBlock;
        private Color originalColor;
        private int colorProperty;
        private Vector3 spawnPosition;
        private Vector3 wanderTarget;
        private float nextWanderTime;
        private float attackTimer;
        private float alertUntil;
        private float hurtUntil;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            bodyRenderer = GetComponent<Renderer>();
            propertyBlock = new MaterialPropertyBlock();
            colorProperty = Shader.PropertyToID("_Color");
            if (bodyRenderer != null && bodyRenderer.sharedMaterial != null)
                originalColor = bodyRenderer.sharedMaterial.color;
            else
                originalColor = new Color(0.28f, 0.36f, 0.25f);

            spawnPosition = transform.position;
            ChooseWanderTarget();
        }

        private void Update()
        {
            if (GameBootstrap.Instance == null || GameBootstrap.Instance.IsGameOver) return;
            if (target == null && GameBootstrap.Instance.Player != null)
                target = GameBootstrap.Instance.Player.transform;
            if (target == null) return;

            Vector3 flat = target.position - transform.position;
            flat.y = 0f;
            float distance = flat.magnitude;

            if (distance < detectionRange)
                alertUntil = Time.time + 4f;

            bool chasing = distance < detectionRange + 10f && Time.time < alertUntil;
            if (chasing && distance > 1.3f)
            {
                Vector3 direction = flat.normalized;
                transform.rotation = Quaternion.Slerp(
                    transform.rotation, Quaternion.LookRotation(direction), 5f * Time.deltaTime);
                controller.SimpleMove(direction * moveSpeed);
            }
            else if (!chasing)
            {
                Wander();
            }
            else
            {
                controller.SimpleMove(Vector3.zero);
            }

            if (distance <= 1.45f && Time.time >= attackTimer &&
                GameBootstrap.Instance.PlayerStats != null)
            {
                attackTimer = Time.time + 1.65f;
                GameBootstrap.Instance.PlayerStats.TakeDamage(7f);
            }

            if (hurtUntil > 0f && Time.time >= hurtUntil)
            {
                ApplyColor(originalColor);
                hurtUntil = 0f;
            }
        }

        private void Wander()
        {
            if (Time.time >= nextWanderTime ||
                (wanderTarget - transform.position).sqrMagnitude < 0.5f)
                ChooseWanderTarget();

            Vector3 direction = wanderTarget - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.1f)
            {
                direction.Normalize();
                transform.rotation = Quaternion.Slerp(
                    transform.rotation, Quaternion.LookRotation(direction), 2.5f * Time.deltaTime);
                controller.SimpleMove(direction * 0.52f);
            }
            else
            {
                controller.SimpleMove(Vector3.zero);
            }
        }

        private void ChooseWanderTarget()
        {
            Vector2 offset = Random.insideUnitCircle * 7f;
            wanderTarget = spawnPosition + new Vector3(offset.x, 0f, offset.y);
            nextWanderTime = Time.time + Random.Range(2.5f, 5f);
        }

        private void ApplyColor(Color color)
        {
            if (bodyRenderer == null) return;
            bodyRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(colorProperty, color);
            bodyRenderer.SetPropertyBlock(propertyBlock);
        }

        public void TakeDamage(float amount)
        {
            if (health <= 0f) return;
            health -= amount;
            alertUntil = Time.time + 8f;
            hurtUntil = Time.time + 0.14f;
            ApplyColor(new Color(0.95f, 0.28f, 0.22f));

            if (health <= 0f)
            {
                GameBootstrap.Instance?.OnZombieKilled();
                Destroy(gameObject);
            }
        }
    }
}
