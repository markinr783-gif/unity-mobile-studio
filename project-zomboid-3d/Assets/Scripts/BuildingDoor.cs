using UnityEngine;

namespace LastDays
{
    /// <summary>
    /// Opens the hinged starter-house door while the survivor is close enough
    /// to pass through, then closes it after the doorway is clear.
    /// </summary>
    public sealed class BuildingDoor : MonoBehaviour
    {
        [SerializeField] private float openAngle = -105f;
        [SerializeField] private float turnSpeed = 8f;

        private bool wantsOpen;
        private Quaternion closedRotation;
        private Quaternion openRotation;

        private void Awake()
        {
            closedRotation = transform.localRotation;
            openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
        }

        private void Update()
        {
            Quaternion target = wantsOpen ? openRotation : closedRotation;
            transform.localRotation = Quaternion.Slerp(
                transform.localRotation, target, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                wantsOpen = true;
        }

        private void OnTriggerStay(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                wantsOpen = true;
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null)
                wantsOpen = false;
        }

        private void OnDisable()
        {
            wantsOpen = false;
        }
    }
}
