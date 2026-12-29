using UnityEngine;

namespace LastDays
{
    public sealed class SurvivalStats : MonoBehaviour
    {
        public float Health { get; private set; } = 100f;
        public float Hunger { get; private set; } = 100f;
        public float Thirst { get; private set; } = 100f;
        public float Stamina { get; private set; } = 100f;

        private void Update()
        {
            if (Health <= 0f) return;

            Hunger = Mathf.Max(0f, Hunger - 0.045f * Time.deltaTime);
            Thirst = Mathf.Max(0f, Thirst - 0.075f * Time.deltaTime);

            if (Hunger <= 0f || Thirst <= 0f)
                Health = Mathf.Max(0f, Health - 1.4f * Time.deltaTime);

            bool isActuallySprinting = GameBootstrap.Instance != null &&
                GameBootstrap.Instance.Player != null && GameBootstrap.Instance.Player.IsSprinting;
            if (isActuallySprinting && Stamina > 0f)
                Stamina = Mathf.Max(0f, Stamina - 18f * Time.deltaTime);
            else
                Stamina = Mathf.Min(100f, Stamina + 11f * Time.deltaTime);
        }

        public void AddFood(float amount) => Hunger = Mathf.Min(100f, Hunger + amount);
        public void AddWater(float amount) => Thirst = Mathf.Min(100f, Thirst + amount);
        public void Heal(float amount) => Health = Mathf.Min(100f, Health + amount);

        public void TakeDamage(float amount)
        {
            if (Health <= 0f) return;
            Health = Mathf.Max(0f, Health - amount);
        }

        public bool CanSprint => Stamina > 1f;
    }
}
