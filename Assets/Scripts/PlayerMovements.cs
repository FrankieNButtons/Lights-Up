using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Parent of Main Camera. Camera height auto-adjusts to controller.")]
    public Transform cameraPivot;
    [Tooltip("Animator on the miner (usually on the same GameObject as this script).")]
    public Animator animator;

    [Header("Animator Parameters (exact names in Animator)")]
    public string speedParam = "Speed";      // Float (0..1)
    public string isGroundedParam = "IsGrounded"; // Bool (optional)
    public string yVelParam = "YVel";        // Float (optional)
    public string mineTrigger = "Mine";      // Trigger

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

        if (animator == null) animator = GetComponent<Animator>();
        if (animator != null) animator.applyRootMotion = false; // we move with CharacterController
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
        }
        else jumpBufferTimer -= Time.deltaTime;

        // trigger mining (left mouse) — optional
        if (Input.GetMouseButtonDown(0) && animator != null && !string.IsNullOrEmpty(mineTrigger))
        {
            animator.ResetTrigger(mineTrigger);
            animator.SetTrigger(mineTrigger);
        }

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

        // --- Move ---
        Vector3 motion = currentMove * Time.deltaTime;
        motion.y = 0f;
        cc.Move(motion);
        cc.Move(new Vector3(0f, velocity.y, 0f) * Time.deltaTime);

        // --- Animator sync ---
        if (animator != null)
        {
            // magnitude of intended planar motion (0..moveSpeed) → normalize to 0..1
            float planSpeed01 = Mathf.Clamp01(currentMove.magnitude / Mathf.Max(0.001f, moveSpeed));
            if (!string.IsNullOrEmpty(speedParam)) animator.SetFloat(speedParam, planSpeed01);
            if (!string.IsNullOrEmpty(isGroundedParam)) animator.SetBool(isGroundedParam, grounded);
            if (!string.IsNullOrEmpty(yVelParam)) animator.SetFloat(yVelParam, velocity.y);
        }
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

            grounded = validGround;

            if (hit.distance > castDistance * 0.9f && velocity.y <= 0f)
                grounded = false;
        }
        else
        {
            grounded = false;
            groundNormal = Vector3.up;
        }
    }
}