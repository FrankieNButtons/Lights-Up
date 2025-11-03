using UnityEngine;

public class MouseMovement : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The player root object that should rotate horizontally.")]
    public Transform playerBody;

    [Header("Settings")]
    [Tooltip("Mouse sensitivity multiplier.")]
    public float mouseSensitivity = 1500f;

    private float xRotation = 0f;

    void Start()
    {
        // Lock and hide cursor
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        // --- Read mouse input ---
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;

        // --- Vertical rotation (pitch) ---
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f); // limit look up/down

        // apply to camera pivot (this GameObject)
        transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        // --- Horizontal rotation (yaw) ---
        if (playerBody != null)
        {
            playerBody.Rotate(Vector3.up * mouseX);
        }
    }
}
