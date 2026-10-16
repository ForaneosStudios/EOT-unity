using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyPatrol : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 2.5f;
    [SerializeField] private int startDirection = 1;
    [SerializeField] private float turnCooldown = 0.25f;

    [Header("Detection")]
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private Vector2 wallCheckOffset = new Vector2(0.45f, 0.6f);
    [SerializeField] private Vector2 wallCheckSize = new Vector2(0.1f, 0.8f);
    [SerializeField] private Vector2 edgeCheckOffset = new Vector2(0.45f, 0.1f);
    [SerializeField] private float edgeCheckDistance = 0.4f;
    [SerializeField] private Vector2 groundCheckSize = new Vector2(0.6f, 0.1f);

    [Header("References")]
    [SerializeField] private Transform visual;
    [SerializeField] private Knockable knockable;

    public int FacingDirection { get; private set; }
    public bool IsGrounded { get; private set; }

    private Rigidbody2D rb;
    private float turnTimer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        FacingDirection = startDirection >= 0 ? 1 : -1;
        ApplyFacing();
    }

    private void FixedUpdate()
    {
        if (turnTimer > 0f)
        {
            turnTimer -= Time.fixedDeltaTime;
        }

        IsGrounded = Physics2D.OverlapBox(rb.position, groundCheckSize, 0f, groundLayer);

           // Let the knockback play out without overwriting the velocity
        if (knockable != null && knockable.IsStunned)
        {
            return;
        }
        if (IsGrounded && turnTimer <= 0f && (IsWallAhead() || !IsGroundAhead()))
        {
            Turn();
        }

        rb.linearVelocity = new Vector2(FacingDirection * moveSpeed, rb.linearVelocity.y);
    }

    private bool IsWallAhead()
    {
        Vector2 center = rb.position + Mirror(wallCheckOffset, FacingDirection);
        return Physics2D.OverlapBox(center, wallCheckSize, 0f, groundLayer);
    }

    private bool IsGroundAhead()
    {
        Vector2 origin = rb.position + Mirror(edgeCheckOffset, FacingDirection);
        return Physics2D.Raycast(origin, Vector2.down, edgeCheckDistance, groundLayer);
    }

    private void Turn()
    {
        FacingDirection *= -1;
        turnTimer = turnCooldown;
        ApplyFacing();
    }

    private void ApplyFacing()
    {
        if (visual == null)
        {
            return;
        }

        Vector3 scale = visual.localScale;
        scale.x = Mathf.Abs(scale.x) * FacingDirection;
        visual.localScale = scale;
    }

    private static Vector2 Mirror(Vector2 offset, int direction)
    {
        return new Vector2(offset.x * direction, offset.y);
    }

    private void OnDrawGizmosSelected()
    {
        int direction = Application.isPlaying ? FacingDirection : (startDirection >= 0 ? 1 : -1);
        Vector2 position = transform.position;

        // Wall check
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(position + Mirror(wallCheckOffset, direction), wallCheckSize);

        // Edge check
        Gizmos.color = Color.yellow;
        Vector2 edgeOrigin = position + Mirror(edgeCheckOffset, direction);
        Gizmos.DrawLine(edgeOrigin, edgeOrigin + Vector2.down * edgeCheckDistance);

        // Ground check
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(position, groundCheckSize);
    }
}