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
    public float moveSpeed = 15f;
    public float acceleration = 50f;
    [Tooltip("How much of ground acceleration you keep while in air.")]
    [Range(0f, 1f)] public float airControl = 0.5f;

    [Header("Jump & Gravity")]
    public float gravity = -20f;
    public float jumpHeight = 3f;
    [Tooltip("Extra downward pull to keep you glued to uneven ground.")]
    public float stickToGroundForce = 5f;

    [Header("Grounding")]
    [Tooltip("Must include your 'Ground' layer (the MarchingCubes object).")]
    public LayerMask groundMask;
    [Tooltip("Sphere radius used to test ground under the controller.")]
    public float groundProbeRadius = 0.45f;
    [Tooltip("Extra probe distance below feet.")]
    public float groundProbeExtra = 0.3f;
    [Range(0f, 89f)] public float maxGroundAngle = 80f;

    [Header("Jump Quality")]
    [Tooltip("Time after walking off an edge where a jump still works.")]
    public float coyoteTime = 0.12f;
    [Tooltip("Tap jump slightly before landing and still jump.")]
    public float jumpBufferTime = 0.12f;

    private CharacterController cc;
    private Vector3 velocity;        // vertical component
    private Vector3 currentMove;     // smoothed horizontal velocity
    private float coyoteTimer;
    private float jumpBufferTimer;
    private bool grounded;
    private Vector3 groundNormal = Vector3.up;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        // Good defaults for uneven triangle meshes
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
            // Target camera height slightly below the top of controller
            float targetHeight = cc.height * 0.9f;

            // Smooth interpolation to prevent jittering
            Vector3 targetLocalPos = new Vector3(0f, targetHeight, 0f);
            cameraPivot.localPosition = Vector3.Lerp(
                cameraPivot.localPosition,
                targetLocalPos,
                Time.deltaTime * 10f
            );
        }

        // --- Input (WASD) ---
        float ix = Input.GetAxisRaw("Horizontal");
        float iz = Input.GetAxisRaw("Vertical");
        Vector3 inputDir = (transform.right * ix + transform.forward * iz).normalized;

        // --- Jump buffer ---
        if (Input.GetButtonDown("Jump")) jumpBufferTimer = jumpBufferTime;
        else jumpBufferTimer -= Time.deltaTime;

        // --- Ground check ---
        GroundCheck();

        // --- Horizontal target velocity ---
        Vector3 wishVel = inputDir * moveSpeed;
        if (grounded) wishVel = Vector3.ProjectOnPlane(wishVel, groundNormal);

        float accel = grounded ? acceleration : acceleration * airControl;
        currentMove = Vector3.MoveTowards(currentMove, wishVel, accel * Time.deltaTime);

        // --- Vertical (gravity, coyote, jump buffer) ---
        if (grounded)
        {
            coyoteTimer = coyoteTime;

            if (velocity.y < 0f) velocity.y = -stickToGroundForce;

            if (jumpBufferTimer > 0f)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                grounded = false;
                jumpBufferTimer = 0f;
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
            }
        }

        // --- Move Character ---
        Vector3 motion = currentMove * Time.deltaTime;
        motion.y = 0f;
        cc.Move(motion);

        cc.Move(new Vector3(0f, velocity.y, 0f) * Time.deltaTime);
    }

    void GroundCheck()
    {
        Bounds b = cc.bounds;
        Vector3 origin = b.center;
        float probeDist = (b.extents.y - groundProbeRadius) + groundProbeExtra;

        bool hitSomething = Physics.SphereCast(
            origin, groundProbeRadius, Vector3.down,
            out RaycastHit hit, probeDist, groundMask,
            QueryTriggerInteraction.Ignore
        );

        if (!hitSomething)
        {
            hitSomething = Physics.Raycast(
                origin, Vector3.down, out hit, probeDist + groundProbeRadius,
                groundMask, QueryTriggerInteraction.Ignore
            );
        }

        if (hitSomething)
        {
            groundNormal = hit.normal;
            float groundAngle = Vector3.Angle(hit.normal, Vector3.up);
            bool validGround = groundAngle <= maxGroundAngle;

            grounded = validGround && velocity.y <= 0.5f;
        }
        else
        {
            groundNormal = Vector3.up;
            grounded = false;
        }
    }
}
