using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 8f;
    [SerializeField] private float acceleration = 80f;
    [SerializeField] private float deceleration = 100f;
    [SerializeField] private float runSpeed = 8f;

    [Header("Jump")]
    [SerializeField] private float jumpForce = 14f;
    [SerializeField] private float jumpCutMultiplier = 0.5f;
    [SerializeField] private float coyoteTime = 0.1f;
    [SerializeField] private float jumpBufferTime = 0.1f;
    [SerializeField] private float maxFallSpeed = 20f;

    [Header("Ground Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private Vector2 groundCheckSize = new Vector2(0.7f, 0.1f);
    [SerializeField] private LayerMask groundLayer;

    [Header("References")]
    [SerializeField] private Transform visual;
    [SerializeField] private Knockable knockable;
    [SerializeField] private Animator animator;
    // Public state read by other scripts (attack, dash, animations)
    public int FacingDirection { get; private set; } = 1;
    public bool IsGrounded { get; private set; }

    // Used later by the charged attack to slow the player down
    public float SpeedMultiplier { get; set; } = 1f;

    private Rigidbody2D rb;
    private PlayerControls controls;
    private Vector2 moveInput;
    private bool isRunning;

    private float coyoteTimer;
    private float jumpBufferTimer;
    private bool jumpCutRequested;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        controls = new PlayerControls();
    }

    private void OnEnable()
    {
        controls.Player.Enable();
        controls.Player.Jump.performed += OnJumpPerformed;
        controls.Player.Jump.canceled += OnJumpCanceled;
    }

    private void OnDisable()
    {
        controls.Player.Jump.performed -= OnJumpPerformed;
        controls.Player.Jump.canceled -= OnJumpCanceled;
        controls.Player.Disable();
    }

    private void OnDestroy()
    {
        controls.Dispose();
    }

    private void Update()
{
    moveInput = controls.Player.Move.ReadValue<Vector2>();

    if (jumpBufferTimer > 0f)
    {
        jumpBufferTimer -= Time.deltaTime;
    }

    UpdateFacing();

    bool isMoving = Mathf.Abs(moveInput.x) > 0.1f;

    isRunning = isMoving &&
                Keyboard.current != null &&
                (Keyboard.current.leftShiftKey.isPressed ||
                 Keyboard.current.rightShiftKey.isPressed);

    if (animator != null)
    {
        animator.SetBool("Walking", isMoving);
        animator.SetBool("MVP_Running", isRunning);
    }
}

    private void FixedUpdate()
    {
        CheckGround();
        ApplyHorizontalMovement();
        ApplyJump();
        ClampFallSpeed();
    }

    private void OnJumpPerformed(InputAction.CallbackContext context)
    {
        jumpBufferTimer = jumpBufferTime;
    }

    private void OnJumpCanceled(InputAction.CallbackContext context)
    {
        jumpCutRequested = true;
    }

    private void CheckGround()
    {
        bool touchingGround = Physics2D.OverlapBox(groundCheck.position, groundCheckSize, 0f, groundLayer);

        // Ignore ground while moving up so the jump doesn't refresh coyote time
        IsGrounded = touchingGround && rb.linearVelocity.y <= 0.1f;

        if (IsGrounded)
        {
            coyoteTimer = coyoteTime;
        }
        else
        {
            coyoteTimer -= Time.fixedDeltaTime;
        }
    }

    private void ApplyHorizontalMovement()
{
    // Let the knockback play out without overwriting the velocity
    if (knockable != null && knockable.IsStunned)
    {
        return;
    }

    float currentSpeed = isRunning ? runSpeed : moveSpeed;

    float targetSpeed = moveInput.x * currentSpeed * SpeedMultiplier;

    float rate = Mathf.Abs(targetSpeed) > 0.01f
        ? acceleration
        : deceleration;

    float newSpeedX = Mathf.MoveTowards(
        rb.linearVelocity.x,
        targetSpeed,
        rate * Time.fixedDeltaTime
    );

    rb.linearVelocity = new Vector2(newSpeedX, rb.linearVelocity.y);
}

    private void ApplyJump()
    {
        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
        }

        // Releasing the button early makes a shorter jump
        if (jumpCutRequested)
        {
            if (rb.linearVelocity.y > 0f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpCutMultiplier);
            }
            jumpCutRequested = false;
        }
    }

    private void ClampFallSpeed()
    {
        if (rb.linearVelocity.y < -maxFallSpeed)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, -maxFallSpeed);
        }
    }

    private void UpdateFacing()
    {
        if (moveInput.x > 0.1f)
        {
            FacingDirection = 1;
        }
        else if (moveInput.x < -0.1f)
        {
            FacingDirection = -1;
        }

        Vector3 scale = visual.localScale;
        scale.x = Mathf.Abs(scale.x) * FacingDirection;
        visual.localScale = scale;
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck == null)
        {
            return;
        }

        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
    }
}