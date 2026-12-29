using UnityEngine;

namespace LastDays
{
    public sealed class SearchableContainer : MonoBehaviour
    {
        public static SearchableContainer Nearby { get; private set; }
        private PickupType loot;
        private bool searched;
        private string persistenceKey;

        public string DisplayName => gameObject.name;

        public static void ClearNearby()
        {
            Nearby = null;
        }

        public void Initialize(PickupType containedLoot, string key)
        {
            loot = containedLoot;
            persistenceKey = key;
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

        private void ConsiderAsNearby(PlayerController player)
        {
            if (searched || player == null) return;
            float candidateDistance = (player.transform.position - transform.position).sqrMagnitude;
            SearchableContainer current = Nearby;
            if (current == null || current.searched ||
                (player.transform.position - current.transform.position).sqrMagnitude > candidateDistance)
                Nearby = this;
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null && Nearby == this)
                Nearby = null;
        }

        public static bool TrySearchNearby()
        {
            SearchableContainer container = Nearby;
            GameBootstrap game = GameBootstrap.Instance;
            if (container == null || container.searched || !container.isActiveAndEnabled ||
                !container.gameObject.activeInHierarchy || game == null || game.Player == null)
                return false;
            if ((game.Player.transform.position - container.transform.position).sqrMagnitude > 3.4f * 3.4f)
            {
                Nearby = null;
                return false;
            }

            container.searched = true;
            if (!string.IsNullOrEmpty(container.persistenceKey))
            {
                PlayerPrefs.SetInt(container.persistenceKey, 1);
                PlayerPrefs.Save();
            }
            Nearby = null;
            game.Collect(container.loot);
            Destroy(container.gameObject);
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
}
