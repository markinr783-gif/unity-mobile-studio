using UnityEngine;
using UnityEngine.UI;

namespace BadThefAuto
{
    /// <summary>Playable opening segment of the original North Yankton prologue.</summary>
    public sealed class MissionDirector : MonoBehaviour
    {
        private enum PrologueStep
        {
            TalkToBrad,
            TrevorPlantsCharge,
            DetonateVault,
            CollectCash,
            LeaveBank,
            ReachGetawayCar,
            DriveAway,
            EscapeSegmentComplete
        }

        private const string SavePrefix = "BadThefAuto.NorthYankton.";
        private GameWorld world;
        private MobileJoystick playerControls;
        private Text objective;
        private Text dialogue;
        private PrologueStep step;
        private float plantTimer;
        private float autosaveTimer;
        private int collectedBags;
        private string dialogueLine = "Майкл: «Спокойно. Держимся плана.»";
        private GUIStyle interactionButtonStyle;

        public void Initialize(GameWorld gameWorld, Text objectiveLabel, Text dialogueLabel)
        {
            world = gameWorld;
            playerControls = world.Player != null ? world.Player.GetComponent<MobileJoystick>() : null;
            // MissionDirector owns the single contextual action button. Hide the
            // joystick's generic action button to avoid two overlapping controls.
            if (playerControls != null) playerControls.SetInteractButtonVisible(false);
            objective = objectiveLabel;
            dialogue = dialogueLabel;
            step = PrologueStep.TalkToBrad;
            LoadCheckpoint();
            RefreshHud();
        }

        private void Update()
        {
            // The world is generated at runtime. Guard the mission loop against a
            // partially initialized or destroyed scene instead of throwing null refs.
            if (world == null || world.Player == null || world.GetawayCar == null)
                return;

            bool actionPressed = playerControls != null && playerControls.ConsumeInteractPressed();
            if (actionPressed || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space))
                Interact();

            switch (step)
            {
                case PrologueStep.TrevorPlantsCharge:
                    UpdateTrevorPlanting();
                    break;
                case PrologueStep.CollectCash:
                    int amount = world.CollectCashBags(world.Player.position);
                    if (amount > 0)
                    {
                        collectedBags = CountCollectedBits(world.CollectedCashBagMask);
                        if (collectedBags >= 3)
                        {
                            collectedBags = 3;
                            step = PrologueStep.LeaveBank;
                            dialogueLine = "Брэд: «Сумки у нас. Теперь к выходу!»";
                        }
                        SaveCheckpoint();
                        RefreshHud();
                    }
                    break;
                case PrologueStep.LeaveBank:
                    if (world.Player.position.z < 16.2f)
                    {
                        step = PrologueStep.ReachGetawayCar;
                        dialogueLine = "Тревор: «Машина ждёт снаружи. Живее!»";
                        SaveCheckpoint();
                        RefreshHud();
                    }
                    break;
                case PrologueStep.DriveAway:
                    if (world.GetawayCar.position.z < -82f)
                    {
                        step = PrologueStep.EscapeSegmentComplete;
                        dialogueLine = "Майкл: «Не сбавляй скорость. Уходим отсюда.»";
                        SaveCheckpoint();
                        RefreshHud();
                    }
                    break;
            }

            autosaveTimer += Time.deltaTime;
            if (autosaveTimer >= 3f)
            {
                autosaveTimer = 0f;
                SaveCheckpoint();
            }
        }

        private void UpdateTrevorPlanting()
        {
            plantTimer += Time.deltaTime;
            Transform actor = world.Trevor;
            Vector3 target = new Vector3(0f, 0.08f, 36.2f);
            actor.position = Vector3.MoveTowards(actor.position, target, 2.4f * Time.deltaTime);
            Vector3 direction = target - actor.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.04f)
                actor.rotation = Quaternion.LookRotation(direction.normalized);

