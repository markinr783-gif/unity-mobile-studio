using UnityEngine;

namespace LastDays
{
    [DisallowMultipleComponent]
    public sealed class FinalCheckpointTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                GameBootstrap.Instance?.ReachFinalCheckpoint();
        }

        private void OnTriggerStay(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                GameBootstrap.Instance?.ReachFinalCheckpoint();
        }
    }

    [DisallowMultipleComponent]
    public sealed class FinalCheckpointBeacon : MonoBehaviour
    {
        private Light beacon;

        public void Initialize(Light lightSource)
        {
            beacon = lightSource;
            if (beacon != null) beacon.enabled = false;
        }

        private void Update()
        {
            GameBootstrap game = GameBootstrap.Instance;
            bool powered = game != null && game.FinalGeneratorRestored;
            if (beacon == null) beacon = GetComponent<Light>();
            if (beacon == null) return;

            beacon.enabled = powered;
            if (powered)
                beacon.intensity = 0.72f + Mathf.Sin(Time.time * 2.8f) * 0.18f;
        }
    }

    [DisallowMultipleComponent]
    public sealed class FinalCheckpointGate : MonoBehaviour
    {
        [SerializeField] private float openAngle = -82f;
        [SerializeField] private float turnSpeed = 2.4f;

        private Quaternion closedRotation;
        private Quaternion openedRotation;
        private bool initialized;

        public void Initialize()
        {
            closedRotation = transform.localRotation;
            openedRotation = closedRotation * Quaternion.Euler(0f, 0f, openAngle);
            initialized = true;
        }

        private void Awake()
        {
            if (!initialized) Initialize();
        }

        private void Update()
        {
            if (!initialized) Initialize();
            bool opened = GameBootstrap.Instance != null &&
                GameBootstrap.Instance.CampaignCompleted;
            Quaternion target = opened ? openedRotation : closedRotation;
            transform.localRotation = Quaternion.Slerp(
                transform.localRotation, target,
                1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
        }
    }
}
