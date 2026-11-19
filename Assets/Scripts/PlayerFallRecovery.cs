using Unity.Cinemachine;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(PlayerRespawn))]
public sealed class PlayerFallRecovery : MonoBehaviour
{
    [SerializeField] private Transform groundCheck;
    [SerializeField] private LayerMask groundLayers;
    [SerializeField] private LayerMask voidLayers;
    [SerializeField, Min(0f)] private float edgeInset = 0.12f;

    private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
    private ContactFilter2D groundFilter;
    private Rigidbody2D body;
    private Health health;
    private PlayerRespawn respawn;
    private PlayerMovement movement;
    private PlayerDash dash;
    private Vector2 lastSafePosition;
    private bool hasSafePosition;
    private double lastFallTime = double.NegativeInfinity;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        health = GetComponent<Health>();
        respawn = GetComponent<PlayerRespawn>();
        movement = GetComponentInChildren<PlayerMovement>();
        dash = GetComponentInChildren<PlayerDash>(true);
        groundFilter.SetLayerMask(groundLayers);
        groundFilter.useTriggers = false;
    }

    private void OnEnable()
    {
        respawn.OnRespawned += ClearSafePosition;
    }

    private void OnDisable()
    {
        respawn.OnRespawned -= ClearSafePosition;
    }

    private void ClearSafePosition()
    {
        hasSafePosition = false;
    }

    private void FixedUpdate()
    {
        if (health.IsDead || !body.simulated || groundCheck == null ||
            (dash != null && dash.IsDashing) ||
            movement == null || !movement.isActiveAndEnabled || !movement.IsGrounded ||
            body.linearVelocity.y > 0.1f)
        {
            return;
        }

        Vector2 feet = groundCheck.position;
        if (!HasFloor(feet - Vector2.right * edgeInset) ||
            !HasFloor(feet + Vector2.right * edgeInset))
        {
            return;
        }

        lastSafePosition = body.position;
        hasSafePosition = true;
    }

    private bool HasFloor(Vector2 feet)
    {
        Vector2 origin = feet + Vector2.up * 0.15f;
        int hitCount = Physics2D.Raycast(origin, Vector2.down, groundFilter, groundHits, 0.35f);
        for (int i = 0; i < hitCount; i++)
        {
            if (groundHits[i].fraction > 0f && groundHits[i].normal.y > 0.5f)
                return true;
        }

        return false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isActiveAndEnabled || health.IsDead || !other.isTrigger ||
            (voidLayers.value & (1 << other.gameObject.layer)) == 0 ||
            lastFallTime == Time.fixedTimeAsDouble)
        {
            return;
        }

        // Several player colliders can enter the same trigger in this physics step.
        lastFallTime = Time.fixedTimeAsDouble;

        if (dash != null && dash.enabled && dash.IsDashing)
        {
            dash.enabled = false;
            dash.enabled = true;
        }

        Vector2 safePosition = hasSafePosition ? lastSafePosition : respawn.CurrentRespawnPosition;
        Vector3 oldPosition = transform.position;
        Vector3 newPosition = new Vector3(safePosition.x, safePosition.y, oldPosition.z);
        body.position = safePosition;
        transform.position = newPosition;
        body.linearVelocity = Vector2.zero;
        body.angularVelocity = 0f;
        CinemachineCore.OnTargetObjectWarped(transform, newPosition - oldPosition);

        health.TakeFallDamage();
    }
}
