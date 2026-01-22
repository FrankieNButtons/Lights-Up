using UnityEngine;

public class MouseMovement : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The player root object that should rotate horizontally.")]
    public Transform playerBody;

    [Header("Settings")]
    [Tooltip("Mouse sensitivity multiplier.")]
    public float mouseSensitivity = 1000f;

    private float xRotation = 0f;

    void Start()
    {
        GameSettings.Load();
        mouseSensitivity = GameSettings.MouseSensitivity;
        // Lock and hide cursor
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        float sensitivity = GameSettings.MouseSensitivity;
        // --- Read mouse input ---
        float mouseX = Input.GetAxis("Mouse X") * sensitivity * Time.deltaTime;
        float mouseY = Input.GetAxis("Mouse Y") * sensitivity * Time.deltaTime;

        // --- Vertical rotation (pitch) ---
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 55f);

        // apply to camera pivot (this GameObject)
        transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        // --- Horizontal rotation (yaw) ---
        if (playerBody != null)
        {
            playerBody.Rotate(Vector3.up * mouseX);
        }
    }
}
