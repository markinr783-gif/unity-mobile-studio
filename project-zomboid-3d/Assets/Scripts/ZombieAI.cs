using UnityEngine;

namespace LastDays
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ZombieAI : MonoBehaviour
    {
        [SerializeField] private float health = 70f;
        [SerializeField] private float moveSpeed = 1.35f;
        private CharacterController controller;
        private float attackTimer;
        private Transform target;

        private void Awake() { controller = GetComponent<CharacterController>(); }

        private void Update()
        {
            if (GameBootstrap.Instance == null || GameBootstrap.Instance.IsGameOver) return;
            if (target == null && GameBootstrap.Instance.Player != null) target = GameBootstrap.Instance.Player.transform;
            if (target == null) return;

            Vector3 flat = target.position - transform.position;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance < 18f && distance > 1.15f)
            {
                Vector3 direction = flat.normalized;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 5f * Time.deltaTime);
                controller.SimpleMove(direction * moveSpeed);
            }
            if (distance <= 1.45f && Time.time >= attackTimer)
            {
                attackTimer = Time.time + 1.45f;
                GameBootstrap.Instance.PlayerStats.TakeDamage(8f);
            }
        }

        public void TakeDamage(float amount)
        {
            health -= amount;
            if (health <= 0f)
            {
                GameBootstrap.Instance?.OnZombieKilled();
                Destroy(gameObject);
            }
        }
    }
}
