using UnityEngine;
using UnityEngine.UI;

namespace BadThefAuto
{
    /// <summary>Temporary movement-test objective; not a campaign mission.</summary>
    public sealed class MissionDirector : MonoBehaviour
    {
        private static readonly Vector3 TestMarker = new Vector3(0f, 0.1f, 24f);
        private const float CompletionRadius = 3.5f;

        private Transform player;
        private Text hud;
        private GameObject markerRoot;
        private Material markerMaterial;
        private bool completed;

        public void Initialize(Transform playerTransform)
        {
            player = playerTransform;
            CreateVisibleMarker();
        }

        public void SetHud(Text text)
        {
            hud = text;
            RefreshHud();
        }

        private void CreateVisibleMarker()
        {
            markerRoot = new GameObject("Prototype Objective Marker");
            markerRoot.transform.position = TestMarker;

            markerMaterial = new Material(Shader.Find("Standard"));
            markerMaterial.color = new Color(0.15f, 0.9f, 0.45f);
            markerMaterial.EnableKeyword("_EMISSION");
            markerMaterial.SetColor("_EmissionColor", new Color(0.05f, 0.8f, 0.2f));

            GameObject baseRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseRing.name = "Objective Ground Ring";
            baseRing.transform.SetParent(markerRoot.transform, false);
            baseRing.transform.localPosition = Vector3.zero;
            baseRing.transform.localScale = new Vector3(2.4f, 0.035f, 2.4f);
            ApplyMarkerMaterial(baseRing);

            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "Objective Beacon";
            beacon.transform.SetParent(markerRoot.transform, false);
            beacon.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            beacon.transform.localScale = new Vector3(0.16f, 1.1f, 0.16f);
            ApplyMarkerMaterial(beacon);

            GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crown.name = "Objective Beacon Light";
            crown.transform.SetParent(markerRoot.transform, false);
            crown.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            crown.transform.localScale = Vector3.one * 0.48f;
            ApplyMarkerMaterial(crown);
        }

        private void ApplyMarkerMaterial(GameObject part)
        {
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = markerMaterial;
        }

        private void Update()
        {
            if (markerRoot != null && !completed)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 2.4f) * 0.08f;
                markerRoot.transform.localScale = new Vector3(pulse, 1f, pulse);
                markerRoot.transform.Rotate(Vector3.up, 28f * Time.deltaTime, Space.World);
            }

            if (completed || player == null) return;
            Vector3 playerPosition = player.position;
            playerPosition.y = 0f;
            Vector3 markerPosition = TestMarker;
            markerPosition.y = 0f;

            if (Vector3.SqrMagnitude(playerPosition - markerPosition) <
                CompletionRadius * CompletionRadius)
            {
                completed = true;
                if (markerRoot != null) markerRoot.SetActive(false);
                RefreshHud();
            }
        }

        private void RefreshHud()
        {
            if (hud == null) return;
            hud.text = completed
                ? "ТЕСТОВАЯ СЦЕНА · ТОЧКА ДОСТИГНУТА"
                : "BAD THEFT AUTO · ТЕСТОВАЯ СЦЕНА\nСледуйте к зелёному маяку.";
        }

        private void OnDestroy()
        {
            if (markerMaterial != null) Destroy(markerMaterial);
        }
    }
}
