using UnityEngine;
using UnityEngine.UI;

namespace BadThefAuto
{
    public sealed class MissionDirector : MonoBehaviour
    {
        private Transform player;
        private Text hud;
        private bool completed;

        public void Initialize(Transform playerTransform)
        {
            player = playerTransform;
        }

        public void SetHud(Text text)
        {
            hud = text;
            RefreshHud();
        }

        private void Update()
        {
            if (completed || player == null) return;
            if (Vector3.Distance(player.position, new Vector3(0f, 1f, 24f)) < 3.5f)
            {
                completed = true;
                RefreshHud();
            }
        }

        private void RefreshHud()
        {
            if (hud == null) return;
            hud.text = completed
                ? "ПРОЛОГ · ЗАДАНИЕ ВЫПОЛНЕНО\nДоберитесь до безопасного места — выполнено."
                : "BAD THEFT AUTO  |  ПРОЛОГ\nДоберитесь до безопасного места на главной улице.";
        }
    }
}
