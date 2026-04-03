using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    public float moveSpeed = 5f;
    public float mouseSensitivity = 2f;

    private CharacterController controller;
    private float verticalVelocity = 0f;
    private float gravity = -9.81f;
    private Camera cam;          // 👈 שים לב: Camera ולא Transform
    private float xRotation = 0f;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        cam = GetComponentInChildren<Camera>();   // 👈 עכשיו זה חוקי

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        // תנועה במישור – W A S D
        float h = Input.GetAxis("Horizontal");  // A / D
        float v = Input.GetAxis("Vertical");    // W / S

        Vector3 move = transform.right * h + transform.forward * v;
        controller.Move(move * moveSpeed * Time.deltaTime);

        // גרביטציה
        if (controller.isGrounded && verticalVelocity < 0)
            verticalVelocity = -2f;

        verticalVelocity += gravity * Time.deltaTime;
        controller.Move(Vector3.up * verticalVelocity * Time.deltaTime);

        // סיבוב עם העכבר
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        // סיבוב ימין/שמאל של הגוף
        transform.Rotate(Vector3.up * mouseX);

        // סיבוב מעלה/מטה של המצלמה
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -80f, 80f);
        cam.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }
}
