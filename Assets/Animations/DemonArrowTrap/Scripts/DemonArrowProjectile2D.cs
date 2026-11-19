using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public sealed class DemonArrowProjectile2D : MonoBehaviour
{
    private Rigidbody2D body;
    private Rigidbody2D player;
    private Health playerHealth;
    private int damage;
    private float speed;
    private float expiresAt;
    private LayerMask collisionLayers;
    private bool damageEnabled;
    private bool initialized;
    private bool resolved;
    private readonly RaycastHit2D[] hits = new RaycastHit2D[16];

    private void Awake() { body = GetComponent<Rigidbody2D>(); }

    public void Launch(Rigidbody2D targetPlayer, Health targetHealth, int hitDamage,
        float moveSpeed, float lifetime, LayerMask blockers, bool canDamage)
    {
        body = GetComponent<Rigidbody2D>();
        player = targetPlayer;
        playerHealth = targetHealth;
        damage = Mathf.Max(1, hitDamage);
        speed = Mathf.Max(0.1f, moveSpeed);
        expiresAt = Time.time + Mathf.Max(0.1f, lifetime);
        collisionLayers = blockers;
        damageEnabled = canDamage;
        resolved = false;
        initialized = true;
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        gameObject.SetActive(true);
    }

    private void FixedUpdate()
    {
        if (!initialized || resolved) return;
        if (Time.time >= expiresAt)
        {
            Resolve(null);
            return;
        }
        float step = speed * Time.fixedDeltaTime;
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(collisionLayers);
        filter.useTriggers = false;
        // Sweep the arrow shape before moving it to reduce missed fast contacts.
        int count = body.Cast(Vector2.down, filter, hits, step);
        Collider2D closest = null;
        float distance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider != null && hits[i].distance < distance)
            {
                distance = hits[i].distance;
                closest = hits[i].collider;
            }
        }
        if (closest != null)
        {
            Resolve(closest);
            return;
        }
        body.MovePosition(body.position + Vector2.down * step);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isActiveAndEnabled || !initialized || resolved || other.isTrigger) return;
        if ((collisionLayers.value & (1 << other.gameObject.layer)) == 0) return;
        Resolve(other);
    }

    private void Resolve(Collider2D hit)
    {
        if (resolved) return;
        resolved = true;
        if (hit != null && damageEnabled && player != null &&
            hit.attachedRigidbody == player && playerHealth != null && !playerHealth.IsDead)
        {
            // Health handles any existing invulnerability, HUD and death logic.
            playerHealth.TakeDamage(damage);
        }
        GetComponent<BoxCollider2D>().enabled = false;
        Destroy(gameObject);
    }
}