            if (plantTimer >= 3.8f)
            {
                step = PrologueStep.DetonateVault;
                dialogueLine = "Тревор: «Заряд установлен. Майкл, жми детонатор!»";
                world.PlaceTrevorAtCharge();
                SaveCheckpoint();
                RefreshHud();
            }
        }

        private void Interact()
        {
            if (step == PrologueStep.TalkToBrad)
            {
                if (world.Brad == null) return;
                if (Vector3.Distance(world.Player.position, world.Brad.position) > 4.2f)
                {
                    dialogueLine = "Подойди ближе к Брэду, чтобы поговорить.";
                    RefreshHud();
                    return;
                }
                dialogueLine = "Брэд: «Я прикрою вход. Тревор, приготовь заряд.»";
                step = PrologueStep.TrevorPlantsCharge;
                plantTimer = 0f;
                SaveCheckpoint();
                RefreshHud();
                return;
            }

            if (step == PrologueStep.DetonateVault)
            {
                if (world.Detonator == null) return;
                if (Vector3.Distance(world.Player.position, world.Detonator.position) > 4.2f)
                {
                    dialogueLine = "Нужно подойти к пульту детонатора.";
                    RefreshHud();
                    return;
                }
                world.OpenVault();
                dialogueLine = "Майкл: «Назад! Сейчас рванёт!»";
                step = PrologueStep.CollectCash;
                SaveCheckpoint();
                RefreshHud();
                return;
            }

            if (step == PrologueStep.ReachGetawayCar)
            {
                if (Vector3.Distance(world.Player.position, world.GetawayCar.position) > 5.2f)
                {
                    dialogueLine = "Подойди ближе к машине, чтобы сесть за руль.";
                    RefreshHud();
                    return;
                }
                world.EnterGetawayCar();
                step = PrologueStep.DriveAway;
                dialogueLine = "Тревор: «Давай, уезжаем!»";
                SaveCheckpoint();
                RefreshHud();
            }
        }

        private static int CountCollectedBits(int mask)
        {
            int count = 0;
            while (mask != 0)
            {
                mask &= mask - 1;
                count++;
            }
            return count;
        }

        private void SaveCheckpoint()
        {
            if (world == null || world.Player == null || world.GetawayCar == null) return;
            PlayerPrefs.SetInt(SavePrefix + "step", (int)step);
            collectedBags = CountCollectedBits(world.CollectedCashBagMask);
            PlayerPrefs.SetInt(SavePrefix + "bags", collectedBags);
            PlayerPrefs.SetInt(SavePrefix + "bagMask", world.CollectedCashBagMask);
            SaveVector("player", world.Player.position);
            SaveVector("car", world.GetawayCar.position);
            SaveFloat("playerYaw", world.Player.eulerAngles.y);
            SaveFloat("carYaw", world.GetawayCar.eulerAngles.y);
            PlayerPrefs.Save();
        }

        private void SaveVector(string key, Vector3 value)
        {
            PlayerPrefs.SetFloat(SavePrefix + key + ".x", value.x);
            PlayerPrefs.SetFloat(SavePrefix + key + ".y", value.y);
            PlayerPrefs.SetFloat(SavePrefix + key + ".z", value.z);
        }

        private void SaveFloat(string key, float value)
        {
            PlayerPrefs.SetFloat(SavePrefix + key, value);
        }

        private float LoadFloat(string key, float fallback)
        {
            return PlayerPrefs.GetFloat(SavePrefix + key, fallback);
        }

        private Vector3 LoadVector(string key, Vector3 fallback)
        {
            return new Vector3(
                PlayerPrefs.GetFloat(SavePrefix + key + ".x", fallback.x),
                PlayerPrefs.GetFloat(SavePrefix + key + ".y", fallback.y),
                PlayerPrefs.GetFloat(SavePrefix + key + ".z", fallback.z));
        }

        private void LoadCheckpoint()
        {
            if (!PlayerPrefs.HasKey(SavePrefix + "step")) return;

            int savedStep = PlayerPrefs.GetInt(SavePrefix + "step", 0);
            step = (PrologueStep)Mathf.Clamp(savedStep, 0, (int)PrologueStep.EscapeSegmentComplete);
            int legacyBagCount = Mathf.Clamp(PlayerPrefs.GetInt(SavePrefix + "bags", 0), 0, 3);
            int savedBagMask = PlayerPrefs.HasKey(SavePrefix + "bagMask")
                ? PlayerPrefs.GetInt(SavePrefix + "bagMask", 0)
                : (1 << legacyBagCount) - 1;
            savedBagMask &= (1 << 3) - 1;
            collectedBags = CountCollectedBits(savedBagMask);
            Vector3 savedPlayer = LoadVector("player", world.Player.position);
            Vector3 savedCar = LoadVector("car", world.GetawayCar.position);
            float savedPlayerYaw = LoadFloat("playerYaw", world.Player.eulerAngles.y);
            float savedCarYaw = LoadFloat("carYaw", world.GetawayCar.eulerAngles.y);

            if (step == PrologueStep.TrevorPlantsCharge)
                step = PrologueStep.DetonateVault;

            if ((int)step >= (int)PrologueStep.DetonateVault)
                world.PlaceTrevorAtCharge();

            if ((int)step >= (int)PrologueStep.CollectCash)
            {
                world.RestoreVaultOpen();
                world.RestoreCashBagMask(savedBagMask);
            }

            if ((int)step >= (int)PrologueStep.LeaveBank)
            {
                collectedBags = 3;
                world.RestoreCashBagMask((1 << 3) - 1);
            }

            if ((int)step < (int)PrologueStep.DriveAway)
            {
                world.RestorePlayerPosition(savedPlayer);
                world.RestorePlayerRotation(savedPlayerYaw);
            }
            else
            {
                world.RestoreGetawayCarPosition(savedCar);
                world.RestoreGetawayCarRotation(savedCarYaw);
                world.EnterGetawayCar();
            }

            dialogueLine = "Сохранение Норт-Янктона загружено.";
        }

        private void RefreshObjectiveMarker()
        {
            if (world == null) return;
            Transform target = null;
            switch (step)
            {
                case PrologueStep.TalkToBrad:
                    target = world.Brad;
                    break;
                case PrologueStep.TrevorPlantsCharge:
                    target = world.Trevor;
                    break;
                case PrologueStep.DetonateVault:
                    target = world.Detonator;
                    break;
                case PrologueStep.CollectCash:
                    target = world.GetNextCashBagTarget(world.Player.position);
                    break;
                case PrologueStep.LeaveBank:
                    target = world.BankExitTarget;
                    break;
                case PrologueStep.ReachGetawayCar:
                    target = world.GetawayCar;
                    break;
                case PrologueStep.DriveAway:
                    target = world.EscapeRoadTarget;
                    break;
            }
            world.SetObjectiveTarget(target);
        }

        private void RefreshHud()
        {
            RefreshObjectiveMarker();
            if (objective == null || dialogue == null) return;
            switch (step)
            {
                case PrologueStep.TalkToBrad:
                    objective.text = "ПРОЛОГ · НОРТ-ЯНКТОН\nПоговори с Брэдом  [E]";
                    break;
                case PrologueStep.TrevorPlantsCharge:
                    objective.text = "ПРОЛОГ · НОРТ-ЯНКТОН\nТревор устанавливает заряд...";
                    break;
                case PrologueStep.DetonateVault:
                    objective.text = "ПРОЛОГ · НОРТ-ЯНКТОН\nПодойди к детонатору и нажми [E].";
                    break;
                case PrologueStep.CollectCash:
                    objective.text = "ПРОЛОГ · НОРТ-ЯНКТОН\nСобери сумки с деньгами: " + collectedBags + "/3";
                    break;
                case PrologueStep.LeaveBank:
                    objective.text = "ПРОЛОГ · НОРТ-ЯНКТОН\nПокинь банк через главный вход.";
                    break;
                case PrologueStep.ReachGetawayCar:
                    objective.text = "ПРОЛОГ · НОРТ-ЯНКТОН\nДоберись до машины для отхода  [E].";
                    break;
                case PrologueStep.DriveAway:
                    objective.text = "ПРОЛОГ · НОРТ-ЯНКТОН\nУезжай от банка по заснеженной дороге.";
                    break;
                default:
                    objective.text = "ПРОЛОГ · НОРТ-ЯНКТОН\nПервый этап ограбления завершён.";
                    break;
            }
            dialogue.text = dialogueLine;
        }

        private void OnGUI()
        {
            if (step != PrologueStep.TalkToBrad &&
                step != PrologueStep.DetonateVault &&
                step != PrologueStep.ReachGetawayCar) return;

            float width = Mathf.Min(176f, Mathf.Max(124f, Screen.width * 0.27f));
            float height = 40f;
            // Keep the action button above the separate sprint control.
            var rect = new Rect(Screen.width - width - 14f,
                Screen.height - height - 100f, width, height);
            if (interactionButtonStyle == null)
            {
                interactionButtonStyle = new GUIStyle(GUI.skin.button);
                interactionButtonStyle.fontSize = Mathf.Clamp(Screen.width / 80, 10, 14);
                interactionButtonStyle.fontStyle = FontStyle.Bold;
            }
            string actionLabel = "E  ДЕЙСТВИЕ";
            switch (step)
            {
                case PrologueStep.TalkToBrad:
                    actionLabel = "E  ПОГОВОРИТЬ";
                    break;
                case PrologueStep.DetonateVault:
                    actionLabel = "E  ДЕТОНАТОР";
                    break;
                case PrologueStep.ReachGetawayCar:
                    actionLabel = "E  СЕСТЬ В МАШИНУ";
                    break;
            }
            if (GUI.Button(rect, actionLabel, interactionButtonStyle))
                Interact();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveCheckpoint();
        }

        private void OnApplicationQuit()
        {
            SaveCheckpoint();
        }
    }
}
