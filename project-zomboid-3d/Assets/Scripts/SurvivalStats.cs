using UnityEngine;

namespace LastDays
{
    public sealed class SurvivalStats : MonoBehaviour
    {
        public float Health { get; private set; } = 100f;
        public float Hunger { get; private set; } = 100f;
        public float Thirst { get; private set; } = 100f;
        public float Stamina { get; private set; } = 100f;

        public int FoodItems { get; private set; }
        public int WaterBottles { get; private set; }
        public int Medkits { get; private set; }
        public int AmmoBoxes { get; private set; }

        [SerializeField] private float staminaRecoveryDelay = 0.8f;
        private float staminaRecoveryAt;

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
            {
                Stamina = Mathf.Max(0f, Stamina - 18f * Time.deltaTime);
                staminaRecoveryAt = Time.time + staminaRecoveryDelay;
            }
            else if (Time.time >= staminaRecoveryAt)
            {
                Stamina = Mathf.Min(100f, Stamina + 14f * Time.deltaTime);
            }
        }

        public void ResetForNewGame()
        {
            Health = 100f;
            Hunger = 100f;
            Thirst = 100f;
            Stamina = 100f;
            FoodItems = 0;
            WaterBottles = 0;
            Medkits = 0;
            AmmoBoxes = 0;
            staminaRecoveryAt = 0f;
        }

        private static float ClampFinite(float value, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return fallback;
            return Mathf.Clamp(value, 0f, 100f);
        }

        public void Restore(float health, float hunger, float thirst, float stamina,
            int food, int water, int medkits, int ammo)
        {
            // Keep this public restore boundary safe even when called outside the
            // validated save-game loader (for example by future migration code).
            Health = ClampFinite(health, 100f);
            Hunger = ClampFinite(hunger, 100f);
            Thirst = ClampFinite(thirst, 100f);
            Stamina = ClampFinite(stamina, 100f);
            FoodItems = Mathf.Clamp(food, 0, 99);
            WaterBottles = Mathf.Clamp(water, 0, 99);
            Medkits = Mathf.Clamp(medkits, 0, 99);
            AmmoBoxes = Mathf.Clamp(ammo, 0, 99);
            staminaRecoveryAt = Time.time;
        }

        public void AddFoodItem() => FoodItems = Mathf.Min(99, FoodItems + 1);
        public void AddWaterItem() => WaterBottles = Mathf.Min(99, WaterBottles + 1);
        public void AddMedkitItem() => Medkits = Mathf.Min(99, Medkits + 1);
        public void AddAmmo() => AmmoBoxes = Mathf.Min(99, AmmoBoxes + 1);

        public bool TryEat()
        {
            if (FoodItems <= 0 || Hunger >= 99f) return false;
            FoodItems--;
            Hunger = Mathf.Min(100f, Hunger + 42f);
            GameBootstrap.Instance?.SaveGame();
            return true;
        }

        public bool TryDrink()
        {
            if (WaterBottles <= 0 || Thirst >= 99f) return false;
            WaterBottles--;
            Thirst = Mathf.Min(100f, Thirst + 48f);
            GameBootstrap.Instance?.SaveGame();
            return true;
        }

        public bool TryUseMedkit()
        {
            if (Medkits <= 0 || Health >= 99f) return false;
            Medkits--;
            Health = Mathf.Min(100f, Health + 48f);
            GameBootstrap.Instance?.SaveGame();
            return true;
        }

        public void TakeDamage(float amount)
        {
            if (Health <= 0f || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            Health = Mathf.Max(0f, Health - amount);
        }

        public bool CanSprint => Stamina > 1f;
    }
}
