using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    // Minimal Public Properties for Functionality
    public float moveSpeed = 5f;
    public float acceleration = 50f;
    [Range(0f, 1f)] public float airControl = 0.5f;
    public float gravity = -2 * 9.86f;
    public float jumpHeight = 3f;
    public float stickToGroundForce = 5f;
    public float coyoteTime = 0.12f;
    public float jumpBufferTime = 0.12f;

    // Assignable Animator
    public Animator animator;

    // Grounding properties
    public LayerMask groundMask;
    public float groundProbeRadius = 1.0f;
    public float groundProbeExtra = 0.3f;
    [Range(0f, 89f)] public float maxGroundAngle = 80f;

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
        // Set essential CharacterController properties
        cc.slopeLimit = Mathf.Clamp(maxGroundAngle, 30f, 80f);
        cc.stepOffset = 0.01f;
    }

    void Update()
    {
        // --- Input ---
        float ix = Input.GetAxisRaw("Horizontal");
        float iz = Input.GetAxisRaw("Vertical");
        Vector3 inputDir = (transform.right * ix + transform.forward * iz).normalized;

        // --- Jump Input Buffer ---
        if (Input.GetButtonDown("Jump"))
            jumpBufferTimer = jumpBufferTime;
        else
            jumpBufferTimer -= Time.deltaTime;

        // --- Animator Flags & Input Override ---
        bool isMining = Input.GetMouseButton(0);
        bool isMoving = inputDir.sqrMagnitude > 0.01f;

        if (isMining)
        {
            // Stop movement while mining
            isMoving = false;
            inputDir = Vector3.zero;
        }

        // --- Animator Update ---
        if (animator != null)
        {
            animator.SetBool("Move", isMoving);
            animator.SetBool("Mine", isMining);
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
        else // In air
        {
            coyoteTimer -= Time.deltaTime;
            velocity.y += gravity * Time.deltaTime;

            // Coyote time jump
            if (jumpBufferTimer > 0f && coyoteTimer > 0f)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                jumpBufferTimer = 0f;
            }
        }

        // --- Move ---
        // Separate planar and vertical motion
        Vector3 planarMotion = currentMove * Time.deltaTime;
        Vector3 verticalMotion = new Vector3(0f, velocity.y, 0f) * Time.deltaTime;
        
        cc.Move(planarMotion);
        cc.Move(verticalMotion);
    }

    void GroundCheck()
    {
        // Use SphereCast to determine grounding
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

            // If near max distance and falling, assume not fully grounded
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