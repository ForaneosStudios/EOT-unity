using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerDash : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Transform visual;
    [SerializeField] private MonoBehaviour playerMovement;

    [Header("Dash Settings")]
    [SerializeField] private float dashSpeed = 20f;
    [SerializeField] private float dashDuration = 0.4f;
    [SerializeField] private float dashCooldown = 0.6f;

    private Rigidbody2D rb;
    private PlayerUpgrades upgrades;
    private Health health;

    private float originalGravity;
    private float dashEndTime;
    private float nextDashTime;

    private int dashDirection;
    private bool movementWasEnabled;

    public bool IsDashing { get; private set; }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        upgrades = GetComponentInParent<PlayerUpgrades>();
        health = GetComponentInParent<Health>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (spriteRenderer == null && animator != null)
        {
            spriteRenderer =
                animator.GetComponentInChildren<SpriteRenderer>();
        }

        // Mantener detección continua durante movimientos rápidos.
        rb.collisionDetectionMode =
            CollisionDetectionMode2D.Continuous;
    }

    private void Update()
    {
        if (IsDashing)
        {
            if (Time.time >= dashEndTime)
                EndDash();

            return;
        }

        if (Time.time < nextDashTime)
            return;

        bool dashPressed = false;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
            dashPressed = Keyboard.current.qKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        dashPressed = Input.GetKeyDown(KeyCode.Q);
#endif

        if (dashPressed)
            StartDash();
    }

    private void FixedUpdate()
    {
        if (!IsDashing)
            return;

        rb.linearVelocity = new Vector2(
            dashDirection * dashSpeed,
            0f
        );
    }

    private void StartDash()
    {
        if (health != null && health.IsDead)
            return;

        if (animator == null)
        {
            Debug.LogError(
                "PlayerDash: no se encontro el Animator del personaje.",
                this
            );
            return;
        }

        if (visual == null)
        {
            Debug.LogError(
                "PlayerDash: asigna el objeto Visual.",
                this
            );
            return;
        }

        dashDirection = visual.localScale.x < 0f ? -1 : 1;

        originalGravity = rb.gravityScale;

        movementWasEnabled =
            playerMovement != null && playerMovement.enabled;

        if (movementWasEnabled)
            playerMovement.enabled = false;

        IsDashing = true;

        dashEndTime = Time.time + dashDuration;

        float cooldownMultiplier =
            upgrades != null
                ? upgrades.DashCooldownMultiplier
                : 1f;

        nextDashTime =
            dashEndTime + dashCooldown * cooldownMultiplier;

        // El dash conserva las colisiones normales.
        rb.gravityScale = 0f;

        rb.linearVelocity = new Vector2(
            dashDirection * dashSpeed,
            0f
        );

        animator.SetTrigger("Dash");
    }

    private void EndDash()
    {
        if (!IsDashing)
            return;

        IsDashing = false;

        rb.gravityScale = originalGravity;

        rb.linearVelocity = new Vector2(
            0f,
            rb.linearVelocity.y
        );

        if (playerMovement != null && movementWasEnabled)
            playerMovement.enabled = true;
    }

    private void OnDisable()
    {
        if (IsDashing)
            EndDash();
    }
}