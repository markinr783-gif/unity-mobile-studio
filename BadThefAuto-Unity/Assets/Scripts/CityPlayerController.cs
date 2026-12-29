using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed class CityPlayerController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5.5f;
    [SerializeField] private float gravity = -18f;
    private CharacterController controller;
    private Camera followCamera;
    private Vector2 touchMove;
    private float verticalSpeed;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        followCamera = Camera.main;
        if (followCamera != null)
        {
            followCamera.transform.position = transform.position + new Vector3(0f, 5f, -7f);
            followCamera.transform.LookAt(transform.position + Vector3.up * 1.2f);
        }
    }

    private void Update()
    {
        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")) + touchMove;
        input = Vector2.ClampMagnitude(input, 1f);
        Vector3 forward = followCamera != null ? Vector3.ProjectOnPlane(followCamera.transform.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 right = followCamera != null ? Vector3.ProjectOnPlane(followCamera.transform.right, Vector3.up).normalized : Vector3.right;
        Vector3 move = (right * input.x + forward * input.y) * moveSpeed;

        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += gravity * Time.deltaTime;
        move.y = verticalSpeed;
        controller.Move(move * Time.deltaTime);

        if (followCamera != null)
        {
            Vector3 desired = transform.position - transform.forward * 7f + Vector3.up * 4.5f;
            followCamera.transform.position = Vector3.Lerp(followCamera.transform.position, desired, Time.deltaTime * 5f);
            followCamera.transform.LookAt(transform.position + Vector3.up * 1.2f);
        }
        if (move.sqrMagnitude > 0.1f)
        {
            Vector3 facing = new Vector3(move.x, 0f, move.z);
            if (facing.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(facing), Time.deltaTime * 12f);
        }
    }

    private void OnGUI()
    {
        const int size = 76;
        int x = 24;
        int y = Screen.height - size - 28;
        GUIStyle style = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold };
        GUI.Label(new Rect(x, y - 28, 220, 24), "MOVE");
        if (GUI.RepeatButton(new Rect(x + size, y, size, size), "↑", style)) touchMove.y = 1f;
        else if (GUI.RepeatButton(new Rect(x + size, y + size, size, size), "↓", style)) touchMove.y = -1f;
        else touchMove.y = 0f;
        if (GUI.RepeatButton(new Rect(x, y + size, size, size), "←", style)) touchMove.x = -1f;
        else if (GUI.RepeatButton(new Rect(x + size * 2, y + size, size, size), "→", style)) touchMove.x = 1f;
        else touchMove.x = 0f;
    }
}
