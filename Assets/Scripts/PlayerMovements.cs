using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    public CharacterController controller;

    [Header("Movement")]
    public float speed = 12f;
    public float gravity = -9.81f * 2f;
    public float jumpHeight = 3f;

    [Header("Grounding")]
    public Transform groundCheck;        // optional; if null we'll use controller center
    public float groundDistance = 0.35f; // how far below feet we snap-check
    public LayerMask groundMask;

    Vector3 velocity;
    bool isGrounded;

    void Update()
    {
        // 1) Horizontal input
        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");
        Vector3 move = transform.right * x + transform.forward * z;
        controller.Move(move * speed * Time.deltaTime);

        // 2) Robust ground test (controller.isGrounded OR spherecast)
        isGrounded = controller.isGrounded || GroundedSphereCast();

        // 3) Snap down when grounded (keeps us stuck to uneven triangles)
        if (isGrounded && velocity.y < 0f)
            velocity.y = -2f;

        // 4) Jump
        if (Input.GetButtonDown("Jump") && isGrounded)
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);

        // 5) Gravity + vertical move
        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }

    bool GroundedSphereCast()
    {
        // pick an origin near the controller center
        Vector3 origin;
        if (groundCheck != null)
            origin = groundCheck.position + Vector3.up * 0.05f; // small lift to avoid stuck-in-ground
        else
            origin = controller.bounds.center;

        float radius = Mathf.Max(0.05f, controller.radius * 0.95f);
        float distance = groundDistance + 0.05f;

        // ignore triggers
        return Physics.SphereCast(origin, radius, Vector3.down, out _, distance, groundMask, QueryTriggerInteraction.Ignore);
    }
}
