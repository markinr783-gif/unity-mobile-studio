using UnityEngine;

namespace LastDays
{
    public enum PickupType { Food, Water, Medkit, Ammo }

    public sealed class WorldPickup : MonoBehaviour
    {
        public PickupType Type;
        private float spin;

        private void Update()
        {
            transform.Rotate(0f, 55f * Time.deltaTime, 0f, Space.World);
            spin += Time.deltaTime;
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
