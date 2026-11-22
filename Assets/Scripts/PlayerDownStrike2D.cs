using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(1000)]
public sealed class PlayerDownStrike2D : MonoBehaviour
{
    public Sprite[] frames;
    public SpriteRenderer body;
    public LayerMask enemyLayers;
    public float frameWorldHeight = 4f, startup = .12f, activeSeconds = .65f, recovery = .16f;
    public float fallSpeed = 14f, bounceSpeed = 10f, cooldown = .3f;
    public int damage = 1;
    public AudioClip strikeSound, bounceSound;
    private Rigidbody2D rb;
    private PlayerMovement movement;
    private PlayerAttack attack;
    private PlayerDash dash;
    private Health health;
    private Knockable knockable;
    private Collider2D capsule;
    private SpriteRenderer visual;
    private AudioSource sound;
    private bool active, recovering, attackEnabled, dashEnabled, bodyEnabled;
    private float age, wait;
    public bool IsActive => active;
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>(); movement = GetComponent<PlayerMovement>();
        attack = GetComponent<PlayerAttack>(); dash = GetComponent<PlayerDash>(); health = GetComponent<Health>();
        knockable = GetComponent<Knockable>(); capsule = GetComponent<CapsuleCollider2D>();
        if (health != null) health.OnHealthChanged += HealthChanged;
        var g = new GameObject("DownStrikeVisual"); visual = g.AddComponent<SpriteRenderer>();
        g.transform.SetParent(transform, false); visual.enabled = false;
        sound = gameObject.AddComponent<AudioSource>(); sound.playOnAwake = false; sound.spatialBlend = 0f;
    }
    private void HealthChanged(int current, int maximum) { if (active) End(); }
    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        wait = Mathf.Max(0f, wait - Time.deltaTime);
        if (active)
        {
            if (health == null || health.IsDead || !movement.enabled || (knockable != null && knockable.IsStunned)) { End(); return; }
            age += Time.deltaTime;
            if (recovering) { if (age >= recovery) End(); }
            else if (age >= startup + activeSeconds || (age > startup && movement.IsGrounded)) { recovering = true; age = 0f; }
            return;
        }
        var soul = GetComponentInChildren<PlayerSoulAbsorption>(true);
        var paralysis = GetComponent<PlayerParalysis>();
        if ((soul != null && soul.IsInteractionActive) || (paralysis != null && paralysis.IsParalyzed)) return;
        if (Keyboard.current == null || !Keyboard.current.sKey.wasPressedThisFrame || wait > 0f) return;
        if (movement == null || !movement.enabled || movement.IsGrounded || rb == null || body == null
            || capsule == null || health == null || health.IsDead || (knockable != null && knockable.IsStunned)
            || (dash != null && dash.IsDashing) || frames == null || frames.Length < 9) return;
        active = true; recovering = false; age = 0f;
        attackEnabled = attack != null && attack.enabled; dashEnabled = dash != null && dash.enabled;
        if (attackEnabled) attack.enabled = false;
        if (dashEnabled) dash.enabled = false;
        bodyEnabled = body.enabled; body.enabled = false;
        visual.sortingLayerID = body.sortingLayerID; visual.sortingOrder = body.sortingOrder;
        visual.sprite = frames[0]; visual.sharedMaterial = body.sharedMaterial; visual.enabled = true;
        if (body.sharedMaterial != null) ColiseumSpriteMaterial2D.Bind(visual, body.sharedMaterial);
        if (strikeSound != null) sound.PlayOneShot(strikeSound, .6f);
    }
    private void FixedUpdate()
    {
        if (!active || recovering || age < startup || Time.timeScale <= 0f) return;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, -fallSpeed);
        Vector2 origin = new Vector2(capsule.bounds.center.x, capsule.bounds.min.y + .1f);
        float reach = .55f + fallSpeed * Time.fixedDeltaTime;
        bool connected = false;
        foreach (var hit in Physics2D.BoxCastAll(origin, new Vector2(Mathf.Min(1.3f, capsule.bounds.size.x), .15f), 0f, Vector2.down, reach, enemyLayers))
        {
            var target = hit.collider != null ? hit.collider.GetComponentInParent<Health>() : null;
            if (target == null || target == health || target.IsDead) continue;
            var upgrades = GetComponent<PlayerUpgrades>();
            if (!target.TakeDamage(damage + (upgrades != null ? upgrades.AttackBonus : 0))) continue;
            target.GetComponent<EnemyPatrol>()?.AlertFromHit(transform);
            target.GetComponent<LloronaPatrol>()?.AlertFromHit(transform);
            connected = true;
            break; // One target/damage per downward strike.
        }
        if (connected)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, bounceSpeed);
            recovering = true; age = 0f;
            if (bounceSound != null) sound.PlayOneShot(bounceSound, .6f);
        }
    }
    private void LateUpdate()
    {
        if (!active || visual == null) return;
        int index = recovering ? (age < .04f ? 5 : 6 + Mathf.Min(2, Mathf.FloorToInt(age / Mathf.Max(.01f, recovery) * 3f)))
            : age < startup ? Mathf.Min(2, Mathf.FloorToInt(age / Mathf.Max(.01f, startup) * 3f)) : 4;
        visual.sprite = frames[index]; visual.flipX = movement.FacingDirection < 0;
        visual.color = body.color; visual.forceRenderingOff = body.forceRenderingOff;
        visual.transform.position = capsule.bounds.center;
        float size = frameWorldHeight / Mathf.Max(.001f, frames[index].bounds.size.y);
        Vector3 parentScale = transform.lossyScale;
        visual.transform.localScale = new Vector3(size / Mathf.Max(.001f, Mathf.Abs(parentScale.x)), size / Mathf.Max(.001f, Mathf.Abs(parentScale.y)), 1f);
    }
    private void End()
    {
        if (!active) return;
        active = false; wait = cooldown;
        if (visual != null) visual.enabled = false;
        if (body != null) body.enabled = bodyEnabled;
        if (attack != null && attackEnabled) attack.enabled = true;
        if (dash != null && dashEnabled) dash.enabled = true;
    }
    private void OnDisable() { End(); }
    private void OnDestroy()
    { if (health != null) health.OnHealthChanged -= HealthChanged; if (visual != null) Destroy(visual.gameObject); if (sound != null) Destroy(sound); }
}
