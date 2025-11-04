using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Parent of Main Camera. Camera height auto-adjusts to controller.")]
    public Transform cameraPivot;

    [Header("Move")]
    public float moveSpeed = 5f;
    public float acceleration = 50f;
    [Range(0f, 1f)] public float airControl = 0.5f;

    [Header("Jump & Gravity")]
    public float gravity = -2 * 9.86f;
    public float jumpHeight = 3f;
    public float stickToGroundForce = 5f;

    [Header("Grounding")]
    public LayerMask groundMask;
    public float groundProbeRadius = 1.0f;
    public float groundProbeExtra = 0.3f;
    [Range(0f, 89f)] public float maxGroundAngle = 80f;

    [Header("Jump Quality")]
    public float coyoteTime = 0.12f;
    public float jumpBufferTime = 0.12f;

    private CharacterController cc;
    private Vector3 velocity;
    private Vector3 currentMove;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private bool grounded;
    private Vector3 groundNormal = Vector3.up;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        cc.slopeLimit = Mathf.Clamp(maxGroundAngle, 30f, 80f);
        cc.stepOffset = 0.35f;
        cc.skinWidth = 0.06f;
        cc.minMoveDistance = 0f;
    }

    void Update()
    {
        // --- Dynamic Camera Height ---
        if (cameraPivot != null)
        {
            float targetHeight = cc.height * 0.9f;
            Vector3 targetLocalPos = new Vector3(0f, targetHeight, 0f);
            cameraPivot.localPosition = Vector3.Lerp(
                cameraPivot.localPosition,
                targetLocalPos,
                Time.deltaTime * 10f
            );
        }

        // --- Input ---
        float ix = Input.GetAxisRaw("Horizontal");
        float iz = Input.GetAxisRaw("Vertical");
        Vector3 inputDir = (transform.right * ix + transform.forward * iz).normalized;

        if (Input.GetButtonDown("Jump"))
        {
            jumpBufferTimer = jumpBufferTime;
            // Debug.Log("[Jump Input] Jump key pressed");
        }
        else jumpBufferTimer -= Time.deltaTime;

        // --- Ground check ---
        GroundCheck();

        // --- Horizontal motion ---
        Vector3 wishVel = inputDir * moveSpeed;
        if (grounded) wishVel = Vector3.ProjectOnPlane(wishVel, groundNormal);
        float accel = grounded ? acceleration : acceleration * airControl;
        currentMove = Vector3.MoveTowards(currentMove, wishVel, accel * Time.deltaTime);

        // --- Gravity & Jump ---
        if (grounded)
        {
            coyoteTimer = coyoteTime;

            if (jumpBufferTimer <= 0f && velocity.y < 0f)
                velocity.y = Mathf.Max(velocity.y, -stickToGroundForce);

            if (jumpBufferTimer > 0f)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                grounded = false;
                coyoteTimer = 0f;
                jumpBufferTimer = 0f;
                // Debug.Log($"[Jump Triggered]  velocity.y={velocity.y:F2}, normal={groundNormal}");
            }
        }
        else
        {
            coyoteTimer -= Time.deltaTime;
            velocity.y += gravity * Time.deltaTime;

            if (jumpBufferTimer > 0f && coyoteTimer > 0f)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                jumpBufferTimer = 0f;
                // Debug.Log($"[Coyote Jump]  velocity.y={velocity.y:F2}");
            }
        }

        // --- Move ---
        Vector3 motion = currentMove * Time.deltaTime;
        motion.y = 0f;
        cc.Move(motion);
        cc.Move(new Vector3(0f, velocity.y, 0f) * Time.deltaTime);
    }

    void GroundCheck()
    {
        Bounds b = cc.bounds;
        Vector3 origin = b.center;
        float castDistance = b.extents.y + groundProbeExtra;

        bool hitSomething = Physics.SphereCast(
            origin, groundProbeRadius, Vector3.down,
            out RaycastHit hit, castDistance, groundMask, QueryTriggerInteraction.Ignore
        );

        if (hitSomething)
        {
            groundNormal = hit.normal;
            float angle = Vector3.Angle(Vector3.up, groundNormal);
            bool validGround = angle <= maxGroundAngle;
            bool prev = grounded;

            grounded = validGround;

            if (hit.distance > castDistance * 0.9f && velocity.y <= 0f)
                grounded = false;

            // if (grounded != prev || Input.GetButtonDown("Jump"))
            //     Debug.Log($"[GroundCheck] grounded={grounded}, angle={angle:F1}, velY={velocity.y:F2}");
        }
        else
        {
            grounded = false;
            groundNormal = Vector3.up;
        }
    }
}
