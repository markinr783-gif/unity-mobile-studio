using UnityEngine;

namespace BadThefAuto
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 5.5f;
        [SerializeField] private float turnSpeed = 540f;
        private Rigidbody body;
        private Vector3 movement;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        private void Update()
        {
            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");
            movement = new Vector3(horizontal, 0f, vertical).normalized;
            if (movement.sqrMagnitude > 0.01f)
            {
                Quaternion target = Quaternion.LookRotation(movement, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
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

        private void LateUpdate()
        {
            if (Target == null) return;
            Vector3 desired = Target.position + offset;
            transform.position = Vector3.Lerp(transform.position, desired, 7f * Time.deltaTime);
            transform.LookAt(Target.position + Vector3.up * 0.8f);
        }
    }
}
