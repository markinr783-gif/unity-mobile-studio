using UnityEngine;

namespace LastDays
{
    public enum PickupType { Food, Water, Medkit, Ammo }

    public sealed class WorldPickup : MonoBehaviour
    {
        public PickupType Type;
        private float spin;
        private Vector3 startPosition;

        private void Start()
        {
            startPosition = transform.position;
        }

        private void Update()
        {
            spin += Time.deltaTime;
            transform.position = startPosition + Vector3.up * (Mathf.Sin(spin * 2f) * 0.12f);
            transform.Rotate(0f, 55f * Time.deltaTime, 0f, Space.World);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.GetComponent<PlayerController>()) return;
            GameBootstrap.Instance?.Collect(Type);
            Destroy(gameObject);
        }
    }

    public sealed class RadioStationTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<PlayerController>())
                GameBootstrap.Instance?.ReachRadioStation();
        }
    }
}
