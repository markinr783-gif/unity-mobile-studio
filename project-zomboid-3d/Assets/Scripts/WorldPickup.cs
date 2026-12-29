using UnityEngine;

namespace LastDays
{
    public enum PickupType { Food, Water, Medkit, Ammo }

    public sealed class WorldPickup : MonoBehaviour
    {
        public static WorldPickup Nearby { get; private set; }
        public PickupType Type;
        private float spin;
        private Vector3 startPosition;
        private bool collected;
        private string persistenceKey;

        public string DisplayName => gameObject.name;

        public static void ClearNearby()
        {
            Nearby = null;
        }

        public void Initialize(string key)
        {
            persistenceKey = key;
        }

        private void Start()
        {
            startPosition = transform.position;
        }

        private void Update()
        {
            spin += Time.deltaTime;
            transform.position = startPosition + Vector3.up * (Mathf.Sin(spin * 2f) * 0.12f);
            transform.Rotate(0f, 55f * Time.deltaTime, 0f, Space.World);
            if (Nearby == this && GameBootstrap.Instance != null &&
                GameBootstrap.Instance.Player != null &&
                Vector3.Distance(GameBootstrap.Instance.Player.transform.position, transform.position) > 3.2f)
                Nearby = null;
        }

        private void OnTriggerEnter(Collider other)
        {
            PlayerController player = other.GetComponent<PlayerController>();
            if (player != null) ConsiderAsNearby(player);
        }

        private void OnTriggerStay(Collider other)
        {
            PlayerController player = other.GetComponent<PlayerController>();
            if (player != null) ConsiderAsNearby(player);
        }

        // Several supplies can overlap the player's trigger range. Always show
        // the closest valid item so the pickup button never targets a distant one.
        private void ConsiderAsNearby(PlayerController player)
        {
            if (collected || player == null) return;
            float candidateDistance = (player.transform.position - transform.position).sqrMagnitude;
            WorldPickup current = Nearby;
            if (current == null || current.collected ||
                (player.transform.position - current.transform.position).sqrMagnitude > candidateDistance)
                Nearby = this;
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null && Nearby == this)
                Nearby = null;
        }

        public static bool TryCollectNearby()
        {
            WorldPickup pickup = Nearby;
            if (pickup == null || pickup.collected || !pickup.isActiveAndEnabled ||
                !pickup.gameObject.activeInHierarchy || GameBootstrap.Instance == null ||
                GameBootstrap.Instance.Player == null) return false;
            if (Vector3.Distance(GameBootstrap.Instance.Player.transform.position, pickup.transform.position) > 3.2f)
            {
                Nearby = null;
                return false;
            }

            pickup.collected = true;
            if (!string.IsNullOrEmpty(pickup.persistenceKey))
            {
                PlayerPrefs.SetInt(pickup.persistenceKey, 1);
                PlayerPrefs.Save();
            }
            Nearby = null;
            GameBootstrap.Instance.Collect(pickup.Type);
            Destroy(pickup.gameObject);
            return true;
        }

        private void OnDisable()
        {
            if (Nearby == this) Nearby = null;
        }

        private void OnDestroy()
        {
            if (Nearby == this) Nearby = null;
        }
    }

    public sealed class RadioStationTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<PlayerController>())
                GameBootstrap.Instance?.ReachRadioStation();
        }

        private void OnTriggerStay(Collider other)
        {
            GameBootstrap game = GameBootstrap.Instance;
            if (other.GetComponent<PlayerController>() != null && game != null && game.RadioUnlocked)
                game.ReachRadioStation();
        }
    }

    public sealed class SchoolCampTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<PlayerController>())
                GameBootstrap.Instance?.ReachSchoolCamp();
        }

        private void OnTriggerStay(Collider other)
        {
            GameBootstrap game = GameBootstrap.Instance;
            if (other.GetComponent<PlayerController>() != null && game != null && game.SchoolCampUnlocked)
                game.ReachSchoolCamp();
        }
    }
}
