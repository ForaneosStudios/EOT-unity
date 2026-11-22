using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class ParalysisWave : MonoBehaviour
{
    [Header("Effect Visibility")]
    [SerializeField] private Material effectMaterial;

    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(0.1f)] private float speed = 6f;
    [SerializeField, Min(0.05f)] private float lifetime = 0.65f;
    [SerializeField, Min(0.01f)] private float hitRadius = 0.35f;
    [SerializeField, Min(0.01f)] private float paralysisDuration = 1.25f;
    [SerializeField] private LayerMask enemyLayers;
    [SerializeField] private LayerMask obstacleLayers;

    private SpriteRenderer spriteRenderer;
    private Health owner;
    private Vector2 direction;
    private float bornAt;
    private bool flying;
    private bool dissipating;
    private float endedAt;
    private const float DissolveSeconds = 0.18f;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Initialize(int facingDirection, Health source)
    {
        if (frames == null || frames.Length == 0)
        {
            Destroy(gameObject);
            return;
        }
        owner = source;
        direction = facingDirection < 0 ? Vector2.left : Vector2.right;
        spriteRenderer.flipX = direction.x < 0f;
        bornAt = Time.time;
        flying = true;
        ShowFrame(0f);
        PlayerAbilityVisual2D.Prepare(spriteRenderer, source, effectMaterial);
    }

    private void Update()
    {
        if (dissipating)
        {
            float fade = Mathf.Clamp01((Time.time - endedAt) / DissolveSeconds);
            Color color = spriteRenderer.color;
            color.a = 1f - fade;
            spriteRenderer.color = color;
            if (fade >= 1f) Destroy(gameObject);
            return;
        }
        if (!flying) return;
        float age = Time.time - bornAt;
        if (age >= lifetime)
        {
            EndFlight();
            return;
        }
        ShowFrame(age);
    }

    private void ShowFrame(float age)
    {
        if (frames == null || frames.Length == 0) return;
        int index = Mathf.Min((int)(age / lifetime * frames.Length), frames.Length - 1);
        spriteRenderer.sprite = frames[index];
    }

    private void FixedUpdate()
    {
        if (!flying) return;

        Vector2 origin = transform.position;
        float distance = speed * Time.fixedDeltaTime;
        int mask = enemyLayers.value | obstacleLayers.value;
        RaycastHit2D[] hits = Physics2D.CircleCastAll(origin, hitRadius, direction, distance, mask);
        float nearest = float.PositiveInfinity;
        EnemyParalysis target = null;

        foreach (RaycastHit2D hit in hits)
        {
            Collider2D col = hit.collider;
            if (col == null || col.isTrigger || hit.distance > nearest) continue;
            Health health = col.GetComponentInParent<Health>();
            if (owner != null && health == owner) continue;

            if ((obstacleLayers.value & (1 << col.gameObject.layer)) != 0)
            {
                nearest = hit.distance;
                target = null;
                continue;
            }

            if (health == null || health.IsDead || hit.distance >= nearest) continue;
            nearest = hit.distance;
            target = health.GetComponent<EnemyParalysis>();
        }

        bool hitSomething = nearest < float.PositiveInfinity;
        Vector2 next = origin + direction * (hitSomething ? nearest : distance);
        transform.position = new Vector3(next.x, next.y, transform.position.z);
        if (!hitSomething) return;
        if (target != null) target.Apply(paralysisDuration);
        EndFlight();
    }

    private void EndFlight()
    {
        if (!flying || dissipating) return;
        flying = false;
        dissipating = true;
        endedAt = Time.time;
        // Stop the hit checks immediately, but keep a readable visual on contact.
        int impactFrame = Mathf.Min(3, frames.Length - 1);
        spriteRenderer.sprite = frames[impactFrame];
    }
}
