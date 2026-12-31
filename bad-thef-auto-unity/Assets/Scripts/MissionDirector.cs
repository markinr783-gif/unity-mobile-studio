using UnityEngine;
using UnityEngine.UI;

namespace BadThefAuto
{
    /// <summary>
    /// Temporary movement-test objective. This is not a campaign mission.
    /// </summary>
    public sealed class MissionDirector : MonoBehaviour
    {
        private static readonly Vector3 TestMarker = new Vector3(0f, 1f, 24f);
        private const float CompletionRadius = 3.5f;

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
            Vector3 playerPosition = player.position;
            playerPosition.y = 0f;
            Vector3 markerPosition = TestMarker;
            markerPosition.y = 0f;

            if (Vector3.SqrMagnitude(playerPosition - markerPosition) <
                CompletionRadius * CompletionRadius)
            {
                completed = true;
                RefreshHud();
            }
        }

        private void RefreshHud()
        {
            if (hud == null) return;
            hud.text = completed
                ? "ТЕСТОВАЯ СЦЕНА · ТОЧКА ДОСТИГНУТА"
                : "BAD THEFT AUTO · ТЕСТОВАЯ СЦЕНА\nДойдите до контрольной точки.";
        }
    }
}
