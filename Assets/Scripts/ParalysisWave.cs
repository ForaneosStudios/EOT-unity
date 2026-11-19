using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class ParalysisWave : MonoBehaviour
{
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

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Initialize(int facingDirection, Health source)
    {
        owner = source;
        direction = facingDirection < 0 ? Vector2.left : Vector2.right;
        spriteRenderer.flipX = direction.x < 0f;
        bornAt = Time.time;
        flying = true;
        ShowFrame(0f);
    }

    private void Update()
    {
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
        flying = false;
        Destroy(gameObject);
    }
}
