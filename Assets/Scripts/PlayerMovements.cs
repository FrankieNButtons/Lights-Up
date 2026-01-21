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
    [Header("Dash")]
    public float dashDuration = 0.35f;
    public float dashSpeedMultiplier = 2f;
    public float dashDoubleTapWindow = 0.25f;

    [Header("Audio")]
    public AudioSource footstepSource;
    public AudioClip walkClip;
    public float walkInterval = 0.5f;
    public float runInterval = 0.25f;
    public AudioSource caveAmbSource;
    public AudioClip caveAmbClip;
    public LayerMask caveOcclusionMask;
    public float caveRayDistance = 200f;
    public float caveCheckInterval = 0.5f;
    public Vector2 caveAmbIntervalRange = new Vector2(12f, 22f);

    // Assignable Animator
    public Animator animator;

    public bool IsMoving { get; private set; }
    public bool IsMining { get; private set; }
    public bool IsGrounded => grounded;
    public bool IsAirborne => !grounded;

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
    private float dashTimer;
    private float lastWPressTime;
    private float _footstepTimer;
    private float _caveCheckTimer;
    private float _nextCaveAmbTime;
    private bool _isInCave;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        // Set essential CharacterController properties
        cc.slopeLimit = Mathf.Clamp(maxGroundAngle, 30f, 80f);
        cc.stepOffset = 0.01f;

        if (footstepSource == null)
            footstepSource = gameObject.AddComponent<AudioSource>();
        footstepSource.playOnAwake = false;
        footstepSource.spatialBlend = 0f;
        footstepSource.volume = 1f;

        if (caveAmbSource == null)
            caveAmbSource = gameObject.AddComponent<AudioSource>();
        caveAmbSource.playOnAwake = false;
        caveAmbSource.loop = false;
        caveAmbSource.spatialBlend = 0f;
        caveAmbSource.volume = 1f;

        if (caveOcclusionMask.value == 0)
            caveOcclusionMask = groundMask;
    }

    void Update()
    {
        // --- Input ---
        float ix = Input.GetAxisRaw("Horizontal");
        float iz = Input.GetAxisRaw("Vertical");
        Vector3 inputDir = (transform.right * ix + transform.forward * iz).normalized;
        bool wDown = Input.GetKeyDown(KeyCode.W);
        bool wHeld = Input.GetKey(KeyCode.W);
        bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        if (wDown)
        {
            if (Time.time - lastWPressTime <= dashDoubleTapWindow)
                dashTimer = dashDuration;
            lastWPressTime = Time.time;
        }
        if (shiftHeld && wHeld)
            dashTimer = dashDuration;
        if (!wHeld)
            dashTimer = 0f;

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
            dashTimer = 0f;
        }

        IsMining = isMining;
        IsMoving = isMoving;

        // --- Animator Update ---
        if (animator != null)
        {
            animator.SetBool("Move", isMoving);
            animator.SetBool("Mine", isMining);
        }

        // --- Ground check ---
        GroundCheck();

        // --- Horizontal motion ---
        bool isDashing = dashTimer > 0f;
        float speed = moveSpeed * (isDashing ? dashSpeedMultiplier : 1f);
        Vector3 wishVel = inputDir * speed;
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

        if (dashTimer > 0f && wHeld)
            dashTimer = dashDuration;
        else if (dashTimer > 0f)
            dashTimer -= Time.deltaTime;

        if (animator != null)
            animator.speed = isDashing ? dashSpeedMultiplier : 1f;

        UpdateFootsteps(isMoving, grounded, isDashing);
        UpdateCaveAmbience();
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

    private void UpdateFootsteps(bool isMoving, bool isGrounded, bool isRunning)
    {
        if (!isMoving || !isGrounded || walkClip == null)
        {
            _footstepTimer = 0f;
            return;
        }

        float interval = isRunning ? runInterval : walkInterval;
        _footstepTimer += Time.deltaTime;
        if (_footstepTimer >= interval)
        {
            _footstepTimer = 0f;
            if (footstepSource != null)
                footstepSource.PlayOneShot(walkClip);
        }
    }

    private void UpdateCaveAmbience()
    {
        _caveCheckTimer -= Time.deltaTime;
        if (_caveCheckTimer <= 0f)
        {
            _caveCheckTimer = caveCheckInterval;
            bool inCaveNow = Physics.Raycast(
                transform.position + Vector3.up * 0.1f,
                Vector3.up,
                out _,
                caveRayDistance,
                caveOcclusionMask,
                QueryTriggerInteraction.Ignore
            );

            if (inCaveNow && !_isInCave)
            {
                PlayCaveAmbience();
                ScheduleNextCaveAmbience();
            }
            else if (!inCaveNow)
            {
                _nextCaveAmbTime = 0f;
            }

            _isInCave = inCaveNow;
        }

        if (_isInCave && caveAmbClip != null && Time.time >= _nextCaveAmbTime)
        {
            PlayCaveAmbience();
            ScheduleNextCaveAmbience();
        }
    }

    private void PlayCaveAmbience()
    {
        if (caveAmbSource == null || caveAmbClip == null) return;
        if (caveAmbSource.isPlaying) return;
        caveAmbSource.PlayOneShot(caveAmbClip);
    }

    private void ScheduleNextCaveAmbience()
    {
        float min = Mathf.Max(0.1f, caveAmbIntervalRange.x);
        float max = Mathf.Max(min, caveAmbIntervalRange.y);
        _nextCaveAmbTime = Time.time + Random.Range(min, max);
    }
}
