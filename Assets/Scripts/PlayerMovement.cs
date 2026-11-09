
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

    [SerializeField] private Vector2 groundCheckSize =
        new Vector2(0.7f, 0.1f);

    [SerializeField] private LayerMask groundLayer;

    [Header("References")]
    [SerializeField] private Transform visual;
    [SerializeField] private Knockable knockable;
    [SerializeField] private Animator animator;

    [Header("Diagnostico")]
    [SerializeField] private bool debugJump = true;

    public int FacingDirection { get; private set; } = 1;
    public bool IsGrounded { get; private set; }

    public float SpeedMultiplier { get; set; } = 1f;

    private Rigidbody2D rb;
    private Collider2D bodyCollider;
    private PlayerControls controls;

    private Vector2 moveInput;
    private bool isRunning;

    private float coyoteTimer;
    private float jumpBufferTimer;
    private bool jumpCutRequested;

    private bool groundWarningShown;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<Collider2D>();

        controls = new PlayerControls();
    }

    private void OnEnable()
    {
        controls.Player.Enable();
    }

    private void OnDisable()
    {
        controls.Player.Disable();
    }

    private void OnDestroy()
    {
        controls.Dispose();
    }

    private void Update()
    {
        // MOVIMIENTO NORMAL
        moveInput =
            controls.Player.Move.ReadValue<Vector2>();

        // DETECCION DEL SALTO
        // Acepta el Input System y la barra espaciadora.

        bool jumpPressed =
            controls.Player.Jump.WasPressedThisFrame();

        bool jumpReleased =
            controls.Player.Jump.WasReleasedThisFrame();

        if (Keyboard.current != null)
        {
            if (Keyboard.current.spaceKey.wasPressedThisFrame)
                jumpPressed = true;

            if (Keyboard.current.spaceKey.wasReleasedThisFrame)
                jumpReleased = true;
        }

        if (jumpPressed)
        {
            // Guardar solicitud de salto.
            jumpBufferTimer = jumpBufferTime;
            jumpCutRequested = false;

            if (debugJump)
            {
                Debug.Log(
                    "SALTO: tecla detectada. " +
                    "IsGrounded=" + IsGrounded +
                    " | Coyote=" + coyoteTimer.ToString("F3"),
                    this
                );
            }
        }

        if (jumpReleased)
        {
            jumpCutRequested = true;
        }

        // DIRECCION DEL PERSONAJE
        UpdateFacing();

        bool isMoving =
            Mathf.Abs(moveInput.x) > 0.1f;

        // CORRER CON SHIFT
        isRunning =
            isMoving &&
            Keyboard.current != null &&
            (
                Keyboard.current.leftShiftKey.isPressed ||
                Keyboard.current.rightShiftKey.isPressed
            );

        // ANIMACIONES DE MOVIMIENTO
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

        // Reducir el buffer despues de comprobar el salto.
        if (jumpBufferTimer > 0f)
        {
            jumpBufferTimer = Mathf.Max(
                0f,
                jumpBufferTimer - Time.fixedDeltaTime
            );
        }
    }

    // ======================================
    // DETECCION DEL SUELO
    // ======================================

    private void CheckGround()
    {
        if (groundCheck == null)
        {
            if (!groundWarningShown)
            {
                Debug.LogError(
                    "PlayerMovement: GroundCheck no asignado.",
                    this
                );

                groundWarningShown = true;
            }

            IsGrounded = false;

            coyoteTimer = Mathf.Max(
                0f,
                coyoteTimer - Time.fixedDeltaTime
            );

            return;
        }

        bool touchingGround =
            Physics2D.OverlapBox(
                groundCheck.position,
                groundCheckSize,
                0f,
                groundLayer
            ) != null;

        // No refrescar coyote mientras sube.
        IsGrounded =
            touchingGround &&
            rb.linearVelocity.y <= 0.1f;

        if (IsGrounded)
        {
            coyoteTimer = coyoteTime;
        }
        else
        {
            coyoteTimer = Mathf.Max(
                0f,
                coyoteTimer - Time.fixedDeltaTime
            );
        }
    }

    // ======================================
    // MOVIMIENTO HORIZONTAL
    // ======================================

    private void ApplyHorizontalMovement()
    {
        // Respetar el knockback.
        if (knockable != null && knockable.IsStunned)
        {
            return;
        }

        float currentSpeed =
            isRunning ? runSpeed : moveSpeed;

        float targetSpeed =
            moveInput.x *
            currentSpeed *
            SpeedMultiplier;

        float rate =
            Mathf.Abs(targetSpeed) > 0.01f
            ? acceleration
            : deceleration;

        float newSpeedX = Mathf.MoveTowards(
            rb.linearVelocity.x,
            targetSpeed,
            rate * Time.fixedDeltaTime
        );

        rb.linearVelocity = new Vector2(
            newSpeedX,
            rb.linearVelocity.y
        );
    }

    // ======================================
    // SALTO
    // ======================================

    private void ApplyJump()
    {
        if (jumpBufferTimer > 0f &&
            coyoteTimer > 0f)
        {
            rb.linearVelocity = new Vector2(
                rb.linearVelocity.x,
                jumpForce
            );

            jumpBufferTimer = 0f;
            coyoteTimer = 0f;

            if (debugJump)
            {
                Debug.Log(
                    "SALTO EJECUTADO: velocidad Y = " +
                    rb.linearVelocity.y,
                    this
                );
            }
        }

        // Salto corto al soltar la tecla.
        if (jumpCutRequested)
        {
            if (rb.linearVelocity.y > 0f)
            {
                rb.linearVelocity = new Vector2(
                    rb.linearVelocity.x,
                    rb.linearVelocity.y *
                    jumpCutMultiplier
                );
            }

            jumpCutRequested = false;
        }
    }

    // ======================================
    // LIMITAR CAIDA
    // ======================================

    private void ClampFallSpeed()
    {
        if (rb.linearVelocity.y < -maxFallSpeed)
        {
            rb.linearVelocity = new Vector2(
                rb.linearVelocity.x,
                -maxFallSpeed
            );
        }
    }

    // ======================================
    // DIRECCION DEL PERSONAJE
    // ======================================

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

        if (visual == null)
            return;

        Vector3 scale = visual.localScale;

        scale.x =
            Mathf.Abs(scale.x) * FacingDirection;

        visual.localScale = scale;
    }

    // ======================================
    // VISUALIZAR GROUNDCHECK
    // ======================================

    private void OnDrawGizmosSelected()
    {
        if (groundCheck == null)
            return;

        Gizmos.color = Color.green;

        Gizmos.DrawWireCube(
            groundCheck.position,
            groundCheckSize
        );
    }
}
