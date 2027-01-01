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

        private GameWorld world;
        private Text objective;
        private Text dialogue;
        private PrologueStep step;
        private float plantTimer;
        private int collectedBags;
        private string dialogueLine = "Майкл: «Спокойно. Держимся плана.»";

        public void Initialize(GameWorld gameWorld, Text objectiveLabel, Text dialogueLabel)
        {
            world = gameWorld;
            objective = objectiveLabel;
            dialogue = dialogueLabel;
            step = PrologueStep.TalkToBrad;
            RefreshHud();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space))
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
                        collectedBags += amount;
                        if (collectedBags >= 3)
                        {
                            step = PrologueStep.LeaveBank;
                            dialogueLine = "Брэд: «Сумки у нас. Теперь к выходу!»";
                        }
                        RefreshHud();
                    }
                    break;
                case PrologueStep.LeaveBank:
                    if (world.Player.position.z < 16.2f)
                    {
                        step = PrologueStep.ReachGetawayCar;
                        dialogueLine = "Тревор: «Машина ждёт снаружи. Живее!»";
                        RefreshHud();
                    }
                    break;
                case PrologueStep.DriveAway:
                    if (world.GetawayCar.position.z < -82f)
                    {
                        step = PrologueStep.EscapeSegmentComplete;
                        dialogueLine = "Майкл: «Не сбавляй скорость. Уходим отсюда.»";
                        RefreshHud();
                    }
                    break;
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
                RefreshHud();
            }
        }

        private void Interact()
        {
            if (step == PrologueStep.TalkToBrad)
            {
                if (Vector3.Distance(world.Player.position, world.Brad.position) > 4.2f) return;
                dialogueLine = "Брэд: «Я прикрою вход. Тревор, приготовь заряд.»";
                step = PrologueStep.TrevorPlantsCharge;
                plantTimer = 0f;
                RefreshHud();
                return;
            }

            if (step == PrologueStep.DetonateVault)
            {
                if (Vector3.Distance(world.Player.position, world.Detonator.position) > 4.2f)
                {
                    dialogueLine = "Нужно подойти к пульту детонатора.";
                    RefreshHud();
                    return;
                }
                world.OpenVault();
                dialogueLine = "Майкл: «Назад! Сейчас рванёт!»";
                step = PrologueStep.CollectCash;
                RefreshHud();
                return;
            }

            if (step == PrologueStep.ReachGetawayCar)
            {
                if (Vector3.Distance(world.Player.position, world.GetawayCar.position) > 5.2f)
                {
                    dialogueLine = "Машина для отхода стоит у дороги.";
                    RefreshHud();
                    return;
                }
                world.EnterGetawayCar();
                step = PrologueStep.DriveAway;
                dialogueLine = "Тревор: «Давай, уезжаем!»";
                RefreshHud();
            }
        }

        private void RefreshHud()
        {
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

            float width = Mathf.Min(420f, Screen.width * 0.34f);
            float height = 76f;
            var rect = new Rect(Screen.width - width - 26f,
                Screen.height - height - 28f, width, height);
            if (GUI.Button(rect, "E   ВЗАИМОДЕЙСТВИЕ"))
                Interact();
        }
    }
}
