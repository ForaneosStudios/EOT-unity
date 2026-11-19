using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class SonicWave : MonoBehaviour
{
    [Header("Animation")]
    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(1f)] private float framesPerSecond = 20f;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float speed = 7f;
    [SerializeField, Min(0.05f)] private float lifetime = 0.8f;
    [SerializeField, Min(0.01f)] private float hitRadius = 0.4f;
    [SerializeField] private LayerMask playerLayers;
    [SerializeField] private LayerMask obstacleLayers;

    [Header("Damage")]
    [SerializeField, Min(1)] private int damage = 1;
    [SerializeField] private bool dodgeDuringDash = true;

    [Header("Paralysis")]
    [SerializeField, Range(0f, 1f)] private float paralysisChance = 0.35f;
    [SerializeField, Min(0f)] private float paralysisDuration = 0.65f;

    private SpriteRenderer spriteRenderer;
    private Health owner;
    private int direction = 1;
    private float bornAt;
    private bool initialized;
    private bool consumed;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (frames != null && frames.Length > 0) spriteRenderer.sprite = frames[0];
    }

    public void Initialize(int facingDirection, Health source)
    {
        direction = facingDirection >= 0 ? 1 : -1;
        owner = source;
        bornAt = Time.time;
        initialized = true;
        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x) * direction;
        transform.localScale = scale;
    }

    private void Update()
    {
        if (!initialized || consumed) return;
        float age = Time.time - bornAt;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }
        if (frames != null && frames.Length > 0)
        {
            int index = Mathf.Min(Mathf.FloorToInt(age * framesPerSecond), frames.Length - 1);
            spriteRenderer.sprite = frames[index];
        }
    }

    private void FixedUpdate()
    {
        if (!initialized || consumed) return;
        if (Time.time - bornAt >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        Vector2 origin = transform.position;
        Vector2 travelDirection = Vector2.right * direction;
        float distance = speed * Time.fixedDeltaTime;
        int mask = playerLayers.value | obstacleLayers.value;
        // Barrido continuo entre posiciones, sin depender de eventos Trigger.
        RaycastHit2D[] hits = Physics2D.CircleCastAll(origin, hitRadius, travelDirection, distance, mask);
        float nearest = float.PositiveInfinity;
        Health target = null;
        bool blocked = false;

        foreach (RaycastHit2D hit in hits)
        {
            Collider2D col = hit.collider;
            if (col == null || (owner != null && col.GetComponentInParent<Health>() == owner))
                continue;
            bool obstacle = (obstacleLayers.value & (1 << col.gameObject.layer)) != 0;
            if (obstacle)
            {
                // Ignorar sensores del escenario; las paredes deben ser solidas.
                if (col.isTrigger) continue;
                if (hit.distance <= nearest)
                {
                    nearest = hit.distance;
                    blocked = true;
                    target = null;
                }
                continue;
            }

            Health candidate = col.GetComponentInParent<Health>();
            if (candidate == null || candidate.IsDead) continue;
            PlayerDash dash = candidate.GetComponent<PlayerDash>();
            if (dodgeDuringDash && dash != null && dash.IsDashing) continue;
            if (hit.distance < nearest)
            {
                nearest = hit.distance;
                blocked = true;
                target = candidate;
            }
        }

        if (blocked)
        {
            MoveTo(origin + travelDirection * nearest);
            consumed = true;
            // Solo paralizar si se aplico dano: respeta invulnerabilidad y muerte.
            if (target != null && target.TakeDamage(damage) && !target.IsDead
                && (paralysisChance >= 1f || Random.value < paralysisChance))
            {
                PlayerParalysis paralysis = target.GetComponent<PlayerParalysis>();
                if (paralysis != null) paralysis.Apply(paralysisDuration);
            }
            Destroy(gameObject);
            return;
        }
        MoveTo(origin + travelDirection * distance);
    }

    private void MoveTo(Vector2 position)
    {
        transform.position = new Vector3(position.x, position.y, transform.position.z);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, hitRadius);
    }
}
